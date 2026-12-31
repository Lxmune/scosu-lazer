// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using osu.Framework.Allocation;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.Notifications.WebSocket;
using osu.Game.Online.Notifications.WebSocket.Events;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;

namespace osu.Game.Online
{
    /// <summary>
    /// Tells the player about the decisions scosu's server sends them: their map request (<c>map_request_decided</c>),
    /// their weekly report (<c>weekly_report_ready</c>), their restriction appeal (<c>appeal_decided</c>) and their supporter hearts
    /// (<c>supporter_week_settled</c>, <c>supporter_week_at_risk</c>, <c>supporter_expiring</c>).
    /// None of these exist in osu-web. Clicking one opens the matching page of the website.
    /// </summary>
    public partial class ScosuServerNotifier : Component
    {
        public const string MAP_REQUEST_DECIDED = @"map_request_decided";
        public const string WEEKLY_REPORT_READY = @"weekly_report_ready";
        public const string APPEAL_DECIDED = @"appeal_decided";
        public const string SUPPORTER_WEEK_SETTLED = @"supporter_week_settled";
        public const string SUPPORTER_WEEK_AT_RISK = @"supporter_week_at_risk";
        public const string SUPPORTER_EXPIRING = @"supporter_expiring";
        public const string INVITE_COUNTED = @"invite_counted";
        public const string INVITE_REWARD = @"invite_reward";

        /// <summary>
        /// The most hearts a player can have.
        /// </summary>
        private const int max_hearts = 5;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        [BackgroundDependencyLoader]
        private void load()
        {
            api.NotificationsClient.MessageReceived += onMessageReceived;
        }

        private void onMessageReceived(SocketMessage message)
        {
            if (message.Event != @"new")
                return;

            var data = message.Data?.ToObject<NewPrivateNotificationEvent>();
            if (data == null)
                return;

            var parsed = Parse(data);
            if (parsed == null)
                return;

            Schedule(() => notifications?.Post(new ScosuServerNotification(parsed, api.Endpoints.WebsiteUrl)));
        }

        /// <summary>
        /// Reads a server notification, or returns <c>null</c> if it isn't one of the kinds above.
        /// </summary>
        public static ParsedNotification? Parse(NewPrivateNotificationEvent data)
        {
            switch (data.Name)
            {
                case MAP_REQUEST_DECIDED:
                    var request = data.Details?.ToObject<MapRequestDecided>();
                    if (request == null)
                        return null;

                    if (request.Status == @"declined")
                        return new ParsedNotification(ScosuNotificationStrings.MapRequestDeclined(request.Title, request.Reason), FontAwesome.Solid.Times, @"/map-requests?tab=mine");

                    // An accepted request is an approved (sent as "ranked", which it counts as) or loved set, which the game can show itself.
                    if (request.Status is not (@"ranked" or @"loved"))
                        return null;

                    var message = request.Status == @"ranked" ? ScosuNotificationStrings.MapRequestRanked(request.Title) : ScosuNotificationStrings.MapRequestLoved(request.Title);
                    return new ParsedNotification(message, FontAwesome.Solid.CheckCircle, @"/map-requests?tab=mine", (int)data.ObjectId);

                case WEEKLY_REPORT_READY:
                    var report = data.Details?.ToObject<WeeklyReportReady>();
                    if (report == null)
                        return null;

                    return new ParsedNotification(ScosuNotificationStrings.WeeklyReportReady, FontAwesome.Solid.ChartBar, $@"/weekly-reports/{report.WeekStart}");

                case APPEAL_DECIDED:
                    var appeal = data.Details?.ToObject<AppealDecided>();
                    if (appeal == null)
                        return null;

                    return new ParsedNotification(appeal.Status == @"accepted" ? ScosuNotificationStrings.AppealAccepted : ScosuNotificationStrings.AppealDenied(appeal.Reason), FontAwesome.Solid.Gavel, @"/appeal");

                case SUPPORTER_WEEK_SETTLED:
                    var week = data.Details?.ToObject<SupporterWeekSettled>();
                    if (week == null)
                        return null;

                    return new ParsedNotification(SupporterWeekText(week), week.Kept ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart, @"/supporter");

                case SUPPORTER_WEEK_AT_RISK:
                    var risk = data.Details?.ToObject<SupporterWeekAtRisk>();
                    if (risk == null)
                        return null;

                    int heartsIfMissed = Math.Max(risk.Hearts - risk.HeartsAtStake, 0);

                    return new ParsedNotification(risk.DaysLeft <= 1
                        ? ScosuSupporterStrings.NotificationAtRiskToday(heartsIfMissed, max_hearts)
                        : ScosuSupporterStrings.NotificationAtRisk(risk.DaysLeft, heartsIfMissed, max_hearts), FontAwesome.Solid.ExclamationTriangle, @"/supporter");

                case SUPPORTER_EXPIRING:
                    var expiring = data.Details?.ToObject<SupporterExpiring>();
                    if (expiring == null)
                        return null;

                    return new ParsedNotification(expiring.DaysLeft <= 1
                        ? ScosuSupporterStrings.NotificationExpiringTomorrow(expiring.FullDays, expiring.NeededDays)
                        : ScosuSupporterStrings.NotificationExpiring(expiring.DaysLeft, expiring.FullDays, expiring.NeededDays), FontAwesome.Solid.HourglassHalf, @"/supporter");

                case INVITE_COUNTED:
                    var counted = data.Details?.ToObject<InviteCounted>();
                    if (counted == null)
                        return null;

                    return new ParsedNotification(ScosuSupporterStrings.NotificationInviteCounted(counted.Username, counted.Counted, counted.Needed),
                        FontAwesome.Solid.UserPlus, @"/supporter#invite");

                case INVITE_REWARD:
                    var reward = data.Details?.ToObject<InviteReward>();
                    if (reward == null || reward.Friends.Count < 2)
                        return null;

                    return new ParsedNotification(InviteRewardText(reward), FontAwesome.Solid.Gift, @"/supporter#invite");

                default:
                    return null;
            }
        }

