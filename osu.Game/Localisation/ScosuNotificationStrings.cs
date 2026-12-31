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
        /// "Your map request for {0} was approved"
        /// </summary>
        public static LocalisableString MapRequestRanked(string title) => new TranslatableString(getKey(@"map_request_ranked"), @"Your map request for {0} was approved", title);

        /// <summary>
        /// "Your map request for {0} was loved"
        /// </summary>
        public static LocalisableString MapRequestLoved(string title) => new TranslatableString(getKey(@"map_request_loved"), @"Your map request for {0} was loved", title);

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

        /// <summary>
        /// "This version of scosu is outdated: your plays won't be submitted. Update the game to play online again."
        /// </summary>
        public static LocalisableString OutdatedClient => new TranslatableString(getKey(@"outdated_client"),
            @"This version of scosu is outdated: your plays won't be submitted. Update the game to play online again.");

        /// <summary>
        /// "Please ensure that you are using the latest version of the scosu releases."
        /// </summary>
        public static LocalisableString OutdatedClientSubmission => new TranslatableString(getKey(@"outdated_client_submission"),
            @"Please ensure that you are using the latest version of the scosu releases.");

        /// <summary>
        /// "Your score couldn't be submitted. It's saved and will retry automatically — click to retry now."
        /// </summary>
        public static LocalisableString ScoreSubmissionRetry => new TranslatableString(getKey(@"score_submission_retry"),
            @"Your score couldn't be submitted. It's saved and will retry automatically — click to retry now.");

        /// <summary>
        /// "Your score couldn't be submitted ({0}). It's saved and will retry automatically — click to retry now."
        /// </summary>
        public static LocalisableString ScoreSubmissionRetryWithReason(LocalisableString reason) => new TranslatableString(getKey(@"score_submission_retry_with_reason"),
            @"Your score couldn't be submitted ({0}). It's saved and will retry automatically — click to retry now.", reason);

        /// <summary>
        /// "The play is too old to be submitted."
        /// </summary>
        public static LocalisableString PlayTooOldToSubmit => new TranslatableString(getKey(@"play_too_old_to_submit"),
            @"The play is too old to be submitted.");

        /// <summary>
        /// "Your play on {0} was submitted."
        /// </summary>
        public static LocalisableString PlaySubmitted(string beatmapTitle) => new TranslatableString(getKey(@"play_submitted"),
            @"Your play on {0} was submitted.", beatmapTitle);

        /// <summary>
        /// "Play on {0} not submitted"
        /// </summary>
        public static LocalisableString PlayNotSubmitted(string beatmapTitle) => new TranslatableString(getKey(@"play_not_submitted"),
            @"Play on {0} not submitted", beatmapTitle);

        /// <summary>
        /// "{0} took your #1 on {1}"
        /// </summary>
        public static LocalisableString FirstPlaceLost(string username, string beatmapTitle) => new TranslatableString(getKey(@"first_place_lost"),
            @"{0} took your #1 on {1}", username, beatmapTitle);

        /// <summary>
        /// "{0} is not available on the server."
        /// </summary>
        public static LocalisableString ModelNotAvailableOnServer(LocalisableString modelName) => new TranslatableString(getKey(@"model_not_available_on_server"),
            @"{0} is not available on the server.", modelName);

        /// <summary>
        /// "Added {0} to your collection "{1}"."
        /// </summary>
        public static LocalisableString CollectionAutoUpdated(LocalisableString maps, string collectionName) => new TranslatableString(getKey(@"collection_auto_updated"), @"Added {0} to your collection ""{1}"".", maps, collectionName);

        /// <summary>
        /// "Beatmap is not available on the server."
        /// </summary>
        public static LocalisableString BeatmapNotAvailableOnServer => new TranslatableString(getKey(@"beatmap_not_available_on_server"), @"Beatmap is not available on the server.");

        /// <summary>
        /// "Score is not available on the server."
        /// </summary>
        public static LocalisableString ScoreNotAvailableOnServer => new TranslatableString(getKey(@"score_not_available_on_server"), @"Score is not available on the server.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
