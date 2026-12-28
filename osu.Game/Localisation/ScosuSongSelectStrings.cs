// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// Strings of scosu's additions to song select.
    /// </summary>
    public static class ScosuSongSelectStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuSongSelect";

        /// <summary>
        /// "Delete this difficulty, or the whole beatmap?"
        /// </summary>
        public static LocalisableString DeleteDifficultyHeader => new TranslatableString(getKey(@"delete_difficulty_header"), @"Delete this difficulty, or the whole beatmap?");

        /// <summary>
        /// "{0}
        ///
        /// A deleted difficulty can't be brought back. A deleted beatmap can, from Settings > Maintenance."
        /// </summary>
        public static LocalisableString DeleteDifficultyDescription(LocalisableString beatmap) => new TranslatableString(getKey(@"delete_difficulty_description"), @"{0}

A deleted difficulty can't be brought back. A deleted beatmap can, from Settings > Maintenance.", beatmap);

        /// <summary>
        /// "Delete this difficulty"
        /// </summary>
        public static LocalisableString DeleteThisDifficulty => new TranslatableString(getKey(@"delete_this_difficulty"), @"Delete this difficulty");

        /// <summary>
        /// "Delete the whole beatmap"
        /// </summary>
        public static LocalisableString DeleteWholeBeatmap => new TranslatableString(getKey(@"delete_whole_beatmap"), @"Delete the whole beatmap");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
