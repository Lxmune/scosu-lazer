// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using osu.Framework.Extensions;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.IO.Archives;
using osu.Game.Models;

namespace osu.Game.Tests.Database
{
    public class FileStoreTests : RealmTest
    {
        [Test]
        public void TestImportFile()
        {
            RunTestWithRealm((realmAccess, storage) =>
            {
                var realm = realmAccess.Realm;
                var files = new RealmFileStore(realmAccess, storage);

                var testData = new MemoryStream(new byte[] { 0, 1, 2, 3 });

                realm.Write(() => files.Add(testData, realm));

                ClassicAssert.True(files.Storage.Exists("0/05/054edec1d0211f624fed0cbca9d4f9400b0e491c43742af2c5b0abebf0c990d8"));
                ClassicAssert.True(files.Storage.Exists(realm.All<RealmFile>().First().GetStoragePath()));
            });
        }

        [Test]
        public void TestImportSameFileTwice()
        {
            RunTestWithRealm((realmAccess, storage) =>
            {
                var realm = realmAccess.Realm;
                var files = new RealmFileStore(realmAccess, storage);

                var testData = new MemoryStream(new byte[] { 0, 1, 2, 3 });

                realm.Write(() => files.Add(testData, realm));
                realm.Write(() => files.Add(testData, realm));

                ClassicAssert.AreEqual(1, realm.All<RealmFile>().Count());
            });
        }

        [Test]
        public void TestDontPurgeReferenced()
        {
            RunTestWithRealm((realmAccess, storage) =>
            {
                var realm = realmAccess.Realm;
                var files = new RealmFileStore(realmAccess, storage);

                var file = realm.Write(() => files.Add(new MemoryStream(new byte[] { 0, 1, 2, 3 }), realm));

                var timer = new Stopwatch();
                timer.Start();

                realm.Write(() =>
                {
                    // attach the file to an arbitrary beatmap
                    var beatmapSet = CreateBeatmapSet(CreateRuleset());

                    beatmapSet.Files.Add(new RealmNamedFileUsage(file, "arbitrary.resource"));

                    realm.Add(beatmapSet);
                });

                Logger.Log($"Import complete at {timer.ElapsedMilliseconds}");

                string path = file.GetStoragePath();

                ClassicAssert.True(realm.All<RealmFile>().Any());
                ClassicAssert.True(files.Storage.Exists(path));

                files.Cleanup();
                Logger.Log($"Cleanup complete at {timer.ElapsedMilliseconds}");

                ClassicAssert.True(realm.All<RealmFile>().Any());
                ClassicAssert.True(file.IsValid);
                ClassicAssert.True(files.Storage.Exists(path));
            });
        }

        [Test]
        public void TestPurgeUnreferenced()
        {
            RunTestWithRealm((realmAccess, storage) =>
            {
                var realm = realmAccess.Realm;
                var files = new RealmFileStore(realmAccess, storage);

                var file = realm.Write(() => files.Add(new MemoryStream(new byte[] { 0, 1, 2, 3 }), realm));

                string path = file.GetStoragePath();

                ClassicAssert.True(realm.All<RealmFile>().Any());
                ClassicAssert.True(files.Storage.Exists(path));

                files.Cleanup();

                ClassicAssert.False(realm.All<RealmFile>().Any());
                ClassicAssert.False(file.IsValid);
                ClassicAssert.False(files.Storage.Exists(path));
            });
        }

        /// <summary>
        /// Looking for unreferenced files reads the backlinks of every file in the library, which can take minutes on a slow drive.
        /// It must not hold up opening the database.
        /// </summary>
        [Test]
        public void TestOpeningDatabaseDoesNotPurge()
        {
            RunTestWithRealm((realmAccess, storage) =>
            {
                var realm = realmAccess.Realm;
                var files = new RealmFileStore(realmAccess, storage);

                var file = realm.Write(() => files.Add(new MemoryStream(new byte[] { 0, 1, 2, 3 }), realm));
                string path = file.GetStoragePath();

                using (var reopened = new RealmAccess(storage, realmAccess.Filename))
                    Assert.That(reopened.Run(r => r.All<RealmFile>().Count()), Is.EqualTo(1));

                Assert.That(files.Storage.Exists(path), Is.True);
            });
        }

