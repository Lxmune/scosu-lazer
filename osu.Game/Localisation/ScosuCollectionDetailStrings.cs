// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class ScosuCollectionDetailStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuCollectionDetail";

        /// <summary>
        /// "Play"
        /// </summary>
        public static LocalisableString Play => new TranslatableString(getKey(@"play"), @"Play");

        /// <summary>
        /// "Play in order"
        /// </summary>
        public static LocalisableString PlayInOrder => new TranslatableString(getKey(@"play_in_order"), @"Play in order");

        /// <summary>
        /// "Shuffle"
        /// </summary>
        public static LocalisableString PlayShuffled => new TranslatableString(getKey(@"play_shuffled"), @"Shuffle");

        /// <summary>
        /// "Every installed map, top to bottom"
        /// </summary>
        public static LocalisableString PlayInOrderDescription => new TranslatableString(getKey(@"play_in_order_description"), @"Every installed map, top to bottom");

        /// <summary>
        /// "Every installed map, in a random order"
        /// </summary>
        public static LocalisableString PlayShuffledDescription => new TranslatableString(getKey(@"play_shuffled_description"), @"Every installed map, in a random order");

        /// <summary>
        /// "Install at least one map to play this collection."
        /// </summary>
        public static LocalisableString NothingToPlay => new TranslatableString(getKey(@"nothing_to_play"), @"Install at least one map to play this collection.");

        /// <summary>
        /// "Download missing"
        /// </summary>
        public static LocalisableString DownloadMissing => new TranslatableString(getKey(@"download_missing"), @"Download missing");

        /// <summary>
        /// "All installed"
        /// </summary>
        public static LocalisableString AllInstalled => new TranslatableString(getKey(@"all_installed"), @"All installed");

        /// <summary>
        /// "Download all"
        /// </summary>
        public static LocalisableString DownloadAll => new TranslatableString(getKey(@"download_all"), @"Download all");

        /// <summary>
        /// "Retry failed"
        /// </summary>
        public static LocalisableString RetryFailed => new TranslatableString(getKey(@"retry_failed"), @"Retry failed");

        /// <summary>
        /// "Cancel"
        /// </summary>
        public static LocalisableString Cancel => new TranslatableString(getKey(@"cancel"), @"Cancel");

        /// <summary>
        /// "Downloading"
        /// </summary>
        public static LocalisableString Downloading => new TranslatableString(getKey(@"downloading"), @"Downloading");

        /// <summary>
        /// "Downloads finished"
        /// </summary>
        public static LocalisableString DownloadsFinished => new TranslatableString(getKey(@"downloads_finished"), @"Downloads finished");

        /// <summary>
        /// "Every map in this collection is installed."
        /// </summary>
        public static LocalisableString NoMissingMaps => new TranslatableString(getKey(@"no_missing_maps"), @"Every map in this collection is installed.");

        /// <summary>
        /// "Installed only"
        /// </summary>
        public static LocalisableString InstalledOnly => new TranslatableString(getKey(@"installed_only"), @"Installed only");

        /// <summary>
        /// "None of these maps are installed yet."
        /// </summary>
        public static LocalisableString NoInstalledMaps => new TranslatableString(getKey(@"no_installed_maps"), @"None of these maps are installed yet.");

        /// <summary>
        /// "More"
        /// </summary>
        public static LocalisableString More => new TranslatableString(getKey(@"more"), @"More");

        /// <summary>
        /// "Filters"
        /// </summary>
        public static LocalisableString Filters => new TranslatableString(getKey(@"filters"), @"Filters");

        /// <summary>
        /// "Picked automatically from the maps"
        /// </summary>
        public static LocalisableString TagsAreAutomatic => new TranslatableString(getKey(@"tags_are_automatic"), @"Picked automatically from the maps");

        /// <summary>
        /// "The selected difficulty is in this collection."
        /// </summary>
        public static LocalisableString CurrentDifficultyAdded => new TranslatableString(getKey(@"current_difficulty_added"), @"The selected difficulty is in this collection.");

        /// <summary>
        /// "Favourite"
        /// </summary>
        public static LocalisableString Favourite => new TranslatableString(getKey(@"favourite"), @"Favourite");

        /// <summary>
        /// "Remove from favourites"
        /// </summary>
        public static LocalisableString Unfavourite => new TranslatableString(getKey(@"unfavourite"), @"Remove from favourites");

        /// <summary>
        /// "Couldn't update favourites. Try again."
        /// </summary>
        public static LocalisableString FavouriteFailed => new TranslatableString(getKey(@"favourite_failed"), @"Couldn't update favourites. Try again.");

        /// <summary>
        /// "Drag the handles to reorder."
        /// </summary>
        public static LocalisableString ReorderHint => new TranslatableString(getKey(@"reorder_hint"), @"Drag the handles to reorder.");

        /// <summary>
        /// "Saving order..."
        /// </summary>
        public static LocalisableString ReorderSaving => new TranslatableString(getKey(@"reorder_saving"), @"Saving order...");

        /// <summary>
        /// "Couldn't save the new order; it was put back."
        /// </summary>
        public static LocalisableString ReorderFailed => new TranslatableString(getKey(@"reorder_failed"), @"Couldn't save the new order; it was put back.");

        /// <summary>
        /// "This collection changed elsewhere, so it was reloaded. Try again."
        /// </summary>
        public static LocalisableString ReorderStale => new TranslatableString(getKey(@"reorder_stale"), @"This collection changed elsewhere, so it was reloaded. Try again.");

        /// <summary>
        /// "avg stars"
        /// </summary>
        public static LocalisableString StatStars => new TranslatableString(getKey(@"stat_stars"), @"avg stars");

        /// <summary>
        /// "length"
        /// </summary>
        public static LocalisableString StatLength => new TranslatableString(getKey(@"stat_length"), @"length");

        /// <summary>
        /// "Collection play"
        /// </summary>
        public static LocalisableString SessionTitle => new TranslatableString(getKey(@"session_title"), @"Collection play");

        /// <summary>
        /// "Up next"
        /// </summary>
        public static LocalisableString SessionUpNext => new TranslatableString(getKey(@"session_up_next"), @"Up next");

        /// <summary>
        /// "Play next"
        /// </summary>
        public static LocalisableString SessionContinue => new TranslatableString(getKey(@"session_continue"), @"Play next");

        /// <summary>
        /// "Stop"
        /// </summary>
        public static LocalisableString SessionStop => new TranslatableString(getKey(@"session_stop"), @"Stop");

        /// <summary>
        /// "You played through this collection."
        /// </summary>
        public static LocalisableString SessionFinished => new TranslatableString(getKey(@"session_finished"), @"You played through this collection.");

        /// <summary>
        /// "None of this collection's maps could be played."
        /// </summary>
        public static LocalisableString SessionFinishedNothing => new TranslatableString(getKey(@"session_finished_nothing"), @"None of this collection's maps could be played.");

        /// <summary>
        /// "Done"
        /// </summary>
        public static LocalisableString SessionDone => new TranslatableString(getKey(@"session_done"), @"Done");

        /// <summary>
        /// "{0} missing map will be skipped.|{0} missing maps will be skipped."
        /// </summary>
        public static LocalisableString PlaySkipsMissing(int missing) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"play_skips_missing"), @"{0} missing map will be skipped.|{0} missing maps will be skipped.", missing), missing, '|');

        /// <summary>
        /// "{0} missing difficulty|{0} missing difficulties"
        /// </summary>
        public static LocalisableString MissingDifficulties(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"missing_difficulties"), @"{0} missing difficulty|{0} missing difficulties", count), count, '|');

        /// <summary>
        /// "{0} from {1} beatmap set.|{0} from {1} beatmap sets."
        /// </summary>
        public static LocalisableString MissingSets(LocalisableString missing, int sets) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"missing_sets"), @"{0} from {1} beatmap set.|{0} from {1} beatmap sets.", missing, sets), sets, '|');

        /// <summary>
        /// "{0} of {1} set done|{0} of {1} sets done"
        /// </summary>
        public static LocalisableString DownloadProgress(int done, int total) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"download_progress"), @"{0} of {1} set done|{0} of {1} sets done", done, total), total, '|');

        /// <summary>
        /// "{0} set failed to download.|{0} sets failed to download."
        /// </summary>
        public static LocalisableString DownloadFailures(int failed) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"download_failures"), @"{0} set failed to download.|{0} sets failed to download.", failed), failed, '|');

        /// <summary>
        /// "{0} difficulty not in the downloaded set (map updated or removed).|{0} difficulties not in the downloaded set (map updated or removed)."
        /// </summary>
        public static LocalisableString UnavailableAfterDownload(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"unavailable_after_download"), @"{0} difficulty not in the downloaded set (map updated or removed).|{0} difficulties not in the downloaded set (map updated or removed).", count), count, '|');

        /// <summary>
        /// "{0}/{1} installed"
        /// </summary>
        public static LocalisableString Installed(int installed, int total) => new TranslatableString(getKey(@"installed"), @"{0}/{1} installed", installed, total);

        /// <summary>
        /// "Map {0} of {1}"
        /// </summary>
        public static LocalisableString SessionPosition(int position, int total) => new TranslatableString(getKey(@"session_position"), @"Map {0} of {1}", position, total);

        /// <summary>
        /// "Starting in {0}s"
        /// </summary>
        public static LocalisableString SessionAutoContinue(int seconds) => new TranslatableString(getKey(@"session_auto_continue"), @"Starting in {0}s", seconds);

        /// <summary>
        /// "{0} played · {1} skipped (not installed)"
        /// </summary>
        public static LocalisableString SessionSummary(int played, int skipped) => new TranslatableString(getKey(@"session_summary"), @"{0} played · {1} skipped (not installed)", played, skipped);

        /// <summary>
        /// "{0} played"
        /// </summary>
        public static LocalisableString SessionPlayed(int played) => new TranslatableString(getKey(@"session_played"), @"{0} played", played);

        /// <summary>
        /// "All"
        /// </summary>
        public static LocalisableString All => new TranslatableString(getKey(@"all"), @"All");

        /// <summary>
        /// "Any status"
        /// </summary>
        public static LocalisableString AnyStatus => new TranslatableString(getKey(@"any_status"), @"Any status");

        /// <summary>
        /// "Ranked"
        /// </summary>
        public static LocalisableString Ranked => new TranslatableString(getKey(@"ranked"), @"Ranked");

        /// <summary>
        /// "Loved"
        /// </summary>
        public static LocalisableString Loved => new TranslatableString(getKey(@"loved"), @"Loved");

        /// <summary>
        /// "Qualified"
        /// </summary>
        public static LocalisableString Qualified => new TranslatableString(getKey(@"qualified"), @"Qualified");

        /// <summary>
        /// "Pending"
        /// </summary>
        public static LocalisableString Pending => new TranslatableString(getKey(@"pending"), @"Pending");

        /// <summary>
        /// "All maps"
        /// </summary>
        public static LocalisableString AllMaps => new TranslatableString(getKey(@"all_maps"), @"All maps");

        /// <summary>
        /// "Installed"
        /// </summary>
        public static LocalisableString InstalledFilter => new TranslatableString(getKey(@"installed_filter"), @"Installed");

        /// <summary>
        /// "Missing"
        /// </summary>
        public static LocalisableString Missing => new TranslatableString(getKey(@"missing"), @"Missing");

        /// <summary>
        /// "Any play"
        /// </summary>
        public static LocalisableString AnyPlay => new TranslatableString(getKey(@"any_play"), @"Any play");

        /// <summary>
        /// "Unplayed"
        /// </summary>
        public static LocalisableString Unplayed => new TranslatableString(getKey(@"unplayed"), @"Unplayed");

        /// <summary>
        /// "Played"
        /// </summary>
        public static LocalisableString Played => new TranslatableString(getKey(@"played"), @"Played");

        /// <summary>
        /// "Passed"
        /// </summary>
        public static LocalisableString Passed => new TranslatableString(getKey(@"passed"), @"Passed");

        /// <summary>
        /// "Unpassed"
        /// </summary>
        public static LocalisableString Unpassed => new TranslatableString(getKey(@"unpassed"), @"Unpassed");

        /// <summary>
        /// "Not FC"
        /// </summary>
        public static LocalisableString NotFc => new TranslatableString(getKey(@"not_fc"), @"Not FC");

        /// <summary>
        /// "Search title, artist, mapper, difficulty..."
        /// </summary>
        public static LocalisableString SearchPlaceholder => new TranslatableString(getKey(@"search_placeholder"), @"Search title, artist, mapper, difficulty...");

        /// <summary>
        /// "Clear"
        /// </summary>
        public static LocalisableString Clear => new TranslatableString(getKey(@"clear"), @"Clear");

        /// <summary>
        /// "max"
        /// </summary>
        public static LocalisableString Max => new TranslatableString(getKey(@"max"), @"max");

        /// <summary>
        /// "min"
        /// </summary>
        public static LocalisableString Min => new TranslatableString(getKey(@"min"), @"min");

        /// <summary>
        /// "Sec"
        /// </summary>
        public static LocalisableString Seconds => new TranslatableString(getKey(@"seconds"), @"Sec");

        /// <summary>
        /// "Presets:"
        /// </summary>
        public static LocalisableString Presets => new TranslatableString(getKey(@"presets"), @"Presets:");

        /// <summary>
        /// "New preset name"
        /// </summary>
        public static LocalisableString NewPresetName => new TranslatableString(getKey(@"new_preset_name"), @"New preset name");

        /// <summary>
        /// "Save"
        /// </summary>
        public static LocalisableString Save => new TranslatableString(getKey(@"save"), @"Save");

        /// <summary>
        /// "Couldn't load presets."
        /// </summary>
        public static LocalisableString LoadPresetsFailed => new TranslatableString(getKey(@"load_presets_failed"), @"Couldn't load presets.");

        /// <summary>
        /// "Sign in to save presets"
        /// </summary>
        public static LocalisableString SignInToSavePresets => new TranslatableString(getKey(@"sign_in_to_save_presets"), @"Sign in to save presets");

        /// <summary>
        /// "Enter a preset name"
        /// </summary>
        public static LocalisableString EnterAPresetName => new TranslatableString(getKey(@"enter_a_preset_name"), @"Enter a preset name");

        /// <summary>
        /// "Saving..."
        /// </summary>
        public static LocalisableString Saving => new TranslatableString(getKey(@"saving"), @"Saving...");

        /// <summary>
        /// "Saved"
        /// </summary>
        public static LocalisableString Saved => new TranslatableString(getKey(@"saved"), @"Saved");

        /// <summary>
        /// "Couldn't save the preset."
        /// </summary>
        public static LocalisableString SavePresetFailed => new TranslatableString(getKey(@"save_preset_failed"), @"Couldn't save the preset.");

        /// <summary>
        /// "Couldn't delete the preset."
        /// </summary>
        public static LocalisableString DeletePresetFailed => new TranslatableString(getKey(@"delete_preset_failed"), @"Couldn't delete the preset.");

        /// <summary>
        /// "Delete preset"
        /// </summary>
        public static LocalisableString DeletePreset => new TranslatableString(getKey(@"delete_preset"), @"Delete preset");

        /// <summary>
        /// "Couldn't load server stats. These are estimated from this device."
        /// </summary>
        public static LocalisableString ServerStatsFailed => new TranslatableString(getKey(@"server_stats_failed"), @"Couldn't load server stats. These are estimated from this device.");

        /// <summary>
        /// "No maps in this collection yet."
        /// </summary>
        public static LocalisableString NoMapsInThisCollectionYet => new TranslatableString(getKey(@"no_maps_in_this_collection_yet"), @"No maps in this collection yet.");

        /// <summary>
        /// "Maps"
        /// </summary>
        public static LocalisableString Maps => new TranslatableString(getKey(@"maps"), @"Maps");

        /// <summary>
        /// "Unique Sets"
        /// </summary>
        public static LocalisableString UniqueSets => new TranslatableString(getKey(@"unique_sets"), @"Unique Sets");

        /// <summary>
        /// "Total Length"
        /// </summary>
        public static LocalisableString TotalLength => new TranslatableString(getKey(@"total_length"), @"Total Length");

        /// <summary>
        /// "Download Size"
        /// </summary>
        public static LocalisableString DownloadSize => new TranslatableString(getKey(@"download_size"), @"Download Size");

        /// <summary>
        /// "Difficulty Distribution (min {0:0.00}★ · med {1:0.00}★ · max {2:0.00}★)"
        /// </summary>
        public static LocalisableString DifficultyDistribution(double min, double median, double max) => new TranslatableString(getKey(@"difficulty_distribution"), @"Difficulty Distribution (min {0:0.00}★ · med {1:0.00}★ · max {2:0.00}★)", min, median, max);

        /// <summary>
        /// "BPM Distribution (min {0:0} · med {1:0} · max {2:0})"
        /// </summary>
        public static LocalisableString BpmDistribution(double min, double median, double max) => new TranslatableString(getKey(@"bpm_distribution"), @"BPM Distribution (min {0:0} · med {1:0} · max {2:0})", min, median, max);

        /// <summary>
        /// "Couldn't evaluate this dynamic collection."
        /// </summary>
        public static LocalisableString EvaluationFailed => new TranslatableString(getKey(@"evaluation_failed"), @"Couldn't evaluate this dynamic collection.");

        /// <summary>
        /// "Edit rules"
        /// </summary>
        public static LocalisableString EditRules => new TranslatableString(getKey(@"edit_rules"), @"Edit rules");

        /// <summary>
        /// "Refresh"
        /// </summary>
        public static LocalisableString Refresh => new TranslatableString(getKey(@"refresh"), @"Refresh");

        /// <summary>
        /// "Freeze"
        /// </summary>
        public static LocalisableString Freeze => new TranslatableString(getKey(@"freeze"), @"Freeze");

        /// <summary>
        /// "Create a regular online collection from the evaluated maps."
        /// </summary>
        public static LocalisableString FreezeHint => new TranslatableString(getKey(@"freeze_hint"), @"Create a regular online collection from the evaluated maps.");

        /// <summary>
        /// "Refreshing…"
        /// </summary>
        public static LocalisableString Refreshing => new TranslatableString(getKey(@"refreshing"), @"Refreshing…");

        /// <summary>
        /// "Freezing…"
        /// </summary>
        public static LocalisableString Freezing => new TranslatableString(getKey(@"freezing"), @"Freezing…");

        /// <summary>
        /// "Couldn't freeze to static collection."
        /// </summary>
        public static LocalisableString FreezeFailed => new TranslatableString(getKey(@"freeze_failed"), @"Couldn't freeze to static collection.");

        /// <summary>
        /// "No maps match the current filters."
        /// </summary>
        public static LocalisableString NoMatches => new TranslatableString(getKey(@"no_matches"), @"No maps match the current filters.");

        /// <summary>
        /// "Couldn't update subscription. Try again."
        /// </summary>
        public static LocalisableString UpdateSubscriptionFailed => new TranslatableString(getKey(@"update_subscription_failed"), @"Couldn't update subscription. Try again.");

        /// <summary>
        /// "Updates"
        /// </summary>
        public static LocalisableString Updates => new TranslatableString(getKey(@"updates"), @"Updates");

        /// <summary>
        /// "Subscribe"
        /// </summary>
        public static LocalisableString Subscribe => new TranslatableString(getKey(@"subscribe"), @"Subscribe");

        /// <summary>
        /// "Subscribed"
        /// </summary>
        public static LocalisableString Subscribed => new TranslatableString(getKey(@"subscribed"), @"Subscribed");

        /// <summary>
        /// "Up next:"
        /// </summary>
        public static LocalisableString UpNext => new TranslatableString(getKey(@"up_next"), @"Up next:");

        /// <summary>
        /// "Download"
        /// </summary>
        public static LocalisableString Download => new TranslatableString(getKey(@"download"), @"Download");

        /// <summary>
        /// "Continue"
        /// </summary>
        public static LocalisableString Continue => new TranslatableString(getKey(@"continue"), @"Continue");

        /// <summary>
        /// "Save / sync"
        /// </summary>
        public static LocalisableString SaveSync => new TranslatableString(getKey(@"save_sync"), @"Save / sync");

        /// <summary>
        /// "No maps match these rules."
        /// </summary>
        public static LocalisableString NoRuleMatches => new TranslatableString(getKey(@"no_rule_matches"), @"No maps match these rules.");

        /// <summary>
        /// "Leaderboard"
        /// </summary>
        public static LocalisableString Leaderboard => new TranslatableString(getKey(@"leaderboard"), @"Leaderboard");

        /// <summary>
        /// "Smart Picks"
        /// </summary>
        public static LocalisableString SmartPicks => new TranslatableString(getKey(@"smart_picks"), @"Smart Picks");

        /// <summary>
        /// "Stats"
        /// </summary>
        public static LocalisableString Stats => new TranslatableString(getKey(@"stats"), @"Stats");

        /// <summary>
        /// "Updates (+{0:N0})"
        /// </summary>
        public static LocalisableString UpdatesCount(int count) => new TranslatableString(getKey(@"updates_count"), @"Updates (+{0:N0})", count);

        /// <summary>
        /// "Next unfinished map"
        /// </summary>
        public static LocalisableString NextUnfinishedMap => new TranslatableString(getKey(@"next_unfinished_map"), @"Next unfinished map");

        /// <summary>
        /// "Up next in collection"
        /// </summary>
        public static LocalisableString UpNextInCollection => new TranslatableString(getKey(@"up_next_in_collection"), @"Up next in collection");

        /// <summary>
        /// "Install to start playing"
        /// </summary>
        public static LocalisableString InstallToStartPlaying => new TranslatableString(getKey(@"install_to_start_playing"), @"Install to start playing");

        /// <summary>
        /// "Near FC"
        /// </summary>
        public static LocalisableString NearFc => new TranslatableString(getKey(@"near_fc"), @"Near FC");

        /// <summary>
        /// "High-value unplayed"
        /// </summary>
        public static LocalisableString HighValueUnplayed => new TranslatableString(getKey(@"high_value_unplayed"), @"High-value unplayed");

        /// <summary>
        /// "Easy improvement"
        /// </summary>
        public static LocalisableString EasyImprovement => new TranslatableString(getKey(@"easy_improvement"), @"Easy improvement");

        /// <summary>
        /// "Smart pick"
        /// </summary>
        public static LocalisableString SmartPick => new TranslatableString(getKey(@"smart_pick"), @"Smart pick");

        /// <summary>
        /// "Unknown"
        /// </summary>
        public static LocalisableString Unknown => new TranslatableString(getKey(@"unknown"), @"Unknown");

        /// <summary>
        /// "{0} score"
        /// </summary>
        public static LocalisableString RankedScore(string score) => new TranslatableString(getKey(@"ranked_score"), @"{0} score", score);

        /// <summary>
        /// "{0}/{1} passed · {2} FC · {3} SS"
        /// </summary>
        public static LocalisableString Progress(int passed, int total, int combos, int perfect) => new TranslatableString(getKey(@"progress"), @"{0}/{1} passed · {2} FC · {3} SS", passed, total, combos, perfect);

        /// <summary>
        /// "{0} beatmap (rule limit reached)|{0} beatmaps (rule limit reached)"
        /// </summary>
        public static LocalisableString RuleLimitReached(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"rule_limit_reached"), @"{0} beatmap (rule limit reached)|{0} beatmaps (rule limit reached)", count), count, '|');

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
