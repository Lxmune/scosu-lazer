// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Users
{
    /// <summary>
    /// The art of medals, which is scosu's own and served by the connected server (<c>/api/v2/medal-art/{slug}</c>).
    /// </summary>
    public static class ScosuMedals
    {
        /// <summary>
        /// The URL of the art of the medal <paramref name="slug"/> on the server at <paramref name="apiUrl"/>, or <c>null</c> when no server is known.
        /// </summary>
        public static string? GetImageUrl(string slug, string? apiUrl)
            => string.IsNullOrEmpty(apiUrl) ? null : $@"{apiUrl.TrimEnd('/')}/api/v2/medal-art/{Uri.EscapeDataString(slug)}";
    }
}
