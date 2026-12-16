// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// Short labels for the filter bar's buttons. Kept short so every button keeps a fixed width.
    /// </summary>
    public static class SmartPickFilterLabels
    {
        public static string FormatSort(SmartPickSortMode mode) => mode switch
        {
            SmartPickSortMode.Gain => @"Total gain",
            SmartPickSortMode.GainPerMinute => @"Gain / min",
            SmartPickSortMode.Shortest => @"Shortest",
            SmartPickSortMode.Longest => @"Longest",
            SmartPickSortMode.Easiest => @"Easiest",
            SmartPickSortMode.Hardest => @"Hardest",
            _ => @"Recommended",
        };

        public static string FormatLength(SmartPickLengthFilter filter) => filter switch
        {
            SmartPickLengthFilter.UpTo2Minutes => @"≤ 2 min",
            SmartPickLengthFilter.UpTo3Minutes => @"≤ 3 min",
            SmartPickLengthFilter.UpTo5Minutes => @"≤ 5 min",
            SmartPickLengthFilter.Over5Minutes => @"5+ min",
            _ => @"Any length",
        };

        /// <summary>
        /// Shown after a star icon.
        /// </summary>
        public static string FormatStars(SmartPickStarsFilter filter) => filter switch
        {
            SmartPickStarsFilter.Below3 => @"< 3",
            SmartPickStarsFilter.From3To4 => @"3–4",
            SmartPickStarsFilter.From4To5 => @"4–5",
            SmartPickStarsFilter.From5To6 => @"5–6",
            SmartPickStarsFilter.From6 => @"6+",
            _ => @"Any",
        };

        public static string FormatBpm(SmartPickBpmFilter filter) => filter switch
        {
            SmartPickBpmFilter.Below150 => @"< 150 BPM",
            SmartPickBpmFilter.From150To180 => @"150–180 BPM",
            SmartPickBpmFilter.From180To220 => @"180–220 BPM",
            SmartPickBpmFilter.From220 => @"220+ BPM",
            _ => @"Any BPM",
        };

        public static string FormatPlayed(SmartPickPlayedFilter filter) => filter switch
        {
            SmartPickPlayedFilter.Played => @"Played",
            SmartPickPlayedFilter.Unplayed => @"Unplayed",
            _ => @"All plays",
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
