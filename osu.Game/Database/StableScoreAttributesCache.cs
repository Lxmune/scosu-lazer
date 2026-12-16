// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Scoring;

namespace osu.Game.Database
{
    /// <summary>
    /// The <see cref="StableScoreAttributes"/> of beatmaps, on servers that rank plays by osu!stable score (see <see cref="EndpointConfiguration.RanksByStableScore"/>).
    /// </summary>
    public partial class StableScoreAttributesCache : MemoryCachingComponent<(int BeatmapId, int RulesetId), StableScoreAttributes>
    {
        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        private readonly Lock inFlightLock = new Lock();
        private readonly Dictionary<(int BeatmapId, int RulesetId), Task<StableScoreAttributes?>> inFlight = new Dictionary<(int BeatmapId, int RulesetId), Task<StableScoreAttributes?>>();

        private Func<DateTimeOffset> clock = () => DateTimeOffset.UtcNow;
        private readonly ScopedCooldownTracker<(int BeatmapId, int RulesetId)> cooldownTracker;
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();

        public StableScoreAttributesCache()
        {
            cooldownTracker = new ScopedCooldownTracker<(int BeatmapId, int RulesetId)>(() => clock());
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
            apiState.BindValueChanged(_ => cooldownTracker.Clear());

            localUser.BindTo(api.LocalUser);
            localUser.BindValueChanged(_ => cooldownTracker.Clear());
        }

        // A failed lookup (such as when offline) is tried again next time (subject to bounded upstream failure cooldown).
        protected override bool CacheNullValues => false;

        /// <summary>
        /// The attributes of a beatmap played in a ruleset.
        /// </summary>
        /// <param name="beatmapId">The online ID of the beatmap.</param>
        /// <param name="rulesetId">The online ID of the ruleset played (0 to 3).</param>
        /// <param name="token">An optional cancellation token.</param>
        /// <returns>The attributes, or <see langword="null"/> if the server doesn't rank plays by osu!stable score or the request failed.</returns>
        public Task<StableScoreAttributes?> GetAttributesAsync(int beatmapId, int rulesetId, CancellationToken token = default)
            => GetAsync((beatmapId, rulesetId), token);

        protected override async Task<StableScoreAttributes?> ComputeValueAsync((int BeatmapId, int RulesetId) lookup, CancellationToken token = default)
        {
            if (!api.Endpoints.RanksByStableScore || lookup.BeatmapId <= 0 || lookup.RulesetId < 0)
                return null;

            if (api.State.Value == APIState.Failing)
                return null;

            if (cooldownTracker.IsInCooldown(lookup, out _))
                return null;

            token.ThrowIfCancellationRequested();

            TaskCompletionSource<StableScoreAttributes?>? owner = null;
            Task<StableScoreAttributes?> fetchTask;

            lock (inFlightLock)
            {
                if (inFlight.TryGetValue(lookup, out var existing))
                    fetchTask = existing;
                else
                {
                    owner = new TaskCompletionSource<StableScoreAttributes?>(TaskCreationOptions.RunContinuationsAsynchronously);
                    fetchTask = owner.Task;
                    inFlight[lookup] = fetchTask;
                }
            }

            if (owner != null)
                _ = performFetchAsync(lookup, owner);

            return await fetchTask.WaitAsync(token).ConfigureAwait(false);
        }

        private async Task performFetchAsync((int BeatmapId, int RulesetId) lookup, TaskCompletionSource<StableScoreAttributes?> tcs)
        {
            StableScoreAttributes? response = null;
            Exception? failure = null;

            try
            {
                var request = new GetStableScoreAttributesRequest(lookup.BeatmapId, lookup.RulesetId);
                request.Failure += ex => failure = ex;

                await api.PerformAsync(request).ConfigureAwait(false);
                response = request.Response;

                if (request.CompletionState == APIRequestCompletionState.Completed && response != null)
                {
                    cooldownTracker.RecordSuccess(lookup);
                }
                else if (APIRequestBackoff.IsRateLimitOrUpstreamFailure(request.ResponseStatusCode, failure))
                {
                    var statusCode = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, failure);
                    cooldownTracker.RecordFailure(lookup, statusCode, request.RetryAfter);
                }
            }
            catch (Exception ex)
            {
                if (APIRequestBackoff.IsRateLimitOrUpstreamFailure(null, ex))
                    cooldownTracker.RecordFailure(lookup, APIRequestBackoff.ExtractStatusCode(null, ex));
            }
            finally
            {
                lock (inFlightLock)
                    inFlight.Remove(lookup);

                tcs.TrySetResult(response);
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            apiState.UnbindAll();
            localUser.UnbindAll();
        }
    }
}