        /// <summary>
        /// "Week kept (4/4 full days): 3/5 hearts, +14 days of supporter until 2026-12-28", or the missed week's line.
        /// </summary>
        public static LocalisableString SupporterWeekText(SupporterWeekSettled week)
        {
            if (!week.Kept)
                return ScosuSupporterStrings.NotificationMissed(week.FullDays, week.NeededDays, week.HeartsAfter, max_hearts);

            var kept = week.DaysAdded > 0 && week.SupporterUntil != null
                ? ScosuSupporterStrings.NotificationKeptDays(week.FullDays, week.NeededDays, week.HeartsAfter, max_hearts, week.DaysAdded,
                    week.SupporterUntil.Value.ToString(@"yyyy-MM-dd", CultureInfo.InvariantCulture))
                : ScosuSupporterStrings.NotificationKept(week.FullDays, week.NeededDays, week.HeartsAfter, max_hearts);

            return week.DaysLost > 0
                ? LocalisableString.Interpolate($@"{kept} {ScosuSupporterStrings.NotificationDaysLost(week.DaysLost)}")
                : kept;
        }

        /// <summary>
        /// scosu: formats an <c>invite_reward</c> notification, distinguishing rewards held for admin confirmation from granted ones.
        /// </summary>
        public static LocalisableString InviteRewardText(InviteReward reward)
        {
            string first = reward.Friends[0];
            string second = reward.Friends[1];

            if (reward.Held)
                return ScosuSupporterStrings.NotificationInviteRewardHeld(first, second, reward.Days);

            if (reward.Until != null)
                return ScosuSupporterStrings.NotificationInviteReward(first, second, reward.Days, reward.Until.Value.ToUniversalTime().ToString(@"yyyy-MM-dd", CultureInfo.InvariantCulture));

            return ScosuSupporterStrings.NotificationInviteRewardNoUntil(first, second, reward.Days);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (api.IsNotNull())
                api.NotificationsClient.MessageReceived -= onMessageReceived;
        }

        /// <param name="Text">What the notification says.</param>
        /// <param name="Icon">Its icon.</param>
        /// <param name="WebsitePath">The page of the website a click opens, relative to its address.</param>
        /// <param name="BeatmapSetId">If set, a click shows this beatmap set in the game instead.</param>
        public record ParsedNotification(LocalisableString Text, IconUsage Icon, string WebsitePath, int? BeatmapSetId = null);

        public class MapRequestDecided
        {
            [JsonProperty("title")]
            public string Title { get; set; } = string.Empty;

            /// <summary>
            /// <c>ranked</c>, <c>loved</c> or <c>declined</c>.
            /// </summary>
            [JsonProperty("status")]
            public string Status { get; set; } = string.Empty;

