// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// Strings about importing from osu!lazer's library, and about sharing it.
    /// </summary>
    public static class ScosuImportStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuImport";

        /// <summary>
        /// "Import from osu!lazer"
        /// </summary>
        public static LocalisableString Header => new TranslatableString(getKey(@"header"), @"Import from osu!lazer");

        /// <summary>
        /// "Maps, scores, skins and collections"
        /// </summary>
        public static LocalisableString HeaderDescription => new TranslatableString(getKey(@"header_description"), @"Maps, scores, skins and collections");

        /// <summary>
        /// "Bring your maps, scores, skins and collections over from osu!lazer. Nothing is downloaded again, and osu!lazer keeps everything as it is.
        ///
        /// You can come back here at any time: only what is new or updated gets imported."
        /// </summary>
        public static LocalisableString Description => new TranslatableString(getKey(@"description"), @"Bring your maps, scores, skins and collections over from osu!lazer. Nothing is downloaded again, and osu!lazer keeps everything as it is.

You can come back here at any time: only what is new or updated gets imported.");

        /// <summary>
        /// "osu!lazer folder"
        /// </summary>
        public static LocalisableString FolderLabel => new TranslatableString(getKey(@"folder_label"), @"osu!lazer folder");

        /// <summary>
        /// "Click to choose osu!lazer's folder"
        /// </summary>
        public static LocalisableString FolderPlaceholder => new TranslatableString(getKey(@"folder_placeholder"), @"Click to choose osu!lazer's folder");

        /// <summary>
        /// "Not the folder osu!lazer is installed in, but the one which &quot;Open osu! folder&quot; in its settings opens."
        /// </summary>
        public static LocalisableString FolderDescription => new TranslatableString(getKey(@"folder_description"), @"Not the folder osu!lazer is installed in, but the one which ""Open osu! folder"" in its settings opens.");

        /// <summary>
        /// "Beatmaps you deleted from scosu"
        /// </summary>
        public static LocalisableString DeletedMaps => new TranslatableString(getKey(@"deleted_maps"), @"Beatmaps you deleted from scosu");

        /// <summary>
        /// "Both games are on the same drive, so this takes almost no extra space. You can delete either game later without affecting the other."
        /// </summary>
        public static LocalisableString NoExtraSpace => new TranslatableString(getKey(@"no_extra_space"), @"Both games are on the same drive, so this takes almost no extra space. You can delete either game later without affecting the other.");

        /// <summary>
        /// "The games are on different drives, so the files will be copied. This takes as much space as they do in osu!lazer."
        /// </summary>
        public static LocalisableString Copies => new TranslatableString(getKey(@"copies"), @"The games are on different drives, so the files will be copied. This takes as much space as they do in osu!lazer.");

        /// <summary>
        /// "Import"
        /// </summary>
        public static LocalisableString ImportButton => new TranslatableString(getKey(@"import_button"), @"Import");

        /// <summary>
        /// "The import continues in the background. You can close this and play in the meantime."
        /// </summary>
        public static LocalisableString InBackground => new TranslatableString(getKey(@"in_background"), @"The import continues in the background. You can close this and play in the meantime.");

        /// <summary>
        /// "Importing from osu!lazer..."
        /// </summary>
        public static LocalisableString Importing => new TranslatableString(getKey(@"importing"), @"Importing from osu!lazer...");

        /// <summary>
        /// "There is nothing new in osu!lazer."
        /// </summary>
        public static LocalisableString NothingImported => new TranslatableString(getKey(@"nothing_imported"), @"There is nothing new in osu!lazer.");

        /// <summary>
        /// "osu!lazer's library could not be found."
        /// </summary>
        public static LocalisableString NoLibrary => new TranslatableString(getKey(@"no_library"), @"osu!lazer's library could not be found.");

        /// <summary>
        /// "The import from osu!lazer failed. What was imported so far stays, and the next import continues from there. See the logs for details."
        /// </summary>
        public static LocalisableString Failed => new TranslatableString(getKey(@"failed"), @"The import from osu!lazer failed. What was imported so far stays, and the next import continues from there. See the logs for details.");

        /// <summary>
        /// "osu!lazer library"
        /// </summary>
        public static LocalisableString SettingsHeader => new TranslatableString(getKey(@"settings_header"), @"osu!lazer library");

        /// <summary>
        /// "Import from osu!lazer..."
        /// </summary>
        public static LocalisableString SettingsButton => new TranslatableString(getKey(@"settings_button"), @"Import from osu!lazer...");

        /// <summary>
        /// "When osu!lazer has new maps"
        /// </summary>
        public static LocalisableString StartupMode => new TranslatableString(getKey(@"startup_mode"), @"When osu!lazer has new maps");

        /// <summary>
        /// "Checked each time scosu starts."
        /// </summary>
        public static LocalisableString StartupModeHint => new TranslatableString(getKey(@"startup_mode_hint"), @"Checked each time scosu starts.");

        /// <summary>
        /// "Ask"
        /// </summary>
        public static LocalisableString StartupAsk => new TranslatableString(getKey(@"startup_ask"), @"Ask");

        /// <summary>
        /// "Import automatically"
        /// </summary>
        public static LocalisableString StartupAutomatic => new TranslatableString(getKey(@"startup_automatic"), @"Import automatically");

        /// <summary>
        /// "Do nothing"
        /// </summary>
        public static LocalisableString StartupNothing => new TranslatableString(getKey(@"startup_nothing"), @"Do nothing");

        /// <summary>
        /// "scosu shares its library with osu!lazer. This is experimental and can cause issues or data loss, mostly when only one of the games is up to date. Keep osu!lazer updated, or stop sharing."
        /// </summary>
        public static LocalisableString SharedNote => new TranslatableString(getKey(@"shared_note"), @"scosu shares its library with osu!lazer. This is experimental and can cause issues or data loss, mostly when only one of the games is up to date. Keep osu!lazer updated, or stop sharing.");

        /// <summary>
        /// "scosu uses its own copy of the library, made when osu!lazer's was from an older version. New maps and scores don't appear in both games. The map files are still shared: maps deleted in osu!lazer stop working here. Stop sharing to separate them completely."
        /// </summary>
        public static LocalisableString OwnCopyNote => new TranslatableString(getKey(@"own_copy_note"), @"scosu uses its own copy of the library, made when osu!lazer's was from an older version. New maps and scores don't appear in both games. The map files are still shared: maps deleted in osu!lazer stop working here. Stop sharing to separate them completely.");

        /// <summary>
        /// "scosu shares its library with osu!lazer. This is experimental and can cause issues or data loss, mostly when only one of the games is up to date. Update osu!lazer before you open it again. Click here to see how to stop sharing."
        /// </summary>
        public static LocalisableString SharedNotice => new TranslatableString(getKey(@"shared_notice"), @"scosu shares its library with osu!lazer. This is experimental and can cause issues or data loss, mostly when only one of the games is up to date. Update osu!lazer before you open it again. Click here to see how to stop sharing.");

        /// <summary>
        /// "Stop sharing with osu!lazer..."
        /// </summary>
        public static LocalisableString StopSharing => new TranslatableString(getKey(@"stop_sharing"), @"Stop sharing with osu!lazer...");

        /// <summary>
        /// "Give scosu its own library?"
        /// </summary>
        public static LocalisableString StopSharingHeader => new TranslatableString(getKey(@"stop_sharing_header"), @"Give scosu its own library?");

        /// <summary>
        /// "scosu gets a copy of everything in the library, then restarts. osu!lazer keeps the current one. On the same drive, this takes almost no extra space.
        ///
        /// Afterwards, new maps from osu!lazer can be imported from the settings."
        /// </summary>
        public static LocalisableString StopSharingDescription => new TranslatableString(getKey(@"stop_sharing_description"), @"scosu gets a copy of everything in the library, then restarts. osu!lazer keeps the current one. On the same drive, this takes almost no extra space.

Afterwards, new maps from osu!lazer can be imported from the settings.");

        /// <summary>
        /// "Copying the library for scosu..."
        /// </summary>
        public static LocalisableString StopSharingProgress => new TranslatableString(getKey(@"stop_sharing_progress"), @"Copying the library for scosu...");

        /// <summary>
        /// "The library could not be copied, so it is still shared with osu!lazer. See the logs for details."
        /// </summary>
        public static LocalisableString StopSharingFailed => new TranslatableString(getKey(@"stop_sharing_failed"), @"The library could not be copied, so it is still shared with osu!lazer. See the logs for details.");

        /// <summary>
        /// "This is also osu!lazer's library. Give scosu its own instead?"
        /// </summary>
        public static LocalisableString MoveSharedHeader => new TranslatableString(getKey(@"move_shared_header"), @"This is also osu!lazer's library. Give scosu its own instead?");

        /// <summary>
        /// "This is osu!lazer's folder. Import from it instead?"
        /// </summary>
        public static LocalisableString ImportInsteadHeader => new TranslatableString(getKey(@"import_instead_header"), @"This is osu!lazer's folder. Import from it instead?");

        /// <summary>
        /// "Sharing one library could make either game lose data after an update of the other, so scosu has its own.
        ///
        /// The import copies your maps, scores, skins and collections. On the same drive, this takes almost no extra space. osu!lazer's library isn't changed.
        ///
        /// Sharing anyway is experimental: you have to log in again after each switch between the games, and maps deleted in osu!lazer stop working in scosu."
        /// </summary>
        public static LocalisableString ImportInsteadDescription => new TranslatableString(getKey(@"import_instead_description"), @"Sharing one library could make either game lose data after an update of the other, so scosu has its own.

The import copies your maps, scores, skins and collections. On the same drive, this takes almost no extra space. osu!lazer's library isn't changed.

Sharing anyway is experimental: you have to log in again after each switch between the games, and maps deleted in osu!lazer stop working in scosu.");

        /// <summary>
        /// "Share anyway (experimental)"
        /// </summary>
        public static LocalisableString ShareAnyway => new TranslatableString(getKey(@"share_anyway"), @"Share anyway (experimental)");

        /// <summary>
        /// "Imported {0} from osu!lazer."
        /// </summary>
        public static LocalisableString Imported(LocalisableString items) => new TranslatableString(getKey(@"imported"), @"Imported {0} from osu!lazer.", items);

        /// <summary>
        /// "{0} could not be imported, as some of its files are missing or its ruleset is not installed.|{0} could not be imported, as some of their files are missing or their ruleset is not installed."
        /// </summary>
        public static LocalisableString SkippedItems(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"skipped_items"), @"{0} could not be imported, as some of its files are missing or its ruleset is not installed.|{0} could not be imported, as some of their files are missing or their ruleset is not installed.", count), count, '|');

        /// <summary>
        /// "osu!lazer has {0} which you can bring over to scosu, along with your scores, skins and collections. Nothing is downloaded again. Click to choose."
        /// </summary>
        public static LocalisableString FirstImport(LocalisableString maps) => new TranslatableString(getKey(@"first_import"), @"osu!lazer has {0} which you can bring over to scosu, along with your scores, skins and collections. Nothing is downloaded again. Click to choose.", maps);

        /// <summary>
        /// "osu!lazer has {0}. Click to import."
        /// </summary>
        public static LocalisableString NewMaps(LocalisableString maps) => new TranslatableString(getKey(@"new_maps"), @"osu!lazer has {0}. Click to import.", maps);

        /// <summary>
        /// "{0:N0} map|{0:N0} maps"
        /// </summary>
        public static LocalisableString MapsCount(int count) => new ScosuPluralisableString(new TranslatableString(getKey(@"maps_count"), @"{0:N0} map|{0:N0} maps", count), count, '|');

        /// <summary>
        /// "{0:N0} new map|{0:N0} new maps"
        /// </summary>
        public static LocalisableString NewMapsCount(int count) => new ScosuPluralisableString(new TranslatableString(getKey(@"new_maps_count"), @"{0:N0} new map|{0:N0} new maps", count), count, '|');

        /// <summary>
        /// "{0:N0} updated map|{0:N0} updated maps"
        /// </summary>
        public static LocalisableString UpdatedMapsCount(int count) => new ScosuPluralisableString(new TranslatableString(getKey(@"updated_maps_count"), @"{0:N0} updated map|{0:N0} updated maps", count), count, '|');

        /// <summary>
        /// "{0:N0} score|{0:N0} scores"
        /// </summary>
        public static LocalisableString ScoresCount(int count) => new ScosuPluralisableString(new TranslatableString(getKey(@"scores_count"), @"{0:N0} score|{0:N0} scores", count), count, '|');

        /// <summary>
        /// "{0:N0} skin|{0:N0} skins"
        /// </summary>
        public static LocalisableString SkinsCount(int count) => new ScosuPluralisableString(new TranslatableString(getKey(@"skins_count"), @"{0:N0} skin|{0:N0} skins", count), count, '|');

        /// <summary>
        /// "{0:N0} collection|{0:N0} collections"
        /// </summary>
        public static LocalisableString CollectionsCount(int count) => new ScosuPluralisableString(new TranslatableString(getKey(@"collections_count"), @"{0:N0} collection|{0:N0} collections", count), count, '|');

        /// <summary>
        /// "{0}, {1}"
        /// </summary>
        public static LocalisableString ListJoin(LocalisableString first, LocalisableString second) => new TranslatableString(getKey(@"list_join"), @"{0}, {1}", first, second);

        /// <summary>
        /// "{0} &amp; {1}"
        /// </summary>
        public static LocalisableString ListJoinLast(LocalisableString first, LocalisableString second) => new TranslatableString(getKey(@"list_join_last"), @"{0} & {1}", first, second);

        /// <summary>
        /// "The files have to be copied, as both libraries aren't on the same drive. This needs {0}, and only {1} are free."
        /// </summary>
        public static LocalisableString NotEnoughSpaceToCopy(string needed, string available) => new TranslatableString(getKey(@"not_enough_space_to_copy"),
            @"The files have to be copied, as both libraries aren't on the same drive. This needs {0}, and only {1} are free.", needed, available);

        /// <summary>
        /// "scosu already uses osu!lazer's library, so there is nothing to import."
        /// </summary>
        public static LocalisableString LibraryAlreadyUsed => new TranslatableString(getKey(@"library_already_used"), @"scosu already uses osu!lazer's library, so there is nothing to import.");

        /// <summary>
        /// "osu!lazer's library could not be opened. Close osu!lazer, then try again."
        /// </summary>
        public static LocalisableString LibraryCouldNotBeOpened => new TranslatableString(getKey(@"library_could_not_be_opened"), @"osu!lazer's library could not be opened. Close osu!lazer, then try again.");

        /// <summary>
        /// "osu!lazer's library is damaged. Start osu!lazer to have it repaired, then try again."
        /// </summary>
        public static LocalisableString LibraryDamaged => new TranslatableString(getKey(@"library_damaged"), @"osu!lazer's library is damaged. Start osu!lazer to have it repaired, then try again.");

        /// <summary>
        /// "osu!lazer's library is from an old version. Update osu!lazer and start it once, then try again."
        /// </summary>
        public static LocalisableString LibraryOldVersion => new TranslatableString(getKey(@"library_old_version"), @"osu!lazer's library is from an old version. Update osu!lazer and start it once, then try again.");

        /// <summary>
        /// "osu!lazer's library is from a newer version. It can be imported once scosu has been updated."
        /// </summary>
        public static LocalisableString LibraryNewerVersion => new TranslatableString(getKey(@"library_newer_version"), @"osu!lazer's library is from a newer version. It can be imported once scosu has been updated.");

        /// <summary>
        /// "osu!lazer's library is from a version which scosu can't import. Update both games, then try again."
        /// </summary>
        public static LocalisableString LibraryUnsupportedVersion => new TranslatableString(getKey(@"library_unsupported_version"), @"osu!lazer's library is from a version which scosu can't import. Update both games, then try again.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
