// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Responses
{
    /// <summary>
    /// scosu: response from <c>GET /api/v2/smart-picks</c>.
    /// </summary>
    public class APISmartPicksResponse
    {
        [JsonProperty(@"picks")]
        public List<APISmartPick> Picks { get; set; } = new List<APISmartPick>();

        /// <summary>
        /// Whether asking again with these picks left out can give others. <c>null</c> from servers that also
        /// don't know the filters and sort orders of <see cref="GetSmartPicksRequest.Options"/>.
        /// </summary>
        [JsonProperty(@"has_more")]
        public bool? HasMore { get; set; }
    }

    public class APISmartPick
    {
        [JsonProperty(@"beatmap_id")]
        public int BeatmapId { get; set; }

        [JsonProperty(@"beatmapset_id")]
        public int BeatmapSetId { get; set; }

        [JsonProperty(@"title")]
        public string Title { get; set; } = string.Empty;

        [JsonProperty(@"artist")]
        public string Artist { get; set; } = string.Empty;

        [JsonProperty(@"creator")]
        public string Creator { get; set; } = string.Empty;

        [JsonProperty(@"difficulty")]
        public string Difficulty { get; set; } = string.Empty;

        [JsonProperty(@"status")]
        public string Status { get; set; } = string.Empty;

        [JsonProperty(@"stars")]
        public double Stars { get; set; }

        [JsonProperty(@"length_seconds")]
        public int LengthSeconds { get; set; }

        [JsonProperty(@"bpm")]
        public double BPM { get; set; }

        [JsonProperty(@"ar")]
        public double AR { get; set; }

        [JsonProperty(@"od")]
        public double OD { get; set; }

        [JsonProperty(@"reason")]
        public string Reason { get; set; } = string.Empty;

        [JsonProperty(@"explanation")]
        public string Explanation { get; set; } = string.Empty;

        [JsonProperty(@"best_score")]
        public long BestScore { get; set; }

        [JsonProperty(@"target_score")]
        public long TargetScore { get; set; }

        [JsonProperty(@"estimated_gain")]
        public long EstimatedGain { get; set; }

        /// <summary>
        /// What the player would likely gain, from what they usually reach on similar maps (<see cref="EstimatedGain"/> is
        /// a full combo's). <c>null</c> from servers that don't send it.
        /// </summary>
        [JsonProperty(@"likely_gain")]
        public long? LikelyGain { get; set; }

        [JsonProperty(@"accuracy")]
        public double Accuracy { get; set; }

        /// <summary>
        /// <c>almost_fc</c>, <c>improve</c> or <c>discover</c> (empty from servers that don't send it).
        /// </summary>
        [JsonProperty(@"kind")]
        public string Kind { get; set; } = string.Empty;

        /// <summary>
        /// Up to three short chips on what the pick is ("Almost FC", "3 similar players", ...).
        /// </summary>
        [JsonProperty(@"tags")]
        public List<string> Tags { get; set; } = new List<string>();

        /// <summary>
        /// The best score's combo, 0 for a map not played yet.
        /// </summary>
        [JsonProperty(@"combo")]
        public int Combo { get; set; }

        /// <summary>
        /// The map's maximum combo when the best score is known, otherwise 0.
        /// </summary>
        [JsonProperty(@"max_combo")]
        public int MaxCombo { get; set; }
    }
}
