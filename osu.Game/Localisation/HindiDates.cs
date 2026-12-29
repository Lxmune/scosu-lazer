// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using System.Linq;

namespace osu.Game.Localisation
{
    /// <summary>
    /// The Hindi names in dates. Those .NET has can't be drawn (see <see cref="HindiText"/>), and Humanizer has none.
    /// tools/hindi-font reads the words of this file.
    /// </summary>
    internal static class HindiDates
    {
        private static readonly string[] months = { @"जनवरी", @"फ़रवरी", @"मार्च", @"अप्रैल", @"मई", @"जून", @"जुलाई", @"अगस्त", @"सितंबर", @"अक्टूबर", @"नवंबर", @"दिसंबर" };
        private static readonly string[] short_months = { @"जन.", @"फ़र.", @"मार्च", @"अप्रैल", @"मई", @"जून", @"जुल.", @"अग.", @"सित.", @"अक्टू.", @"नव.", @"दिस." };
        private static readonly string[] days = { @"रविवार", @"सोमवार", @"मंगलवार", @"बुधवार", @"गुरुवार", @"शुक्रवार", @"शनिवार" };
        private static readonly string[] short_days = { @"रवि", @"सोम", @"मंगल", @"बुध", @"गुरु", @"शुक्र", @"शनि" };
        private static readonly string[] shortest_days = { @"र", @"सो", @"मं", @"बु", @"गु", @"शु", @"श" };

        /// <summary>
        /// Hindi with names the game's fonts can draw.
        /// </summary>
        public static CultureInfo CreateCulture(CultureInfo hindi)
        {
            var culture = (CultureInfo)hindi.Clone();
            var format = culture.DateTimeFormat;

            // The 13th month only exists in other calendars.
            format.MonthNames = format.MonthGenitiveNames = encode(months).Append(string.Empty).ToArray();
            format.AbbreviatedMonthNames = format.AbbreviatedMonthGenitiveNames = encode(short_months).Append(string.Empty).ToArray();
            format.DayNames = encode(days);
            format.AbbreviatedDayNames = encode(short_days);
            format.ShortestDayNames = encode(shortest_days);
            format.AMDesignator = @"am";
            format.PMDesignator = @"pm";

            return culture;
        }

        /// <summary>
        /// "3 hours ago", or "in 3 hours".
        /// </summary>
        public static string Relative(TimeSpan sinceThen)
        {
            var distance = sinceThen.Duration();

            if (distance.TotalSeconds < 1)
                return HindiText.Encode(@"अभी");

            string length = distance.TotalSeconds < 60 ? $@"{(int)distance.TotalSeconds} सेकंड"
                : distance.TotalMinutes < 60 ? $@"{(int)distance.TotalMinutes} मिनट"
                : distance.TotalHours < 24 ? $@"{(int)distance.TotalHours} घंटे"
                : distance.TotalDays < 30 ? $@"{(int)distance.TotalDays} दिन"
                : distance.TotalDays < 365 ? $@"{Math.Max(1, (int)(distance.TotalDays / 30.5))} महीने"
                : $@"{(int)(distance.TotalDays / 365)} साल";

            return HindiText.Encode(sinceThen > TimeSpan.Zero ? $@"{length} पहले" : $@"{length} में");
        }

        private static string[] encode(string[] names) => names.Select(HindiText.Encode).ToArray();
    }
}
