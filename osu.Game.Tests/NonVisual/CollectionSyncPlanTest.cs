// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Collections.Sync;
using osu.Game.Collections.Transfer;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class CollectionSyncPlanTest
    {
        private static SyncEntry map(int id) => new SyncEntry($"{id:x32}", id);

        private static List<SyncEntry> maps(params int[] ids) => ids.Select(map).ToList();

        private static CollectionSyncPlan plan(List<SyncEntry> agreed, List<SyncEntry> local, List<SyncEntry> online, bool removals = false,
                                               bool pull = true, bool push = true, int limit = 500)
            => CollectionSyncPlan.Create(agreed, local, online, new SyncChoices(pull, push, removals), limit);

        private static IEnumerable<long> ids(IEnumerable<SyncEntry> entries) => entries.Select(e => e.BeatmapId);

        [Test]
        public void TestAdditionsOnBothSidesCombineInOrder()
        {
            var result = plan(maps(1), maps(1, 3, 2), maps(4, 1, 5));

            Assert.That(ids(result.ResultHere), Is.EqualTo(new long[] { 1, 3, 2, 4, 5 }));
            Assert.That(ids(result.ResultOnline), Is.EqualTo(new long[] { 4, 1, 5, 3, 2 }));
            Assert.That(result.Unchanged, Is.EqualTo(1));
            Assert.That(result.Conflicts, Is.Zero);
        }

        [Test]
        public void TestRemovalsAreOnlyCarriedWhenAskedAndStayPending()
        {
            // 2 was removed online, 3 was removed here.
            var agreed = maps(1, 2, 3);
            var local = maps(1, 2);
            var online = maps(1, 3);

            var kept = plan(agreed, local, online);
            Assert.That(ids(kept.RemovedOnline), Is.EqualTo(new long[] { 2 }));
            Assert.That(ids(kept.RemovedHere), Is.EqualTo(new long[] { 3 }));
            Assert.That(kept.Conflicts, Is.EqualTo(2));
            Assert.That(ids(kept.ResultHere), Is.EqualTo(new long[] { 1, 2 }));
            Assert.That(ids(kept.ResultOnline), Is.EqualTo(new long[] { 1, 3 }));
            Assert.That(kept.ChangesHere || kept.ChangesOnline, Is.False);

            // Asking again reports the same, rather than resurrecting anything.
            var again = plan(kept.ResultBase.ToList(), kept.ResultHere.ToList(), kept.ResultOnline.ToList());
            Assert.That((again.AddHere.Count, again.AddOnline.Count, again.Conflicts), Is.EqualTo((0, 0, 2)));

            var applied = plan(agreed, local, online, removals: true);
            Assert.That(ids(applied.ResultHere), Is.EqualTo(new long[] { 1 }));
            Assert.That(ids(applied.ResultOnline), Is.EqualTo(new long[] { 1 }));
            Assert.That(ids(applied.ResultBase), Is.EqualTo(new long[] { 1 }));
        }

        [Test]
        public void TestPullOnlyNeverTouchesOnline()
        {
            var result = plan(maps(1), maps(1, 2), maps(1, 3), push: false);

            Assert.That(ids(result.ResultHere), Is.EqualTo(new long[] { 1, 2, 3 }));
            Assert.That(ids(result.ResultOnline), Is.EqualTo(new long[] { 1, 3 }));
            Assert.That(result.ChangesOnline, Is.False);
            // 2 is still only local next time.
            Assert.That(ids(result.ResultBase), Is.EquivalentTo(new long[] { 1, 3 }));
        }

        [Test]
        public void TestUnresolvedAndFullCollections()
        {
            var local = new List<SyncEntry> { map(1), new SyncEntry("ffffffffffffffffffffffffffffffff", 0), map(2) };
            var online = new List<SyncEntry> { new SyncEntry(string.Empty, 9) };

            var result = plan(new List<SyncEntry>(), local, online, limit: 2);

            Assert.That(ids(result.UnresolvedOnline), Is.EqualTo(new long[] { 9 }));
            Assert.That(result.UnresolvedHere.Single().Md5, Is.EqualTo("ffffffffffffffffffffffffffffffff"));
            Assert.That(ids(result.ResultOnline), Is.EqualTo(new long[] { 9, 1 }));
            Assert.That(ids(result.OverLimit), Is.EqualTo(new long[] { 2 }));
        }

        [Test]
        public void TestUpdatedDifficultyIsNotAChange()
        {
            var agreed = new List<SyncEntry> { new SyncEntry("11111111111111111111111111111111", 7) };
            var local = new List<SyncEntry> { new SyncEntry("22222222222222222222222222222222", 7) };

            var result = plan(agreed, local, agreed, removals: true);

            Assert.That((result.AddHere.Count, result.AddOnline.Count, result.Conflicts), Is.EqualTo((0, 0, 0)));
        }

        [Test]
        public void TestPreviewOfALargeReimportIsQuick()
        {
            string[] hashes = Enumerable.Range(0, 100_000).Select(i => $"{i:x32}").ToArray();
            var local = Enumerable.Range(0, 2000).Select(i => new LocalCollectionSnapshot(System.Guid.NewGuid(), $"Other {i}", System.Array.Empty<string>()))
                                  .Append(new LocalCollectionSnapshot(System.Guid.NewGuid(), "Big", hashes))
                                  .ToList();
            var incoming = Enumerable.Range(0, 2000).Select(i => new TransferCollection($"Other {i}"))
                                     .Append(new TransferCollection("Big", hashes.Reverse()))
                                     .ToList();

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = CollectionImportPlan.Create(incoming, local, new HashSet<string>());

            // Comparing list against list took minutes; the bound is generous for slow machines.
            Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(10));
            Assert.That(result.Items.All(i => i.Status == ImportStatus.AlreadyPresent), Is.True);
        }

        [Test]
        public void TestImportPreviewClassifiesEverything()
        {
            const string a = "0000000000000000000000000000000a";
            const string b = "0000000000000000000000000000000b";
            const string c = "0000000000000000000000000000000c";

            var idOnly = new TransferCollection("Ids");
            idOnly.Beatmaps.Add(new TransferBeatmap { BeatmapId = 5 });
            idOnly.Beatmaps.Add(new TransferBeatmap { BeatmapId = 6 });

            var incoming = new[]
            {
                new TransferCollection("New", new[] { a, a, b }),
                new TransferCollection("Same", new[] { a }),
                new TransferCollection("Different", new[] { a, c }),
                idOnly,
            };
            var local = new[]
            {
                new LocalCollectionSnapshot(System.Guid.NewGuid(), "Same", new[] { a, b }),
                new LocalCollectionSnapshot(System.Guid.NewGuid(), "Different", new[] { b, a }),
            };

            var result = CollectionImportPlan.Create(incoming, local, new HashSet<string> { a }, id => id == 5 ? b : null);

            Assert.That(result.Items.Select(i => i.Status), Is.EqualTo(new[] { ImportStatus.New, ImportStatus.AlreadyPresent, ImportStatus.Conflict, ImportStatus.New }));
            Assert.That(result.Items.Select(i => i.Action), Is.EqualTo(new[] { ImportAction.Create, ImportAction.Skip, ImportAction.Merge, ImportAction.Create }));
            Assert.That(result.Items[0].Beatmaps.Select(m => m.Md5), Is.EqualTo(new[] { a, b }));
            Assert.That(result.Duplicates, Is.EqualTo(1));
            Assert.That(result.Items[2].NewBeatmaps.Single().Md5, Is.EqualTo(c));
            Assert.That(result.Items[3].Beatmaps.Single().Md5, Is.EqualTo(b));
            Assert.That(result.Items[3].Unimportable.Single().BeatmapId, Is.EqualTo(6));
            Assert.That(result.Conflicts, Is.EqualTo(1));
            // New: a and b. Different: c. Ids: b.
            Assert.That(result.NewMaps, Is.EqualTo(4));

            Assert.That(CollectionImportPlan.UniqueName("x", new[] { "x", "x (2)" }), Is.EqualTo("x (3)"));
        }
    }
}
