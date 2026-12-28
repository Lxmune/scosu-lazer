// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using Realms;

namespace osu.Game.Screens.Select
{
    /// <summary>
    /// This component is designed to perform lookups of online data
    /// and store portions of it for later local use to the realm database.
    /// </summary>
    /// <example>
    /// This component is designed to locally persist potentially-volatile online information such as:
    /// <list type="bullet">
    /// <item>user tags assigned to difficulties of a beatmap,</item>
    /// <item>the beatmap's <see cref="BeatmapInfo.Status"/>,</item>
    /// <item>guest mappers assigned to difficulties of a beatmap,</item>
    /// <item>the local user's best score on a given beatmap.</item>
    /// </list>
    /// </example>
    public partial class RealmPopulatingOnlineLookupSource : Component
    {
        internal static readonly TimeSpan SuccessCacheTtl = TimeSpan.FromSeconds(60);
        private const int max_cached_sets = 128;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        private readonly Lock stateLock = new Lock();
        private readonly Dictionary<LookupKey, InFlightLookup> inFlight = new Dictionary<LookupKey, InFlightLookup>();
        private readonly Dictionary<LookupKey, CachedSet> recentSuccess = new Dictionary<LookupKey, CachedSet>();

        private Func<DateTimeOffset> clock = () => DateTimeOffset.UtcNow;
        private ScopedCooldownTracker<LookupKey> cooldownTracker;

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();

        public RealmPopulatingOnlineLookupSource()
        {
            cooldownTracker = new ScopedCooldownTracker<LookupKey>(() => clock(), maxEntries: max_cached_sets);
        }

        internal Func<DateTimeOffset> TimeProvider
        {
            get => clock;
            set => clock = value ?? (() => DateTimeOffset.UtcNow);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => resetSessionState());

            localUser.BindTo(api.LocalUser);
            localUser.BindValueChanged(_ => resetSessionState());
        }

        private void resetSessionState()
        {
            cooldownTracker.Clear();

            lock (stateLock)
                recentSuccess.Clear();
        }

        public Task<APIBeatmapSet?> GetBeatmapSetAsync(int id, CancellationToken token = default, bool bypassCache = false)
        {
            if (token.IsCancellationRequested)
                return Task.FromCanceled<APIBeatmapSet?>(token);

            if (api.State.Value == APIState.Failing)
                return Task.FromResult<APIBeatmapSet?>(null);

            var key = new LookupKey(api.SessionIdentifier, api.LocalUser.Value.Id, id);
            var now = clock();

            if (!bypassCache)
            {
                lock (stateLock)
                {
                    if (recentSuccess.TryGetValue(key, out var cached))
                    {
                        if (cached.ExpiresAt > now)
                            return Task.FromResult<APIBeatmapSet?>(cached.BeatmapSet);

                        recentSuccess.Remove(key);
                    }
                }

                if (cooldownTracker.IsInCooldown(key, out _))
                    return Task.FromResult<APIBeatmapSet?>(null);
            }

            InFlightLookup lookup;
            bool shouldQueue = false;

            lock (stateLock)
            {
                if (!bypassCache && inFlight.TryGetValue(key, out var existing))
                {
                    lookup = existing;
                    lookup.Waiters++;
                }
                else
                {
                    var request = new GetBeatmapSetRequest(id);
                    lookup = new InFlightLookup(request);
                    inFlight[key] = lookup;
                    shouldQueue = true;
                }
            }

            if (shouldQueue)
                startLookup(key, lookup);

            return awaitLookupAsync(key, lookup, token);
        }

        private void startLookup(LookupKey key, InFlightLookup lookup)
        {
            var request = lookup.Request;

            // async request success callback is a bit of a dangerous game, but there's some reasoning for it.
            // - don't really want to use `IAPIAccess.PerformAsync()` because we still want to respect request queueing & online status checks
            // - we want the realm write here to be async because it is known to be slow for some users with large beatmap collections
            // - at the time of writing `RealmAccess.WriteAsync()` can only be safely called from update thread,
            //   and API request completion callbacks are automatically marshaled onto update thread scheduler,
            //   so calling `WriteAsync()` within the callback is a somewhat "nice" way of guaranteeing that the call is safe
            //   (rather than having to enforce that `GetBeatmapSetAsync()` can only be called from update thread, or locally scheduling)
            request.Success += async onlineBeatmapSet =>
            {
                cooldownTracker.RecordSuccess(key);

                lock (stateLock)
                {
                    removeInFlightLocked(key, lookup);
                    cacheSuccessLocked(key, onlineBeatmapSet, clock());
                }

                try
                {
                    await realm.WriteAsync(r => updateRealmBeatmapSet(r, onlineBeatmapSet)).ConfigureAwait(true);
                    lookup.Completion.TrySetResult(onlineBeatmapSet);
                }
                catch (Exception ex)
                {
                    lookup.Completion.TrySetException(ex);
                }
            };

            request.Failure += ex =>
            {
                lock (stateLock)
                    removeInFlightLocked(key, lookup);

                if (ex is OperationCanceledException)
                {
                    lookup.Completion.TrySetCanceled();
                    return;
                }

                if (APIRequestBackoff.IsRateLimitOrUpstreamFailure(request.ResponseStatusCode, ex))
                {
                    var statusCode = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, ex);
                    cooldownTracker.RecordFailure(key, statusCode, request.RetryAfter);
                }

                lookup.Completion.TrySetException(ex);
            };

