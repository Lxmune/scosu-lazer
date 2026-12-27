// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Scoring;
using osu.Game.Screens.Menu;
using osuTK.Graphics;

namespace osu.Game.Screens.Ranking
{
    /// <summary>
    /// scosu: the names and colours of what a play lost score to, as the server tells them apart (see <see cref="APIScoreBreakdown"/>).
    /// </summary>
    public static class ScoreLossCauses
    {
        private const string combo_breaks = "combo_breaks";

        public static LocalisableString GetName(string cause)
        {
            switch (cause)
            {
                case combo_breaks:
                    return ScosuResultsStrings.LossComboBreaks;

                case "great":
                    return @"300s";

                case "good":
                    return @"200s";

                case "ok":
                    return @"100s";

                case "meh":
                    return @"50s";

                case "miss":
                    return ScosuResultsStrings.LossMisses;

                case "slider_parts":
                    return ScosuResultsStrings.LossSliderParts;

                case "fruits":
                    return ScosuResultsStrings.LossFruits;

                case "droplets":
                    return ScosuResultsStrings.LossDroplets;

                case "tiny_droplets":
                    return ScosuResultsStrings.LossTinyDroplets;

                case "spinner_bonus":
                    return ScosuResultsStrings.LossSpinnerBonus;

                case "drum_roll_bonus":
                    return ScosuResultsStrings.LossDrumRollBonus;

                case "bananas":
                    return ScosuResultsStrings.LossBananas;

                case "not_played":
                    return ScosuResultsStrings.LossNotPlayed;

                // Also a cause a newer server may add.
                default:
                    return ScosuResultsStrings.LossOther;
            }
        }

        /// <summary>
        /// The colour of a cause: its judgement's, as in the counts of the score panel, where it has one.
        /// </summary>
        public static Color4 GetColour(string cause, OsuColour colours)
        {
            switch (cause)
            {
                case combo_breaks:
                    return ScosuMenuStyle.CORAL;

                case "great":
                    return colours.ForHitResult(HitResult.Great);

                case "good":
                    return colours.ForHitResult(HitResult.Good);

                case "ok":
                    return colours.ForHitResult(HitResult.Ok);

                case "meh":
                    return colours.ForHitResult(HitResult.Meh);

                case "miss":
                case "fruits":
                    return colours.ForHitResult(HitResult.Miss);

                case "slider_parts":
                case "droplets":
                case "tiny_droplets":
                    return ScosuMenuStyle.ICE;

                case "spinner_bonus":
                case "drum_roll_bonus":
                case "bananas":
                    return colours.SeaFoam;

                default:
                    return colours.GrayA;
            }
        }

        /// <summary>
        /// What <paramref name="loss"/> cost, marked as an estimate where the server can't know it exactly.
        /// </summary>
        public static LocalisableString FormatScore(APIScoreBreakdown.ScoreLoss loss, bool exact)
        {
            var text = loss.Score.ToLocalisableString(@"N0");
            return exact || loss.Cause != combo_breaks ? text : ScosuResultsStrings.Estimate(text);
        }
    }
}
