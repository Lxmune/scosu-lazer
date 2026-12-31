// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Framework.Configuration;
using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Extensions
{
    /// <summary>
    /// Conversion utilities for the <see cref="Language"/> enum.
    /// </summary>
    public static class LanguageExtensions
    {
        /// <summary>
        /// The languages with translations for every scosu string.
        /// </summary>
        public static readonly IReadOnlyList<Language> FULLY_TRANSLATED_LANGUAGES = Array.AsReadOnly(new[]
        {
            Language.en,
            Language.fr,
            Language.de,
            Language.es,
            Language.pt_br,
            Language.id,
            Language.ko,
            Language.ja,
            Language.zh,
            Language.ru,
            Language.hi,
            Language.sv,
        });

        public static readonly IReadOnlyList<Language> SUPPORTED_LANGUAGES = Array.AsReadOnly(
            FULLY_TRANSLATED_LANGUAGES.Concat(Enum.GetValues<Language>().Except(FULLY_TRANSLATED_LANGUAGES)).ToArray());

        /// <summary>
        /// Returns the culture code of the <see cref="CultureInfo"/> that corresponds to the supplied <paramref name="language"/>.
        /// </summary>
        /// <remarks>
        /// This is required as enum member names are not allowed to contain hyphens.
        /// </remarks>
        public static string ToCultureCode(this Language language)
        {
            if (language == Language.zh_hant)
                return @"zh-tw";

            return language.ToString().Replace("_", "-");
        }

        /// <summary>
        /// Attempts to parse the supplied <paramref name="cultureCode"/> to a <see cref="Language"/> value.
        /// </summary>
        /// <param name="cultureCode">The code of the culture to parse.</param>
        /// <param name="language">The parsed <see cref="Language"/>. Valid only if the return value of the method is <see langword="true" />.</param>
        /// <returns>Whether the parsing succeeded.</returns>
        public static bool TryParseCultureCode(string cultureCode, out Language language)
        {
            if (string.Equals(cultureCode, @"zh-tw", StringComparison.OrdinalIgnoreCase))
            {
                language = Language.zh_hant;
                return true;
            }

            string enumName = cultureCode.Replace("-", "_");
            return Enum.TryParse(enumName, true, out language)
                   && Enum.IsDefined(language)
                   && string.Equals(enumName, language.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Parses the <see cref="Language"/> that is specified in <paramref name="frameworkLocale"/>,
        /// or if that is not valid, the language of the current <see cref="ResourceManagerLocalisationStore"/> as exposed by <paramref name="localisationParameters"/>.
        /// </summary>
        /// <param name="frameworkLocale">The current <see cref="FrameworkSetting.Locale"/>.</param>
        /// <param name="localisationParameters">The current <see cref="LocalisationParameters"/> of the <see cref="LocalisationManager"/>.</param>
        /// <returns>The parsed language.</returns>
        public static Language GetLanguageFor(string frameworkLocale, LocalisationParameters localisationParameters)
        {
            // the usual case when the user has changed the language
            if (TryParseCultureCode(frameworkLocale, out var language) && SUPPORTED_LANGUAGES.Contains(language))
                return language;

            if (localisationParameters.Store != null)
            {
                if (frameworkLocale.Length == 0 && TryGetSystemLanguage(CultureInfoHelper.SystemUICulture, out language))
                    return language;

                // startup case, locale not explicitly set, or the set language was removed in an update
                if (TryParseCultureCode(localisationParameters.Store.EffectiveCulture.Name, out language) && SUPPORTED_LANGUAGES.Contains(language))
                    return language;
            }

            return Language.en;
        }

        internal static bool TryGetSystemLanguage(CultureInfo culture, out Language language)
        {
            for (; culture.Name.Length > 0; culture = culture.Parent)
            {
                if (TryParseCultureCode(culture.Name, out language))
                    return true;

                // Some upstream satellites are regional even when the OS reports a neutral culture.
                switch (culture.Name)
                {
                    case @"hr":
                        language = Language.hr_hr;
                        return true;

                    case @"lv":
                        language = Language.lv_lv;
                        return true;

                    case @"ms":
                        language = Language.ms_my;
                        return true;

                    case @"nb":
                    case @"nn":
                        language = Language.no;
                        return true;
                }
            }

            language = Language.en;
            return false;
        }
    }
}
