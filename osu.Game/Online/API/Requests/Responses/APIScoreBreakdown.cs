// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using Newtonsoft.Json;

namespace osu.Game.Online.API.Requests.Responses
{
    /// <summary>
    /// How much of the beatmap's best osu!stable score a play earned, and what it lost (the website's score breakdown).
    /// </summary>
    public class APIScoreBreakdown
    {
        [JsonProperty("score_id")]
        public long ScoreId { get; set; }

        /// <summary>
        /// The play's osu!stable score.
        /// </summary>
        [JsonProperty("score")]
        public long Score { get; set; }

        /// <summary>
        /// The best osu!stable score the play could have had: the beatmap's with its mods, and all the bonus this client gives.
        /// </summary>
        [JsonProperty("max_score")]
        public long MaxScore { get; set; }

        /// <summary>
        /// <see cref="MaxScore"/> minus <see cref="Score"/>, never below 0.
        /// </summary>
        [JsonProperty("missing")]
        public long Missing { get; set; }

        /// <summary>
        /// Null where the gap can't be told apart by cause (osu! and osu!catch plays imported from osu!stable).
        /// </summary>
        [JsonProperty("split")]
        public ScoreSplit? Split { get; set; }

        /// <summary>
        /// The share of <see cref="MaxScore"/> the play earned, from 0 to 1.
        /// </summary>
        [JsonIgnore]
        public double Fraction => MaxScore <= 0 ? 0 : Math.Clamp((double)Score / MaxScore, 0, 1);

        public class ScoreSplit
        {
            /// <summary>
            /// What each cause cost, the most costly first. Together they are the whole <see cref="Missing"/>.
            /// </summary>
            [JsonProperty("parts")]
            public ScoreLoss[] Parts { get; set; } = Array.Empty<ScoreLoss>();

            /// <summary>
            /// False when the play has no judgement order, so what the combo breaks cost is an estimate.
            /// </summary>
            [JsonProperty("exact")]
            public bool Exact { get; set; }
        }

        public class ScoreLoss
        {
            /// <summary>
            /// The server's name for the cause (see <see cref="Screens.Ranking.ScoreLossCauses"/>).
            /// </summary>
            [JsonProperty("cause")]
            public string Cause { get; set; } = string.Empty;

            [JsonProperty("score")]
            public long Score { get; set; }
        }
    }
}
