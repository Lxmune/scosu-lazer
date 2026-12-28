// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.IO;
using osu.Game.Models;
using osu.Game.Rulesets;
using osu.Game.Scoring;
using Realms;
using Realms.Exceptions;
using Realms.Schema;

namespace osu.Game.Tests.Database
{
    /// <summary>
    /// osu!lazer can update the library it shares with scosu to a version scosu doesn't know yet.
    /// </summary>
    [TestFixture]
    public class RealmNewerLibraryTests : RealmTest
    {
        private const string filename = "shared.realm";
        private const string separate_filename = "shared_scosu.realm";
        private const string backup_filename = "shared_v54_before_scosu.realm";

        private const ulong newer_version = 54;

        /// <summary>
        /// Everything osu!lazer can add without scosu having to know about it.
        /// </summary>
        private static void additions(RealmSchema.Builder schema)
        {
            change(schema, "BeatmapSet", set =>
            {
                set.Add(Property.Primitive("NewNumber", RealmValueType.Int));
                set.Add(Property.Primitive("NewText", RealmValueType.String, isNullable: true));
                set.Add(Property.PrimitiveList("NewList", RealmValueType.String, areElementsNullable: true));
            });

            change(schema, "Beatmap", beatmap =>
            {
                // One under another name in the code.
                beatmap.Remove("Status");
                beatmap.Add(Property.Primitive("Status", RealmValueType.Int, indexType: IndexType.General));
            });

            var table = new ObjectSchema.Builder("NewTable", ObjectSchema.ObjectType.RealmObject);
            table.Add(Property.Primitive("Name", RealmValueType.String, isPrimaryKey: true, isNullable: true));
            schema.Add(table);
        }

        [Test]
        public void TestLibraryStaysUsable()
        {
            RunTestWithRealm((_, storage) =>
            {
                createNewerLibrary(storage, additions, realm =>
                {
                    var set = realm.DynamicApi.All("BeatmapSet").Single();
                    set.DynamicApi.Set("NewNumber", 42);
                    set.DynamicApi.Set("NewText", "keep me");
                    set.DynamicApi.GetList<string>("NewList").Add("item");
                    realm.DynamicApi.CreateObject("NewTable", "row");
                });

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.LibraryState, Is.EqualTo(RealmLibraryState.Newer));
                    Assert.That(client.Filename, Is.EqualTo(filename));

                    client.Run(r =>
                    {
                        Assert.That(r.All<BeatmapSetInfo>().Single().Beatmaps, Has.Count.EqualTo(4));
                        Assert.That(r.All<BeatmapInfo>().Where(b => b.StatusInt == (int)BeatmapOnlineStatus.None).Count(), Is.EqualTo(4));
                        Assert.That(r.All<BeatmapSetInfo>().Single().Files, Has.Count.EqualTo(12));
                        Assert.That(r.All<ScoreInfo>().Single().TotalScore, Is.EqualTo(123456));
                    });

                    client.Write(r =>
                    {
                        r.All<BeatmapSetInfo>().Single().OnlineID = 555;
                        r.All<BeatmapCollection>().Single().Name = "Changed in scosu";
                        r.Add(CreateBeatmapSet(r.All<RulesetInfo>().Single()));
                    });
                }

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(2));
                    Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("Changed in scosu"));

