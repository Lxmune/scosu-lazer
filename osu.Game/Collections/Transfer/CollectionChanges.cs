// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Database;

namespace osu.Game.Collections.Transfer
{
    /// <summary>
    /// A change to one local collection. Only ever appends and removes named maps, so other edits survive.
    /// </summary>
    public class CollectionChange
    {
        /// <summary>Null to create a collection named <see cref="Name"/>.</summary>
        public Guid? Id { get; init; }

        public required string Name { get; init; }
        public IReadOnlyList<string> Add { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Remove { get; init; } = Array.Empty<string>();
    }

    /// <summary>
    /// What a set of changes really did, which is what's needed to reverse it.
    /// </summary>
    public class AppliedChange
    {
        public required Guid Id { get; init; }
        public required string Name { get; init; }
        public required bool Created { get; init; }
        public required IReadOnlyList<string> Added { get; init; }

        /// <summary>Removed hashes with their former positions.</summary>
        public required IReadOnlyList<(int index, string hash)> Removed { get; init; }
    }

    /// <summary>
    /// Reads and changes local collections. Safe to call from any thread.
    /// </summary>
    public static class CollectionChanges
    {
        /// <summary>
        /// Applies every change in one transaction: all of them happen, or none.
        /// </summary>
        public static List<AppliedChange> Apply(RealmAccess realm, IReadOnlyList<CollectionChange> changes) => realm.Run(r =>
        {
            var applied = new List<AppliedChange>();

            r.Write(() =>
            {
                var names = new HashSet<string>(r.All<BeatmapCollection>().AsEnumerable().Select(c => c.Name), StringComparer.Ordinal);

                foreach (var change in changes)
                {
                    BeatmapCollection collection;

                    if (change.Id == null)
                    {
                        string name = CollectionImportPlan.UniqueName(change.Name, names);
                        names.Add(name);
                        collection = r.Add(new BeatmapCollection(name));
                    }
                    else
                    {
                        collection = r.Find<BeatmapCollection>(change.Id.Value)
                                     ?? throw new InvalidOperationException($"The collection \"{change.Name}\" no longer exists.");
                    }

                    var removed = new List<(int, string)>();

                    if (change.Remove.Count > 0)
                    {
                        var drop = new HashSet<string>(change.Remove, StringComparer.OrdinalIgnoreCase);
                        var current = collection.BeatmapMD5Hashes.ToList();

                        for (int i = current.Count - 1; i >= 0; i--)
                        {
                            if (!drop.Contains(current[i]))
                                continue;

                            removed.Insert(0, (i, current[i]));
                            collection.BeatmapMD5Hashes.RemoveAt(i);
                        }
                    }

                    var present = new HashSet<string>(collection.BeatmapMD5Hashes, StringComparer.OrdinalIgnoreCase);
                    var added = change.Add.Where(present.Add).ToList();

                    foreach (string hash in added)
                        collection.BeatmapMD5Hashes.Add(hash);

                    if (added.Count > 0 || removed.Count > 0)
                        collection.LastModified = DateTimeOffset.UtcNow;

                    applied.Add(new AppliedChange { Id = collection.ID, Name = collection.Name, Created = change.Id == null, Added = added, Removed = removed });
                }
            });

            return applied;
        });

        /// <summary>
        /// Reverses <see cref="Apply"/> without disturbing edits made since.
        /// </summary>
        public static void Revert(RealmAccess realm, IReadOnlyList<AppliedChange> applied) => realm.Run(r => r.Write(() =>
        {
            foreach (var change in applied)
            {
                var collection = r.Find<BeatmapCollection>(change.Id);

                if (collection == null)
                    continue;

                var added = new HashSet<string>(change.Added, StringComparer.OrdinalIgnoreCase);

                for (int i = collection.BeatmapMD5Hashes.Count - 1; i >= 0; i--)
                {
                    if (added.Contains(collection.BeatmapMD5Hashes[i]))
                        collection.BeatmapMD5Hashes.RemoveAt(i);
                }

                // A collection this change created goes away, unless the player has since put something else in it.
                if (change.Created && collection.BeatmapMD5Hashes.Count == 0)
                {
                    r.Remove(collection);
                    continue;
                }

                foreach ((int index, string hash) in change.Removed)
                {
                    if (!collection.BeatmapMD5Hashes.Contains(hash))
                        collection.BeatmapMD5Hashes.Insert(Math.Min(index, collection.BeatmapMD5Hashes.Count), hash);
                }

                collection.LastModified = DateTimeOffset.UtcNow;
            }
        }));