            api.Queue(request);
        }

        private async Task<APIBeatmapSet?> awaitLookupAsync(LookupKey key, InFlightLookup lookup, CancellationToken token)
        {
            using var registration = token.Register(() =>
            {
                bool cancelRequest = false;

                lock (stateLock)
                {
                    if (--lookup.Waiters <= 0)
                    {
                        removeInFlightLocked(key, lookup);
                        cancelRequest = true;
                    }
                }

                if (cancelRequest)
                    lookup.Request.Cancel();
            });

            return await lookup.Completion.Task.WaitAsync(token).ConfigureAwait(false);
        }

        private void removeInFlightLocked(LookupKey key, InFlightLookup lookup)
        {
            if (inFlight.TryGetValue(key, out var current) && ReferenceEquals(current, lookup))
                inFlight.Remove(key);
        }

        private void cacheSuccessLocked(LookupKey key, APIBeatmapSet beatmapSet, DateTimeOffset now)
        {
            recentSuccess[key] = new CachedSet(beatmapSet, now + SuccessCacheTtl, now);

            if (recentSuccess.Count <= max_cached_sets)
                return;

            var expiredKeys = recentSuccess.Where(kvp => kvp.Value.ExpiresAt <= now).Select(kvp => kvp.Key).ToList();
            foreach (var expired in expiredKeys)
                recentSuccess.Remove(expired);

            while (recentSuccess.Count > max_cached_sets)
            {
                var oldest = recentSuccess.OrderBy(kvp => kvp.Value.CachedAt).First().Key;
                recentSuccess.Remove(oldest);
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            apiState.UnbindAll();
            localUser.UnbindAll();
        }

        private readonly record struct LookupKey(Guid SessionId, int UserId, int BeatmapSetId);
        private readonly record struct CachedSet(APIBeatmapSet BeatmapSet, DateTimeOffset ExpiresAt, DateTimeOffset CachedAt);

        private sealed class InFlightLookup
        {
            public GetBeatmapSetRequest Request { get; }
            public TaskCompletionSource<APIBeatmapSet?> Completion { get; } = new TaskCompletionSource<APIBeatmapSet?>(TaskCreationOptions.RunContinuationsAsynchronously);
            public int Waiters = 1;

            public InFlightLookup(GetBeatmapSetRequest request)
            {
                Request = request;

                // Every waiter may have given up (cancelled) before the request fails: its failure must not go unobserved then,
                // which the runtime reports as an unhandled error. Waiters still awaiting get the exception as usual.
                Completion.Task.ContinueWith(t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }

        private static void updateRealmBeatmapSet(Realm r, APIBeatmapSet onlineBeatmapSet)
        {
            var onlineBeatmaps = onlineBeatmapSet.Beatmaps.ToDictionary(b => b.OnlineID);

            var dbBeatmapSets = r.All<BeatmapSetInfo>().Where(b => b.OnlineID == onlineBeatmapSet.OnlineID);

            foreach (var dbBeatmapSet in dbBeatmapSets)
            {
                // note that every single write to realm models is preceded by a guard, even if it technically would write the same value back.
                // the reason this matters is that doing so avoids triggering realm subscription callbacks.
                // unfortunately in terms of subscriptions realm treats *every* write to any realm object as a modification,
                // even if the write was redundant and had no observable effect.

                // notably, `LocallyModified` status is preserved on the set until the user performs an explicit action to get rid of it
                // (be it updating the set or deciding to discard their changes, removing the set and re-downloading it, etc.)
                if (dbBeatmapSet.Status != onlineBeatmapSet.Status && dbBeatmapSet.Status != BeatmapOnlineStatus.LocallyModified)
                    dbBeatmapSet.Status = onlineBeatmapSet.Status;

                // osu!lazer shares this library, and resets the player's own offsets when the online one changes.
                // scosu's server keeps ranked maps as it first got them, so what it says never replaces an offset which is already there.
                if (dbBeatmapSet.OnlineOffset == 0 && onlineBeatmapSet.OnlineOffset != 0)
                {
                    dbBeatmapSet.OnlineOffset = onlineBeatmapSet.OnlineOffset;

                    foreach (var dbBeatmap in dbBeatmapSet.Beatmaps)
                        dbBeatmap.UserSettings.Offset = 0;
                }

                foreach (var dbBeatmap in dbBeatmapSet.Beatmaps)
                {
                    if (onlineBeatmaps.TryGetValue(dbBeatmap.OnlineID, out var onlineBeatmap))
                    {
                        // compare `BeatmapUpdaterMetadataLookup`
                        if (dbBeatmap.OnlineMD5Hash != onlineBeatmap.MD5Hash)
                            dbBeatmap.OnlineMD5Hash = onlineBeatmap.MD5Hash;

                        if (dbBeatmap.LastOnlineUpdate != onlineBeatmap.LastUpdated)
                            dbBeatmap.LastOnlineUpdate = onlineBeatmap.LastUpdated;

                        if (dbBeatmap.MatchesOnlineVersion && dbBeatmap.Status != onlineBeatmap.Status)
                            dbBeatmap.Status = onlineBeatmap.Status;

                        HashSet<string> userTags = onlineBeatmap.GetTopUserTags(confirmedOnly: true)
                                                                .Select(t => t.Tag.Name)
                                                                .ToHashSet();

                        if (!userTags.SetEquals(dbBeatmap.Metadata.UserTags))
                        {
                            dbBeatmap.Metadata.UserTags.Clear();
                            dbBeatmap.Metadata.UserTags.AddRange(userTags);
                        }
                    }
                }
            }
        }
    }
}
