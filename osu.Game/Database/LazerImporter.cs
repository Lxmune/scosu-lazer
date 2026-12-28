// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Models;
using osu.Game.Rulesets;
using osu.Game.Scoring;
using osu.Game.Skinning;
using Realms;
using Realms.Schema;

namespace osu.Game.Database
{
    /// <summary>
    /// Brings scosu's library up to date with osu!lazer's, which is only ever read. Can be repeated at any time.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Files are hard links where possible, which takes no space. Otherwise they are copied.</item>
    /// <item>What was deleted from osu!lazer stays in scosu, and what was deleted from scosu isn't brought back unless asked for.</item>
    /// <item>Items are copied as they are in the database rather than imported from their files again. This is much faster, and keeps what isn't in the files.</item>
    /// </list>
    /// </remarks>
    public class LazerImporter
    {
        /// <summary>
        /// The number of items to add in one write transaction.
        /// </summary>
        private const int batch_size = 50;

        private readonly RealmAccess realm;
        private readonly Storage storage;

        public LazerImporter(RealmAccess realm, Storage storage)
        {
            this.realm = realm;
            this.storage = storage;
        }

        /// <summary>
        /// Count what an import would bring, without importing anything.
        /// </summary>
        /// <exception cref="LazerImportException">The library can't be used.</exception>
        public LazerImportCounts GetChanges(LazerLibrary library)
        {
            using var source = open(library);
            var record = LazerImportRecord.Load(storage);

            return realm.Run(r =>
            {
                // What can't be imported would be new forever.
                var rulesets = getRulesets(source, r);
                var sets = findSets(source, r, record).Where(s => getBeatmaps(s.Item, rulesets).Any()).ToList();
                var expected = sets.Where(s => s.Change != Change.Deleted).SelectMany(s => getBeatmaps(s.Item, rulesets));

                return new LazerImportCounts(
                    Beatmaps: sets.Count(s => s.Change == Change.New),
                    UpdatedBeatmaps: sets.Count(s => s.Change == Change.Updated),
                    DeletedBeatmaps: sets.Count(s => s.Change == Change.Deleted),
                    Scores: findScores(source, r, record, expected.Select(b => b.DynamicApi.Get<string>(nameof(BeatmapInfo.Hash)))).Count(s => isRulesetAvailable(s, rulesets)),
                    Skins: findSkins(source, r, record).Count,
                    Collections: findCollections(source, r, record).Count);
            });
        }

        /// <summary>
        /// Import everything which is new or updated.
        /// </summary>
        /// <param name="library">The library to import from.</param>
        /// <param name="content">What to import. Scores are only imported along with or after their beatmaps.</param>
        /// <param name="includeDeleted">Whether to bring back beatmaps which were deleted from scosu.</param>
        /// <param name="progress">Invoked with the progress, from 0 to 1.</param>
        /// <param name="beforeBatch">Invoked before each batch, outside of any realm operation. Can wait to pause the import, or throw to stop it: what has been imported so far stays, and the next import continues from there.</param>
        /// <returns>What was imported.</returns>
        /// <exception cref="LazerImportException">The library can't be used, or there isn't enough space.</exception>
        public LazerImportCounts Import(LazerLibrary library, LazerImportContent content = LazerImportContent.All, bool includeDeleted = false, Action<float>? progress = null, Action? beforeBatch = null)
        {
            using var source = open(library);
            return new Session(this, library, source, content, includeDeleted, progress, beforeBatch).Run();
        }

        private Realm open(LazerLibrary library)
        {
            if (library.IsSameAs(storage.GetFullPath(@".")))
                throw new LazerImportException(@"scosu already uses osu!lazer's library, so there is nothing to import.");

            return library.Open();
        }

        protected virtual LibraryFileTransfer CreateFileTransfer(Storage source, Storage destination, Func<IEnumerable<string>> getAllHashes) =>
            new LibraryFileTransfer(source, destination, getAllHashes);

        #region Finding changes

        private enum Change
        {
            New,
            Updated,
            Deleted
        }

        /// <param name="Item">The beatmap set in osu!lazer's library.</param>
        /// <param name="Change">What happened to it.</param>
        /// <param name="Replaces">The beatmap set in scosu's library it is an update of.</param>
        private record SetChange(IRealmObject Item, Change Change, Guid? Replaces = null);

