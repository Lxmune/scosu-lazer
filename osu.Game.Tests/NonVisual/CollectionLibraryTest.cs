// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Game.Collections;
using osu.Game.Collections.Sync;
using osu.Game.Collections.Transfer;
using osu.Game.Database;
using osu.Game.Online.API.Requests;
using osu.Game.Tests.Database;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class CollectionLibraryTest : RealmTest
    {
        private static string hash(long id) => FakeCollectionServer.Hash(id);

        private static string[] hashes(params long[] ids) => ids.Select(hash).ToArray();

        private static Guid addLocal(RealmAccess realm, string name, params string[] maps)
            => realm.Run(r => r.Write(() => r.Add(new BeatmapCollection(name, maps.ToList())).ID));

        private void run(Func<CollectionLibrary, FakeCollectionServer, RealmAccess, Storage, Task> test, [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
            => RunTestWithRealmAsync(async (realm, storage) =>
            {
                var server = new FakeCollectionServer();
                await test(new CollectionLibrary(realm, storage, server), server, realm, storage);
            }, caller);

        // NUnit's asynchronous constraints block the thread, which deadlocks inside the test host.
        private static async Task expectConflict(Func<Task> action)
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (CollectionSyncConflictException)
            {
                return;
            }

            Assert.Fail("Expected a sync conflict.");
        }

        private static async Task<TException> expect<TException>(Func<Task> action)
            where TException : Exception
        {
            try
            {
                await action().ConfigureAwait(false);
            }
            catch (TException e)
            {
                return e;
            }

            Assert.Fail($"Expected a {typeof(TException).Name}.");
            return null!;
        }

        private static IEnumerable<string> maps(CollectionLibrary library, Guid id) => library.LocalCollections().Single(c => c.Id == id).Hashes;

        private static SyncChoices pull(bool removals = false) => new SyncChoices(true, false, removals);

        [Test]
        public void TestImportPreviewChangesNothingThenAppliesAndUndoes() => run(async (library, _, realm, _) =>
        {
            var existing = addLocal(realm, "Mine", hashes(2, 1));
            var plan = library.PlanImport(new[] { new TransferCollection("Mine", hashes(3, 1)), new TransferCollection("Theirs", hashes(5, 4)) });

            Assert.That(library.LocalCollections(), Has.Count.EqualTo(1));
            Assert.That(maps(library, existing), Is.EqualTo(hashes(2, 1)));
            Assert.That((plan.Conflicts, plan.NewMaps, plan.PresentMaps, plan.UnresolvedMaps), Is.EqualTo((1, 3, 1, 4)));

            await library.ApplyImportAsync(plan);

            Assert.That(maps(library, existing), Is.EqualTo(hashes(2, 1, 3)));
            var created = library.LocalCollections().Single(c => c.Name == "Theirs");
            Assert.That(created.Hashes, Is.EqualTo(hashes(5, 4)));

            // The state before the merge can be recovered from the automatic backup.
            string backup = library.Backups.Storage.GetFiles(string.Empty, "before-*.osdb").Single();
            using (var stream = library.Backups.Storage.GetStream(backup))
                Assert.That(CollectionFile.Read(stream).Single().Beatmaps.Select(b => b.Md5), Is.EqualTo(hashes(2, 1)));

            // An edit made after the import survives undoing it.
            realm.Run(r => r.Write(() => r.Find<BeatmapCollection>(existing)!.BeatmapMD5Hashes.Add(hash(9))));
            await library.UndoAsync();

            Assert.That(maps(library, existing), Is.EqualTo(hashes(2, 1, 9)));
            Assert.That(library.LocalCollections().Select(c => c.Name), Is.EqualTo(new[] { "Mine" }));
        });

        [Test]
        public void TestImportingTwiceAddsNothing() => run(async (library, _, _, _) =>
        {
            var incoming = new[] { new TransferCollection("A", hashes(1, 2)) };
            await library.ApplyImportAsync(library.PlanImport(incoming));

            var again = library.PlanImport(incoming);
            Assert.That(again.Items.Single().Status, Is.EqualTo(ImportStatus.AlreadyPresent));
            Assert.That(again.HasChanges, Is.False);

            again.Items[0].CycleAction();
            await library.ApplyImportAsync(again);
            Assert.That(library.LocalCollections().Select(c => c.Name), Is.EqualTo(new[] { "A", "A (2)" }));
        });

        [Test]
        public void TestLargeImport() => run(async (library, _, _, storage) =>
        {
            var incoming = Enumerable.Range(0, 200).Select(c => new TransferCollection($"Pack {c:000}", Enumerable.Range(0, 1000).Select(i => hash(c * 1000 + i + 1)))).ToList();
            string path = storage.GetFullPath("large.osdb");

            using (var stream = File.Create(path))
                CollectionFile.Write(stream, incoming, CollectionFileFormat.Osdb);

            var watch = Stopwatch.StartNew();
            var plan = await library.PlanImportAsync(path);
            var planned = watch.Elapsed;
            await library.ApplyImportAsync(plan);
            TestContext.Progress.WriteLine($"200,000 maps: preview {planned.TotalSeconds:0.00}s, apply {(watch.Elapsed - planned).TotalSeconds:0.00}s");

            Assert.That(library.LocalCollections().Sum(c => c.Hashes.Count), Is.EqualTo(200_000));
            Assert.That(library.LocalCollections()[0].Hashes[999], Is.EqualTo(hash(1000)));
        });

        [Test]
        public void TestExportRoundtripNeverOverwrites() => run(async (library, _, realm, storage) =>
        {
            var id = addLocal(realm, "a/b:c", hashes(1, 2));
            var destination = storage.GetStorageForDirectory("out");

            string first = await library.ExportAsync(new[] { id }, CollectionFileFormat.Stable, destination);
            string second = await library.ExportAsync(new[] { id }, CollectionFileFormat.Stable, destination);

            Assert.That((first, second), Is.EqualTo(("a_b_c.db", "a_b_c (2).db")));

            using var stream = destination.GetStream(second);
            var read = CollectionFile.Read(stream).Single();
            Assert.That(read.Name, Is.EqualTo("a/b:c"));
            Assert.That(read.Beatmaps.Select(b => b.Md5), Is.EqualTo(hashes(1, 2)));
        });

        [Test]
        public void TestPublishIsPrivateAndLeavesOutUnknownMaps() => run(async (library, server, realm, _) =>
        {
            var id = addLocal(realm, "Practice", hash(3), "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee", hash(1));

            var session = await library.OpenAsync(id, null);
            var plan = session.Plan(new SyncChoices(false, true));

            Assert.That(server.Requests.OfType<PublishLibraryCollectionRequest>(), Is.Empty);
            Assert.That((plan.AddOnline.Count, plan.UnresolvedHere.Count), Is.EqualTo((2, 1)));

            var outcome = await library.ApplyAsync(session, plan);

            var request = server.Requests.OfType<PublishLibraryCollectionRequest>().Single();
            Assert.That(request.Body, Does.Contain("\"is_public\":false"));
            Assert.That(server.Collections[outcome.OnlineId].Beatmaps, Is.EqualTo(new long[] { 3, 1 }));
            Assert.That(maps(library, id), Has.Exactly(3).Items);
            Assert.That(library.Links.Get(server.Account!, id)!.AutoUpdate, Is.False);
        });

        [Test]
        public void TestPublishMoreThanTheLimit() => run(async (library, server, realm, _) =>
        {
            var id = addLocal(realm, "Big", Enumerable.Range(1, 1200).Select(i => hash(i)).ToArray());

            var session = await library.OpenAsync(id, null);
            var plan = session.Plan(new SyncChoices(false, true));

            Assert.That(server.Requests.OfType<ResolveLibraryBeatmapsRequest>().Select(r => r.Checksums.Count), Is.EqualTo(new[] { 500, 500, 200 }));
            Assert.That((plan.AddOnline.Count, plan.OverLimit.Count), Is.EqualTo((500, 700)));
        });

        [Test]
        public void TestSaveOnlineThenAutomaticUpdatesOnlyAppend() => run(async (library, server, realm, _) =>
        {
            var remote = server.Add(7, "Shared", 2, 1);

            var session = await library.OpenAsync(null, remote.Id);
            var outcome = await library.ApplyAsync(session, session.Plan(pull()));

            Assert.That(maps(library, outcome.LocalId), Is.EqualTo(hashes(2, 1)));
            Assert.That(session.CanPush, Is.False);

            library.SetAutoUpdate(outcome.LocalId, true);

            // Online drops 2 and adds 3; the player drops 1 and adds their own 50.
            remote.Beatmaps = new List<long> { 1, 3 };
            remote.Revision++;
            realm.Run(r => r.Write(() =>
            {
                var c = r.Find<BeatmapCollection>(outcome.LocalId)!;
                c.BeatmapMD5Hashes.Remove(hash(1));
                c.BeatmapMD5Hashes.Add(hash(50));
            }));

            Assert.That(await library.AutoUpdateAsync(library.Links.Get(server.Account!, outcome.LocalId)!), Is.EqualTo(1));
            Assert.That(maps(library, outcome.LocalId), Is.EqualTo(hashes(2, 50, 3)));

            // Nothing new: no second addition.
            Assert.That(await library.AutoUpdateAsync(library.Links.Get(server.Account!, outcome.LocalId)!), Is.Zero);

            // The removal is still waiting for a decision.
            var review = await library.OpenAsync(outcome.LocalId, null);
            var reviewPlan = review.Plan(pull(removals: true));
            Assert.That(reviewPlan.RemovedOnline.Select(e => e.BeatmapId), Is.EqualTo(new long[] { 2 }));

            await library.ApplyAsync(review, reviewPlan);
            Assert.That(maps(library, outcome.LocalId), Is.EqualTo(hashes(50, 3)));

            await library.UndoAsync();
            Assert.That(maps(library, outcome.LocalId), Is.EqualTo(hashes(2, 50, 3)));
            Assert.That(library.Links.Get(server.Account!, outcome.LocalId)!.AutoUpdate, Is.False);
        });

        [Test]
        public void TestTwoWaySyncAndRevisionConflict() => run(async (library, server, realm, _) =>
        {
            var id = addLocal(realm, "Mine", hashes(1, 2));
            var first = await library.OpenAsync(id, null);
            var outcome = await library.ApplyAsync(first, first.Plan(new SyncChoices(true, true)));
            var remote = server.Collections[outcome.OnlineId];

            remote.Beatmaps.Add(3);
            remote.Revision++;
            realm.Run(r => r.Write(() => r.Find<BeatmapCollection>(id)!.BeatmapMD5Hashes.Add(hash(4))));

            var session = await library.OpenAsync(id, null);
            var plan = session.Plan(new SyncChoices(true, true));

            // Someone else edits between the preview and applying it.
            remote.Beatmaps.Add(5);
            remote.Revision++;

            await expectConflict(() => library.ApplyAsync(session, plan));
            Assert.That(maps(library, id), Is.EqualTo(hashes(1, 2, 4)));
            Assert.That(remote.Beatmaps, Is.EqualTo(new long[] { 1, 2, 3, 5 }));

            var fresh = await library.OpenAsync(id, null);
            await library.ApplyAsync(fresh, fresh.Plan(new SyncChoices(true, true)));

            Assert.That(maps(library, id), Is.EqualTo(hashes(1, 2, 4, 3, 5)));
            Assert.That(remote.Beatmaps, Is.EqualTo(new long[] { 1, 2, 3, 5, 4 }));
        });

        [Test]
        public void TestUploadOnlyDoesNotHidePendingAdditions() => run(async (library, server, realm, _) =>
        {
            var id = addLocal(realm, "Mine", hashes(1));
            var first = await library.OpenAsync(id, null);
            var outcome = await library.ApplyAsync(first, first.Plan(new SyncChoices(true, true)));
            library.SetAutoUpdate(id, true);

            var remote = server.Collections[outcome.OnlineId];
            remote.Beatmaps.Add(2);
            remote.Revision++;

            var upload = await library.OpenAsync(id, null);
            await library.ApplyAsync(upload, upload.Plan(new SyncChoices(false, true)));
            Assert.That(maps(library, id), Is.EqualTo(hashes(1)));

            Assert.That(await library.AutoUpdateAsync(library.Links.Get(server.Account!, id)!), Is.EqualTo(1));
            Assert.That(maps(library, id), Is.EqualTo(hashes(1, 2)));
        });

        [Test]
        public void TestLocalEditAfterPreviewStopsTheSync() => run(async (library, server, realm, _) =>
        {
            var remote = server.Add(100, "Mine", 1);
            var id = addLocal(realm, "Mine", hashes(2));
            var session = await library.OpenAsync(id, remote.Id);
            var plan = session.Plan(new SyncChoices(true, true));

            realm.Run(r => r.Write(() => r.Find<BeatmapCollection>(id)!.BeatmapMD5Hashes.Add(hash(3))));

            await expectConflict(() => library.ApplyAsync(session, plan));
            Assert.That(remote.Beatmaps, Is.EqualTo(new long[] { 1 }));
        });

        [Test]
        public void TestLinksAreNeverSharedBetweenAccounts() => run(async (library, server, realm, _) =>
        {
            var remote = server.Add(7, "Shared", 1);
            var session = await library.OpenAsync(null, remote.Id);
            var plan = session.Plan(pull());
            var first = server.Account!;

            // Signing out while a preview is open applies nothing.
            server.Account = null;
            await expectConflict(() => library.ApplyAsync(session, plan));
            Assert.That(library.LocalCollections(), Is.Empty);

            server.Account = first;
            var outcome = await library.ApplyAsync(session, plan);
            library.SetAutoUpdate(outcome.LocalId, true);
            var link = library.Links.Get(first, outcome.LocalId)!;

            server.Account = first with { UserId = 101 };
            server.Requests.Clear();
            Assert.That(library.Links.ForAccount(server.Account), Is.Empty);
            Assert.That(await library.AutoUpdateAsync(link), Is.Zero);
            Assert.That(server.Requests, Is.Empty);

            // Switching account while the request is in flight discards the answer.
            server.Account = first;
            remote.Beatmaps.Add(2);
            remote.Revision++;
            server.Before = _ => server.Account = first with { UserId = 101 };
            await expectConflict(() => library.AutoUpdateAsync(link));
            Assert.That(maps(library, outcome.LocalId), Is.EqualTo(hashes(1)));
        });

        [Test]
        public void TestCollectionMadePrivateOrDeletedLocally() => run(async (library, server, realm, _) =>
        {
            var remote = server.Add(7, "Shared", 1);
            var session = await library.OpenAsync(null, remote.Id);
            var outcome = await library.ApplyAsync(session, session.Plan(pull()));
            library.SetAutoUpdate(outcome.LocalId, true);

            remote.IsPublic = false;
            Assert.That(await library.AutoUpdateAsync(library.Links.Get(server.Account!, outcome.LocalId)!), Is.Zero);

            var link = library.Links.Get(server.Account!, outcome.LocalId)!;
            Assert.That((link.Unavailable, link.AutoUpdate), Is.EqualTo((true, false)));
            Assert.That(maps(library, outcome.LocalId), Is.EqualTo(hashes(1)));

            // A local copy the player deletes is not brought back.
            remote.IsPublic = true;
            library.SetAutoUpdate(outcome.LocalId, true);
            realm.Run(r => r.Write(() => r.Remove(r.Find<BeatmapCollection>(outcome.LocalId)!)));

            Assert.That(await library.AutoUpdateAsync(link), Is.Zero);
            Assert.That(library.LocalCollections(), Is.Empty);
            Assert.That(library.Links.ForAccount(server.Account!), Is.Empty);
        });

        [Test]
        public void TestApplyingAnImportTwiceMakesNoCopy() => run(async (library, _, _, _) =>
        {
            var plan = library.PlanImport(new[] { new TransferCollection("A", hashes(1, 2)) });

            await library.ApplyImportAsync(plan);
            Assert.That(await library.ApplyImportAsync(plan), Is.Empty);

            Assert.That(library.LocalCollections().Select(c => c.Name), Is.EqualTo(new[] { "A" }));
        });

        [Test]
        public void TestImportIntoADeletedCollectionChangesNothing() => run(async (library, _, realm, _) =>
        {
            var id = addLocal(realm, "Mine", hashes(1));
            var plan = library.PlanImport(new[] { new TransferCollection("New", hashes(5)), new TransferCollection("Mine", hashes(2)) });

            realm.Run(r => r.Write(() => r.Remove(r.Find<BeatmapCollection>(id)!)));

            await expectConflict(() => library.ApplyImportAsync(plan));
            Assert.That(library.LocalCollections(), Is.Empty);
        });

        [Test]
        public void TestUnreadablePathsHaveClearMessages() => run(async (library, _, _, storage) =>
        {
            var missing = await expect<CollectionFileException>(() => library.PlanImportAsync(storage.GetFullPath("nothing.osdb")));
            Assert.That(missing.Message, Is.EqualTo("That file doesn't exist. Check the path."));

            var directory = await expect<CollectionFileException>(() => library.PlanImportAsync(storage.GetFullPath(string.Empty)));
            Assert.That(directory.Message, Does.StartWith("That file couldn't be opened."));
        });

        [Test]
        public void TestExportAvoidsReservedFileNames() => run(async (library, _, realm, storage) =>
        {
            var id = addLocal(realm, "nul", hashes(1));

            Assert.That(await library.ExportAsync(new[] { id }, CollectionFileFormat.Osdb, storage.GetStorageForDirectory("out")), Is.EqualTo("_nul.osdb"));
        });

        [Test]
        public void TestLocalEditWhileUploadingIsStillRecorded() => run(async (library, server, realm, _) =>
        {
            var id = addLocal(realm, "Mine", hashes(1, 2));
            var session = await library.OpenAsync(id, null);
            var plan = session.Plan(new SyncChoices(false, true));

            server.Before = r =>
            {
                if (r is PublishLibraryCollectionRequest)
                    realm.Run(x => x.Write(() => x.Find<BeatmapCollection>(id)!.BeatmapMD5Hashes.Add(hash(3))));
            };

            var outcome = await library.ApplyAsync(session, plan);

            // The upload happened, so it has to be remembered or publishing again would make a second one.
            Assert.That(library.Links.Get(server.Account!, id)!.OnlineId, Is.EqualTo(outcome.OnlineId));
            Assert.That(maps(library, id), Is.EqualTo(hashes(1, 2, 3)));

            var again = await library.OpenAsync(id, null);
            Assert.That(again.IsPublish, Is.False);
            Assert.That(again.Plan(new SyncChoices(true, true)).AddOnline.Select(e => e.BeatmapId), Is.EqualTo(new long[] { 3 }));
        });

        [Test]
        public void TestLocalEditWhileUploadingKeepsThePulledMaps() => run(async (library, server, realm, _) =>
        {
            var remote = server.Add(100, "Mine", 1);
            var id = addLocal(realm, "Mine", hashes(2));
            var session = await library.OpenAsync(id, remote.Id);
            var plan = session.Plan(new SyncChoices(true, true));

            server.Before = r =>
            {
                if (r is ReplaceLibraryBeatmapsRequest)
                    realm.Run(x => x.Write(() => x.Find<BeatmapCollection>(id)!.BeatmapMD5Hashes.Add(hash(3))));
            };

            var outcome = await library.ApplyAsync(session, plan);

            Assert.That(remote.Beatmaps, Is.EqualTo(new long[] { 1, 2 }));
            Assert.That(maps(library, id), Is.EqualTo(hashes(2, 3, 1)));
            Assert.That((outcome.AddedHere, outcome.AddedOnline), Is.EqualTo((1, 1)));
        });

        [Test]
        public void TestTheSamePreviewCannotBeAppliedTwice() => run(async (library, server, realm, _) =>
        {
            var id = addLocal(realm, "Mine", hashes(1));
            var publish = await library.OpenAsync(id, null);
            var publishPlan = publish.Plan(new SyncChoices(false, true));
            await library.ApplyAsync(publish, publishPlan);

            await expectConflict(() => library.ApplyAsync(publish, publishPlan));
            Assert.That(server.Requests.OfType<PublishLibraryCollectionRequest>().Count(), Is.EqualTo(1));

            var shared = server.Add(7, "Shared", 2);
            var save = await library.OpenAsync(null, shared.Id);
            var savePlan = save.Plan(pull());
            await library.ApplyAsync(save, savePlan);

            await expectConflict(() => library.ApplyAsync(save, savePlan));
            Assert.That(library.LocalCollections().Select(c => c.Name), Is.EquivalentTo(new[] { "Mine", "Shared" }));
        });

        [Test]
        public void TestDeletedOnlineAndNonsenseRepliesAreExplained() => run(async (library, server, realm, _) =>
        {
            var remote = server.Add(7, "Shared", 1);

            server.AnswerEmpty = true;
            var nonsense = await expect<CollectionRemoteException>(() => library.OpenAsync(null, remote.Id));
            Assert.That(nonsense.Message, Does.Contain("unexpected answer"));
            server.AnswerEmpty = false;

            var session = await library.OpenAsync(null, remote.Id);
            var outcome = await library.ApplyAsync(session, session.Plan(pull()));
            server.Collections.Remove(remote.Id);

            var gone = await expect<CollectionRemoteException>(() => library.OpenAsync(outcome.LocalId, null));
            Assert.That(gone.Message, Is.EqualTo("The online collection was deleted or made private. Local copies are kept."));
            Assert.That(maps(library, outcome.LocalId), Is.EqualTo(hashes(1)));
        });

        [Test]
        public void TestLinksFromANewerVersionStopUploadsBeforeTheyHappen() => run(async (library, server, realm, storage) =>
        {
            const string newer = "{\"Version\":99,\"Links\":[]}";
            File.WriteAllText(storage.GetFullPath(CollectionLinkStore.FILENAME), newer);
            var id = addLocal(realm, "Mine", hashes(1));
            var session = await library.OpenAsync(id, null);

            await expect<InvalidOperationException>(() => library.ApplyAsync(session, session.Plan(new SyncChoices(false, true))));

            Assert.That(server.Requests.OfType<PublishLibraryCollectionRequest>(), Is.Empty);
            Assert.That(library.Links.ForAccount(server.Account!), Is.Empty);
            Assert.That(File.ReadAllText(storage.GetFullPath(CollectionLinkStore.FILENAME)), Is.EqualTo(newer));
        });

        [Test]
        public void TestNullsInTheLinkFileAreTolerated() => run(async (library, server, realm, storage) =>
        {
            var remote = server.Add(100, "Mine", 1);
            var id = addLocal(realm, "Mine", hashes(1));
            var account = server.Account!;

            File.WriteAllText(storage.GetFullPath(CollectionLinkStore.FILENAME),
                $"{{\"Version\":1,\"Links\":[null,{{\"Server\":\"{account.Server}\",\"UserId\":100,\"LocalId\":\"{id}\",\"OnlineId\":{remote.Id},"
                + "\"OnlineName\":null,\"Base\":[null,{\"Md5\":null,\"BeatmapId\":1,\"Label\":null}]}]}");

            var session = await library.OpenAsync(id, null);
            Assert.That(session.Plan(new SyncChoices(true, true)).Conflicts, Is.Zero);
        });

        [Test]
        public void TestDamagedLinkFileIsKeptAside() => run((library, server, _, storage) =>
        {
            File.WriteAllText(storage.GetFullPath(CollectionLinkStore.FILENAME), "{ not json");

            Assert.That(library.Links.ForAccount(server.Account!), Is.Empty);
            Assert.That(storage.Exists(CollectionLinkStore.FILENAME + ".damaged"), Is.True);
            return Task.CompletedTask;
        });
    }
}
