// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using osu.Framework.Localisation;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// User-facing strings used only by the online collection detail view, its menus and the collection play session.
    /// </summary>
    public static class OnlineCollectionDetailStrings
    {
        public static LocalisableString Play => @"Play";
        public static LocalisableString PlayInOrder => @"Play in order";
        public static LocalisableString PlayShuffled => @"Shuffle";
        public static LocalisableString PlayInOrderDescription => @"Every installed map, top to bottom";
        public static LocalisableString PlayShuffledDescription => @"Every installed map, in a random order";
        public static LocalisableString NothingToPlay => @"Install at least one map to play this collection.";

        public static LocalisableString PlaySkipsMissing(int missing) => missing == 1
            ? @"1 missing map will be skipped."
            : $@"{missing} missing maps will be skipped.";

        public static LocalisableString DownloadMissing => @"Download missing";
        public static LocalisableString AllInstalled => @"All installed";
        public static LocalisableString DownloadAll => @"Download all";
        public static LocalisableString RetryFailed => @"Retry failed";
        public static LocalisableString Cancel => @"Cancel";
        public static LocalisableString Downloading => @"Downloading";
        public static LocalisableString DownloadsFinished => @"Downloads finished";
        public static LocalisableString NoMissingMaps => @"Every map in this collection is installed.";

        public static LocalisableString MissingSets(int sets, int difficulties) => sets == 1
            ? $@"{difficulties} missing {plural(difficulties, @"difficulty", @"difficulties")} from 1 beatmap set."
            : $@"{difficulties} missing {plural(difficulties, @"difficulty", @"difficulties")} from {sets} beatmap sets.";

        public static LocalisableString DownloadProgress(int done, int total) => $@"{done} of {total} {plural(total, @"set", @"sets")} done";
        public static LocalisableString DownloadFailures(int failed) => failed == 1 ? @"1 set failed to download." : $@"{failed} sets failed to download.";
        public static LocalisableString UnavailableAfterDownload(int count) => $@"{count} {plural(count, @"difficulty", @"difficulties")} not in the downloaded set (map updated or removed).";

        public static LocalisableString Installed(int installed, int total) => $@"{installed}/{total} installed";
        public static LocalisableString InstalledOnly => @"Installed only";
        public static LocalisableString NoInstalledMaps => @"None of these maps are installed yet.";

        public static LocalisableString More => @"More";
        public static LocalisableString Filters => @"Filters";
        public static LocalisableString TagsAreAutomatic => @"Picked automatically from the maps";
        public static LocalisableString CurrentDifficultyAdded => @"The selected difficulty is in this collection.";
        public static LocalisableString Favourite => @"Favourite";
        public static LocalisableString Unfavourite => @"Remove from favourites";
        public static LocalisableString FavouriteFailed => @"Couldn't update favourites. Try again.";

        public static LocalisableString ReorderHint => @"Drag the handles to reorder.";
        public static LocalisableString ReorderSaving => @"Saving order...";
        public static LocalisableString ReorderFailed => @"Couldn't save the new order; it was put back.";
        public static LocalisableString ReorderStale => @"This collection changed elsewhere, so it was reloaded. Try again.";

        public static LocalisableString StatStars => @"avg stars";
        public static LocalisableString StatBpm => @"BPM";
        public static LocalisableString StatLength => @"length";

        public static LocalisableString SessionTitle => @"Collection play";
        public static LocalisableString SessionUpNext => @"Up next";
        public static LocalisableString SessionContinue => @"Play next";
        public static LocalisableString SessionStop => @"Stop";
        public static LocalisableString SessionFinished => @"You played through this collection.";
        public static LocalisableString SessionFinishedNothing => @"None of this collection's maps could be played.";
        public static LocalisableString SessionDone => @"Done";

        public static LocalisableString SessionPosition(int position, int total) => $@"Map {position} of {total}";

        public static LocalisableString SessionSummary(int played, int skipped) => skipped == 0
            ? $@"{played} played"
            : $@"{played} played · {skipped} skipped (not installed)";

        public static LocalisableString SessionAutoContinue(int seconds) => $@"Starting in {seconds}s";

        /// <summary>
        /// "6.42★" with two decimals, or "–" when there is no rating.
        /// </summary>
        public static string FormatStars(double stars) => stars > 0 ? stars.ToString(@"0.00", CultureInfo.InvariantCulture) : @"–";

        /// <summary>
        /// "180", or "170–220" for a range, or "–" when unknown. Fractional BPMs are rounded for display.
        /// </summary>
        public static string FormatBpmRange(double min, double max)
        {
            if (min <= 0 && max <= 0)
                return @"–";

            if (min <= 0) min = max;
            if (max <= 0) max = min;

            long lo = (long)Math.Round(min);
            long hi = (long)Math.Round(max);

            return lo == hi ? lo.ToString(CultureInfo.InvariantCulture) : $@"{lo}–{hi}";
        }

        /// <summary>
        /// "3:07", "1:02:15", or "–" for nothing.
        /// </summary>
        public static string FormatDuration(int seconds)
        {
            if (seconds <= 0)
                return @"–";

            var span = TimeSpan.FromSeconds(seconds);

            return span.TotalHours >= 1
                ? $@"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}"
                : $@"{span.Minutes}:{span.Seconds:00}";
        }

        private static string plural(int count, string one, string many) => count == 1 ? one : many;
    }
}
