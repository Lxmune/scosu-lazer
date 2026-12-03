// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using osu.Game.Users;

namespace osu.Game.Online.API.Requests.Responses
{
    /// <summary>
    /// A scosu event: a limited time ranking by ranked score gained, with objectives and profile titles to earn
    /// (a scosu server feature, see <see cref="GetScosuEventRequest"/>).
    /// </summary>
    public class APIScosuEvent
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("slug")]
        public string Slug { get; set; } = string.Empty;

        [JsonProperty("title")]
        public string Title { get; set; } = string.Empty;

        [JsonProperty("tagline")]
        public string? Tagline { get; set; }

        /// <summary>
        /// Markdown; empty without one.
        /// </summary>
        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;

        [JsonProperty("status")]
        [JsonConverter(typeof(StringEnumConverter))]
        public ScosuEventStatus Status { get; set; }

        [JsonProperty("starts_at")]
        public DateTimeOffset StartsAt { get; set; }

        [JsonProperty("ends_at")]
        public DateTimeOffset EndsAt { get; set; }

        [JsonProperty("look")]
        public Look Appearance { get; set; } = new Look();

        /// <summary>
        /// Which plays count, one short sentence each ("standard only", "4★ and more").
        /// </summary>
        [JsonProperty("rules")]
        public List<string> Rules { get; set; } = new List<string>();

        /// <summary>
        /// Players in the whole ranking (<see cref="Ranking"/> is only its top).
        /// </summary>
        [JsonProperty("player_count")]
        public int PlayerCount { get; set; }

        [JsonProperty("ranking")]
        public List<Rank> Ranking { get; set; } = new List<Rank>();

        /// <summary>
        /// One ranking, or one per mode when the event ranks each mode apart (see <see cref="RankingFor"/>).
        /// Empty from servers that only send <see cref="Ranking"/>.
        /// </summary>
        [JsonProperty("rankings")]
        public List<ModeRanking> Rankings { get; set; } = new List<ModeRanking>();

        /// <summary>
        /// The ranking of the mode <paramref name="ruleset"/> (a ruleset's short name, like <c>mania</c>),
        /// or the first one when the event has no ranking of its own for it (one ranking for every mode).
        /// </summary>
        public ModeRanking RankingFor(string? ruleset)
        {
            if (Rankings.Count == 0)
                return new ModeRanking { PlayerCount = PlayerCount, Ranking = Ranking };

            return Rankings.FirstOrDefault(r => r.Mode != null && r.Mode == ruleset) ?? Rankings[0];
        }

        [JsonProperty("objectives")]
        public List<Objective> Objectives { get; set; } = new List<Objective>();

        [JsonProperty("rewards")]
        public List<Reward> Rewards { get; set; } = new List<Reward>();

        /// <summary>
        /// The local user's standing.
        /// </summary>
        [JsonProperty("me")]
        public Standing? Me { get; set; }

        public class Look
        {
            /// <summary>
            /// "#rrggbb".
            /// </summary>
            [JsonProperty("accent")]
            public string Accent { get; set; } = @"#7856ce";

            [JsonProperty("banner_url")]
            public string? BannerUrl { get; set; }

            /// <summary>
            /// How much darker the banner is drawn, 0 to 1.
            /// </summary>
            [JsonProperty("banner_dim")]
            public float BannerDim { get; set; }

            /// <summary>
            /// Whether the main menu shows the event's card.
            /// </summary>
            [JsonProperty("menu_card")]
            public bool MenuCard { get; set; }

            [JsonProperty("menu_position")]
            [JsonConverter(typeof(StringEnumConverter))]
            public ScosuEventMenuPosition MenuPosition { get; set; }

            [JsonProperty("menu_image_url")]
            public string? MenuImageUrl { get; set; }

            [JsonProperty("menu_dim")]
            public float MenuDim { get; set; }
        }

        public class Rank
        {
            [JsonProperty("rank")]
            public int Position { get; set; }

            [JsonProperty("user")]
            public APIUser User { get; set; } = new APIUser();

            [JsonProperty("ranked_score")]
            public long RankedScore { get; set; }

            [JsonProperty("play_count")]
            public int PlayCount { get; set; }
        }

        public class ModeRanking
        {
            /// <summary>
            /// The mode it ranks, by a ruleset's short name; <c>null</c>: every mode of the event, their gains added up.
            /// </summary>
            [JsonProperty("mode")]
            public string? Mode { get; set; }

            [JsonProperty("player_count")]
            public int PlayerCount { get; set; }

            [JsonProperty("ranking")]
            public List<Rank> Ranking { get; set; } = new List<Rank>();
        }

        public class ModeStanding
        {
            [JsonProperty("mode")]
            public string? Mode { get; set; }

            [JsonProperty("rank")]
            public int? Rank { get; set; }

            [JsonProperty("ranked_score")]
            public long RankedScore { get; set; }

            [JsonProperty("play_count")]
            public int PlayCount { get; set; }

            [JsonProperty("next")]
            public APIScoreSummary.NextRank? Next { get; set; }
        }

        public class Objective
        {
            /// <summary>
            /// "ranked_score_gained", "plays", "playtime", "full_combos", ...
            /// </summary>
            [JsonProperty("kind")]
            public string Kind { get; set; } = string.Empty;

            [JsonProperty("label")]
            public string Label { get; set; } = string.Empty;

            /// <summary>
            /// Score, a count, or seconds for "playtime".
            /// </summary>
            [JsonProperty("target")]
            public long Target { get; set; }

            /// <summary>
            /// <see cref="Target"/> as shown: "5m", "10", "6h".
            /// </summary>
            [JsonProperty("target_text")]
            public string TargetText { get; set; } = string.Empty;
        }

        public class Reward
        {
            [JsonProperty("title")]
            public string Title { get; set; } = string.Empty;

            /// <summary>
            /// "#rrggbb"; null: the event's accent.
            /// </summary>
            [JsonProperty("colour")]
            public string? Colour { get; set; }

            /// <summary>
            /// "Complete every objective", "Finish in the top 3".
            /// </summary>
            [JsonProperty("condition")]
            public string Condition { get; set; } = string.Empty;
        }

        public class Standing
        {
            /// <summary>
            /// Null until the user is ranked.
            /// </summary>
            [JsonProperty("rank")]
            public int? Rank { get; set; }

            [JsonProperty("ranked_score")]
            public long RankedScore { get; set; }

            [JsonProperty("play_count")]
            public int PlayCount { get; set; }

            /// <summary>
            /// The player to pass next; null at #1 or unranked.
            /// </summary>
            [JsonProperty("next")]
            public APIScoreSummary.NextRank? Next { get; set; }

            /// <summary>
            /// The player in each of the event's <see cref="Rankings"/>, in their order (see <see cref="In"/>).
            /// </summary>
            [JsonProperty("rankings")]
            public List<ModeStanding> Rankings { get; set; } = new List<ModeStanding>();

            /// <summary>
            /// The player in <paramref name="ranking"/> (from <see cref="RankingFor"/>).
            /// </summary>
            public ModeStanding In(ModeRanking ranking)
            {
                if (Rankings.Count == 0)
                    return new ModeStanding { Rank = Rank, RankedScore = RankedScore, PlayCount = PlayCount, Next = Next };

                return Rankings.FirstOrDefault(r => r.Mode == ranking.Mode) ?? new ModeStanding { Mode = ranking.Mode };
            }

            /// <summary>
            /// In the order of <see cref="Objectives"/>.
            /// </summary>
            [JsonProperty("objectives")]
            public List<Progress> Objectives { get; set; } = new List<Progress>();

            [JsonProperty("completed")]
            public int Completed { get; set; }

            /// <summary>
            /// In the order of <see cref="Rewards"/>.
            /// </summary>
            [JsonProperty("rewards")]
            public List<RewardStatus> Rewards { get; set; } = new List<RewardStatus>();

            /// <summary>
            /// Once the event is over and its rewards given: how it went for the player (null if they didn't take part).
            /// </summary>
            [JsonProperty("recap")]
            public EventRecap? Recap { get; set; }
        }

        /// <summary>
        /// A player's event once it is over: the summary ScosuBot also sends them.
        /// </summary>
        public class EventRecap
        {
            /// <summary>
            /// In the ranking of <see cref="Mode"/> (null with a single ranking); null if never ranked.
            /// </summary>
            [JsonProperty("rank")]
            public int? Rank { get; set; }

            [JsonProperty("mode")]
            public string? Mode { get; set; }

            [JsonProperty("player_count")]
            public int PlayerCount { get; set; }

            [JsonProperty("ranked_score")]
            public long RankedScore { get; set; }

            [JsonProperty("play_count")]
            public int PlayCount { get; set; }

            /// <summary>
            /// Seconds played on the event's maps.
            /// </summary>
            [JsonProperty("play_time")]
            public long PlayTime { get; set; }

            [JsonProperty("play_time_text")]
            public string PlayTimeText { get; set; } = string.Empty;

            [JsonProperty("objectives_completed")]
            public int ObjectivesCompleted { get; set; }

            [JsonProperty("objectives_total")]
            public int ObjectivesTotal { get; set; }

            [JsonProperty("best_play")]
            public BestPlay? Best { get; set; }

            /// <summary>
            /// The titles the event gave, in its order: the last is the best.
            /// </summary>
            [JsonProperty("titles")]
            public List<string> Titles { get; set; } = new List<string>();

            /// <summary>
            /// The badges the event gave: one per mode played when each mode has its own ranking, in the event's order.
            /// </summary>
            [JsonProperty("badges")]
            public List<Badge> Badges { get; set; } = new List<Badge>();
        }

        public class BestPlay
        {
            [JsonProperty("score_id")]
            public long ScoreId { get; set; }

            [JsonProperty("beatmap_id")]
            public int BeatmapId { get; set; }

            [JsonProperty("mode")]
            public string Mode { get; set; } = string.Empty;

            /// <summary>
            /// "Artist - Title [Version]".
            /// </summary>
            [JsonProperty("beatmap")]
            public string Beatmap { get; set; } = string.Empty;

            [JsonProperty("pp")]
            public double? PP { get; set; }

            [JsonProperty("accuracy")]
            public double Accuracy { get; set; }

            [JsonProperty("rank")]
            public string Rank { get; set; } = string.Empty;

            [JsonProperty("mods")]
            public List<string> Mods { get; set; } = new List<string>();
        }

        public class Progress
        {
            [JsonProperty("progress")]
            public long Value { get; set; }

            /// <summary>
            /// <see cref="Value"/> as shown: "4h 12m".
            /// </summary>
            [JsonProperty("progress_text")]
            public string Text { get; set; } = string.Empty;

            [JsonProperty("done")]
            public bool Done { get; set; }
        }

        public class RewardStatus
        {
            /// <summary>
            /// The user meets the condition now (while the event runs) or did at the end.
            /// </summary>
            [JsonProperty("met")]
            public bool Met { get; set; }

            /// <summary>
            /// The title was given (the event is over).
            /// </summary>
            [JsonProperty("given")]
            public bool Given { get; set; }

            /// <summary>
            /// "2 / 4", "you: #4", "not ranked yet".
            /// </summary>
            [JsonProperty("status_text")]
            public string StatusText { get; set; } = string.Empty;
        }
    }

    public enum ScosuEventStatus
    {
        [EnumMember(Value = @"upcoming")]
        Upcoming,

        [EnumMember(Value = @"live")]
        Live,

        [EnumMember(Value = @"ended")]
        Ended,
    }

    public enum ScosuEventMenuPosition
    {
        [EnumMember(Value = @"top-left")]
        TopLeft,

        [EnumMember(Value = @"top-right")]
        TopRight,
    }
}
