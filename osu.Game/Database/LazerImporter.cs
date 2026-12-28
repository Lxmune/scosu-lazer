// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Humanizer;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Extensions;
using osu.Game.IO;
using osu.Game.Models;
using osu.Game.Rulesets;
using osu.Game.Scoring;
using osu.Game.Skinning;
using Realms;
using Realms.Schema;
using FileInfo = System.IO.FileInfo;

namespace osu.Game.Database
{
    [Flags]
    public enum LazerImportContent
    {
        Beatmaps = 1 << 0,
        Scores = 1 << 1,
        Skins = 1 << 2,
        Collections = 1 << 3,
        All = Beatmaps | Scores | Skins | Collections
    }

    /// <param name="Beatmaps">Beatmap sets which aren't in scosu yet.</param>
    /// <param name="UpdatedBeatmaps">Beatmap sets imported earlier which have changed in osu!lazer since.</param>
    /// <param name="DeletedBeatmaps">Beatmap sets which were deleted from scosu.</param>
    /// <param name="Scores">Scores which aren't in scosu yet.</param>
    /// <param name="Skins">Skins which aren't in scosu yet.</param>
    /// <param name="Collections">Collections which have something scosu's don't.</param>
    /// <param name="Skipped">Items which can't be imported, as some of their files are missing or their ruleset isn't installed.</param>
    public record LazerImportCounts(int Beatmaps = 0, int UpdatedBeatmaps = 0, int DeletedBeatmaps = 0, int Scores = 0, int Skins = 0, int Collections = 0, int Skipped = 0);

    /// <summary>
    /// An import from osu!lazer which can't be done, with a message for the user.
    /// </summary>
    public class LazerImportException : Exception
    {
        public LazerImportException(string message, Exception? inner = null)
            : base(message, inner)
        {
        }
    }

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
        private readonly Storage files;

        public LazerImporter(RealmAccess realm, Storage storage)
        {
            this.realm = realm;
            this.storage = storage;
            files = storage.GetStorageForDirectory(@"files");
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
                var sets = findSets(source, r, record);
                var expected = sets.Where(s => s.Change != Change.Deleted).SelectMany(s => s.Item.DynamicApi.GetList<IRealmObject>(nameof(BeatmapSetInfo.Beatmaps)));

                return new LazerImportCounts(
                    Beatmaps: sets.Count(s => s.Change == Change.New),
                    UpdatedBeatmaps: sets.Count(s => s.Change == Change.Updated),
                    DeletedBeatmaps: sets.Count(s => s.Change == Change.Deleted),
                    Scores: findScores(source, r, record, expected.Select(b => b.DynamicApi.Get<string>(nameof(BeatmapInfo.Hash)))).Count,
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
        /// <param name="beforeBatch">Invoked before each batch, outside of any realm operation. Can be used to pause the import.</param>
        /// <param name="cancellationToken">Stops the import. What has been imported so far stays, and the next import continues from there.</param>
        /// <returns>What was imported.</returns>
        /// <exception cref="LazerImportException">The library can't be used, or there isn't enough space.</exception>
        public LazerImportCounts Import(LazerLibrary library, LazerImportContent content = LazerImportContent.All, bool includeDeleted = false, Action<float>? progress = null, Action? beforeBatch = null,
                                        CancellationToken cancellationToken = default)
        {
            using var source = open(library);
            return new Session(this, library, source, content, includeDeleted, progress, beforeBatch, cancellationToken).Run();
        }

        private Realm open(LazerLibrary library)
        {
            if (library.IsSameAs(storage.GetFullPath(@".")))
                throw new LazerImportException(@"scosu already uses osu!lazer's library, so there is nothing to import.");

            return library.Open();
        }

        /// <summary>
        /// Create a hard link to a file.
        /// </summary>
        /// <returns>Whether it worked. It can't across drives.</returns>
        protected virtual bool TryLink(string source, string destination) => HardLinkHelper.TryCreateHardLink(destination, source);

        /// <summary>
        /// The free space for copies of files, in bytes.
        /// </summary>
        protected virtual long GetAvailableSpace()
        {
            string path = storage.GetFullPath(@".");

            try
            {
                return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(path)! : path).AvailableFreeSpace;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Network locations don't always tell.
                Logger.Log($@"Could not get the free space of {path}: {e.Message}", LoggingTarget.Database);
                return long.MaxValue;
            }
        }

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

        private static string getKey(string hash, Guid id) => hash.Length > 0 ? hash : id.ToString();

        private static string getKey(IRealmObject item) => getKey(item.DynamicApi.Get<string?>(@"Hash") ?? string.Empty, item.DynamicApi.Get<Guid>(@"ID"));

        /// <summary>
        /// Items which osu!lazer shows and which aren't part of the game, once each.
        /// </summary>
        private static IEnumerable<(IRealmObject item, string key)> getItems(Realm source, string table)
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
                string key = getKey(set.Hash, set.ID);
                local.Add(key);

                if (set.OnlineID > 0)
                    localByOnlineID[set.OnlineID] = (set.ID, key);
            }

