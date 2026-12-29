// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// User-facing strings used only by the online collection detail view, its menus and the collection play session.
    /// </summary>
    public static class OnlineCollectionDetailStrings
    {
        public static LocalisableString Play => ScosuCollectionDetailStrings.Play;
        public static LocalisableString PlayInOrder => ScosuCollectionDetailStrings.PlayInOrder;
        public static LocalisableString PlayShuffled => ScosuCollectionDetailStrings.PlayShuffled;
        public static LocalisableString PlayInOrderDescription => ScosuCollectionDetailStrings.PlayInOrderDescription;
        public static LocalisableString PlayShuffledDescription => ScosuCollectionDetailStrings.PlayShuffledDescription;
        public static LocalisableString NothingToPlay => ScosuCollectionDetailStrings.NothingToPlay;

        public static LocalisableString PlaySkipsMissing(int missing) => ScosuCollectionDetailStrings.PlaySkipsMissing(missing);

        public static LocalisableString DownloadMissing => ScosuCollectionDetailStrings.DownloadMissing;
        public static LocalisableString AllInstalled => ScosuCollectionDetailStrings.AllInstalled;
        public static LocalisableString DownloadAll => ScosuCollectionDetailStrings.DownloadAll;
        public static LocalisableString RetryFailed => ScosuCollectionDetailStrings.RetryFailed;
        public static LocalisableString Cancel => ScosuCollectionDetailStrings.Cancel;
        public static LocalisableString Downloading => ScosuCollectionDetailStrings.Downloading;
        public static LocalisableString DownloadsFinished => ScosuCollectionDetailStrings.DownloadsFinished;
        public static LocalisableString NoMissingMaps => ScosuCollectionDetailStrings.NoMissingMaps;

        public static LocalisableString MissingSets(int sets, int difficulties) => ScosuCollectionDetailStrings.MissingSets(ScosuCollectionDetailStrings.MissingDifficulties(difficulties), sets);

        public static LocalisableString DownloadProgress(int done, int total) => ScosuCollectionDetailStrings.DownloadProgress(done, total);
        public static LocalisableString DownloadFailures(int failed) => ScosuCollectionDetailStrings.DownloadFailures(failed);
        public static LocalisableString UnavailableAfterDownload(int count) => ScosuCollectionDetailStrings.UnavailableAfterDownload(count);

        public static LocalisableString Installed(int installed, int total) => ScosuCollectionDetailStrings.Installed(installed, total);
        public static LocalisableString InstalledOnly => ScosuCollectionDetailStrings.InstalledOnly;
        public static LocalisableString NoInstalledMaps => ScosuCollectionDetailStrings.NoInstalledMaps;

        public static LocalisableString More => ScosuCollectionDetailStrings.More;
        public static LocalisableString Filters => ScosuCollectionDetailStrings.Filters;
        public static LocalisableString TagsAreAutomatic => ScosuCollectionDetailStrings.TagsAreAutomatic;
        public static LocalisableString CurrentDifficultyAdded => ScosuCollectionDetailStrings.CurrentDifficultyAdded;
        public static LocalisableString Favourite => ScosuCollectionDetailStrings.Favourite;
        public static LocalisableString Unfavourite => ScosuCollectionDetailStrings.Unfavourite;
        public static LocalisableString FavouriteFailed => ScosuCollectionDetailStrings.FavouriteFailed;

        public static LocalisableString ReorderHint => ScosuCollectionDetailStrings.ReorderHint;
        public static LocalisableString ReorderSaving => ScosuCollectionDetailStrings.ReorderSaving;
        public static LocalisableString ReorderFailed => ScosuCollectionDetailStrings.ReorderFailed;
        public static LocalisableString ReorderStale => ScosuCollectionDetailStrings.ReorderStale;

        public static LocalisableString StatStars => ScosuCollectionDetailStrings.StatStars;
        public static LocalisableString StatBpm => @"BPM";
        public static LocalisableString StatLength => ScosuCollectionDetailStrings.StatLength;

        public static LocalisableString SessionTitle => ScosuCollectionDetailStrings.SessionTitle;
        public static LocalisableString SessionUpNext => ScosuCollectionDetailStrings.SessionUpNext;
        public static LocalisableString SessionContinue => ScosuCollectionDetailStrings.SessionContinue;
        public static LocalisableString SessionStop => ScosuCollectionDetailStrings.SessionStop;
        public static LocalisableString SessionFinished => ScosuCollectionDetailStrings.SessionFinished;
        public static LocalisableString SessionFinishedNothing => ScosuCollectionDetailStrings.SessionFinishedNothing;
        public static LocalisableString SessionDone => ScosuCollectionDetailStrings.SessionDone;

        public static LocalisableString SessionPosition(int position, int total) => ScosuCollectionDetailStrings.SessionPosition(position, total);

        public static LocalisableString SessionSummary(int played, int skipped) => skipped == 0
            ? ScosuCollectionDetailStrings.SessionPlayed(played)
            : ScosuCollectionDetailStrings.SessionSummary(played, skipped);

        public static LocalisableString SessionAutoContinue(int seconds) => ScosuCollectionDetailStrings.SessionAutoContinue(seconds);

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
    }
}
