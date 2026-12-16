// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Responses
{
    /// <summary>
    /// A named, player-made list of beatmap difficulties kept on the server (a scosu server feature).
    /// Not to be confused with the local <see cref="Collections.BeatmapCollection"/>, which only lives on this device.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollection
    {
        /// <summary>
        /// The most characters a collection's name may have, once trimmed.
        /// </summary>
        public const int MAX_NAME_LENGTH = 80;

        /// <summary>
        /// The most characters a collection's description may have.
        /// </summary>
        public const int MAX_DESCRIPTION_LENGTH = 500;

        /// <summary>
        /// The most (unique) difficulties a collection may hold.
        /// </summary>
        public const int MAX_BEATMAPS = 500;

        /// <summary>
        /// How many collections a page of a list holds.
        /// </summary>
        public const int PAGE_SIZE = 24;

        /// <summary>
        /// Maximum number of structured tags a collection may have.
        /// </summary>
        public const int MAX_TAGS = 10;

        /// <summary>
        /// Maximum length of a structured tag value.
        /// </summary>
        public const int MAX_TAG_VALUE_LENGTH = 32;

        /// <summary>
        /// Allowed structured tag categories from the server contract.
        /// </summary>
        public static readonly string[] ValidTagCategories = { @"genre", @"skill", @"style", @"purpose", @"mood", @"other" };

        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("owner_id")]
        public long OwnerId { get; set; }

        [JsonProperty("owner_name")]
        public string OwnerName { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Empty without one.
        /// </summary>
        [JsonProperty("description")]
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Whether everyone can find and see it, rather than only its owner.
        /// </summary>
        [JsonProperty("is_public")]
        public bool IsPublic { get; set; }

        [JsonProperty("beatmap_count")]
        public int BeatmapCount { get; set; }

        /// <summary>
        /// The beatmap set whose cover shows for the collection; 0 when it is empty.
        /// </summary>
        [JsonProperty("cover_beatmapset_id")]
        public long CoverBeatmapSetId { get; set; }

        /// <summary>
        /// Whether the current viewer has favourited this collection.
        /// </summary>
        [JsonProperty("is_favourite", NullValueHandling = NullValueHandling.Ignore)]
        public bool IsFavourite { get; set; }

        /// <summary>
        /// Number of unrestricted players who have favourited this collection.
        /// </summary>
        [JsonProperty("favourite_count", NullValueHandling = NullValueHandling.Ignore)]
        public int FavouriteCount { get; set; }

        /// <summary>
        /// Mean star rating across all difficulties in the collection; 0 when empty.
        /// </summary>
        [JsonProperty("average_stars", NullValueHandling = NullValueHandling.Ignore)]
        public double AverageStars { get; set; }

        /// <summary>
        /// Lowest BPM among difficulties in the collection; 0 when empty or unknown.
        /// </summary>
        [JsonProperty("min_bpm", NullValueHandling = NullValueHandling.Ignore)]
        public double MinBpm { get; set; }

        /// <summary>
        /// Highest BPM among difficulties in the collection; 0 when empty or unknown.
        /// </summary>
        [JsonProperty("max_bpm", NullValueHandling = NullValueHandling.Ignore)]
        public double MaxBpm { get; set; }

        /// <summary>
        /// Total length of all difficulties in the collection, in seconds.
        /// </summary>
        [JsonProperty("duration_seconds", NullValueHandling = NullValueHandling.Ignore)]
        public int DurationSeconds { get; set; }

        /// <summary>
        /// Monotonic revision bumped on every change to metadata, members, order, tags, or appearance.
        /// </summary>
        [JsonProperty("revision", NullValueHandling = NullValueHandling.Ignore)]
        public int Revision { get; set; }

        /// <summary>
        /// Structured tags attached to this collection.
        /// </summary>
        [JsonProperty("tags", NullValueHandling = NullValueHandling.Ignore)]
        public List<APIBeatmapCollectionTag> Tags { get; set; } = new List<APIBeatmapCollectionTag>();

        /// <summary>
        /// Cover mode: "auto" or "set". Anything else is shown like "auto".
        /// </summary>
        [JsonProperty("cover_mode", NullValueHandling = NullValueHandling.Ignore)]
        public string CoverMode { get; set; } = @"auto";

        /// <summary>
        /// Optional hex accent colour ("#rrggbb").
        /// </summary>
        [JsonProperty("accent_colour", NullValueHandling = NullValueHandling.Ignore)]
        public string? AccentColour { get; set; }

        /// <summary>
        /// Up to 4 distinct beatmapset IDs in collection order for automatic mosaic cover artwork.
        /// </summary>
        [JsonProperty("art_beatmapset_ids", NullValueHandling = NullValueHandling.Ignore)]
        public List<long> ArtBeatmapSetIds { get; set; } = new List<long>();

        /// <summary>
        /// Whether the current viewer is subscribed to updates on this collection.
        /// </summary>
        [JsonProperty("is_subscribed", NullValueHandling = NullValueHandling.Ignore)]
        public bool IsSubscribed { get; set; }

        /// <summary>
        /// Number of unseen revisions since the viewer's last visit; null unless subscribed.
        /// </summary>
        [JsonProperty("unseen_changes", NullValueHandling = NullValueHandling.Ignore)]
        public int? UnseenChanges { get; set; }

        /// <summary>
        /// Number of players subscribed to this collection.
        /// </summary>
        [JsonProperty("subscriber_count", NullValueHandling = NullValueHandling.Ignore)]
        public int SubscriberCount { get; set; }

        public bool IsFull => BeatmapCount >= MAX_BEATMAPS;

        /// <summary>
        /// A copy of this summary (without any difficulties of a <see cref="APIBeatmapCollectionDetail"/>).
        /// </summary>
        public APIBeatmapCollection CopySummary() => new APIBeatmapCollection
        {
            Id = Id,
            OwnerId = OwnerId,
            OwnerName = OwnerName,
            Name = Name,
            Description = Description,
            IsPublic = IsPublic,
            BeatmapCount = BeatmapCount,
            CoverBeatmapSetId = CoverBeatmapSetId,
            IsFavourite = IsFavourite,
            FavouriteCount = FavouriteCount,
            AverageStars = AverageStars,
            MinBpm = MinBpm,
            MaxBpm = MaxBpm,
            DurationSeconds = DurationSeconds,
            Revision = Revision,
            Tags = Tags != null ? new List<APIBeatmapCollectionTag>(Tags) : new List<APIBeatmapCollectionTag>(),
            CoverMode = CoverMode,
            AccentColour = AccentColour,
            ArtBeatmapSetIds = ArtBeatmapSetIds != null ? new List<long>(ArtBeatmapSetIds) : new List<long>(),
            IsSubscribed = IsSubscribed,
            UnseenChanges = UnseenChanges,
            SubscriberCount = SubscriberCount,
        };

        /// <summary>
        /// Validates a hex accent colour in "#rrggbb" format.
        /// </summary>
        public static bool IsValidAccentColour(string? hex)
        {
            if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#')
                return false;

            for (int i = 1; i < 7; i++)
            {
                char c = hex[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// <paramref name="category"/> as one of <see cref="ValidTagCategories"/>, or "other".
        /// </summary>
        public static string NormaliseTagCategory(string? category)
        {
            if (string.IsNullOrWhiteSpace(category))
                return @"other";

            string trimmed = category.Trim().ToLowerInvariant();
            foreach (string valid in ValidTagCategories)
            {
                if (trimmed == valid)
                    return valid;
            }

            return @"other";
        }

        /// <summary>
        /// <paramref name="value"/> reduced to what the server accepts: lowercase letters, digits, single spaces and <c>-.+'/</c>.
        /// </summary>
        public static string NormaliseTagValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var sb = new StringBuilder();
            bool prevSpace = false;
            int length = 0;

            foreach (var rune in value.Trim().ToLowerInvariant().EnumerateRunes())
            {
                if (Rune.IsLetterOrDigit(rune) || rune.Value is '-' or '.' or '+' or '\'' or '/')
                {
                    sb.Append(rune.ToString());
                    prevSpace = false;
                    length++;
                }
                else if (Rune.IsWhiteSpace(rune) && !prevSpace && sb.Length > 0)
                {
                    sb.Append(' ');
                    prevSpace = true;
                    length++;
                }

                if (length >= MAX_TAG_VALUE_LENGTH)
                    break;
            }

            return sb.ToString().Trim();
        }

        /// <summary>
        /// Whether <paramref name="tag"/> has a known category and something left of its value once normalised.
        /// </summary>
        public static bool IsValidTag(APIBeatmapCollectionTag? tag)
        {
            if (tag == null)
                return false;

            string cat = NormaliseTagCategory(tag.Category);
            if (!string.Equals(cat, tag.Category?.Trim(), StringComparison.OrdinalIgnoreCase))
                return false;

            // Normalising already cuts to the longest allowed.
            return NormaliseTagValue(tag.Value).Length > 0;
        }

        /// <summary>
        /// The <c>tags</c> query parameter: up to <see cref="MAX_TAGS"/> distinct "category:value" pairs separated by commas.
        /// </summary>
        public static string FormatTagQuery(IEnumerable<APIBeatmapCollectionTag>? tags)
        {
            if (tags == null)
                return string.Empty;

            var parts = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var tag in tags)
            {
                string cat = NormaliseTagCategory(tag.Category);
                string val = NormaliseTagValue(tag.Value);
                if (val.Length == 0)
                    continue;

                string key = $@"{cat}:{val}";
                if (seen.Add(key))
                    parts.Add(key);

                if (parts.Count >= MAX_TAGS)
                    break;
            }

            return string.Join(',', parts);
        }

        /// <summary>
        /// <paramref name="name"/> as the server keeps it: trimmed, at most <see cref="MAX_NAME_LENGTH"/> Unicode scalar values.
        /// </summary>
        public static string NormaliseName(string name) => Truncate(name.Trim(), MAX_NAME_LENGTH).Trim();

        /// <summary>
        /// <paramref name="description"/> as the server keeps it: trimmed, at most <see cref="MAX_DESCRIPTION_LENGTH"/> Unicode scalar values.
        /// </summary>
        public static string NormaliseDescription(string description) => Truncate(description.Trim(), MAX_DESCRIPTION_LENGTH).Trim();

        /// <summary>
        /// Whether <paramref name="name"/> is one the server accepts: 1–<see cref="MAX_NAME_LENGTH"/> Unicode scalar values once trimmed.
        /// </summary>
        public static bool IsValidName(string name)
        {
            int count = CountUnicodeScalars(name.Trim());
            return count > 0 && count <= MAX_NAME_LENGTH;
        }

        /// <summary>
        /// Whether <paramref name="description"/> is one the server accepts: at most <see cref="MAX_DESCRIPTION_LENGTH"/> Unicode scalar values once trimmed.
        /// </summary>
        public static bool IsValidDescription(string description)
            => CountUnicodeScalars(description.Trim()) <= MAX_DESCRIPTION_LENGTH;

        /// <summary>
        /// Counts valid Unicode scalar values in <paramref name="text"/>, matching Rust <c>str::chars().count()</c> and web code-point counting.
        /// </summary>
        public static int CountUnicodeScalars(string text)
        {
            int count = 0;
            ReadOnlySpan<char> span = text.AsSpan();
            int index = 0;

            while (index < span.Length)
            {
                var status = Rune.DecodeFromUtf16(span[index..], out _, out int charsConsumed);
                if (status == OperationStatus.Done)
                    count++;

                index += Math.Max(1, charsConsumed);
            }

            return count;
        }

        /// <summary>
        /// <paramref name="text"/> cut to at most <paramref name="max"/> Unicode scalar values, preserving surrogate pairs and dropping any invalid surrogates.
        /// </summary>
        public static string Truncate(string text, int max)
        {
            if (max <= 0 || text.Length == 0)
                return string.Empty;

            ReadOnlySpan<char> span = text.AsSpan();
            int scalarCount = 0;
            int index = 0;
            StringBuilder? builder = null;

            while (index < span.Length)
            {
                if (scalarCount >= max)
                    return builder != null ? builder.ToString() : text[..index];

                var status = Rune.DecodeFromUtf16(span[index..], out _, out int charsConsumed);

                if (status == OperationStatus.Done)
                {
                    if (builder != null)
                        builder.Append(span.Slice(index, charsConsumed));

                    scalarCount++;
                    index += charsConsumed;
                }
                else
                {
                    builder ??= new StringBuilder(text.Length).Append(span[..index]);
                    index += Math.Max(1, charsConsumed);
                }
            }

            return builder != null ? builder.ToString() : text;
        }
    }

    /// <summary>
    /// A <see cref="APIBeatmapCollection"/> with its difficulties, in the order they were added.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionDetail : APIBeatmapCollection
    {
        [JsonProperty("beatmaps")]
        public List<APIBeatmapCollectionBeatmap> Beatmaps { get; set; } = new List<APIBeatmapCollectionBeatmap>();
    }

    /// <summary>
    /// A difficulty in a <see cref="APIBeatmapCollectionDetail"/>.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionBeatmap
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("beatmapset_id")]
        public long BeatmapSetId { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; } = string.Empty;

        [JsonProperty("artist")]
        public string Artist { get; set; } = string.Empty;

        [JsonProperty("difficulty")]
        public string Difficulty { get; set; } = string.Empty;

        [JsonProperty("stars")]
        public double Stars { get; set; }

        /// <summary>
        /// The short name of the difficulty's ruleset: osu, taiko, fruits or mania.
        /// </summary>
        [JsonProperty("ruleset")]
        public string Ruleset { get; set; } = string.Empty;

        /// <summary>
        /// The difficulty's BPM; 0 when unknown.
        /// </summary>
        [JsonProperty("bpm", NullValueHandling = NullValueHandling.Ignore)]
        public double Bpm { get; set; }

        /// <summary>
        /// The difficulty's total length in seconds; 0 when unknown.
        /// </summary>
        [JsonProperty("length_seconds", NullValueHandling = NullValueHandling.Ignore)]
        public int LengthSeconds { get; set; }

        /// <summary>
        /// Lowercase MD5 checksum of the difficulty's .osu file, or null when unknown.
        /// </summary>
        [JsonProperty("checksum", NullValueHandling = NullValueHandling.Ignore)]
        public string? Checksum { get; set; }

        /// <summary>
        /// The beatmap set's creator / mapper username.
        /// </summary>
        [JsonProperty("mapper", NullValueHandling = NullValueHandling.Ignore)]
        public string Mapper { get; set; } = string.Empty;

        /// <summary>
        /// Beatmap ranked status: ranked, approved, qualified, loved, pending, wip, graveyard.
        /// </summary>
        [JsonProperty("status", NullValueHandling = NullValueHandling.Ignore)]
        public string Status { get; set; } = string.Empty;

        /// <summary>
        /// "Artist - Title [Difficulty]".
        /// </summary>
        public override string ToString() => $@"{Artist} - {Title} [{Difficulty}]";
    }

    /// <summary>
    /// A structured tag on an online beatmap collection (category + value).
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionTag : IEquatable<APIBeatmapCollectionTag>
    {
        [JsonProperty("category")]
        public string Category { get; set; } = @"other";

        [JsonProperty("value")]
        public string Value { get; set; } = string.Empty;

        public APIBeatmapCollectionTag()
        {
        }

        public APIBeatmapCollectionTag(string category, string value)
        {
            Category = APIBeatmapCollection.NormaliseTagCategory(category);
            Value = APIBeatmapCollection.NormaliseTagValue(value);
        }

        public string Key => $@"{Category}:{Value}";

        public bool Equals(APIBeatmapCollectionTag? other)
            => other != null
               && string.Equals(Category, other.Category, StringComparison.OrdinalIgnoreCase)
               && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(object? obj) => Equals(obj as APIBeatmapCollectionTag);

        public override int GetHashCode() => HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(Category ?? string.Empty),
            StringComparer.OrdinalIgnoreCase.GetHashCode(Value ?? string.Empty));

        public override string ToString() => Key;
    }

    /// <summary>
    /// A page of a list of collections.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APIBeatmapCollectionList
    {
        [JsonProperty("collections")]
        public List<APIBeatmapCollection> Collections { get; set; } = new List<APIBeatmapCollection>();

        /// <summary>
        /// Whether a later page has more.
        /// </summary>
        [JsonProperty("has_more")]
        public bool HasMore { get; set; }
    }
}
