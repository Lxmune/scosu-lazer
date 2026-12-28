// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Logging;
using osu.Framework.Threading;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.Graphics;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Leaderboards;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Play.Leaderboards;

namespace osu.Game.Screens.Select
{
    public partial class BeatmapTitleWedge
    {
        /// <summary>
        /// On servers that rank plays by osu!stable score (see <see cref="EndpointConfiguration.RanksByStableScore"/>), for beatmaps that give ranked score:
        /// the stable score of a perfect play with the selected mods, next to the local user's best, which is what the beatmap adds to their ranked score.
        /// </summary>
        public partial class StatisticMaximumScore : Statistic
        {
            [Resolved]
            private IBindable<WorkingBeatmap> working { get; set; } = null!;

            [Resolved]
            private IBindable<RulesetInfo> ruleset { get; set; } = null!;

            [Resolved]
            private IBindable<IReadOnlyList<Mod>> mods { get; set; } = null!;

            [Resolved]
            private IAPIProvider api { get; set; } = null!;

            [Resolved]
            private StableScoreAttributesCache attributesCache { get; set; } = null!;

            [Resolved]
            private BeatmapDifficultyCache difficultyCache { get; set; } = null!;

            [Resolved(canBeNull: true)]
            private LeaderboardManager? leaderboardManager { get; set; }

            private ModSettingChangeTracker? settingChangeTracker;
            private CancellationTokenSource? cancellationSource;
            private GetUserBestStableScoreRequest? bestRequest;
            private ScheduledDelegate? bestRequestDebounce;

            private readonly IBindable<LeaderboardScores?> leaderboardScores = new Bindable<LeaderboardScores?>();
            private readonly IBindable<APIState> apiState = new Bindable<APIState>();
            private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();

            private Func<DateTimeOffset> clock = () => DateTimeOffset.UtcNow;
            private readonly ScopedCooldownTracker<(Guid SessionId, int UserId, int BeatmapId, string RulesetShortName)> bestCooldownTracker;

            /// <summary>
            /// The leaderboard the local user's best was looked up on, which Relax and Autopilot change.
            /// </summary>
            private RulesetInfo? leaderboard;

            private bool attributesLoaded;
            private StableScoreAttributes? attributes;
            private long? best;

            private CancellationTokenSource? conversionSource;

            /// <summary>
            /// Whether a conversion for <see cref="convertedMaximum"/> is running. The statistic stays shown (empty) meanwhile:
            /// a hidden drawable isn't updated, so the conversion's result would never be applied.
            /// </summary>
            private bool converting;

            /// <summary>
            /// The judgements of a perfect play in lazer with the selected mods, where the maximum depends on them (see <see cref="needsConversion"/>).
            /// </summary>
            private IReadOnlyDictionary<HitResult, int>? convertedMaximum;

            /// <summary>
            /// For osu!mania, whose score scales with it: the star rating with the selected mods (it follows them).
            /// </summary>
            private IBindable<StarDifficulty>? starDifficulty;

            public StatisticMaximumScore()
                : base(OsuIcon.Crown)
            {
                bestCooldownTracker = new ScopedCooldownTracker<(Guid, int, int, string)>(() => clock());
                TooltipText = StableScoreStrings.MaximumScoreTooltip;
                Alpha = 0;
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
                apiState.BindValueChanged(_ => bestCooldownTracker.Clear());

                localUser.BindTo(api.LocalUser);
                localUser.BindValueChanged(_ => bestCooldownTracker.Clear());

                if (leaderboardManager != null)
                {
                    leaderboardScores.BindTo(leaderboardManager.Scores);
                    leaderboardScores.BindValueChanged(_ => Schedule(tryAdoptLeaderboardUserBest));
                }

                working.BindValueChanged(_ => Refresh());
                ruleset.BindValueChanged(_ => Refresh());
                mods.BindValueChanged(m =>
                {
                    settingChangeTracker?.Dispose();
                    settingChangeTracker = new ModSettingChangeTracker(m.NewValue);
                    settingChangeTracker.SettingChanged += _ =>
                    {
                        // The overall difficulty changes how much spinners give.
                        convertMaximum();
                        updateText();
                    };

                    if (leaderboard != null && !leaderboard.Equals(currentLeaderboard))
                        Refresh();
                    else
                    {
                        // Key count mods change a conversion's notes, and Hard Rock or Easy how much spinners give.
                        convertMaximum();
                        updateText();
                    }
                });

                Refresh();
            }

            private RulesetInfo currentLeaderboard => ruleset.Value.GetLeaderboardRuleset(mods.Value.Select(m => m.Acronym));

