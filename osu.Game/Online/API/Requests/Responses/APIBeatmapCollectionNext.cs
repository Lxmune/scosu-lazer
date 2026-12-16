// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Responses
{
    #region B. Search, filter, presets

    /// <summary>
    /// The difficulties of a collection matching some filters.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionBeatmapSearchResponse
    {
        [JsonProperty("revision")]
        public int Revision { get; set; }

        [JsonProperty("total")]
        public int Total { get; set; }

        [JsonProperty("not_applicable", NullValueHandling = NullValueHandling.Ignore)]
        public int NotApplicable { get; set; }

        [JsonProperty("beatmaps")]
        public List<APIBeatmapCollectionBeatmap> Beatmaps { get; set; } = new List<APIBeatmapCollectionBeatmap>();
    }

    /// <summary>
    /// Filters on a collection's difficulties; unset ones are not sent.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionFilterValues
    {
        [JsonProperty("q", NullValueHandling = NullValueHandling.Ignore)]
        public string? Query { get; set; }

        [JsonProperty("ruleset", NullValueHandling = NullValueHandling.Ignore)]
        public string? Ruleset { get; set; }

        [JsonProperty("status", NullValueHandling = NullValueHandling.Ignore)]
        public string? Status { get; set; }

        [JsonProperty("min_stars", NullValueHandling = NullValueHandling.Ignore)]
        public double? MinStars { get; set; }

        [JsonProperty("max_stars", NullValueHandling = NullValueHandling.Ignore)]
        public double? MaxStars { get; set; }

        [JsonProperty("min_bpm", NullValueHandling = NullValueHandling.Ignore)]
        public double? MinBpm { get; set; }

        [JsonProperty("max_bpm", NullValueHandling = NullValueHandling.Ignore)]
        public double? MaxBpm { get; set; }

        [JsonProperty("min_length", NullValueHandling = NullValueHandling.Ignore)]
        public int? MinLength { get; set; }

        [JsonProperty("max_length", NullValueHandling = NullValueHandling.Ignore)]
        public int? MaxLength { get; set; }

        [JsonProperty("state", NullValueHandling = NullValueHandling.Ignore)]
        public string? State { get; set; }

        [JsonProperty("variant", NullValueHandling = NullValueHandling.Ignore)]
        public string? Variant { get; set; }

        public APIBeatmapCollectionFilterValues Clone() => new APIBeatmapCollectionFilterValues
        {
            Query = Query,
            Ruleset = Ruleset,
            Status = Status,
            MinStars = MinStars,
            MaxStars = MaxStars,
            MinBpm = MinBpm,
            MaxBpm = MaxBpm,
            MinLength = MinLength,
            MaxLength = MaxLength,
            State = State,
            Variant = Variant,
        };
    }

    /// <summary>
    /// Filters the player saved under a name.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionFilterPreset
    {
        public const int MAX_NAME_LENGTH = 60;
        public const int MAX_PRESETS = 30;

        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("filters")]
        public APIBeatmapCollectionFilterValues Filters { get; set; } = new APIBeatmapCollectionFilterValues();

        [JsonProperty("updated_at", NullValueHandling = NullValueHandling.Ignore)]
        public DateTimeOffset? UpdatedAt { get; set; }
    }

    /// <summary>
    /// The player's saved filters.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionFilterPresetList
    {
        [JsonProperty("presets")]
        public List<APIBeatmapCollectionFilterPreset> Presets { get; set; } = new List<APIBeatmapCollectionFilterPreset>();
    }

    #endregion

    #region E. Stats & distributions

    /// <summary>
    /// How many difficulties fall in one range; <see cref="To"/> is null for an open one.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionStatBucket
    {
        [JsonProperty("from")]
        public double From { get; set; }

        [JsonProperty("to")]
        public double? To { get; set; }

        [JsonProperty("count")]
        public int Count { get; set; }
    }

    /// <summary>
    /// The spread of one value over a collection.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionStatDistribution
    {
        [JsonProperty("min")]
        public double Min { get; set; }

        [JsonProperty("max")]
        public double Max { get; set; }

        [JsonProperty("median")]
        public double Median { get; set; }

        [JsonProperty("mean", NullValueHandling = NullValueHandling.Ignore)]
        public double? Mean { get; set; }

        [JsonProperty("buckets")]
        public List<APIBeatmapCollectionStatBucket> Buckets { get; set; } = new List<APIBeatmapCollectionStatBucket>();
    }

    /// <summary>
    /// The spread of difficulty lengths, in seconds.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionLengthRange
    {
        [JsonProperty("min")]
        public int Min { get; set; }

        [JsonProperty("max")]
        public int Max { get; set; }

        [JsonProperty("median")]
        public int Median { get; set; }

        [JsonProperty("mean", NullValueHandling = NullValueHandling.Ignore)]
        public double? Mean { get; set; }

        [JsonProperty("buckets", NullValueHandling = NullValueHandling.Ignore)]
        public List<APIBeatmapCollectionStatBucket> Buckets { get; set; } = new List<APIBeatmapCollectionStatBucket>();
    }

    /// <summary>
    /// How many difficulties are of one ruleset.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionRulesetCount
    {
        [JsonProperty("ruleset")]
        public string Ruleset { get; set; } = string.Empty;

        [JsonProperty("count")]
        public int Count { get; set; }
    }

    /// <summary>
    /// How many difficulties have one ranked status.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionStatusCount
    {
        [JsonProperty("status")]
        public string Status { get; set; } = string.Empty;

        [JsonProperty("count")]
        public int Count { get; set; }
    }

    /// <summary>
    /// Whether the collection can be downloaded as a whole.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionDownloadInfo
    {
        [JsonProperty("available")]
        public bool Available { get; set; }

        [JsonProperty("bytes", NullValueHandling = NullValueHandling.Ignore)]
        public long? Bytes { get; set; }

        [JsonProperty("reason", NullValueHandling = NullValueHandling.Ignore)]
        public string? Reason { get; set; }
    }

    /// <summary>
    /// Statistics over a collection's difficulties.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionStats
    {
        [JsonProperty("revision")]
        public int Revision { get; set; }

        [JsonProperty("beatmap_count")]
        public int BeatmapCount { get; set; }

        [JsonProperty("beatmapset_count")]
        public int BeatmapSetCount { get; set; }

        [JsonProperty("total_length_seconds")]
        public int TotalLengthSeconds { get; set; }

        [JsonProperty("stars")]
        public APIBeatmapCollectionStatDistribution? Stars { get; set; }

        [JsonProperty("bpm")]
        public APIBeatmapCollectionStatDistribution? Bpm { get; set; }

        [JsonProperty("length")]
        public APIBeatmapCollectionLengthRange? Length { get; set; }

        [JsonProperty("unknown_length_count", NullValueHandling = NullValueHandling.Ignore)]
        public int UnknownLengthCount { get; set; }

        [JsonProperty("rulesets")]
        public List<APIBeatmapCollectionRulesetCount> Rulesets { get; set; } = new List<APIBeatmapCollectionRulesetCount>();

        [JsonProperty("statuses")]
        public List<APIBeatmapCollectionStatusCount> Statuses { get; set; } = new List<APIBeatmapCollectionStatusCount>();

        [JsonProperty("download")]
        public APIBeatmapCollectionDownloadInfo? Download { get; set; }
    }

    #endregion

    #region H. Personal progress

    /// <summary>
    /// The player's best on one difficulty of a collection.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionBeatmapProgress
    {
        [JsonProperty("beatmap_id")]
        public long BeatmapId { get; set; }

        [JsonProperty("played")]
        public bool Played { get; set; }

        [JsonProperty("passed")]
        public bool Passed { get; set; }

        [JsonProperty("full_combo")]
        public bool FullCombo { get; set; }

        [JsonProperty("ss")]
        public bool Ss { get; set; }

        [JsonProperty("score")]
        public long? Score { get; set; }

        /// <summary>
        /// Accuracy in 0..1 range, or null if not played.
        /// </summary>
        [JsonProperty("accuracy")]
        public double? Accuracy { get; set; }

        [JsonProperty("grade")]
        public string? Grade { get; set; }

        [JsonProperty("misses")]
        public int? Misses { get; set; }

        [JsonProperty("mods")]
        public List<string>? Mods { get; set; }
    }

    /// <summary>
    /// How far the player has got through a collection.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionProgress
    {
        [JsonProperty("revision")]
        public int Revision { get; set; }

        [JsonProperty("variant")]
        public string Variant { get; set; } = @"vanilla";

        [JsonProperty("total")]
        public int Total { get; set; }

        [JsonProperty("not_applicable", NullValueHandling = NullValueHandling.Ignore)]
        public int NotApplicable { get; set; }

        [JsonProperty("played")]
        public int Played { get; set; }

        [JsonProperty("passed")]
        public int Passed { get; set; }

        [JsonProperty("full_combos")]
        public int FullCombos { get; set; }

        [JsonProperty("ss")]
        public int Ss { get; set; }

        [JsonProperty("ranked_score")]
        public long RankedScore { get; set; }

        [JsonProperty("ranked_maps")]
        public int RankedMaps { get; set; }

        /// <summary>
        /// Completion ratio (passed / total, 0..1).
        /// </summary>
        [JsonProperty("completion")]
        public double Completion { get; set; }

        /// <summary>
        /// Up to 10 not-yet-passed beatmap IDs in collection order.
        /// </summary>
        [JsonProperty("continue")]
        public List<long> Continue { get; set; } = new List<long>();

        [JsonProperty("beatmaps")]
        public List<APIBeatmapCollectionBeatmapProgress> Beatmaps { get; set; } = new List<APIBeatmapCollectionBeatmapProgress>();
    }

    #endregion

    #region I. Collection Smart Picks / Potential

    /// <summary>
    /// A difficulty of a collection where the player could gain score.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionPotentialItem
    {
        [JsonProperty("beatmap_id")]
        public long BeatmapId { get; set; }

        [JsonProperty("beatmapset_id")]
        public long BeatmapSetId { get; set; }

        [JsonProperty("title", NullValueHandling = NullValueHandling.Ignore)]
        public string Title { get; set; } = string.Empty;

        [JsonProperty("artist", NullValueHandling = NullValueHandling.Ignore)]
        public string Artist { get; set; } = string.Empty;

        [JsonProperty("difficulty", NullValueHandling = NullValueHandling.Ignore)]
        public string Difficulty { get; set; } = string.Empty;

        /// <summary>
        /// "unplayed" | "near_fc" | "improve"
        /// </summary>
        [JsonProperty("kind")]
        public string Kind { get; set; } = string.Empty;

        [JsonProperty("current_score")]
        public long CurrentScore { get; set; }

        [JsonProperty("target_score")]
        public long TargetScore { get; set; }

        [JsonProperty("gain")]
        public long Gain { get; set; }

        [JsonProperty("value", NullValueHandling = NullValueHandling.Ignore)]
        public long Value { get; set; }

        [JsonProperty("gain_per_minute")]
        public double? GainPerMinute { get; set; }

        [JsonProperty("target_accuracy")]
        public double TargetAccuracy { get; set; }

        [JsonProperty("accuracy_source", NullValueHandling = NullValueHandling.Ignore)]
        public string? AccuracySource { get; set; }

        [JsonProperty("stars")]
        public double Stars { get; set; }

        [JsonProperty("length_seconds")]
        public int? LengthSeconds { get; set; }

        [JsonProperty("achievability", NullValueHandling = NullValueHandling.Ignore)]
        public string? Achievability { get; set; }

        [JsonProperty("breaks")]
        public int? Breaks { get; set; }
    }

    /// <summary>
    /// One batch of score opportunities in a collection; <see cref="NextOffset"/> is null after the last.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionPotential
    {
        [JsonProperty("revision")]
        public int Revision { get; set; }

        [JsonProperty("ruleset")]
        public string Ruleset { get; set; } = @"osu";

        /// <summary>
        /// Array of mod acronym strings (e.g. ["HD", "DT"]); empty for NoMod.
        /// </summary>
        [JsonProperty("mods")]
        public List<string> Mods { get; set; } = new List<string>();

        [JsonProperty("total_candidates")]
        public int TotalCandidates { get; set; }

        [JsonProperty("evaluated")]
        public int Evaluated { get; set; }

        [JsonProperty("next_offset")]
        public int? NextOffset { get; set; }

        [JsonProperty("unavailable")]
        public int Unavailable { get; set; }

        [JsonProperty("cold_start")]
        public bool ColdStart { get; set; }

        [JsonProperty("passes", NullValueHandling = NullValueHandling.Ignore)]
        public int Passes { get; set; }

        [JsonProperty("median_accuracy", NullValueHandling = NullValueHandling.Ignore)]
        public double? MedianAccuracy { get; set; }

        [JsonProperty("assumed_accuracy", NullValueHandling = NullValueHandling.Ignore)]
        public double AssumedAccuracy { get; set; }

        [JsonProperty("star_range", NullValueHandling = NullValueHandling.Ignore)]
        public double[]? StarRange { get; set; }

        [JsonProperty("items")]
        public List<APIBeatmapCollectionPotentialItem> Items { get; set; } = new List<APIBeatmapCollectionPotentialItem>();
    }

    #endregion

    #region J. Dynamic (saved-rule) collections

    /// <summary>
    /// The rules which decide what a dynamic collection holds.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIDynamicCollectionRules
    {
        [JsonProperty("ruleset")]
        public string Ruleset { get; set; } = @"osu";

        [JsonProperty("variant", NullValueHandling = NullValueHandling.Ignore)]
        public string? Variant { get; set; }

        [JsonProperty("q", NullValueHandling = NullValueHandling.Ignore)]
        public string? Query { get; set; }

        [JsonProperty("status", NullValueHandling = NullValueHandling.Ignore)]
        public List<string>? Status { get; set; }

        [JsonProperty("source_collection_id", NullValueHandling = NullValueHandling.Ignore)]
        public long? SourceCollectionId { get; set; }

        [JsonProperty("min_stars", NullValueHandling = NullValueHandling.Ignore)]
        public double? MinStars { get; set; }

        [JsonProperty("max_stars", NullValueHandling = NullValueHandling.Ignore)]
        public double? MaxStars { get; set; }

        [JsonProperty("min_bpm", NullValueHandling = NullValueHandling.Ignore)]
        public double? MinBpm { get; set; }

        [JsonProperty("max_bpm", NullValueHandling = NullValueHandling.Ignore)]
        public double? MaxBpm { get; set; }

        [JsonProperty("min_length", NullValueHandling = NullValueHandling.Ignore)]
        public int? MinLength { get; set; }

        [JsonProperty("max_length", NullValueHandling = NullValueHandling.Ignore)]
        public int? MaxLength { get; set; }

        [JsonProperty("new_days", NullValueHandling = NullValueHandling.Ignore)]
        public int? NewDays { get; set; }

        [JsonProperty("state", NullValueHandling = NullValueHandling.Ignore)]
        public string? State { get; set; }

        [JsonProperty("min_misses", NullValueHandling = NullValueHandling.Ignore)]
        public int? MinMisses { get; set; }

        [JsonProperty("max_misses", NullValueHandling = NullValueHandling.Ignore)]
        public int? MaxMisses { get; set; }

        [JsonProperty("min_accuracy", NullValueHandling = NullValueHandling.Ignore)]
        public double? MinAccuracy { get; set; }

        [JsonProperty("max_accuracy", NullValueHandling = NullValueHandling.Ignore)]
        public double? MaxAccuracy { get; set; }

        [JsonProperty("min_value", NullValueHandling = NullValueHandling.Ignore)]
        public long? MinValue { get; set; }

        [JsonProperty("max_value", NullValueHandling = NullValueHandling.Ignore)]
        public long? MaxValue { get; set; }

        [JsonProperty("min_headroom", NullValueHandling = NullValueHandling.Ignore)]
        public long? MinHeadroom { get; set; }

        [JsonProperty("sort", NullValueHandling = NullValueHandling.Ignore)]
        public string? Sort { get; set; }

        [JsonProperty("limit", NullValueHandling = NullValueHandling.Ignore)]
        public int? Limit { get; set; }

        public APIDynamicCollectionRules Clone() => new APIDynamicCollectionRules
        {
            Ruleset = Ruleset,
            Variant = Variant,
            Query = Query,
            Status = Status != null ? new List<string>(Status) : null,
            SourceCollectionId = SourceCollectionId,
            MinStars = MinStars,
            MaxStars = MaxStars,
            MinBpm = MinBpm,
            MaxBpm = MaxBpm,
            MinLength = MinLength,
            MaxLength = MaxLength,
            NewDays = NewDays,
            State = State,
            MinMisses = MinMisses,
            MaxMisses = MaxMisses,
            MinAccuracy = MinAccuracy,
            MaxAccuracy = MaxAccuracy,
            MinValue = MinValue,
            MaxValue = MaxValue,
            MinHeadroom = MinHeadroom,
            Sort = Sort,
            Limit = Limit,
        };
    }

    /// <summary>
    /// A saved set of rules.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIDynamicCollection
    {
        public const int MAX_COUNT = 30;

        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("rules")]
        public APIDynamicCollectionRules Rules { get; set; } = new APIDynamicCollectionRules();

        [JsonProperty("created_at", NullValueHandling = NullValueHandling.Ignore)]
        public DateTimeOffset? CreatedAt { get; set; }

        [JsonProperty("updated_at", NullValueHandling = NullValueHandling.Ignore)]
        public DateTimeOffset? UpdatedAt { get; set; }
    }

    /// <summary>
    /// The player's dynamic collections.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIDynamicCollectionList
    {
        [JsonProperty("dynamic_collections")]
        public List<APIDynamicCollection> DynamicCollections { get; set; } = new List<APIDynamicCollection>();
    }

    /// <summary>
    /// A difficulty matched by rules, with the player's best on it.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIDynamicCollectionBeatmap : APIBeatmapCollectionBeatmap
    {
        [JsonProperty("score")]
        public long? Score { get; set; }

        [JsonProperty("accuracy")]
        public double? Accuracy { get; set; }

        [JsonProperty("misses")]
        public int? Misses { get; set; }

        [JsonProperty("value")]
        public long? Value { get; set; }
    }

    /// <summary>
    /// What rules match right now.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIDynamicCollectionEvaluation
    {
        [JsonProperty("id", NullValueHandling = NullValueHandling.Ignore)]
        public long? Id { get; set; }

        [JsonProperty("name", NullValueHandling = NullValueHandling.Ignore)]
        public string? Name { get; set; }

        [JsonProperty("rules")]
        public APIDynamicCollectionRules Rules { get; set; } = new APIDynamicCollectionRules();

        [JsonProperty("evaluated_at", NullValueHandling = NullValueHandling.Ignore)]
        public DateTimeOffset? EvaluatedAt { get; set; }

        [JsonProperty("total")]
        public int Total { get; set; }

        [JsonProperty("not_applicable", NullValueHandling = NullValueHandling.Ignore)]
        public int NotApplicable { get; set; }

        [JsonProperty("truncated")]
        public bool Truncated { get; set; }

        [JsonProperty("beatmaps")]
        public List<APIDynamicCollectionBeatmap> Beatmaps { get; set; } = new List<APIDynamicCollectionBeatmap>();
    }

    #endregion

    #region K. Collection leaderboard

    public class APICollectionMapScore
    {
        [JsonProperty("beatmap_id")]
        public long BeatmapId { get; set; }

        [JsonProperty("score")]
        public long Score { get; set; }

        [JsonProperty("accuracy")]
        public double Accuracy { get; set; }

        [JsonProperty("full_combo")]
        public bool FullCombo { get; set; }

        [JsonProperty("counts_ranked")]
        public bool CountsRanked { get; set; }
    }

    /// <summary>
    /// One player's standing on a collection.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionLeaderboardEntry
    {
        [JsonProperty("beatmap_scores")]
        public List<APICollectionMapScore> BeatmapScores { get; set; } = new List<APICollectionMapScore>();

        [JsonProperty("rank")]
        public int Rank { get; set; }

        [JsonProperty("user_id")]
        public long UserId { get; set; }

        [JsonProperty("username")]
        public string Username { get; set; } = string.Empty;

        [JsonProperty("ranked_score")]
        public long RankedScore { get; set; }

        [JsonProperty("completions")]
        public int Completions { get; set; }

        [JsonProperty("full_combos")]
        public int FullCombos { get; set; }

        /// <summary>
        /// Average accuracy in 0..1 range over passed maps.
        /// </summary>
        [JsonProperty("average_accuracy")]
        public double AverageAccuracy { get; set; }
    }

    /// <summary>
    /// A page of a collection's leaderboard.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionLeaderboard
    {
        [JsonProperty("revision")]
        public int Revision { get; set; }

        [JsonProperty("metric")]
        public string Metric { get; set; } = @"ranked_score";

        [JsonProperty("ruleset")]
        public string Ruleset { get; set; } = @"osu";

        [JsonProperty("variant")]
        public string Variant { get; set; } = @"vanilla";

        [JsonProperty("scope")]
        public string Scope { get; set; } = @"global";

        [JsonProperty("period")]
        public string Period { get; set; } = @"all";

        [JsonProperty("week_start")]
        public DateTimeOffset? WeekStart { get; set; }

        [JsonProperty("week_end")]
        public DateTimeOffset? WeekEnd { get; set; }

        [JsonProperty("map_count")]
        public int MapCount { get; set; }

        [JsonProperty("page")]
        public int Page { get; set; } = 1;

        [JsonProperty("has_more")]
        public bool HasMore { get; set; }

        [JsonProperty("entries")]
        public List<APIBeatmapCollectionLeaderboardEntry> Entries { get; set; } = new List<APIBeatmapCollectionLeaderboardEntry>();

        [JsonProperty("me")]
        public APIBeatmapCollectionLeaderboardEntry? Me { get; set; }
    }

    #endregion

    #region M. Subscriptions & changes

    /// <summary>
    /// How much the player's subscriptions have changed.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionUpdatesSummary
    {
        [JsonProperty("unseen_collections")]
        public int UnseenCollections { get; set; }

        [JsonProperty("unseen_changes")]
        public int UnseenChanges { get; set; }
    }

    /// <summary>
    /// What one revision of a collection changed.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionChange
    {
        [JsonProperty("revision")]
        public int Revision { get; set; }

        [JsonProperty("at")]
        public DateTimeOffset At { get; set; }

        [JsonProperty("added")]
        public List<long> Added { get; set; } = new List<long>();

        [JsonProperty("removed")]
        public List<long> Removed { get; set; } = new List<long>();

        [JsonProperty("reordered")]
        public bool Reordered { get; set; }

        [JsonProperty("fields")]
        public List<string> Fields { get; set; } = new List<string>();
    }

    /// <summary>
    /// A collection's history since a revision.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionChangesResponse
    {
        [JsonProperty("revision")]
        public int Revision { get; set; }

        [JsonProperty("since")]
        public int Since { get; set; }

        [JsonProperty("reset")]
        public bool Reset { get; set; }

        [JsonProperty("has_more")]
        public bool HasMore { get; set; }

        [JsonProperty("changes")]
        public List<APIBeatmapCollectionChange> Changes { get; set; } = new List<APIBeatmapCollectionChange>();
    }

    #endregion
}
