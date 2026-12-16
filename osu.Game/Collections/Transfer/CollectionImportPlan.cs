// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;

namespace osu.Game.Collections.Transfer
{
    /// <summary>
    /// A local collection as it was when a plan was made.
    /// </summary>
    public record LocalCollectionSnapshot(Guid Id, string Name, IReadOnlyList<string> Hashes);

    /// <summary>How an incoming collection compares with the player's.</summary>
    public enum ImportStatus
    {
        /// <summary>No local collection has this name.</summary>
        New,

        /// <summary>Everything in it is already in the local collection of this name.</summary>
        AlreadyPresent,

        /// <summary>A local collection of this name holds different maps, so the player should choose.</summary>
        Conflict,
    }

    /// <summary>What importing does with one incoming collection.</summary>
    public enum ImportAction
    {
        /// <summary>Create a collection (with a numbered name if the name is taken).</summary>
        Create,

        /// <summary>Append the missing maps to the existing collection. Nothing is removed or reordered.</summary>
        Merge,

        Skip,
    }

    /// <summary>One incoming collection name, what it holds and what will be done with it.</summary>
    public class ImportPlanItem
    {
        public required string Name { get; init; }
        public required ImportStatus Status { get; init; }
        public ImportAction Action { get; set; }

        /// <summary>The local collection with the same name, if any.</summary>
        public LocalCollectionSnapshot? Existing { get; init; }

        /// <summary>Every unique map of the incoming collection, in its order.</summary>
        public required IReadOnlyList<TransferBeatmap> Beatmaps { get; init; }

        /// <summary>Those not in <see cref="Existing"/>.</summary>
        public required IReadOnlyList<TransferBeatmap> NewBeatmaps { get; init; }

        public int PresentCount => Beatmaps.Count - NewBeatmaps.Count;

        /// <summary>
        /// Maps which aren't installed. Those with a hash are still imported (they appear once downloaded).
        /// </summary>
        public required IReadOnlyList<TransferBeatmap> Unresolved { get; init; }

        /// <summary>Entries with a beatmap ID but no hash and no installed copy: local collections can't hold them.</summary>
        public required IReadOnlyList<TransferBeatmap> Unimportable { get; init; }

        public int Duplicates { get; init; }
        public int InvalidEntries { get; init; }

        public IReadOnlyList<ImportAction> AvailableActions => Status switch
        {
            ImportStatus.New => new[] { ImportAction.Create, ImportAction.Skip },
            ImportStatus.AlreadyPresent => new[] { ImportAction.Skip, ImportAction.Create },
            _ => new[] { ImportAction.Merge, ImportAction.Create, ImportAction.Skip },
        };

        public void CycleAction()
        {
            var actions = AvailableActions.ToList();
            Action = actions[(actions.IndexOf(Action) + 1) % actions.Count];
        }
    }

    /// <summary>
    /// A preview of an import. Nothing changes until it is applied; only <see cref="ImportPlanItem.Action"/> is chosen by the player.
    /// </summary>
    public class CollectionImportPlan
    {
        public IReadOnlyList<ImportPlanItem> Items { get; private init; } = Array.Empty<ImportPlanItem>();

        public int NewMaps => Items.Where(i => i.Action != ImportAction.Skip).Sum(i => i.Action == ImportAction.Create ? i.Beatmaps.Count : i.NewBeatmaps.Count);
        public int PresentMaps => Items.Sum(i => i.PresentCount);
        public int UnresolvedMaps => Items.Sum(i => i.Unresolved.Count + i.Unimportable.Count);
        public int Conflicts => Items.Count(i => i.Status == ImportStatus.Conflict);
        public int Duplicates => Items.Sum(i => i.Duplicates);
        public int InvalidEntries => Items.Sum(i => i.InvalidEntries);
        public bool HasChanges => Items.Any(i => i.Action == ImportAction.Create || (i.Action == ImportAction.Merge && i.NewBeatmaps.Count > 0));

