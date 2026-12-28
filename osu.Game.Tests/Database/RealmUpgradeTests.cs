// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.Models;
using osu.Game.Scoring;
using osu.Game.Tests.Resources;
using Realms;

namespace osu.Game.Tests.Database
{
    /// <summary>
    /// A library from before the version scosu uses is backed up first, or left alone if osu!lazer uses it too.
    /// </summary>
    [TestFixture]
    public class RealmUpgradeTests : RealmTest
    {
        private const string filename = "shared.realm";
        private const string own_filename = "shared_scosu_copy.realm";
        private const string set_aside_filename = "shared_newer_version.realm";

        [Test]
        public void TestBackedUpBeforeUpgrade()
        {
            RunTestWithRealm((_, storage) =>
            {
                copyLibrary52(storage, filename);

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.HasOwnCopy, Is.False);
                    client.Write(r => r.All<BeatmapCollection>().Single().Name = "changed");
                }

                Assert.That(version(storage, filename), Is.EqualTo(53));

                string backup = backups(storage).Single();
                Assert.That(backup, Does.StartWith("shared_v52_before_update_"));
                assertOriginal(storage, backup);

                using (new RealmAccess(storage, filename))
                {
                }

                Assert.That(backups(storage), Is.EqualTo(new[] { backup }), "Only an upgrade needs one");
            });
        }

        [Test]
        public void TestNothingToBackUp()
        {
            RunTestWithRealm((_, storage) =>
            {
                using (new RealmAccess(storage, filename))
                {
                }

                using (new RealmAccess(storage, filename, sharedWithLazer: true))
                {
                }

                Assert.That(backups(storage), Is.Empty);
            });
        }

        [Test]
        public void TestNotUpgradedWithoutBackup()
        {
            RunTestWithRealm((_, storage) =>
            {
                copyLibrary52(storage, filename);

                // Nothing can be written there.
                string unwritable = storage.GetFullPath("shared_before_update.realm.tmp");
                Directory.CreateDirectory(unwritable);

                Assert.Throws<IOException>(() => _ = new RealmAccess(storage, filename));

                assertOriginal(storage, filename);
                Assert.That(backups(storage), Is.Empty, "An unfinished copy must not be taken for a backup");

                Directory.Delete(unwritable);
                using (var client = new RealmAccess(storage, filename))
                    Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(1));
            });
        }

        /// <summary>
        /// osu!lazer may not be able to use it after an upgrade, so scosu upgrades its own copy, and stays with it.
        /// </summary>
        [Test]
        public void TestOutdatedSharedLibraryIsLeftAlone()
        {
            RunTestWithRealm((_, storage) =>
            {
                copyLibrary52(storage, filename);

                Guid set;
                using (var realm = RealmLibraryFile.Open(new RealmConfiguration(storage.GetFullPath(filename)) { IsDynamic = true }))
                    set = realm.DynamicApi.All("BeatmapSet").Single().DynamicApi.Get<Guid>("ID");
                File.WriteAllText(storage.GetFullPath("shared.online-offsets.json"), $@"{{""{set}"":-29}}");

                string unused;

                using (var client = new RealmAccess(storage, filename, sharedWithLazer: true))
                {
                    Assert.That(client.HasOwnCopy, Is.True);
                    Assert.That(client.OwnCopyIsNew, Is.True);
                    Assert.That(client.LibraryState, Is.EqualTo(RealmLibraryState.Current));
                    Assert.That(client.Filename, Is.EqualTo(own_filename));

                    client.Run(r =>
                    {
                        Assert.That(r.All<BeatmapSetInfo>().Single().OnlineOffset, Is.EqualTo(-29));
                        Assert.That(r.All<BeatmapInfo>().Single().UserSettings.Offset, Is.EqualTo(12));
                        Assert.That(r.All<ScoreInfo>().Single().TotalScore, Is.EqualTo(123));
                    });
                    client.Write(r => r.All<BeatmapCollection>().Single().Name = "changed in scosu");

                    // The copy can't tell whether osu!lazer uses a file.
                    var files = new RealmFileStore(client, storage);
                    unused = client.Write(r => files.Add(new MemoryStream(new byte[] { 1, 2, 3 }), r).Hash);
                    files.Cleanup();
                }

                Assert.That(storage.Exists(Path.Combine("files", new RealmFile { Hash = unused }.GetStoragePath())), Is.True);
                assertOriginal(storage, filename);
                Assert.That(version(storage, own_filename), Is.EqualTo(53));
                Assert.That(backups(storage), Is.Empty, "osu!lazer's is still there");
                Assert.That(storage.GetFiles(".", "*.tmp*"), Is.Empty);

                assertOwnCopyInUse();

                // osu!lazer updates its own later on. What was done in scosu since is only in the copy.
                using (new RealmAccess(storage, filename))
                {
                }

                assertOwnCopyInUse();

                void assertOwnCopyInUse()
                {
                    using var client = new RealmAccess(storage, filename, sharedWithLazer: true);
                    Assert.That(client.HasOwnCopy, Is.True);
                    Assert.That(client.OwnCopyIsNew, Is.False);
                    Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("changed in scosu"));
                }
            });
        }

        [Test]
        public void TestCurrentSharedLibraryStaysShared()
        {
            RunTestWithRealm((_, storage) =>
            {
                using (var client = new RealmAccess(storage, filename))
                    client.Write(r => r.Add(new BeatmapCollection("shared")));

                using (var client = new RealmAccess(storage, filename, sharedWithLazer: true))
                {
                    Assert.That(client.HasOwnCopy, Is.False);
                    Assert.That(client.Filename, Is.EqualTo(filename));
                    Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("shared"));
                }

                Assert.That(storage.Exists(own_filename), Is.False);
            });
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestNewerSharedLibrary(bool usable)
        {
            RunTestWithRealm((_, storage) =>
            {
                RealmLibraryFile.CreateNewer(storage.GetFullPath(filename), usable);

                using var client = new RealmAccess(storage, filename, sharedWithLazer: true);
                Assert.That(client.HasOwnCopy, Is.False);
                Assert.That(client.LibraryState, Is.EqualTo(usable ? RealmLibraryState.Newer : RealmLibraryState.Separate));
            });
        }

        /// <summary>
        /// scosu itself used to take shared libraries back to version 52, whichever osu!lazer they were from.
        /// </summary>
        [TestCase("Running osu 2026.1215.0.0 on .NET 10.0.12", "Running osu 2026.1117.0.0 on .NET 10.0.12", false)]
        [TestCase("Running osu 2026.1117.0.0 on .NET 10.0.12", "Running osu 2026.1215.0.0 on .NET 10.0.12", true)]
        [TestCase("Running scosu 2026.1227.1.0 on .NET 10.0.16", "Running osu 2026.1204.0.0 on .NET 10.0.12", false)]
        [TestCase("Running scosu 2026.1227.1.0 on .NET 10.0.16", null, true)]
        public void TestStaysSharedWithCurrentLazer(string lastLog, string? earlierLog, bool ownCopy)
        {
            RunTestWithRealm((_, storage) =>
            {
                copyLibrary52(storage, filename);
                addLog(storage, "2.runtime.log", lastLog, 1);
                if (earlierLog != null)
                    addLog(storage, "1.runtime.log", earlierLog, 2);

                using var client = new RealmAccess(storage, filename, sharedWithLazer: true);
                Assert.That(client.HasOwnCopy, Is.EqualTo(ownCopy));
                Assert.That(client.IsSharedWithLazer, Is.True);
                Assert.That(backups(storage), Has.Length.EqualTo(ownCopy ? 0 : 1));
                Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("col"));
            });

            static void addLog(Storage storage, string name, string line, int hoursAgo)
            {
                string path = storage.GetFullPath($"logs/{name}", true);
                File.WriteAllLines(path, new[] { "----------", "runtime Log (LogLevel: Verbose)", line });
                File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-hoursAgo));
            }
        }

        /// <summary>
        /// What was done in scosu since is only in its copy, whether osu!lazer can still be found or not.
        /// </summary>
        [Test]
        public void TestOwnCopyIsKeptWithoutLazer()
        {
            RunTestWithRealm((_, storage) =>
            {
                copyLibrary52(storage, filename);

                using (var client = new RealmAccess(storage, filename, sharedWithLazer: true))
                    client.Write(r => r.All<BeatmapCollection>().Single().Name = "changed in scosu");

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.HasOwnCopy, Is.True);
                    Assert.That(client.IsSharedWithLazer, Is.True, "Its files are still those of osu!lazer");
                    Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo("changed in scosu"));
                }

                assertOriginal(storage, filename);
            });
        }

        /// <summary>
        /// osu!lazer can upgrade the library of an older scosu first, which knows nothing about the offsets scosu kept next to it.
        /// </summary>
        [Test]
        public void TestOnlineOffsetsAfterUpgradeByLazer()
        {
            RunTestWithRealm((_, storage) =>
            {
                Guid missing = Guid.Empty;
                Guid known = Guid.Empty;

                using (var realm = RealmLibraryFile.Open(new RealmConfiguration(storage.GetFullPath(filename)) { SchemaVersion = 53 }))
                {
                    var ruleset = CreateRuleset();
                    var first = CreateBeatmapSet(ruleset);
                    var second = CreateBeatmapSet(ruleset);
                    second.OnlineOffset = 7;
                    realm.Write(() => realm.Add(new[] { first, second }));
                    missing = first.ID;
                    known = second.ID;
                }

                File.WriteAllText(storage.GetFullPath("shared.online-offsets.json"), $@"{{""{missing}"":-29,""{known}"":-30}}");

                using (var client = new RealmAccess(storage, filename))
                {
                    Assert.That(client.Run(r => r.Find<BeatmapSetInfo>(missing)!.OnlineOffset), Is.EqualTo(-29));
                    Assert.That(client.Run(r => r.Find<BeatmapSetInfo>(known)!.OnlineOffset), Is.EqualTo(7));
                    client.Write(r => r.Find<BeatmapSetInfo>(missing)!.OnlineOffset = 0);
                }

                using (var client = new RealmAccess(storage, filename))
                    Assert.That(client.Run(r => r.Find<BeatmapSetInfo>(missing)!.OnlineOffset), Is.Zero, "Only once");
            });
        }

        [Test]
        public void TestDamagedLibrarySetAside()
        {
            RunTestWithRealm((_, storage) =>
            {
                using (new RealmAccess(storage, filename))
                {
                }

                File.WriteAllText(storage.GetFullPath(set_aside_filename), new string('x', 10000));

                using (new RealmAccess(storage, filename))
                {
                }

                Assert.That(storage.Exists(set_aside_filename), Is.True);
            });
        }

        /// <summary>
        /// An outdated osu!lazer has set the actual library aside and started over. It takes it back itself once it's updated, so that one stays too.
        /// </summary>
        [TestCase("empty")]
        [TestCase("one collection since")]
        [TestCase("as many")]
        public void TestLibrarySetAsideByOutdatedLazer(string library)
        {
            RunTestWithRealm((_, storage) =>
            {
                copyLibrary52(storage, set_aside_filename);
                copyLibrary52(storage, filename);

                using (var realm = RealmLibraryFile.Open(new RealmConfiguration(storage.GetFullPath(filename)) { IsDynamic = true }))
                {
                    realm.Write(() =>
                    {
                        foreach (var table in realm.Schema.Where(t => t.BaseType == Realms.Schema.ObjectSchema.ObjectType.RealmObject).ToArray())
                        {
                            if (library == "empty" || (library == "one collection since" && table.Name != "BeatmapCollection"))
                                realm.DynamicApi.RemoveAll(table.Name);
                        }

                        if (library != "empty")
                            realm.DynamicApi.All("BeatmapCollection").Single().DynamicApi.Set("Name", "since then");
                    });
                }

                using (var client = new RealmAccess(storage, filename, sharedWithLazer: true))
                {
                    Assert.That(client.HasOwnCopy, Is.True);
                    Assert.That(client.Run(r => r.All<BeatmapCollection>().Single().Name), Is.EqualTo(library == "as many" ? "since then" : "col"));
                    Assert.That(client.Run(r => r.All<BeatmapSetInfo>().Count()), Is.EqualTo(1));
                }

                assertOriginal(storage, set_aside_filename);
                Assert.That(version(storage, filename), Is.EqualTo(52));
            });
        }

        [Test]
        public void TestSharedLibraryIsLeftAloneWithoutCopy()
        {
            RunTestWithRealm((_, storage) =>
            {
                copyLibrary52(storage, filename);

                // Nothing can be written there.
                Directory.CreateDirectory(storage.GetFullPath($"{own_filename}.tmp"));

                Assert.Throws<IOException>(() => _ = new RealmAccess(storage, filename, sharedWithLazer: true));
                assertOriginal(storage, filename);
                Assert.That(storage.Exists(own_filename), Is.False);
            });
        }

        private static ulong version(Storage storage, string name) => RealmLibraryFile.GetVersion(storage.GetFullPath(name));

        private static string[] backups(Storage storage) => storage.GetFiles(".", "*_before_update*").Select(f => Path.GetFileName(f)!)
                                                                      // Realm makes these when the test reads one.
                                                                      .Where(f => !f.EndsWith(".lock", StringComparison.Ordinal) && !f.EndsWith(".note", StringComparison.Ordinal)).ToArray();

        private static void assertOriginal(Storage storage, string name)
        {
            Assert.That(version(storage, name), Is.EqualTo(52));
            using var realm = RealmLibraryFile.Open(new RealmConfiguration(storage.GetFullPath(name)) { IsDynamic = true });
            Assert.That(realm.DynamicApi.All("BeatmapCollection").Single().DynamicApi.Get<string>("Name"), Is.EqualTo("col"));
            Assert.That(realm.DynamicApi.All("BeatmapSet").Count(), Is.EqualTo(1));
            Assert.That(realm.DynamicApi.All("Score").Count(), Is.EqualTo(1));
        }

        private static void copyLibrary52(Storage storage, string target)
        {
            using var library = TestResources.OpenResource("official-library-52.realm");
            using var output = storage.CreateFileSafely(target);
            library.CopyTo(output);
        }
    }
}
