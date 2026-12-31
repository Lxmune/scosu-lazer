// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class ScosuCollectionLibraryStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuCollectionLibrary";

        /// <summary>
        /// "and {0:N0} more"
        /// </summary>
        public static LocalisableString AndMore(int count) => new TranslatableString(getKey(@"and_more"), @"and {0:N0} more", count);

        /// <summary>
        /// "Back"
        /// </summary>
        public static LocalisableString Back => new TranslatableString(getKey(@"back"), @"Back");

        /// <summary>
        /// "Cancelled. Nothing was changed."
        /// </summary>
        public static LocalisableString Cancelled => new TranslatableString(getKey(@"cancelled"), @"Cancelled. Nothing was changed.");

        /// <summary>
        /// "Filter your collections (Ctrl+F)"
        /// </summary>
        public static LocalisableString Search => new TranslatableString(getKey(@"search"), @"Filter your collections (Ctrl+F)");

        /// <summary>
        /// "Collection library"
        /// </summary>
        public static LocalisableString CollectionLibrary => new TranslatableString(getKey(@"collection_library"), @"Collection library");

        /// <summary>
        /// "Import file"
        /// </summary>
        public static LocalisableString ImportFile => new TranslatableString(getKey(@"import_file"), @"Import file");

        /// <summary>
        /// "Export all"
        /// </summary>
        public static LocalisableString ExportAll => new TranslatableString(getKey(@"export_all"), @"Export all");

        /// <summary>
        /// "No collections on this device yet. Import a collection.db or .osdb file, or save one from online."
        /// </summary>
        public static LocalisableString Empty => new TranslatableString(getKey(@"empty"), @"No collections on this device yet. Import a collection.db or .osdb file, or save one from online.");

        /// <summary>
        /// "No collection matches."
        /// </summary>
        public static LocalisableString NoMatches => new TranslatableString(getKey(@"no_matches"), @"No collection matches.");

        /// <summary>
        /// "Show more"
        /// </summary>
        public static LocalisableString ShowMore => new TranslatableString(getKey(@"show_more"), @"Show more");

        /// <summary>
        /// "Sign in to save or sync online collections."
        /// </summary>
        public static LocalisableString SignIn => new TranslatableString(getKey(@"sign_in"), @"Sign in to save or sync online collections.");

        /// <summary>
        /// "Save to this device"
        /// </summary>
        public static LocalisableString SaveToThisDevice => new TranslatableString(getKey(@"save_to_this_device"), @"Save to this device");

        /// <summary>
        /// "Show the saved copy"
        /// </summary>
        public static LocalisableString ShowTheSavedCopy => new TranslatableString(getKey(@"show_the_saved_copy"), @"Show the saved copy");

        /// <summary>
        /// "The online collection was deleted or made private. Your copy is kept."
        /// </summary>
        public static LocalisableString OfflineCopy => new TranslatableString(getKey(@"offline_copy"), @"The online collection was deleted or made private. Your copy is kept.");

        /// <summary>
        /// "Review sync"
        /// </summary>
        public static LocalisableString ReviewSync => new TranslatableString(getKey(@"review_sync"), @"Review sync");

        /// <summary>
        /// "Automatically appends maps added online. Never removes or uploads anything."
        /// </summary>
        public static LocalisableString AutoUpdateHint => new TranslatableString(getKey(@"auto_update_hint"), @"Automatically appends maps added online. Never removes or uploads anything.");

        /// <summary>
        /// "Publish privately"
        /// </summary>
        public static LocalisableString PublishPrivately => new TranslatableString(getKey(@"publish_privately"), @"Publish privately");

        /// <summary>
        /// "Only you will see it until you choose to make it public."
        /// </summary>
        public static LocalisableString PublishHint => new TranslatableString(getKey(@"publish_hint"), @"Only you will see it until you choose to make it public.");

        /// <summary>
        /// "Sign in to publish collections."
        /// </summary>
        public static LocalisableString SignInToPublish => new TranslatableString(getKey(@"sign_in_to_publish"), @"Sign in to publish collections.");

        /// <summary>
        /// "Export .osdb (to share)"
        /// </summary>
        public static LocalisableString ExportOsdb => new TranslatableString(getKey(@"export_osdb"), @"Export .osdb (to share)");

        /// <summary>
        /// "Export collection.db (osu!stable)"
        /// </summary>
        public static LocalisableString ExportStable => new TranslatableString(getKey(@"export_stable"), @"Export collection.db (osu!stable)");

        /// <summary>
        /// "Unlink (keeps both copies)"
        /// </summary>
        public static LocalisableString Unlink => new TranslatableString(getKey(@"unlink"), @"Unlink (keeps both copies)");

        /// <summary>
        /// "Press again to unlink"
        /// </summary>
        public static LocalisableString ConfirmUnlink => new TranslatableString(getKey(@"confirm_unlink"), @"Press again to unlink");

        /// <summary>
        /// "Undoing…"
        /// </summary>
        public static LocalisableString Undoing => new TranslatableString(getKey(@"undoing"), @"Undoing…");

        /// <summary>
        /// "Exporting…"
        /// </summary>
        public static LocalisableString Exporting => new TranslatableString(getKey(@"exporting"), @"Exporting…");

        /// <summary>
        /// "Show file"
        /// </summary>
        public static LocalisableString ShowFile => new TranslatableString(getKey(@"show_file"), @"Show file");

        /// <summary>
        /// "osu!stable keeps collection.db in its installation folder."
        /// </summary>
        public static LocalisableString StableLocation => new TranslatableString(getKey(@"stable_location"), @"osu!stable keeps collection.db in its installation folder.");

        /// <summary>
        /// "Path of a collection.db or .osdb file, then Enter (Ctrl+F)"
        /// </summary>
        public static LocalisableString PathPlaceholder => new TranslatableString(getKey(@"path_placeholder"), @"Path of a collection.db or .osdb file, then Enter (Ctrl+F)");

        /// <summary>
        /// "Choose a collection file"
        /// </summary>
        public static LocalisableString ChooseACollectionFile => new TranslatableString(getKey(@"choose_a_collection_file"), @"Choose a collection file");

        /// <summary>
        /// "Recover a backup"
        /// </summary>
        public static LocalisableString RecoverABackup => new TranslatableString(getKey(@"recover_a_backup"), @"Recover a backup");

        /// <summary>
        /// "Copies saved before each change. Importing one brings back maps that were removed."
        /// </summary>
        public static LocalisableString BackupHint => new TranslatableString(getKey(@"backup_hint"), @"Copies saved before each change. Importing one brings back maps that were removed.");

        /// <summary>
        /// "new maps"
        /// </summary>
        public static LocalisableString NewMaps => new TranslatableString(getKey(@"new_maps"), @"new maps");

        /// <summary>
        /// "already here"
        /// </summary>
        public static LocalisableString AlreadyHere => new TranslatableString(getKey(@"already_here"), @"already here");

        /// <summary>
        /// "not installed"
        /// </summary>
        public static LocalisableString MissingStat => new TranslatableString(getKey(@"missing_stat"), @"not installed");

        /// <summary>
        /// "conflicts"
        /// </summary>
        public static LocalisableString Conflicts => new TranslatableString(getKey(@"conflicts"), @"conflicts");

        /// <summary>
        /// "Nothing is removed or reordered. Maps that aren't installed are kept and appear once you download them."
        /// </summary>
        public static LocalisableString PreviewHint => new TranslatableString(getKey(@"preview_hint"), @"Nothing is removed or reordered. Maps that aren't installed are kept and appear once you download them.");

        /// <summary>
        /// "Can't be imported: no hash and not installed"
        /// </summary>
        public static LocalisableString Unimportable => new TranslatableString(getKey(@"unimportable"), @"Can't be imported: no hash and not installed");

        /// <summary>
        /// "Not installed"
        /// </summary>
        public static LocalisableString NotInstalled => new TranslatableString(getKey(@"not_installed"), @"Not installed");

        /// <summary>
        /// "Review import"
        /// </summary>
        public static LocalisableString ReviewImport => new TranslatableString(getKey(@"review_import"), @"Review import");

        /// <summary>
        /// "Nothing to import"
        /// </summary>
        public static LocalisableString NothingToImport => new TranslatableString(getKey(@"nothing_to_import"), @"Nothing to import");

        /// <summary>
        /// "Import changes"
        /// </summary>
        public static LocalisableString ImportChanges => new TranslatableString(getKey(@"import_changes"), @"Import changes");

        /// <summary>
        /// "Importing…"
        /// </summary>
        public static LocalisableString Importing => new TranslatableString(getKey(@"importing"), @"Importing…");

        /// <summary>
        /// "Merge"
        /// </summary>
        public static LocalisableString Merge => new TranslatableString(getKey(@"merge"), @"Merge");

        /// <summary>
        /// "Keep both"
        /// </summary>
        public static LocalisableString KeepBoth => new TranslatableString(getKey(@"keep_both"), @"Keep both");

        /// <summary>
        /// "Skip"
        /// </summary>
        public static LocalisableString Skip => new TranslatableString(getKey(@"skip"), @"Skip");

        /// <summary>
        /// "Add"
        /// </summary>
        public static LocalisableString Add => new TranslatableString(getKey(@"add"), @"Add");

        /// <summary>
        /// "Comparing…"
        /// </summary>
        public static LocalisableString Comparing => new TranslatableString(getKey(@"comparing"), @"Comparing…");

        /// <summary>
        /// "new here"
        /// </summary>
        public static LocalisableString NewHere => new TranslatableString(getKey(@"new_here"), @"new here");

        /// <summary>
        /// "new online"
        /// </summary>
        public static LocalisableString NewOnline => new TranslatableString(getKey(@"new_online"), @"new online");

        /// <summary>
        /// "to upload"
        /// </summary>
        public static LocalisableString ToUpload => new TranslatableString(getKey(@"to_upload"), @"to upload");

        /// <summary>
        /// "already present"
        /// </summary>
        public static LocalisableString AlreadyPresent => new TranslatableString(getKey(@"already_present"), @"already present");

        /// <summary>
        /// "unresolved"
        /// </summary>
        public static LocalisableString Unresolved => new TranslatableString(getKey(@"unresolved"), @"unresolved");

        /// <summary>
        /// "It will be private: only you can see it until you choose to make it public."
        /// </summary>
        public static LocalisableString PrivateHint => new TranslatableString(getKey(@"private_hint"), @"It will be private: only you can see it until you choose to make it public.");

        /// <summary>
        /// "This isn't your collection, so changes only come down to this device."
        /// </summary>
        public static LocalisableString ReadOnlyHint => new TranslatableString(getKey(@"read_only_hint"), @"This isn't your collection, so changes only come down to this device.");

        /// <summary>
        /// "Save as a separate copy instead"
        /// </summary>
        public static LocalisableString SaveInstead => new TranslatableString(getKey(@"save_instead"), @"Save as a separate copy instead");

        /// <summary>
        /// "Merge into the existing one instead"
        /// </summary>
        public static LocalisableString MergeInstead => new TranslatableString(getKey(@"merge_instead"), @"Merge into the existing one instead");

        /// <summary>
        /// "Conflicts are maps removed on one side since the last sync. They stay as they are unless you apply the removals."
        /// </summary>
        public static LocalisableString ConflictHint => new TranslatableString(getKey(@"conflict_hint"), @"Conflicts are maps removed on one side since the last sync. They stay as they are unless you apply the removals.");

        /// <summary>
        /// "Will be added here"
        /// </summary>
        public static LocalisableString WillBeAddedHere => new TranslatableString(getKey(@"will_be_added_here"), @"Will be added here");

        /// <summary>
        /// "Will be added online"
        /// </summary>
        public static LocalisableString WillBeAddedOnline => new TranslatableString(getKey(@"will_be_added_online"), @"Will be added online");

        /// <summary>
        /// "Will be uploaded"
        /// </summary>
        public static LocalisableString WillBeUploaded => new TranslatableString(getKey(@"will_be_uploaded"), @"Will be uploaded");

        /// <summary>
        /// "Removed online: kept here"
        /// </summary>
        public static LocalisableString KeepHere => new TranslatableString(getKey(@"keep_here"), @"Removed online: kept here");

        /// <summary>
        /// "Removed online: will be removed here"
        /// </summary>
        public static LocalisableString RemoveHere => new TranslatableString(getKey(@"remove_here"), @"Removed online: will be removed here");

        /// <summary>
        /// "Online maps with no known file: can't be added"
        /// </summary>
        public static LocalisableString UnresolvedOnline => new TranslatableString(getKey(@"unresolved_online"), @"Online maps with no known file: can't be added");

        /// <summary>
        /// "Removed here: kept online"
        /// </summary>
        public static LocalisableString KeepOnline => new TranslatableString(getKey(@"keep_online"), @"Removed here: kept online");

        /// <summary>
        /// "Removed here: will be removed online"
        /// </summary>
        public static LocalisableString RemoveOnline => new TranslatableString(getKey(@"remove_online"), @"Removed here: will be removed online");

        /// <summary>
        /// "Unknown to the server: stay on this device only"
        /// </summary>
        public static LocalisableString UnresolvedHere => new TranslatableString(getKey(@"unresolved_here"), @"Unknown to the server: stay on this device only");

        /// <summary>
        /// "Save"
        /// </summary>
        public static LocalisableString Save => new TranslatableString(getKey(@"save"), @"Save");

        /// <summary>
        /// "Apply changes"
        /// </summary>
        public static LocalisableString ApplyChanges => new TranslatableString(getKey(@"apply_changes"), @"Apply changes");

        /// <summary>
        /// "Up to date"
        /// </summary>
        public static LocalisableString UpToDate => new TranslatableString(getKey(@"up_to_date"), @"Up to date");

        /// <summary>
        /// "Link them"
        /// </summary>
        public static LocalisableString LinkThem => new TranslatableString(getKey(@"link_them"), @"Link them");

        /// <summary>
        /// "Syncing…"
        /// </summary>
        public static LocalisableString Syncing => new TranslatableString(getKey(@"syncing"), @"Syncing…");

        /// <summary>
        /// "Publishing…"
        /// </summary>
        public static LocalisableString Publishing => new TranslatableString(getKey(@"publishing"), @"Publishing…");

        /// <summary>
        /// "Cancel"
        /// </summary>
        public static LocalisableString Cancel => new TranslatableString(getKey(@"cancel"), @"Cancel");

        /// <summary>
        /// "Online collection · {0:N0} map|Online collection · {0:N0} maps"
        /// </summary>
        public static LocalisableString OnlineMaps(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"online_maps"), @"Online collection · {0:N0} map|Online collection · {0:N0} maps", count), count, '|');

        /// <summary>
        /// "Last synced {0}"
        /// </summary>
        public static LocalisableString LastSync(LocalisableString date) => new TranslatableString(getKey(@"last_sync"), @"Last synced {0}", date);

        /// <summary>
        /// "Exported {0} to the exports folder."
        /// </summary>
        public static LocalisableString Exported(string name) => new TranslatableString(getKey(@"exported"), @"Exported {0} to the exports folder.", name);

        /// <summary>
        /// "Reading {0}…"
        /// </summary>
        public static LocalisableString Reading(string file) => new TranslatableString(getKey(@"reading"), @"Reading {0}…", file);

        /// <summary>
        /// "Skipping {0:N0} duplicate and {1:N0} unreadable entries."
        /// </summary>
        public static LocalisableString Skipping(int duplicates, int invalid) => new TranslatableString(getKey(@"skipping"), @"Skipping {0:N0} duplicate and {1:N0} unreadable entries.", duplicates, invalid);

        /// <summary>
        /// "The conflict: {1}|All {0:N0} conflicts: {1}"
        /// </summary>
        public static LocalisableString ConflictsChoice(int count, LocalisableString action) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"conflicts_choice"), @"The conflict: {1}|All {0:N0} conflicts: {1}", count, action), count, '|');

        /// <summary>
        /// "Show more ({0:N0} collection)|Show more ({0:N0} collections)"
        /// </summary>
        public static LocalisableString ShowMoreCount(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"show_more_count"), @"Show more ({0:N0} collection)|Show more ({0:N0} collections)", count), count, '|');

        /// <summary>
        /// "Imported {0} into {1:N0} collection.|Imported {0} into {1:N0} collections."
        /// </summary>
        public static LocalisableString Imported(LocalisableString maps, int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"imported"), @"Imported {0} into {1:N0} collection.|Imported {0} into {1:N0} collections.", maps, count), count, '|');

        /// <summary>
        /// "New · {0:N0} map|New · {0:N0} maps"
        /// </summary>
        public static LocalisableString NewCollection(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"new_collection"), @"New · {0:N0} map|New · {0:N0} maps", count), count, '|');

        /// <summary>
        /// "Already here · {0:N0} map|Already here · {0:N0} maps"
        /// </summary>
        public static LocalisableString ExistingCollection(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"existing_collection"), @"Already here · {0:N0} map|Already here · {0:N0} maps", count), count, '|');

        /// <summary>
        /// "Conflict · {0:N0} new, {1:N0} already here"
        /// </summary>
        public static LocalisableString Conflict(int added, int present) => new TranslatableString(getKey(@"conflict"), @"Conflict · {0:N0} new, {1:N0} already here", added, present);

        /// <summary>
        /// "{0} · {1:N0} not installed"
        /// </summary>
        public static LocalisableString Missing(LocalisableString state, int missing) => new TranslatableString(getKey(@"missing"), @"{0} · {1:N0} not installed", state, missing);

        /// <summary>
        /// "You already have a collection called "{0}". This will be saved beside it under a numbered name."
        /// </summary>
        public static LocalisableString DuplicateName(string name) => new TranslatableString(getKey(@"duplicate_name"), @"You already have a collection called ""{0}"". This will be saved beside it under a numbered name.", name);

        /// <summary>
        /// "This adds to your existing "{0}". Nothing in it is removed or reordered."
        /// </summary>
        public static LocalisableString MergeHint(string name) => new TranslatableString(getKey(@"merge_hint"), @"This adds to your existing ""{0}"". Nothing in it is removed or reordered.", name);

        /// <summary>
        /// "Over the {0}-map online limit: stay on this device only"
        /// </summary>
        public static LocalisableString OverLimit(int limit) => new TranslatableString(getKey(@"over_limit"), @"Over the {0}-map online limit: stay on this device only", limit);

        /// <summary>
        /// "Published privately with {0:N0} map.|Published privately with {0:N0} maps."
        /// </summary>
        public static LocalisableString Published(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"published"), @"Published privately with {0:N0} map.|Published privately with {0:N0} maps.", count), count, '|');

        /// <summary>
        /// "Synced: {0:N0} added and {1:N0} removed here, {2:N0} added and {3:N0} removed online."
        /// </summary>
        public static LocalisableString Synced(int addedHere, int removedHere, int addedOnline, int removedOnline) => new TranslatableString(getKey(@"synced"), @"Synced: {0:N0} added and {1:N0} removed here, {2:N0} added and {3:N0} removed online.", addedHere, removedHere, addedOnline, removedOnline);

        /// <summary>
        /// "On this device · {0:N0} map · {1:N0} not installed|On this device · {0:N0} maps · {1:N0} not installed"
        /// </summary>
        public static LocalisableString LocalMissing(int count, int missing) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"local_missing"), @"On this device · {0:N0} map · {1:N0} not installed|On this device · {0:N0} maps · {1:N0} not installed", count, missing), count, '|');

        /// <summary>
        /// "On this device · {0:N0} map|On this device · {0:N0} maps"
        /// </summary>
        public static LocalisableString LocalMaps(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"local_maps"), @"On this device · {0:N0} map|On this device · {0:N0} maps", count), count, '|');

        /// <summary>
        /// "Linked to your online collection "{0}"."
        /// </summary>
        public static LocalisableString Owned(string name) => new TranslatableString(getKey(@"owned"), @"Linked to your online collection ""{0}"".", name);

        /// <summary>
        /// "Saved from "{0}" by"
        /// </summary>
        public static LocalisableString SavedFrom(string name) => new TranslatableString(getKey(@"saved_from"), @"Saved from ""{0}"" by", name);

        /// <summary>
        /// "Keep this device updated: On"
        /// </summary>
        public static LocalisableString AutoUpdateOn => new TranslatableString(getKey(@"auto_update_on"), @"Keep this device updated: On");

        /// <summary>
        /// "Keep this device updated: Off"
        /// </summary>
        public static LocalisableString AutoUpdateOff => new TranslatableString(getKey(@"auto_update_off"), @"Keep this device updated: Off");

        /// <summary>
        /// "Apply removals: On"
        /// </summary>
        public static LocalisableString RemovalsOn => new TranslatableString(getKey(@"removals_on"), @"Apply removals: On");

        /// <summary>
        /// "Apply removals: Off"
        /// </summary>
        public static LocalisableString RemovalsOff => new TranslatableString(getKey(@"removals_off"), @"Apply removals: Off");

        /// <summary>
        /// "Direction: Both ways"
        /// </summary>
        public static LocalisableString BothWays => new TranslatableString(getKey(@"both_ways"), @"Direction: Both ways");

        /// <summary>
        /// "Direction: Download only"
        /// </summary>
        public static LocalisableString DownloadOnly => new TranslatableString(getKey(@"download_only"), @"Direction: Download only");

        /// <summary>
        /// "Direction: Upload only"
        /// </summary>
        public static LocalisableString UploadOnly => new TranslatableString(getKey(@"upload_only"), @"Direction: Upload only");

        /// <summary>
        /// "linked"
        /// </summary>
        public static LocalisableString Linked => new TranslatableString(getKey(@"linked"), @"linked");

        /// <summary>
        /// "keeps updated"
        /// </summary>
        public static LocalisableString AutoUpdating => new TranslatableString(getKey(@"auto_updating"), @"keeps updated");

        /// <summary>
        /// "online copy unavailable"
        /// </summary>
        public static LocalisableString Unavailable => new TranslatableString(getKey(@"unavailable"), @"online copy unavailable");

        /// <summary>
        /// "Undo import of {0} collection|Undo import of {0} collections"
        /// </summary>
        public static LocalisableString UndoImport(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"undo_import"), @"Undo import of {0} collection|Undo import of {0} collections", count), count, '|');

        /// <summary>
        /// "Undo sync of "{0}""
        /// </summary>
        public static LocalisableString UndoSync(string name) => new TranslatableString(getKey(@"undo_sync"), @"Undo sync of ""{0}""", name);

        /// <summary>
        /// "Undid the import of {0} collection on this device.|Undid the import of {0} collections on this device."
        /// </summary>
        public static LocalisableString ImportUndone(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"import_undone"), @"Undid the import of {0} collection on this device.|Undid the import of {0} collections on this device.", count), count, '|');

        /// <summary>
        /// "Undid the sync of "{0}" on this device."
        /// </summary>
        public static LocalisableString SyncUndone(string name) => new TranslatableString(getKey(@"sync_undone"), @"Undid the sync of ""{0}"" on this device.", name);

        /// <summary>
        /// "Unknown map {0}"
        /// </summary>
        public static LocalisableString UnknownMap(string hash) => new TranslatableString(getKey(@"unknown_map"), @"Unknown map {0}", hash);

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
