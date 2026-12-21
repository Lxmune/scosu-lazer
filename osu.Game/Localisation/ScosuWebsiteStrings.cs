// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// scosu: strings of the in-game website (see <see cref="Overlays.WebsiteOverlay"/>).
    /// </summary>
    public static class ScosuWebsiteStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuWebsite";

        /// <summary>
        /// "website"
        /// </summary>
        public static LocalisableString Title => new TranslatableString(getKey(@"title"), @"website");

        /// <summary>
        /// "scosu.net, in the game"
        /// </summary>
        public static LocalisableString Description => new TranslatableString(getKey(@"description"), @"scosu.net, in the game");

        /// <summary>
        /// "Back"
        /// </summary>
        public static LocalisableString Back => new TranslatableString(getKey(@"back"), @"Back");

        /// <summary>
        /// "Forward"
        /// </summary>
        public static LocalisableString Forward => new TranslatableString(getKey(@"forward"), @"Forward");

        /// <summary>
        /// "Reload"
        /// </summary>
        public static LocalisableString Reload => new TranslatableString(getKey(@"reload"), @"Reload");

        /// <summary>
        /// "Open in your browser"
        /// </summary>
        public static LocalisableString OpenExternally => new TranslatableString(getKey(@"open_externally"), @"Open in your browser");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
