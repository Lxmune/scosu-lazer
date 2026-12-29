// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// Lengths of time in a few letters.
    /// </summary>
    public static class ScosuTimeStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuTime";

        /// <summary>
        /// "3d 14h 22m"
        /// </summary>
        public static LocalisableString DaysHoursMinutes(int days, int hours, int minutes) => new TranslatableString(getKey(@"days_hours_minutes"), @"{0}d {1}h {2:00}m", days, hours, minutes);

        /// <summary>
        /// "3d 14h"
        /// </summary>
        public static LocalisableString DaysHours(int days, int hours) => new TranslatableString(getKey(@"days_hours"), @"{0}d {1}h", days, hours);

        /// <summary>
        /// "14h 22m"
        /// </summary>
        public static LocalisableString HoursMinutes(int hours, int minutes) => new TranslatableString(getKey(@"hours_minutes"), @"{0}h {1:00}m", hours, minutes);

        /// <summary>
        /// "14m 07s"
        /// </summary>
        public static LocalisableString MinutesSeconds(int minutes, int seconds) => new TranslatableString(getKey(@"minutes_seconds"), @"{0}m {1:00}s", minutes, seconds);

        /// <summary>
        /// "14m"
        /// </summary>
        public static LocalisableString Minutes(int minutes) => new TranslatableString(getKey(@"minutes"), @"{0}m", minutes);

        /// <summary>
        /// "7s"
        /// </summary>
        public static LocalisableString Seconds(int seconds) => new TranslatableString(getKey(@"seconds"), @"{0}s", seconds);

        /// <summary>
        /// "14h 22m", or "22m" in the first hour.
        /// </summary>
        public static LocalisableString HoursAndMinutes(TimeSpan time) => time.TotalHours >= 1 ? HoursMinutes((int)time.TotalHours, time.Minutes) : Minutes(time.Minutes);

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
