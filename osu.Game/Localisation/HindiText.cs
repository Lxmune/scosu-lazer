// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// TextBuilder draws one char at a time. Each mapped char holds an entire shaped syllable.
    /// See tools/hindi-font for the matching glyphs.
    /// </summary>
    internal static class HindiText
    {
        private static readonly Dictionary<string, char> syllables = new Dictionary<string, char>(StringComparer.Ordinal);
        private static readonly int max_length;

        static HindiText()
        {
            using var stream = typeof(HindiText).Assembly.GetManifestResourceStream(@"osu.Game.Resources.Fonts.NotoDevanagari.NotoDevanagari-Map.tsv")!;
            using var reader = new StreamReader(stream);

            while (reader.ReadLine() is string line)
            {
                string syllable = line.Substring(5);
                syllables.Add(syllable, (char)int.Parse(line.AsSpan(0, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                max_length = Math.Max(max_length, syllable.Length);
            }
        }

        public static LocalisableString LanguageName => Encode(@"हिन्दी");

        public static string Encode(string text)
        {
            var codes = syllables.GetAlternateLookup<ReadOnlySpan<char>>();
            var result = new StringBuilder(text.Length);

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] is < '\u0900' or > '\u097F')
                {
                    result.Append(text[i]);
                    continue;
                }

                // Try the longest match first. Every single character has a fallback.
                for (int length = Math.Min(max_length, text.Length - i); length > 0; length--)
                {
                    if (!codes.TryGetValue(text.AsSpan(i, length), out char code))
                        continue;

                    result.Append(code);
                    i += length - 1;
                    break;
                }
            }

            return result.ToString();
        }
    }
}
