// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// Short labels for the filter bar's buttons. Kept short so every button keeps a fixed width.
    /// </summary>
    public static class SmartPickFilterLabels
    {
        public static string FormatSort(SmartPickSortMode mode) => FormatSortText(mode).ToEnglish();

        public static LocalisableString FormatSortText(SmartPickSortMode mode) => mode switch
        {
            SmartPickSortMode.LikelyGain => ScosuSmartPicksStrings.LikelyGain,
            SmartPickSortMode.Gain => ScosuSmartPicksStrings.SortFullComboGain,
            SmartPickSortMode.GainPerMinute => ScosuSmartPicksStrings.GainMin,
            SmartPickSortMode.Shortest => ScosuSmartPicksStrings.Shortest,
            SmartPickSortMode.Longest => ScosuSmartPicksStrings.Longest,
            SmartPickSortMode.Easiest => ScosuSmartPicksStrings.Easiest,
            SmartPickSortMode.Hardest => ScosuSmartPicksStrings.Hardest,
            _ => ScosuSmartPicksStrings.Recommended,
        };

        public static string FormatLength(SmartPickLengthFilter filter) => FormatLengthText(filter).ToEnglish();

        public static LocalisableString FormatLengthText(SmartPickLengthFilter filter) => filter switch
        {
            SmartPickLengthFilter.UpTo2Minutes => ScosuSmartPicksStrings.UpToTwoMinutes,
            SmartPickLengthFilter.UpTo3Minutes => ScosuSmartPicksStrings.UpToThreeMinutes,
            SmartPickLengthFilter.UpTo5Minutes => ScosuSmartPicksStrings.UpToFiveMinutes,
            SmartPickLengthFilter.Over5Minutes => ScosuSmartPicksStrings.OverFiveMinutes,
            _ => ScosuSmartPicksStrings.AnyLength,
        };

        /// <summary>
        /// Shown after a star icon.
        /// </summary>
        public static string FormatStars(SmartPickStarsFilter filter) => FormatStarsText(filter).ToEnglish();

        public static LocalisableString FormatStarsText(SmartPickStarsFilter filter) => filter switch
        {
            SmartPickStarsFilter.Below3 => @"< 3",
            SmartPickStarsFilter.From3To4 => @"3–4",
            SmartPickStarsFilter.From4To5 => @"4–5",
            SmartPickStarsFilter.From5To6 => @"5–6",
            SmartPickStarsFilter.From6To7 => @"6–7",
            SmartPickStarsFilter.From7 => @"7+",
            _ => ScosuSmartPicksStrings.Any,
        };

        public static string FormatBpm(SmartPickBpmFilter filter) => FormatBpmText(filter).ToEnglish();

        public static LocalisableString FormatBpmText(SmartPickBpmFilter filter) => filter switch
        {
            SmartPickBpmFilter.Below150 => @"< 150 BPM",
            SmartPickBpmFilter.From150To180 => @"150–180 BPM",
            SmartPickBpmFilter.From180To220 => @"180–220 BPM",
            SmartPickBpmFilter.From220 => @"220+ BPM",
            _ => ScosuSmartPicksStrings.AnyBpm,
        };

        public static string FormatPlayed(SmartPickPlayedFilter filter) => FormatPlayedText(filter).ToEnglish();

        public static LocalisableString FormatPlayedText(SmartPickPlayedFilter filter) => filter switch
        {
            SmartPickPlayedFilter.Played => ScosuSmartPicksStrings.Played,
            SmartPickPlayedFilter.Unplayed => ScosuSmartPicksStrings.Unplayed,
            _ => ScosuSmartPicksStrings.AllPlays,
        };

        /// <summary>
        /// The next (or, with a negative step, previous) value, wrapping around.
        /// </summary>
        public static T Cycle<T>(T value, int step)
            where T : struct, Enum
        {
            var values = Enum.GetValues<T>();
            int index = Array.IndexOf(values, value);

            if (index < 0)
                return values[0];

            int count = values.Length;
            return values[((index + step) % count + count) % count];
        }
    }
}