                    // As when moving the data folder, which compacts the library and opens it again.
                    client.BlockAllOperations("test").Dispose();
                    Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(2));
                }

                // Before osu!lazer opens it, which would add the index again.
                using (var realm = Realm.GetInstance(new RealmConfiguration(storage.GetFullPath(filename)) { IsDynamic = true }))
                    Assert.That(realm.Schema.Single(t => t.Name == "Beatmap").Single(p => p.Name == "Status").IndexType, Is.EqualTo(IndexType.General), "osu!lazer's index was removed");

                // As the newer osu!lazer reads it: at its own version, with its own layout and without any migration.
                using (var realm = openNewerLibrary(storage, additions))
                {
                    var set = realm.DynamicApi.All("BeatmapSet").ToArray().Single(s => s.DynamicApi.Get<int>("OnlineID") == 555);
                    Assert.That(set.DynamicApi.Get<int>("NewNumber"), Is.EqualTo(42));
                    Assert.That(set.DynamicApi.Get<string>("NewText"), Is.EqualTo("keep me"));
                    Assert.That(set.DynamicApi.GetList<string>("NewList"), Is.EqualTo(new[] { "item" }));
                    Assert.That(realm.DynamicApi.All("NewTable").Count(), Is.EqualTo(1));
                }

                Assert.That(storage.Exists(separate_filename), Is.False);
            });
        }

        /// <summary>
        /// A new version doesn't always change the layout.
        /// </summary>
        [Test]
        public void TestSameLayout()
        {
            RunTestWithRealm((_, storage) =>
            {
                createNewerLibrary(storage, _ => { });

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.LibraryState, Is.EqualTo(RealmLibraryState.Newer));
                    client.Write(r => r.All<BeatmapCollection>().Single().Name = "Changed in scosu");
                }

                using var realm = openNewerLibrary(storage, _ => { });
                Assert.That(realm.All<BeatmapCollection>().Single().Name, Is.EqualTo("Changed in scosu"));
            });
        }

        [Test]
        public void TestBackedUpOnce()
        {
            RunTestWithRealm((_, storage) =>
            {
                createNewerLibrary(storage, additions);
                string[] original = readLibrary(storage, filename);

                using (var client = new RealmAccess(storage, filename))
                    client.Write(r => r.All<BeatmapCollection>().Single().Name = "Changed in scosu");

                Assert.That(readLibrary(storage, backup_filename), Is.EqualTo(original));

                using (new RealmAccess(storage, filename))
                {
                }

                Assert.That(readLibrary(storage, backup_filename), Is.EqualTo(original), "The backup must stay the library as osu!lazer left it");
                Assert.That(backups(storage), Is.EqualTo(new[] { backup_filename }));
            });
        }

        /// <summary>
        /// Without a backup, the library is left alone.
        /// </summary>
        [Test]
        public void TestNotUsedWithoutBackup()
        {
            RunTestWithRealm((_, storage) =>
            {
                createNewerLibrary(storage, additions);
                string[] original = readLibrary(storage, filename);

                using (var client = new RealmAccess(new FullStorage(storage), filename))
                {
                    Assert.That(client.LibraryState, Is.EqualTo(RealmLibraryState.Separate));
                    client.Write(r => r.Add(new BeatmapCollection("Separate")));
                }

                Assert.That(readLibrary(storage, filename), Is.EqualTo(original));
                Assert.That(backups(storage), Is.Empty, "An unfinished copy must not be taken for a backup");
            });
        }

        /// <summary>
        /// What osu!lazer deletes along with a map, and what else uses a file, may have changed: leave both to osu!lazer.
        /// </summary>
        [Test]
        public void TestNothingIsCleanedUp()
        {
            RunTestWithRealm((_, storage) =>
            {
                string unused;

                createNewerLibrary(storage, additions, realm => realm.DynamicApi.All("Score").Single().DynamicApi.Set("DeletePending", true));

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.Run(r => r.All<ScoreInfo>().Count(s => s.DeletePending)), Is.EqualTo(1));
                    unused = addUnusedFile(client, storage);
                    Assert.That(client.Run(r => r.Find<RealmFile>(unused)), Is.Not.Null);
                }

                Assert.That(storage.Exists(Path.Combine("files", new RealmFile { Hash = unused }.GetStoragePath())), Is.True);
            });
        }

        private static void removedProperty(RealmSchema.Builder schema) => change(schema, "Skin", skin => skin.Remove("Creator"));

        private static void changedType(RealmSchema.Builder schema) => change(schema, "Skin", skin =>
        {
            skin.Remove("Creator");
            skin.Add(Property.Primitive("Creator", RealmValueType.Int));
        });

        private static void changedNullability(RealmSchema.Builder schema) => change(schema, "Beatmap", beatmap =>
        {
            beatmap.Remove("LastPlayed");
            beatmap.Add(Property.Primitive("LastPlayed", RealmValueType.Date));
        });

        /// <summary>
        /// osu!lazer expects these to be there: maps added by scosu wouldn't have one, which crashes it.
        /// </summary>
        private static void addedLink(RealmSchema.Builder schema)
        {
            var table = new ObjectSchema.Builder("NewSettings", ObjectSchema.ObjectType.EmbeddedObject);
            table.Add(Property.Primitive("Value", RealmValueType.Int));
            schema.Add(table);
            change(schema, "Beatmap", beatmap => beatmap.Add(Property.Object("NewSettings", "NewSettings")));
        }

        private static readonly TestCaseData[] unusable_libraries =
        {
            new TestCaseData((Action<RealmSchema.Builder>)removedProperty, false).SetArgDisplayNames("removed property"),
            new TestCaseData((Action<RealmSchema.Builder>)changedType, false).SetArgDisplayNames("changed type"),
            new TestCaseData((Action<RealmSchema.Builder>)changedNullability, false).SetArgDisplayNames("changed nullability"),
            new TestCaseData((Action<RealmSchema.Builder>)addedLink, false).SetArgDisplayNames("added link"),
            new TestCaseData((Action<RealmSchema.Builder>)additions, true).SetArgDisplayNames("newer file format"),
        };

        [TestCaseSource(nameof(unusable_libraries))]
        public void TestUnusableLibraryIsLeftAlone(Action<RealmSchema.Builder> changes, bool newerFileFormat)
        {
            RunTestWithRealm((_, storage) =>
            {
                string path = storage.GetFullPath(filename);

                createNewerLibrary(storage, changes);
                string[] original = readLibrary(storage, filename);
                byte format = newerFileFormat ? setFileFormat(path, 25) : (byte)0;
                string unused;

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.LibraryState, Is.EqualTo(RealmLibraryState.Separate));
                    Assert.That(client.Filename, Is.EqualTo(separate_filename));
                    Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Any()), Is.False);
                    client.Write(r => r.Add(new BeatmapCollection("Separate")));

                    // The separate library can't tell whether the shared one uses a file.
                    unused = addUnusedFile(client, storage);
                }

                Assert.That(storage.Exists(Path.Combine("files", new RealmFile { Hash = unused }.GetStoragePath())), Is.True);
                assertUntouched();

                // The same one on the next start.
                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.LibraryState, Is.EqualTo(RealmLibraryState.Separate));
                    Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("Separate"));
                }

                assertUntouched();
                Assert.That(backups(storage), Is.Empty);

                // An update of scosu which knows the library: back to the shared one, without losing the other.
                File.Delete(path);
                createLibrary(storage);

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.LibraryState, Is.EqualTo(RealmLibraryState.Current));
                    Assert.That(client.Filename, Is.EqualTo(filename));
                    Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("Original"));
                }

                Assert.That(storage.Exists(separate_filename), Is.True);

                void assertUntouched()
                {
                    if (newerFileFormat)
                        Assert.That(setFileFormat(path, format), Is.EqualTo(25));

                    Assert.That(readLibrary(storage, filename), Is.EqualTo(original));

                    if (newerFileFormat)
                        setFileFormat(path, 25);
                }
            });
        }

        /// <summary>
        /// An older osu!lazer may have set another library aside. It must not replace the one in use.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TestRecoveryDoesNotReplaceNewerLibrary(bool usable)
        {
            RunTestWithRealm((_, storage) =>
            {
                const string recovery = "shared_newer_version.realm";

                createLibrary(storage);
                File.Move(storage.GetFullPath(filename), storage.GetFullPath(recovery));
                createNewerLibrary(storage, usable ? additions : removedProperty, populated: false);

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.LibraryState, Is.EqualTo(usable ? RealmLibraryState.Newer : RealmLibraryState.Separate));
                    Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Any()), Is.False);
                }

                Assert.That(storage.Exists(recovery), Is.True);
            });
        }

        /// <summary>
        /// Adds a file nothing uses, then runs the cleanup.
        /// </summary>
        private static string addUnusedFile(RealmAccess client, Storage storage)
        {
            var files = new RealmFileStore(client, storage);
            string hash = client.Write(r => files.Add(new MemoryStream(new byte[] { 1, 2, 3 }), r).Hash);
            files.Cleanup();
            return hash;
        }

        private static string[] backups(Storage storage) =>
            storage.GetFiles(".", "shared_*.realm*").Select(f => Path.GetFileName(f)!).Where(f => !f.StartsWith("shared_scosu", StringComparison.Ordinal)).ToArray();

        private static void createLibrary(Storage storage, bool populated = true)
        {
            using var realm = Realm.GetInstance(new RealmConfiguration(storage.GetFullPath(filename)) { SchemaVersion = 53 });

            if (!populated)
                return;

            var ruleset = CreateRuleset();
            var set = CreateBeatmapSet(ruleset);

            realm.Write(() =>
            {
                realm.Add(set);
                realm.Add(new ScoreInfo(set.Beatmaps[1], ruleset, new RealmUser { Username = "player" }) { TotalScore = 123456 });
                realm.Add(new BeatmapCollection("Original", new[] { "hash-a" }));
            });
        }

        private static void createNewerLibrary(Storage storage, Action<RealmSchema.Builder> changes, Action<Realm>? write = null, bool populated = true)
        {
            createLibrary(storage, populated);

            using (var realm = openNewerLibrary(storage, changes))
            {
                if (write != null)
                    realm.Write(() => write(realm));
            }

            // Nothing left from this process: compare what is on the disk from here on.
            Assert.That(Realm.Compact(newerConfiguration(storage, changes)), Is.True);
        }

        private static Realm openNewerLibrary(Storage storage, Action<RealmSchema.Builder> changes) => Realm.GetInstance(newerConfiguration(storage, changes));

        private static RealmConfiguration newerConfiguration(Storage storage, Action<RealmSchema.Builder> changes)
        {
            var configuration = new RealmConfiguration(storage.GetFullPath(filename)) { SchemaVersion = newer_version };
            var schema = configuration.Schema.GetBuilder();
            changes(schema);
            configuration.Schema = schema.Build();
            return configuration;
        }

        private static void change(RealmSchema.Builder schema, string table, Action<ObjectSchema.Builder> changes)
        {
            var builder = schema[table].GetBuilder();
            changes(builder);
            schema[table] = builder.Build();
        }

        /// <summary>
        /// Everything in a library, and its version. Reads a copy, as opening a file can change its size.
        /// </summary>
        private static string[] readLibrary(Storage storage, string name)
        {
            string copy = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.realm");
            File.Copy(storage.GetFullPath(name), copy);

            try
            {
                var contents = new List<string>();

                using (var realm = Realm.GetInstance(new RealmConfiguration(copy) { IsDynamic = true }))
                {
                    foreach (var table in realm.Schema.OrderBy(t => t.Name, StringComparer.Ordinal))
                    {
                        contents.Add($"[{table.Name} {table.BaseType}] {string.Join(", ", table.OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => $"{p.Name} {p.Type} {p.IndexType}"))}");

                        if (table.BaseType == ObjectSchema.ObjectType.RealmObject)
                            contents.AddRange(realm.DynamicApi.All(table.Name).ToArray().Select(o => describe(o, 0)));
                    }
                }

                var error = Assert.Throws<RealmException>(() => Realm.GetInstance(new RealmConfiguration(copy) { SchemaVersion = 1 }).Dispose())!;
                contents.Add(error.Message);
                return contents.ToArray();
            }
            finally
            {
                Realm.DeleteRealm(new RealmConfiguration(copy));
            }

            static string describe(IRealmObjectBase item, int depth) => string.Join(", ", item.ObjectSchema!.OrderBy(p => p.Name, StringComparer.Ordinal).Select(p =>
            {
                if (p.Type.HasFlag(PropertyType.Array))
                    return $"{p.Name}=[{string.Join("; ", item.DynamicApi.GetList<RealmValue>(p.Name).Select(v => value(v, depth)))}]";

                return $"{p.Name}={value(item.DynamicApi.Get<RealmValue>(p.Name), depth)}";
            }));

            static string value(RealmValue value, int depth)
            {
                if (value.Type != RealmValueType.Object)
                    return value.ToString();

                var item = value.AsIRealmObject();
                return item is IEmbeddedObject && depth < 5 ? $"({describe(item, depth + 1)})" : item.ObjectSchema!.Name;
            }
        }

        /// <summary>
        /// Pretends the file was written by another version of Realm.
        /// </summary>
        /// <returns>The format it had.</returns>
        private static byte setFileFormat(string path, byte format)
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite);
            stream.Position = 16;

            byte[] header = new byte[8];
            stream.ReadExactly(header);

            // Two of them, with a flag for the one in use.
            int current = 4 + (header[7] & 1);
            stream.Position = 16 + current;
            stream.WriteByte(format);
            return header[current];
        }

        /// <summary>
        /// A drive without enough space for a copy of the library.
        /// </summary>
        private class FullStorage : WrappedStorage
        {
            public FullStorage(Storage underlyingStorage)
                : base(underlyingStorage)
            {
            }

            public override Stream? GetStream(string path, FileAccess access = FileAccess.Read, FileMode mode = FileMode.OpenOrCreate)
            {
                var stream = base.GetStream(path, access, mode);
                return access == FileAccess.Read || stream == null || !path.Contains("before_scosu", StringComparison.Ordinal) ? stream : new FullStream((FileStream)stream);
            }
        }

        private class FullStream : FileStream
        {
            public FullStream(FileStream stream)
                : base(stream.SafeFileHandle, FileAccess.Write)
            {
            }

            public override void Write(byte[] buffer, int offset, int count) => throw new IOException("There is not enough space on the disk.");
            public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("There is not enough space on the disk.");
        }
    }
}
