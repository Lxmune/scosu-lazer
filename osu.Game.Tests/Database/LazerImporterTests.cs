// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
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
        private OsuLibrary osu = null!;

        [SetUp]
        public void SetUp() => osu = new OsuLibrary();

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
                        Assert.That(describe(r, table), Is.EquivalentTo(osu.Run(o => describe(o, table).ToArray())), table);

                    Assert.That(describe(r, "Score", "OnlineID", "LegacyOnlineID"), Is.EquivalentTo(osu.Run(o => describe(o, "Score", "OnlineID", "LegacyOnlineID").ToArray())));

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
                for (int i = 1; i <= 250; i++)
                    osu.AddSet(i, $"map {i}");

                using var cancellation = new CancellationTokenSource();
                int batches = 0;
                Assert.Throws<OperationCanceledException>(() => importer.Import(osu.Library, beforeBatch: () =>
                {
                    if (++batches == 2)
                        cancellation.Cancel();
                }, cancellationToken: cancellation.Token));

                int imported = client.Run(r => r.All<BeatmapSetInfo>().Count());
                Assert.That(imported, Is.GreaterThan(0).And.LessThan(250));

                float last = 0;
                Assert.That(importer.Import(osu.Library, progress: p =>
                {
                    Assert.That(p, Is.GreaterThanOrEqualTo(last).And.LessThanOrEqualTo(1));
                    last = p;
                }).Beatmaps, Is.EqualTo(250 - imported));
                Assert.That(last, Is.EqualTo(1));
                Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(250));
                Assert.That(client.Run(r => r.All<BeatmapInfo>().Count()), Is.EqualTo(500));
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

        /// <summary>
        /// Every item of a table with everything in it, linked items included.
        /// </summary>
        private static IEnumerable<string> describe(Realm realm, string table, params string[] except)
        {
            return realm.DynamicApi.All(table).ToArray().Select(o => item(o, 0));

            string item(IRealmObjectBase o, int depth) => string.Join(", ", o.ObjectSchema!.Where(p => p.LinkOriginPropertyName == null && !except.Contains(p.Name)).OrderBy(p => p.Name, StringComparer.Ordinal).Select(p =>
                $"{p.Name}={(p.Type.HasFlag(PropertyType.Array) ? string.Join(";", o.DynamicApi.GetList<RealmValue>(p.Name).Select(v => value(v, depth))) : value(o.DynamicApi.Get<RealmValue>(p.Name), depth))}"));

            string value(RealmValue v, int depth)
            {
                if (v.Type != RealmValueType.Object)
                    return v.ToString();

                var o = v.AsIRealmObject();

                switch (o.ObjectSchema!.Name)
                {
                    case "Ruleset":
                        return o.DynamicApi.Get<string>("ShortName");

                    case "File":
                        return o.DynamicApi.Get<string>("Hash");

                    case "Beatmap":
                    case "BeatmapSet":
                        return o.DynamicApi.Get<Guid>("ID").ToString();

                    default:
                        return $"({item(o, depth + 1)})";
                }
            }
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

        /// <summary>
        /// osu!lazer's data folder.
        /// </summary>
        private class OsuLibrary : IDisposable
        {
            private readonly string path = Directory.CreateTempSubdirectory("osu-library-").FullName;

            public LazerLibrary Library => LazerLibrary.FromFolder(path)!;

            public string DatabasePath => Path.Combine(path, "client.realm");

            private RealmConfiguration configuration => new RealmConfiguration(DatabasePath) { SchemaVersion = 53 };

            public OsuLibrary()
            {
                // As well as what isn't on scosu's side yet.
                Write(r => r.Add(new RulesetInfo("osu", "osu!'s", "elsewhere", 0) { Available = true }));
            }

            public Realm Open() => open(configuration);

            /// <summary>
            /// Realm sends its notifications through the context of the thread. NUnit's runs them on any other thread, where realm crashes.
            /// </summary>
            private static Realm open(RealmConfiguration configuration)
            {
                var context = SynchronizationContext.Current;
                SynchronizationContext.SetSynchronizationContext(null);

                try
                {
                    return Realm.GetInstance(configuration);
                }
                finally
                {
                    SynchronizationContext.SetSynchronizationContext(context);
                }
            }

            public T Run<T>(Func<Realm, T> action)
            {
                using var realm = Open();
                return action(realm);
            }

            public T RunDynamic<T>(Func<Realm, T> action)
            {
                using var realm = open(new RealmConfiguration(DatabasePath) { IsDynamic = true });
                return action(realm);
            }

            public void Write(Action<Realm> action)
            {
                using var realm = Open();
                realm.Write(() => action(realm));
            }

            public string FilePath(string hash) => Path.Combine(path, "files", new RealmFile { Hash = hash }.GetStoragePath());

            public string Store(string contents)
            {
                string hash = contents.ComputeSHA2Hash();
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath(hash))!);
                File.WriteAllText(FilePath(hash), contents);
                return hash;
            }

            private RealmNamedFileUsage file(Realm realm, string name, string contents)
            {
                string hash = Store(contents);
                return new RealmNamedFileUsage(realm.Find<RealmFile>(hash) ?? realm.Add(new RealmFile { Hash = hash }), name);
            }

            /// <summary>
            /// Adds a set with an easy and a hard difficulty, with something other than the default for every field.
            /// </summary>
            public Guid AddSet(int onlineId, string title)
            {
                Guid id = Guid.Empty;

                Write(r =>
                {
                    var set = new BeatmapSetInfo
                    {
                        OnlineID = onlineId,
                        DateAdded = new DateTimeOffset(2020, 1, 1 + onlineId % 28, 0, 0, 0, TimeSpan.Zero),
                        DateRanked = new DateTimeOffset(2019, 1, 1, 0, 0, 0, TimeSpan.Zero),
                        DateSubmitted = new DateTimeOffset(2018, 1, 1, 0, 0, 0, TimeSpan.Zero),
                        Status = BeatmapOnlineStatus.Ranked,
                        OnlineOffset = 3,
                    };

                    set.Files.Add(file(r, "audio.mp3", $"audio of {title}"));
                    set.Files.Add(file(r, "sb/shared.png", "in every set"));

                    foreach (string difficulty in new[] { "Easy", "Hard" })
                    {
                        string contents = $"{title} {difficulty}";
                        set.Files.Add(file(r, $"{difficulty}.osu", contents));

                        var beatmap = new BeatmapInfo(r.Find<RulesetInfo>("osu"), new BeatmapDifficulty { ApproachRate = 9.5f, CircleSize = 4, SliderMultiplier = 1.8 },
                            new BeatmapMetadata(new RealmUser { Username = "mapper", OnlineID = 7, CountryString = "FR" })
                            {
                                Title = title, TitleUnicode = $"{title} é", Artist = "artist", ArtistUnicode = "ártist", Source = "source", Tags = "a b",
                                PreviewTime = 1234, AudioFile = "audio.mp3", BackgroundFile = "sb/shared.png", UserTags = { "aim", "tech" }
                            })
                        {
                            BeatmapSet = set,
                            DifficultyName = difficulty,
                            OnlineID = onlineId * 10 + (difficulty == "Easy" ? 1 : 2),
                            Hash = contents.ComputeSHA2Hash(),
                            MD5Hash = contents.ComputeMD5Hash(),
                            OnlineMD5Hash = contents.ComputeMD5Hash(),
                            Status = BeatmapOnlineStatus.Ranked,
                            StarRating = 5.5,
                            BPM = 180,
                            Length = 90000,
                            Hidden = difficulty == "Hard",
                            TotalObjectCount = 500,
                            EndTimeObjectCount = 40,
                            LastPlayed = new DateTimeOffset(2021, 1, 1, 0, 0, 0, TimeSpan.Zero),
                            LastOnlineUpdate = new DateTimeOffset(2021, 2, 1, 0, 0, 0, TimeSpan.Zero),
                            LastLocalUpdate = new DateTimeOffset(2021, 3, 1, 0, 0, 0, TimeSpan.Zero),
                            BeatDivisor = 6,
                            EditorTimestamp = 12.5,
                        };
                        beatmap.UserSettings.Offset = -12;
                        set.Beatmaps.Add(beatmap);
                    }

                    set.Hash = hashOf(set);
                    id = set.ID;
                    r.Add(set);
                });

                return id;
            }

            private static string hashOf(BeatmapSetInfo set) => string.Concat(set.Beatmaps.Select(b => b.Hash)).ComputeSHA2Hash();

            /// <summary>
            /// Replaces a set, as osu!lazer does for an update.
            /// </summary>
            public void UpdateSet(int onlineId, string difficulty, string contents)
            {
                Write(r =>
                {
                    var set = r.All<BeatmapSetInfo>().Single(s => s.OnlineID == onlineId);
                    var beatmap = set.Beatmaps.Single(b => b.DifficultyName == difficulty);
                    string previous = beatmap.MD5Hash;

                    set.Files.Remove(set.Files.Single(f => f.Filename == $"{difficulty}.osu"));
                    set.Files.Add(file(r, $"{difficulty}.osu", contents));
                    beatmap.Hash = contents.ComputeSHA2Hash();
                    beatmap.MD5Hash = beatmap.OnlineMD5Hash = contents.ComputeMD5Hash();
                    beatmap.TransferCollectionReferences(r, previous);
                    set.Hash = hashOf(set);
                });
            }

            public void AddScore(Guid set, string replay) => Write(r =>
            {
                var beatmap = r.Find<BeatmapSetInfo>(set)!.Beatmaps[0];
                r.Add(new ScoreInfo(beatmap, beatmap.Ruleset, new RealmUser { Username = "player", OnlineID = 1234, CountryString = "FR" })
                {
                    TotalScore = 987654, TotalScoreWithoutMods = 900000, MaxCombo = 321, Accuracy = 0.98, OnlineID = 5, LegacyOnlineID = 6, PP = 123.4, ClientVersion = "2026.1215.0",
                    Date = new DateTimeOffset(2022, 1, 1, 0, 0, 0, TimeSpan.Zero), ModsJson = @"[{""acronym"":""HD""}]", StatisticsJson = @"{""great"":300}", MaximumStatisticsJson = @"{""great"":310}",
                    Rank = ScoreRank.S, Hash = replay.ComputeSHA2Hash(), LegacyTotalScore = 11, IsLegacyScore = true, Combo = 7,
                    Pauses = { 100, 2000 },
                    Files = { file(r, "replay.osr", replay) },
                });
            });

            public void AddSkin(string name) => Write(r => r.Add(new SkinInfo(name, "creator", typeof(LegacySkin).AssemblyQualifiedName)
            {
                Hash = name.ComputeSHA2Hash(),
                Files = { file(r, "skin.ini", $"[General] {name}"), file(r, "cursor.png", "cursor") },
            }));

            public void AddCollection(string name, Guid set) => Write(r => r.Add(new BeatmapCollection(name, r.Find<BeatmapSetInfo>(set)!.Beatmaps.Select(b => b.MD5Hash).ToList())
            {
                LastModified = new DateTimeOffset(2023, 1, 1, 0, 0, 0, TimeSpan.Zero)
            }));

            public void AddToCollection(string name, Guid set) => Write(r =>
            {
                foreach (var beatmap in r.Find<BeatmapSetInfo>(set)!.Beatmaps)
                    r.All<BeatmapCollection>().Single(c => c.Name == name).BeatmapMD5Hashes.Add(beatmap.MD5Hash);
            });

            public void ChangeLayout(ulong version, Action<RealmSchema.Builder> change)
            {
                var changed = new RealmConfiguration(DatabasePath) { SchemaVersion = version };
                var schema = changed.Schema.GetBuilder();
                change(schema);
                changed.Schema = schema.Build();
                open(changed).Dispose();
            }

            /// <summary>
            /// Everything in the library, and the files in its folder.
            /// </summary>
            public string[] Read() => RunDynamic(r => r.Schema.Where(t => t.BaseType == ObjectSchema.ObjectType.RealmObject).OrderBy(t => t.Name, StringComparer.Ordinal)
                                                       .SelectMany(t => describe(r, t.Name)).ToArray())
                                      .Concat(Directory.GetFiles(Path.Combine(path, "files"), "*", SearchOption.AllDirectories).Order().Select(f => $"{f} {Convert.ToHexString(File.ReadAllBytes(f))}"))
                                      .ToArray();

            public ulong Version()
            {
                string copy = Path.Combine(path, "version.realm");
                File.Copy(DatabasePath, copy);
                var error = Assert.Throws<Realms.Exceptions.RealmException>(() => open(new RealmConfiguration(copy) { SchemaVersion = 1 }).Dispose())!;
                return ulong.Parse(System.Text.RegularExpressions.Regex.Match(error.Message, @"last set version (\d+)").Groups[1].Value);
            }

            public void Dispose()
            {
                try
                {
                    Directory.Delete(path, true);
                }
                catch (IOException)
                {
                    // Realm may still hold on to its files.
                }
            }
        }
    }
}
