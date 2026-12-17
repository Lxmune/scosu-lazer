// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Text;
using osu.Framework.Bindables;
using osu.Game.Beatmaps;
using osu.Game.Online;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Scoring.Legacy;

namespace osu.Game.Screens.Play
{
    /// <summary>
    /// The osu!stable score of a play in progress, on servers that rank plays by it (see <see cref="EndpointConfiguration.RanksByStableScore"/>).
    /// Until such a server sends the beatmap's <see cref="StableScoreAttributes"/> (or, for a play being watched, until the player's client
    /// sends its score), this is the play's own score.
    /// </summary>
    public class GameplayStableScore
    {
        /// <summary>
        /// The current total of the play.
        /// </summary>
        public readonly BindableLong TotalScore = new BindableLong();

        private const int mania_ruleset_id = 3;

        private readonly ScoreProcessor scoreProcessor;
        private readonly int rulesetId;
        private readonly double multiplier;

        private readonly StringBuilder judgementOrder = new StringBuilder();

        /// <summary>
        /// Keeps osu!mania's score quick to compute however long the play (see <see cref="StableScoreCalculator.ManiaScoreTable"/>).
        /// </summary>
        private readonly StableScoreCalculator.ManiaScoreTable? maniaTable;

        /// <summary>
        /// Keeps the score of the other rulesets quick to compute however long the play (see <see cref="StableScoreCalculator.JudgementOrderTracker"/>).
        /// osu!mania's score doesn't depend on the order.
        /// </summary>
        private readonly StableScoreCalculator.JudgementOrderTracker? orderTracker;

        private StableScoreAttributes? attributes;
        private double stars;
        private IBindable<long>? spectatedScore;

        public GameplayStableScore(ScoreProcessor scoreProcessor, Ruleset ruleset, IBeatmapDifficultyInfo difficulty, IEnumerable<Mod> mods)
        {
            this.scoreProcessor = scoreProcessor;
            rulesetId = ruleset.RulesetInfo.OnlineID;
            multiplier = StableScoreCalculator.ScoreMultiplier(ruleset, difficulty, mods);

            if (rulesetId == mania_ruleset_id)
                maniaTable = new StableScoreCalculator.ManiaScoreTable();
            else
                orderTracker = new StableScoreCalculator.JudgementOrderTracker();

            // Judgements are followed below, once the order includes them.
            scoreProcessor.TotalScore.BindValueChanged(_ =>
            {
                if (attributes == null)
                    update();
            }, true);
            scoreProcessor.NewJudgement += onNewJudgement;
            scoreProcessor.JudgementReverted += onJudgementReverted;
        }

        /// <summary>
        /// The order of the play's judgements that change the combo, which the server needs to compute the stable score exactly.
        /// </summary>
        public string JudgementOrder => judgementOrder.ToString();

        private void onNewJudgement(JudgementResult result)
        {
            if (countsTowardsScore(result) && StableScoreCalculator.EncodeJudgement(result.Type) is char code)
            {
                judgementOrder.Append(code);
                orderTracker?.Add(result.Type);
            }

            // Misses can change the stable score without changing the play's own.
            update();
        }

        private void onJudgementReverted(JudgementResult result)
        {
            // Judgements are reverted latest first.
            if (countsTowardsScore(result) && StableScoreCalculator.EncodeJudgement(result.Type) != null)
            {
                judgementOrder.Length--;
                orderTracker?.RemoveLast();
            }

            update();
        }

        /// <summary>
        /// Whether the score processor counted <paramref name="result"/> (it doesn't count the ones after a fail).
        /// </summary>
        private bool countsTowardsScore(JudgementResult result) => !result.FailedAtJudgement || scoreProcessor.ApplyNewJudgementsWhenFailed;

        /// <summary>
        /// The beatmap's attributes, sent by the server with the score token. Must be set on the update thread.
        /// </summary>
        public StableScoreAttributes? Attributes
        {
            get => attributes;
            set
            {
                attributes = value;
                update();
            }
        }

        /// <summary>
        /// The beatmap's star rating with the play's mods, which osu!mania's stable score uses. Must be set on the update thread.
        /// </summary>
        public double Stars
        {
            get => stars;
            set
            {
                stars = value;
                update();
            }
        }

        /// <summary>
        /// For a play being watched as it happens: follows the stable score the player's own client computes and sends.
        /// </summary>
        public void FollowSpectatedPlayer(IBindable<long> score)
        {
            spectatedScore = score.GetBoundCopy();
            spectatedScore.BindValueChanged(_ => update(), true);
        }

        /// <summary>
        /// Whether <see cref="TotalScore"/> is the stable score yet (rather than the play's own score).
        /// </summary>
        public bool IsKnown => attributes != null || spectatedScore != null;

        /// <summary>
        /// The score to display: the stable score once it is known, whatever <paramref name="mode"/> is.
        /// </summary>
        public long GetDisplayScore(ScoringMode mode) => IsKnown ? TotalScore.Value : scoreProcessor.GetDisplayScore(mode);

        /// <summary>
        /// Records the stable score on <paramref name="score"/> as its <see cref="ScoreInfo.LegacyTotalScore"/> (which results and leaderboards show), once it is known.
        /// A score that already has one (from the server, or from osu!stable) keeps it.
        /// </summary>
        public void PopulateScore(ScoreInfo score)
        {
            if (IsKnown)
                score.LegacyTotalScore ??= TotalScore.Value;
        }

        private void update()
        {
            if (spectatedScore != null)
            {
                TotalScore.Value = spectatedScore.Value;
                return;
            }

            TotalScore.Value = attributes == null
                ? scoreProcessor.TotalScore.Value
                : StableScoreCalculator.Calculate(attributes, rulesetId, scoreProcessor.Statistics, scoreProcessor.MaximumStatistics, scoreProcessor.HighestCombo.Value, multiplier,
                    // The order isn't copied and read again on every judgement: that would cost more the longer the play
                    // (the trackers keep what the score needs as it goes; the order is still kept for submission).
                    stars, null, maniaTable, orderTracker);
        }
    }
}
