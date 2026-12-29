// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Collections.Sync
{
    /// <summary>
    /// One difficulty as sync sees it. Local collections know it by <see cref="Md5"/>, the server by <see cref="BeatmapId"/>.
    /// </summary>
    public record SyncEntry(string Md5, long BeatmapId)
    {
        public string Label { get; init; } = string.Empty;

        public LocalisableString DisplayName => Label.Length > 0 ? Label
            : BeatmapId > 0 ? ScosuCollectionPicksStrings.BeatmapId(BeatmapId)
            : ScosuCollectionLibraryStrings.UnknownMap(Md5[..Math.Min(8, Md5.Length)]);
    }

    /// <summary>
    /// A set of <see cref="SyncEntry"/>s matched by beatmap ID or hash, so an updated difficulty isn't seen as a new one.
    /// </summary>
    public class SyncEntrySet
    {
        private readonly HashSet<long> ids = new HashSet<long>();
        private readonly HashSet<string> hashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public SyncEntrySet(IEnumerable<SyncEntry> entries)
        {
            foreach (var entry in entries)
                Add(entry);
        }

        public bool Contains(SyncEntry entry) => (entry.BeatmapId > 0 && ids.Contains(entry.BeatmapId)) || (entry.Md5.Length > 0 && hashes.Contains(entry.Md5));

        public void Add(SyncEntry entry)
        {
            if (entry.BeatmapId > 0)
                ids.Add(entry.BeatmapId);

            if (entry.Md5.Length > 0)
                hashes.Add(entry.Md5);
        }
    }

    /// <summary>
    /// What the player asked a sync to do: bring online maps down, upload local ones, and carry removals across.
    /// </summary>
    public record SyncChoices(bool Pull, bool Push, bool ApplyRemovals = false);

    /// <summary>
    /// A three-way comparison of a local collection, an online one, and what they agreed on last time.
    /// Additions on either side combine. Removals are only ever carried across when asked for.
    /// </summary>
    public class CollectionSyncPlan
    {
        public required SyncChoices Choices { get; init; }

        /// <summary>Maps to append locally.</summary>
        public required IReadOnlyList<SyncEntry> AddHere { get; init; }

        /// <summary>Maps to append online.</summary>
        public required IReadOnlyList<SyncEntry> AddOnline { get; init; }

        /// <summary>Removed online since the last sync but still here.</summary>
        public required IReadOnlyList<SyncEntry> RemovedOnline { get; init; }

        /// <summary>Removed here since the last sync but still online.</summary>
        public required IReadOnlyList<SyncEntry> RemovedHere { get; init; }

        /// <summary>Online maps with no known hash, which a local collection can't hold.</summary>
        public required IReadOnlyList<SyncEntry> UnresolvedOnline { get; init; }

        /// <summary>Local maps the server doesn't know, which can't be uploaded. They stay here.</summary>
        public required IReadOnlyList<SyncEntry> UnresolvedHere { get; init; }

        /// <summary>Maps left off the online collection because it is full.</summary>
        public required IReadOnlyList<SyncEntry> OverLimit { get; init; }

        /// <summary>Maps both sides already have.</summary>
        public required int Unchanged { get; init; }

        /// <summary>The local collection afterwards, in order.</summary>
        public required IReadOnlyList<SyncEntry> ResultHere { get; init; }

        /// <summary>The online collection afterwards, in order.</summary>
        public required IReadOnlyList<SyncEntry> ResultOnline { get; init; }

        /// <summary>What to remember as agreed, for the next comparison.</summary>
        public required IReadOnlyList<SyncEntry> ResultBase { get; init; }

        public bool LocalRemovals => Choices.Pull && Choices.ApplyRemovals && RemovedOnline.Count > 0;
        public bool ChangesHere => (Choices.Pull && AddHere.Count > 0) || LocalRemovals;
        public bool ChangesOnline => Choices.Push && (AddOnline.Count > 0 || (Choices.ApplyRemovals && RemovedHere.Count > 0));
        public int Conflicts => RemovedOnline.Count + RemovedHere.Count;
        public int Unresolved => UnresolvedOnline.Count + UnresolvedHere.Count;

        /// <summary>
        /// Compares the three lists without changing anything.
        /// </summary>
        /// <param name="agreed">What both sides held after the last sync; empty for a first one.</param>
        /// <param name="local">The local collection.</param>
        /// <param name="online">The online collection.</param>
        /// <param name="choices">What to do about the differences.</param>
        /// <param name="onlineLimit">The most maps the online collection may hold.</param>
        public static CollectionSyncPlan Create(IReadOnlyList<SyncEntry> agreed, IReadOnlyList<SyncEntry> local, IReadOnlyList<SyncEntry> online,
                                                SyncChoices choices, int onlineLimit)
        {
            local = distinct(local);
            online = distinct(online);

            var inBase = new SyncEntrySet(agreed);
            var inLocal = new SyncEntrySet(local);
            var inOnline = new SyncEntrySet(online);

            var remoteNew = online.Where(e => !inLocal.Contains(e) && !inBase.Contains(e)).ToList();
            var localNew = local.Where(e => !inOnline.Contains(e) && !inBase.Contains(e)).ToList();

            var addHere = remoteNew.Where(e => e.Md5.Length > 0).ToList();
            var unresolvedOnline = remoteNew.Where(e => e.Md5.Length == 0).ToList();
            var addOnline = localNew.Where(e => e.BeatmapId > 0).ToList();
            var unresolvedHere = localNew.Where(e => e.BeatmapId <= 0).ToList();

            var removedOnline = local.Where(e => inBase.Contains(e) && !inOnline.Contains(e)).ToList();
            var removedHere = online.Where(e => inBase.Contains(e) && !inLocal.Contains(e)).ToList();

            var resultHere = local.ToList();
            var resultOnline = online.ToList();
            var overLimit = new List<SyncEntry>();

            if (choices.Pull)
            {
                if (choices.ApplyRemovals)
                {
                    var dropped = new SyncEntrySet(removedOnline);
                    resultHere.RemoveAll(dropped.Contains);
                }

                resultHere.AddRange(addHere);
            }

            if (choices.Push)
            {
                if (choices.ApplyRemovals)
                {
                    var dropped = new SyncEntrySet(removedHere);
                    resultOnline.RemoveAll(dropped.Contains);
                }

                int room = Math.Max(0, onlineLimit - resultOnline.Count);
                resultOnline.AddRange(addOnline.Take(room));
                overLimit.AddRange(addOnline.Skip(room));
                addOnline = addOnline.Take(room).ToList();
            }

            var here = new SyncEntrySet(resultHere);
            var there = new SyncEntrySet(resultOnline);

            // Agreed: everything now on both sides, plus earlier agreements one side has dropped (a removal still to be decided).
            var resultBase = resultOnline.Where(e => here.Contains(e) || inBase.Contains(e)).ToList();
            var pending = resultHere.Where(e => !there.Contains(e) && inBase.Contains(e));
            resultBase.AddRange(pending);

            return new CollectionSyncPlan
            {
                Choices = choices,
                AddHere = addHere,
                AddOnline = addOnline,
                RemovedOnline = removedOnline,
                RemovedHere = removedHere,
                UnresolvedOnline = unresolvedOnline,
                UnresolvedHere = unresolvedHere,
                OverLimit = overLimit,
                Unchanged = local.Count(inOnline.Contains),
                ResultHere = resultHere,
                ResultOnline = resultOnline,
                ResultBase = resultBase,
            };
        }

        private static IReadOnlyList<SyncEntry> distinct(IReadOnlyList<SyncEntry> entries)
        {
            var seen = new SyncEntrySet(Array.Empty<SyncEntry>());
            var result = new List<SyncEntry>(entries.Count);

            foreach (var entry in entries)
            {
                if (seen.Contains(entry))
                    continue;

                seen.Add(entry);
                result.Add(entry);
            }

            return result;
        }
    }
}