        /// <summary>
        /// Compares incoming collections with local ones without changing anything.
        /// </summary>
        /// <param name="incoming">The collections to import.</param>
        /// <param name="local">The player's collections.</param>
        /// <param name="installedHashes">Hashes of installed difficulties.</param>
        /// <param name="hashForBeatmapId">The installed hash for a beatmap ID, for entries without one.</param>
        public static CollectionImportPlan Create(IReadOnlyList<TransferCollection> incoming, IReadOnlyList<LocalCollectionSnapshot> local,
                                                  IReadOnlySet<string> installedHashes, Func<int, string?>? hashForBeatmapId = null)
        {
            var items = new List<ImportPlanItem>();

            // Indexed once: searching the lists for every incoming map makes large re-imports take minutes.
            var localByName = local.ToLookup(l => l.Name, StringComparer.Ordinal);

            // A file may hold the same name twice; fold those together so they can't create twin collections.
            foreach (var group in incoming.GroupBy(c => c.Name, StringComparer.Ordinal))
            {
                var beatmaps = new List<TransferBeatmap>();
                var unimportable = new List<TransferBeatmap>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                int duplicates = 0;

                foreach (var beatmap in group.SelectMany(c => c.Beatmaps))
                {
                    string hash = beatmap.Md5.Length > 0 ? beatmap.Md5 : hashForBeatmapId?.Invoke(beatmap.BeatmapId) ?? string.Empty;

                    if (hash.Length == 0)
                    {
                        unimportable.Add(beatmap);
                        continue;
                    }

                    if (!seen.Add(hash))
                    {
                        duplicates++;
                        continue;
                    }

                    beatmaps.Add(withHash(beatmap, hash));
                }

                // Prefer an identical twin when several local collections share the name.
                var closest = localByName[group.Key]
                              .Select(c => (collection: c, hashes: new HashSet<string>(c.Hashes, StringComparer.OrdinalIgnoreCase)))
                              .OrderBy(c => beatmaps.Count(b => !c.hashes.Contains(b.Md5)))
                              .FirstOrDefault();

                LocalCollectionSnapshot? existing = closest.collection;
                var added = existing == null ? beatmaps.ToList() : beatmaps.Where(b => !closest.hashes.Contains(b.Md5)).ToList();

                var status = existing == null ? ImportStatus.New
                    : added.Count == 0 ? ImportStatus.AlreadyPresent
                    : ImportStatus.Conflict;

                items.Add(new ImportPlanItem
                {
                    Name = group.Key,
                    Status = status,
                    Action = status == ImportStatus.New ? ImportAction.Create : status == ImportStatus.Conflict ? ImportAction.Merge : ImportAction.Skip,
                    Existing = existing,
                    Beatmaps = beatmaps,
                    NewBeatmaps = added,
                    Unresolved = beatmaps.Where(b => !installedHashes.Contains(b.Md5)).ToList(),
                    Unimportable = unimportable,
                    Duplicates = duplicates,
                    InvalidEntries = group.Sum(c => c.InvalidEntries),
                });
            }

            return new CollectionImportPlan { Items = items };
        }

        private static TransferBeatmap withHash(TransferBeatmap source, string hash)
        {
            if (source.Md5 == hash)
                return source;

            return new TransferBeatmap
            {
                Md5 = hash,
                BeatmapId = source.BeatmapId,
                BeatmapSetId = source.BeatmapSetId,
                Artist = source.Artist,
                Title = source.Title,
                Difficulty = source.Difficulty,
                RulesetId = source.RulesetId,
                Stars = source.Stars,
                Comment = source.Comment,
            };
        }

        /// <summary>
        /// <paramref name="name"/>, or "name (2)", "name (3)"… when taken.
        /// </summary>
        public static string UniqueName(string name, IEnumerable<string> taken)
        {
            // Callers naming many collections pass their own set, which is used as is rather than copied each time.
            var set = taken as HashSet<string> is { } existing && ReferenceEquals(existing.Comparer, StringComparer.Ordinal)
                ? existing
                : new HashSet<string>(taken, StringComparer.Ordinal);

            if (!set.Contains(name))
                return name;

            for (int i = 2;; i++)
            {
                string candidate = $"{name} ({i})";

                if (!set.Contains(candidate))
                    return candidate;
            }
        }
    }
}