            [JsonProperty("reason")]
            public string Reason { get; set; } = string.Empty;

            [JsonProperty("request_id")]
            public int RequestId { get; set; }
        }

        public class WeeklyReportReady
        {
            /// <summary>
            /// The Monday of the report's week, as <c>yyyy-MM-dd</c>.
            /// </summary>
            [JsonProperty("week_start")]
            public string WeekStart { get; set; } = string.Empty;
        }

        public class SupporterWeekSettled
        {
            [JsonProperty("week_start")]
            public string WeekStart { get; set; } = string.Empty;

            [JsonProperty("full_days")]
            public int FullDays { get; set; }

            [JsonProperty("needed_days")]
            public int NeededDays { get; set; }

            [JsonProperty("kept")]
            public bool Kept { get; set; }

            [JsonProperty("hearts_before")]
            public int HeartsBefore { get; set; }

            [JsonProperty("hearts_after")]
            public int HeartsAfter { get; set; }

            [JsonProperty("days_added")]
            public int DaysAdded { get; set; }

            /// <summary>
            /// Days over the 35-day ceiling, lost.
            /// </summary>
            [JsonProperty("days_lost")]
            public int DaysLost { get; set; }

            /// <summary>
            /// The end of the earned supporter time (UTC); <c>null</c> when none is left.
            /// </summary>
            [JsonProperty("supporter_until")]
            public DateTimeOffset? SupporterUntil { get; set; }
        }

        public class SupporterWeekAtRisk
        {
            [JsonProperty("full_days")]
            public int FullDays { get; set; }

            [JsonProperty("needed_days")]
            public int NeededDays { get; set; }

            /// <summary>
            /// Days left in the week, today included: every one must be full.
            /// </summary>
            [JsonProperty("days_left")]
            public int DaysLeft { get; set; }

            [JsonProperty("hearts")]
            public int Hearts { get; set; }

            [JsonProperty("hearts_at_stake")]
            public int HeartsAtStake { get; set; }
        }

        public class SupporterExpiring
        {
            [JsonProperty("supporter_until")]
            public DateTimeOffset SupporterUntil { get; set; }

            [JsonProperty("days_left")]
            public int DaysLeft { get; set; }

            [JsonProperty("full_days")]
            public int FullDays { get; set; }

            [JsonProperty("needed_days")]
            public int NeededDays { get; set; }

            [JsonProperty("hearts")]
            public int Hearts { get; set; }
        }

        public class AppealDecided
        {
            [JsonProperty("appeal_id")]
            public int AppealId { get; set; }

            /// <summary>
            /// <c>accepted</c> or <c>denied</c>.
            /// </summary>
            [JsonProperty("status")]
            public string Status { get; set; } = string.Empty;

            /// <summary>
            /// The staff's reply.
            /// </summary>
            [JsonProperty("reason")]
            public string Reason { get; set; } = string.Empty;
        }

        public class InviteCounted
        {
            [JsonProperty("username")]
            public string Username { get; set; } = string.Empty;

            [JsonProperty("counted")]
            public int Counted { get; set; }

            [JsonProperty("needed")]
            public int Needed { get; set; }
        }

        public class InviteReward
        {
            [JsonProperty("friends")]
            public List<string> Friends { get; set; } = new List<string>();

            [JsonProperty("days")]
            public int Days { get; set; }

            [JsonProperty("held")]
            public bool Held { get; set; }

            /// <summary>
            /// When the player's supporter time ends counting the bank; <c>null</c> if held.
            /// </summary>
            [JsonProperty("until")]
            public DateTimeOffset? Until { get; set; }
        }

        public partial class ScosuServerNotification : SimpleNotification
        {
            private readonly ParsedNotification parsed;
            private readonly string websiteUrl;

            public ScosuServerNotification(ParsedNotification parsed, string websiteUrl)
            {
                this.parsed = parsed;
                this.websiteUrl = websiteUrl;

                Text = parsed.Text;
            }

            [BackgroundDependencyLoader]
            private void load(OsuGame? game, INotificationOverlay notificationOverlay)
            {
                Icon = parsed.Icon;

                Activated = () =>
                {
                    notificationOverlay.Hide();

                    if (parsed.BeatmapSetId is int setId)
                        game?.ShowBeatmapSet(setId);
                    else
                        game?.ShowWebsite($@"{websiteUrl}{parsed.WebsitePath}");

                    return true;
                };
            }
        }
    }
}
