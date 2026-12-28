// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// Strings of the notifications osu!lazer doesn't have: from scosu's server (see <c>ScosuServerNotifier</c>), and about the shared library.
    /// </summary>
    public static class ScosuNotificationStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuNotification";

        /// <summary>
        /// "Your map request for {0} was {1}"
        /// </summary>
        public static LocalisableString MapRequestAccepted(string title, string status) => new TranslatableString(getKey(@"map_request_accepted"), @"Your map request for {0} was {1}", title, status);

        /// <summary>
        /// "Your map request for {0} was declined: {1}"
        /// </summary>
        public static LocalisableString MapRequestDeclined(string title, string reason) => new TranslatableString(getKey(@"map_request_declined"), @"Your map request for {0} was declined: {1}", title, reason);

        /// <summary>
        /// "Your weekly report is ready"
        /// </summary>
        public static LocalisableString WeeklyReportReady => new TranslatableString(getKey(@"weekly_report_ready"), @"Your weekly report is ready");

        /// <summary>
        /// "Your restriction appeal was accepted"
        /// </summary>
        public static LocalisableString AppealAccepted => new TranslatableString(getKey(@"appeal_accepted"), @"Your restriction appeal was accepted");

        /// <summary>
        /// "Your restriction appeal was denied: {0}"
        /// </summary>
        public static LocalisableString AppealDenied(string reply) => new TranslatableString(getKey(@"appeal_denied"), @"Your restriction appeal was denied: {0}", reply);

        /// <summary>
        /// "Your osu!lazer may be out of date. scosu now uses its own copy of your library, and osu!lazer's hasn't changed. New maps and scores no longer appear in both games. Click here to stop sharing with osu!lazer."
        /// </summary>
        public static LocalisableString OwnCopy => new TranslatableString(getKey(@"own_copy"), @"Your osu!lazer may be out of date. scosu now uses its own copy of your library, and osu!lazer's hasn't changed. New maps and scores no longer appear in both games. Click here to stop sharing with osu!lazer.");

        /// <summary>
        /// "osu!lazer updated your library to a version scosu can't use yet. Your maps, scores and skins are safe, and still work in osu!lazer. Until scosu is updated, it uses a separate library: what you add to it won't be in osu!lazer."
        /// </summary>
        public static LocalisableString SeparateLibrary => new TranslatableString(getKey(@"separate_library"),
            @"osu!lazer updated your library to a version scosu can't use yet. Your maps, scores and skins are safe, and still work in osu!lazer. Until scosu is updated, it uses a separate library: what you add to it won't be in osu!lazer.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