        internal static string GetKey(string hash, Guid id) => hash.Length > 0 ? hash : id.ToString();

        internal static HashSet<string> GetKeys<T>(IQueryable<T> items) where T : IHasRealmFiles, IHasGuidPrimaryKey => items.AsEnumerable().Select(i => GetKey(i.Hash, i.ID)).ToHashSet();

        private static string getKey(IRealmObject item) => GetKey(item.DynamicApi.Get<string?>(@"Hash") ?? string.Empty, item.DynamicApi.Get<Guid>(@"ID"));

        /// <summary>
        /// Items which osu!lazer shows and which aren't part of the game, once each.
        /// </summary>
        internal static IEnumerable<(IRealmObject item, string key)> GetItems(Realm source, string table)
        {
            var seen = new HashSet<string>();
            source.Schema.TryFindObjectSchema(table, out var schema);
            bool hasProtected = schema!.TryFindProperty(@"Protected", out _);

            foreach (var item in source.DynamicApi.All(table))
            {
                if (item.DynamicApi.Get<bool>(@"DeletePending") || (hasProtected && item.DynamicApi.Get<bool>(@"Protected")))
                    continue;

                string key = getKey(item);

                if (seen.Add(key))
                    yield return (item, key);
            }
        }

        private static List<SetChange> findSets(Realm source, Realm destination, LazerImportRecord record)
        {
            var local = new HashSet<string>();
            var localByOnlineID = new Dictionary<int, (Guid id, string key)>();

            foreach (var set in destination.All<BeatmapSetInfo>().Where(s => !s.DeletePending))
            {
                string key = GetKey(set.Hash, set.ID);
                local.Add(key);

                if (set.OnlineID > 0)
                    localByOnlineID[set.OnlineID] = (set.ID, key);
            }

            var knownOnlineIDs = record.BeatmapSets.Values.Where(id => id > 0).ToHashSet();
            var items = GetItems(source, @"BeatmapSet").ToList();
            var keys = items.Select(i => i.key).ToHashSet();
            var changes = new List<SetChange>();

            foreach ((var item, string key) in items)
            {
                if (local.Contains(key))
                    continue;

                int onlineId = item.DynamicApi.Get<int>(nameof(BeatmapSetInfo.OnlineID));

                if (onlineId > 0 && localByOnlineID.TryGetValue(onlineId, out var other))
                {
                    // Anything which isn't from osu!lazer was downloaded, updated or edited in scosu, and may well be the later one.
                    if (record.BeatmapSets.ContainsKey(other.key) && !keys.Contains(other.key))
                        changes.Add(new SetChange(item, Change.Updated, other.id));
                }
                else if (record.BeatmapSets.ContainsKey(key) || knownOnlineIDs.Contains(onlineId))
                    changes.Add(new SetChange(item, Change.Deleted));
                else
                    changes.Add(new SetChange(item, Change.New));
            }

            return changes;
        }

        /// <param name="source">osu!lazer's library.</param>
        /// <param name="destination">scosu's library.</param>
        /// <param name="record">What was imported earlier.</param>
        /// <param name="expectedBeatmaps">The hashes of beatmaps which are about to be imported.</param>
        private static List<IRealmObject> findScores(Realm source, Realm destination, LazerImportRecord record, IEnumerable<string>? expectedBeatmaps = null)
        {
            var local = GetKeys(destination.All<ScoreInfo>());
            var candidates = GetItems(source, @"Score").Where(s => !local.Contains(s.key) && !record.Scores.Contains(s.key)).Select(s => s.item).ToList();

            if (candidates.Count == 0)
                return candidates;

            var beatmaps = expectedBeatmaps?.ToHashSet() ?? new HashSet<string>();
            beatmaps.UnionWith(getBeatmaps(destination).Keys);

            return candidates.Where(s => beatmaps.Contains(s.DynamicApi.Get<string>(nameof(ScoreInfo.BeatmapHash)))).ToList();
        }

        /// <summary>
        /// The available beatmaps by their hash.
        /// </summary>
        private static Dictionary<string, Guid> getBeatmaps(Realm realm)
        {
            var beatmaps = new Dictionary<string, Guid>();

            foreach (var set in realm.All<BeatmapSetInfo>().Where(s => !s.DeletePending))
            {
                foreach (var beatmap in set.Beatmaps)
                    beatmaps[beatmap.Hash] = beatmap.ID;
            }

            return beatmaps;
        }

