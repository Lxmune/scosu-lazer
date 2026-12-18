// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Responses
{
    /// <summary>
    /// scosu: the local user's supporter hearts. A week (Monday to Monday, UTC) with every daily task done on at least
    /// <see cref="NeededDays"/> days is kept and adds a heart; a missed week takes two. After a kept week, the heart level adds
    /// supporter time (<see cref="Rewards"/>), never more than <see cref="CeilingDays"/> days ahead.
    /// </summary>
    public class APISupporterStatus
    {
        [JsonProperty("hearts")]
        public int Hearts { get; set; }

        [JsonProperty("max_hearts")]
        public int MaxHearts { get; set; } = 5;

        /// <summary>
        /// The admin-given supporter tag (permanent).
        /// </summary>
        [JsonProperty("tag")]
        public bool Tag { get; set; }

        /// <summary>
        /// A supporter right now: the tag or earned time.
        /// </summary>
        [JsonProperty("active")]
        public bool Active { get; set; }

        /// <summary>
        /// When the earned supporter time ends; <c>null</c> when none is left.
        /// </summary>
        [JsonProperty("supporter_until")]
        public DateTimeOffset? SupporterUntil { get; set; }

        [JsonProperty("seconds_left")]
        public long SecondsLeft { get; set; }

        [JsonProperty("ceiling_days")]
        public int CeilingDays { get; set; } = 35;

        [JsonProperty("needed_days")]
        public int NeededDays { get; set; } = 4;

        /// <summary>
        /// Days added after a kept week that reaches level <c>index + 1</c>.
        /// </summary>
        [JsonProperty("rewards")]
        public List<int> Rewards { get; set; } = new List<int>();

        [JsonProperty("week")]
        public SupporterWeek Week { get; set; } = new SupporterWeek();

        [JsonProperty("if_kept")]
        public SupporterOutcome IfKept { get; set; } = new SupporterOutcome();

        [JsonProperty("if_missed")]
        public SupporterOutcome IfMissed { get; set; } = new SupporterOutcome();

        /// <summary>
        /// Today's daily tasks (what makes a full day), fetched by the client next to the hearts so that their tooltip can list them;
        /// not part of the server's answer. <c>null</c> where they are shown already (the hub's tasks tile) or not known yet.
        /// </summary>
        [JsonIgnore]
        public APIDailyTasks? DailyTasks { get; set; }

        /// <summary>
        /// Earned supporter time left, in whole days rounded up (0 when none).
        /// </summary>
        public int DaysLeft => SecondsLeft > 0 ? (int)Math.Ceiling(SecondsLeft / 86400.0) : 0;

        /// <summary>
        /// How the week stands.
        /// </summary>
        public SupporterWeekState WeekState
        {
            get
            {
                if (Week.Secured)
                    return SupporterWeekState.Secured;

                if (!Week.StillPossible)
                    return SupporterWeekState.Lost;

                return MoreDaysNeeded >= DaysAvailable ? SupporterWeekState.AtRisk : SupporterWeekState.OnTrack;
            }
        }

        /// <summary>
        /// Full days still needed to keep the week (0 once it is kept).
        /// </summary>
        public int MoreDaysNeeded => Math.Max(0, NeededDays - Week.FullDays);

        /// <summary>
        /// Days of the week that can still become full: today (unless it already is) and the days after it.
        /// </summary>
        public int DaysAvailable => Week.Days.Count(day => string.CompareOrdinal(day.Day, Week.Today) >= 0 && !day.Complete);

        /// <summary>
        /// Whether today is already a full day.
        /// </summary>
        public bool TodayFull => Week.Days.Any(day => day.Day == Week.Today && day.Complete);

        public class SupporterWeek
        {
            /// <summary>
            /// The week's Monday (<c>yyyy-MM-dd</c>, UTC).
            /// </summary>
            [JsonProperty("start")]
            public string Start { get; set; } = string.Empty;

            [JsonProperty("ends_at")]
            public DateTimeOffset EndsAt { get; set; }

            [JsonProperty("today")]
            public string Today { get; set; } = string.Empty;

            /// <summary>
            /// Days of this week with every daily task done.
            /// </summary>
            [JsonProperty("full_days")]
            public int FullDays { get; set; }

            /// <summary>
            /// The 7 days, Monday first.
            /// </summary>
            [JsonProperty("days")]
            public List<SupporterDay> Days { get; set; } = new List<SupporterDay>();

            [JsonProperty("secured")]
            public bool Secured { get; set; }

            [JsonProperty("still_possible")]
            public bool StillPossible { get; set; }
        }

        public class SupporterDay
        {
            [JsonProperty("day")]
            public string Day { get; set; } = string.Empty;

            [JsonProperty("complete")]
            public bool Complete { get; set; }
        }

        /// <summary>
        /// What this week's settlement does.
        /// </summary>
        public class SupporterOutcome
        {
            [JsonProperty("hearts")]
            public int Hearts { get; set; }

            [JsonProperty("days_added")]
            public int DaysAdded { get; set; }

            [JsonProperty("days_lost")]
            public int DaysLost { get; set; }

            [JsonProperty("supporter_until")]
            public DateTimeOffset? SupporterUntil { get; set; }
        }
    }

    public enum SupporterWeekState
    {
        /// <summary>
        /// Enough full days: the week is kept.
        /// </summary>
        Secured,

        /// <summary>
        /// Still a spare day or more.
        /// </summary>
        OnTrack,

        /// <summary>
        /// Every day left (today included) must be full.
        /// </summary>
        AtRisk,

        /// <summary>
        /// It can't be kept any more.
        /// </summary>
        Lost,
    }
}
