// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// The local user's profile and recent plays for the hub's tiles: one request each, shared by every tile that shows part of them.
    /// Asked for again when the hub opens, but not more often than <see cref="refresh_interval"/> (or when the leaderboard or the user changed).
    /// On the leaderboard the selected ruleset and mods play on: Relax and Autopilot have their own (see <see cref="RelaxLeaderboards"/>).
    /// </summary>
    public partial class HubProfileProvider : Component
    {
        private static readonly TimeSpan refresh_interval = TimeSpan.FromMinutes(5);

        private const int recent_count = 25;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private IBindable<IReadOnlyList<Mod>> mods { get; set; } = null!;

        /// <summary>
        /// Null while logged out, offline or until the first answer.
        /// </summary>
        public IBindable<APIUser?> User => user;

        public IBindable<IReadOnlyList<SoloScoreInfo>?> Recent => recent;

        /// <summary>
        /// The user's best play (at most one score), for the best play tile.
        /// </summary>
        public IBindable<IReadOnlyList<SoloScoreInfo>?> Best => best;

        private readonly Bindable<APIUser?> user = new Bindable<APIUser?>();
        private readonly Bindable<IReadOnlyList<SoloScoreInfo>?> recent = new Bindable<IReadOnlyList<SoloScoreInfo>?>();
        private readonly Bindable<IReadOnlyList<SoloScoreInfo>?> best = new Bindable<IReadOnlyList<SoloScoreInfo>?>();

        private APIRequest? userRequest;
        private APIRequest? recentRequest;
        private APIRequest? bestRequest;

        private DateTimeOffset? lastFetch;
        private int lastRuleset = -1;
        private long lastUser = -1;

        private readonly IBindable<Visibility> hubState;
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();
        private readonly IBindable<RulesetInfo> currentRuleset = new Bindable<RulesetInfo>();
        private readonly IBindable<IReadOnlyList<Mod>> currentMods = new Bindable<IReadOnlyList<Mod>>();

        public HubProfileProvider(IBindable<Visibility> hubState)
        {
            this.hubState = hubState;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState.BindTo(api.State);
            localUser.BindTo(api.LocalUser);
            currentRuleset.BindTo(ruleset);
            currentMods.BindTo(mods);

            apiState.BindValueChanged(_ => Schedule(refreshIfVisible));
            localUser.BindValueChanged(e =>
            {
                if (e.OldValue?.Id != e.NewValue?.Id)
                    Schedule(refreshIfVisible);
            });
            currentRuleset.BindValueChanged(_ => Scheduler.AddOnce(refreshIfVisible));
            currentMods.BindValueChanged(_ => Scheduler.AddOnce(refreshIfVisible));
        }

        private void refreshIfVisible()
        {
            if (hubState.Value == Visibility.Visible)
                RefreshIfStale();
        }

        public void RefreshIfStale()
        {
            if (!api.IsLoggedIn || api.State.Value != APIState.Online)
            {
                cancel();
                user.Value = null;
                recent.Value = null;
                best.Value = null;
                lastFetch = null;
                return;
            }

            long userId = api.LocalUser.Value.Id;
            var rulesetInfo = ruleset.Value.GetLeaderboardRuleset(mods.Value.Select(m => m.Acronym));
            bool same = lastRuleset == rulesetInfo.OnlineID && lastUser == userId;

            if (same && lastFetch != null && DateTimeOffset.Now - lastFetch < refresh_interval)
                return;

            if (!same)
            {
                user.Value = null;
                recent.Value = null;
                best.Value = null;
            }

            lastFetch = DateTimeOffset.Now;
            lastRuleset = rulesetInfo.OnlineID;
            lastUser = userId;

            cancel();

            var userReq = new GetUserRequest(userId, rulesetInfo);
            userReq.Success += u => Schedule(() =>
            {
                if (userReq == userRequest)
                    user.Value = u;
            });
            userRequest = userReq;
            api.Queue(userReq);

            var recentReq = new GetUserScoresRequest(userId, ScoreType.Recent, new PaginationParameters(recent_count), rulesetInfo);
            recentReq.Success += s => Schedule(() =>
            {
                if (recentReq == recentRequest)
                    recent.Value = s;
            });
            recentRequest = recentReq;
            api.Queue(recentReq);

            var bestReq = new GetUserScoresRequest(userId, ScoreType.Best, new PaginationParameters(1), rulesetInfo);
            bestReq.Success += s => Schedule(() =>
            {
                if (bestReq == bestRequest)
                    best.Value = s;
            });
            bestRequest = bestReq;
            api.Queue(bestReq);
        }

        private void cancel()
        {
            userRequest?.Cancel();
            userRequest = null;
            recentRequest?.Cancel();
            recentRequest = null;
            bestRequest?.Cancel();
            bestRequest = null;
        }

        protected override void Dispose(bool isDisposing)
        {
            cancel();
            base.Dispose(isDisposing);
        }
    }
}