            var knownOnlineIDs = record.BeatmapSets.Values.Where(id => id > 0).ToHashSet();
            var items = getItems(source, @"BeatmapSet").ToList();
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
            var local = destination.All<ScoreInfo>().AsEnumerable().Select(s => getKey(s.Hash, s.ID)).ToHashSet();
            var candidates = getItems(source, @"Score").Where(s => !local.Contains(s.key) && !record.Scores.Contains(s.key)).Select(s => s.item).ToList();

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

        private static List<IRealmObject> findSkins(Realm source, Realm destination, LazerImportRecord record)
        {
            var local = destination.All<SkinInfo>().Where(s => !s.DeletePending).AsEnumerable().Select(s => getKey(s.Hash, s.ID)).ToHashSet();
            return getItems(source, @"Skin").Where(s => !local.Contains(s.key) && !record.Skins.Contains(s.key)).Select(s => s.item).ToList();
        }

        /// <summary>
        /// Find collections with something to add, and the beatmaps to add to each.
        /// </summary>
        private static List<(IRealmObject item, string name, List<string> beatmaps)> findCollections(Realm source, Realm destination, LazerImportRecord record)
        {
            var local = getCollections(destination.All<BeatmapCollection>().AsEnumerable().Select(c => (c.Name, (IEnumerable<string>)c.BeatmapMD5Hashes)));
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

        private static Dictionary<string, HashSet<string>> getCollections(IEnumerable<(string name, IEnumerable<string> beatmaps)> collections) =>
            collections.GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.SelectMany(c => c.beatmaps).ToHashSet());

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
            private readonly CancellationToken cancellationToken;

            private readonly LazerImportRecord record;

            /// <summary>
            /// The rulesets which can be used, with whether star ratings are from the same version of their calculator.
            /// </summary>
            private readonly Dictionary<string, bool> rulesets;

            /// <summary>
            /// Whether files can be linked. <c>null</c> until the first one.
            /// </summary>
            private bool? canLink;

            private List<SetChange> sets = new List<SetChange>();
            private List<IRealmObject> scores = new List<IRealmObject>();
            private List<IRealmObject> skins = new List<IRealmObject>();
            private LazerImportCounts counts = new LazerImportCounts();

            private int processed;
            private int total;

            public Session(LazerImporter importer, LazerLibrary library, Realm source, LazerImportContent content, bool includeDeleted, Action<float>? progress, Action? beforeBatch,
                           CancellationToken cancellationToken)
            {
                this.importer = importer;
                this.library = library;
                this.source = source;
                this.content = content;
                this.includeDeleted = includeDeleted;
                this.progress = progress;
                this.beforeBatch = beforeBatch;
                this.cancellationToken = cancellationToken;

                record = LazerImportRecord.Load(importer.storage);

                var versions = source.DynamicApi.All(@"Ruleset").ToArray().ToDictionary(r => r.DynamicApi.Get<string>(nameof(RulesetInfo.ShortName)), r => r.DynamicApi.Get<int>(nameof(RulesetInfo.LastAppliedDifficultyVersion)));
                rulesets = importer.realm.Run(r => r.All<RulesetInfo>().Where(ruleset => ruleset.Available).ToArray()
                                                    .ToDictionary(ruleset => ruleset.ShortName, ruleset => versions.TryGetValue(ruleset.ShortName, out int version) && version == ruleset.LastAppliedDifficultyVersion));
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
                            scores = findScores(source, r, record, sets.SelectMany(s => getBeatmaps(s.Item)).Select(b => b.DynamicApi.Get<string>(nameof(BeatmapInfo.Hash))));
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
                    updateRecord();
                }

