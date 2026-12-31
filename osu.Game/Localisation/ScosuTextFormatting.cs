// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    internal static class ScosuTextFormatting
    {
        /// <summary>
        /// Texts which stand side by side, such as "3 plays · 1 full combo". Not for the words of a sentence, as their order differs by language.
        /// </summary>
        public static LocalisableString Join(IEnumerable<LocalisableString> items, string separator = @" · ")
        {
            using var iterator = items.GetEnumerator();

            if (!iterator.MoveNext())
                return string.Empty;

            LocalisableString result = iterator.Current;

            while (iterator.MoveNext())
                result = LocalisableString.Interpolate($@"{result}{separator}{iterator.Current}");

            return result;
        }

        /// <summary>
        /// A text in English. Unlike <see cref="object.ToString"/>, which always gives the singular, counted texts have the right form.
        /// </summary>
        public static string ToEnglish(this LocalisableString text)
            => new CaseTransformableString(text, Casing.Default).GetLocalised(EnglishParameters);

        internal static readonly LocalisationParameters EnglishParameters = new LocalisationParameters(new EnglishStore(), false);

        /// <summary>
        /// Has no texts of its own, so that the English written in the code is used.
        /// </summary>
        private class EnglishStore : ILocalisationStore
        {
            public CultureInfo UICulture { get; } = new CultureInfo(@"en");
            public CultureInfo EffectiveCulture => UICulture;

            public string Get(string name) => null!;
            public Task<string> GetAsync(string name, CancellationToken cancellationToken = default) => Task.FromResult<string>(null!);
            public Stream GetStream(string name) => Stream.Null;
            public IEnumerable<string> GetAvailableResources() => Array.Empty<string>();

            public void Dispose()
            {
            }
        }

        /// <summary>
        /// "28 Dec", "28 Dec 2026", or "28 Dec, 18:00".
        /// </summary>
        public static LocalisableString Day(DateTime date, bool withYear = false, bool withTime = false) => new LocalisableString(new DayString(date, withYear, withTime));

        private record DayString(DateTime Date, bool WithYear, bool WithTime) : ILocalisableStringData
        {
            public string GetLocalised(LocalisationParameters parameters)
            {
                var culture = parameters.Store?.EffectiveCulture ?? CultureInfo.InvariantCulture;
                string format = culture.TwoLetterISOLanguageName switch
                {
                    @"ja" or @"zh" => $@"{(WithYear ? @"yyyy年" : string.Empty)}M月d日{(WithTime ? @" HH:mm" : string.Empty)}",
                    @"ko" => $@"{(WithYear ? @"yyyy년 " : string.Empty)}M월 d일{(WithTime ? @" HH:mm" : string.Empty)}",
                    _ => $@"d MMM{(WithYear ? @" yyyy" : string.Empty)}{(WithTime ? @", HH:mm" : string.Empty)}",
                };

                return Date.ToString(format, culture);
            }

            public bool Equals(ILocalisableStringData? other) => Equals(other as DayString);

            public override string ToString() => GetLocalised(LocalisationParameters.DEFAULT);
        }

        /// <summary>
        /// A weekday in one or two letters.
        /// </summary>
        public static LocalisableString ShortestWeekday(DayOfWeek day) => new LocalisableString(new WeekdayString(day));

        private record WeekdayString(DayOfWeek Day) : ILocalisableStringData
        {
            public string GetLocalised(LocalisationParameters parameters)
                => (parameters.Store?.EffectiveCulture ?? CultureInfo.InvariantCulture).DateTimeFormat.GetShortestDayName(Day);

            public bool Equals(ILocalisableStringData? other) => Equals(other as WeekdayString);

            public override string ToString() => GetLocalised(LocalisationParameters.DEFAULT);
        }

        /// <summary>
        /// A short date and time, as the language in use writes them.
        /// </summary>
        public static LocalisableString ShortDateTime(DateTime date) => new LocalisableString(new ShortDateTimeString(date));

        private class ShortDateTimeString : ILocalisableStringData
        {
            private readonly DateTime date;

            public ShortDateTimeString(DateTime date)
            {
                this.date = date;
            }

            // Some cultures separate AM/PM with a narrow space the game's fonts lack.
            public string GetLocalised(LocalisationParameters parameters)
                => date.ToString(@"g", parameters.Store?.EffectiveCulture ?? CultureInfo.InvariantCulture).Replace('\u202f', ' ');

            public bool Equals(ILocalisableStringData? other) => other is ShortDateTimeString otherDate && otherDate.date == date;

            public override string ToString() => GetLocalised(LocalisationParameters.DEFAULT);
        }
    }
}
