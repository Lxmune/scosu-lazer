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
using osu.Game.Models;
using osu.Game.Scoring;
using osu.Game.Tests.Resources;
using Realms;
using Realms.Exceptions;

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
            using var stream = typeof(RealmCompatibilityTests).Assembly.GetManifestResourceStream("OfficialRealm53.txt")!;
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
        /// Whatever state the shared library was in, the file scosu leaves behind must be stored at osu!lazer's version exactly.
        /// </summary>
        [TestCase(null)]
        [TestCase("shared.realm")]
        [TestCase("shared_newer_version.realm")]
        public void TestStoredDatabaseIsSchema53(string? officialSchema52File)
        {
            RunTestWithRealm((unused, storage) =>
            {
                if (officialSchema52File != null)
                {
                    copyOfficialLibrary52(storage, officialSchema52File);
                    Assert.That(storedSchemaVersion(storage.GetFullPath(officialSchema52File)), Is.EqualTo(52));
                }

                using (var client = new RealmAccess(storage, filename))
                    client.Write(r => r.Add(new BeatmapCollection("Written by scosu")));

                Assert.That(storedSchemaVersion(storage.GetFullPath(filename)), Is.EqualTo(53),
                    "client.realm must stay at the version of the released osu!lazer, or one of the two games sets the library aside.");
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
        public void TestOfficialRoundTrip()
        {
            RunTestWithRealm((unused, storage) =>
            {
                var official = new RealmConfiguration(storage.GetFullPath(filename)) { SchemaVersion = 53 };
                using (var realm = Realm.GetInstance(official))
                    populate(realm);

                using (var client = new RealmAccess(storage, filename))
                {
                    client.Write(r => r.All<BeatmapSetInfo>().Single().OnlineOffset = 37);
                    client.Write(r => r.All<BeatmapCollection>().Single().Name = "Changed in scosu");
                }

                using (var realm = Realm.GetInstance(official))
                {
                    Assert.That(realm.All<BeatmapCollection>().Single().Name, Is.EqualTo("Changed in scosu"));
                    Assert.That(realm.All<BeatmapSetInfo>().Single().OnlineOffset, Is.EqualTo(37));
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
                var recovery = new RealmConfiguration(storage.GetFullPath(backup)) { SchemaVersion = 53 };
                using (var realm = Realm.GetInstance(recovery))
                    populate(realm);

                using var reopened = new RealmAccess(storage, filename);
                Assert.That(reopened.Run(r => r.All<BeatmapSetInfo>().Single().OnlineOffset), Is.EqualTo(19));
                Assert.That(reopened.Run(r => r.All<ScoreInfo>().Any()), Is.False);
                Assert.That(storage.Exists(backup), Is.True);
            });
        }

        /// <summary>
        /// A library from before version 53, written by osu!lazer 2026.1124.0: upgraded in place, with the online offsets scosu kept next to it.
        /// </summary>
        [TestCase(false, "{}", 0)]
        [TestCase(false, null, 0)]
        [TestCase(false, "not json", 0)]
        [TestCase(false, "offsets", -29)]
        [TestCase(true, "offsets", -29)]
        public void TestUpgradeFromSchema52(bool useRecoveryFile, string? offsets, int expectedOffset)
        {
            RunTestWithRealm((unused, storage) =>
            {
                string source = useRecoveryFile ? "shared_newer_version.realm" : filename;
                copyOfficialLibrary52(storage, source);

                Guid set;
                using (var realm = Realm.GetInstance(new RealmConfiguration(storage.GetFullPath(source)) { IsDynamic = true, IsReadOnly = true }))
                    set = realm.DynamicApi.All("BeatmapSet").Single().DynamicApi.Get<Guid>("ID");

                if (offsets != null)
                {
                    // Also a map which was deleted since.
                    File.WriteAllText(storage.GetFullPath("shared.online-offsets.json"),
                        offsets == "offsets" ? $@"{{""{Guid.NewGuid()}"":5,""{set}"":-29}}" : offsets);
                }

                using (var client = new RealmAccess(storage, filename))
                {
                    client.Run(r =>
                    {
                        Assert.That(r.All<BeatmapSetInfo>().Single().ID, Is.EqualTo(set));
                        Assert.That(r.All<BeatmapSetInfo>().Single().OnlineOffset, Is.EqualTo(expectedOffset));
                        Assert.That(r.All<BeatmapInfo>().Single().UserSettings.Offset, Is.EqualTo(12));
                        Assert.That(r.All<ScoreInfo>().Single().TotalScore, Is.EqualTo(123));
                        Assert.That(r.All<ScoreInfo>().Single().BeatmapInfo!.BeatmapSet!.ID, Is.EqualTo(set));
                        Assert.That(r.All<BeatmapCollection>().Single().Name, Is.EqualTo("col"));
                        Assert.That(r.All<BeatmapCollection>().Single().BeatmapMD5Hashes, Is.EqualTo(new[] { "m" }));
                    });
                    client.Write(r => r.All<BeatmapSetInfo>().Single().OnlineOffset = 40);
                }

                // The file is only read for the upgrade.
                using var reopened = new RealmAccess(storage, filename);
                Assert.That(reopened.Run(r => r.All<BeatmapSetInfo>().Single().OnlineOffset), Is.EqualTo(40));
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

        private static void copyOfficialLibrary52(Storage storage, string target)
        {
            using var library = TestResources.OpenResource("official-library-52.realm");
            using var output = storage.CreateFileSafely(target);
            library.CopyTo(output);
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
