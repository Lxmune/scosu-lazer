// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Responses
{
    /// <summary>
    /// scosu: the local user's daily tasks today, as the scosu server keeps them (one board per UTC day, drawn for the mode they play most).
    /// </summary>
    public class APIDailyTasks
    {
        /// <summary>
        /// The UTC day of the board (<c>yyyy-MM-dd</c>).
        /// </summary>
        [JsonProperty("day")]
        public string Day { get; set; } = string.Empty;

        /// <summary>
        /// The leaderboard the tasks were drawn for (<c>osu</c>, <c>osurx</c>, ...; see <see cref="osu.Game.Rulesets.RelaxLeaderboards"/>). Plays on every one count.
        /// </summary>
        [JsonProperty("mode")]
        public string Mode { get; set; } = string.Empty;

        /// <summary>
        /// When the next board starts.
        /// </summary>
        [JsonProperty("resets_at")]
        public DateTimeOffset ResetsAt { get; set; }

        [JsonProperty("tasks")]
        public List<DailyTask> Tasks { get; set; } = new List<DailyTask>();

        [JsonProperty("completed_count")]
        public int CompletedCount { get; set; }

        /// <summary>
        /// How many tasks make the day count, toward the streaks and as a full day for the supporter hearts.
        /// </summary>
        [JsonProperty("day_goal")]
        public int DayGoal { get; set; }

        [JsonProperty("day_complete")]
        public bool DayComplete { get; set; }

        /// <summary>
        /// Whether enough tasks are done for a full day. <see cref="DayComplete"/> can be set without it on a board that counted under an older goal.
        /// </summary>
        [JsonIgnore]
        public bool IsFullDay => DayGoal > 0 && Tasks.Count(task => task.Completed) >= DayGoal;

        [JsonProperty("reroll_available")]
        public bool RerollAvailable { get; set; }

        [JsonProperty("streaks")]
        public TaskStreaks Streaks { get; set; } = new TaskStreaks();

        public class DailyTask
        {
            [JsonProperty("slot")]
            public int Slot { get; set; }

            /// <summary>
            /// Objective identifier supplied by the daily board.
            /// </summary>
            [JsonProperty("kind")]
            public string Kind { get; set; } = string.Empty;

            /// <summary>
            /// The leaderboard the numbers are about: the one the user is furthest on. Null from a server where only <see cref="APIDailyTasks.Mode"/> counts.
            /// </summary>
            [JsonProperty("mode")]
            public string? Mode { get; set; }

            /// <summary>
            /// Days away, accuracy percent, combo, seconds or stars in hundredths
            /// (<c>full_combo_above</c> and <c>different_maps</c>).
            /// </summary>
            [JsonProperty("param")]
            public long Param { get; set; }

            /// <summary>
            /// Ranked score for <c>gain_ranked_score</c>, map count for <c>rising_stars</c> and <c>different_maps</c>, 1 for the others.
            /// </summary>
            [JsonProperty("target")]
            public long Target { get; set; }

            [JsonProperty("progress")]
            public long Progress { get; set; }

            [JsonProperty("completed")]
            public bool Completed { get; set; }
        }

        public class TaskStreaks
        {
            [JsonProperty("daily")]
            public int Daily { get; set; }

            [JsonProperty("daily_best")]
            public int DailyBest { get; set; }

            [JsonProperty("weekly")]
            public int Weekly { get; set; }

            [JsonProperty("weekly_best")]
            public int WeeklyBest { get; set; }

            [JsonProperty("week_days")]
            public int WeekDays { get; set; }

            [JsonProperty("week_goal")]
            public int WeekGoal { get; set; }
        }
    }
}
