// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class ScosuSmartPicksStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuSmartPicks";

        /// <summary>
        /// "For you"
        /// </summary>
        public static LocalisableString ForYou => new TranslatableString(getKey(@"for_you"), @"For you");

        /// <summary>
        /// "Almost FC"
        /// </summary>
        public static LocalisableString AlmostFc => new TranslatableString(getKey(@"almost_fc"), @"Almost FC");

        /// <summary>
        /// "Discover"
        /// </summary>
        public static LocalisableString Discover => new TranslatableString(getKey(@"discover"), @"Discover");

        /// <summary>
        /// "Gain / min"
        /// </summary>
        public static LocalisableString GainMin => new TranslatableString(getKey(@"gain_min"), @"Gain / min");

        /// <summary>
        /// "Shortest"
        /// </summary>
        public static LocalisableString Shortest => new TranslatableString(getKey(@"shortest"), @"Shortest");

        /// <summary>
        /// "Longest"
        /// </summary>
        public static LocalisableString Longest => new TranslatableString(getKey(@"longest"), @"Longest");

        /// <summary>
        /// "Easiest"
        /// </summary>
        public static LocalisableString Easiest => new TranslatableString(getKey(@"easiest"), @"Easiest");

        /// <summary>
        /// "Hardest"
        /// </summary>
        public static LocalisableString Hardest => new TranslatableString(getKey(@"hardest"), @"Hardest");

        /// <summary>
        /// "Recommended"
        /// </summary>
        public static LocalisableString Recommended => new TranslatableString(getKey(@"recommended"), @"Recommended");

        /// <summary>
        /// "≤ 2 min"
        /// </summary>
        public static LocalisableString UpToTwoMinutes => new TranslatableString(getKey(@"up_to_two_minutes"), @"≤ 2 min");

        /// <summary>
        /// "≤ 3 min"
        /// </summary>
        public static LocalisableString UpToThreeMinutes => new TranslatableString(getKey(@"up_to_three_minutes"), @"≤ 3 min");

        /// <summary>
        /// "≤ 5 min"
        /// </summary>
        public static LocalisableString UpToFiveMinutes => new TranslatableString(getKey(@"up_to_five_minutes"), @"≤ 5 min");

        /// <summary>
        /// "5+ min"
        /// </summary>
        public static LocalisableString OverFiveMinutes => new TranslatableString(getKey(@"over_five_minutes"), @"5+ min");

        /// <summary>
        /// "Any length"
        /// </summary>
        public static LocalisableString AnyLength => new TranslatableString(getKey(@"any_length"), @"Any length");

        /// <summary>
        /// "Any"
        /// </summary>
        public static LocalisableString Any => new TranslatableString(getKey(@"any"), @"Any");

        /// <summary>
        /// "Any BPM"
        /// </summary>
        public static LocalisableString AnyBpm => new TranslatableString(getKey(@"any_bpm"), @"Any BPM");

        /// <summary>
        /// "Played"
        /// </summary>
        public static LocalisableString Played => new TranslatableString(getKey(@"played"), @"Played");

        /// <summary>
        /// "Unplayed"
        /// </summary>
        public static LocalisableString Unplayed => new TranslatableString(getKey(@"unplayed"), @"Unplayed");

        /// <summary>
        /// "All plays"
        /// </summary>
        public static LocalisableString AllPlays => new TranslatableString(getKey(@"all_plays"), @"All plays");

        /// <summary>
        /// "Length"
        /// </summary>
        public static LocalisableString Length => new TranslatableString(getKey(@"length"), @"Length");

        /// <summary>
        /// "Estimated gain"
        /// </summary>
        public static LocalisableString EstimatedGain => new TranslatableString(getKey(@"estimated_gain"), @"Estimated gain");

        /// <summary>
        /// "Gain per minute"
        /// </summary>
        public static LocalisableString GainPerMinute => new TranslatableString(getKey(@"gain_per_minute"), @"Gain per minute");

        /// <summary>
        /// "Best combo"
        /// </summary>
        public static LocalisableString BestCombo => new TranslatableString(getKey(@"best_combo"), @"Best combo");

        /// <summary>
        /// "Sort order (right click to go back)"
        /// </summary>
        public static LocalisableString SortTooltip => new TranslatableString(getKey(@"sort_tooltip"), @"Sort order (right click to go back)");

        /// <summary>
        /// "Map length (right click to go back)"
        /// </summary>
        public static LocalisableString LengthTooltip => new TranslatableString(getKey(@"length_tooltip"), @"Map length (right click to go back)");

        /// <summary>
        /// "Star rating (right click to go back)"
        /// </summary>
        public static LocalisableString StarsTooltip => new TranslatableString(getKey(@"stars_tooltip"), @"Star rating (right click to go back)");

        /// <summary>
        /// "BPM (right click to go back)"
        /// </summary>
        public static LocalisableString BpmTooltip => new TranslatableString(getKey(@"bpm_tooltip"), @"BPM (right click to go back)");

        /// <summary>
        /// "Played before or not (right click to go back)"
        /// </summary>
        public static LocalisableString PlayedTooltip => new TranslatableString(getKey(@"played_tooltip"), @"Played before or not (right click to go back)");

        /// <summary>
        /// "Installed"
        /// </summary>
        public static LocalisableString Installed => new TranslatableString(getKey(@"installed"), @"Installed");

        /// <summary>
        /// "Only maps already downloaded"
        /// </summary>
        public static LocalisableString OnlyMapsAlreadyDownloaded => new TranslatableString(getKey(@"only_maps_already_downloaded"), @"Only maps already downloaded");

        /// <summary>
        /// "Clear search and filters"
        /// </summary>
        public static LocalisableString ClearSearchAndFilters => new TranslatableString(getKey(@"clear_search_and_filters"), @"Clear search and filters");

        /// <summary>
        /// "BEATMAP"
        /// </summary>
        public static LocalisableString HeaderBeatmap => new TranslatableString(getKey(@"header_beatmap"), @"BEATMAP");

        /// <summary>
        /// "STARS"
        /// </summary>
        public static LocalisableString HeaderStars => new TranslatableString(getKey(@"header_stars"), @"STARS");

        /// <summary>
        /// "LENGTH"
        /// </summary>
        public static LocalisableString HeaderLength => new TranslatableString(getKey(@"header_length"), @"LENGTH");

        /// <summary>
        /// "BEST"
        /// </summary>
        public static LocalisableString HeaderBest => new TranslatableString(getKey(@"header_best"), @"BEST");

        /// <summary>
        /// "PER MIN"
        /// </summary>
        public static LocalisableString HeaderPerMinute => new TranslatableString(getKey(@"header_per_minute"), @"PER MIN");

        /// <summary>
        /// "Refresh"
        /// </summary>
        public static LocalisableString Refresh => new TranslatableString(getKey(@"refresh"), @"Refresh");

        /// <summary>
        /// "Select map"
        /// </summary>
        public static LocalisableString SelectMap => new TranslatableString(getKey(@"select_map"), @"Select map");

        /// <summary>
        /// "Song select"
        /// </summary>
        public static LocalisableString SongSelect => new TranslatableString(getKey(@"song_select"), @"Song select");

        /// <summary>
        /// "Smart picks"
        /// </summary>
        public static LocalisableString SmartPicks => new TranslatableString(getKey(@"smart_picks"), @"Smart picks");

        /// <summary>
        /// "Saved"
        /// </summary>
        public static LocalisableString Saved => new TranslatableString(getKey(@"saved"), @"Saved");

        /// <summary>
        /// "Restore hidden"
        /// </summary>
        public static LocalisableString RestoreHidden => new TranslatableString(getKey(@"restore_hidden"), @"Restore hidden");

        /// <summary>
        /// "Hide map"
        /// </summary>
        public static LocalisableString HideMap => new TranslatableString(getKey(@"hide_map"), @"Hide map");

        /// <summary>
        /// "Save map"
        /// </summary>
        public static LocalisableString SaveMap => new TranslatableString(getKey(@"save_map"), @"Save map");

        /// <summary>
        /// "Switch to a scosu server to get personalised picks."
        /// </summary>
        public static LocalisableString SwitchServer => new TranslatableString(getKey(@"switch_server"), @"Switch to a scosu server to get personalised picks.");

        /// <summary>
        /// "Smart picks are only available on scosu"
        /// </summary>
        public static LocalisableString ScosuOnly => new TranslatableString(getKey(@"scosu_only"), @"Smart picks are only available on scosu");

        /// <summary>
        /// "Sign in to your scosu account to get personalised map recommendations."
        /// </summary>
        public static LocalisableString SignIn => new TranslatableString(getKey(@"sign_in"), @"Sign in to your scosu account to get personalised map recommendations.");

        /// <summary>
        /// "Log in to see smart picks"
        /// </summary>
        public static LocalisableString LoginRequired => new TranslatableString(getKey(@"login_required"), @"Log in to see smart picks");

        /// <summary>
        /// "Smart picks are available for osu!, taiko, catch, and mania."
        /// </summary>
        public static LocalisableString SupportedRulesets => new TranslatableString(getKey(@"supported_rulesets"), @"Smart picks are available for osu!, taiko, catch, and mania.");

        /// <summary>
        /// "Unsupported ruleset"
        /// </summary>
        public static LocalisableString UnsupportedRuleset => new TranslatableString(getKey(@"unsupported_ruleset"), @"Unsupported ruleset");

        /// <summary>
        /// "Check your connection and try again."
        /// </summary>
        public static LocalisableString CheckConnection => new TranslatableString(getKey(@"check_connection"), @"Check your connection and try again.");

        /// <summary>
        /// "Couldn't load smart picks right now"
        /// </summary>
        public static LocalisableString LoadFailed => new TranslatableString(getKey(@"load_failed"), @"Couldn't load smart picks right now");

        /// <summary>
        /// "Try switching categories or adjusting your active mods."
        /// </summary>
        public static LocalisableString TryOtherMods => new TranslatableString(getKey(@"try_other_mods"), @"Try switching categories or adjusting your active mods.");

        /// <summary>
        /// "No smart picks for this filter"
        /// </summary>
        public static LocalisableString FilterEmpty => new TranslatableString(getKey(@"filter_empty"), @"No smart picks for this filter");

        /// <summary>
        /// "No smart picks for these mods"
        /// </summary>
        public static LocalisableString NoSmartPicksForTheseMods => new TranslatableString(getKey(@"no_smart_picks_for_these_mods"), @"No smart picks for these mods");

        /// <summary>
        /// "Unsave"
        /// </summary>
        public static LocalisableString Unsave => new TranslatableString(getKey(@"unsave"), @"Unsave");

        /// <summary>
        /// "Save a map to keep it here for this ruleset and mod combination."
        /// </summary>
        public static LocalisableString SaveHint => new TranslatableString(getKey(@"save_hint"), @"Save a map to keep it here for this ruleset and mod combination.");

        /// <summary>
        /// "No saved picks yet"
        /// </summary>
        public static LocalisableString NoSavedPicks => new TranslatableString(getKey(@"no_saved_picks"), @"No saved picks yet");

        /// <summary>
        /// "All picks hidden"
        /// </summary>
        public static LocalisableString AllHidden => new TranslatableString(getKey(@"all_hidden"), @"All picks hidden");

        /// <summary>
        /// "Reset the filters to see all saved maps."
        /// </summary>
        public static LocalisableString ResetSaved => new TranslatableString(getKey(@"reset_saved"), @"Reset the filters to see all saved maps.");

        /// <summary>
        /// "Loading smart picks..."
        /// </summary>
        public static LocalisableString Loading => new TranslatableString(getKey(@"loading"), @"Loading smart picks...");

        /// <summary>
        /// "Retry"
        /// </summary>
        public static LocalisableString Retry => new TranslatableString(getKey(@"retry"), @"Retry");

        /// <summary>
        /// "Ranked"
        /// </summary>
        public static LocalisableString Ranked => new TranslatableString(getKey(@"ranked"), @"Ranked");

        /// <summary>
        /// "ALMOST FC"
        /// </summary>
        public static LocalisableString KindAlmostFc => new TranslatableString(getKey(@"kind_almost_fc"), @"ALMOST FC");

        /// <summary>
        /// "DISCOVER"
        /// </summary>
        public static LocalisableString KindDiscover => new TranslatableString(getKey(@"kind_discover"), @"DISCOVER");

        /// <summary>
        /// "IMPROVE"
        /// </summary>
        public static LocalisableString KindImprove => new TranslatableString(getKey(@"kind_improve"), @"IMPROVE");

        /// <summary>
        /// "{0}  ·  mapped by {1}"
        /// </summary>
        public static LocalisableString MappedBy(string artist, string creator) => new TranslatableString(getKey(@"mapped_by"), @"{0}  ·  mapped by {1}", artist, creator);

        /// <summary>
        /// "Best · {0}"
        /// </summary>
        public static LocalisableString BestScore(string score) => new TranslatableString(getKey(@"best_score"), @"Best · {0}", score);

        /// <summary>
        /// "Target · {0} at {1}% FC"
        /// </summary>
        public static LocalisableString TargetAccuracy(string score, string accuracy) => new TranslatableString(getKey(@"target_accuracy"), @"Target · {0} at {1}% FC", score, accuracy);

        /// <summary>
        /// "Target · {0}"
        /// </summary>
        public static LocalisableString Target(string score) => new TranslatableString(getKey(@"target"), @"Target · {0}", score);

        /// <summary>
        /// "Why this map?  ·  {0}"
        /// </summary>
        public static LocalisableString Reason(LocalisableString reason) => new TranslatableString(getKey(@"reason"), @"Why this map?  ·  {0}", reason);

        /// <summary>
        /// "Your best run leaves {0} on the table. Try a full combo."
        /// </summary>
        public static LocalisableString ImproveEstimate(string gain) => new TranslatableString(getKey(@"improve_estimate"), @"Your best run leaves {0} on the table. Try a full combo.", gain);

        /// <summary>
        /// "Your best run leaves {0} on the table. Try a full combo at {1}% accuracy."
        /// </summary>
        public static LocalisableString ImproveEstimateAccuracy(string gain, string accuracy) => new TranslatableString(getKey(@"improve_estimate_accuracy"), @"Your best run leaves {0} on the table. Try a full combo at {1}% accuracy.", gain, accuracy);

        /// <summary>
        /// "Starter estimate based on a full combo. One pass unlocks personal estimates."
        /// </summary>
        public static LocalisableString StarterEstimate => new TranslatableString(getKey(@"starter_estimate"), @"Starter estimate based on a full combo. One pass unlocks personal estimates.");

        /// <summary>
        /// "Starter estimate based on a full combo at {0}% accuracy. One pass unlocks personal estimates."
        /// </summary>
        public static LocalisableString StarterEstimateAccuracy(string accuracy) => new TranslatableString(getKey(@"starter_estimate_accuracy"), @"Starter estimate based on a full combo at {0}% accuracy. One pass unlocks personal estimates.", accuracy);

        /// <summary>
        /// "Best {0} → {1} at {2}% FC"
        /// </summary>
        public static LocalisableString BestToTarget(string best, string target, string accuracy) => new TranslatableString(getKey(@"best_to_target"), @"Best {0} → {1} at {2}% FC", best, target, accuracy);

        /// <summary>
        /// "No best → {0} at {1}% FC"
        /// </summary>
        public static LocalisableString NoBestToTarget(string target, string accuracy) => new TranslatableString(getKey(@"no_best_to_target"), @"No best → {0} at {1}% FC", target, accuracy);

        /// <summary>
        /// "{0} PICK|{0} PICKS"
        /// </summary>
        public static LocalisableString PickCount(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"pick_count"), @"{0} PICK|{0} PICKS", count), count, '|');

        /// <summary>
        /// "up to {0}"
        /// </summary>
        public static LocalisableString TotalGain(string gain) => new TranslatableString(getKey(@"total_gain"), @"up to {0}", gain);

        /// <summary>
        /// "{0} OF {1} PICK|{0} OF {1} PICKS"
        /// </summary>
        public static LocalisableString ShownPicks(int shown, int total) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"shown_picks"), @"{0} OF {1} PICK|{0} OF {1} PICKS", shown, total), total, '|');

        /// <summary>
        /// "{0} / min"
        /// </summary>
        public static LocalisableString PerMinute(string gain) => new TranslatableString(getKey(@"per_minute"), @"{0} / min", gain);

        /// <summary>
        /// "No Mod"
        /// </summary>
        public static LocalisableString NoMod => new TranslatableString(getKey(@"no_mod"), @"No Mod");

        /// <summary>
        /// "{0} (custom)"
        /// </summary>
        public static LocalisableString CustomMod(string acronym) => new TranslatableString(getKey(@"custom_mod"), @"{0} (custom)", acronym);

        /// <summary>
        /// "Loved"
        /// </summary>
        public static LocalisableString Loved => new TranslatableString(getKey(@"loved"), @"Loved");

        /// <summary>
        /// "Approved"
        /// </summary>
        public static LocalisableString Approved => new TranslatableString(getKey(@"approved"), @"Approved");

        /// <summary>
        /// "Qualified"
        /// </summary>
        public static LocalisableString Qualified => new TranslatableString(getKey(@"qualified"), @"Qualified");

        /// <summary>
        /// "Pending"
        /// </summary>
        public static LocalisableString Pending => new TranslatableString(getKey(@"pending"), @"Pending");

        /// <summary>
        /// "Graveyard"
        /// </summary>
        public static LocalisableString Graveyard => new TranslatableString(getKey(@"graveyard"), @"Graveyard");

        /// <summary>
        /// "Wip"
        /// </summary>
        public static LocalisableString Wip => new TranslatableString(getKey(@"wip"), @"Wip");

        /// <summary>
        /// "Restore hidden ({0})"
        /// </summary>
        public static LocalisableString RestoreCount(int count) => new TranslatableString(getKey(@"restore_count"), @"Restore hidden ({0})", count);

        /// <summary>
        /// "Saved ({0})"
        /// </summary>
        public static LocalisableString SavedCount(int count) => new TranslatableString(getKey(@"saved_count"), @"Saved ({0})", count);

        /// <summary>
        /// "{0}  ·  SAVED ESTIMATES"
        /// </summary>
        public static LocalisableString SavedEstimates(LocalisableString count) => new TranslatableString(getKey(@"saved_estimates"), @"{0}  ·  SAVED ESTIMATES", count);

        /// <summary>
        /// "Score farm"
        /// </summary>
        public static LocalisableString ScoreFarm => new TranslatableString(getKey(@"score_farm"), @"Score farm");

        /// <summary>
        /// "Likely gain"
        /// </summary>
        public static LocalisableString LikelyGain => new TranslatableString(getKey(@"likely_gain"), @"Likely gain");

        /// <summary>
        /// "Gain if FC"
        /// </summary>
        public static LocalisableString SortFullComboGain => new TranslatableString(getKey(@"sort_full_combo_gain"), @"Gain if FC");

        /// <summary>
        /// "With a full combo"
        /// </summary>
        public static LocalisableString WithFullCombo => new TranslatableString(getKey(@"with_full_combo"), @"With a full combo");

        /// <summary>
        /// "Likely gain is what you usually reach on similar maps."
        /// </summary>
        public static LocalisableString LikelyHint => new TranslatableString(getKey(@"likely_hint"), @"Likely gain is what you usually reach on similar maps.");

        /// <summary>
        /// "LIKELY"
        /// </summary>
        public static LocalisableString HeaderLikely => new TranslatableString(getKey(@"header_likely"), @"LIKELY");

        /// <summary>
        /// "IF FC"
        /// </summary>
        public static LocalisableString HeaderFullCombo => new TranslatableString(getKey(@"header_full_combo"), @"IF FC");

        /// <summary>
        /// "What you would likely gain, going by your plays on similar maps (click to sort)"
        /// </summary>
        public static LocalisableString LikelyTooltip => new TranslatableString(getKey(@"likely_tooltip"), @"What you would likely gain, going by your plays on similar maps (click to sort)");

        /// <summary>
        /// "What a full combo would add (click to sort)"
        /// </summary>
        public static LocalisableString FullComboTooltip => new TranslatableString(getKey(@"full_combo_tooltip"), @"What a full combo would add (click to sort)");

        /// <summary>
        /// "Likely gain per minute of play (click to sort)"
        /// </summary>
        public static LocalisableString PerMinuteTooltip => new TranslatableString(getKey(@"per_minute_tooltip"), @"Likely gain per minute of play (click to sort)");

        /// <summary>
        /// "Click to sort, click again to reverse"
        /// </summary>
        public static LocalisableString ColumnTooltip => new TranslatableString(getKey(@"column_tooltip"), @"Click to sort, click again to reverse");

        /// <summary>
        /// "Download"
        /// </summary>
        public static LocalisableString Download => new TranslatableString(getKey(@"download"), @"Download");

        /// <summary>
        /// "Download (the list stays open)"
        /// </summary>
        public static LocalisableString DownloadTooltip => new TranslatableString(getKey(@"download_tooltip"), @"Download (the list stays open)");

        /// <summary>
        /// "Downloading {0}%"
        /// </summary>
        public static LocalisableString Downloading(int percent) => new TranslatableString(getKey(@"downloading"), @"Downloading {0}%", percent);

        /// <summary>
        /// "Waiting to download"
        /// </summary>
        public static LocalisableString Queued => new TranslatableString(getKey(@"queued"), @"Waiting to download");

        /// <summary>
        /// "Importing..."
        /// </summary>
        public static LocalisableString Importing => new TranslatableString(getKey(@"importing"), @"Importing...");

        /// <summary>
        /// "The download failed. Click to try again."
        /// </summary>
        public static LocalisableString DownloadFailed => new TranslatableString(getKey(@"download_failed"), @"The download failed. Click to try again.");

        /// <summary>
        /// "This difficulty wasn't in the download. Click to open the map's page."
        /// </summary>
        public static LocalisableString NotInDownload => new TranslatableString(getKey(@"not_in_download"), @"This difficulty wasn't in the download. Click to open the map's page.");

        /// <summary>
        /// "Played. Refresh to update its numbers."
        /// </summary>
        public static LocalisableString PlayedTick => new TranslatableString(getKey(@"played_tick"), @"Played. Refresh to update its numbers.");

        /// <summary>
        /// "Download {0} missing from the top {1}"
        /// </summary>
        public static LocalisableString DownloadTop(int missing, int top) => new TranslatableString(getKey(@"download_top"), @"Download {0} missing from the top {1}", missing, top);

        /// <summary>
        /// "Cancel {0} waiting"
        /// </summary>
        public static LocalisableString CancelWaiting(int count) => new TranslatableString(getKey(@"cancel_waiting"), @"Cancel {0} waiting", count);

        /// <summary>
        /// "Open the map's page"
        /// </summary>
        public static LocalisableString OpenPage => new TranslatableString(getKey(@"open_page"), @"Open the map's page");

        /// <summary>
        /// "Loading more..."
        /// </summary>
        public static LocalisableString LoadingMore => new TranslatableString(getKey(@"loading_more"), @"Loading more...");

        /// <summary>
        /// "Load more"
        /// </summary>
        public static LocalisableString LoadMore => new TranslatableString(getKey(@"load_more"), @"Load more");

        /// <summary>
        /// "Couldn't load more. Click to try again."
        /// </summary>
        public static LocalisableString LoadMoreFailed => new TranslatableString(getKey(@"load_more_failed"), @"Couldn't load more. Click to try again.");

        /// <summary>
        /// "That's every map that fits."
        /// </summary>
        public static LocalisableString EndOfList => new TranslatableString(getKey(@"end_of_list"), @"That's every map that fits.");

        /// <summary>
        /// "{0} to pass {1} (#{2})"
        /// </summary>
        public static LocalisableString GoalNext(string needed, string player, int rank) => new TranslatableString(getKey(@"goal_next"), @"{0} to pass {1} (#{2})", needed, player, rank);

        /// <summary>
        /// "You're #{0}  ·  {1}"
        /// </summary>
        public static LocalisableString GoalWithRank(int rank, LocalisableString next) => new TranslatableString(getKey(@"goal_with_rank"), @"You're #{0}  ·  {1}", rank, next);

        /// <summary>
        /// "The likely gains up to here pass {0} (#{1})"
        /// </summary>
        public static LocalisableString GoalReached(string player, int rank) => new TranslatableString(getKey(@"goal_reached"), @"The likely gains up to here pass {0} (#{1})", player, rank);

        /// <summary>
        /// "↑↓ Browse  ·  F5 Refresh  ·  Enter Select or download"
        /// </summary>
        public static LocalisableString KeyboardHintsDownload => new TranslatableString(getKey(@"keyboard_hints_download"), @"↑↓ Browse  ·  F5 Refresh  ·  Enter Select or download");

        /// <summary>
        /// "Load the list again, with your latest plays (F5)"
        /// </summary>
        public static LocalisableString RefreshTooltip => new TranslatableString(getKey(@"refresh_tooltip"), @"Load the list again, with your latest plays (F5)");

        /// <summary>
        /// "Search maps"
        /// </summary>
        public static LocalisableString SearchMaps => new TranslatableString(getKey(@"search_maps"), @"Search maps");

        /// <summary>
        /// "Restore hidden maps to see them again."
        /// </summary>
        public static LocalisableString RestoreHiddenHint => new TranslatableString(getKey(@"restore_hidden_hint"), @"Restore hidden maps to see them again.");

        /// <summary>
        /// "No maps match these filters"
        /// </summary>
        public static LocalisableString NoMapsMatch => new TranslatableString(getKey(@"no_maps_match"), @"No maps match these filters");

        /// <summary>
        /// "Reset or widen the filters to see more maps."
        /// </summary>
        public static LocalisableString WidenFilters => new TranslatableString(getKey(@"widen_filters"), @"Reset or widen the filters to see more maps.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
