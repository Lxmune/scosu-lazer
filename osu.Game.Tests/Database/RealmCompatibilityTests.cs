// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Models;
using osu.Game.Scoring;
using Realms;
using Realms.Exceptions;
using Realms.Schema;

namespace osu.Game.Tests.Database
{
    [TestFixture]
    public class RealmCompatibilityTests : RealmTest
    {
        private const string filename = "shared.realm";

        // Captured from ppy/osu 8cb6e6e68db6ad3387004c004ed2eb5f9728be37.
        // Never derive the expected schema from the fork under test.
        [Test]
        public void TestMatchesOfficialRealmSchema()
        {
            using var stream = typeof(RealmCompatibilityTests).Assembly.GetManifestResourceStream("OfficialRealm52.txt")!;
            using var reader = new StreamReader(stream);
            string[] expected = reader.ReadToEnd().ReplaceLineEndings("\n").TrimEnd().Split('\n');

            RunTestWithRealm((client, _) =>
            {
                var actual = client.Run(r => describeSchema(r).ToArray());
                Assert.That(actual, Is.EqualTo(expected),
                    "Shared client.realm differs from official osu!lazer. Keep scosu-only data outside Realm. See AGENTS.md.");
            });
        }

        private static IEnumerable<string> describeSchema(Realm realm)
        {
            yield return $"Schema {realm.Config.SchemaVersion} Realm {typeof(Realm).Assembly.GetName().Version}";

            foreach (var table in realm.Schema.OrderBy(t => t.Name, StringComparer.Ordinal))
            {
                yield return $"[{table.Name} {table.BaseType}]";

                foreach (var field in table.OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    // Preserve all type flags including nullability and collection kind.
                    string key = field.IsPrimaryKey ? " PK" : string.Empty;
                    string target = field.ObjectType == null ? string.Empty : $" -> {field.ObjectType}";
                    string origin = field.LinkOriginPropertyName == null ? string.Empty : $".{field.LinkOriginPropertyName}";
                    yield return $"{field.Name} {(int)field.Type} {field.IndexType}{key}{target}{origin}";
                }
            }
        }

        /// <summary>
        /// Released scosu 2026.1204.1 only opens schema 52. Whatever state the shared library was in,
        /// the file scosu leaves behind must be stored at schema 52 exactly.
        /// </summary>
        [TestCase(null)]
        [TestCase("shared.realm")]
        [TestCase("shared_newer_version.realm")]
        public void TestStoredDatabaseIsSchema52(string? officialSchema53File)
        {
            RunTestWithRealm((unused, storage) =>
            {
                if (officialSchema53File != null)
                {
                    var original = new RealmConfiguration(storage.GetFullPath(officialSchema53File)) { SchemaVersion = 52 };
                    using (var realm = Realm.GetInstance(original))
                        populate(realm);
                    using (Realm.GetInstance(createNewerConfiguration(original)))
                    {
                    }

                    Assert.That(storedSchemaVersion(storage.GetFullPath(officialSchema53File)), Is.EqualTo(53));
                }

                using (var client = new RealmAccess(storage, filename))
                    client.Write(r => r.Add(new BeatmapCollection("Written by scosu")));

                Assert.That(storedSchemaVersion(storage.GetFullPath(filename)), Is.EqualTo(52),
                    "client.realm must stay at schema 52 so released scosu 2026.1204.1 can open it.");
            });
        }

        /// <summary>
        /// Reads the schema version recorded in the file, independent of the version the client requests.
        /// Dynamic Realms skip the version check, so this opens a typed, read-only view at version 0.
        /// </summary>
        private static ulong storedSchemaVersion(string path)
        {
            var e = Assert.Throws<RealmException>(() => Realm.GetInstance(new RealmConfiguration(path) { SchemaVersion = 0, IsReadOnly = true, Schema = new[] { typeof(BeatmapCollection) } }).Dispose());
            var match = System.Text.RegularExpressions.Regex.Match(e!.Message, @"last set version (\d+)");
            Assert.That(match.Success, Is.True, e.Message);
            return ulong.Parse(match.Groups[1].Value);
        }

