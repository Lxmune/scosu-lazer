// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// scosu: strings of the dashboard's "now" tab (see <see cref="Overlays.Dashboard.Now.NowDisplay"/>).
    /// </summary>
    public static class ScosuDashboardStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuDashboard";

        /// <summary>
        /// "now"
        /// </summary>
        public static LocalisableString NowTab => new TranslatableString(getKey(@"now_tab"), @"now");

        /// <summary>
        /// "Search players, rooms or maps"
        /// </summary>
        public static LocalisableString SearchPlaceholder => new TranslatableString(getKey(@"search_placeholder"), @"Search players, rooms or maps");

        /// <summary>
        /// "All"
        /// </summary>
        public static LocalisableString FilterAll => new TranslatableString(getKey(@"filter_all"), @"All");

        /// <summary>
        /// "Rooms"
        /// </summary>
        public static LocalisableString FilterRooms => new TranslatableString(getKey(@"filter_rooms"), @"Rooms");

        /// <summary>
        /// "Live plays"
        /// </summary>
        public static LocalisableString FilterLive => new TranslatableString(getKey(@"filter_live"), @"Live plays");

        /// <summary>
        /// "Nothing to join right now"
        /// </summary>
        public static LocalisableString NothingNow => new TranslatableString(getKey(@"nothing_now"), @"Nothing to join right now");

        /// <summary>
        /// "Start a room and the players online will see it here."
        /// </summary>
        public static LocalisableString NothingNowHint => new TranslatableString(getKey(@"nothing_now_hint"), @"Start a room and the players online will see it here.");

        /// <summary>
        /// "Create a room"
        /// </summary>
        public static LocalisableString CreateRoom => new TranslatableString(getKey(@"create_room"), @"Create a room");

        /// <summary>
        /// "Join"
        /// </summary>
        public static LocalisableString Join => new TranslatableString(getKey(@"join"), @"Join");

        /// <summary>
        /// "Spectate"
        /// </summary>
        public static LocalisableString Spectate => new TranslatableString(getKey(@"spectate"), @"Spectate");

        /// <summary>
        /// "View map"
        /// </summary>
        public static LocalisableString ViewMap => new TranslatableString(getKey(@"view_map"), @"View map");

        /// <summary>
        /// "Play"
        /// </summary>
        public static LocalisableString Play => new TranslatableString(getKey(@"play"), @"Play");

        /// <summary>
        /// "Play now"
        /// </summary>
        public static LocalisableString PlayNow => new TranslatableString(getKey(@"play_now"), @"Play now");

        /// <summary>
        /// "Standings"
        /// </summary>
        public static LocalisableString Standings => new TranslatableString(getKey(@"standings"), @"Standings");

        /// <summary>
        /// "Details"
        /// </summary>
        public static LocalisableString Details => new TranslatableString(getKey(@"details"), @"Details");

        /// <summary>
        /// "Room · {0}/{1}"
        /// </summary>
        public static LocalisableString RoomBadge(int players, int max) => new TranslatableString(getKey(@"room_badge"), @"Room · {0}/{1}", players, max);

        /// <summary>
        /// "Room · {0} in"
        /// </summary>
        public static LocalisableString RoomBadgeOpen(int players) => new TranslatableString(getKey(@"room_badge_open"), @"Room · {0} in", players);

        /// <summary>
        /// "Joinable"
        /// </summary>
        public static LocalisableString Joinable => new TranslatableString(getKey(@"joinable"), @"Joinable");

        /// <summary>
        /// "Full"
        /// </summary>
        public static LocalisableString Full => new TranslatableString(getKey(@"full"), @"Full");

        /// <summary>
        /// "Friend inside"
        /// </summary>
        public static LocalisableString FriendInside => new TranslatableString(getKey(@"friend_inside"), @"Friend inside");

        /// <summary>
        /// "Hosted by {0}"
        /// </summary>
        public static LocalisableString HostedBy(string host) => new TranslatableString(getKey(@"hosted_by"), @"Hosted by {0}", host);

        /// <summary>
        /// "{0} + {1} more"
        /// </summary>
        public static LocalisableString AndMore(string first, int more) => new TranslatableString(getKey(@"and_more"), @"{0} + {1} more", first, more);

        /// <summary>
        /// "Playing"
        /// </summary>
        public static LocalisableString Playing => new TranslatableString(getKey(@"playing"), @"Playing");

        /// <summary>
        /// "Friend playing"
        /// </summary>
        public static LocalisableString FriendPlaying => new TranslatableString(getKey(@"friend_playing"), @"Friend playing");

        /// <summary>
        /// "Global #{0}"
        /// </summary>
        public static LocalisableString GlobalRank(string rank) => new TranslatableString(getKey(@"global_rank"), @"Global #{0}", rank);

        /// <summary>
        /// "Just started"
        /// </summary>
        public static LocalisableString JustStarted => new TranslatableString(getKey(@"just_started"), @"Just started");

        /// <summary>
        /// "{0} miss"
        /// </summary>
        public static LocalisableString Miss(int count) => new TranslatableString(getKey(@"miss"), @"{0} miss", count);

        /// <summary>
        /// "{0} misses"
        /// </summary>
        public static LocalisableString Misses(int count) => count == 1
            ? Miss(count)
            : new TranslatableString(getKey(@"misses"), @"{0} misses", count);

        /// <summary>
        /// "Daily challenge · {0} left"
        /// </summary>
        public static LocalisableString DailyChallengeBadge(LocalisableString left) => new TranslatableString(getKey(@"daily_challenge_badge"), @"Daily challenge · {0} left", left);

        /// <summary>
        /// "{0} players so far"
        /// </summary>
        public static LocalisableString PlayersSoFar(int count) => new TranslatableString(getKey(@"players_so_far"), @"{0} players so far", count);

        /// <summary>
        /// "Counts for a daily task"
        /// </summary>
        public static LocalisableString CountsForTask => new TranslatableString(getKey(@"counts_for_task"), @"Counts for a daily task");

        /// <summary>
        /// "Event · {0}"
        /// </summary>
        public static LocalisableString EventBadge(LocalisableString when) => new TranslatableString(getKey(@"event_badge"), @"Event · {0}", when);

        /// <summary>
        /// "You're #{0} of {1}"
        /// </summary>
        public static LocalisableString EventPlace(int rank, int players) => new TranslatableString(getKey(@"event_place"), @"You're #{0} of {1}", rank, players);

        /// <summary>
        /// "{0} players · not ranked yet"
        /// </summary>
        public static LocalisableString EventNotRanked(int players) => new TranslatableString(getKey(@"event_not_ranked"), @"{0} players · not ranked yet", players);

        /// <summary>
        /// "Your ladder · global"
        /// </summary>
        public static LocalisableString LadderGlobal => new TranslatableString(getKey(@"ladder_global"), @"Your ladder · global");

        /// <summary>
        /// "Your ladder · country"
        /// </summary>
        public static LocalisableString LadderCountry => new TranslatableString(getKey(@"ladder_country"), @"Your ladder · country");

        /// <summary>
        /// "Global"
        /// </summary>
        public static LocalisableString Global => new TranslatableString(getKey(@"global"), @"Global");

        /// <summary>
        /// "Country"
        /// </summary>
        public static LocalisableString Country => new TranslatableString(getKey(@"country"), @"Country");

        /// <summary>
        /// "You"
        /// </summary>
        public static LocalisableString You => new TranslatableString(getKey(@"you"), @"You");

        /// <summary>
        /// "{0} to pass {1}"
        /// </summary>
        public static LocalisableString ToPass(string gap, string user) => new TranslatableString(getKey(@"to_pass"), @"{0} to pass {1}", gap, user);

        /// <summary>
        /// "{0} is {1} behind and playing right now"
        /// </summary>
        public static LocalisableString ChaserPlaying(string user, string gap) => new TranslatableString(getKey(@"chaser_playing"), @"{0} is {1} behind and playing right now", user, gap);

        /// <summary>
        /// "Not ranked yet: play ranked maps to get on the ladder."
        /// </summary>
        public static LocalisableString NotOnLadder => new TranslatableString(getKey(@"not_on_ladder"), @"Not ranked yet: play ranked maps to get on the ladder.");

        /// <summary>
        /// "Ladder unavailable right now."
        /// </summary>
        public static LocalisableString LadderUnavailable => new TranslatableString(getKey(@"ladder_unavailable"), @"Ladder unavailable right now.");

        /// <summary>
        /// "This week · friends"
        /// </summary>
        public static LocalisableString WeekFriends => new TranslatableString(getKey(@"week_friends"), @"This week · friends");

        /// <summary>
        /// "You're {0} of {1} · +{2}"
        /// </summary>
        public static LocalisableString WeekPlace(LocalisableString place, int players, string gained) => new TranslatableString(getKey(@"week_place"), @"You're {0} of {1} · +{2}", place, players, gained);

        /// <summary>
        /// "{0} behind {1}"
        /// </summary>
        public static LocalisableString WeekBehind(string gap, string user) => new TranslatableString(getKey(@"week_behind"), @"{0} behind {1}", gap, user);

        /// <summary>
        /// "Leading your friends this week"
        /// </summary>
        public static LocalisableString WeekLeading => new TranslatableString(getKey(@"week_leading"), @"Leading your friends this week");

        /// <summary>
        /// "No ranked score yet this week"
        /// </summary>
        public static LocalisableString WeekNone => new TranslatableString(getKey(@"week_none"), @"No ranked score yet this week");

        /// <summary>
        /// "{0}th"
        /// </summary>
        public static LocalisableString OrdinalTh(int rank) => new TranslatableString(getKey(@"ordinal_th"), @"{0}th", rank);

        /// <summary>
        /// "{0}st", only for 1: some languages write 21 and 31 differently ("1er", but "21e").
        /// </summary>
        public static LocalisableString OrdinalFirst(int rank) => new TranslatableString(getKey(@"ordinal_first"), @"{0}st", rank);

        /// <summary>
        /// "{0}st"
        /// </summary>
        public static LocalisableString OrdinalSt(int rank) => new TranslatableString(getKey(@"ordinal_st"), @"{0}st", rank);

        /// <summary>
        /// "{0}nd"
        /// </summary>
        public static LocalisableString OrdinalNd(int rank) => new TranslatableString(getKey(@"ordinal_nd"), @"{0}nd", rank);

        /// <summary>
        /// "{0}rd"
        /// </summary>
        public static LocalisableString OrdinalRd(int rank) => new TranslatableString(getKey(@"ordinal_rd"), @"{0}rd", rank);

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
