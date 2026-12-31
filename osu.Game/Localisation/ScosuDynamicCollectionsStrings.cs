// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class ScosuDynamicCollectionsStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuDynamicCollections";

        /// <summary>
        /// "Updated"
        /// </summary>
        public static LocalisableString Updated => new TranslatableString(getKey(@"updated"), @"Updated");

        /// <summary>
        /// "Newest"
        /// </summary>
        public static LocalisableString Newest => new TranslatableString(getKey(@"newest"), @"Newest");

        /// <summary>
        /// "Name"
        /// </summary>
        public static LocalisableString Name => new TranslatableString(getKey(@"name"), @"Name");

        /// <summary>
        /// "Most maps"
        /// </summary>
        public static LocalisableString MostMaps => new TranslatableString(getKey(@"most_maps"), @"Most maps");

        /// <summary>
        /// "Any"
        /// </summary>
        public static LocalisableString Any => new TranslatableString(getKey(@"any"), @"Any");

        /// <summary>
        /// "Star range"
        /// </summary>
        public static LocalisableString StarRange => new TranslatableString(getKey(@"star_range"), @"Star range");

        /// <summary>
        /// "Score state"
        /// </summary>
        public static LocalisableString ScoreState => new TranslatableString(getKey(@"score_state"), @"Score state");

        /// <summary>
        /// "New maps"
        /// </summary>
        public static LocalisableString NewMaps => new TranslatableString(getKey(@"new_maps"), @"New maps");

        /// <summary>
        /// "Length / BPM"
        /// </summary>
        public static LocalisableString LengthBpm => new TranslatableString(getKey(@"length_bpm"), @"Length / BPM");

        /// <summary>
        /// "Value"
        /// </summary>
        public static LocalisableString Value => new TranslatableString(getKey(@"value"), @"Value");

        /// <summary>
        /// "Updated just now"
        /// </summary>
        public static LocalisableString UpdatedJustNow => new TranslatableString(getKey(@"updated_just_now"), @"Updated just now");

        /// <summary>
        /// "Passed"
        /// </summary>
        public static LocalisableString Passed => new TranslatableString(getKey(@"passed"), @"Passed");

        /// <summary>
        /// "Unplayed"
        /// </summary>
        public static LocalisableString Unplayed => new TranslatableString(getKey(@"unplayed"), @"Unplayed");

        /// <summary>
        /// "Played"
        /// </summary>
        public static LocalisableString Played => new TranslatableString(getKey(@"played"), @"Played");

        /// <summary>
        /// "Not passed"
        /// </summary>
        public static LocalisableString NotPassed => new TranslatableString(getKey(@"not_passed"), @"Not passed");

        /// <summary>
        /// "No FC"
        /// </summary>
        public static LocalisableString NoFc => new TranslatableString(getKey(@"no_fc"), @"No FC");

        /// <summary>
        /// "Headroom"
        /// </summary>
        public static LocalisableString Headroom => new TranslatableString(getKey(@"headroom"), @"Headroom");

        /// <summary>
        /// "Stars"
        /// </summary>
        public static LocalisableString Stars => new TranslatableString(getKey(@"stars"), @"Stars");

        /// <summary>
        /// "Accuracy"
        /// </summary>
        public static LocalisableString Accuracy => new TranslatableString(getKey(@"accuracy"), @"Accuracy");

        /// <summary>
        /// "Length"
        /// </summary>
        public static LocalisableString Length => new TranslatableString(getKey(@"length"), @"Length");

        /// <summary>
        /// "New ≤{0}d"
        /// </summary>
        public static LocalisableString NewSince(int days) => new TranslatableString(getKey(@"new_since"), @"New ≤{0}d", days);

        /// <summary>
        /// "Gain ≥{0}"
        /// </summary>
        public static LocalisableString MinimumGain(string score) => new TranslatableString(getKey(@"minimum_gain"), @"Gain ≥{0}", score);

        /// <summary>
        /// "From #{0}"
        /// </summary>
        public static LocalisableString Source(long id) => new TranslatableString(getKey(@"source"), @"From #{0}", id);

        /// <summary>
        /// "Sort: {0}"
        /// </summary>
        public static LocalisableString Sort(LocalisableString label) => new TranslatableString(getKey(@"sort"), @"Sort: {0}", label);

        /// <summary>
        /// "Updated {0}m ago"
        /// </summary>
        public static LocalisableString UpdatedMinutes(int minutes) => new TranslatableString(getKey(@"updated_minutes"), @"Updated {0}m ago", minutes);

        /// <summary>
        /// "Updated {0}h ago"
        /// </summary>
        public static LocalisableString UpdatedHours(int hours) => new TranslatableString(getKey(@"updated_hours"), @"Updated {0}h ago", hours);

        /// <summary>
        /// "Updated {0}d ago"
        /// </summary>
        public static LocalisableString UpdatedDays(int days) => new TranslatableString(getKey(@"updated_days"), @"Updated {0}d ago", days);

        /// <summary>
        /// "Updated {0}mo ago"
        /// </summary>
        public static LocalisableString UpdatedMonths(int months) => new TranslatableString(getKey(@"updated_months"), @"Updated {0}mo ago", months);

        /// <summary>
        /// "Updated {0}"
        /// </summary>
        public static LocalisableString UpdatedDate(LocalisableString date) => new TranslatableString(getKey(@"updated_date"), @"Updated {0}", date);

        /// <summary>
        /// "{0}–{1} misses"
        /// </summary>
        public static LocalisableString MissRange(int min, int max) => new TranslatableString(getKey(@"miss_range"), @"{0}–{1} misses", min, max);

        /// <summary>
        /// "{0}+ misses"
        /// </summary>
        public static LocalisableString MinMisses(int min) => new TranslatableString(getKey(@"min_misses"), @"{0}+ misses", min);

        /// <summary>
        /// "≤{0} misses"
        /// </summary>
        public static LocalisableString MaxMisses(int max) => new TranslatableString(getKey(@"max_misses"), @"≤{0} misses", max);

        /// <summary>
        /// "{0:0.##}–{1:0.##}% acc"
        /// </summary>
        public static LocalisableString AccuracyRange(double min, double max) => new TranslatableString(getKey(@"accuracy_range"), @"{0:0.##}–{1:0.##}% acc", min, max);

        /// <summary>
        /// "≥{0:0.##}% acc"
        /// </summary>
        public static LocalisableString MinAccuracy(double min) => new TranslatableString(getKey(@"min_accuracy"), @"≥{0:0.##}% acc", min);

        /// <summary>
        /// "≤{0:0.##}% acc"
        /// </summary>
        public static LocalisableString MaxAccuracy(double max) => new TranslatableString(getKey(@"max_accuracy"), @"≤{0:0.##}% acc", max);

        /// <summary>
        /// "Val {0}–{1}"
        /// </summary>
        public static LocalisableString ValueRange(string min, string max) => new TranslatableString(getKey(@"value_range"), @"Val {0}–{1}", min, max);

        /// <summary>
        /// "Val ≥{0}"
        /// </summary>
        public static LocalisableString MinValue(string min) => new TranslatableString(getKey(@"min_value"), @"Val ≥{0}", min);

        /// <summary>
        /// "Val ≤{0}"
        /// </summary>
        public static LocalisableString MaxValue(string max) => new TranslatableString(getKey(@"max_value"), @"Val ≤{0}", max);

        /// <summary>
        /// "{0:N0} miss|{0:N0} misses"
        /// </summary>
        public static LocalisableString Misses(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"misses"), @"{0:N0} miss|{0:N0} misses", count), count, '|');

        /// <summary>
        /// "One-Miss Chokes"
        /// </summary>
        public static LocalisableString ChokesName => new TranslatableString(getKey(@"chokes_name"), @"One-Miss Chokes");

        /// <summary>
        /// "1-Miss Chokes"
        /// </summary>
        public static LocalisableString Chokes => new TranslatableString(getKey(@"chokes"), @"1-Miss Chokes");

        /// <summary>
        /// "5-6★ Collection"
        /// </summary>
        public static LocalisableString StarRangeName => new TranslatableString(getKey(@"star_range_name"), @"5-6★ Collection");

        /// <summary>
        /// "5-6★ Range"
        /// </summary>
        public static LocalisableString StarRangeTemplate => new TranslatableString(getKey(@"star_range_template"), @"5-6★ Range");

        /// <summary>
        /// "New Ranked (14d)"
        /// </summary>
        public static LocalisableString RecentName => new TranslatableString(getKey(@"recent_name"), @"New Ranked (14d)");

        /// <summary>
        /// "New Maps (14d)"
        /// </summary>
        public static LocalisableString Recent => new TranslatableString(getKey(@"recent"), @"New Maps (14d)");

        /// <summary>
        /// "Short Maps"
        /// </summary>
        public static LocalisableString ShortName => new TranslatableString(getKey(@"short_name"), @"Short Maps");

        /// <summary>
        /// "Short (&lt;120s)"
        /// </summary>
        public static LocalisableString Short => new TranslatableString(getKey(@"short"), @"Short (<120s)");

        /// <summary>
        /// "Low Accuracy Fixes"
        /// </summary>
        public static LocalisableString LowAccuracyName => new TranslatableString(getKey(@"low_accuracy_name"), @"Low Accuracy Fixes");

        /// <summary>
        /// "Low Acc (&lt;95%)"
        /// </summary>
        public static LocalisableString LowAccuracy => new TranslatableString(getKey(@"low_accuracy"), @"Low Acc (<95%)");

        /// <summary>
        /// "High Score Value"
        /// </summary>
        public static LocalisableString HighValueName => new TranslatableString(getKey(@"high_value_name"), @"High Score Value");

        /// <summary>
        /// "High Value (20M+)"
        /// </summary>
        public static LocalisableString HighValue => new TranslatableString(getKey(@"high_value"), @"High Value (20M+)");

        /// <summary>
        /// "Headroom: the map's max possible score minus your best."
        /// </summary>
        public static LocalisableString HeadroomHint => new TranslatableString(getKey(@"headroom_hint"), @"Headroom: the map's max possible score minus your best.");

        /// <summary>
        /// "Back"
        /// </summary>
        public static LocalisableString Back => new TranslatableString(getKey(@"back"), @"Back");

        /// <summary>
        /// "Dynamic collection name..."
        /// </summary>
        public static LocalisableString NamePlaceholder => new TranslatableString(getKey(@"name_placeholder"), @"Dynamic collection name...");

        /// <summary>
        /// "Preview"
        /// </summary>
        public static LocalisableString Preview => new TranslatableString(getKey(@"preview"), @"Preview");

        /// <summary>
        /// "Save"
        /// </summary>
        public static LocalisableString Save => new TranslatableString(getKey(@"save"), @"Save");

        /// <summary>
        /// "Freeze"
        /// </summary>
        public static LocalisableString Freeze => new TranslatableString(getKey(@"freeze"), @"Freeze");

        /// <summary>
        /// "Delete dynamic collection"
        /// </summary>
        public static LocalisableString DeleteDynamicCollection => new TranslatableString(getKey(@"delete_dynamic_collection"), @"Delete dynamic collection");

        /// <summary>
        /// "days"
        /// </summary>
        public static LocalisableString Days => new TranslatableString(getKey(@"days"), @"days");

        /// <summary>
        /// "New(d)"
        /// </summary>
        public static LocalisableString NewDays => new TranslatableString(getKey(@"new_days"), @"New(d)");

        /// <summary>
        /// "min"
        /// </summary>
        public static LocalisableString Min => new TranslatableString(getKey(@"min"), @"min");

        /// <summary>
        /// "Len(s)"
        /// </summary>
        public static LocalisableString LengthSeconds => new TranslatableString(getKey(@"length_seconds"), @"Len(s)");

        /// <summary>
        /// "max"
        /// </summary>
        public static LocalisableString Max => new TranslatableString(getKey(@"max"), @"max");

        /// <summary>
        /// "Miss"
        /// </summary>
        public static LocalisableString Miss => new TranslatableString(getKey(@"miss"), @"Miss");

        /// <summary>
        /// "Acc≤%"
        /// </summary>
        public static LocalisableString MaxAccuracyLabel => new TranslatableString(getKey(@"max_accuracy_label"), @"Acc≤%");

        /// <summary>
        /// "score"
        /// </summary>
        public static LocalisableString Score => new TranslatableString(getKey(@"score"), @"score");

        /// <summary>
        /// "Val≥"
        /// </summary>
        public static LocalisableString MinValueLabel => new TranslatableString(getKey(@"min_value_label"), @"Val≥");

        /// <summary>
        /// "Pick a template or set rules, then Preview or Save."
        /// </summary>
        public static LocalisableString TemplateHint => new TranslatableString(getKey(@"template_hint"), @"Pick a template or set rules, then Preview or Save.");

        /// <summary>
        /// "Ranked in the last N days."
        /// </summary>
        public static LocalisableString NewTooltip => new TranslatableString(getKey(@"new_tooltip"), @"Ranked in the last N days.");

        /// <summary>
        /// "Length range in seconds."
        /// </summary>
        public static LocalisableString LengthTooltip => new TranslatableString(getKey(@"length_tooltip"), @"Length range in seconds.");

        /// <summary>
        /// "Misses on your best score."
        /// </summary>
        public static LocalisableString MissTooltip => new TranslatableString(getKey(@"miss_tooltip"), @"Misses on your best score.");

        /// <summary>
        /// "Your best accuracy is at most this."
        /// </summary>
        public static LocalisableString AccuracyTooltip => new TranslatableString(getKey(@"accuracy_tooltip"), @"Your best accuracy is at most this.");

        /// <summary>
        /// "The map's max possible score is at least this."
        /// </summary>
        public static LocalisableString ValueTooltip => new TranslatableString(getKey(@"value_tooltip"), @"The map's max possible score is at least this.");

        /// <summary>
        /// "Evaluating live dynamic collection..."
        /// </summary>
        public static LocalisableString Evaluating => new TranslatableString(getKey(@"evaluating"), @"Evaluating live dynamic collection...");

        /// <summary>
        /// "Couldn't evaluate this dynamic collection."
        /// </summary>
        public static LocalisableString EvaluationFailed => new TranslatableString(getKey(@"evaluation_failed"), @"Couldn't evaluate this dynamic collection.");

        /// <summary>
        /// "Evaluating preview..."
        /// </summary>
        public static LocalisableString Previewing => new TranslatableString(getKey(@"previewing"), @"Evaluating preview...");

        /// <summary>
        /// "Couldn't preview these dynamic rules."
        /// </summary>
        public static LocalisableString PreviewFailed => new TranslatableString(getKey(@"preview_failed"), @"Couldn't preview these dynamic rules.");

        /// <summary>
        /// "Rules are too broad to evaluate in time. Narrow your filters."
        /// </summary>
        public static LocalisableString TooBroad => new TranslatableString(getKey(@"too_broad"), @"Rules are too broad to evaluate in time. Narrow your filters.");

        /// <summary>
        /// "Enter a valid collection name (1–80 characters)."
        /// </summary>
        public static LocalisableString NameError => new TranslatableString(getKey(@"name_error"), @"Enter a valid collection name (1–80 characters).");

        /// <summary>
        /// "Saving dynamic collection..."
        /// </summary>
        public static LocalisableString Saving => new TranslatableString(getKey(@"saving"), @"Saving dynamic collection...");

        /// <summary>
        /// "Saved dynamic collection."
        /// </summary>
        public static LocalisableString Saved => new TranslatableString(getKey(@"saved"), @"Saved dynamic collection.");

        /// <summary>
        /// "Couldn't save dynamic collection."
        /// </summary>
        public static LocalisableString SaveFailed => new TranslatableString(getKey(@"save_failed"), @"Couldn't save dynamic collection.");

        /// <summary>
        /// "Created dynamic collection."
        /// </summary>
        public static LocalisableString Created => new TranslatableString(getKey(@"created"), @"Created dynamic collection.");

        /// <summary>
        /// "Couldn't create dynamic collection."
        /// </summary>
        public static LocalisableString CreateFailed => new TranslatableString(getKey(@"create_failed"), @"Couldn't create dynamic collection.");

        /// <summary>
        /// "Couldn't delete dynamic collection."
        /// </summary>
        public static LocalisableString DeleteFailed => new TranslatableString(getKey(@"delete_failed"), @"Couldn't delete dynamic collection.");

        /// <summary>
        /// "Freezing to static collection..."
        /// </summary>
        public static LocalisableString Freezing => new TranslatableString(getKey(@"freezing"), @"Freezing to static collection...");

        /// <summary>
        /// "Couldn't freeze to static collection."
        /// </summary>
        public static LocalisableString FreezeFailed => new TranslatableString(getKey(@"freeze_failed"), @"Couldn't freeze to static collection.");

        /// <summary>
        /// "No maps match. Miss and accuracy rules only match maps where you have a score on this server. Play some maps here, or loosen a rule."
        /// </summary>
        public static LocalisableString NoMapsWithScore => new TranslatableString(getKey(@"no_maps_with_score"), @"No maps match. Miss and accuracy rules only match maps where you have a score on this server. Play some maps here, or loosen a rule.");

        /// <summary>
        /// "No maps match. Try a wider star, length or day range, or another ruleset."
        /// </summary>
        public static LocalisableString NoMaps => new TranslatableString(getKey(@"no_maps"), @"No maps match. Try a wider star, length or day range, or another ruleset.");

        /// <summary>
        /// "val {0}"
        /// </summary>
        public static LocalisableString MapValue(string value) => new TranslatableString(getKey(@"map_value"), @"val {0}", value);

        /// <summary>
        /// "{0:N0} matching map. Updates as your scores and new maps come in.|{0:N0} matching maps. Updates as your scores and new maps come in."
        /// </summary>
        public static LocalisableString Matches(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"matches"), @"{0:N0} matching map. Updates as your scores and new maps come in.|{0:N0} matching maps. Updates as your scores and new maps come in.", count), count, '|');

        /// <summary>
        /// "{0:N0} matching map (showing the first ones). Updates as your scores and new maps come in.|{0:N0} matching maps (showing the first ones). Updates as your scores and new maps come in."
        /// </summary>
        public static LocalisableString Truncated(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"truncated"), @"{0:N0} matching map (showing the first ones). Updates as your scores and new maps come in.|{0:N0} matching maps (showing the first ones). Updates as your scores and new maps come in.", count), count, '|');

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
