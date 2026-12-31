// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class ScosuCollectionsStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuCollections";

        /// <summary>
        /// "Online collections"
        /// </summary>
        public static LocalisableString Title => new TranslatableString(getKey(@"title"), @"Online collections");

        /// <summary>
        /// "Shareable beatmap collections hosted on scosu"
        /// </summary>
        public static LocalisableString Subtitle => new TranslatableString(getKey(@"subtitle"), @"Shareable beatmap collections hosted on scosu");

        /// <summary>
        /// "Online collections"
        /// </summary>
        public static LocalisableString FooterButton => new TranslatableString(getKey(@"footer_button"), @"Online collections");

        /// <summary>
        /// "Online collections"
        /// </summary>
        public static LocalisableString MenuViewForDifficulty => new TranslatableString(getKey(@"menu_view_for_difficulty"), @"Online collections");

        /// <summary>
        /// "Add to online collection..."
        /// </summary>
        public static LocalisableString MenuAddToCollection => new TranslatableString(getKey(@"menu_add_to_collection"), @"Add to online collection...");

        /// <summary>
        /// "Browse"
        /// </summary>
        public static LocalisableString TabBrowse => new TranslatableString(getKey(@"tab_browse"), @"Browse");

        /// <summary>
        /// "Mine"
        /// </summary>
        public static LocalisableString TabMine => new TranslatableString(getKey(@"tab_mine"), @"Mine");

        /// <summary>
        /// "Favourites"
        /// </summary>
        public static LocalisableString TabFavourites => new TranslatableString(getKey(@"tab_favourites"), @"Favourites");

        /// <summary>
        /// "Subscribed"
        /// </summary>
        public static LocalisableString TabSubscribed => new TranslatableString(getKey(@"tab_subscribed"), @"Subscribed");

        /// <summary>
        /// "Dynamic"
        /// </summary>
        public static LocalisableString TabDynamic => new TranslatableString(getKey(@"tab_dynamic"), @"Dynamic");

        /// <summary>
        /// "This map"
        /// </summary>
        public static LocalisableString TabThisDifficulty => new TranslatableString(getKey(@"tab_this_difficulty"), @"This map");

        /// <summary>
        /// "Library"
        /// </summary>
        public static LocalisableString Library => new TranslatableString(getKey(@"library"), @"Library");

        /// <summary>
        /// "New dynamic"
        /// </summary>
        public static LocalisableString NewDynamic => new TranslatableString(getKey(@"new_dynamic"), @"New dynamic");

        /// <summary>
        /// "Sign in to view your subscribed collections."
        /// </summary>
        public static LocalisableString LoggedOutSubscribed => new TranslatableString(getKey(@"logged_out_subscribed"), @"Sign in to view your subscribed collections.");

        /// <summary>
        /// "Sign in to create and view your dynamic collections."
        /// </summary>
        public static LocalisableString LoggedOutDynamic => new TranslatableString(getKey(@"logged_out_dynamic"), @"Sign in to create and view your dynamic collections.");

        /// <summary>
        /// "You haven't subscribed to any collections yet."
        /// </summary>
        public static LocalisableString EmptySubscribed => new TranslatableString(getKey(@"empty_subscribed"), @"You haven't subscribed to any collections yet.");

        /// <summary>
        /// "No saved dynamic collections yet. Create one to auto-update with your scores!"
        /// </summary>
        public static LocalisableString EmptyDynamic => new TranslatableString(getKey(@"empty_dynamic"), @"No saved dynamic collections yet. Create one to auto-update with your scores!");

        /// <summary>
        /// "Updated"
        /// </summary>
        public static LocalisableString SortUpdated => new TranslatableString(getKey(@"sort_updated"), @"Updated");

        /// <summary>
        /// "Popular"
        /// </summary>
        public static LocalisableString SortPopular => new TranslatableString(getKey(@"sort_popular"), @"Popular");

        /// <summary>
        /// "Difficulty"
        /// </summary>
        public static LocalisableString SortDifficulty => new TranslatableString(getKey(@"sort_difficulty"), @"Difficulty");

        /// <summary>
        /// "All modes"
        /// </summary>
        public static LocalisableString FilterAllRulesets => new TranslatableString(getKey(@"filter_all_rulesets"), @"All modes");

        /// <summary>
        /// "Clear"
        /// </summary>
        public static LocalisableString ClearFilters => new TranslatableString(getKey(@"clear_filters"), @"Clear");

        /// <summary>
        /// "Favourite"
        /// </summary>
        public static LocalisableString Favourite => new TranslatableString(getKey(@"favourite"), @"Favourite");

        /// <summary>
        /// "Unfavourite"
        /// </summary>
        public static LocalisableString Unfavourite => new TranslatableString(getKey(@"unfavourite"), @"Unfavourite");

        /// <summary>
        /// "View profile"
        /// </summary>
        public static LocalisableString ViewProfile => new TranslatableString(getKey(@"view_profile"), @"View profile");

        /// <summary>
        /// "Search public collections..."
        /// </summary>
        public static LocalisableString SearchPlaceholder => new TranslatableString(getKey(@"search_placeholder"), @"Search public collections...");

        /// <summary>
        /// "Search installed beatmaps by title, artist, difficulty or mapper..."
        /// </summary>
        public static LocalisableString SearchBeatmapsPlaceholder => new TranslatableString(getKey(@"search_beatmaps_placeholder"), @"Search installed beatmaps by title, artist, difficulty or mapper...");

        /// <summary>
        /// "New collection"
        /// </summary>
        public static LocalisableString CreateNew => new TranslatableString(getKey(@"create_new"), @"New collection");

        /// <summary>
        /// "Add current difficulty"
        /// </summary>
        public static LocalisableString AddCurrentDifficulty => new TranslatableString(getKey(@"add_current_difficulty"), @"Add current difficulty");

        /// <summary>
        /// "Add beatmaps"
        /// </summary>
        public static LocalisableString AddBeatmap => new TranslatableString(getKey(@"add_beatmap"), @"Add beatmaps");

        /// <summary>
        /// "Add"
        /// </summary>
        public static LocalisableString Add => new TranslatableString(getKey(@"add"), @"Add");

        /// <summary>
        /// "Added"
        /// </summary>
        public static LocalisableString Added => new TranslatableString(getKey(@"added"), @"Added");

        /// <summary>
        /// "Remove"
        /// </summary>
        public static LocalisableString Remove => new TranslatableString(getKey(@"remove"), @"Remove");

        /// <summary>
        /// "Edit"
        /// </summary>
        public static LocalisableString Edit => new TranslatableString(getKey(@"edit"), @"Edit");

        /// <summary>
        /// "Delete"
        /// </summary>
        public static LocalisableString Delete => new TranslatableString(getKey(@"delete"), @"Delete");

        /// <summary>
        /// "Copy link"
        /// </summary>
        public static LocalisableString CopyShareLink => new TranslatableString(getKey(@"copy_share_link"), @"Copy link");

        /// <summary>
        /// "Copied!"
        /// </summary>
        public static LocalisableString LinkCopied => new TranslatableString(getKey(@"link_copied"), @"Copied!");

        /// <summary>
        /// "Back"
        /// </summary>
        public static LocalisableString Back => new TranslatableString(getKey(@"back"), @"Back");

        /// <summary>
        /// "Done"
        /// </summary>
        public static LocalisableString Done => new TranslatableString(getKey(@"done"), @"Done");

        /// <summary>
        /// "Cancel"
        /// </summary>
        public static LocalisableString Cancel => new TranslatableString(getKey(@"cancel"), @"Cancel");

        /// <summary>
        /// "Save"
        /// </summary>
        public static LocalisableString Save => new TranslatableString(getKey(@"save"), @"Save");

        /// <summary>
        /// "Create"
        /// </summary>
        public static LocalisableString Create => new TranslatableString(getKey(@"create"), @"Create");

        /// <summary>
        /// "Retry"
        /// </summary>
        public static LocalisableString Retry => new TranslatableString(getKey(@"retry"), @"Retry");

        /// <summary>
        /// "Sign in"
        /// </summary>
        public static LocalisableString SignIn => new TranslatableString(getKey(@"sign_in"), @"Sign in");

        /// <summary>
        /// "Load more"
        /// </summary>
        public static LocalisableString LoadMore => new TranslatableString(getKey(@"load_more"), @"Load more");

        /// <summary>
        /// "Loading..."
        /// </summary>
        public static LocalisableString LoadingMore => new TranslatableString(getKey(@"loading_more"), @"Loading...");

        /// <summary>
        /// "Open"
        /// </summary>
        public static LocalisableString Open => new TranslatableString(getKey(@"open"), @"Open");

        /// <summary>
        /// "Download"
        /// </summary>
        public static LocalisableString Download => new TranslatableString(getKey(@"download"), @"Download");

        /// <summary>
        /// "Installed"
        /// </summary>
        public static LocalisableString Installed => new TranslatableString(getKey(@"installed"), @"Installed");

        /// <summary>
        /// "Not installed"
        /// </summary>
        public static LocalisableString NotInstalled => new TranslatableString(getKey(@"not_installed"), @"Not installed");

        /// <summary>
        /// "Public"
        /// </summary>
        public static LocalisableString Public => new TranslatableString(getKey(@"public"), @"Public");

        /// <summary>
        /// "Private"
        /// </summary>
        public static LocalisableString Private => new TranslatableString(getKey(@"private"), @"Private");

        /// <summary>
        /// "Full"
        /// </summary>
        public static LocalisableString Full => new TranslatableString(getKey(@"full"), @"Full");

        /// <summary>
        /// "Loading collections..."
        /// </summary>
        public static LocalisableString Loading => new TranslatableString(getKey(@"loading"), @"Loading collections...");

        /// <summary>
        /// "Loading collection..."
        /// </summary>
        public static LocalisableString LoadingDetail => new TranslatableString(getKey(@"loading_detail"), @"Loading collection...");

        /// <summary>
        /// "No public online collections yet."
        /// </summary>
        public static LocalisableString EmptyBrowse => new TranslatableString(getKey(@"empty_browse"), @"No public online collections yet.");

        /// <summary>
        /// "No public collections match the current filters."
        /// </summary>
        public static LocalisableString EmptyBrowseFiltered => new TranslatableString(getKey(@"empty_browse_filtered"), @"No public collections match the current filters.");

        /// <summary>
        /// "You haven't created any online collections yet."
        /// </summary>
        public static LocalisableString EmptyMine => new TranslatableString(getKey(@"empty_mine"), @"You haven't created any online collections yet.");

        /// <summary>
        /// "You haven't favourited any online collections yet."
        /// </summary>
        public static LocalisableString EmptyFavourites => new TranslatableString(getKey(@"empty_favourites"), @"You haven't favourited any online collections yet.");

        /// <summary>
        /// "No collections match the current filters."
        /// </summary>
        public static LocalisableString EmptyFiltered => new TranslatableString(getKey(@"empty_filtered"), @"No collections match the current filters.");

        /// <summary>
        /// "No online collections contain this difficulty yet."
        /// </summary>
        public static LocalisableString EmptyDifficulty => new TranslatableString(getKey(@"empty_difficulty"), @"No online collections contain this difficulty yet.");

        /// <summary>
        /// "This collection has no beatmaps yet."
        /// </summary>
        public static LocalisableString EmptyCollectionBeatmaps => new TranslatableString(getKey(@"empty_collection_beatmaps"), @"This collection has no beatmaps yet.");

        /// <summary>
        /// "Sign in to browse online collections."
        /// </summary>
        public static LocalisableString LoggedOutBrowse => new TranslatableString(getKey(@"logged_out_browse"), @"Sign in to browse online collections.");

        /// <summary>
        /// "Sign in to view and manage your online collections."
        /// </summary>
        public static LocalisableString LoggedOutMine => new TranslatableString(getKey(@"logged_out_mine"), @"Sign in to view and manage your online collections.");

        /// <summary>
        /// "Sign in to view your favourited online collections."
        /// </summary>
        public static LocalisableString LoggedOutFavourites => new TranslatableString(getKey(@"logged_out_favourites"), @"Sign in to view your favourited online collections.");

        /// <summary>
        /// "Sign in to view online collections for this difficulty."
        /// </summary>
        public static LocalisableString LoggedOutDifficulty => new TranslatableString(getKey(@"logged_out_difficulty"), @"Sign in to view online collections for this difficulty.");

        /// <summary>
        /// "Select a beatmap in song select to see online collections containing it."
        /// </summary>
        public static LocalisableString NoDifficultySelected => new TranslatableString(getKey(@"no_difficulty_selected"), @"Select a beatmap in song select to see online collections containing it.");

        /// <summary>
        /// "This difficulty does not have an online ID, so it cannot be in online collections."
        /// </summary>
        public static LocalisableString LocalOnlyDifficulty => new TranslatableString(getKey(@"local_only_difficulty"), @"This difficulty does not have an online ID, so it cannot be in online collections.");

        /// <summary>
        /// "Could not load online collections."
        /// </summary>
        public static LocalisableString LoadFailed => new TranslatableString(getKey(@"load_failed"), @"Could not load online collections.");

        /// <summary>
        /// "Could not load this collection."
        /// </summary>
        public static LocalisableString DetailLoadFailed => new TranslatableString(getKey(@"detail_load_failed"), @"Could not load this collection.");

        /// <summary>
        /// "Request failed. Please try again."
        /// </summary>
        public static LocalisableString ActionFailed => new TranslatableString(getKey(@"action_failed"), @"Request failed. Please try again.");

        /// <summary>
        /// "osu! beatmap lookup is temporarily unavailable. Please wait a moment and try again."
        /// </summary>
        public static LocalisableString ActionUpstreamUnavailable => new TranslatableString(getKey(@"action_upstream_unavailable"), @"osu! beatmap lookup is temporarily unavailable. Please wait a moment and try again.");

        /// <summary>
        /// "Too many requests right now. Please wait a moment and try again."
        /// </summary>
        public static LocalisableString ActionRateLimited => new TranslatableString(getKey(@"action_rate_limited"), @"Too many requests right now. Please wait a moment and try again.");

        /// <summary>
        /// "This beatmap couldn't be found online, so it cannot be added."
        /// </summary>
        public static LocalisableString ActionBeatmapNotFound => new TranslatableString(getKey(@"action_beatmap_not_found"), @"This beatmap couldn't be found online, so it cannot be added.");

        /// <summary>
        /// "This collection is no longer available."
        /// </summary>
        public static LocalisableString ActionCollectionNotFound => new TranslatableString(getKey(@"action_collection_not_found"), @"This collection is no longer available.");

        /// <summary>
        /// "You don't have permission to modify this collection."
        /// </summary>
        public static LocalisableString ActionForbidden => new TranslatableString(getKey(@"action_forbidden"), @"You don't have permission to modify this collection.");

        /// <summary>
        /// "Sign in again to modify your online collections."
        /// </summary>
        public static LocalisableString ActionUnauthorized => new TranslatableString(getKey(@"action_unauthorized"), @"Sign in again to modify your online collections.");

        /// <summary>
        /// "This collection changed elsewhere. Reload and try again."
        /// </summary>
        public static LocalisableString ActionConflict => new TranslatableString(getKey(@"action_conflict"), @"This collection changed elsewhere. Reload and try again.");

        /// <summary>
        /// "The server encountered an error. Please try again later."
        /// </summary>
        public static LocalisableString ActionServerError => new TranslatableString(getKey(@"action_server_error"), @"The server encountered an error. Please try again later.");

        /// <summary>
        /// "Could not reach the server. Check your connection and try again."
        /// </summary>
        public static LocalisableString ActionNetworkError => new TranslatableString(getKey(@"action_network_error"), @"Could not reach the server. Check your connection and try again.");

        /// <summary>
        /// "Create online collection"
        /// </summary>
        public static LocalisableString CreateTitle => new TranslatableString(getKey(@"create_title"), @"Create online collection");

        /// <summary>
        /// "Tags"
        /// </summary>
        public static LocalisableString TagsLabel => new TranslatableString(getKey(@"tags_label"), @"Tags");

        /// <summary>
        /// "Picked automatically from the maps (top 5)."
        /// </summary>
        public static LocalisableString TagsHint => new TranslatableString(getKey(@"tags_hint"), @"Picked automatically from the maps (top 5).");

        /// <summary>
        /// "Tags are picked automatically from the maps (top 5). They appear once maps are added."
        /// </summary>
        public static LocalisableString TagsPendingHint => new TranslatableString(getKey(@"tags_pending_hint"), @"Tags are picked automatically from the maps (top 5). They appear once maps are added.");

        /// <summary>
        /// "Appearance"
        /// </summary>
        public static LocalisableString AppearanceLabel => new TranslatableString(getKey(@"appearance_label"), @"Appearance");

        /// <summary>
        /// "Accent colour"
        /// </summary>
        public static LocalisableString AccentLabel => new TranslatableString(getKey(@"accent_label"), @"Accent colour");

        /// <summary>
        /// "Edit online collection"
        /// </summary>
        public static LocalisableString EditTitle => new TranslatableString(getKey(@"edit_title"), @"Edit online collection");

        /// <summary>
        /// "Name"
        /// </summary>
        public static LocalisableString NameLabel => new TranslatableString(getKey(@"name_label"), @"Name");

        /// <summary>
        /// "e.g. Tech maps, Stream practice..."
        /// </summary>
        public static LocalisableString NamePlaceholder => new TranslatableString(getKey(@"name_placeholder"), @"e.g. Tech maps, Stream practice...");

        /// <summary>
        /// "Description (optional)"
        /// </summary>
        public static LocalisableString DescriptionLabel => new TranslatableString(getKey(@"description_label"), @"Description (optional)");

        /// <summary>
        /// "What is this collection about?"
        /// </summary>
        public static LocalisableString DescriptionPlaceholder => new TranslatableString(getKey(@"description_placeholder"), @"What is this collection about?");

        /// <summary>
        /// "Make collection public"
        /// </summary>
        public static LocalisableString MakePublicLabel => new TranslatableString(getKey(@"make_public_label"), @"Make collection public");

        /// <summary>
        /// "Private by default. Public collections can be searched by anyone and shared by link."
        /// </summary>
        public static LocalisableString VisibilityHint => new TranslatableString(getKey(@"visibility_hint"), @"Private by default. Public collections can be searched by anyone and shared by link.");

        /// <summary>
        /// "Add to online collection"
        /// </summary>
        public static LocalisableString QuickAddTitle => new TranslatableString(getKey(@"quick_add_title"), @"Add to online collection");

        /// <summary>
        /// "Create new collection with this difficulty"
        /// </summary>
        public static LocalisableString QuickAddCreateNew => new TranslatableString(getKey(@"quick_add_create_new"), @"Create new collection with this difficulty");

        /// <summary>
        /// "You don't have any online collections yet. Create one above to add this difficulty."
        /// </summary>
        public static LocalisableString QuickAddEmpty => new TranslatableString(getKey(@"quick_add_empty"), @"You don't have any online collections yet. Create one above to add this difficulty.");

        /// <summary>
        /// "No installed online beatmaps match your search."
        /// </summary>
        public static LocalisableString PickerEmpty => new TranslatableString(getKey(@"picker_empty"), @"No installed online beatmaps match your search.");

        /// <summary>
        /// "This permanently deletes the online collection for everyone. Your local beatmaps will not be affected."
        /// </summary>
        public static LocalisableString DeleteBody => new TranslatableString(getKey(@"delete_body"), @"This permanently deletes the online collection for everyone. Your local beatmaps will not be affected.");

        /// <summary>
        /// "Delete collection"
        /// </summary>
        public static LocalisableString DeleteConfirm => new TranslatableString(getKey(@"delete_confirm"), @"Delete collection");

        /// <summary>
        /// "Showing the first {0:N0} of {1:N0} match. Search to narrow them down.|Showing the first {0:N0} of {1:N0} matches. Search to narrow them down."
        /// </summary>
        public static LocalisableString PickerTruncated(int shown, int total) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"picker_truncated"), @"Showing the first {0:N0} of {1:N0} match. Search to narrow them down.|Showing the first {0:N0} of {1:N0} matches. Search to narrow them down.", shown, total), total, '|');

        /// <summary>
        /// "{0} beatmap|{0} beatmaps"
        /// </summary>
        public static LocalisableString BeatmapCount(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"beatmap_count"), @"{0} beatmap|{0} beatmaps", count), count, '|');

        /// <summary>
        /// "{0}/{1} installed"
        /// </summary>
        public static LocalisableString BeatmapInstalledProgress(int installed, int total) => new TranslatableString(getKey(@"beatmap_installed_progress"), @"{0}/{1} installed", installed, total);

        /// <summary>
        /// "{0} / {1} beatmaps"
        /// </summary>
        public static LocalisableString BeatmapCountOfMax(int count, int max) => new TranslatableString(getKey(@"beatmap_count_of_max"), @"{0} / {1} beatmaps", count, max);

        /// <summary>
        /// "Selected: {0}"
        /// </summary>
        public static LocalisableString CurrentDifficultyContext(string description) => new TranslatableString(getKey(@"current_difficulty_context"), @"Selected: {0}", description);

        /// <summary>
        /// "No public collections matching "{0}"."
        /// </summary>
        public static LocalisableString EmptyBrowseSearch(string query) => new TranslatableString(getKey(@"empty_browse_search"), @"No public collections matching ""{0}"".", query);

        /// <summary>
        /// "Include selected difficulty: {0}"
        /// </summary>
        public static LocalisableString IncludeCurrentDifficulty(string description) => new TranslatableString(getKey(@"include_current_difficulty"), @"Include selected difficulty: {0}", description);

        /// <summary>
        /// "Add beatmaps to {0}"
        /// </summary>
        public static LocalisableString PickerTitle(string collectionName) => new TranslatableString(getKey(@"picker_title"), @"Add beatmaps to {0}", collectionName);

        /// <summary>
        /// "Delete "{0}"?"
        /// </summary>
        public static LocalisableString DeleteHeader(string name) => new TranslatableString(getKey(@"delete_header"), @"Delete ""{0}""?", name);

        /// <summary>
        /// "This collection has reached the limit of {0} beatmaps."
        /// </summary>
        public static LocalisableString CollectionFullHint(int max) => new TranslatableString(getKey(@"collection_full_hint"), @"This collection has reached the limit of {0} beatmaps.", max);

        /// <summary>
        /// "Name must be 1–{0} characters."
        /// </summary>
        public static LocalisableString NameRequiredError(int max) => new TranslatableString(getKey(@"name_required_error"), @"Name must be 1–{0} characters.", max);

        /// <summary>
        /// "Description must be at most {0} characters."
        /// </summary>
        public static LocalisableString DescriptionTooLongError(int max) => new TranslatableString(getKey(@"description_too_long_error"), @"Description must be at most {0} characters.", max);

        /// <summary>
        /// "No mods"
        /// </summary>
        public static LocalisableString NoMods => new TranslatableString(getKey(@"no_mods"), @"No mods");

        /// <summary>
        /// "Any"
        /// </summary>
        public static LocalisableString Any => new TranslatableString(getKey(@"any"), @"Any");

        /// <summary>
        /// "Any mods"
        /// </summary>
        public static LocalisableString AnyMods => new TranslatableString(getKey(@"any_mods"), @"Any mods");

        /// <summary>
        /// "No mods to pick for this ruleset."
        /// </summary>
        public static LocalisableString NoModsAvailable => new TranslatableString(getKey(@"no_mods_available"), @"No mods to pick for this ruleset.");

        /// <summary>
        /// "Only scores set without mods (Classic aside)."
        /// </summary>
        public static LocalisableString NoModsHint => new TranslatableString(getKey(@"no_mods_hint"), @"Only scores set without mods (Classic aside).");

        /// <summary>
        /// "Scores with any mods count. Click mods to build an exact combination."
        /// </summary>
        public static LocalisableString AnyModsHint => new TranslatableString(getKey(@"any_mods_hint"), @"Scores with any mods count. Click mods to build an exact combination.");

        /// <summary>
        /// "DIFFICULTY REDUCTION"
        /// </summary>
        public static LocalisableString DifficultyReduction => new TranslatableString(getKey(@"difficulty_reduction"), @"DIFFICULTY REDUCTION");

        /// <summary>
        /// "DIFFICULTY INCREASE"
        /// </summary>
        public static LocalisableString DifficultyIncrease => new TranslatableString(getKey(@"difficulty_increase"), @"DIFFICULTY INCREASE");

        /// <summary>
        /// "CONVERSION"
        /// </summary>
        public static LocalisableString Conversion => new TranslatableString(getKey(@"conversion"), @"CONVERSION");

        /// <summary>
        /// "Mods: {0}"
        /// </summary>
        public static LocalisableString SelectedMods(LocalisableString mods) => new TranslatableString(getKey(@"selected_mods"), @"Mods: {0}", mods);

        /// <summary>
        /// "Only scores set with exactly {0}, nothing more or less (Classic aside). Click mods to add or remove them."
        /// </summary>
        public static LocalisableString ExactModsHint(string mods) => new TranslatableString(getKey(@"exact_mods_hint"), @"Only scores set with exactly {0}, nothing more or less (Classic aside). Click mods to add or remove them.", mods);

        /// <summary>
        /// "UNRANKED"
        /// </summary>
        public static LocalisableString Unranked => new TranslatableString(getKey(@"unranked"), @"UNRANKED");

        /// <summary>
        /// "Edit rules"
        /// </summary>
        public static LocalisableString EditRules => new TranslatableString(getKey(@"edit_rules"), @"Edit rules");

        /// <summary>
        /// "Open to see matches"
        /// </summary>
        public static LocalisableString OpenToSeeMatches => new TranslatableString(getKey(@"open_to_see_matches"), @"Open to see matches");

        /// <summary>
        /// "Auto-updating"
        /// </summary>
        public static LocalisableString AutoUpdating => new TranslatableString(getKey(@"auto_updating"), @"Auto-updating");

        /// <summary>
        /// "+{0} new"
        /// </summary>
        public static LocalisableString NewUpdates(int count) => new TranslatableString(getKey(@"new_updates"), @"+{0} new", count);

        /// <summary>
        /// "Close"
        /// </summary>
        public static LocalisableString Close => new TranslatableString(getKey(@"close"), @"Close");

        /// <summary>
        /// "All"
        /// </summary>
        public static LocalisableString All => new TranslatableString(getKey(@"all"), @"All");

        /// <summary>
        /// "+tag (cat:val)"
        /// </summary>
        public static LocalisableString TagPlaceholder => new TranslatableString(getKey(@"tag_placeholder"), @"+tag (cat:val)");

        /// <summary>
        /// "Sort: "
        /// </summary>
        public static LocalisableString SortPrefix => new TranslatableString(getKey(@"sort_prefix"), @"Sort: ");

        /// <summary>
        /// "Rules: "
        /// </summary>
        public static LocalisableString RulesPrefix => new TranslatableString(getKey(@"rules_prefix"), @"Rules: ");

        /// <summary>
        /// "Not a tag. Try a word, or category:word (genre, skill, style, purpose, mood, other)."
        /// </summary>
        public static LocalisableString InvalidTag => new TranslatableString(getKey(@"invalid_tag"), @"Not a tag. Try a word, or category:word (genre, skill, style, purpose, mood, other).");

        /// <summary>
        /// "Search by name or rule (6★, FC, mania...)"
        /// </summary>
        public static LocalisableString DynamicSearch => new TranslatableString(getKey(@"dynamic_search"), @"Search by name or rule (6★, FC, mania...)");

        /// <summary>
        /// "Search my collections..."
        /// </summary>
        public static LocalisableString SearchMine => new TranslatableString(getKey(@"search_mine"), @"Search my collections...");

        /// <summary>
        /// "Couldn't load more. Retry"
        /// </summary>
        public static LocalisableString RetryLoadMore => new TranslatableString(getKey(@"retry_load_more"), @"Couldn't load more. Retry");

        /// <summary>
        /// "Too many requests. Retry shortly"
        /// </summary>
        public static LocalisableString RetryShortly => new TranslatableString(getKey(@"retry_shortly"), @"Too many requests. Retry shortly");

        /// <summary>
        /// "New dynamic collection"
        /// </summary>
        public static LocalisableString NewDynamicCollection => new TranslatableString(getKey(@"new_dynamic_collection"), @"New dynamic collection");

        /// <summary>
        /// "Clear filters"
        /// </summary>
        public static LocalisableString ClearDynamicFilters => new TranslatableString(getKey(@"clear_dynamic_filters"), @"Clear filters");

        /// <summary>
        /// "No dynamic collections match these filters."
        /// </summary>
        public static LocalisableString NoDynamicMatches => new TranslatableString(getKey(@"no_dynamic_matches"), @"No dynamic collections match these filters.");

        /// <summary>
        /// "Couldn't delete the collection. Try again."
        /// </summary>
        public static LocalisableString DeleteFailed => new TranslatableString(getKey(@"delete_failed"), @"Couldn't delete the collection. Try again.");

        /// <summary>
        /// "{0} of {1} shown"
        /// </summary>
        public static LocalisableString Shown(int shown, int total) => new TranslatableString(getKey(@"shown"), @"{0} of {1} shown", shown, total);

        /// <summary>
        /// "{0} / {1} saved"
        /// </summary>
        public static LocalisableString SavedCount(int count, int max) => new TranslatableString(getKey(@"saved_count"), @"{0} / {1} saved", count, max);

        /// <summary>
        /// "{0:N0} unseen change in collections you subscribe to|{0:N0} unseen changes in collections you subscribe to"
        /// </summary>
        public static LocalisableString UnseenChanges(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"unseen_changes"), @"{0:N0} unseen change in collections you subscribe to|{0:N0} unseen changes in collections you subscribe to", count), count, '|');

        /// <summary>
        /// "None"
        /// </summary>
        public static LocalisableString None => new TranslatableString(getKey(@"none"), @"None");

        /// <summary>
        /// "Violet"
        /// </summary>
        public static LocalisableString Violet => new TranslatableString(getKey(@"violet"), @"Violet");

        /// <summary>
        /// "Mint"
        /// </summary>
        public static LocalisableString Mint => new TranslatableString(getKey(@"mint"), @"Mint");

        /// <summary>
        /// "Rose"
        /// </summary>
        public static LocalisableString Rose => new TranslatableString(getKey(@"rose"), @"Rose");

        /// <summary>
        /// "Gold"
        /// </summary>
        public static LocalisableString Gold => new TranslatableString(getKey(@"gold"), @"Gold");

        /// <summary>
        /// "Cyan"
        /// </summary>
        public static LocalisableString Cyan => new TranslatableString(getKey(@"cyan"), @"Cyan");

        /// <summary>
        /// "Red"
        /// </summary>
        public static LocalisableString Red => new TranslatableString(getKey(@"red"), @"Red");

        /// <summary>
        /// "Lime"
        /// </summary>
        public static LocalisableString Lime => new TranslatableString(getKey(@"lime"), @"Lime");

        /// <summary>
        /// "Orange"
        /// </summary>
        public static LocalisableString Orange => new TranslatableString(getKey(@"orange"), @"Orange");

        /// <summary>
        /// "Blue"
        /// </summary>
        public static LocalisableString Blue => new TranslatableString(getKey(@"blue"), @"Blue");

        /// <summary>
        /// "Auto cover"
        /// </summary>
        public static LocalisableString AutoCover => new TranslatableString(getKey(@"auto_cover"), @"Auto cover");

        /// <summary>
        /// "Custom ({0})"
        /// </summary>
        public static LocalisableString CustomColour(string hex) => new TranslatableString(getKey(@"custom_colour"), @"Custom ({0})", hex);

        /// <summary>
        /// "Collection play"
        /// </summary>
        public static LocalisableString CollectionPlay => new TranslatableString(getKey(@"collection_play"), @"Collection play");

        /// <summary>
        /// "Skip results between maps"
        /// </summary>
        public static LocalisableString SkipResultsBetweenMaps => new TranslatableString(getKey(@"skip_results_between_maps"), @"Skip results between maps");

        /// <summary>
        /// "After passing a map in a collection, go straight to the next one. Scores are still saved and submitted, and the collection's total results are shown at the end."
        /// </summary>
        public static LocalisableString SkipResultsHint => new TranslatableString(getKey(@"skip_results_hint"), @"After passing a map in a collection, go straight to the next one. Scores are still saved and submitted, and the collection's total results are shown at the end.");

        /// <summary>
        /// "Delay before the next map"
        /// </summary>
        public static LocalisableString DelayBeforeTheNextMap => new TranslatableString(getKey(@"delay_before_the_next_map"), @"Delay before the next map");

        /// <summary>
        /// "How long the "Up next" screen waits after a pass before starting the next map. 0 starts it immediately."
        /// </summary>
        public static LocalisableString DelayHint => new TranslatableString(getKey(@"delay_hint"), @"How long the ""Up next"" screen waits after a pass before starting the next map. 0 starts it immediately.");

        /// <summary>
        /// "Immediately"
        /// </summary>
        public static LocalisableString Immediately => new TranslatableString(getKey(@"immediately"), @"Immediately");

        /// <summary>
        /// "Rank by: "
        /// </summary>
        public static LocalisableString RankByPrefix => new TranslatableString(getKey(@"rank_by_prefix"), @"Rank by: ");

        /// <summary>
        /// "Friends"
        /// </summary>
        public static LocalisableString Friends => new TranslatableString(getKey(@"friends"), @"Friends");

        /// <summary>
        /// "Global"
        /// </summary>
        public static LocalisableString Global => new TranslatableString(getKey(@"global"), @"Global");

        /// <summary>
        /// "Previous week"
        /// </summary>
        public static LocalisableString PreviousWeek => new TranslatableString(getKey(@"previous_week"), @"Previous week");

        /// <summary>
        /// "Next week"
        /// </summary>
        public static LocalisableString NextWeek => new TranslatableString(getKey(@"next_week"), @"Next week");

        /// <summary>
        /// "Load more"
        /// </summary>
        public static LocalisableString MoreEntries => new TranslatableString(getKey(@"more_entries"), @"Load more");

        /// <summary>
        /// "This week"
        /// </summary>
        public static LocalisableString ThisWeek => new TranslatableString(getKey(@"this_week"), @"This week");

        /// <summary>
        /// "Last week"
        /// </summary>
        public static LocalisableString LastWeek => new TranslatableString(getKey(@"last_week"), @"Last week");

        /// <summary>
        /// "Loading leaderboard..."
        /// </summary>
        public static LocalisableString LoadingLeaderboard => new TranslatableString(getKey(@"loading_leaderboard"), @"Loading leaderboard...");

        /// <summary>
        /// "Sign in to view the friends leaderboard."
        /// </summary>
        public static LocalisableString FriendsSignIn => new TranslatableString(getKey(@"friends_sign_in"), @"Sign in to view the friends leaderboard.");

        /// <summary>
        /// "Couldn't load collection leaderboard."
        /// </summary>
        public static LocalisableString LeaderboardFailed => new TranslatableString(getKey(@"leaderboard_failed"), @"Couldn't load collection leaderboard.");

        /// <summary>
        /// "Score"
        /// </summary>
        public static LocalisableString Score => new TranslatableString(getKey(@"score"), @"Score");

        /// <summary>
        /// "Clears"
        /// </summary>
        public static LocalisableString Clears => new TranslatableString(getKey(@"clears"), @"Clears");

        /// <summary>
        /// "FCs"
        /// </summary>
        public static LocalisableString Fcs => new TranslatableString(getKey(@"fcs"), @"FCs");

        /// <summary>
        /// "Avg acc"
        /// </summary>
        public static LocalisableString AvgAcc => new TranslatableString(getKey(@"avg_acc"), @"Avg acc");

        /// <summary>
        /// "All time"
        /// </summary>
        public static LocalisableString AllTime => new TranslatableString(getKey(@"all_time"), @"All time");

        /// <summary>
        /// "Weekly"
        /// </summary>
        public static LocalisableString Weekly => new TranslatableString(getKey(@"weekly"), @"Weekly");

        /// <summary>
        /// "{0} week ago|{0} weeks ago"
        /// </summary>
        public static LocalisableString WeeksAgo(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"weeks_ago"), @"{0} week ago|{0} weeks ago", count), count, '|');

        /// <summary>
        /// "{0} (You)"
        /// </summary>
        public static LocalisableString You(string username) => new TranslatableString(getKey(@"you"), @"{0} (You)", username);

        /// <summary>
        /// "{0:N0} clear|{0:N0} clears"
        /// </summary>
        public static LocalisableString ClearsCount(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"clears_count"), @"{0:N0} clear|{0:N0} clears", count), count, '|');

        /// <summary>
        /// "{0:N0} FC|{0:N0} FCs"
        /// </summary>
        public static LocalisableString FullCombosCount(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"full_combos_count"), @"{0:N0} FC|{0:N0} FCs", count), count, '|');

        /// <summary>
        /// "Download new maps"
        /// </summary>
        public static LocalisableString DownloadNewMaps => new TranslatableString(getKey(@"download_new_maps"), @"Download new maps");

        /// <summary>
        /// "Mark as seen"
        /// </summary>
        public static LocalisableString MarkAsSeen => new TranslatableString(getKey(@"mark_as_seen"), @"Mark as seen");

        /// <summary>
        /// "Already installed"
        /// </summary>
        public static LocalisableString AlreadyInstalled => new TranslatableString(getKey(@"already_installed"), @"Already installed");

        /// <summary>
        /// "Downloaded"
        /// </summary>
        public static LocalisableString Downloaded => new TranslatableString(getKey(@"downloaded"), @"Downloaded");

        /// <summary>
        /// "Some maps failed to download."
        /// </summary>
        public static LocalisableString DownloadFailed => new TranslatableString(getKey(@"download_failed"), @"Some maps failed to download.");

        /// <summary>
        /// "Not available"
        /// </summary>
        public static LocalisableString NotAvailable => new TranslatableString(getKey(@"not_available"), @"Not available");

        /// <summary>
        /// "Some maps weren't in the downloaded set."
        /// </summary>
        public static LocalisableString SomeMapsMissing => new TranslatableString(getKey(@"some_maps_missing"), @"Some maps weren't in the downloaded set.");

        /// <summary>
        /// "Checking updates..."
        /// </summary>
        public static LocalisableString CheckingUpdates => new TranslatableString(getKey(@"checking_updates"), @"Checking updates...");

        /// <summary>
        /// "History was reset; refresh to load the latest collection."
        /// </summary>
        public static LocalisableString HistoryReset => new TranslatableString(getKey(@"history_reset"), @"History was reset; refresh to load the latest collection.");

        /// <summary>
        /// "Refresh detail"
        /// </summary>
        public static LocalisableString RefreshDetail => new TranslatableString(getKey(@"refresh_detail"), @"Refresh detail");

        /// <summary>
        /// "You're up to date (no changes since your last visit)."
        /// </summary>
        public static LocalisableString UpToDate => new TranslatableString(getKey(@"up_to_date"), @"You're up to date (no changes since your last visit).");

        /// <summary>
        /// "reordered"
        /// </summary>
        public static LocalisableString Reordered => new TranslatableString(getKey(@"reordered"), @"reordered");

        /// <summary>
        /// "Updated"
        /// </summary>
        public static LocalisableString Updated => new TranslatableString(getKey(@"updated"), @"Updated");

        /// <summary>
        /// "Refresh to download"
        /// </summary>
        public static LocalisableString RefreshToDownload => new TranslatableString(getKey(@"refresh_to_download"), @"Refresh to download");

        /// <summary>
        /// "Couldn't load collection changes."
        /// </summary>
        public static LocalisableString LoadChangesFailed => new TranslatableString(getKey(@"load_changes_failed"), @"Couldn't load collection changes.");

        /// <summary>
        /// "Marked as seen."
        /// </summary>
        public static LocalisableString MarkedAsSeen => new TranslatableString(getKey(@"marked_as_seen"), @"Marked as seen.");

        /// <summary>
        /// "Couldn't mark as seen."
        /// </summary>
        public static LocalisableString MarkAsSeenFailed => new TranslatableString(getKey(@"mark_as_seen_failed"), @"Couldn't mark as seen.");

        /// <summary>
        /// "Downloading {0}/{1}"
        /// </summary>
        public static LocalisableString DownloadingProgress(int done, int total) => new TranslatableString(getKey(@"downloading_progress"), @"Downloading {0}/{1}", done, total);

        /// <summary>
        /// "Download {0} new"
        /// </summary>
        public static LocalisableString DownloadNew(int count) => new TranslatableString(getKey(@"download_new"), @"Download {0} new", count);

        /// <summary>
        /// "+{0} added"
        /// </summary>
        public static LocalisableString AddedCount(int count) => new TranslatableString(getKey(@"added_count"), @"+{0} added", count);

        /// <summary>
        /// "-{0} removed"
        /// </summary>
        public static LocalisableString Removed(int count) => new TranslatableString(getKey(@"removed"), @"-{0} removed", count);

        /// <summary>
        /// "rev {0}"
        /// </summary>
        public static LocalisableString Revision(long revision) => new TranslatableString(getKey(@"revision"), @"rev {0}", revision);

        /// <summary>
        /// "{0:N0} update since rev {1}|{0:N0} updates since rev {1}"
        /// </summary>
        public static LocalisableString UpdatesSince(int count, long revision) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"updates_since"), @"{0:N0} update since rev {1}|{0:N0} updates since rev {1}", count, revision), count, '|');

        /// <summary>
        /// "Weekly ({0} – {1})"
        /// </summary>
        public static LocalisableString WeeklyRange(LocalisableString start, LocalisableString end) => new TranslatableString(getKey(@"weekly_range"), @"Weekly ({0} – {1})", start, end);

        /// <summary>
        /// "{0:N0} eligible map|{0:N0} eligible maps"
        /// </summary>
        public static LocalisableString EligibleMaps(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"eligible_maps"), @"{0:N0} eligible map|{0:N0} eligible maps", count), count, '|');

        /// <summary>
        /// "No leaderboard entries yet."
        /// </summary>
        public static LocalisableString NoEntries => new TranslatableString(getKey(@"no_entries"), @"No leaderboard entries yet.");

        /// <summary>
        /// "No leaderboard entries yet · {0}."
        /// </summary>
        public static LocalisableString NoEntriesInWeek(LocalisableString week) => new TranslatableString(getKey(@"no_entries_in_week"), @"No leaderboard entries yet · {0}.", week);

        /// <summary>
        /// "updated {0}"
        /// </summary>
        public static LocalisableString UpdatedFields(LocalisableString fields) => new TranslatableString(getKey(@"updated_fields"), @"updated {0}", fields);

        /// <summary>
        /// "name"
        /// </summary>
        public static LocalisableString FieldName => new TranslatableString(getKey(@"field_name"), @"name");

        /// <summary>
        /// "description"
        /// </summary>
        public static LocalisableString FieldDescription => new TranslatableString(getKey(@"field_description"), @"description");

        /// <summary>
        /// "visibility"
        /// </summary>
        public static LocalisableString FieldVisibility => new TranslatableString(getKey(@"field_visibility"), @"visibility");

        /// <summary>
        /// "appearance"
        /// </summary>
        public static LocalisableString FieldAppearance => new TranslatableString(getKey(@"field_appearance"), @"appearance");

        /// <summary>
        /// "tags"
        /// </summary>
        public static LocalisableString FieldTags => new TranslatableString(getKey(@"field_tags"), @"tags");

        /// <summary>
        /// "AUTOMATION"
        /// </summary>
        public static LocalisableString Automation => new TranslatableString(getKey(@"automation"), @"AUTOMATION");

        /// <summary>
        /// "FUN"
        /// </summary>
        public static LocalisableString Fun => new TranslatableString(getKey(@"fun"), @"FUN");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
