// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Responses
{
    /// <summary>
    /// A named, player-made list of beatmap difficulties kept on the server (a scosu server feature).
    /// Not to be confused with the local <see cref="Collections.BeatmapCollection"/>, which only lives on this device.
    /// </summary>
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
        };

        /// <summary>
        /// <paramref name="name"/> as the server keeps it: trimmed, at most <see cref="MAX_NAME_LENGTH"/> characters.
        /// </summary>
        public static string NormaliseName(string name) => Truncate(name.Trim(), MAX_NAME_LENGTH).Trim();

        /// <summary>
        /// <paramref name="description"/> as the server keeps it: trimmed, at most <see cref="MAX_DESCRIPTION_LENGTH"/> characters.
        /// </summary>
        public static string NormaliseDescription(string description) => Truncate(description.Trim(), MAX_DESCRIPTION_LENGTH).Trim();

        /// <summary>
        /// Whether <paramref name="name"/> is one the server accepts: 1–<see cref="MAX_NAME_LENGTH"/> characters once trimmed.
        /// </summary>
        public static bool IsValidName(string name)
        {
            string trimmed = name.Trim();
            return trimmed.Length > 0 && trimmed.Length <= MAX_NAME_LENGTH;
        }

        /// <summary>
        /// <paramref name="text"/> cut to at most <paramref name="max"/> UTF-16 code units, never between the halves of a surrogate pair.
        /// </summary>
        public static string Truncate(string text, int max)
        {
            if (text.Length <= max)
                return text;

            int length = max;
            if (length > 0 && char.IsHighSurrogate(text[length - 1]) && char.IsLowSurrogate(text[length]))
                length--;

            return text[..length];
        }
    }

    /// <summary>
    /// A <see cref="APIBeatmapCollection"/> with its difficulties, in the order they were added.
    /// </summary>
    public class APIBeatmapCollectionDetail : APIBeatmapCollection
    {
        [JsonProperty("beatmaps")]
        public List<APIBeatmapCollectionBeatmap> Beatmaps { get; set; } = new List<APIBeatmapCollectionBeatmap>();
    }

    /// <summary>
    /// A difficulty in a <see cref="APIBeatmapCollectionDetail"/>.
    /// </summary>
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
        /// "Artist - Title [Difficulty]".
        /// </summary>
        public override string ToString() => $@"{Artist} - {Title} [{Difficulty}]";
    }

    /// <summary>
    /// A page of a list of collections.
    /// </summary>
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