        [Test]
        public void TestSchema52RoundTrip()
        {
            RunTestWithRealm((unused, storage) =>
            {
                var official = new RealmConfiguration(storage.GetFullPath(filename)) { SchemaVersion = 52 };
                using (var realm = Realm.GetInstance(official))
                {
                    Assert.That(realm.Schema.TryFindObjectSchema("BeatmapSet", out var table), Is.True);
                    Assert.That(table!.TryFindProperty("OnlineOffset", out _), Is.False);
                    populate(realm);
                }

                using (var client = new RealmAccess(storage, filename))
                {
                    client.Write(r => r.All<BeatmapSetInfo>().Single().OnlineOffset = 37);
                    client.Write(r => r.All<BeatmapCollection>().Single().Name = "Changed in scosu");
                }

                using (var realm = Realm.GetInstance(official))
                {
                    Assert.That(realm.All<BeatmapCollection>().Single().Name, Is.EqualTo("Changed in scosu"));
                    realm.Write(() => realm.All<BeatmapCollection>().Single().Name = "Changed in osu!");
                }

                using var reopened = new RealmAccess(storage, filename);
                Assert.That(reopened.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("Changed in osu!"));
                Assert.That(reopened.Run(r => r.All<BeatmapSetInfo>().Single().Detach().OnlineOffset), Is.EqualTo(37));
                Assert.That(reopened.Run(r => r.All<BeatmapInfo>().First().UserSettings.Offset), Is.EqualTo(12));
            });
        }

