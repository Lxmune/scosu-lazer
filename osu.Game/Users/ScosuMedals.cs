// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;

namespace osu.Game.Users
{
    /// <summary>
    /// Medals that only scosu servers give, whose art the connected server serves (<c>/api/v2/medal-art/{slug}</c>) rather than osu!'s.
    /// </summary>
    public static class ScosuMedals
    {
        /// <summary>
        /// The slug prefix of the medals for reaching an amount of ranked score.
        /// </summary>
        public const string RANKED_SCORE_PREFIX = @"scosu-ranked-score-";

        /// <summary>
        /// The ranked score medals, from the lowest amount to the highest.
        /// </summary>
        public static readonly IReadOnlyList<string> RANKED_SCORE_SLUGS = new[]
        {
            RANKED_SCORE_PREFIX + @"1b",
            RANKED_SCORE_PREFIX + @"10b",
            RANKED_SCORE_PREFIX + @"100b",
            RANKED_SCORE_PREFIX + @"1t",
            RANKED_SCORE_PREFIX + @"10t",
            RANKED_SCORE_PREFIX + @"100t",
        };

        /// <summary>
        /// Whether the medal <paramref name="slug"/> is a scosu medal (its art is the server's).
        /// </summary>
        public static bool IsScosuMedal(string? slug)
            => slug != null && slug.StartsWith(RANKED_SCORE_PREFIX, StringComparison.Ordinal) && slug.Length > RANKED_SCORE_PREFIX.Length;

        /// <summary>
        /// The URL of the art of the medal <paramref name="slug"/>: the server at <paramref name="apiUrl"/>'s for scosu medals,
        /// osu!'s otherwise (or when no server is known).
        /// </summary>
        public static string GetImageUrl(string slug, string? apiUrl)
        {
            if (IsScosuMedal(slug) && !string.IsNullOrEmpty(apiUrl))
                return $@"{apiUrl.TrimEnd('/')}/api/v2/medal-art/{Uri.EscapeDataString(slug)}";

            return GetOfficialImageUrl(slug);
        }

        /// <summary>
        /// The URL of the art of an osu! medal.
        /// </summary>
        public static string GetOfficialImageUrl(string slug) => $@"https://s.ppy.sh/images/medals-client/{slug}@2x.png";
    }
}