        /// <summary>
        /// The rulesets which can be used, with whether osu!lazer's star ratings are from the same version of their calculator or a later one.
        /// </summary>
        private static Dictionary<string, bool> getRulesets(Realm source, Realm destination)
        {
            var versions = source.DynamicApi.All(@"Ruleset").ToArray().ToDictionary(r => r.DynamicApi.Get<string>(nameof(RulesetInfo.ShortName)), r => r.DynamicApi.Get<int>(nameof(RulesetInfo.LastAppliedDifficultyVersion)));

            return destination.All<RulesetInfo>().Where(r => r.Available).ToArray()
                              .ToDictionary(r => r.ShortName, r => versions.TryGetValue(r.ShortName, out int version) && version >= r.LastAppliedDifficultyVersion);
        }

        private static bool isRulesetAvailable(IRealmObject item, Dictionary<string, bool> rulesets) =>
            item.DynamicApi.Get<IRealmObject?>(@"Ruleset")?.DynamicApi.Get<string>(nameof(RulesetInfo.ShortName)) is string ruleset && rulesets.ContainsKey(ruleset);

        /// <summary>
        /// The beatmaps of a set in osu!lazer's library which can be imported.
        /// </summary>
        private static IEnumerable<IRealmObject> getBeatmaps(IRealmObject set, Dictionary<string, bool> rulesets) =>
            set.DynamicApi.GetList<IRealmObject>(nameof(BeatmapSetInfo.Beatmaps)).Where(b => isRulesetAvailable(b, rulesets));

        private static List<IRealmObject> findSkins(Realm source, Realm destination, LazerImportRecord record)
        {
            var local = GetKeys(destination.All<SkinInfo>().Where(s => !s.DeletePending));
            return GetItems(source, @"Skin").Where(s => !local.Contains(s.key) && !record.Skins.Contains(s.key)).Select(s => s.item).ToList();
        }

        /// <summary>
        /// Find collections with something to add, and the beatmaps to add to each.
        /// </summary>
        private static List<(IRealmObject item, string name, List<string> beatmaps)> findCollections(Realm source, Realm destination, LazerImportRecord record)
        {
            var local = GetCollections(destination);
            var changes = new List<(IRealmObject, string, List<string>)>();
            var seen = new HashSet<string>();

            foreach (var item in source.DynamicApi.All(@"BeatmapCollection"))
            {
                string name = item.DynamicApi.Get<string>(nameof(BeatmapCollection.Name));
                bool isLocal = local.TryGetValue(name, out var localBeatmaps);
                bool isKnown = record.Collections.TryGetValue(name, out var knownBeatmaps);

                // Deleted from scosu, or renamed.
                if (isKnown && !isLocal)
                    continue;

                var beatmaps = item.DynamicApi.GetList<string>(nameof(BeatmapCollection.BeatmapMD5Hashes))
                                   .Where(b => localBeatmaps?.Contains(b) != true && knownBeatmaps?.Contains(b) != true).Distinct().ToList();

                if (beatmaps.Count > 0 || (!isLocal && seen.Add(name)))
                    changes.Add((item, name, beatmaps));
            }

            return changes;
        }

        internal static Dictionary<string, HashSet<string>> GetCollections(Realm realm) =>
            realm.All<BeatmapCollection>().AsEnumerable().GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.SelectMany(c => c.BeatmapMD5Hashes).ToHashSet());

        #endregion

        /// <summary>
        /// One import.
        /// </summary>
        private class Session
        {
            private readonly LazerImporter importer;
            private readonly LazerLibrary library;
            private readonly Realm source;
            private readonly LazerImportContent content;
            private readonly bool includeDeleted;
            private readonly Action<float>? progress;
            private readonly Action? beforeBatch;

            private readonly LazerImportRecord record;

            private readonly Dictionary<string, bool> rulesets;

            private readonly LibraryFileTransfer files;

            private List<SetChange> sets = new List<SetChange>();
            private List<IRealmObject> scores = new List<IRealmObject>();
            private List<IRealmObject> skins = new List<IRealmObject>();
            private LazerImportCounts counts = new LazerImportCounts();

            private int processed;
            private int total;