            /// <summary>
            /// Looks the beatmap's attributes and the local user's best up again (the best changes after a play).
            /// </summary>
            public void Refresh()
            {
                cancellationSource?.Cancel();
                conversionSource?.Cancel();
                convertedMaximum = null;
                converting = false;
                bestRequestDebounce?.Cancel();
                bestRequestDebounce = null;
                bestRequest?.Cancel();
                bestRequest = null;
                leaderboard = null;
                attributesLoaded = false;
                attributes = null;
                best = null;
                starDifficulty?.UnbindAll();
                starDifficulty = null;

                var beatmap = working.Value.BeatmapInfo;

                if (!api.Endpoints.RanksByStableScore
                    || !ruleset.Value.IsLegacyRuleset()
                    || beatmap.OnlineID <= 0
                    || !StableScoreCalculator.GivesRankedScore(beatmap.Status)
                    || (beatmap.Ruleset.OnlineID != ruleset.Value.OnlineID && beatmap.Ruleset.OnlineID != 0))
                {
                    this.FadeOut(120, Easing.OutQuint);
                    return;
                }

                this.FadeIn(120, Easing.OutQuint);
                Text = null;

                var token = (cancellationSource = new CancellationTokenSource()).Token;

                if (ruleset.Value.OnlineID == 3)
                {
                    starDifficulty = difficultyCache.GetBindableDifficulty(beatmap, token, SongSelect.DIFFICULTY_CALCULATION_DEBOUNCE);
                    starDifficulty.BindValueChanged(_ => updateText());
                }

                attributesCache.GetAttributesAsync(beatmap.OnlineID, ruleset.Value.OnlineID, token).ContinueWith(task => Schedule(() =>
                {
                    if (token.IsCancellationRequested)
                        return;

                    attributesLoaded = true;
                    attributes = task.GetResultSafely();
                    convertMaximum();
                    updateText();
                }), token);

                leaderboard = currentLeaderboard;

                if (!api.IsLoggedIn || api.State.Value == APIState.Failing)
                    return;

                // If LeaderboardManager is already loading or has loaded the matching global unmodded leaderboard,
                // reuse its UserScore instead of firing a duplicate /beatmaps/{id}/scores request.
                if (matchesGlobalLeaderboard(beatmap, leaderboard))
                {
                    var currentScores = leaderboardManager!.Scores.Value;

                    if (currentScores == null)
                        return;

                    if (currentScores.FailState == null)
                    {
                        best = currentScores.UserScore?.LegacyTotalScore;
                        updateText();
                        return;
                    }
                }

                var cooldownKey = (api.SessionIdentifier, api.LocalUser.Value.Id, beatmap.OnlineID, leaderboard.ShortName);

                if (bestCooldownTracker.IsInCooldown(cooldownKey, out _))
                    return;

                var requestBeatmap = beatmap;
                var requestLeaderboard = leaderboard;

                bestRequestDebounce = Scheduler.AddDelayed(() =>
                {
                    if (!api.IsLoggedIn || api.State.Value == APIState.Failing)
                        return;

                    // Re-check after debounce in case LeaderboardManager started/completed the same global lookup.
                    if (matchesGlobalLeaderboard(requestBeatmap, requestLeaderboard))
                    {
                        var currentScores = leaderboardManager!.Scores.Value;

                        if (currentScores == null)
                            return;

                        if (currentScores.FailState == null)
                        {
                            best = currentScores.UserScore?.LegacyTotalScore;
                            updateText();
                            return;
                        }
                    }

                    if (bestCooldownTracker.IsInCooldown(cooldownKey, out _))
                        return;

                    var request = bestRequest = new GetUserBestStableScoreRequest(requestBeatmap, requestLeaderboard);
                    request.Success += _ => Schedule(() =>
                    {
                        bestCooldownTracker.RecordSuccess(cooldownKey);

                        if (request != bestRequest)
                            return;

                        best = request.BestStableScore;
                        updateText();
                    });
                    request.Failure += ex =>
                    {
                        if (ex is not OperationCanceledException && APIRequestBackoff.IsRateLimitOrUpstreamFailure(request.ResponseStatusCode, ex))
                        {
                            var statusCode = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, ex);
                            bestCooldownTracker.RecordFailure(cooldownKey, statusCode, request.RetryAfter);
                        }
                    };
                    api.Queue(request);
                }, leaderboardManager != null ? 300 : 0);
            }

            private bool matchesGlobalLeaderboard(BeatmapInfo beatmap, RulesetInfo leaderboardRuleset)
            {
                var criteria = leaderboardManager?.CurrentCriteria;
                return criteria != null
                       && criteria.Scope == BeatmapLeaderboardScope.Global
                       && criteria.ExactMods == null
                       && criteria.Beatmap?.OnlineID == beatmap.OnlineID
                       && criteria.Ruleset?.Equals(leaderboardRuleset) == true;
            }

