// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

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
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.Graphics;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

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

            private ModSettingChangeTracker? settingChangeTracker;
            private CancellationTokenSource? cancellationSource;
            private GetUserBestStableScoreRequest? bestRequest;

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
            /// For an osu! beatmap converted to osu!mania, the judgements of a perfect play on lazer's conversion with the selected mods, which give its notes.
            /// </summary>
            private IReadOnlyDictionary<HitResult, int>? convertedMaximum;

            /// <summary>
            /// For osu!mania, whose score scales with it: the star rating with the selected mods (it follows them).
            /// </summary>
            private IBindable<StarDifficulty>? starDifficulty;

            public StatisticMaximumScore()
                : base(OsuIcon.Crown)
            {
                TooltipText = StableScoreStrings.MaximumScoreTooltip;
                Alpha = 0;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                working.BindValueChanged(_ => Refresh());
                ruleset.BindValueChanged(_ => Refresh());
                mods.BindValueChanged(m =>
                {
                    settingChangeTracker?.Dispose();
                    settingChangeTracker = new ModSettingChangeTracker(m.NewValue);
                    settingChangeTracker.SettingChanged += _ => updateText();

                    if (leaderboard != null && !leaderboard.Equals(currentLeaderboard))
                        Refresh();
                    else
                    {
                        // Key count mods change a conversion's notes.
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

                if (!api.IsLoggedIn)
                    return;

                var request = bestRequest = new GetUserBestStableScoreRequest(beatmap, leaderboard);
                request.Success += _ => Schedule(() =>
                {
                    if (request != bestRequest)
                        return;

                    best = request.BestStableScore;
                    updateText();
                });
                api.Queue(request);
            }

            /// <summary>
            /// Converts the beatmap to osu!mania in the background where the server doesn't know its notes (see <see cref="convertedMaximum"/>).
            /// </summary>
            private void convertMaximum()
            {
                conversionSource?.Cancel();
                convertedMaximum = null;
                converting = false;

                if (ruleset.Value.OnlineID != 3 || attributes is not { ObjectCount: <= 0 })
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
                        Logger.Error(task.Exception, @"Could not convert the beatmap to osu!mania for its maximum stable score");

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

                double multiplier = StableScoreCalculator.ScoreMultiplier(ruleset.Value.CreateInstance(), working.Value.BeatmapInfo.Difficulty, mods.Value);
                long maximum = StableScoreCalculator.MaximumScore(attributes, ruleset.Value.OnlineID, multiplier, starDifficulty?.Value.Stars ?? 0, convertedMaximum);

                // Not known yet: an osu! beatmap converted to osu!mania, still converting (shown empty meanwhile, see converting).
                if (maximum <= 0 && converting)
                {
                    Text = null;
                    return;
                }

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
                bestRequest?.Cancel();
            }
        }
    }
}