            public Session(LazerImporter importer, LazerLibrary library, Realm source, LazerImportContent content, bool includeDeleted, Action<float>? progress, Action? beforeBatch)
            {
                this.importer = importer;
                this.library = library;
                this.source = source;
                this.content = content;
                this.includeDeleted = includeDeleted;
                this.progress = progress;
                this.beforeBatch = beforeBatch;

                record = LazerImportRecord.Load(importer.storage);
                files = importer.CreateFileTransfer(new NativeStorage(library.Path), importer.storage, () => sets.Select(s => s.Item).Concat(scores).Concat(skins).SelectMany(getFiles).OfType<string>());

                rulesets = importer.realm.Run(r => getRulesets(source, r));
            }

            public LazerImportCounts Run()
            {
                try
                {
                    importer.realm.Run(r =>
                    {
                        if (content.HasFlag(LazerImportContent.Beatmaps))
                            sets = findSets(source, r, record).Where(s => includeDeleted || s.Change != Change.Deleted).ToList();

                        if (content.HasFlag(LazerImportContent.Skins))
                            skins = findSkins(source, r, record);

                        if (content.HasFlag(LazerImportContent.Scores))
                            scores = findScores(source, r, record, sets.SelectMany(s => getBeatmaps(s.Item, rulesets)).Select(b => b.DynamicApi.Get<string>(nameof(BeatmapInfo.Hash))));
                    });

                    total = sets.Count + skins.Count + scores.Count;

                    importSets();
                    importScores();
                    importSkins();

                    if (content.HasFlag(LazerImportContent.Collections))
                        importCollections();

                    progress?.Invoke(1);
                }
                finally
                {
                    // Also after a part of it. Otherwise, what gets deleted from that part would be back with the next import.
                    importer.realm.Run(r => record.Update(source, r));
                    record.Save(importer.storage);
                }

                Logger.Log($@"Imported from osu!lazer at {library.Path}: {counts}", LoggingTarget.Database);
                return counts;
            }

            private void importSets()
            {
                var orphanedScores = importer.realm.Run(r => r.All<ScoreInfo>().AsEnumerable().Where(s => s.BeatmapInfo?.BeatmapSet?.DeletePending != false).Select(s => s.BeatmapHash).ToHashSet());

                import(sets, s => s.Item, s => getBeatmaps(s.Item, rulesets).Any(), (r, change) =>
                {
                    int onlineId = change.Item.DynamicApi.Get<int>(nameof(BeatmapSetInfo.OnlineID));

                    var original = change.Replaces is Guid replaced ? r.Find<BeatmapSetInfo>(replaced) : null;

                    if (original != null)
                        original.DeletePending = true;

                    if (onlineId > 0)
                        disassociateDeletedSets(r, onlineId);

                    var set = addSet(r, change.Item);

                    if (original != null)
                        BeatmapImporter.ReplaceWithUpdate(r, original, set);

                    // Scores persist when a beatmap is deleted.
                    foreach (var beatmap in set.Beatmaps.Where(b => orphanedScores.Contains(b.Hash)))
                        beatmap.UpdateLocalScores(r);

                    counts = change.Change switch
                    {
                        Change.New => counts with { Beatmaps = counts.Beatmaps + 1 },
                        Change.Updated => counts with { UpdatedBeatmaps = counts.UpdatedBeatmaps + 1 },
                        _ => counts with { DeletedBeatmaps = counts.DeletedBeatmaps + 1 },
                    };
                });
            }

            private void importScores()
            {
                if (scores.Count == 0)
                    return;

                var beatmaps = importer.realm.Run(getBeatmaps);

                // Without the ones which turned out not to have their beatmap.
                import(scores, s => s, s => beatmaps.ContainsKey(getBeatmapHash(s)) && isRulesetAvailable(s, rulesets), (r, item) =>
                {
                    var score = (ScoreInfo)RealmItemCopier.Copy(r, item);

                    score.BeatmapInfo = r.Find<BeatmapInfo>(beatmaps[getBeatmapHash(item)]);
                    // These are for osu!'s server. scosu's has other scores with the same ones.
                    score.OnlineID = -1;
                    score.LegacyOnlineID = -1;

                    counts = counts with { Scores = counts.Scores + 1 };
                });

                static string getBeatmapHash(IRealmObject score) => score.DynamicApi.Get<string>(nameof(ScoreInfo.BeatmapHash));
            }