        [Test]
        public void TestRecoveryPreservesActiveBeatmaps()
        {
            RunTestWithRealm((unused, storage) =>
            {
                using (var client = new RealmAccess(storage, filename))
                {
                    var set = CreateBeatmapSet(CreateRuleset());
                    set.OnlineOffset = 19;
                    client.Write(r => r.Add(set));
                }

                const string backup = "shared_newer_version.realm";
                var recovery = new RealmConfiguration(storage.GetFullPath(backup)) { SchemaVersion = 52 };
                using (var realm = Realm.GetInstance(recovery))
                    populate(realm);

                using var reopened = new RealmAccess(storage, filename);
                Assert.That(reopened.Run(r => r.All<BeatmapSetInfo>().Single().OnlineOffset), Is.EqualTo(19));
                Assert.That(reopened.Run(r => r.All<ScoreInfo>().Any()), Is.False);
                Assert.That(storage.Exists(backup), Is.True);
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestExistingSchema53Library(bool useRecoveryFile)
        {
            RunTestWithRealm((unused, storage) =>
            {
                var official = new RealmConfiguration(storage.GetFullPath(filename)) { SchemaVersion = 52 };
                string source = useRecoveryFile ? "shared_newer_version.realm" : filename;
                var original = new RealmConfiguration(storage.GetFullPath(source)) { SchemaVersion = 52 };
                using (var realm = Realm.GetInstance(original))
                    populate(realm);

                var newer = createNewerConfiguration(original);
                using (var realm = Realm.GetInstance(newer))
                    realm.Write(() => realm.DynamicApi.All("BeatmapSet").Single().DynamicApi.Set("OnlineOffset", -29));

                if (useRecoveryFile)
                {
                    using var empty = Realm.GetInstance(official);
                }

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Single().OnlineOffset), Is.EqualTo(-29));
                    client.Write(r => r.All<BeatmapCollection>().Single().Name = "Converted");
                }

                using (var realm = Realm.GetInstance(official))
                {
                    var set = realm.All<BeatmapSetInfo>().Single();
                    var score = realm.All<ScoreInfo>().Single();
                    Assert.That(set.Beatmaps.Select(b => b.DifficultyName), Is.EqualTo(new[] { "Easy", "Normal", "Hard", "Insane" }));
                    Assert.That(set.Beatmaps.All(b => b.BeatmapSet!.ID == set.ID), Is.True);
                    Assert.That(set.Beatmaps[0].Metadata.UserTags, Is.EqualTo(new[] { "aim", "tech" }));
                    Assert.That(set.Beatmaps[0].UserSettings.Offset, Is.EqualTo(12));
                    Assert.That(set.Files.Count, Is.EqualTo(12));
                    Assert.That(set.Files[0].File.Usages.Count(), Is.EqualTo(2));
                    Assert.That(score.BeatmapInfo!.ID, Is.EqualTo(set.Beatmaps[1].ID));
                    Assert.That(score.RealmUser.Username, Is.EqualTo("player"));
                    Assert.That(score.Pauses, Is.EqualTo(new[] { 3, 10 }));
                    Assert.That(score.TotalScore, Is.EqualTo(123456));
                    Assert.That(realm.All<BeatmapMetadata>().Count(), Is.EqualTo(1));
                    var collection = realm.All<BeatmapCollection>().Single();
                    Assert.That(collection.Name, Is.EqualTo("Converted"));
                    Assert.That(collection.BeatmapMD5Hashes, Is.EqualTo(new[] { "hash-b", "hash-a" }));
                }

                string backup = storage.GetFiles(".").Single(file => file.EndsWith("_schema53.realm", StringComparison.Ordinal));
                using var preserved = Realm.GetInstance(new RealmConfiguration(storage.GetFullPath(backup)) { IsDynamic = true, IsReadOnly = true });
                Assert.That(preserved.DynamicApi.All("BeatmapSet").Single().DynamicApi.Get<short>("OnlineOffset"), Is.EqualTo(-29));
                Assert.That(preserved.DynamicApi.All("BeatmapCollection").Single().DynamicApi.Get<string>("Name"), Is.EqualTo("Original"));
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestUnrecognisedSchema53IsLeftInPlace(bool recovery)
        {
            RunTestWithRealm((unused, storage) =>
            {
                string source = recovery ? "shared_newer_version.realm" : filename;
                var config = new RealmConfiguration(storage.GetFullPath(source)) { SchemaVersion = 53 };
                using (var realm = Realm.GetInstance(config))
                    populate(realm);

                Assert.Throws<InvalidDataException>(() => new RealmAccess(storage, filename));
                Assert.That(storage.Exists(filename), Is.EqualTo(!recovery));
                using var original = Realm.GetInstance(config);
                Assert.That(original.All<BeatmapCollection>().Single().Name, Is.EqualTo("Original"));
            });
        }

        [Test]
        public void TestUnknownNewerDatabaseIsLeftInPlace()
        {
            RunTestWithRealm((unused, storage) =>
            {
                var config = new RealmConfiguration(storage.GetFullPath(filename)) { SchemaVersion = 54 };
                using (var realm = Realm.GetInstance(config))
                    populate(realm);

                Assert.Throws<RealmException>(() => new RealmAccess(storage, filename));
                using var original = Realm.GetInstance(config);
                Assert.That(original.All<BeatmapCollection>().Single().Name, Is.EqualTo("Original"));
            });
        }

        private static RealmConfiguration createNewerConfiguration(RealmConfiguration original)
        {
            var schema = original.Schema.GetBuilder();
            var set = original.Schema.Single(t => t.Name == "BeatmapSet").GetBuilder();
            set.Add(Property.Primitive("OnlineOffset", RealmValueType.Int, isNullable: false));
            schema.Remove("BeatmapSet");
            schema.Add(set);
            return new RealmConfiguration(original.DatabasePath) { SchemaVersion = 53, Schema = schema.Build(), IsDynamic = true };
        }

        private static void populate(Realm realm)
        {
            var ruleset = CreateRuleset();
            var set = CreateBeatmapSet(ruleset);
            set.Beatmaps[0].Metadata.UserTags.Add("aim");
            set.Beatmaps[0].Metadata.UserTags.Add("tech");
            set.Beatmaps[0].UserSettings.Offset = 12;
            var score = new ScoreInfo(set.Beatmaps[1], ruleset, new RealmUser { Username = "player" })
            {
                TotalScore = 123456,
                Pauses = { 3, 10 },
                Files = { new RealmNamedFileUsage(set.Files[0].File, "test.osr") },
            };
            realm.Write(() =>
            {
                realm.Add(set);
                realm.Add(score);
                realm.Add(new BeatmapCollection("Original", new[] { "hash-b", "hash-a" }));
            });
        }
    }
}