            private void tryAdoptLeaderboardUserBest()
            {
                if (leaderboard == null || !matchesGlobalLeaderboard(working.Value.BeatmapInfo, leaderboard))
                    return;

                var currentScores = leaderboardManager?.Scores.Value;
                if (currentScores == null || currentScores.FailState != null)
                    return;

                bestRequestDebounce?.Cancel();
                bestRequestDebounce = null;
                bestRequest?.Cancel();
                bestRequest = null;

                best = currentScores.UserScore?.LegacyTotalScore;
                updateText();
            }

            /// <summary>
            /// Whether the server's attributes aren't enough for the maximum: it doesn't know the notes of an osu! beatmap converted to osu!mania,
            /// and gives osu!stable's spinner bonus, which is more than lazer's spinners can (see <see cref="StableScoreCalculator.EarnableBonus"/>).
            /// </summary>
            private bool needsConversion => ruleset.Value.OnlineID switch
            {
                0 => attributes is { BonusScore: > 0 },
                3 => attributes is { ObjectCount: <= 0 },
                _ => false,
            };

            /// <summary>
            /// Finds the judgements of a perfect play in the background where the maximum needs them (see <see cref="convertedMaximum"/>).
            /// </summary>
            private void convertMaximum()
            {
                conversionSource?.Cancel();
                convertedMaximum = null;
                converting = false;

                if (!needsConversion)
                    return;

                var token = (conversionSource = new CancellationTokenSource()).Token;
                var rulesetInfo = ruleset.Value;
                var beatmap = working.Value;
                var playMods = mods.Value.Select(m => m.DeepClone()).ToArray();
                converting = true;

                Task.Run(() =>
                {
                    var playable = beatmap.GetPlayableBeatmap(rulesetInfo, playMods, token);
                    var scoreProcessor = rulesetInfo.CreateInstance().CreateScoreProcessor();
                    scoreProcessor.Mods.Value = playMods;
                    scoreProcessor.ApplyBeatmap(playable);
                    return scoreProcessor.MaximumStatistics;
                }, token).ContinueWith(task => Schedule(() =>
                {
                    if (token.IsCancellationRequested)
                        return;

                    converting = false;

                    if (task.IsCompletedSuccessfully)
                        convertedMaximum = task.GetResultSafely();
                    else
                        Logger.Error(task.Exception, @"Could not convert the beatmap for its maximum stable score");

                    updateText();
                }), token);
            }

            private void updateText()
            {
                if (!attributesLoaded)
                    return;

                if (attributes == null)
                {
                    this.FadeOut(120, Easing.OutQuint);
                    return;
                }

                // Not known yet (shown empty meanwhile, see converting).
                if (converting)
                {
                    Text = null;
                    return;
                }

                double multiplier = StableScoreCalculator.ScoreMultiplier(ruleset.Value.CreateInstance(), working.Value.BeatmapInfo.Difficulty, mods.Value);
                long maximum = StableScoreCalculator.MaximumScore(attributes, ruleset.Value.OnlineID, multiplier, starDifficulty?.Value.Stars ?? 0, convertedMaximum);

                if (maximum <= 0)
                {
                    this.FadeOut(120, Easing.OutQuint);
                    return;
                }

                var maximumText = maximum.ToLocalisableString(@"N0");

                // The mods the maximum is for, as "+HDHR" (system mods, such as Touch Device, aren't chosen).
                string[] acronyms = mods.Value.Where(m => m.Type != ModType.System).Select(m => m.Acronym).ToArray();
                var modsText = acronyms.Length > 0 ? @"+" + string.Concat(acronyms) : StableScoreStrings.NoMods;

                if (best is not long bestScore || bestScore <= 0)
                    Text = StableScoreStrings.MaximumScore(maximumText, modsText);
                else if (bestScore < maximum)
                {
                    Text = StableScoreStrings.BestAndMaximumScoreWithGap(bestScore.ToLocalisableString(@"N0"), maximumText, modsText,
                        (maximum - bestScore).ToLocalisableString(@"N0"));
                }
                else
                    Text = StableScoreStrings.BestAndMaximumScore(bestScore.ToLocalisableString(@"N0"), maximumText, modsText);
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);

                settingChangeTracker?.Dispose();
                cancellationSource?.Cancel();
                conversionSource?.Cancel();
                bestRequestDebounce?.Cancel();
                bestRequest?.Cancel();
                leaderboardScores.UnbindAll();
                apiState.UnbindAll();
                localUser.UnbindAll();
            }
        }
    }
}