            private void importSkins() => import(skins, s => s, _ => true, (r, item) =>
            {
                RealmItemCopier.Copy(r, item);
                counts = counts with { Skins = counts.Skins + 1 };
            });

            private void importCollections()
            {
                beforeBatch?.Invoke();

                importer.realm.Write(r =>
                {
                    foreach ((var item, string name, var beatmaps) in findCollections(source, r, record))
                    {
                        var collection = r.All<BeatmapCollection>().FirstOrDefault(c => c.Name == name);

                        if (collection == null)
                            RealmItemCopier.Copy(r, item);
                        else
                        {
                            // osu!lazer may have several with the same name, and the first is in here by now.
                            foreach (string beatmap in beatmaps.Except(collection.BeatmapMD5Hashes.AsEnumerable()).ToList())
                                collection.BeatmapMD5Hashes.Add(beatmap);

                            collection.LastModified = DateTimeOffset.UtcNow;
                        }

                        counts = counts with { Collections = counts.Collections + 1 };
                    }
                });
            }

            private void import<T>(List<T> items, Func<T, IRealmObject> getRow, Func<T, bool> canImport, Action<Realm, T> add)
            {
                foreach (var batch in items.Chunk(batch_size))
                {
                    beforeBatch?.Invoke();

                    // Files are in place before anything references them.
                    importer.realm.ArchiveImportLock.EnterReadLock();

                    try
                    {
                        var ready = batch.Where(item => canImport(item) && tryAddFiles(getRow(item))).ToList();

                        importer.realm.Write(r =>
                        {
                            foreach (var item in ready)
                                add(r, item);
                        });

                        counts = counts with { Skipped = counts.Skipped + batch.Length - ready.Count };
                    }
                    finally
                    {
                        importer.realm.ArchiveImportLock.ExitReadLock();
                    }

                    processed += batch.Length;
                    progress?.Invoke((float)processed / total);
                }
            }

            #region Files

            private static IEnumerable<string?> getFiles(IRealmObject item) =>
                item.DynamicApi.GetList<IEmbeddedObject>(@"Files").Select(f => f.DynamicApi.Get<IRealmObject?>(nameof(RealmNamedFileUsage.File))?.DynamicApi.Get<string>(nameof(RealmFile.Hash)));

            /// <returns>Whether all files of an item are available.</returns>
            private bool tryAddFiles(IRealmObject item)
            {
                foreach (string? hash in getFiles(item).ToArray())
                {
                    if (hash == null || !files.TryAdd(hash))
                    {
                        Logger.Log($@"Not importing {item.ObjectSchema!.Name} {item.DynamicApi.Get<Guid>(@"ID")} from osu!lazer, as file {hash} is missing.", LoggingTarget.Database);
                        return false;
                    }
                }

                return true;
            }

            #endregion

            #region Rows

            /// <summary>
            /// Free an online ID from deleted beatmap sets, as for any other import.
            /// </summary>
            private static void disassociateDeletedSets(Realm destination, int onlineId)
            {
                foreach (var deleted in destination.All<BeatmapSetInfo>().Where(s => s.OnlineID == onlineId && s.DeletePending).ToArray())
                {
                    deleted.OnlineID = -1;

                    foreach (var beatmap in deleted.Beatmaps)
                        beatmap.ResetOnlineInfo();
                }
            }

            private BeatmapSetInfo addSet(Realm destination, IRealmObject item)
            {
                var beatmaps = getBeatmaps(item, rulesets).ToArray();

                bool isOnlineIDUsed = beatmaps.Select(b => b.DynamicApi.Get<int>(nameof(BeatmapInfo.OnlineID))).Any(id => id > 0 && destination.All<BeatmapInfo>().Any(b => b.OnlineID == id));

                var set = (BeatmapSetInfo)RealmItemCopier.Copy(destination, item);

                foreach (var beatmapItem in beatmaps)
                {
                    var beatmap = (BeatmapInfo)RealmItemCopier.Copy(destination, beatmapItem);

                    beatmap.BeatmapSet = set;
                    set.Beatmaps.Add(beatmap);

                    if (!rulesets[beatmap.Ruleset.ShortName])
                        beatmap.StarRating = -1;

                    if (isOnlineIDUsed)
                        beatmap.ResetOnlineInfo();
                }

                if (isOnlineIDUsed)
                    set.OnlineID = -1;

                return set;
            }

            #endregion
        }
    }
}
