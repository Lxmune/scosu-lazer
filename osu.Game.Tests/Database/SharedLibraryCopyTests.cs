// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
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

namespace osu.Game.Tests.Database
{
    /// <summary>
    /// Giving scosu its own library after it shared osu!lazer's.
    /// </summary>
    [TestFixture]
    public class SharedLibraryCopyTests : RealmTest
    {
        [Test]
        public void TestEverythingIsCopied()
        {
            run((shared, storage, own) =>
            {
                int progressed = 0;
                var sharedCopy = new SharedLibraryCopy(shared, storage, own);
                sharedCopy.CopyFiles(_ => progressed++);
                Assert.That(progressed, Is.GreaterThan(0));
                sharedCopy.Finish();

                using (var copy = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                {
                    copy.Run(r =>
                    {
                        Assert.That(copy.LibraryState, Is.EqualTo(RealmLibraryState.Current));
                        Assert.That(r.All<BeatmapSetInfo>().Single().Beatmaps.Count, Is.EqualTo(4));
                        Assert.That(r.All<ScoreInfo>().Single().TotalScore, Is.EqualTo(77));
                        Assert.That(r.All<BeatmapCollection>().Single().Name, Is.EqualTo("favourites"));

                        foreach (var file in new[] { "a", "b" }.Select(contents => r.Find<RealmFile>(contents.ComputeSHA2Hash())!))
                        {
                            string path = own.GetFullPath(Path.Combine("files", file.GetStoragePath()));
                            Assert.That(File.ReadAllText(path).ComputeSHA2Hash(), Is.EqualTo(file.Hash));
                            Assert.That(HardLinkHelper.GetFileLinkCount(path), Is.EqualTo(2));
                        }
                    });

                    Assert.That(File.ReadAllText(own.GetFullPath("game.ini")), Is.EqualTo("Skin = mine"));
                    Assert.That(File.ReadAllText(own.GetFullPath("rulesets/tau.dll")), Is.EqualTo("ruleset"));

                    // The one left behind has everything as it was.
                    Assert.That(shared.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(1));
                    Assert.That(File.ReadAllText(storage.GetFullPath("game.ini")), Is.EqualTo("Skin = mine"));

                    // Both can go separate ways from here, and what gets deleted from scosu isn't seen as new in osu!lazer.
                    var importer = new LazerImporter(copy, own);
                    var library = LazerLibrary.FromFolder(storage.GetFullPath("."))!;
                    Assert.That(importer.GetChanges(library), Is.EqualTo(new LazerImportCounts()));
                    copy.Write(r => r.All<BeatmapSetInfo>().Single().DeletePending = true);
                    Assert.That(importer.GetChanges(library), Is.EqualTo(new LazerImportCounts(DeletedBeatmaps: 1)));
                    Assert.That(shared.Run(r => r.All<BeatmapSetInfo>().Single().DeletePending), Is.False);
                }

                Assert.That(Directory.GetFiles(own.GetFullPath("."), "*.tmp*", SearchOption.AllDirectories), Is.Empty);
            });
        }

        /// <summary>
        /// Scores which are yet to be sent, for instance, are only in this folder.
        /// </summary>
        [Test]
        public void TestFilesOfScosuAreCopied()
        {
            run((shared, storage, own) =>
            {
                string[] files = { "input.json", "pending-scores/12.json", "collection-sync.json", "collection-backups/before.db", "smart-picks.json" };

                foreach (string file in files)
                    File.WriteAllText(storage.GetFullPath(file, true), file);

                // From before the library was shared.
                File.WriteAllText(own.GetFullPath("smart-picks.json"), "earlier");

                copyLibrary(shared, storage, own);

                foreach (string file in files)
                {
                    Assert.That(File.ReadAllText(own.GetFullPath(file)), Is.EqualTo(file));
                    Assert.That(storage.Exists(file), Is.True);
                }
            });
        }

        /// <summary>
        /// The game stays in use while the files are copied.
        /// </summary>
        [Test]
        public void TestChangesDuringCopyAreIncluded()
        {
            run((shared, storage, own) =>
            {
                var copy = new SharedLibraryCopy(shared, storage, own);
                copy.CopyFiles();

                string hash = "new".ComputeSHA2Hash();

                shared.Write(r =>
                {
                    var file = r.Add(new RealmFile { Hash = hash });
                    File.WriteAllText(storage.GetFullPath(Path.Combine("files", file.GetStoragePath()), true), "new");

                    r.All<ScoreInfo>().Single().Files.Add(new RealmNamedFileUsage(file, "replay.osr"));
                    r.All<ScoreInfo>().Single().TotalScore = 78;
                });
                File.WriteAllText(storage.GetFullPath("game.ini"), "Skin = other");

                copy.Finish();

                using (var realm = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                    Assert.That(realm.Run(r => r.All<ScoreInfo>().Single().TotalScore), Is.EqualTo(78));

                Assert.That(File.ReadAllText(own.GetFullPath(Path.Combine("files", new RealmFile { Hash = hash }.GetStoragePath()))), Is.EqualTo("new"));
                Assert.That(File.ReadAllText(own.GetFullPath("game.ini")), Is.EqualTo("Skin = other"));
            });
        }

        /// <summary>
        /// From before the library was shared.
        /// </summary>
        [Test]
        public void TestEarlierLibraryIsKept()
        {
            run((shared, storage, own) =>
            {
                using (var earlier = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                    earlier.Write(r => r.Add(new BeatmapCollection("earlier")));

                copyLibrary(shared, storage, own);

                using (var copy = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                    Assert.That(copy.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("favourites"));

                using (var kept = new RealmAccess(own, own.GetFiles(".", "client_before_unsharing_*.realm").Single()))
                    Assert.That(kept.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("earlier"));
            });
        }

        [Test]
        public void TestCancelled()
        {
            run((shared, storage, own) =>
            {
                using (var earlier = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                    earlier.Write(r => r.Add(new BeatmapCollection("earlier")));

                Assert.Throws<OperationCanceledException>(() => new SharedLibraryCopy(shared, storage, own).CopyFiles(beforeBatch: () => throw new OperationCanceledException()));

                using (var earlier = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                    Assert.That(earlier.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("earlier"));

                // And can be done after all.
                copyLibrary(shared, storage, own);
                using (var copy = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                    Assert.That(copy.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("favourites"));
            });
        }

        [Test]
        public void TestMissingFileDoesNotStopIt()
        {
            run((shared, storage, own) =>
            {
                string missing = shared.Run(r => r.All<RealmFile>().First().GetStoragePath());
                storage.Delete(Path.Combine("files", missing));

                copyLibrary(shared, storage, own);
                using (var copy = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                    Assert.That(copy.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(1));
            });
        }

        /// <summary>
        /// The library in use is copied as it is, which is another one than osu!lazer's if scosu can't use that.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TestNewerLibrary(bool usable)
        {
            RunTestWithRealm((_, storage) =>
            {
                var expected = usable ? RealmLibraryState.Newer : RealmLibraryState.Separate;
                RealmLibraryFile.CreateNewer(storage.GetFullPath("newer.realm"), usable);

                using var root = new TemporaryDirectory();
                var own = new NativeStorage(root.Path);

                using (var shared = new RealmAccess(storage, "newer.realm"))
                {
                    Assert.That(shared.LibraryState, Is.EqualTo(expected));
                    shared.Write(r => r.Add(new BeatmapCollection("from scosu")));
                    copyLibrary(shared, storage, own);
                }

                using (var copy = new RealmAccess(own, OsuGameBase.CLIENT_DATABASE_FILENAME))
                {
                    Assert.That(copy.LibraryState, Is.EqualTo(usable ? RealmLibraryState.Newer : RealmLibraryState.Current));
                    Assert.That(copy.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("from scosu"));
                }
            });
        }

        private static void copyLibrary(RealmAccess realm, Storage shared, Storage own)
        {
            var copy = new SharedLibraryCopy(realm, shared, own);
            copy.CopyFiles();
            copy.Finish();
        }

        private void run(Action<RealmAccess, Storage, Storage> test) => RunTestWithRealm((shared, storage) =>
        {
            shared.Write(r =>
            {
                var set = CreateBeatmapSet(new RulesetInfo("osu", "osu!", string.Empty, 0) { Available = true });
                set.Hash = "set";
                r.Add(set);
                r.Add(new ScoreInfo(set.Beatmaps[0], set.Beatmaps[0].Ruleset, new RealmUser { Username = "player" }) { TotalScore = 77 });
                r.Add(new BeatmapCollection("favourites"));

                foreach (string contents in new[] { "a", "b" })
                {
                    var file = r.Add(new RealmFile { Hash = contents.ComputeSHA2Hash() });
                    File.WriteAllText(storage.GetFullPath(Path.Combine("files", file.GetStoragePath()), true), contents);
                }
            });

            File.WriteAllText(storage.GetFullPath("game.ini"), "Skin = mine");
            File.WriteAllText(storage.GetFullPath("rulesets/tau.dll", true), "ruleset");

            using var root = new TemporaryDirectory();
            test(shared, storage, new NativeStorage(root.Path));
        });

        private class TemporaryDirectory : IDisposable
        {
            public string Path { get; } = Directory.CreateTempSubdirectory("own-library-").FullName;

            public void Dispose()
            {
                try
                {
                    Directory.Delete(Path, true);
                }
                catch (IOException)
                {
                    // Realm may still hold on to its files.
                }
            }
        }
    }
}
