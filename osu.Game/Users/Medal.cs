// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

namespace osu.Game.Users
{
    public class Medal
    {
        public string Name { get; set; }
        public string InternalName { get; set; }
        public string ImageUrl => ScosuMedals.GetOfficialImageUrl(InternalName);

        /// <summary>
        /// The URL of this medal's art, which for scosu medals the server at <paramref name="apiUrl"/> serves (see <see cref="ScosuMedals"/>).
        /// </summary>
        public string GetImageUrl(string apiUrl) => ScosuMedals.GetImageUrl(InternalName, apiUrl);
        public string Description { get; set; }
    }
}
