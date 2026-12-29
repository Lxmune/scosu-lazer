// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// Strings of the scosu results screen and song select statistics: the score lost on a play, and the local user's history on a beatmap.
    /// </summary>
    public static class ScosuResultsStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuResults";

        /// <summary>
        /// "Score Lost"
        /// </summary>
        public static LocalisableString ScoreLostHeader => new TranslatableString(getKey(@"score_lost_header"), @"Score Lost");

        /// <summary>
        /// "Where each circle was hit, turned so the arrow points the way the cursor came from. Brighter: more hits there. ×: hits outside the circle."
        /// </summary>
        public static LocalisableString HeatmapLegend => new TranslatableString(getKey(@"heatmap_legend"),
            @"Where each circle was hit, turned so the arrow points the way the cursor came from. Brighter: more hits there. ×: hits outside the circle.");

        /// <summary>
        /// "This play's judgements don't say where its circles were hit, so there's nothing to place on the heatmap."
        /// </summary>
        public static LocalisableString HeatmapUnavailable => new TranslatableString(getKey(@"heatmap_unavailable"),
            @"This play's judgements don't say where its circles were hit, so there's nothing to place on the heatmap.");

        /// <summary>
        /// "Early / Late"
        /// </summary>
        public static LocalisableString EarlyLateTitle => new TranslatableString(getKey(@"early_late_title"), @"Early / Late");

        /// <summary>
        /// "{0} early · {1} late"
        /// </summary>
        public static LocalisableString EarlyLateShares(LocalisableString early, LocalisableString late) => new TranslatableString(getKey(@"early_late_shares"),
            @"{0} early · {1} late", early, late);

        /// <summary>
        /// "Of the maximum"
        /// </summary>
        public static LocalisableString ShareOfMaximum => new TranslatableString(getKey(@"share_of_maximum"), @"Of the maximum");

        /// <summary>
        /// "{0} of max"
        /// </summary>
        public static LocalisableString PercentOfMaximum(LocalisableString percent) => new TranslatableString(getKey(@"percent_of_maximum"), @"{0} of max", percent);

        /// <summary>
        /// "Score missing"
        /// </summary>
        public static LocalisableString ScoreMissing => new TranslatableString(getKey(@"score_missing"), @"Score missing");

        /// <summary>
        /// "Combo breaks"
        /// </summary>
        public static LocalisableString LossComboBreaks => new TranslatableString(getKey(@"loss_combo_breaks"), @"Combo breaks");

        /// <summary>
        /// "Misses"
        /// </summary>
        public static LocalisableString LossMisses => new TranslatableString(getKey(@"loss_misses"), @"Misses");

        /// <summary>
        /// "Slider parts"
        /// </summary>
        public static LocalisableString LossSliderParts => new TranslatableString(getKey(@"loss_slider_parts"), @"Slider parts");

        /// <summary>
        /// "Missed fruits"
        /// </summary>
        public static LocalisableString LossFruits => new TranslatableString(getKey(@"loss_fruits"), @"Missed fruits");

        /// <summary>
        /// "Droplets"
        /// </summary>
        public static LocalisableString LossDroplets => new TranslatableString(getKey(@"loss_droplets"), @"Droplets");

        /// <summary>
        /// "Tiny droplets"
        /// </summary>
        public static LocalisableString LossTinyDroplets => new TranslatableString(getKey(@"loss_tiny_droplets"), @"Tiny droplets");

        /// <summary>
        /// "Spinner bonus"
        /// </summary>
        public static LocalisableString LossSpinnerBonus => new TranslatableString(getKey(@"loss_spinner_bonus"), @"Spinner bonus");

        /// <summary>
        /// "Drum roll and big note bonus"
        /// </summary>
        public static LocalisableString LossDrumRollBonus => new TranslatableString(getKey(@"loss_drum_roll_bonus"), @"Drum roll and big note bonus");

        /// <summary>
        /// "Bananas"
        /// </summary>
        public static LocalisableString LossBananas => new TranslatableString(getKey(@"loss_bananas"), @"Bananas");

        /// <summary>
        /// "Not played"
        /// </summary>
        public static LocalisableString LossNotPlayed => new TranslatableString(getKey(@"loss_not_played"), @"Not played");

        /// <summary>
        /// "Other"
        /// </summary>
        public static LocalisableString LossOther => new TranslatableString(getKey(@"loss_other"), @"Other");

        /// <summary>
        /// "~{0}"
        /// </summary>
        public static LocalisableString Estimate(LocalisableString value) => new TranslatableString(getKey(@"estimate"), @"~{0}", value);

        /// <summary>
        /// "The play's osu!stable score against the best score possible on this beatmap with the same mods. A value marked with ~ is an estimate, because the order of the play's judgements is unknown."
        /// </summary>
        public static LocalisableString ScoreLostTooltip => new TranslatableString(getKey(@"score_lost_tooltip"),
            @"The play's osu!stable score against the best score possible on this beatmap with the same mods. A value marked with ~ is an estimate, because the order of the play's judgements is unknown.");

        /// <summary>
        /// "{0} plays, {1} passed"
        /// </summary>
        public static LocalisableString PlaysAndPassRate(LocalisableString plays, LocalisableString passRate) => new TranslatableString(getKey(@"plays_and_pass_rate"), @"{0} plays, {1} passed", plays, passRate);

        /// <summary>
        /// "{0} unfinished"
        /// </summary>
        public static LocalisableString Unfinished(LocalisableString count) => new TranslatableString(getKey(@"unfinished"), @"{0} unfinished", count);

        /// <summary>
        /// "Closest FC: {0}x / {1}x, {2} misses"
        /// </summary>
        public static LocalisableString ClosestAttempt(LocalisableString combo, LocalisableString mapCombo, LocalisableString misses)
            => new TranslatableString(getKey(@"closest_attempt"), @"Closest FC: {0}x / {1}x, {2} misses", combo, mapCombo, misses);

        /// <summary>
        /// "Closest FC: full combo"
        /// </summary>
        public static LocalisableString ClosestAttemptFullCombo => new TranslatableString(getKey(@"closest_attempt_full_combo"), @"Closest FC: full combo");

        /// <summary>
        /// "Beat your best: about +{0}"
        /// </summary>
        public static LocalisableString EstimatedGain(LocalisableString gain) => new TranslatableString(getKey(@"estimated_gain"), @"Beat your best: about +{0}", gain);

        /// <summary>
        /// "Your history on this beatmap in the selected mode: plays, pass rate, unfinished starts, the closest attempt to a full combo, and the estimated ranked score beating your best would add."
        /// </summary>
        public static LocalisableString HistoryTooltip => new TranslatableString(getKey(@"history_tooltip"),
            @"Your history on this beatmap in the selected mode: plays, pass rate, unfinished starts, the closest attempt to a full combo, and the estimated ranked score beating your best would add.");

        /// <summary>
        /// "Copy the score's link"
        /// </summary>
        public static LocalisableString ShareScore => new TranslatableString(getKey(@"share_score"), @"Copy the score's link");

        /// <summary>
        /// "Score link copied: paste it in Discord or anywhere to show your score card."
        /// </summary>
        public static LocalisableString ShareScoreCopied => new TranslatableString(getKey(@"share_score_copied"), @"Score link copied: paste it in Discord or anywhere to show your score card.");

        /// <summary>
        /// "This score isn't on the server yet, so it has no link. Try again in a moment."
        /// </summary>
        public static LocalisableString ShareScoreNotSubmitted => new TranslatableString(getKey(@"share_score_not_submitted"), @"This score isn't on the server yet, so it has no link. Try again in a moment.");

        /// <summary>
        /// "Accuracy Heatmap"
        /// </summary>
        public static LocalisableString AccuracyHeatmapHeader => new TranslatableString(getKey(@"accuracy_heatmap_header"), @"Accuracy Heatmap");

        /// <summary>
        /// "Preparing results…"
        /// </summary>
        public static LocalisableString PreparingResults => new TranslatableString(getKey(@"preparing_results"), @"Preparing results…");

        /// <summary>
        /// "Submitting score…"
        /// </summary>
        public static LocalisableString SubmittingScore => new TranslatableString(getKey(@"submitting_score"), @"Submitting score…");

        /// <summary>
        /// "Played on {0}"
        /// </summary>
        public static LocalisableString PlayedOn(LocalisableString date) => new TranslatableString(getKey(@"played_on"), @"Played on {0}", date);

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
