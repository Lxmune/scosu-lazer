// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Collections.Transfer;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Collections.Sync
{
    /// <summary>
    /// The situation changed between previewing and applying, so nothing was done. Review again.
    /// </summary>
    public class CollectionSyncConflictException : Exception, IHasLocalisableMessage
    {
        public LocalisableString LocalisableMessage { get; }

        public CollectionSyncConflictException(LocalisableString message)
            : base(message.ToEnglish())
        {
            LocalisableMessage = message;
        }
    }

    /// <summary>
    /// A local collection, an online one, or both, as fetched for a preview.
    /// </summary>
    public class SyncSession
    {
        /// <summary>Who was signed in; the session is only good for them.</summary>
        public required CollectionAccount Account { get; init; }

        /// <summary>Null when saving an online collection as a new local one.</summary>
        public LocalCollectionSnapshot? Local { get; init; }

        /// <summary>Null when publishing a local collection for the first time.</summary>
        public APILibraryCollection? Online { get; init; }

        public CollectionLink? Link { get; init; }

        public required IReadOnlyList<SyncEntry> LocalEntries { get; init; }
        public required IReadOnlyList<SyncEntry> OnlineEntries { get; init; }

        public IReadOnlyList<SyncEntry> Base => Link?.Base ?? (IReadOnlyList<SyncEntry>)Array.Empty<SyncEntry>();

        public bool IsPublish => Online == null;
        public bool CanPush => Online == null || Online.OwnerId == Account.UserId;
        public string Name => Online?.Name ?? Local!.Name;

        /// <summary>
        /// What applying would do, with choices which aren't possible here (uploading to someone else's collection) turned off.
        /// </summary>
        public CollectionSyncPlan Plan(SyncChoices choices)
        {
            choices = choices with { Push = choices.Push && CanPush, Pull = choices.Pull && Online != null };
            return CollectionSyncPlan.Create(Base, LocalEntries, OnlineEntries, choices, APIBeatmapCollection.MAX_BEATMAPS);
        }
    }

    /// <summary>What <see cref="CollectionLibrary.ApplyAsync"/> did.</summary>
    public record SyncOutcome(Guid LocalId, long OnlineId, int AddedHere, int RemovedHere, int AddedOnline, int RemovedOnline, string? Backup);

    /// <summary>
    /// The last local change made, so it can be reversed.
    /// </summary>
    public class UndoRecord
    {
        /// <summary>"Undo ...", for a button.</summary>
        public required LocalisableString UndoText { get; init; }

        /// <summary>What to say once it's undone.</summary>
        public required LocalisableString UndoneText { get; init; }

        public required IReadOnlyList<AppliedChange> Changes { get; init; }
        public CollectionAccount? Account { get; init; }
        public Guid? LinkedLocalId { get; init; }
        public CollectionLink? PreviousLink { get; init; }
    }

    /// <summary>
    /// Everything the collection library does: files, previews, publishing and synchronising.
    /// Every operation which changes something is preceded by a preview the player has seen, except the
    /// opt-in automatic updates, which only ever append.
    /// </summary>
    public class CollectionLibrary
    {
        /// <summary>
        /// The most resolve requests made for one preview.
        /// </summary>
        private const int max_resolve_batches = 20;

        private readonly RealmAccess realm;

        // One change at a time, so automatic updates can't interleave with what the player is doing.
        private readonly SemaphoreSlim writeLock = new SemaphoreSlim(1, 1);

        public readonly ICollectionRemote Remote;
        public readonly CollectionLinkStore Links;
        public readonly CollectionBackups Backups;

        public UndoRecord? LastChange { get; private set; }

        public CollectionLibrary(RealmAccess realm, Storage storage, ICollectionRemote remote)
        {
            this.realm = realm;
            Remote = remote;
            Links = new CollectionLinkStore(storage);
            Backups = new CollectionBackups(storage);
        }

        public List<LocalCollectionSnapshot> LocalCollections() => CollectionChanges.Snapshot(realm);

        public IReadOnlySet<string> InstalledHashes() => new HashSet<string>(createIndex().ByHash.Keys, StringComparer.OrdinalIgnoreCase);

        #region Files

        /// <summary>
        /// Reads a collection file and previews importing it.
        /// </summary>
        /// <exception cref="CollectionFileException">The file is missing, unreadable, damaged, unsupported or too large.</exception>
        public Task<CollectionImportPlan> PlanImportAsync(string path, CancellationToken cancellationToken = default) => Task.Run(() =>
            PlanImport(readFile(path, cancellationToken)), cancellationToken);

        private static List<TransferCollection> readFile(string path, CancellationToken cancellationToken)
        {
            try
            {
                using var stream = File.OpenRead(path);
                return CollectionFile.Read(stream, cancellationToken);
            }
            catch (CollectionFileException)
            {
                throw;
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                throw new CollectionFileException(ScosuCollectionErrorStrings.FileMissing, e);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                throw new CollectionFileException(ScosuCollectionErrorStrings.FileUnreadable, e);
            }
        }

        /// <summary>
        /// Previews importing <paramref name="incoming"/> without changing anything.
        /// </summary>
        public CollectionImportPlan PlanImport(IReadOnlyList<TransferCollection> incoming)
        {
            var index = createIndex();

            return CollectionImportPlan.Create(incoming, LocalCollections(), new HashSet<string>(index.ByHash.Keys, StringComparer.OrdinalIgnoreCase),
                id => index.ById.TryGetValue(id, out var installed) ? installed.Md5 : null);
        }

        /// <summary>
        /// Carries out a previewed import, all of it or none. A backup is made of anything which gains maps.
        /// </summary>
        /// <exception cref="CollectionSyncConflictException">A collection to merge into was deleted since the preview.</exception>
        public Task<IReadOnlyList<AppliedChange>> ApplyImportAsync(CollectionImportPlan plan) => exclusively<IReadOnlyList<AppliedChange>>(() =>
        {
            var current = LocalCollections();

            if (plan.Items.Any(i => i.Action == ImportAction.Merge && i.NewBeatmaps.Count > 0 && current.All(c => c.Id != i.Existing!.Id)))
                throw new CollectionSyncConflictException(ScosuCollectionErrorStrings.ImportTargetDeleted);

            var changes = plan.Items.Where(i => i.Action == ImportAction.Create || (i.Action == ImportAction.Merge && i.NewBeatmaps.Count > 0))
                              // Applying a plan twice must not make a second copy of what was new the first time.
                              .Where(i => i.Status != ImportStatus.New || !current.Any(c => holds(c, i)))
                              .Select(i => new CollectionChange
                              {
                                  Id = i.Action == ImportAction.Merge ? i.Existing!.Id : null,
                                  Name = i.Name,
                                  Add = (i.Action == ImportAction.Merge ? i.NewBeatmaps : i.Beatmaps).Select(b => b.Md5).ToList(),
                              })
                              .ToList();

            if (changes.Count == 0)
                return Task.FromResult<IReadOnlyList<AppliedChange>>(Array.Empty<AppliedChange>());

            backup(changes.Where(c => c.Id != null).Select(c => c.Id!.Value));

            var applied = CollectionChanges.Apply(realm, changes);
            LastChange = new UndoRecord
            {
                UndoText = ScosuCollectionLibraryStrings.UndoImport(applied.Count),
                UndoneText = ScosuCollectionLibraryStrings.ImportUndone(applied.Count),
                Changes = applied,
            };

            return Task.FromResult<IReadOnlyList<AppliedChange>>(applied);
        });

        private static bool holds(LocalCollectionSnapshot collection, ImportPlanItem item)
        {
            if (collection.Name != item.Name)
                return false;

            var hashes = new HashSet<string>(collection.Hashes, StringComparer.OrdinalIgnoreCase);
            return item.Beatmaps.All(b => hashes.Contains(b.Md5));
        }

        /// <summary>
        /// Writes collections to a new file in <paramref name="destination"/>.
        /// </summary>
        /// <returns>The file name.</returns>
        public Task<string> ExportAsync(IReadOnlyCollection<Guid> ids, CollectionFileFormat format, Storage destination) => Task.Run(() =>
        {
            var wanted = ids.ToHashSet();
            var chosen = LocalCollections().Where(c => wanted.Contains(c.Id)).ToList();

            if (chosen.Count == 0)
                throw new InvalidOperationException("There is nothing to export.");

            string stem = chosen.Count == 1 ? safeFileName(chosen[0].Name) : "collections";
            string extension = format == CollectionFileFormat.Osdb ? CollectionFile.EXTENSION_OSDB : CollectionFile.EXTENSION_STABLE;
            string name = stem + extension;

            // Never overwrite an earlier export.
            for (int i = 2; destination.Exists(name); i++)
                name = $"{stem} ({i}){extension}";

            var described = CollectionChanges.Describe(realm, chosen);

            using (var stream = destination.CreateFileSafely(name))
                CollectionFile.Write(stream, described, format);

            return name;
        });

        private static string safeFileName(string name)
        {
            var invalid = new HashSet<char>(Path.GetInvalidFileNameChars().Concat(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }));
            var builder = new StringBuilder();

            foreach (char c in name.Trim())
                builder.Append(invalid.Contains(c) || char.IsControl(c) ? '_' : c);

            string result = builder.ToString().Trim('.', ' ');

            if (result.Length > 60)
                result = result[..(char.IsHighSurrogate(result[59]) ? 59 : 60)];

            if (result.Length == 0)
                return "collection";

            // Windows keeps these for devices, whatever the extension.
            return reserved_file_names.Contains(result.Split('.')[0].TrimEnd()) ? $"_{result}" : result;
        }

        private static readonly HashSet<string> reserved_file_names = new HashSet<string>(
            new[] { "CON", "PRN", "AUX", "NUL" }.Concat(Enumerable.Range(1, 9).SelectMany(i => new[] { $"COM{i}", $"LPT{i}" })),
            StringComparer.OrdinalIgnoreCase);

        #endregion

        #region Sync

        /// <summary>
        /// Fetches what a preview needs. Changes nothing.
        /// </summary>
        /// <param name="localId">The local collection; null to use the linked one, or a new one.</param>
        /// <param name="onlineId">The online collection; null to use the linked one, or to publish.</param>
        /// <param name="cancellationToken">Cancels the fetch.</param>
        public Task<SyncSession> OpenAsync(Guid? localId, long? onlineId, CancellationToken cancellationToken = default) => Task.Run(async () =>
        {
            var account = requireAccount();
            var links = Links.ForAccount(account);
            var collections = LocalCollections();

            CollectionLink? link = null;

            if (localId != null)
                link = links.FirstOrDefault(l => l.LocalId == localId && (onlineId == null || l.OnlineId == onlineId));
            else if (onlineId != null)
                link = links.FirstOrDefault(l => l.OnlineId == onlineId && collections.Any(c => c.Id == l.LocalId));

            onlineId ??= link?.OnlineId;
            localId ??= link?.LocalId;

            var local = localId == null ? null : collections.FirstOrDefault(c => c.Id == localId);

            if (localId != null && local == null)
                throw new CollectionSyncConflictException(ScosuCollectionErrorStrings.LocalMissing);

            if (local == null && onlineId == null)
                throw new ArgumentException("Nothing to synchronise.");

            APILibraryCollection? online = null;

            if (onlineId != null)
            {
                online = await fetchAsync(onlineId.Value, cancellationToken).ConfigureAwait(false);
                requireSameAccount(account);
            }

            var index = createIndex();
            var onlineEntries = describeOnline(online, index);
            var localEntries = describeLocal(local, index, link, onlineEntries);

            if (local != null && (online == null || online.OwnerId == account.UserId))
                localEntries = await resolveAsync(localEntries, index, link, onlineEntries, cancellationToken).ConfigureAwait(false);

            requireSameAccount(account);

            return new SyncSession
            {
                Account = account,
                Local = local,
                Online = online,
                Link = link,
                LocalEntries = localEntries,
                OnlineEntries = onlineEntries,
            };
        }, cancellationToken);

        private async Task<APILibraryCollection> fetchAsync(long onlineId, CancellationToken cancellationToken)
        {
            try
            {
                return requireValid(await Remote.RequestAsync(new GetLibraryCollectionRequest(onlineId), cancellationToken).ConfigureAwait(false));
            }
            catch (CollectionRemoteException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            {
                throw new CollectionRemoteException(ScosuCollectionErrorStrings.OnlineUnavailable, e.StatusCode, e);
            }
        }

        // A reply such as "{}" must not be remembered as a collection.
        private static APILibraryCollection requireValid(APILibraryCollection collection)
            => collection.Id > 0 ? collection : throw new CollectionRemoteException(ScosuCollectionErrorStrings.UnexpectedAnswer);

        /// <summary>
        /// Carries out a previewed plan. The online side is written first: if it refuses, nothing local changes.
        /// Once it has accepted, the rest of the plan is carried out and remembered, so that running it again can't upload twice.
        /// </summary>
        /// <exception cref="CollectionSyncConflictException">Something changed since the preview.</exception>
        /// <exception cref="CollectionRemoteException">The server refused, or couldn't be reached.</exception>
        public Task<SyncOutcome> ApplyAsync(SyncSession session, CollectionSyncPlan plan, CancellationToken cancellationToken = default) => exclusively(async () =>
        {
            requireSameAccount(session.Account);
            requireUnchanged(session.Local);
            requireNotAlreadyApplied(session);
            Links.EnsureWritable();

            var online = session.Online;
            string? backupName = null;
            string? localBackup = null;
            bool uploaded = false;

            // What changes on this device is settled by the plan alone, so back up before anything is sent anywhere.
            IReadOnlyList<string> add = session.Local == null
                ? plan.ResultHere.Select(e => e.Md5).Where(h => h.Length > 0).ToList()
                : plan.Choices.Pull ? plan.AddHere.Select(e => e.Md5).ToList() : new List<string>();

            IReadOnlyList<string> remove = Array.Empty<string>();

            if (plan.LocalRemovals)
            {
                var dropped = new SyncEntrySet(plan.RemovedOnline);
                remove = session.LocalEntries.Where(dropped.Contains).Select(e => e.Md5).ToList();
            }

            if (session.Local != null && (add.Count > 0 || remove.Count > 0))
                localBackup = backup(new[] { session.Local.Id });

            if (session.IsPublish)
            {
                if (!plan.Choices.Push)
                    throw new InvalidOperationException("Publishing needs to upload.");

                string name = APIBeatmapCollection.NormaliseName(session.Local!.Name);

                online = requireValid(await Remote.RequestAsync(new PublishLibraryCollectionRequest(name.Length > 0 ? name : "Collection", ids(plan.ResultOnline)), cancellationToken)
                                                  .ConfigureAwait(false));
                uploaded = true;
            }
            else if (plan.ChangesOnline)
            {
                if (online!.Revision == null)
                    throw new CollectionRemoteException(ScosuCollectionErrorStrings.UpdatesUnsupported);

                if (plan.Choices.ApplyRemovals && plan.RemovedHere.Count > 0)
                    backupName = Backups.Write(new[] { describeForBackup($"{online.Name} (online before upload)", session.OnlineEntries) });

                try
                {
                    online = requireValid(await Remote.RequestAsync(new ReplaceLibraryBeatmapsRequest(online.Id, online.Revision.Value, ids(plan.ResultOnline)), cancellationToken)
                                                      .ConfigureAwait(false));
                    uploaded = true;
                }
                catch (CollectionRemoteException e) when (e.StatusCode == HttpStatusCode.Conflict)
                {
                    throw new CollectionSyncConflictException(ScosuCollectionErrorStrings.OnlineChanged);
                }
                catch (CollectionRemoteException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
                {
                    throw new CollectionRemoteException(ScosuCollectionErrorStrings.OnlineGone, e.StatusCode, e);
                }
            }
            else if (plan.LocalRemovals)
            {
                // Removing based on a stale copy could drop maps which are back again.
                var latest = await fetchAsync(online!.Id, cancellationToken).ConfigureAwait(false);

                if (latest.Revision != online.Revision)
                    throw new CollectionSyncConflictException(ScosuCollectionErrorStrings.OnlineChanged);
            }

            // After an upload there is no going back: stopping here would leave it unrecorded. The local
            // change only appends and removes named maps, so edits made meanwhile survive it.
            if (!uploaded)
            {
                requireSameAccount(session.Account);
                requireUnchanged(session.Local);
            }
            else if (session.Local != null && (add.Count > 0 || remove.Count > 0) && LocalCollections().All(c => c.Id != session.Local.Id))
                throw new CollectionSyncConflictException(ScosuCollectionErrorStrings.LocalDeletedMeanwhile);

            Guid localId = session.Local?.Id ?? Guid.Empty;
            IReadOnlyList<AppliedChange> applied = Array.Empty<AppliedChange>();

            if (session.Local == null || add.Count > 0 || remove.Count > 0)
            {
                applied = CollectionChanges.Apply(realm, new[]
                {
                    new CollectionChange { Id = session.Local?.Id, Name = online!.Name, Add = add, Remove = remove }
                });
                localId = applied[0].Id;
                backupName = localBackup ?? backupName;
            }

            Links.Save(new CollectionLink
            {
                Server = session.Account.Server,
                UserId = session.Account.UserId,
                LocalId = localId,
                OnlineId = online!.Id,
                OwnerId = online.OwnerId,
                OwnerName = online.OwnerName,
                OnlineName = online.Name,
                // Left unset while online additions haven't been brought down, so automatic updates still look for them.
                Revision = plan.Choices.Pull || plan.AddHere.Count == 0 ? online.Revision ?? 0 : 0,
                Base = plan.ResultBase.ToList(),
                AutoUpdate = session.Link?.AutoUpdate ?? false,
                LastSynced = DateTimeOffset.Now,
                LastChecked = DateTimeOffset.Now,
            });

            if (applied.Count > 0)
            {
                LastChange = new UndoRecord
                {
                    UndoText = ScosuCollectionLibraryStrings.UndoSync(applied[0].Name),
                    UndoneText = ScosuCollectionLibraryStrings.SyncUndone(applied[0].Name),
                    Changes = applied,
                    Account = session.Account,
                    LinkedLocalId = localId,
                    PreviousLink = session.Link?.Clone(),
                };
            }

            var addedOnline = plan.ChangesOnline ? (session.IsPublish ? plan.ResultOnline.Count : plan.AddOnline.Count) : 0;
            int removedOnline = plan.ChangesOnline && plan.Choices.ApplyRemovals ? plan.RemovedHere.Count : 0;

            return new SyncOutcome(localId, online.Id, applied.Sum(a => a.Added.Count), applied.Sum(a => a.Removed.Count), addedOnline, removedOnline, backupName);
        });

        /// <summary>
        /// Stops the same preview being applied twice, which would publish or save a second copy.
        /// </summary>
        private void requireNotAlreadyApplied(SyncSession session)
        {
            // A preview made from a link is protected by the revision and unchanged-collection checks.
            if (session.Link != null)
                return;

            var collections = LocalCollections();

            // Without one, finding a link now means this preview has already been carried out.
            bool done = Links.ForAccount(session.Account).Any(l => session.Local != null
                ? l.LocalId == session.Local.Id && (session.IsPublish || l.OnlineId == session.Online!.Id)
                : l.OnlineId == session.Online!.Id && collections.Any(c => c.Id == l.LocalId));

            if (done)
                throw new CollectionSyncConflictException(ScosuCollectionErrorStrings.AlreadyDone);
        }

        /// <summary>
        /// Appends maps added online to a collection whose automatic updates are on. Never removes anything.
        /// </summary>
        /// <returns>How many maps were added.</returns>
        public Task<int> AutoUpdateAsync(CollectionLink link, CancellationToken cancellationToken = default) => exclusively(async () =>
        {
            var account = Remote.Account;

            if (account == null || !link.BelongsTo(account))
                return 0;

            cancellationToken.ThrowIfCancellationRequested();

            var local = LocalCollections().FirstOrDefault(c => c.Id == link.LocalId);

            if (local == null)
            {
                // The player deleted the local copy: stop following rather than bring it back.
                Links.Remove(account, link.LocalId);
                return 0;
            }

            APILibraryCollection online;

            try
            {
                online = requireValid(await Remote.RequestAsync(new GetLibraryCollectionRequest(link.OnlineId), cancellationToken).ConfigureAwait(false));
            }
            catch (CollectionRemoteException e)
            {
                Links.Update(account, link.LocalId, current =>
                {
                    current.LastChecked = DateTimeOffset.Now;

                    if (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
                    {
                        current.Unavailable = true;
                        current.AutoUpdate = false;
                    }
                });
                return 0;
            }

            cancellationToken.ThrowIfCancellationRequested();
            requireSameAccount(account);

            // It may have been switched off or unlinked while the request was in flight.
            var latestLink = Links.Get(account, link.LocalId);

            if (latestLink == null || !latestLink.AutoUpdate || latestLink.OnlineId != online.Id)
                return 0;

            if (online.Revision != null && online.Revision == latestLink.Revision)
            {
                Links.Update(account, link.LocalId, current => current.LastChecked = DateTimeOffset.Now);
                return 0;
            }

            local = LocalCollections().FirstOrDefault(c => c.Id == link.LocalId);

            if (local == null)
                return 0;

            var index = createIndex();
            var onlineEntries = describeOnline(online, index);

            var plan = CollectionSyncPlan.Create(latestLink.Base, describeLocal(local, index, latestLink, onlineEntries), onlineEntries,
                new SyncChoices(Pull: true, Push: false), APIBeatmapCollection.MAX_BEATMAPS);

            int added = 0;

            if (plan.AddHere.Count > 0)
            {
                var applied = CollectionChanges.Apply(realm, new[]
                {
                    new CollectionChange { Id = local.Id, Name = local.Name, Add = plan.AddHere.Select(e => e.Md5).ToList() }
                });
                added = applied[0].Added.Count;
            }

            Links.Update(account, link.LocalId, current =>
            {
                current.Base = plan.ResultBase.ToList();
                current.Revision = online.Revision ?? 0;
                current.OnlineName = online.Name;
                current.LastChecked = current.LastSynced = DateTimeOffset.Now;
                current.Unavailable = false;
            });

            return added;
        });

        /// <summary>
        /// Turns automatic appending of online additions on or off for a linked collection.
        /// </summary>
        public void SetAutoUpdate(Guid localId, bool enabled) => Links.Update(requireAccount(), localId, link =>
        {
            link.AutoUpdate = enabled;

            if (enabled)
            {
                link.Revision = 0;
                link.Unavailable = false;
                link.LastChecked = null;
            }
        });

        /// <summary>
        /// Forgets the link. Both collections are kept.
        /// </summary>
        public void Unlink(Guid localId) => Links.Remove(requireAccount(), localId);

        #endregion

        /// <summary>
        /// Reverses <see cref="LastChange"/> on this device. Uploads are not reversed.
        /// </summary>
        public Task<LocalisableString?> UndoAsync() => exclusively(() =>
        {
            var undo = LastChange;

            if (undo == null)
                return Task.FromResult<LocalisableString?>(null);

            CollectionChanges.Revert(realm, undo.Changes);

            if (undo.Account != null && undo.LinkedLocalId != null)
            {
                if (undo.PreviousLink == null)
                    Links.Remove(undo.Account, undo.LinkedLocalId.Value);
                else
                {
                    // Otherwise automatic updates would immediately redo what was just undone.
                    var restored = undo.PreviousLink.Clone();
                    restored.AutoUpdate = false;
                    Links.Save(restored);
                }
            }

            LastChange = null;
            return Task.FromResult<LocalisableString?>(undo.UndoneText);
        });

        private Task<T> exclusively<T>(Func<Task<T>> action) => Task.Run(async () =>
        {
            await writeLock.WaitAsync().ConfigureAwait(false);

            try
            {
                return await action().ConfigureAwait(false);
            }
            finally
            {
                writeLock.Release();
            }
        });

        private CollectionAccount requireAccount() => Remote.Account ?? throw new CollectionRemoteException(ScosuCollectionErrorStrings.SignInRequired);

        private void requireSameAccount(CollectionAccount account)
        {
            if (Remote.Account != account)
                throw new CollectionSyncConflictException(ScosuCollectionErrorStrings.AccountChanged);
        }

        private void requireUnchanged(LocalCollectionSnapshot? expected)
        {
            if (expected == null)
                return;

            var current = LocalCollections().FirstOrDefault(c => c.Id == expected.Id);

            if (current == null || !current.Hashes.SequenceEqual(expected.Hashes))
                throw new CollectionSyncConflictException(ScosuCollectionErrorStrings.LocalChanged);
        }

        private string? backup(IEnumerable<Guid> ids)
        {
            var set = ids.ToHashSet();
            var chosen = LocalCollections().Where(c => set.Contains(c.Id)).ToList();

            return chosen.Count == 0 ? null : Backups.Write(CollectionChanges.Describe(realm, chosen));
        }

        private static TransferCollection describeForBackup(string name, IReadOnlyList<SyncEntry> entries)
        {
            var result = new TransferCollection { Name = name };
            result.Beatmaps.AddRange(entries.Select(e => new TransferBeatmap { Md5 = e.Md5, BeatmapId = (int)e.BeatmapId, Title = e.Label }));
            return result;
        }

        private static List<long> ids(IEnumerable<SyncEntry> entries) => entries.Select(e => e.BeatmapId).Where(id => id > 0).Distinct().ToList();

        private record Installed(string Md5, long Id, string Label);

        private record InstalledIndex(Dictionary<string, Installed> ByHash, Dictionary<long, Installed> ById);

        private InstalledIndex createIndex() => realm.Run(r =>
        {
            r.Refresh();

            var byHash = new Dictionary<string, Installed>(StringComparer.OrdinalIgnoreCase);
            var byId = new Dictionary<long, Installed>();

            foreach (var b in r.All<BeatmapInfo>())
            {
                if (b.BeatmapSet?.DeletePending != false || b.MD5Hash.Length == 0)
                    continue;

                var installed = new Installed(b.MD5Hash, Math.Max(0, b.OnlineID), $"{b.Metadata.Artist} - {b.Metadata.Title} [{b.DifficultyName}]");
                byHash[installed.Md5] = installed;

                if (installed.Id > 0)
                    byId[installed.Id] = installed;
            }

            return new InstalledIndex(byHash, byId);
        });

        private static List<SyncEntry> describeOnline(APILibraryCollection? online, InstalledIndex index) => online?.Beatmaps.Where(b => b != null).Select(b =>
        {
            // Prefer the installed version's hash: it's the one local collections can show.
            string hash = index.ById.TryGetValue(b.Id, out var installed) ? installed.Md5 : CollectionFile.NormaliseHash(b.Checksum);

            return new SyncEntry(hash, b.Id) { Label = $"{b.Artist} - {b.Title} [{b.Difficulty}]" };
        }).ToList() ?? new List<SyncEntry>();

        private static List<SyncEntry> describeLocal(LocalCollectionSnapshot? local, InstalledIndex index, CollectionLink? link, IReadOnlyList<SyncEntry> online)
        {
            if (local == null)
                return new List<SyncEntry>();

            var known = new Dictionary<string, SyncEntry>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in (link?.Base ?? new List<SyncEntry>()).Concat(online))
            {
                if (entry.Md5.Length > 0)
                    known[entry.Md5] = entry;
            }

            return local.Hashes.Select(hash =>
            {
                known.TryGetValue(hash, out var earlier);

                if (index.ByHash.TryGetValue(hash, out var installed))
                    return new SyncEntry(hash, installed.Id > 0 ? installed.Id : earlier?.BeatmapId ?? 0) { Label = installed.Label };

                return new SyncEntry(hash, earlier?.BeatmapId ?? 0) { Label = earlier?.Label ?? string.Empty };
            }).ToList();
        }

        /// <summary>
        /// Confirms with the server which maps that would be uploaded it knows, and by which ID.
        /// </summary>
        private async Task<List<SyncEntry>> resolveAsync(List<SyncEntry> local, InstalledIndex index, CollectionLink? link, IReadOnlyList<SyncEntry> online,
                                                         CancellationToken cancellationToken)
        {
            var settled = new SyncEntrySet(online.Concat(link?.Base ?? new List<SyncEntry>()));
            var candidates = local.Where(e => !settled.Contains(e)).ToList();

            if (candidates.Count == 0)
                return local;

            var byHash = new Dictionary<string, APILibraryBeatmap>(StringComparer.OrdinalIgnoreCase);
            var knownIds = new Dictionary<long, APILibraryBeatmap>();
            const int per_request = ResolveLibraryBeatmapsRequest.MAX_PER_REQUEST;

            foreach (var batch in candidates.Chunk(per_request).Take(max_resolve_batches))
            {
                var hashes = batch.Select(e => e.Md5).Where(CollectionFile.IsMd5).Select(h => h.ToLowerInvariant()).ToList();
                var beatmapIds = batch.Select(e => e.BeatmapId).Where(id => id > 0).Distinct().ToList();

                if (hashes.Count == 0 && beatmapIds.Count == 0)
                    continue;

                APILibraryResolution result;

                try
                {
                    result = await Remote.RequestAsync(new ResolveLibraryBeatmapsRequest(hashes, beatmapIds), cancellationToken).ConfigureAwait(false);
                }
                catch (CollectionRemoteException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
                {
                    throw new CollectionRemoteException(ScosuCollectionErrorStrings.SyncUnsupported, e.StatusCode, e);
                }

                foreach (var beatmap in result.Beatmaps.Where(b => b != null))
                {
                    knownIds[beatmap.Id] = beatmap;

                    if (beatmap.Checksum != null)
                        byHash[beatmap.Checksum] = beatmap;
                }
            }

            var candidateHashes = candidates.Select(e => e.Md5).ToHashSet(StringComparer.OrdinalIgnoreCase);

            return local.Select(entry =>
            {
                if (!candidateHashes.Contains(entry.Md5))
                    return entry;

                if (byHash.TryGetValue(entry.Md5, out var match) || (entry.BeatmapId > 0 && knownIds.TryGetValue(entry.BeatmapId, out match)))
                    return new SyncEntry(entry.Md5, match.Id) { Label = entry.Label.Length > 0 ? entry.Label : $"{match.Artist} - {match.Title} [{match.Difficulty}]" };

                // Unknown to the server: it stays local.
                return entry with { BeatmapId = 0 };
            }).ToList();
        }
    }
}
