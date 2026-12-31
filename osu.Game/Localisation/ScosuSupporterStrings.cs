// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// scosu: strings of the supporter hearts (supporter time earned with daily tasks), in the hub's tasks tile and the server's notifications.
    /// </summary>
    public static class ScosuSupporterStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuSupporter";

        /// <summary>
        /// "scosu supporter"
        /// </summary>
        public static LocalisableString Name => new TranslatableString(getKey(@"name"), @"scosu supporter");

        /// <summary>
        /// "{0}/{1} full days"
        /// </summary>
        public static LocalisableString FullDays(int full, int needed) => new TranslatableString(getKey(@"full_days"), @"{0}/{1} full days", full, needed);

        /// <summary>
        /// "Week kept"
        /// </summary>
        public static LocalisableString WeekSecured => new TranslatableString(getKey(@"week_secured"), @"Week kept");

        /// <summary>
        /// "Week at risk"
        /// </summary>
        public static LocalisableString WeekAtRisk => new TranslatableString(getKey(@"week_at_risk"), @"Week at risk");

        /// <summary>
        /// "Week lost"
        /// </summary>
        public static LocalisableString WeekLost => new TranslatableString(getKey(@"week_lost"), @"Week lost");

        /// <summary>
        /// "1 day of supporter"
        /// </summary>
        public static LocalisableString OneDayLeft => new TranslatableString(getKey(@"one_day_left"), @"1 day of supporter");

        /// <summary>
        /// "{0} days of supporter"
        /// </summary>
        public static LocalisableString DaysLeft(int days) => new TranslatableString(getKey(@"days_left"), @"{0} days of supporter", days);

        /// <summary>
        /// "Supporter tag"
        /// </summary>
        public static LocalisableString Tag => new TranslatableString(getKey(@"tag"), @"Supporter tag");

        /// <summary>
        /// "No supporter time yet"
        /// </summary>
        public static LocalisableString NoTime => new TranslatableString(getKey(@"no_time"), @"No supporter time yet");

        /// <summary>
        /// "At risk · {0}/{1} full days"
        /// </summary>
        public static LocalisableString AtRiskShort(int full, int needed) => new TranslatableString(getKey(@"at_risk_short"), @"At risk · {0}/{1} full days", full, needed);

        /// <summary>
        /// "Kept · +{0} days"
        /// </summary>
        public static LocalisableString KeptShort(int days) => new TranslatableString(getKey(@"kept_short"), @"Kept · +{0} days", days);

        /// <summary>
        /// "1 day left"
        /// </summary>
        public static LocalisableString OneDayLeftShort => new TranslatableString(getKey(@"one_day_left_short"), @"1 day left");

        /// <summary>
        /// "{0} days left"
        /// </summary>
        public static LocalisableString DaysLeftShort(int days) => new TranslatableString(getKey(@"days_left_short"), @"{0} days left", days);

        /// <summary>
        /// "Level {0} of {1}"
        /// </summary>
        public static LocalisableString Level(int hearts, int max) => new TranslatableString(getKey(@"level"), @"Level {0} of {1}", hearts, max);

        /// <summary>
        /// "days left"
        /// </summary>
        public static LocalisableString DaysLeftUnit => new TranslatableString(getKey(@"days_left_unit"), @"days left");

        /// <summary>
        /// "day left"
        /// </summary>
        public static LocalisableString DayLeftUnit => new TranslatableString(getKey(@"day_left_unit"), @"day left");

        /// <summary>
        /// "{0}-day max"
        /// </summary>
        public static LocalisableString CeilingShort(int ceiling) => new TranslatableString(getKey(@"ceiling_short"), @"{0}-day max", ceiling);

        /// <summary>
        /// "TODAY'S DAILY TASKS"
        /// </summary>
        public static LocalisableString TodaysTasks => new TranslatableString(getKey(@"todays_tasks"), @"TODAY'S DAILY TASKS");

        /// <summary>
        /// "{0}/{1} done"
        /// </summary>
        public static LocalisableString TasksDone(int done, int total) => new TranslatableString(getKey(@"tasks_done"), @"{0}/{1} done", done, total);

        /// <summary>
        /// "Do them all to make today a full day. New tasks in {0}."
        /// </summary>
        public static LocalisableString TasksResetIn(LocalisableString left) => new TranslatableString(getKey(@"tasks_reset_in"),
            @"Do them all to make today a full day. New tasks in {0}.", left);

        /// <summary>
        /// "Today is a full day. New tasks in {0}."
        /// </summary>
        public static LocalisableString TasksFullDay(LocalisableString left) => new TranslatableString(getKey(@"tasks_full_day"), @"Today is a full day. New tasks in {0}.", left);

        /// <summary>
        /// "TODAY"
        /// </summary>
        public static LocalisableString TimelineToday => new TranslatableString(getKey(@"timeline_today"), @"TODAY");

        /// <summary>
        /// "MONDAY"
        /// </summary>
        public static LocalisableString TimelineMonday => new TranslatableString(getKey(@"timeline_monday"), @"MONDAY");

        /// <summary>
        /// "Do {0} of the {1} daily tasks to make today a full day."
        /// </summary>
        public static LocalisableString RuleToday(int goal, int total) => new TranslatableString(getKey(@"rule_today"), @"Do {0} of the {1} daily tasks to make today a full day.", goal, total);

        /// <summary>
        /// "Today counts as a full day."
        /// </summary>
        public static LocalisableString RuleTodayDone => new TranslatableString(getKey(@"rule_today_done"), @"Today counts as a full day.");

        /// <summary>
        /// "{0} full days from Monday to Sunday (UTC) keep the week."
        /// </summary>
        public static LocalisableString RuleWeek(int needed) => new TranslatableString(getKey(@"rule_week"), @"{0} full days from Monday to Sunday (UTC) keep the week.", needed);

        /// <summary>
        /// "A kept week adds a heart and supporter time for your level. A missed week takes 2 hearts."
        /// </summary>
        public static LocalisableString RuleMonday => new TranslatableString(getKey(@"rule_monday"), @"A kept week adds a heart and supporter time for your level. A missed week takes 2 hearts.");

        /// <summary>
        /// "in {0}"
        /// </summary>
        public static LocalisableString MondayIn(LocalisableString left) => new TranslatableString(getKey(@"monday_in"), @"in {0}", left);

        /// <summary>
        /// "New tasks in {0}"
        /// </summary>
        public static LocalisableString NewTasksIn(LocalisableString left) => new TranslatableString(getKey(@"new_tasks_in"), @"New tasks in {0}", left);

        /// <summary>
        /// "Full day"
        /// </summary>
        public static LocalisableString FullDay => new TranslatableString(getKey(@"full_day"), @"Full day");

        /// <summary>
        /// "Supporter hearts"
        /// </summary>
        public static LocalisableString Title => new TranslatableString(getKey(@"title"), @"Supporter hearts");

        /// <summary>
        /// "THIS WEEK"
        /// </summary>
        public static LocalisableString ThisWeek => new TranslatableString(getKey(@"this_week"), @"THIS WEEK");

        /// <summary>
        /// "SUPPORTER TIME PER KEPT WEEK"
        /// </summary>
        public static LocalisableString RewardsTitle => new TranslatableString(getKey(@"rewards_title"), @"SUPPORTER TIME PER KEPT WEEK");

        /// <summary>
        /// "Kept. On Monday: {0}/{1} hearts and +{2} days."
        /// </summary>
        public static LocalisableString StatusKept(int hearts, int max, int days) => new TranslatableString(getKey(@"status_kept"),
            @"Kept. On Monday: {0}/{1} hearts and +{2} days.", hearts, max, days);

        /// <summary>
        /// "Kept. On Monday: {0}/{1} hearts."
        /// </summary>
        public static LocalisableString StatusKeptNoDays(int hearts, int max) => new TranslatableString(getKey(@"status_kept_no_days"), @"Kept. On Monday: {0}/{1} hearts.", hearts, max);

        /// <summary>
        /// "{0} more full days needed, {1} days left to make them."
        /// </summary>
        public static LocalisableString StatusOnTrack(int more, int available) => new TranslatableString(getKey(@"status_on_track"),
            @"{0} more full days needed, {1} days left to make them.", more, available);

        /// <summary>
        /// "At risk: every day left has to be full ({0} more)."
        /// </summary>
        public static LocalisableString StatusAtRisk(int more) => new TranslatableString(getKey(@"status_at_risk"), @"At risk: every day left has to be full ({0} more).", more);

        /// <summary>
        /// "At risk: make today a full day to keep the week."
        /// </summary>
        public static LocalisableString StatusAtRiskToday => new TranslatableString(getKey(@"status_at_risk_today"), @"At risk: make today a full day to keep the week.");

        /// <summary>
        /// "Lost. On Monday: {0}/{1} hearts."
        /// </summary>
        public static LocalisableString StatusLost(int hearts, int max) => new TranslatableString(getKey(@"status_lost"), @"Lost. On Monday: {0}/{1} hearts.", hearts, max);

        /// <summary>
        /// "Keep it"
        /// </summary>
        public static LocalisableString KeepIt => new TranslatableString(getKey(@"keep_it"), @"Keep it");

        /// <summary>
        /// "Miss it"
        /// </summary>
        public static LocalisableString MissIt => new TranslatableString(getKey(@"miss_it"), @"Miss it");

        /// <summary>
        /// "+{0} days"
        /// </summary>
        public static LocalisableString PlusDays(int days) => new TranslatableString(getKey(@"plus_days"), @"+{0} days", days);

        /// <summary>
        /// "{0}d"
        /// </summary>
        public static LocalisableString DaysShort(int days) => new TranslatableString(getKey(@"days_short"), @"{0}d", days);

        /// <summary>
        /// "{0} days over the {1}-day ceiling would be lost."
        /// </summary>
        public static LocalisableString OverCeiling(int days, int ceiling) => new TranslatableString(getKey(@"over_ceiling"), @"{0} days over the {1}-day ceiling would be lost.", days, ceiling);

        /// <summary>
        /// "until {0}"
        /// </summary>
        public static LocalisableString Until(LocalisableString date) => new TranslatableString(getKey(@"until"), @"until {0}", date);

        /// <summary>
        /// "A full day: every daily task done. {0} full days keep a week (Monday to Monday, UTC): +1 heart, a missed week takes 2. Supporter time never goes past {1} days."
        /// </summary>
        public static LocalisableString Rules(int needed, int ceiling) => new TranslatableString(getKey(@"rules"),
            @"A full day: every daily task done. {0} full days keep a week (Monday to Monday, UTC): +1 heart, a missed week takes 2. Supporter time never goes past {1} days.",
            needed, ceiling);

        /// <summary>
        /// "Week kept ({0}/{1} full days): {2}/{3} hearts"
        /// </summary>
        public static LocalisableString NotificationKept(int full, int needed, int hearts, int max) => new TranslatableString(getKey(@"notification_kept"),
            @"Week kept ({0}/{1} full days): {2}/{3} hearts", full, needed, hearts, max);

        /// <summary>
        /// "Week kept ({0}/{1} full days): {2}/{3} hearts, +{4} days of supporter until {5}"
        /// </summary>
        public static LocalisableString NotificationKeptDays(int full, int needed, int hearts, int max, int days, string until) => new TranslatableString(
            getKey(@"notification_kept_days"), @"Week kept ({0}/{1} full days): {2}/{3} hearts, +{4} days of supporter until {5}", full, needed, hearts, max, days, until);

        /// <summary>
        /// "{0} days over the 35-day ceiling were lost."
        /// </summary>
        public static LocalisableString NotificationDaysLost(int days) => new TranslatableString(getKey(@"notification_days_lost"), @"{0} days over the 35-day ceiling were lost.", days);

        /// <summary>
        /// "Week missed ({0}/{1} full days): {2}/{3} hearts"
        /// </summary>
        public static LocalisableString NotificationMissed(int full, int needed, int hearts, int max) => new TranslatableString(getKey(@"notification_missed"),
            @"Week missed ({0}/{1} full days): {2}/{3} hearts", full, needed, hearts, max);

        /// <summary>
        /// "Make today a full day of daily tasks to keep your week, or drop to {0}/{1} hearts."
        /// </summary>
        public static LocalisableString NotificationAtRiskToday(int hearts, int max) => new TranslatableString(getKey(@"notification_at_risk_today"),
            @"Make today a full day of daily tasks to keep your week, or drop to {0}/{1} hearts.", hearts, max);

        /// <summary>
        /// "Make each of the next {0} days a full day of daily tasks to keep your week, or drop to {1}/{2} hearts."
        /// </summary>
        public static LocalisableString NotificationAtRisk(int days, int hearts, int max) => new TranslatableString(getKey(@"notification_at_risk"),
            @"Make each of the next {0} days a full day of daily tasks to keep your week, or drop to {1}/{2} hearts.", days, hearts, max);

        /// <summary>
        /// "Your supporter ends in {0} days. Keep this week ({1}/{2} full days) to extend it."
        /// </summary>
        public static LocalisableString NotificationExpiring(int days, int full, int needed) => new TranslatableString(getKey(@"notification_expiring"),
            @"Your supporter ends in {0} days. Keep this week ({1}/{2} full days) to extend it.", days, full, needed);

        /// <summary>
        /// "Your supporter ends tomorrow. Keep this week ({0}/{1} full days) to extend it."
        /// </summary>
        public static LocalisableString NotificationExpiringTomorrow(int full, int needed) => new TranslatableString(getKey(@"notification_expiring_tomorrow"),
            @"Your supporter ends tomorrow. Keep this week ({0}/{1} full days) to extend it.", full, needed);

        /// <summary>
        /// "Invite friends · {0}/{1}"
        /// </summary>
        public static LocalisableString InviteFoot(int counted, int needed) => new TranslatableString(getKey(@"invite_foot"), @"Invite friends · {0}/{1}", counted, needed);

        /// <summary>
        /// "Invite friends"
        /// </summary>
        public static LocalisableString InviteTitle => new TranslatableString(getKey(@"invite_title"), @"Invite friends");

        /// <summary>
        /// "{0}/{1} friends"
        /// </summary>
        public static LocalisableString InviteProgress(int counted, int needed) => new TranslatableString(getKey(@"invite_progress"), @"{0}/{1} friends", counted, needed);

        /// <summary>
        /// "{0} friends who pass a map on {1} different days: +{2} days of supporter. Click the tile to copy your invite link."
        /// </summary>
        public static LocalisableString InviteRule(int friends, int days, int reward) => new TranslatableString(getKey(@"invite_rule"),
            @"{0} friends who pass a map on {1} different days: +{2} days of supporter. Click the tile to copy your invite link.", friends, days, reward);

        /// <summary>
        /// "Invite link copied"
        /// </summary>
        public static LocalisableString InviteCopied => new TranslatableString(getKey(@"invite_copied"), @"Invite link copied");

        /// <summary>
        /// "Counts"
        /// </summary>
        public static LocalisableString InviteCounted => new TranslatableString(getKey(@"invite_counted"), @"Counts");

        /// <summary>
        /// "{0}/{1} days"
        /// </summary>
        public static LocalisableString InviteDays(int days, int needed) => new TranslatableString(getKey(@"invite_days"), @"{0}/{1} days", days, needed);

        /// <summary>
        /// "Email not verified"
        /// </summary>
        public static LocalisableString InviteEmail => new TranslatableString(getKey(@"invite_email"), @"Email not verified");

        /// <summary>
        /// "Being checked"
        /// </summary>
        public static LocalisableString InviteChecking => new TranslatableString(getKey(@"invite_checking"), @"Being checked");

        /// <summary>
        /// "No one joined with your link yet. Click the tile to copy it."
        /// </summary>
        public static LocalisableString InviteNone => new TranslatableString(getKey(@"invite_none"), @"No one joined with your link yet. Click the tile to copy it.");

        /// <summary>
        /// "{0} supporter days saved for later"
        /// </summary>
        public static LocalisableString InviteBanked(int days) => new TranslatableString(getKey(@"invite_banked"), @"{0} supporter days saved for later", days);

        /// <summary>
        /// "{0} now counts for your invite reward ({1}/{2})"
        /// </summary>
        public static LocalisableString NotificationInviteCounted(string name, int counted, int needed) => new TranslatableString(getKey(@"notification_invite_counted"),
            @"{0} now counts for your invite reward ({1}/{2})", name, counted, needed);

        /// <summary>
        /// "{0} and {1} both count: +{2} days of supporter until {3}"
        /// </summary>
        public static LocalisableString NotificationInviteReward(string first, string second, int days, string until) => new TranslatableString(getKey(@"notification_invite_reward"),
            @"{0} and {1} both count: +{2} days of supporter until {3}", first, second, days, until);

        /// <summary>
        /// "{0} and {1} both count: +{2} days of supporter"
        /// </summary>
        public static LocalisableString NotificationInviteRewardNoUntil(string first, string second, int days) => new TranslatableString(getKey(@"notification_invite_reward_no_until"),
            @"{0} and {1} both count: +{2} days of supporter", first, second, days);

        /// <summary>
        /// "{0} and {1} both count: +{2} days of supporter will be added once an admin confirms it."
        /// </summary>
        public static LocalisableString NotificationInviteRewardHeld(string first, string second, int days) => new TranslatableString(getKey(@"notification_invite_reward_held"),
            @"{0} and {1} both count: +{2} days of supporter will be added once an admin confirms it.", first, second, days);

        /// <summary>
        /// "Invited by (optional)"
        /// </summary>
        public static LocalisableString InvitedByPlaceholder => new TranslatableString(getKey(@"invited_by_placeholder"), @"Invited by (optional)");

        /// <summary>
        /// "The player who told you about scosu, if someone did."
        /// </summary>
        public static LocalisableString InvitedByDescription => new TranslatableString(getKey(@"invited_by_description"), @"The player who told you about scosu, if someone did.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