        /// <summary>Every local collection as it is now, sorted by name.</summary>
        public static List<LocalCollectionSnapshot> Snapshot(RealmAccess realm) => realm.Run(r =>
        {
            r.Refresh();
            return r.All<BeatmapCollection>().AsEnumerable()
                    .Select(c => new LocalCollectionSnapshot(c.ID, c.Name, c.BeatmapMD5Hashes.ToArray()))
                    .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
        });

        /// <summary>
        /// Describes collections for writing to a file, with names and IDs for the installed maps.
        /// </summary>
        public static List<TransferCollection> Describe(RealmAccess realm, IReadOnlyList<LocalCollectionSnapshot> collections) => realm.Run(r =>
        {
            var wanted = new HashSet<string>(collections.SelectMany(c => c.Hashes), StringComparer.OrdinalIgnoreCase);
            var installed = new Dictionary<string, TransferBeatmap>(StringComparer.OrdinalIgnoreCase);

            foreach (var b in r.All<BeatmapInfo>())
            {
                if (b.BeatmapSet?.DeletePending != false || !wanted.Contains(b.MD5Hash))
                    continue;

                installed[b.MD5Hash] = new TransferBeatmap
                {
                    Md5 = b.MD5Hash,
                    BeatmapId = Math.Max(0, b.OnlineID),
                    BeatmapSetId = Math.Max(0, b.BeatmapSet.OnlineID),
                    Artist = b.Metadata.Artist,
                    Title = b.Metadata.Title,
                    Difficulty = b.DifficultyName,
                    RulesetId = (byte)Math.Clamp(b.Ruleset.OnlineID, 0, 3),
                    Stars = Math.Max(0, b.StarRating),
                };
            }

            return collections.Select(c =>
            {
                var result = new TransferCollection { Name = c.Name };
                result.Beatmaps.AddRange(c.Hashes.Select(h => installed.TryGetValue(h, out var b) ? b : new TransferBeatmap { Md5 = h }));
                return result;
            }).ToList();
        });
    }

    /// <summary>
    /// Copies of collections as they were before a change, kept so anything can be recovered by importing them.
    /// </summary>
    public class CollectionBackups
    {
        public const string DIRECTORY = @"collection-backups";

        private const int keep = 20;

        /// <summary>Where the copies are kept.</summary>
        public readonly Storage Storage;

        public CollectionBackups(Storage storage)
        {
            Storage = storage.GetStorageForDirectory(DIRECTORY);
        }

        /// <summary>Saves a copy, removing the oldest ones beyond the last twenty.</summary>
        /// <returns>The file written, relative to <see cref="Storage"/>.</returns>
        public string Write(IReadOnlyList<TransferCollection> collections)
        {
            string stem = $"before-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}";
            string name = stem + CollectionFile.EXTENSION_OSDB;

            // Two backups can be made within the same millisecond.
            for (int i = 2; Storage.Exists(name); i++)
                name = $"{stem}-{i}{CollectionFile.EXTENSION_OSDB}";

            using (var stream = Storage.CreateFileSafely(name))
                CollectionFile.Write(stream, collections, CollectionFileFormat.Osdb);

            foreach (string old in Storage.GetFiles(string.Empty, $"before-*{CollectionFile.EXTENSION_OSDB}").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).Skip(keep))
                Storage.Delete(old);

            return name;
        }
    }
}
