// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// Strings of scosu's main menu rank-up line and weekly report card, and of the website links in the login panel.
    /// </summary>
    public static class ScosuMenuStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuMenu";

        /// <summary>
        /// "Your week"
        /// </summary>
        public static LocalisableString WeeklyReportTitle => new TranslatableString(getKey(@"weekly_report_title"), @"Your week");

        /// <summary>
        /// "Weekly report"
        /// </summary>
        public static LocalisableString WeeklyReportLabel => new TranslatableString(getKey(@"weekly_report_label"), @"Weekly report");

        /// <summary>
        /// "Open report"
        /// </summary>
        public static LocalisableString OpenReport => new TranslatableString(getKey(@"open_report"), @"Open report");

        /// <summary>
        /// "Dismiss"
        /// </summary>
        public static LocalisableString Dismiss => new TranslatableString(getKey(@"dismiss"), @"Dismiss");

        /// <summary>
        /// "{0} ranked score"
        /// </summary>
        public static LocalisableString HighlightRankedScore(string gain) => new TranslatableString(getKey(@"highlight_ranked_score"), @"{0} ranked score", gain);

        /// <summary>
        /// "{0} {1} → {2}"
        /// </summary>
        public static LocalisableString HighlightChange(LocalisableString measure, string before, string value) => new TranslatableString(getKey(@"highlight_change"), @"{0} {1} → {2}", measure, before, value);

        /// <summary>
        /// "Weekly reports"
        /// </summary>
        public static LocalisableString WeeklyReports => new TranslatableString(getKey(@"weekly_reports"), @"Weekly reports");

        /// <summary>
        /// "Account standing &amp; appeal"
        /// </summary>
        public static LocalisableString AccountStanding => new TranslatableString(getKey(@"account_standing"), @"Account standing & appeal");

        /// <summary>
        /// "Account settings"
        /// </summary>
        public static LocalisableString AccountSettings => new TranslatableString(getKey(@"account_settings"), @"Account settings");

        /// <summary>
        /// "scosu server unreachable"
        /// </summary>
        public static LocalisableString ServerUnreachable => new TranslatableString(getKey(@"server_unreachable"), @"scosu server unreachable");

        /// <summary>
        /// "scosu server unreachable. Click to check Discord for status updates."
        /// </summary>
        public static LocalisableString ServerUnreachableNotification => new TranslatableString(getKey(@"server_unreachable_notification"), @"scosu server unreachable. Click to check Discord for status updates.");

        /// <summary>
        /// "Discord"
        /// </summary>
        public static LocalisableString Discord => new TranslatableString(getKey(@"discord"), @"Discord");

        /// <summary>
        /// "Register"
        /// </summary>
        public static LocalisableString RegisterOnWebsite => new TranslatableString(getKey(@"register_on_website"), @"Register");

        /// <summary>
        /// "{0} online"
        /// </summary>
        public static LocalisableString PlayersOnlineCount(int count) => new TranslatableString(getKey(@"players_online_count"), @"{0} online", count);

        /// <summary>
        /// "Offline"
        /// </summary>
        public static LocalisableString ServerStatusOffline => new TranslatableString(getKey(@"server_status_offline"), @"Offline");

        /// <summary>
        /// "Your ranked score in {0}: {1}"
        /// </summary>
        public static LocalisableString RankedScoreTooltip(string ruleset, string score) => new TranslatableString(getKey(@"ranked_score_tooltip"), @"Your ranked score in {0}: {1}",
            ruleset, score);

        /// <summary>
        /// "Your ranked score in {0}: {1} · global rank #{2}"
        /// </summary>
        public static LocalisableString RankedScoreTooltipRank(string ruleset, string score, string rank) => new TranslatableString(getKey(@"ranked_score_tooltip_rank"),
            @"Your ranked score in {0}: {1} · global rank #{2}", ruleset, score, rank);

        /// <summary>
        /// "Connecting"
        /// </summary>
        public static LocalisableString ServerStatusConnecting => new TranslatableString(getKey(@"server_status_connecting"), @"Connecting");

        /// <summary>
        /// "Unreachable"
        /// </summary>
        public static LocalisableString ServerStatusUnreachable => new TranslatableString(getKey(@"server_status_unreachable"), @"Unreachable");

        /// <summary>
        /// "Ranked score"
        /// </summary>
        public static LocalisableString MeasureRankedScore => new TranslatableString(getKey(@"measure_ranked_score"), @"Ranked score");

        /// <summary>
        /// "Accuracy"
        /// </summary>
        public static LocalisableString MeasureAccuracy => new TranslatableString(getKey(@"measure_accuracy"), @"Accuracy");

        /// <summary>
        /// "Pass rate"
        /// </summary>
        public static LocalisableString MeasurePassRate => new TranslatableString(getKey(@"measure_pass_rate"), @"Pass rate");

        /// <summary>
        /// "Stars"
        /// </summary>
        public static LocalisableString MeasureStars => new TranslatableString(getKey(@"measure_stars"), @"Stars");

        /// <summary>
        /// "UR"
        /// </summary>
        public static LocalisableString MeasureUr => new TranslatableString(getKey(@"measure_ur"), @"UR");

        /// <summary>
        /// "UR spread"
        /// </summary>
        public static LocalisableString MeasureUrSpread => new TranslatableString(getKey(@"measure_ur_spread"), @"UR spread");

        /// <summary>
        /// "Offset"
        /// </summary>
        public static LocalisableString MeasureOffset => new TranslatableString(getKey(@"measure_offset"), @"Offset");

        /// <summary>
        /// "Stream rush"
        /// </summary>
        public static LocalisableString MeasureStreamRush => new TranslatableString(getKey(@"measure_stream_rush"), @"Stream rush");

        /// <summary>
        /// "Spinner RPM"
        /// </summary>
        public static LocalisableString MeasureSpinnerRpm => new TranslatableString(getKey(@"measure_spinner_rpm"), @"Spinner RPM");

        /// <summary>
        /// The name of a weekly report highlight's measure (<c>ur</c>, <c>accuracy</c>, ...), or the measure itself if it isn't known.
        /// </summary>
        public static LocalisableString MeasureName(string measure) => measure switch
        {
            @"ranked_score" => MeasureRankedScore,
            @"accuracy" => MeasureAccuracy,
            @"pass_rate" => MeasurePassRate,
            @"stars" => MeasureStars,
            @"ur" => MeasureUr,
            @"ur_spread" => MeasureUrSpread,
            @"offset" => MeasureOffset,
            @"stream_rush" => MeasureStreamRush,
            @"spinner_rpm" => MeasureSpinnerRpm,
            _ => measure,
        };

        /// <summary>
        /// "Main menu chat"
        /// </summary>
        public static LocalisableString MenuChatHeader => new TranslatableString(getKey(@"menu_chat_header"), @"Main menu chat");

        /// <summary>
        /// "Channel tabs"
        /// </summary>
        public static LocalisableString MenuChatChannelBar => new TranslatableString(getKey(@"menu_chat_channel_bar"), @"Channel tabs");

        /// <summary>
        /// "Compact layout"
        /// </summary>
        public static LocalisableString MenuChatCompactLayout => new TranslatableString(getKey(@"menu_chat_compact_layout"), @"Compact layout");

        /// <summary>
        /// "Timestamps"
        /// </summary>
        public static LocalisableString MenuChatTimestamps => new TranslatableString(getKey(@"menu_chat_timestamps"), @"Timestamps");

        /// <summary>
        /// "Quick commands"
        /// </summary>
        public static LocalisableString MenuChatQuickCommands => new TranslatableString(getKey(@"menu_chat_quick_commands"), @"Quick commands");

        /// <summary>
        /// "Background opacity"
        /// </summary>
        public static LocalisableString MenuChatOpacity => new TranslatableString(getKey(@"menu_chat_opacity"), @"Background opacity");

        /// <summary>
        /// "Font size"
        /// </summary>
        public static LocalisableString MenuChatFontSize => new TranslatableString(getKey(@"menu_chat_font_size"), @"Font size");

        /// <summary>
        /// "Width"
        /// </summary>
        public static LocalisableString MenuChatWidth => new TranslatableString(getKey(@"menu_chat_width"), @"Width");

        /// <summary>
        /// "Height"
        /// </summary>
        public static LocalisableString MenuChatHeight => new TranslatableString(getKey(@"menu_chat_height"), @"Height");

        /// <summary>
        /// "Customize chat"
        /// </summary>
        public static LocalisableString MenuChatCustomize => new TranslatableString(getKey(@"menu_chat_customize"), @"Customize chat");

        /// <summary>
        /// "Collapse"
        /// </summary>
        public static LocalisableString MenuChatCollapse => new TranslatableString(getKey(@"menu_chat_collapse"), @"Collapse");

        /// <summary>
        /// "Expand"
        /// </summary>
        public static LocalisableString MenuChatExpand => new TranslatableString(getKey(@"menu_chat_expand"), @"Expand");

        /// <summary>
        /// "Hide chat card"
        /// </summary>
        public static LocalisableString MenuChatHide => new TranslatableString(getKey(@"menu_chat_hide"), @"Hide chat card");

        /// <summary>
        /// "Reset"
        /// </summary>
        public static LocalisableString MenuChatReset => new TranslatableString(getKey(@"menu_chat_reset"), @"Reset");

        /// <summary>
        /// "No messages yet — say hi or try !help"
        /// </summary>
        public static LocalisableString MenuChatEmpty => new TranslatableString(getKey(@"menu_chat_empty"), @"No messages yet — say hi or try !help");

        /// <summary>
        /// "Drag to resize"
        /// </summary>
        public static LocalisableString MenuChatResize => new TranslatableString(getKey(@"menu_chat_resize"), @"Drag to resize");

        /// <summary>
        /// "Size presets"
        /// </summary>
        public static LocalisableString MenuChatPresets => new TranslatableString(getKey(@"menu_chat_presets"), @"Size presets");

        /// <summary>
        /// "Today's score"
        /// </summary>
        public static LocalisableString MenuShowScoreSummary => new TranslatableString(getKey(@"menu_show_score_summary"), @"Today's score");

        /// <summary>
        /// "Event"
        /// </summary>
        public static LocalisableString MenuShowEvent => new TranslatableString(getKey(@"menu_show_event"), @"Event");

        /// <summary>
        /// "Weekly report"
        /// </summary>
        public static LocalisableString MenuShowWeeklyReport => new TranslatableString(getKey(@"menu_show_weekly_report"), @"Weekly report");

        /// <summary>
        /// "Daily tasks and what changed"
        /// </summary>
        public static LocalisableString MenuShowBriefing => new TranslatableString(getKey(@"menu_show_daily_card"), @"Daily tasks and what changed");

        /// <summary>
        /// "Banner"
        /// </summary>
        public static LocalisableString MenuShowBanner => new TranslatableString(getKey(@"menu_show_banner"), @"Banner");

        /// <summary>
        /// "Players online above the bar"
        /// </summary>
        public static LocalisableString MenuShowHubHint => new TranslatableString(getKey(@"menu_show_hub_hint"), @"Players online above the bar");

        /// <summary>
        /// "Today's score"
        /// </summary>
        public static LocalisableString MenuShowBarScore => new TranslatableString(getKey(@"menu_show_bar_score"), @"Today's score");

        /// <summary>
        /// "Next player to pass"
        /// </summary>
        public static LocalisableString MenuShowBarNextRank => new TranslatableString(getKey(@"menu_show_bar_next_rank"), @"Next player to pass");

        /// <summary>
        /// "Event"
        /// </summary>
        public static LocalisableString MenuShowBarEvent => new TranslatableString(getKey(@"menu_show_bar_event"), @"Event");

        /// <summary>
        /// "Friends online"
        /// </summary>
        public static LocalisableString MenuShowBarFriends => new TranslatableString(getKey(@"menu_show_bar_friends"), @"Friends online");

        /// <summary>
        /// "Song playing"
        /// </summary>
        public static LocalisableString MenuShowBarNowPlaying => new TranslatableString(getKey(@"menu_show_bar_now_playing"), @"Song playing");

        /// <summary>
        /// "Friends"
        /// </summary>
        public static LocalisableString HubShowFriends => new TranslatableString(getKey(@"hub_show_friends"), @"Friends");

        /// <summary>
        /// "Ranked score"
        /// </summary>
        public static LocalisableString HubShowScore => new TranslatableString(getKey(@"hub_show_score"), @"Ranked score");

        /// <summary>
        /// "Event"
        /// </summary>
        public static LocalisableString HubShowEvent => new TranslatableString(getKey(@"hub_show_event"), @"Event");

        /// <summary>
        /// "Players online"
        /// </summary>
        public static LocalisableString HubShowOnline => new TranslatableString(getKey(@"hub_show_online"), @"Players online");

        /// <summary>
        /// "Your progress"
        /// </summary>
        public static LocalisableString HubShowProgress => new TranslatableString(getKey(@"hub_show_progress"), @"Your progress");

        /// <summary>
        /// "Weekly report"
        /// </summary>
        public static LocalisableString HubShowReport => new TranslatableString(getKey(@"hub_show_report"), @"Weekly report");

        /// <summary>
        /// "Smart picks"
        /// </summary>
        public static LocalisableString HubShowSmartPicks => new TranslatableString(getKey(@"hub_show_smart_picks"), @"Smart picks");

        /// <summary>
        /// "Daily challenge"
        /// </summary>
        public static LocalisableString HubShowDailyChallenge => new TranslatableString(getKey(@"hub_show_daily_challenge"), @"Daily challenge");

        /// <summary>
        /// "Daily tasks"
        /// </summary>
        public static LocalisableString HubShowTasks => new TranslatableString(getKey(@"hub_show_tasks"), @"Daily tasks");

        /// <summary>
        /// "Supporter hearts"
        /// </summary>
        public static LocalisableString HubShowSupporter => new TranslatableString(getKey(@"hub_show_supporter"), @"Supporter hearts");

        /// <summary>
        /// "News"
        /// </summary>
        public static LocalisableString HubShowNews => new TranslatableString(getKey(@"hub_show_news"), @"News");

        /// <summary>
        /// "Best play"
        /// </summary>
        public static LocalisableString HubShowBestPlay => new TranslatableString(getKey(@"hub_show_best_play"), @"Best play");

        /// <summary>
        /// "Medals"
        /// </summary>
        public static LocalisableString HubShowMedals => new TranslatableString(getKey(@"hub_show_medals"), @"Medals");

        /// <summary>
        /// "Show the bottom bar"
        /// </summary>
        public static LocalisableString MenuShowBar => new TranslatableString(getKey(@"menu_show_bar"), @"Show the bottom bar");

        /// <summary>
        /// "Main menu: what to show"
        /// </summary>
        public static LocalisableString MenuElementsHeader => new TranslatableString(getKey(@"menu_elements_header"), @"Main menu: what to show");

        /// <summary>
        /// "Main menu: bottom bar"
        /// </summary>
        public static LocalisableString MenuBarHeader => new TranslatableString(getKey(@"menu_bar_header"), @"Main menu: bottom bar");

        /// <summary>
        /// "Main menu: hub"
        /// </summary>
        public static LocalisableString MenuHubHeader => new TranslatableString(getKey(@"menu_hub_header"), @"Main menu: hub");

        /// <summary>
        /// "Chat"
        /// </summary>
        public static LocalisableString MenuShowChat => new TranslatableString(getKey(@"menu_show_chat"), @"Chat");

        /// <summary>
        /// "Show everything"
        /// </summary>
        public static LocalisableString MenuShowEverything => new TranslatableString(getKey(@"menu_show_everything"), @"Show everything");

        /// <summary>
        /// "Hide everything"
        /// </summary>
        public static LocalisableString MenuHideEverything => new TranslatableString(getKey(@"menu_hide_everything"), @"Hide everything");

        /// <summary>
        /// "Nothing to show here. Choose what the hub shows in the settings, under User interface."
        /// </summary>
        public static LocalisableString HubNothingShown => new TranslatableString(getKey(@"hub_nothing_shown"), @"Nothing to show here. Choose what the hub shows in the settings, under User interface.");

        /// <summary>
        /// "hub"
        /// </summary>
        public static LocalisableString Hub => new TranslatableString(getKey(@"hub"), @"hub");

        /// <summary>
        /// "NEW"
        /// </summary>
        public static LocalisableString NewBadge => new TranslatableString(getKey(@"new_badge"), @"NEW");

        /// <summary>
        /// "Status &amp; help: "
        /// </summary>
        public static LocalisableString StatusAndHelp => new TranslatableString(getKey(@"status_and_help"), @"Status & help: ");

        /// <summary>
        /// "{0} · {1} online"
        /// </summary>
        public static LocalisableString ServerStatusOnline(string host, LocalisableString count) => new TranslatableString(getKey(@"server_status_online"), @"{0} · {1} online", host, count);

        /// <summary>
        /// "Default ({0}°)"
        /// </summary>
        public static LocalisableString AccentHueDefault(int degrees) => new TranslatableString(getKey(@"accent_hue_default"), @"Default ({0}°)", degrees);

        /// <summary>
        /// "rankings and leaderboards go by score, not pp."
        /// </summary>
        public static LocalisableString DisclaimerScoreOnly => new TranslatableString(getKey(@"disclaimer_score_only"), @"rankings and leaderboards go by score, not pp.");

        /// <summary>
        /// "relax and autopilot have leaderboards of their own."
        /// </summary>
        public static LocalisableString DisclaimerRelaxLeaderboards => new TranslatableString(getKey(@"disclaimer_relax_leaderboards"), @"relax and autopilot have leaderboards of their own.");

        /// <summary>
        /// "heads up: "
        /// </summary>
        public static LocalisableString DisclaimerHeadsUp => new TranslatableString(getKey(@"disclaimer_heads_up"), @"heads up: ");

        /// <summary>
        /// "scosu is unofficial and not affiliated with ppy. sign in with a scosu account, not your osu! one."
        /// </summary>
        public static LocalisableString DisclaimerUnofficial => new TranslatableString(getKey(@"disclaimer_unofficial"), @"scosu is unofficial and not affiliated with ppy. sign in with a scosu account, not your osu! one.");

        /// <summary>
        /// "Add or switch chats • Right-click a tab for options"
        /// </summary>
        public static LocalisableString MenuChatPickerTooltip => new TranslatableString(getKey(@"menu_chat_picker_tooltip"), @"Add or switch chats • Right-click a tab for options");

        /// <summary>
        /// "Add or switch chats"
        /// </summary>
        public static LocalisableString MenuChatPickerTitle => new TranslatableString(getKey(@"menu_chat_picker_title"), @"Add or switch chats");

        /// <summary>
        /// "Find a channel or enter a username"
        /// </summary>
        public static LocalisableString MenuChatPickerPlaceholder => new TranslatableString(getKey(@"menu_chat_picker_placeholder"), @"Find a channel or enter a username");

        /// <summary>
        /// "Start a direct message"
        /// </summary>
        public static LocalisableString MenuChatStartDirectMessage => new TranslatableString(getKey(@"menu_chat_start_direct_message"), @"Start a direct message");

        /// <summary>
        /// "Switch"
        /// </summary>
        public static LocalisableString MenuChatSwitch => new TranslatableString(getKey(@"menu_chat_switch"), @"Switch");

        /// <summary>
        /// "Restore"
        /// </summary>
        public static LocalisableString MenuChatRestore => new TranslatableString(getKey(@"menu_chat_restore"), @"Restore");

        /// <summary>
        /// "Join"
        /// </summary>
        public static LocalisableString MenuChatJoin => new TranslatableString(getKey(@"menu_chat_join"), @"Join");

        /// <summary>
        /// "No matching chats"
        /// </summary>
        public static LocalisableString MenuChatNoMatches => new TranslatableString(getKey(@"menu_chat_no_matches"), @"No matching chats");

        /// <summary>
        /// "Looking up player…"
        /// </summary>
        public static LocalisableString MenuChatLookingUpPlayer => new TranslatableString(getKey(@"menu_chat_looking_up_player"), @"Looking up player…");

        /// <summary>
        /// "Choose another player"
        /// </summary>
        public static LocalisableString MenuChatChooseAnotherPlayer => new TranslatableString(getKey(@"menu_chat_choose_another_player"), @"Choose another player");

        /// <summary>
        /// "Lookup failed • Retry"
        /// </summary>
        public static LocalisableString MenuChatLookupFailed => new TranslatableString(getKey(@"menu_chat_lookup_failed"), @"Lookup failed • Retry");

        /// <summary>
        /// "Choose a chat with +"
        /// </summary>
        public static LocalisableString MenuChatChooseWithPlus => new TranslatableString(getKey(@"menu_chat_choose_with_plus"), @"Choose a chat with +");

        /// <summary>
        /// "↓ Latest"
        /// </summary>
        public static LocalisableString MenuChatJumpToLatest => new TranslatableString(getKey(@"menu_chat_jump_to_latest"), @"↓ Latest");

        /// <summary>
        /// "Open in full chat"
        /// </summary>
        public static LocalisableString MenuChatOpenInFullChat => new TranslatableString(getKey(@"menu_chat_open_in_full_chat"), @"Open in full chat");

        /// <summary>
        /// "Hide tab"
        /// </summary>
        public static LocalisableString MenuChatHideTab => new TranslatableString(getKey(@"menu_chat_hide_tab"), @"Hide tab");

        /// <summary>
        /// "Hide other tabs"
        /// </summary>
        public static LocalisableString MenuChatHideOtherTabs => new TranslatableString(getKey(@"menu_chat_hide_other_tabs"), @"Hide other tabs");

        /// <summary>
        /// "Close conversation"
        /// </summary>
        public static LocalisableString MenuChatCloseConversation => new TranslatableString(getKey(@"menu_chat_close_conversation"), @"Close conversation");

        /// <summary>
        /// "Leave channel"
        /// </summary>
        public static LocalisableString MenuChatLeaveChannel => new TranslatableString(getKey(@"menu_chat_leave_channel"), @"Leave channel");

        /// <summary>
        /// "Hide tab • Restore with +"
        /// </summary>
        public static LocalisableString MenuChatHideTabTooltip => new TranslatableString(getKey(@"menu_chat_hide_tab_tooltip"), @"Hide tab • Restore with +");

        /// <summary>
        /// "Compact"
        /// </summary>
        public static LocalisableString MenuChatPresetCompact => new TranslatableString(getKey(@"menu_chat_preset_compact"), @"Compact");

        /// <summary>
        /// "Default"
        /// </summary>
        public static LocalisableString MenuChatPresetDefault => new TranslatableString(getKey(@"menu_chat_preset_default"), @"Default");

        /// <summary>
        /// "Tall"
        /// </summary>
        public static LocalisableString MenuChatPresetTall => new TranslatableString(getKey(@"menu_chat_preset_tall"), @"Tall");

        /// <summary>
        /// "Wide"
        /// </summary>
        public static LocalisableString MenuChatPresetWide => new TranslatableString(getKey(@"menu_chat_preset_wide"), @"Wide");

        /// <summary>
        /// "Large"
        /// </summary>
        public static LocalisableString MenuChatPresetLarge => new TranslatableString(getKey(@"menu_chat_preset_large"), @"Large");

        /// <summary>
        /// "welcome to scosu"
        /// </summary>
        public static LocalisableString WelcomeToScosu => new TranslatableString(getKey(@"welcome_to_scosu"), @"welcome to scosu");

        /// <summary>
        /// "merry christmas!"
        /// </summary>
        public static LocalisableString MerryChristmas => new TranslatableString(getKey(@"merry_christmas"), @"merry christmas!");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
