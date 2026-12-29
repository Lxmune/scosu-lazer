// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// Strings of the main menu hub's tiles and bar.
    /// </summary>
    public static class MenuHubStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuMenuHub";

        /// <summary>
        /// "Score gained"
        /// </summary>
        public static LocalisableString ScoreGained => new TranslatableString(getKey(@"score_gained"), @"Score gained");

        /// <summary>
        /// "global rank"
        /// </summary>
        public static LocalisableString GlobalRank => new TranslatableString(getKey(@"global_rank"), @"global rank");

        /// <summary>
        /// "Log in to see your score"
        /// </summary>
        public static LocalisableString LogInForScore => new TranslatableString(getKey(@"log_in_for_score"), @"Log in to see your score");

        /// <summary>
        /// "Your score isn't available right now"
        /// </summary>
        public static LocalisableString ScoreUnavailable => new TranslatableString(getKey(@"score_unavailable"), @"Your score isn't available right now");

        /// <summary>
        /// "Daily challenge"
        /// </summary>
        public static LocalisableString DailyChallenge => new TranslatableString(getKey(@"daily_challenge"), @"Daily challenge");

        /// <summary>
        /// "No daily challenge today"
        /// </summary>
        public static LocalisableString NoDailyChallenge => new TranslatableString(getKey(@"no_daily_challenge"), @"No daily challenge today");

        /// <summary>
        /// "Today's challenge"
        /// </summary>
        public static LocalisableString TodaysChallenge => new TranslatableString(getKey(@"todays_challenge"), @"Today's challenge");

        /// <summary>
        /// "Ends in {0}"
        /// </summary>
        public static LocalisableString EndsInTime(LocalisableString time) => new TranslatableString(getKey(@"ends_in_time"), @"Ends in {0}", time);

        /// <summary>
        /// "Friends"
        /// </summary>
        public static LocalisableString Friends => new TranslatableString(getKey(@"friends"), @"Friends");

        /// <summary>
        /// "{0} of {1} online"
        /// </summary>
        public static LocalisableString FriendsOnline(string online, string total) => new TranslatableString(getKey(@"friends_online"), @"{0} of {1} online", online, total);

        /// <summary>
        /// "Log in to see your friends"
        /// </summary>
        public static LocalisableString LogInForFriends => new TranslatableString(getKey(@"log_in_for_friends"), @"Log in to see your friends");

        /// <summary>
        /// "No friends added yet"
        /// </summary>
        public static LocalisableString NoFriends => new TranslatableString(getKey(@"no_friends"), @"No friends added yet");

        /// <summary>
        /// "Open friends"
        /// </summary>
        public static LocalisableString OpenFriends => new TranslatableString(getKey(@"open_friends"), @"Open friends");

        /// <summary>
        /// "Weekly report"
        /// </summary>
        public static LocalisableString WeeklyReport => new TranslatableString(getKey(@"weekly_report"), @"Weekly report");

        /// <summary>
        /// "Your week is ready"
        /// </summary>
        public static LocalisableString WeekIsReady => new TranslatableString(getKey(@"week_is_ready"), @"Your week is ready");

        /// <summary>
        /// "Read it on the website"
        /// </summary>
        public static LocalisableString ReadOnWebsite => new TranslatableString(getKey(@"read_on_website"), @"Read it on the website");

        /// <summary>
        /// "Log in to see your weekly report"
        /// </summary>
        public static LocalisableString LogInForReport => new TranslatableString(getKey(@"log_in_for_report"), @"Log in to see your weekly report");

        /// <summary>
        /// "No weekly report yet"
        /// </summary>
        public static LocalisableString NoReport => new TranslatableString(getKey(@"no_report"), @"No weekly report yet");

        /// <summary>
        /// "Smart pick"
        /// </summary>
        public static LocalisableString SmartPick => new TranslatableString(getKey(@"smart_pick"), @"Smart pick");

        /// <summary>
        /// "Smart picks"
        /// </summary>
        public static LocalisableString SmartPicks => new TranslatableString(getKey(@"smart_picks"), @"Smart picks");

        /// <summary>
        /// "News"
        /// </summary>
        public static LocalisableString News => new TranslatableString(getKey(@"news"), @"News");

        /// <summary>
        /// "No news right now"
        /// </summary>
        public static LocalisableString NoNews => new TranslatableString(getKey(@"no_news"), @"No news right now");

        /// <summary>
        /// "Read"
        /// </summary>
        public static LocalisableString Read => new TranslatableString(getKey(@"read"), @"Read");

        /// <summary>
        /// "First goal: {0}"
        /// </summary>
        public static LocalisableString FirstGoal(string goal) => new TranslatableString(getKey(@"first_goal"), @"First goal: {0}", goal);

        /// <summary>
        /// "{0} starts in {1}"
        /// </summary>
        public static LocalisableString EventStartsIn(LocalisableString name, string time) => new TranslatableString(getKey(@"event_starts_in"), @"{0} starts in {1}", name, time);

        /// <summary>
        /// "{0} ends in {1}"
        /// </summary>
        public static LocalisableString EventEndsIn(string name, string time) => new TranslatableString(getKey(@"event_ends_in"), @"{0} ends in {1}", name, time);

        /// <summary>
        /// "Online now"
        /// </summary>
        public static LocalisableString OnlineNow => new TranslatableString(getKey(@"online_now"), @"Online now");

        /// <summary>
        /// "{0} online"
        /// </summary>
        public static LocalisableString OnlineCount(string count) => new TranslatableString(getKey(@"online_count"), @"{0} online", count);

        /// <summary>
        /// "Log in to see who's online"
        /// </summary>
        public static LocalisableString LogInForOnline => new TranslatableString(getKey(@"log_in_for_online"), @"Log in to see who's online");

        /// <summary>
        /// "Can't see who's online right now"
        /// </summary>
        public static LocalisableString OnlineUnavailable => new TranslatableString(getKey(@"online_unavailable"), @"Can't see who's online right now");

        /// <summary>
        /// "You"
        /// </summary>
        public static LocalisableString OnlineYou => new TranslatableString(getKey(@"online_you"), @"You");

        /// <summary>
        /// "Online"
        /// </summary>
        public static LocalisableString OnlineIdle => new TranslatableString(getKey(@"online_idle"), @"Online");

        /// <summary>
        /// "Friend"
        /// </summary>
        public static LocalisableString OnlineFriend => new TranslatableString(getKey(@"online_friend"), @"Friend");

        /// <summary>
        /// "Log in to see your supporter hearts"
        /// </summary>
        public static LocalisableString LogInForSupporter => new TranslatableString(getKey(@"log_in_for_supporter"), @"Log in to see your supporter hearts");

        /// <summary>
        /// "Supporter hearts aren't available right now"
        /// </summary>
        public static LocalisableString SupporterUnavailable => new TranslatableString(getKey(@"supporter_unavailable"), @"Supporter hearts aren't available right now");

        /// <summary>
        /// "On scosu now"
        /// </summary>
        public static LocalisableString OnScosuNow => new TranslatableString(getKey(@"on_scosu_now"), @"On scosu now");

        /// <summary>
        /// "{0} on scosu now"
        /// </summary>
        public static LocalisableString OnScosuNowCount(string count) => new TranslatableString(getKey(@"on_scosu_now_count"), @"{0} on scosu now", count);

        /// <summary>
        /// "back up"
        /// </summary>
        public static LocalisableString BackUp => new TranslatableString(getKey(@"back_up"), @"back up");

        /// <summary>
        /// "multiplayer"
        /// </summary>
        public static LocalisableString Multiplayer => new TranslatableString(getKey(@"multiplayer"), @"multiplayer");

        /// <summary>
        /// "daily"
        /// </summary>
        public static LocalisableString Daily => new TranslatableString(getKey(@"daily"), @"daily");

        /// <summary>
        /// "starts in {0}"
        /// </summary>
        public static LocalisableString StartsIn(LocalisableString time) => new TranslatableString(getKey(@"starts_in"), @"starts in {0}", time);

        /// <summary>
        /// "ends in {0}"
        /// </summary>
        public static LocalisableString EndsInLower(LocalisableString time) => new TranslatableString(getKey(@"ends_in_lower"), @"ends in {0}", time);

        /// <summary>
        /// "Friends: {0} of {1} online"
        /// </summary>
        public static LocalisableString FriendsLine(string online, string total) => new TranslatableString(getKey(@"friends_line"), @"Friends: {0} of {1} online", online, total);

        /// <summary>
        /// "{0} online"
        /// </summary>
        public static LocalisableString Online(string count) => new TranslatableString(getKey(@"online"), @"{0} online", count);

        /// <summary>
        /// "Play count"
        /// </summary>
        public static LocalisableString PlayCount => new TranslatableString(getKey(@"play_count"), @"Play count");

        /// <summary>
        /// "plays"
        /// </summary>
        public static LocalisableString PlaysTotal => new TranslatableString(getKey(@"plays_total"), @"plays");

        /// <summary>
        /// "Accuracy"
        /// </summary>
        public static LocalisableString Accuracy => new TranslatableString(getKey(@"accuracy"), @"Accuracy");

        /// <summary>
        /// "Country rank"
        /// </summary>
        public static LocalisableString CountryRank => new TranslatableString(getKey(@"country_rank"), @"Country rank");

        /// <summary>
        /// "Best play"
        /// </summary>
        public static LocalisableString BestPlay => new TranslatableString(getKey(@"best_play"), @"Best play");

        /// <summary>
        /// "Recent plays"
        /// </summary>
        public static LocalisableString RecentPlays => new TranslatableString(getKey(@"recent_plays"), @"Recent plays");

        /// <summary>
        /// "Medals"
        /// </summary>
        public static LocalisableString Medals => new TranslatableString(getKey(@"medals"), @"Medals");

        /// <summary>
        /// "medals"
        /// </summary>
        public static LocalisableString MedalsCount => new TranslatableString(getKey(@"medals_count"), @"medals");

        /// <summary>
        /// "Log in to see your profile"
        /// </summary>
        public static LocalisableString LogInForProfile => new TranslatableString(getKey(@"log_in_for_profile"), @"Log in to see your profile");

        /// <summary>
        /// "Your profile isn't available right now"
        /// </summary>
        public static LocalisableString ProfileUnavailable => new TranslatableString(getKey(@"profile_unavailable"), @"Your profile isn't available right now");

        /// <summary>
        /// "No best play yet"
        /// </summary>
        public static LocalisableString NoBest => new TranslatableString(getKey(@"no_best"), @"No best play yet");

        /// <summary>
        /// "No recent plays"
        /// </summary>
        public static LocalisableString NoRecent => new TranslatableString(getKey(@"no_recent"), @"No recent plays");

        /// <summary>
        /// "No medals yet"
        /// </summary>
        public static LocalisableString NoMedals => new TranslatableString(getKey(@"no_medals"), @"No medals yet");

        /// <summary>
        /// "No country rank yet"
        /// </summary>
        public static LocalisableString NoCountryRank => new TranslatableString(getKey(@"no_country_rank"), @"No country rank yet");

        /// <summary>
        /// "Open the beatmap"
        /// </summary>
        public static LocalisableString OpenBeatmap => new TranslatableString(getKey(@"open_beatmap"), @"Open the beatmap");

        /// <summary>
        /// "No plays yet"
        /// </summary>
        public static LocalisableString NoPlays => new TranslatableString(getKey(@"no_plays"), @"No plays yet");

        /// <summary>
        /// "{0} this month"
        /// </summary>
        public static LocalisableString ThisMonthPlays(string count) => new TranslatableString(getKey(@"this_month_plays"), @"{0} this month", count);

        /// <summary>
        /// "{0} in 30 days"
        /// </summary>
        public static LocalisableString RankChange(string change) => new TranslatableString(getKey(@"rank_change"), @"{0} in 30 days", change);

        /// <summary>
        /// "Latest: {0}"
        /// </summary>
        public static LocalisableString LatestMedal(LocalisableString date) => new TranslatableString(getKey(@"latest_medal"), @"Latest: {0}", date);

        /// <summary>
        /// "Average {0} over your last {1} plays"
        /// </summary>
        public static LocalisableString RecentAverage(string accuracy, string count) => new TranslatableString(getKey(@"recent_average"), @"Average {0} over your last {1} plays", accuracy, count);

        /// <summary>
        /// "avg. grade"
        /// </summary>
        public static LocalisableString AverageGrade => new TranslatableString(getKey(@"average_grade"), @"avg. grade");

        /// <summary>
        /// "Total score"
        /// </summary>
        public static LocalisableString TotalScore => new TranslatableString(getKey(@"total_score"), @"Total score");

        /// <summary>
        /// "{0} days"
        /// </summary>
        public static LocalisableString ScoreHistoryDays(int days) => new TranslatableString(getKey(@"score_history_days"), @"{0} days", days);

        /// <summary>
        /// "{0} UTC · +{1}"
        /// </summary>
        public static LocalisableString ScoreHistoryPoint(LocalisableString date, LocalisableString score) => new TranslatableString(getKey(@"score_history_point"), @"{0} UTC · +{1}", date, score);

        /// <summary>
        /// "Browse online players"
        /// </summary>
        public static LocalisableString BrowseOnline => new TranslatableString(getKey(@"browse_online"), @"Browse online players");

        /// <summary>
        /// "Join"
        /// </summary>
        public static LocalisableString Join => new TranslatableString(getKey(@"join"), @"Join");

        /// <summary>
        /// "Personal progress"
        /// </summary>
        public static LocalisableString PersonalProgress => new TranslatableString(getKey(@"personal_progress"), @"Personal progress");

        /// <summary>
        /// "Personal best"
        /// </summary>
        public static LocalisableString PersonalBest => new TranslatableString(getKey(@"personal_best"), @"Personal best");

        /// <summary>
        /// "Result"
        /// </summary>
        public static LocalisableString Result => new TranslatableString(getKey(@"result"), @"Result");

        /// <summary>
        /// "Retry"
        /// </summary>
        public static LocalisableString Retry => new TranslatableString(getKey(@"retry"), @"Retry");

        /// <summary>
        /// "{0} misses"
        /// </summary>
        public static LocalisableString Misses(int count) => new TranslatableString(getKey(@"misses"), @"{0} misses", count);

        /// <summary>
        /// "{0} / {1} objectives complete"
        /// </summary>
        public static LocalisableString EventProgress(int completed, int total) => new TranslatableString(getKey(@"event_progress"), @"{0} / {1} objectives complete", completed, total);

        /// <summary>
        /// "Continue event"
        /// </summary>
        public static LocalisableString ContinueEvent => new TranslatableString(getKey(@"continue_event"), @"Continue event");

        /// <summary>
        /// "Event details"
        /// </summary>
        public static LocalisableString EventDetails => new TranslatableString(getKey(@"event_details"), @"Event details");

        /// <summary>
        /// "View results"
        /// </summary>
        public static LocalisableString EventResults => new TranslatableString(getKey(@"event_results"), @"View results");

        /// <summary>
        /// "Standings"
        /// </summary>
        public static LocalisableString Standings => new TranslatableString(getKey(@"standings"), @"Standings");

        /// <summary>
        /// "Read weekly report"
        /// </summary>
        public static LocalisableString ReadWeeklyReport => new TranslatableString(getKey(@"read_weekly_report"), @"Read weekly report");

        /// <summary>
        /// "Personal bests"
        /// </summary>
        public static LocalisableString PersonalBests => new TranslatableString(getKey(@"personal_bests"), @"Personal bests");

        /// <summary>
        /// "Rank places · {0}"
        /// </summary>
        public static LocalisableString ReportRankPlaces(string mode) => new TranslatableString(getKey(@"report_rank_places"), @"Rank places · {0}", mode);

        /// <summary>
        /// "Ranked score"
        /// </summary>
        public static LocalisableString RankedScore => new TranslatableString(getKey(@"ranked_score"), @"Ranked score");

        /// <summary>
        /// "Ranked score this week"
        /// </summary>
        public static LocalisableString RankedScoreThisWeek => new TranslatableString(getKey(@"ranked_score_this_week"), @"Ranked score this week");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
