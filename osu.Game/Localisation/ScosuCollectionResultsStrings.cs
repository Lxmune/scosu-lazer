// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class ScosuCollectionResultsStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuCollectionResults";

        /// <summary>
        /// "In order"
        /// </summary>
        public static LocalisableString InOrder => new TranslatableString(getKey(@"in_order"), @"In order");

        /// <summary>
        /// "Shuffled"
        /// </summary>
        public static LocalisableString Shuffled => new TranslatableString(getKey(@"shuffled"), @"Shuffled");

        /// <summary>
        /// "ended early"
        /// </summary>
        public static LocalisableString EndedEarly => new TranslatableString(getKey(@"ended_early"), @"ended early");

        /// <summary>
        /// "COLLECTION RESULTS"
        /// </summary>
        public static LocalisableString Title => new TranslatableString(getKey(@"title"), @"COLLECTION RESULTS");

        /// <summary>
        /// "OVERALL"
        /// </summary>
        public static LocalisableString Overall => new TranslatableString(getKey(@"overall"), @"OVERALL");

        /// <summary>
        /// "TOTAL SCORE"
        /// </summary>
        public static LocalisableString TotalScore => new TranslatableString(getKey(@"total_score"), @"TOTAL SCORE");

        /// <summary>
        /// "weighted by objects"
        /// </summary>
        public static LocalisableString WeightedByObjects => new TranslatableString(getKey(@"weighted_by_objects"), @"weighted by objects");

        /// <summary>
        /// "Accuracy"
        /// </summary>
        public static LocalisableString Accuracy => new TranslatableString(getKey(@"accuracy"), @"Accuracy");

        /// <summary>
        /// "Best combo"
        /// </summary>
        public static LocalisableString BestCombo => new TranslatableString(getKey(@"best_combo"), @"Best combo");

        /// <summary>
        /// "Full combos"
        /// </summary>
        public static LocalisableString FullCombos => new TranslatableString(getKey(@"full_combos"), @"Full combos");

        /// <summary>
        /// "Misses"
        /// </summary>
        public static LocalisableString Misses => new TranslatableString(getKey(@"misses"), @"Misses");

        /// <summary>
        /// "New bests"
        /// </summary>
        public static LocalisableString NewBests => new TranslatableString(getKey(@"new_bests"), @"New bests");

        /// <summary>
        /// "Play time"
        /// </summary>
        public static LocalisableString PlayTime => new TranslatableString(getKey(@"play_time"), @"Play time");

        /// <summary>
        /// "GRADES"
        /// </summary>
        public static LocalisableString Grades => new TranslatableString(getKey(@"grades"), @"GRADES");

        /// <summary>
        /// "Play again"
        /// </summary>
        public static LocalisableString PlayAgain => new TranslatableString(getKey(@"play_again"), @"Play again");

        /// <summary>
        /// "Done"
        /// </summary>
        public static LocalisableString Done => new TranslatableString(getKey(@"done"), @"Done");

        /// <summary>
        /// "Click a cleared map to open its full results."
        /// </summary>
        public static LocalisableString OpenResultsHint => new TranslatableString(getKey(@"open_results_hint"), @"Click a cleared map to open its full results.");

        /// <summary>
        /// "no misses"
        /// </summary>
        public static LocalisableString NoMisses => new TranslatableString(getKey(@"no_misses"), @"no misses");

        /// <summary>
        /// "FULL COMBO"
        /// </summary>
        public static LocalisableString FullCombo => new TranslatableString(getKey(@"full_combo"), @"FULL COMBO");

        /// <summary>
        /// "FAILED"
        /// </summary>
        public static LocalisableString Failed => new TranslatableString(getKey(@"failed"), @"FAILED");

        /// <summary>
        /// "SKIPPED"
        /// </summary>
        public static LocalisableString Skipped => new TranslatableString(getKey(@"skipped"), @"SKIPPED");

        /// <summary>
        /// "Failed or quit: not counted"
        /// </summary>
        public static LocalisableString FailedHint => new TranslatableString(getKey(@"failed_hint"), @"Failed or quit: not counted");

        /// <summary>
        /// "Not installed or couldn't load"
        /// </summary>
        public static LocalisableString SkippedHint => new TranslatableString(getKey(@"skipped_hint"), @"Not installed or couldn't load");

        /// <summary>
        /// "No mods"
        /// </summary>
        public static LocalisableString NoMods => new TranslatableString(getKey(@"no_mods"), @"No mods");

        /// <summary>
        /// "FIRST CLEAR"
        /// </summary>
        public static LocalisableString FirstClear => new TranslatableString(getKey(@"first_clear"), @"FIRST CLEAR");

        /// <summary>
        /// "MODS"
        /// </summary>
        public static LocalisableString Mods => new TranslatableString(getKey(@"mods"), @"MODS");

        /// <summary>
        /// "ACCURACY"
        /// </summary>
        public static LocalisableString HeaderAccuracy => new TranslatableString(getKey(@"header_accuracy"), @"ACCURACY");

        /// <summary>
        /// "COMBO"
        /// </summary>
        public static LocalisableString HeaderCombo => new TranslatableString(getKey(@"header_combo"), @"COMBO");

        /// <summary>
        /// "SCORE"
        /// </summary>
        public static LocalisableString HeaderScore => new TranslatableString(getKey(@"header_score"), @"SCORE");

        /// <summary>
        /// "{0} of {1} cleared"
        /// </summary>
        public static LocalisableString Cleared(int cleared, int total) => new TranslatableString(getKey(@"cleared"), @"{0} of {1} cleared", cleared, total);

        /// <summary>
        /// "{0} played"
        /// </summary>
        public static LocalisableString Played(string duration) => new TranslatableString(getKey(@"played"), @"{0} played", duration);

        /// <summary>
        /// "{0}{1:N0} against your previous bests"
        /// </summary>
        public static LocalisableString AgainstBests(string sign, long difference) => new TranslatableString(getKey(@"against_bests"), @"{0}{1:N0} against your previous bests", sign, difference);

        /// <summary>
        /// "{0} first clear|{0} first clears"
        /// </summary>
        public static LocalisableString FirstClears(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"first_clears"), @"{0} first clear|{0} first clears", count), count, '|');

        /// <summary>
        /// "{0:0.#} per map"
        /// </summary>
        public static LocalisableString PerMap(double count) => new TranslatableString(getKey(@"per_map"), @"{0:0.#} per map", count);

        /// <summary>
        /// "+{0} first clear|+{0} first clears"
        /// </summary>
        public static LocalisableString AddedFirstClears(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"added_first_clears"), @"+{0} first clear|+{0} first clears", count), count, '|');

        /// <summary>
        /// "+ {0} map not reached before the session ended|+ {0} maps not reached before the session ended"
        /// </summary>
        public static LocalisableString Unreached(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"unreached"), @"+ {0} map not reached before the session ended|+ {0} maps not reached before the session ended", count), count, '|');

        /// <summary>
        /// "MAPS  ·  {0} / {1} CLEARED"
        /// </summary>
        public static LocalisableString MapsCleared(int cleared, int total) => new TranslatableString(getKey(@"maps_cleared"), @"MAPS  ·  {0} / {1} CLEARED", cleared, total);

        /// <summary>
        /// "Retry uncleared ({0})"
        /// </summary>
        public static LocalisableString RetryUncleared(int count) => new TranslatableString(getKey(@"retry_uncleared"), @"Retry uncleared ({0})", count);

        /// <summary>
        /// "{0} miss|{0} misses"
        /// </summary>
        public static LocalisableString MissCount(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"miss_count"), @"{0} miss|{0} misses", count), count, '|');

        /// <summary>
        /// "of {0:N0}x"
        /// </summary>
        public static LocalisableString OfCombo(int combo) => new TranslatableString(getKey(@"of_combo"), @"of {0:N0}x", combo);

        /// <summary>
        /// "NEW BEST  +{0:N0}"
        /// </summary>
        public static LocalisableString NewBest(long gain) => new TranslatableString(getKey(@"new_best"), @"NEW BEST  +{0:N0}", gain);

        /// <summary>
        /// "{0} vs best"
        /// </summary>
        public static LocalisableString VsBest(string delta) => new TranslatableString(getKey(@"vs_best"), @"{0} vs best", delta);

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