        /// <summary>
        /// More files than are inspected or deleted in one batch.
        /// </summary>
        [Test]
        public void TestPurgeManyUnreferenced()
        {
            RunTestWithRealm((realmAccess, storage) =>
            {
                const int count = 5000;

                var realm = realmAccess.Realm;
                var files = new RealmFileStore(realmAccess, storage);

                realm.Write(() =>
                {
                    var beatmapSet = CreateBeatmapSet(CreateRuleset());
                    beatmapSet.Files.Clear();

                    for (int i = 0; i < count; i++)
                    {
                        var file = realm.Add(new RealmFile { Hash = $"file {i}".ComputeSHA2Hash() });

                        if (i % 10 != 0)
                            beatmapSet.Files.Add(new RealmNamedFileUsage(file, $"{i}.wav"));
                    }

                    realm.Add(beatmapSet);
                });

                files.Cleanup();

                Assert.That(realm.All<RealmFile>().Count(), Is.EqualTo(count - count / 10));
                Assert.That(realm.All<RealmFile>().AsEnumerable().All(f => f.BacklinksCount == 1), Is.True);
            });
        }

        /// <summary>
        /// An import picks up files already in the store well before it references them from the imported model.
        /// </summary>
        [Test]
        public void TestPurgeDuringImportKeepsFiles()
        {
            RunTestWithRealm((realmAccess, storage) =>
            {
                var files = new RealmFileStore(realmAccess, storage);
                byte[] audio = { 0, 1, 2, 3 };

                realmAccess.Realm.Write(realm =>
                {
                    realm.Add(CreateRuleset());
                    files.Add(new MemoryStream(audio), realm);
                });

                string path = realmAccess.Realm.All<RealmFile>().Single().GetStoragePath();

                using var archive = new CallbackArchiveReader(new Dictionary<string, byte[]>
                {
                    ["audio.mp3"] = audio,
                    ["test.osu"] = Encoding.UTF8.GetBytes("osu file format v14\n\n[General]\nAudioFilename: audio.mp3\n\n[Metadata]\nTitle:test\nVersion:test\n\n[HitObjects]\n256,192,1000,1,0\n"),
                })
                {
                    // At this point `audio.mp3` has been matched to the existing, still unreferenced file.
                    BeforeRead = filename =>
                    {
                        if (filename == "test.osu")
                            runOnThread(() => files.Cleanup());
                    }
                };

                runOnThread(() => new BeatmapImporter(storage, realmAccess).ImportModel(new BeatmapSetInfo(), archive));

                realmAccess.Realm.Refresh();
                var set = realmAccess.Realm.All<BeatmapSetInfo>().Single();

                Assert.That(set.Files.Select(f => f.Filename), Is.EquivalentTo(new[] { "audio.mp3", "test.osu" }));
                Assert.That(files.Storage.Exists(path), Is.True);

                files.Cleanup();
                Assert.That(realmAccess.Realm.All<RealmFile>().Count(), Is.EqualTo(2));
                Assert.That(files.Storage.Exists(path), Is.True);
            });

            static void runOnThread(Action action) => Task.Factory.StartNew(action, TaskCreationOptions.LongRunning).WaitSafely();
        }

        private class CallbackArchiveReader : ArchiveReader
        {
            public required Action<string> BeforeRead { get; init; }

            private readonly Dictionary<string, byte[]> contents;

            public CallbackArchiveReader(Dictionary<string, byte[]> contents)
                : base("test.osz")
            {
                this.contents = contents;
            }

            public override Stream GetStream(string name)
            {
                BeforeRead(name);
                return new MemoryStream(contents[name]);
            }

            public override IEnumerable<string> Filenames => contents.Keys;

            public override void Dispose()
            {
            }
        }
    }
}
