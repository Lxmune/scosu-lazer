// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Screens.Play;

namespace osu.Game.Collections.Sync
{
    /// <summary>
    /// Owns the game's <see cref="CollectionLibrary"/> and runs the opt-in automatic updates: one collection at a
    /// time, at most every <see cref="CheckInterval"/> each, never during play, and only for the signed-in player.
    /// </summary>
    public partial class CollectionSyncService : Component
    {
        public CollectionLibrary Library { get; private set; } = null!;

        public TimeSpan CheckInterval { get; init; } = TimeSpan.FromMinutes(30);

        /// <summary>
        /// The pause after signing in, and between two collections.
        /// </summary>
        public TimeSpan Spacing { get; init; } = TimeSpan.FromSeconds(20);

        private readonly ICollectionRemote? remoteOverride;

        // Failed checks, so that one which can't even record its attempt on disk isn't repeated every few seconds.
        private readonly ConcurrentDictionary<(CollectionAccount, Guid), DateTimeOffset> failures = new ConcurrentDictionary<(CollectionAccount, Guid), DateTimeOffset>();

        private IBindable<APIUser> localUser = null!;
        private CancellationTokenSource cancellation = new CancellationTokenSource();
        private Task? running;
        private double nextCheck;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        [Resolved]
        private ILocalUserPlayInfo? playInfo { get; set; }

        public CollectionSyncService(ICollectionRemote? remote = null)
        {
            remoteOverride = remote;
        }

        [BackgroundDependencyLoader]
        private void load(RealmAccess realm, Storage storage)
        {
            Library = new CollectionLibrary(realm, storage, remoteOverride ?? new APICollectionRemote(api));
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            localUser = api.LocalUser.GetBoundCopy();
            localUser.BindValueChanged(_ =>
            {
                // Whatever is in flight belongs to the previous player.
                cancellation.Cancel();
                cancellation.Dispose();
                cancellation = new CancellationTokenSource();
                failures.Clear();
                nextCheck = Time.Current + Spacing.TotalMilliseconds;
            }, true);
        }

        protected override void Update()
        {
            base.Update();

            if (Time.Current < nextCheck || running?.IsCompleted == false)
                return;

            nextCheck = Time.Current + Spacing.TotalMilliseconds;

            if (playInfo != null && playInfo.PlayingState.Value != LocalUserPlayingState.NotPlaying)
                return;

            var account = Library.Remote.Account;

            // During an outage nothing can be sent; asking anyway would only push the next real check back.
            if (account == null || api.State.Value == APIState.Failing)
                return;

            var token = cancellation.Token;
            running = Task.Run(() => CheckOneAsync(account, token), token);
        }

        /// <summary>
        /// Updates the collection which has waited longest, if one is due.
        /// </summary>
        public async Task CheckOneAsync(CollectionAccount account, CancellationToken cancellationToken)
        {
            CollectionLink? due = null;

            try
            {
                due = Library.Links.ForAccount(account)
                                 .Where(l => l.AutoUpdate && !l.Unavailable && (l.LastChecked == null || DateTimeOffset.Now - l.LastChecked >= CheckInterval))
                                 .Where(l => !failures.TryGetValue((account, l.LocalId), out var failed) || DateTimeOffset.Now - failed >= CheckInterval)
                                 .OrderBy(l => l.LastChecked ?? DateTimeOffset.MinValue)
                                 .FirstOrDefault();

                if (due == null)
                    return;

                int added = await Library.AutoUpdateAsync(due, cancellationToken).ConfigureAwait(false);

                if (added > 0)
                {
                    string name = due.OnlineName;

                    Schedule(() => notifications?.Post(new SimpleNotification
                    {
                        Text = ScosuNotificationStrings.CollectionAutoUpdated(ScosuImportStrings.NewMapsCount(added), name),
                    }));
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception e)
            {
                // Background work never interrupts the player; a later round tries again.
                if (due != null)
                    failures[(account, due.LocalId)] = DateTimeOffset.Now;

                Logger.Log($"Automatic collection update failed: {e.Message}", LoggingTarget.Network);
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            cancellation.Cancel();
        }
    }
}
