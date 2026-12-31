// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Responses
{
    /// <summary>
    /// scosu: response from <c>GET /api/v2/smart-picks/goals</c>, the ranked score the next ranks need.
    /// </summary>
    public class APISmartPickGoals
    {
        /// <summary>
        /// <c>null</c> without ranked score.
        /// </summary>
        [JsonProperty(@"rank")]
        public int? Rank { get; set; }

        [JsonProperty(@"ranked_score")]
        public long RankedScore { get; set; }

        /// <summary>
        /// The next players above and the nearest round ranks, the closest first.
        /// </summary>
        [JsonProperty(@"goals")]
        public List<APISmartPickGoal> Goals { get; set; } = new List<APISmartPickGoal>();
    }

    public class APISmartPickGoal
    {
        [JsonProperty(@"rank")]
        public int Rank { get; set; }

        [JsonProperty(@"username")]
        public string? Username { get; set; }

        /// <summary>
        /// The ranked score to gain to pass them.
        /// </summary>
        [JsonProperty(@"needed")]
        public long Needed { get; set; }
    }
}
