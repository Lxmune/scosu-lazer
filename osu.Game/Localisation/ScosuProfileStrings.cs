// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// Strings of scosu's additions to the profile.
    /// </summary>
    public static class ScosuProfileStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuProfile";

        /// <summary>
        /// "Restricted"
        /// </summary>
        public static LocalisableString Restricted => new TranslatableString(getKey(@"restricted"), @"Restricted");

        /// <summary>
        /// "{0} broke the rules: this account is left out of rankings and leaderboards."
        /// </summary>
        public static LocalisableString RestrictedHint(string username)
            => new TranslatableString(getKey(@"restricted_hint"), @"{0} broke the rules: this account is left out of rankings and leaderboards.", username);

        /// <summary>
        /// "90 days"
        /// </summary>
        public static LocalisableString NinetyDays => new TranslatableString(getKey(@"ninety_days"), @"90 days");

        /// <summary>
        /// "no change"
        /// </summary>
        public static LocalisableString NoChange => new TranslatableString(getKey(@"no_change"), @"no change");

        /// <summary>
        /// "now"
        /// </summary>
        public static LocalisableString GraphNow => new TranslatableString(getKey(@"graph_now"), @"now");

        /// <summary>
        /// "{0} day ago|{0} days ago"
        /// </summary>
        public static LocalisableString GraphDaysAgo(int days)
            => new ScosuPluralisableString(new TranslatableString(getKey(@"graph_days_ago"), @"{0} day ago|{0} days ago", days), days, '|');

        /// <summary>
        /// "Recent Plays"
        /// </summary>
        public static LocalisableString RecentPlays => new TranslatableString(getKey(@"recent_plays"), @"Recent Plays");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