                Logger.Log($@"Imported from osu!lazer at {library.Path}: {counts}", LoggingTarget.Database);
                return counts;
            }

            private void importSets()
            {
                var orphanedScores = importer.realm.Run(r => r.All<ScoreInfo>().AsEnumerable().Where(s => s.BeatmapInfo?.BeatmapSet?.DeletePending != false).Select(s => s.BeatmapHash).ToHashSet());

                import(sets, s => s.Item, s => getBeatmaps(s.Item).Any(), (r, change) =>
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

                var beatmaps = importer.realm.Run(LazerImporter.getBeatmaps);

                // Without the ones which turned out not to have their beatmap.
                import(scores, s => s, s => beatmaps.ContainsKey(getBeatmapHash(s)) && isRulesetAvailable(s), (r, item) =>
                {
                    var score = (ScoreInfo)addRow(r, item);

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
                addRow(r, item);
                counts = counts with { Skins = counts.Skins + 1 };
            });

            private void importCollections()
            {
                cancellationToken.ThrowIfCancellationRequested();

                importer.realm.Write(r =>
                {
                    foreach ((var item, string name, var beatmaps) in findCollections(source, r, record))
                    {
                        var collection = r.All<BeatmapCollection>().FirstOrDefault(c => c.Name == name);

                        if (collection == null)
                            addRow(r, item);
                        else
                        {
                            foreach (string beatmap in beatmaps)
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
                    cancellationToken.ThrowIfCancellationRequested();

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

            /// <summary>
            /// Remember what is in both libraries now.
            /// </summary>
            private void updateRecord()
            {
                importer.realm.Run(r =>
                {
                    var localSets = r.All<BeatmapSetInfo>().Where(s => !s.DeletePending).AsEnumerable().Select(s => getKey(s.Hash, s.ID)).ToHashSet();

                    foreach ((var item, string key) in getItems(source, @"BeatmapSet").Where(i => localSets.Contains(i.key)))
                        record.BeatmapSets[key] = item.DynamicApi.Get<int>(nameof(BeatmapSetInfo.OnlineID));

                    var localScores = r.All<ScoreInfo>().AsEnumerable().Select(s => getKey(s.Hash, s.ID)).ToHashSet();
                    record.Scores.UnionWith(getItems(source, @"Score").Select(i => i.key).Where(localScores.Contains));

                    var localSkins = r.All<SkinInfo>().AsEnumerable().Select(s => getKey(s.Hash, s.ID)).ToHashSet();
                    record.Skins.UnionWith(getItems(source, @"Skin").Select(i => i.key).Where(localSkins.Contains));

                    var localCollections = LazerImporter.getCollections(r.All<BeatmapCollection>().AsEnumerable().Select(c => (c.Name, (IEnumerable<string>)c.BeatmapMD5Hashes)));

                    foreach (var item in source.DynamicApi.All(@"BeatmapCollection"))
                    {
                        string name = item.DynamicApi.Get<string>(nameof(BeatmapCollection.Name));

                        if (!localCollections.TryGetValue(name, out var beatmaps))
                            continue;

                        if (!record.Collections.TryGetValue(name, out var known))
                            record.Collections[name] = known = new HashSet<string>();

                        known.UnionWith(item.DynamicApi.GetList<string>(nameof(BeatmapCollection.BeatmapMD5Hashes)).Where(beatmaps.Contains));
                    }
                });

                record.Save(importer.storage);
            }

            #region Files

            private static IEnumerable<string?> getFiles(IRealmObject item) =>
                item.DynamicApi.GetList<IEmbeddedObject>(@"Files").Select(f => f.DynamicApi.Get<IRealmObject?>(nameof(RealmNamedFileUsage.File))?.DynamicApi.Get<string>(nameof(RealmFile.Hash)));

            /// <returns>Whether all files of an item are available.</returns>
            private bool tryAddFiles(IRealmObject item)
            {
                foreach (string? hash in getFiles(item).ToArray())
                {
                    if (hash == null || !tryAddFile(hash))
                    {
                        Logger.Log($@"Not importing {item.ObjectSchema!.Name} {item.DynamicApi.Get<Guid>(@"ID")} from osu!lazer, as file {hash} is missing.", LoggingTarget.Database);
                        return false;
                    }
                }

                return true;
            }

            private bool tryAddFile(string hash)
            {
                var original = new FileInfo(library.GetFilePath(hash));
                var file = new FileInfo(importer.files.GetFullPath(new RealmFile { Hash = hash }.GetStoragePath()));

                if (!original.Exists)
                    return file.Exists;

                if (file.Exists)
                {
                    if (file.Length == original.Length)
                        return true;

                    // Only a part of it was written.
                    file.Delete();
                }

                file.Directory!.Create();

                if (canLink != false && importer.TryLink(original.FullName, file.FullName))
                {
                    canLink = true;
                    return true;
                }

                if (canLink == null)
                {
                    canLink = false;
                    checkSpace();
                }

                string temporary = $@"{file.FullName}.tmp";

                try
                {
                    original.CopyTo(temporary, true);
                    File.Move(temporary, file.FullName, true);
                }
                catch
                {
                    File.Delete(temporary);
                    throw;
                }

                return true;
            }

            /// <summary>
            /// Make sure everything fits before copying anything.
            /// </summary>
            private void checkSpace()
            {
                long available = importer.GetAvailableSpace();
                long needed = 0;

                foreach (string? hash in sets.Select(s => s.Item).Concat(scores).Concat(skins).SelectMany(getFiles).Distinct())
                {
                    if (hash == null || importer.files.Exists(new RealmFile { Hash = hash }.GetStoragePath()))
                        continue;

                    var original = new FileInfo(library.GetFilePath(hash));

                    if (original.Exists)
                        needed += original.Length;
                }

                if (needed > available)
                {
                    throw new LazerImportException(
                        $@"osu!lazer's library is on another drive, so its files have to be copied. This needs {needed.Bytes().Humanize(@"0.#")}, and only {available.Bytes().Humanize(@"0.#")} are free.");
                }
            }

            #endregion

            #region Rows

            private IEnumerable<IRealmObject> getBeatmaps(IRealmObject set) => set.DynamicApi.GetList<IRealmObject>(nameof(BeatmapSetInfo.Beatmaps)).Where(isRulesetAvailable);

            private bool isRulesetAvailable(IRealmObject item) =>
                item.DynamicApi.Get<IRealmObject?>(@"Ruleset")?.DynamicApi.Get<string>(nameof(RulesetInfo.ShortName)) is string ruleset && rulesets.ContainsKey(ruleset);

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
                var beatmaps = getBeatmaps(item).ToArray();

                bool isOnlineIDUsed = beatmaps.Select(b => b.DynamicApi.Get<int>(nameof(BeatmapInfo.OnlineID))).Any(id => id > 0 && destination.All<BeatmapInfo>().Any(b => b.OnlineID == id));

                var set = (BeatmapSetInfo)addRow(destination, item);

                foreach (var beatmapItem in beatmaps)
                {
                    var beatmap = (BeatmapInfo)addRow(destination, beatmapItem);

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

            /// <summary>
            /// Add a copy of an item, with everything scosu has a place for.
            /// </summary>
            private static IRealmObject addRow(Realm destination, IRealmObject item)
            {
                string table = item.ObjectSchema!.Name;
                IRealmObject copy;

                if (item.ObjectSchema.TryFindProperty(@"ID", out _))
                {
                    var id = item.DynamicApi.Get<Guid>(@"ID");

                    if (destination.DynamicApi.Find(table, id) != null)
                        id = Guid.NewGuid();

                    copy = (IRealmObject)destination.DynamicApi.CreateObject(table, id);
                }
                else
                    copy = (IRealmObject)destination.DynamicApi.CreateObject(table);

                copyFields(destination, item, copy);
                return copy;
            }

            private static void copyFields(Realm destination, IRealmObjectBase item, IRealmObjectBase copy)
            {
                foreach (var field in copy.ObjectSchema!)
                {
                    string name = field.Name;

                    if (field.IsPrimaryKey || field.LinkOriginPropertyName != null || !item.ObjectSchema!.TryFindProperty(name, out _))
                        continue;

                    if (field.Type.HasFlag(PropertyType.Array))
                        copyList(destination, item, copy, field);
                    else if (field.ObjectType == null)
                        copy.DynamicApi.Set(name, item.DynamicApi.Get<RealmValue>(name));
                    else if (item.DynamicApi.Get<IRealmObjectBase?>(name) is IRealmObjectBase child)
                    {
                        if (child is IEmbeddedObject)
                            copyFields(destination, child, destination.DynamicApi.CreateEmbeddedObjectForProperty(copy, name));
                        else if (getLinked(destination, (IRealmObject)child) is IRealmObject linked)
                            copy.DynamicApi.Set(name, RealmValue.Object(linked));
                    }
                }
            }

            private static IRealmObject? getLinked(Realm destination, IRealmObject item)
            {
                switch (item.ObjectSchema!.Name)
                {
                    case @"File":
                        string hash = item.DynamicApi.Get<string>(nameof(RealmFile.Hash));
                        return destination.Find<RealmFile>(hash) ?? destination.Add(new RealmFile { Hash = hash });

                    case @"Ruleset":
                        return destination.Find<RulesetInfo>(item.DynamicApi.Get<string>(nameof(RulesetInfo.ShortName)));

                    case @"BeatmapMetadata":
                        return addRow(destination, item);

                    default:
                        // Between a beatmap set, its beatmaps and their scores, which are linked once they are all there.
                        return null;
                }
            }

            private static void copyList(Realm destination, IRealmObjectBase item, IRealmObjectBase copy, Property field)
            {
                string name = field.Name;

                if (field.ObjectType == null)
                {
                    var values = copy.DynamicApi.GetList<RealmValue>(name);

                    foreach (var value in item.DynamicApi.GetList<RealmValue>(name))
                        values.Add(value);
                }
                else if (destination.Schema.TryFindObjectSchema(field.ObjectType, out var schema) && schema.BaseType == ObjectSchema.ObjectType.EmbeddedObject)
                {
                    var values = copy.DynamicApi.GetList<IEmbeddedObject>(name);

                    foreach (var value in item.DynamicApi.GetList<IEmbeddedObject>(name))
                        copyFields(destination, value, destination.DynamicApi.AddEmbeddedObjectToList(values));
                }
            }

            #endregion
        }
    }
}
