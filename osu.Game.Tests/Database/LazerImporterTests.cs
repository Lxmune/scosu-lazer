// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Extensions;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.IO;
using osu.Game.Models;
using osu.Game.Rulesets;
using osu.Game.Scoring;
using osu.Game.Skinning;
using osu.Game.Tests.Resources;
using Realms;
using Realms.Schema;

namespace osu.Game.Tests.Database
{
    /// <summary>
    /// Importing from osu!lazer's library, which is made here with the same models, into scosu's own.
    /// </summary>
    [TestFixture]
    public class LazerImporterTests : RealmTest
    {
        private TestLazerLibrary osu = null!;

        [SetUp]
        public void SetUp() => osu = new TestLazerLibrary();

        [TearDown]
        public void TearDown() => osu.Dispose();

        [Test]
        public void TestEverythingIsImported()
        {
            run((client, storage, importer) =>
            {
                var set = osu.AddSet(1, "first");
                osu.AddSet(2, "second");
                osu.AddScore(set, "replay");
                osu.AddSkin("skin");
                osu.AddCollection("favourites", set);
                var before = osu.Read();

                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 2, Scores: 1, Skins: 1, Collections: 1)));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Any()), Is.False, "Counting must not import anything");

                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 2, Scores: 1, Skins: 1, Collections: 1)));

                client.Run(r =>
                {
                    // Every field, whatever later versions add to the models: as osu!lazer has it, except for what is told apart below.
                    foreach (string table in new[] { "BeatmapSet", "Beatmap", "BeatmapMetadata", "Skin", "BeatmapCollection" })
                        Assert.That(RealmLibraryFile.Describe(r, table), Is.EquivalentTo(osu.Run(o => RealmLibraryFile.Describe(o, table).ToArray())), table);

                    Assert.That(RealmLibraryFile.Describe(r, "Score", "OnlineID", "LegacyOnlineID"), Is.EquivalentTo(osu.Run(o => RealmLibraryFile.Describe(o, "Score", "OnlineID", "LegacyOnlineID").ToArray())));

                    var score = r.All<ScoreInfo>().Single();
                    Assert.That(score.BeatmapInfo!.BeatmapSet!.OnlineID, Is.EqualTo(1));
                    Assert.That(score.OnlineID, Is.EqualTo(-1), "The IDs of osu!'s server mean other scores on scosu's");
                    Assert.That(score.LegacyOnlineID, Is.EqualTo(-1));

                    Assert.That(r.All<RulesetInfo>().Count(), Is.EqualTo(4), "The rulesets are scosu's own");

                    foreach (var beatmap in r.All<BeatmapInfo>())
                        Assert.That(beatmap.File, Is.Not.Null);

                    foreach (var file in r.All<RealmFile>())
                        Assert.That(File.ReadAllText(storage.GetFullPath(Path.Combine("files", file.GetStoragePath()))).ComputeSHA2Hash(), Is.EqualTo(file.Hash));
                });

                Assert.That(osu.Read(), Is.EqualTo(before), "osu!lazer's library must not change");
                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()));
            });
        }

        [Test]
        public void TestOnlyChosenContent([Values] LazerImportContent content)
        {
            run((client, _, importer) =>
            {
                var set = osu.AddSet(1, "first");
                osu.AddScore(set, "replay");
                osu.AddSkin("skin");
                osu.AddCollection("favourites", set);

                importer.Import(osu.Library, content);

                client.Run(r =>
                {
                    Assert.That(r.All<BeatmapSetInfo>().Count(), Is.EqualTo(content.HasFlag(LazerImportContent.Beatmaps) ? 1 : 0));
                    // There is nothing to show a score on without its map.
                    Assert.That(r.All<ScoreInfo>().Count(), Is.EqualTo(content == LazerImportContent.All ? 1 : 0));
                    Assert.That(r.All<SkinInfo>().Count(), Is.EqualTo(content.HasFlag(LazerImportContent.Skins) ? 1 : 0));
                    Assert.That(r.All<BeatmapCollection>().Count(), Is.EqualTo(content.HasFlag(LazerImportContent.Collections) ? 1 : 0));
                });

                // What was left out can still be imported afterwards.
                importer.Import(osu.Library);
                Assert.That(client.Run(r => (r.All<BeatmapSetInfo>().Count(), r.All<ScoreInfo>().Count(), r.All<SkinInfo>().Count(), r.All<BeatmapCollection>().Count())), Is.EqualTo((1, 1, 1, 1)));
            });
        }

        [Test]
        public void TestCollectionsWithSameName()
        {
            run((client, _, importer) =>
            {
                var first = osu.AddSet(1, "first");
                var second = osu.AddSet(2, "second");
                osu.AddCollection("favourites", first);
                osu.Write(r => r.Add(new BeatmapCollection("favourites", r.All<BeatmapInfo>().AsEnumerable().Select(b => b.MD5Hash).ToList())));

                importer.Import(osu.Library);

                string[] expected = client.Run(r => r.All<BeatmapInfo>().AsEnumerable().Select(b => b.MD5Hash).ToArray());
                Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().BeatmapMD5Hashes.ToArray()), Is.EquivalentTo(expected));
                Assert.That(second, Is.Not.EqualTo(first));
            });
        }

        [Test]
        public void TestSecondImportOnlyAddsWhatIsNew()
        {
            run((client, _, importer) =>
            {
                var set = osu.AddSet(1, "first");
                osu.AddCollection("favourites", set);
                importer.Import(osu.Library);
                Guid[] before = client.Run(r => r.All<BeatmapSetInfo>().AsEnumerable().Select(s => s.ID).ToArray());

                var second = osu.AddSet(2, "second");
                osu.AddScore(set, "replay");
                osu.AddSkin("skin");
                osu.AddToCollection("favourites", second);

                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 1, Scores: 1, Skins: 1, Collections: 1)));
                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 1, Scores: 1, Skins: 1, Collections: 1)));

                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(2));
                Assert.That(client.Run(r => r.Find<BeatmapSetInfo>(before.Single())), Is.Not.Null);
                Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().BeatmapMD5Hashes.Count), Is.EqualTo(4));
            });
        }

        /// <summary>
        /// With the database removed or restored, there is no record of an earlier import to rely on, and the other way around.
        /// </summary>
        [TestCase("osu-import.json")]
        [TestCase(null)]
        public void TestMapsAreRecognisedWithoutRecord(string? removed)
        {
            run((client, storage, importer) =>
            {
                osu.AddSet(1, "first");
                importer.Import(osu.Library);

                if (removed != null)
                {
                    Assert.That(storage.Exists(removed), Is.True);
                    storage.Delete(removed);
                }
                else
                    File.WriteAllText(storage.GetFullPath("osu-import.json"), "{ not json");

                importer = new LazerImporter(client, storage);
                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()));
                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts()));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(1));
            });
        }

        [Test]
        public void TestUpdatedMapReplacesImportedOne()
        {
            run((client, _, importer) =>
            {
                var set = osu.AddSet(1, "first");
                osu.AddCollection("favourites", set);
                importer.Import(osu.Library);

                // A score set in scosu, on the difficulty which stays the same.
                client.Write(r =>
                {
                    var beatmap = r.All<BeatmapInfo>().AsEnumerable().Single(b => b.DifficultyName == "Easy");
                    r.Add(new ScoreInfo(beatmap, beatmap.Ruleset, new RealmUser { Username = "player" }) { TotalScore = 77 });
                });

                osu.UpdateSet(1, "Hard", "remapped");

                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts(UpdatedBeatmaps: 1, Collections: 1)));
                Assert.That(importer.Import(osu.Library).UpdatedBeatmaps, Is.EqualTo(1));

                client.Run(r =>
                {
                    var updated = r.All<BeatmapSetInfo>().Single(s => !s.DeletePending);
                    Assert.That(updated.Hash, Is.EqualTo(osu.Run(o => o.All<BeatmapSetInfo>().Single().Hash)));
                    Assert.That(updated.OnlineID, Is.EqualTo(1));
                    Assert.That(r.All<BeatmapSetInfo>().Count(s => s.OnlineID == 1), Is.EqualTo(1));

                    var score = r.All<ScoreInfo>().Single();
                    Assert.That(score.TotalScore, Is.EqualTo(77));
                    Assert.That(score.BeatmapInfo!.BeatmapSet!.ID, Is.EqualTo(updated.ID));

                    Assert.That(r.All<BeatmapCollection>().Single().BeatmapMD5Hashes, Is.EquivalentTo(updated.Beatmaps.Select(b => b.MD5Hash)));
                });

                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()));
            });
        }

        /// <summary>
        /// Downloaded or updated in scosu: nothing says osu!lazer's version is a better one.
        /// </summary>
        [Test]
        public void TestOtherVersionFromScosuIsKept()
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");
                importer.Import(osu.Library);

                client.Write(r => r.All<BeatmapSetInfo>().Single().Hash = "updated in scosu");
                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()));
                importer.Import(osu.Library);

                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Single().Hash), Is.EqualTo("updated in scosu"));
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestMapsDeletedFromScosuStayDeleted(bool restarted)
        {
            run((client, storage, importer) =>
            {
                osu.AddSet(1, "first");
                osu.AddSet(2, "second");
                importer.Import(osu.Library);

                client.Write(r => r.All<BeatmapSetInfo>().Single(s => s.OnlineID == 1).DeletePending = true);

                if (restarted)
                {
                    // Deleted maps are removed for good on the next start.
                    client.Write(r => removeSet(r, r.All<BeatmapSetInfo>().Single(s => s.DeletePending)));
                    importer = new LazerImporter(client, storage);
                }

                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts(DeletedBeatmaps: 1)));
                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts()));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count(s => !s.DeletePending)), Is.EqualTo(1));

                // An update in osu!lazer isn't a reason to bring one back either.
                osu.UpdateSet(1, "Hard", "remapped");
                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts(DeletedBeatmaps: 1)));
                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts()));

                Assert.That(importer.Import(osu.Library, includeDeleted: true).DeletedBeatmaps, Is.EqualTo(1));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count(s => !s.DeletePending)), Is.EqualTo(2));
                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()));
            });
        }

        [Test]
        public void TestOtherItemsDeletedFromScosuStayDeleted()
        {
            run((client, _, importer) =>
            {
                var set = osu.AddSet(1, "first");
                osu.AddScore(set, "replay");
                osu.AddSkin("skin");
                osu.AddCollection("favourites", set);
                importer.Import(osu.Library);

                client.Write(r =>
                {
                    r.RemoveAll<ScoreInfo>();
                    r.RemoveAll<SkinInfo>();
                    r.All<BeatmapCollection>().Single().BeatmapMD5Hashes.RemoveAt(0);
                });

                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()));
                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts()));
                Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().BeatmapMD5Hashes.Count), Is.EqualTo(1));

                client.Write(r => r.RemoveAll<BeatmapCollection>());
                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts()));
                Assert.That(client.Run(r => r.All<BeatmapCollection>().Any()), Is.False);
            });
        }

        [Test]
        public void TestMapsDeletedFromOsuAreKept()
        {
            run((client, storage, importer) =>
            {
                osu.AddSet(1, "first");
                importer.Import(osu.Library);

                osu.Write(r => r.All<BeatmapSetInfo>().Single().DeletePending = true);
                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()));

                // Including the files both games shared.
                Directory.Delete(Path.Combine(osu.Library.Path, "files"), true);
                importer.Import(osu.Library);

                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Single().DeletePending), Is.False);
                Assert.That(client.Run(r => r.All<RealmFile>().AsEnumerable().All(f => storage.Exists(Path.Combine("files", f.GetStoragePath())))), Is.True);
            });
        }

        [Test]
        public void TestDeletedAndProtectedItemsInOsuAreLeftOut()
        {
            run((client, _, importer) =>
            {
                var deleted = osu.AddSet(1, "deleted");
                osu.AddScore(deleted, "replay");
                var set = osu.AddSet(2, "played");
                osu.AddScore(set, "deleted replay");
                osu.AddSet(3, "intro");
                osu.AddSkin("argon");

                osu.Write(r =>
                {
                    r.All<BeatmapSetInfo>().Single(s => s.OnlineID == 1).DeletePending = true;
                    r.All<BeatmapSetInfo>().Single(s => s.OnlineID == 3).Protected = true;
                    r.All<SkinInfo>().Single().Protected = true;
                    r.All<ScoreInfo>().AsEnumerable().Single(s => s.BeatmapInfo!.BeatmapSet!.OnlineID == 2).DeletePending = true;
                });

                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 1)));
                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 1)));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Single().OnlineID), Is.EqualTo(2));
            });
        }

        [Test]
        public void TestSetWithMissingFileIsSkipped()
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "broken");
                osu.AddSet(2, "fine");
                File.Delete(osu.FilePath(osu.Run(r => r.All<BeatmapSetInfo>().Single(s => s.OnlineID == 1).Files.Single(f => f.Filename == "audio.mp3").File.Hash)));

                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 1, Skipped: 1)));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Single().OnlineID), Is.EqualTo(2));

                // Repaired since.
                osu.Store("audio of broken");
                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 1)));
            });
        }

        [Test]
        public void TestUnknownRuleset()
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");
                osu.AddSet(2, "tau only");
                osu.Write(r =>
                {
                    var tau = r.Add(new RulesetInfo("tau", "tau", "tau", -1) { Available = true });
                    r.All<BeatmapSetInfo>().Single(s => s.OnlineID == 1).Beatmaps[1].Ruleset = tau;
                    foreach (var b in r.All<BeatmapSetInfo>().Single(s => s.OnlineID == 2).Beatmaps)
                        b.Ruleset = tau;
                });

                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 1, Skipped: 1)));
                Assert.That(client.Run(r => r.All<BeatmapInfo>().Single().DifficultyName), Is.EqualTo("Easy"));
                Assert.That(client.Run(r => r.Find<RulesetInfo>("tau")), Is.Null);
                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()), "What can't be imported isn't new each time");
            });
        }

        /// <summary>
        /// Star ratings are only worth something along with the version of the calculator they are from.
        /// </summary>
        [TestCase(0, 5.5)]
        [TestCase(1, 5.5)]
        [TestCase(-1, -1)]
        public void TestStarRatings(int versionDifference, double expected)
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");
                osu.Write(r => r.Find<RulesetInfo>("osu")!.LastAppliedDifficultyVersion = 20 + versionDifference);
                client.Write(r => r.Find<RulesetInfo>("osu")!.LastAppliedDifficultyVersion = 20);

                importer.Import(osu.Library);
                Assert.That(client.Run(r => r.All<BeatmapInfo>().First().StarRating), Is.EqualTo(expected));
            });
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestFilesAreSharedWherePossible(bool sameDrive)
        {
            run((client, storage, _) =>
            {
                var importer = new TestImporter(client, storage) { SameDrive = sameDrive };
                osu.AddSet(1, "first");
                importer.Import(osu.Library);

                foreach (string hash in client.Run(r => r.All<RealmFile>().AsEnumerable().Select(f => f.Hash).ToArray()))
                {
                    string path = storage.GetFullPath(Path.Combine("files", new RealmFile { Hash = hash }.GetStoragePath()));
                    Assert.That(HardLinkHelper.GetFileLinkCount(path), Is.EqualTo(sameDrive ? 2 : 1));
                    Assert.That(File.ReadAllText(path).ComputeSHA2Hash(), Is.EqualTo(hash));
                }

                Assert.That(Directory.GetFiles(storage.GetFullPath("files"), "*", SearchOption.AllDirectories), Has.Length.EqualTo(client.Run(r => r.All<RealmFile>().Count())), "Nothing else may be left behind");
                Assert.That(Directory.GetFiles(Path.Combine(osu.Library.Path, "files"), "*", SearchOption.AllDirectories), Has.Length.EqualTo(osu.Run(r => r.All<RealmFile>().Count())));
            });
        }

        [Test]
        public void TestIntactFileIsNotReplacedByIncompleteOne()
        {
            run((_, storage, importer) =>
            {
                osu.AddSet(1, "first");
                string hash = "audio of first".ComputeSHA2Hash();
                string path = storage.GetFullPath(Path.Combine("files", new RealmFile { Hash = hash }.GetStoragePath()), true);

                File.WriteAllText(path, "audio of first");
                File.WriteAllText(osu.FilePath(hash), "audio");
                importer.Import(osu.Library);

                Assert.That(File.ReadAllText(path), Is.EqualTo("audio of first"));
                Assert.That(File.ReadAllText(osu.FilePath(hash)), Is.EqualTo("audio"));
            });
        }

        [Test]
        public void TestNotEnoughSpaceForCopies()
        {
            run((client, storage, _) =>
            {
                osu.AddSet(1, "first");
                var importer = new TestImporter(client, storage) { SameDrive = false, AvailableSpace = 10 };

                Assert.Throws<LazerImportException>(() => importer.Import(osu.Library));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Any()), Is.False);

                // The same drive doesn't need any.
                new TestImporter(client, storage) { AvailableSpace = 10 }.Import(osu.Library);
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Any()), Is.True);
            });
        }

        [Test]
        public void TestCancelledImportContinuesLater()
        {
            run((client, _, importer) =>
            {
                // Two batches.
                for (int i = 1; i <= 60; i++)
                    osu.AddSet(i, $"map {i}");

                int batches = 0;
                Assert.Throws<OperationCanceledException>(() => importer.Import(osu.Library, beforeBatch: () =>
                {
                    if (++batches == 2)
                        throw new OperationCanceledException();
                }));

                int imported = client.Run(r => r.All<BeatmapSetInfo>().Count());
                Assert.That(imported, Is.GreaterThan(0).And.LessThan(60));

                float last = 0;
                Assert.That(importer.Import(osu.Library, progress: p =>
                {
                    Assert.That(p, Is.GreaterThanOrEqualTo(last).And.LessThanOrEqualTo(1));
                    last = p;
                }).Beatmaps, Is.EqualTo(60 - imported));
                Assert.That(last, Is.EqualTo(1));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(60));
                Assert.That(client.Run(r => r.All<BeatmapInfo>().Count()), Is.EqualTo(120));
            });
        }

        /// <summary>
        /// A library which was shared or copied earlier has the same IDs for what may have become something else.
        /// </summary>
        [Test]
        public void TestIdsAlreadyInUse()
        {
            run((client, _, importer) =>
            {
                var id = osu.AddSet(1, "first");
                client.Write(r =>
                {
                    var set = CreateBeatmapSet(r.Find<RulesetInfo>("osu")!);
                    set.ID = id;
                    set.Hash = "other";
                    set.Beatmaps[0].ID = osu.Run(o => o.All<BeatmapInfo>().First().ID);
                    r.Add(set);
                });

                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts(Beatmaps: 1)));
                client.Run(r =>
                {
                    Assert.That(r.All<BeatmapSetInfo>().Count(), Is.EqualTo(2));
                    Assert.That(r.All<BeatmapInfo>().Count(), Is.EqualTo(6));
                    Assert.That(r.Find<BeatmapSetInfo>(id)!.Hash, Is.EqualTo("other"));
                });
            });
        }

        /// <summary>
        /// Only one map can have an online ID.
        /// </summary>
        [Test]
        public void TestOnlineIdOfDifficultyAlreadyInUse()
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");
                client.Write(r =>
                {
                    var set = CreateBeatmapSet(r.Find<RulesetInfo>("osu")!);
                    set.Hash = "copy";
                    set.Beatmaps[0].OnlineID = osu.Run(o => o.All<BeatmapInfo>().First().OnlineID);
                    r.Add(set);
                });

                importer.Import(osu.Library);
                Assert.That(client.Run(r => r.All<BeatmapInfo>().AsEnumerable().Where(b => b.OnlineID > 0).GroupBy(b => b.OnlineID).All(g => g.Count() == 1)), Is.True);
            });
        }

        [Test]
        public void TestImportWhileOsuIsRunning()
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");

                using (var running = osu.Open())
                {
                    importer.Import(osu.Library, beforeBatch: () => osu.Write(r => r.All<BeatmapSetInfo>().First().OnlineOffset++));
                    running.Refresh();
                    Assert.That(running.All<BeatmapSetInfo>().Single().OnlineOffset, Is.GreaterThan(3));
                }

                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(1));
            });
        }

        [Test]
        public void TestOlderLibrary()
        {
            run((client, _, importer) =>
            {
                using (var library = TestResources.OpenResource("official-library-52.realm"))
                using (var output = File.Create(osu.DatabasePath))
                    library.CopyTo(output);

                foreach (string hash in osu.RunDynamic(r => r.DynamicApi.All("File").ToArray().Select(f => f.DynamicApi.Get<string>("Hash")).ToArray()))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(osu.FilePath(hash))!);
                    File.WriteAllText(osu.FilePath(hash), "contents");
                }

                var result = importer.Import(osu.Library);
                Assert.That(result.Beatmaps, Is.EqualTo(1));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Single().OnlineOffset), Is.Zero);
                Assert.That(client.Run(r => r.All<BeatmapInfo>().Single().UserSettings.Offset), Is.EqualTo(12));
                Assert.That(osu.Version(), Is.EqualTo(52), "Only osu!lazer may upgrade its library");
            });
        }

        [Test]
        public void TestNewerLibrary()
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");
                osu.ChangeLayout(54, schema =>
                {
                    var set = schema["BeatmapSet"].GetBuilder();
                    set.Add(Property.Primitive("NewNumber", RealmValueType.Int));
                    schema["BeatmapSet"] = set.Build();
                });

                Assert.That(importer.Import(osu.Library).Beatmaps, Is.EqualTo(1));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(1));
                Assert.That(osu.Version(), Is.EqualTo(54));
            });
        }

        [TestCase("layout")]
        [TestCase("not a library")]
        [TestCase("missing")]
        public void TestUnreadableLibrary(string problem)
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");
                var library = osu.Library;

                switch (problem)
                {
                    case "layout":
                        osu.ChangeLayout(54, schema =>
                        {
                            var beatmap = schema["Beatmap"].GetBuilder();
                            beatmap.Remove("Hash");
                            schema["Beatmap"] = beatmap.Build();
                        });
                        break;

                    case "not a library":
                        File.WriteAllText(osu.DatabasePath, "I am a text");
                        break;

                    case "missing":
                        File.Delete(osu.DatabasePath);
                        break;
                }

                Assert.Throws<LazerImportException>(() => importer.GetChanges(library));
                Assert.Throws<LazerImportException>(() => importer.Import(library));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Any()), Is.False);
                Assert.That(File.Exists(osu.DatabasePath), Is.EqualTo(problem != "missing"), "Must not be made");
            });
        }

        [Test]
        public void TestSharedLibraryIsNotImportedIntoItself()
        {
            run((client, storage, importer) =>
            {
                var library = LazerLibrary.FromFolder(storage.GetFullPath("."))!;
                Assert.That(library.IsSameAs(storage.GetFullPath(".")), Is.True);
                Assert.That(osu.Library.IsSameAs(storage.GetFullPath(".")), Is.False);
                Assert.Throws<LazerImportException>(() => importer.Import(library));
            });
        }

        [Test]
        public void TestFolderBehindLink()
        {
            var root = Directory.CreateTempSubdirectory("osu-link-");
            Directory.CreateDirectory(Path.Combine(root.FullName, "drive", "games", "osu"));
            File.WriteAllText(Path.Combine(root.FullName, "drive", "games", "osu", "client.realm"), string.Empty);
            Directory.CreateSymbolicLink(Path.Combine(root.FullName, "link"), Path.Combine(root.FullName, "drive"));

            var library = LazerLibrary.FromFolder(Path.Combine(root.FullName, "drive", "games", "osu"))!;
            Assert.That(library.IsSameAs(Path.Combine(root.FullName, "link", "games", "osu")), Is.True);
            Assert.That(library.IsSameAs(Path.Combine(root.FullName, "link", "games")), Is.False);

            root.Delete(true);
        }

        /// <summary>
        /// osu!lazer can keep its data where scosu doesn't look for it.
        /// </summary>
        [TestCase("osu", null, null, true)]
        [TestCase("games", null, null, false)]
        [TestCase("games", "Skin = argon", null, true)]
        [TestCase("games", "Skin = argon\nScosuToken = ", null, false)]
        [TestCase("games", "Skin = argon\nScosuToken = ", "Running osu 2026.1117.0.0 on .NET 10.0.12", true)]
        [TestCase("games", "Skin = argon\nScosuToken = ", "Running scosu 2026.1227.1.0 on .NET 10.0.16", false)]
        public void TestTracesOfLazer(string name, string? settings, string? log, bool expected)
        {
            var root = Directory.CreateTempSubdirectory("osu-traces-");
            string folder = Path.Combine(root.FullName, name);
            Directory.CreateDirectory(Path.Combine(folder, "logs"));

            if (settings != null)
                File.WriteAllText(Path.Combine(folder, "game.ini"), settings);
            if (log != null)
                File.WriteAllText(Path.Combine(folder, "logs", "1.runtime.log"), $"-----\nruntime Log (LogLevel: Verbose)\n{log}\n");

            Assert.That(LazerLibrary.IsUsedByLazer(folder), Is.EqualTo(expected));
            root.Delete(true);
        }

        [Test]
        public void TestLocate()
        {
            var root = Directory.CreateTempSubdirectory("osu-locate-");
            string home = Path.Combine(root.FullName, "home");
            string moved = Path.Combine(root.FullName, "moved");
            string program = Path.Combine(root.FullName, "osulazer");
            Directory.CreateDirectory(Path.Combine(home, "osu"));
            Directory.CreateDirectory(moved);
            Directory.CreateDirectory(program);

            Assert.That(LazerLibrary.Locate(new[] { Path.Combine(home, "nowhere"), home }), Is.Null, "nothing there");

            File.WriteAllText(Path.Combine(home, "osu", "client.realm"), string.Empty);
            Assert.That(LazerLibrary.Locate(new[] { Path.Combine(home, "nowhere"), home })!.Path, Is.EqualTo(Path.Combine(home, "osu")));

            File.WriteAllText(Path.Combine(home, "osu", "storage.ini"), $"FullPath = {moved}\n");
            Assert.That(LazerLibrary.Locate(new[] { home })!.Path, Is.EqualTo(Path.Combine(home, "osu")), "the folder it was moved to is unavailable");

            File.WriteAllText(Path.Combine(moved, "client.realm"), string.Empty);
            Assert.That(LazerLibrary.Locate(new[] { home })!.Path, Is.EqualTo(moved));

            Assert.That(LazerLibrary.FromFolder(Path.Combine(home, "osu"))!.Path, Is.EqualTo(moved));
            Assert.That(LazerLibrary.FromFolder(moved)!.Path, Is.EqualTo(moved));
            Assert.That(LazerLibrary.FromFolder(Path.Combine(moved, "files"))!.Path, Is.EqualTo(moved), "one of the folders in it");
            Assert.That(LazerLibrary.FromFolder(program), Is.Null);
            Assert.That(LazerLibrary.FromFolder(Path.Combine(home, "nowhere")), Is.Null);

            root.Delete(true);
        }

        /// <summary>
        /// Left behind by a copy which was interrupted, for example.
        /// </summary>
        [Test]
        public void TestIncompleteFileIsReplaced()
        {
            run((client, storage, importer) =>
            {
                osu.AddSet(1, "first");
                string path = storage.GetFullPath(Path.Combine("files", new RealmFile { Hash = "audio of first".ComputeSHA2Hash() }.GetStoragePath()), true);
                File.WriteAllText(path, "audio");

                importer.Import(osu.Library);
                Assert.That(File.ReadAllText(path), Is.EqualTo("audio of first"));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Any()), Is.True);
            });
        }

        [TestCase(23)]
        [TestCase(25)]
        public void TestOtherFileFormat(int format)
        {
            run((_, _, importer) =>
            {
                osu.AddSet(1, "first");
                byte[] database = File.ReadAllBytes(osu.DatabasePath);
                Assert.That(database[20 + (database[23] & 1)], Is.EqualTo(24), "The version of realm uses another file format now, so LazerLibrary has to change");
                database[20] = database[21] = (byte)format;
                File.WriteAllBytes(osu.DatabasePath, database);

                Assert.Throws<LazerImportException>(() => importer.Import(osu.Library));
                Assert.That(File.ReadAllBytes(osu.DatabasePath), Is.EqualTo(database), "Must not be upgraded");
            });
        }

        /// <summary>
        /// Both stay, as in osu!lazer, but only one is linked to the online ID.
        /// </summary>
        [Test]
        public void TestTwoSetsWithSameOnlineId()
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");
                osu.AddSet(1, "second");

                for (int i = 0; i < 3; i++)
                    importer.Import(osu.Library);

                Assert.That(importer.GetChanges(osu.Library), Is.EqualTo(new LazerImportCounts()));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Where(s => !s.DeletePending).AsEnumerable().Select(s => s.OnlineID).Order().ToArray()), Is.EqualTo(new[] { -1, 1 }));
                Assert.That(client.Run(r => r.All<BeatmapInfo>().Count()), Is.EqualTo(4));
            });
        }

        [Test]
        public void TestScoresOfMissingMapAreReattached()
        {
            run((client, _, importer) =>
            {
                osu.AddSet(1, "first");
                importer.Import(osu.Library);

                client.Write(r =>
                {
                    var set = r.All<BeatmapSetInfo>().Single();
                    r.Add(new ScoreInfo(set.Beatmaps[0], set.Beatmaps[0].Ruleset, new RealmUser { Username = "player" }));
                    removeSet(r, set);
                });
                Assert.That(client.Run(r => r.All<ScoreInfo>().Single().BeatmapInfo), Is.Null);

                importer.Import(osu.Library, includeDeleted: true);
                Assert.That(client.Run(r => r.All<ScoreInfo>().Single().BeatmapInfo!.DifficultyName), Is.EqualTo("Easy"));
            });
        }

        [Test]
        public void TestScoreOnMapWhichScosuAlreadyHas()
        {
            run((client, _, importer) =>
            {
                var set = osu.AddSet(1, "first");
                client.Write(r =>
                {
                    var local = CreateBeatmapSet(r.Find<RulesetInfo>("osu")!);
                    local.Hash = "downloaded in scosu";
                    local.OnlineID = 1;
                    local.Beatmaps[0].Hash = "first Easy".ComputeSHA2Hash();
                    r.Add(local);
                });
                osu.AddScore(set, "replay");

                Assert.That(importer.Import(osu.Library), Is.EqualTo(new LazerImportCounts(Scores: 1)));
                Assert.That(client.Run(r => r.All<ScoreInfo>().Single().BeatmapInfo!.BeatmapSet!.Hash), Is.EqualTo("downloaded in scosu"));
            });
        }

        [Test]
        public void TestDeletingInScosuLeavesFilesOfOsu()
        {
            run((client, storage, importer) =>
            {
                osu.AddSet(1, "first");
                importer.Import(osu.Library);
                var before = osu.Read();

                client.Write(r => removeSet(r, r.All<BeatmapSetInfo>().Single()));
                new RealmFileStore(client, storage).Cleanup();

                Assert.That(client.Run(r => r.All<RealmFile>().Any()), Is.False);
                Assert.That(Directory.GetFiles(storage.GetFullPath("files"), "*", SearchOption.AllDirectories), Is.Empty);
                Assert.That(osu.Read(), Is.EqualTo(before));
            });
        }


        private void run(Action<RealmAccess, OsuStorage, LazerImporter> test) => RunTestWithRealm((client, storage) =>
        {
            client.Write(r =>
            {
                for (int i = 0; i < 4; i++)
                    r.Add(new RulesetInfo(new[] { "osu", "taiko", "fruits", "mania" }[i], "scosu's", string.Empty, i) { Available = true });
            });

            test(client, storage, new LazerImporter(client, storage));
        });

        private static void removeSet(Realm realm, BeatmapSetInfo set)
        {
            foreach (var beatmap in set.Beatmaps.ToArray())
            {
                realm.Remove(beatmap.Metadata);
                realm.Remove(beatmap);
            }

            realm.Remove(set);
        }

        private class TestImporter : LazerImporter
        {
            public bool SameDrive { get; init; } = true;
            public long AvailableSpace { get; init; } = long.MaxValue;

            public TestImporter(RealmAccess realm, Storage storage)
                : base(realm, storage)
            {
            }

            protected override LibraryFileTransfer CreateFileTransfer(Storage source, Storage destination, Func<IEnumerable<string>> getAllHashes) =>
                new TestFileTransfer(this, source, destination, getAllHashes);

            private class TestFileTransfer : LibraryFileTransfer
            {
                private readonly TestImporter importer;

                public TestFileTransfer(TestImporter importer, Storage source, Storage destination, Func<IEnumerable<string>> getAllHashes)
                    : base(source, destination, getAllHashes)
                {
                    this.importer = importer;
                }

                protected override bool TryLink(string original, string link) => importer.SameDrive && base.TryLink(original, link);
                protected override long GetAvailableSpace() => importer.AvailableSpace;
            }
        }
    }
}
