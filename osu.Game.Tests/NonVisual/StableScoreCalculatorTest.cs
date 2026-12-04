// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>
    /// Plays the scosu server scored with its own stable score calculator (scosu-rust's <c>src/stable_score/shared_plays.rs</c>):
    /// <see cref="StableScoreCalculator"/> must give each the same score, or the score shown in game differs from the leaderboard's.
    /// The server's <c>make score-plays</c> writes <c>Resources/scosu-stable-score-plays.json</c> again after a change.
    /// </summary>
    [TestFixture]
    public class StableScoreCalculatorTest
    {
        [TestCaseSource(nameof(sharedPlays))]
        public void TestServerScore(SharedPlay play)
        {
            // lazer's own multiplier code (through StableScoreCalculator.ScoreMultiplier), against the server's port of it.
            var ruleset = rulesets[play.RulesetId];
            var difficulty = new BeatmapDifficulty
            {
                CircleSize = play.Attributes.CircleSize,
                DrainRate = play.Attributes.DrainRate,
                OverallDifficulty = play.Attributes.OverallDifficulty,
            };
            double multiplier = StableScoreCalculator.ScoreMultiplier(ruleset, difficulty, play.Mods.Select(m => m.ToMod(ruleset)));

            long score = StableScoreCalculator.Calculate(play.Attributes, play.RulesetId, play.Statistics, play.MaximumStatistics, play.MaxCombo, multiplier,
                play.Stars, play.JudgementOrder);

            Assert.That(score, Is.EqualTo(play.Score));
        }

        /// <summary>
        /// The server doesn't know the notes of an osu! beatmap converted to osu!mania (its attributes say 0), so song select's maximum
        /// counts them from lazer's conversion: it is then the score of a perfect play on it, as the server scores one.
        /// </summary>
        [Test]
        public void TestConvertedManiaMaximum()
        {
            var attributes = new StableScoreAttributes();
            var perfect = new Dictionary<HitResult, int> { [HitResult.Perfect] = 3440, [HitResult.IgnoreHit] = 626 };

            Assert.That(StableScoreCalculator.MaximumScore(attributes, 3, 1, 4.2), Is.Zero);

            long maximum = StableScoreCalculator.MaximumScore(attributes, 3, 1.12, 4.2, perfect);
            Assert.That(maximum, Is.Positive);
            Assert.That(maximum, Is.EqualTo(StableScoreCalculator.Calculate(attributes, 3, perfect, perfect, 3440, 1.12, 4.2)));
        }

        /// <summary>
        /// osu!mania's score: the combo doesn't count, the star rating raises it, and a play never counts more notes than a beatmap made for mania has.
        /// </summary>
        [Test]
        public void TestManiaScore()
        {
            var attributes = new StableScoreAttributes { ObjectCount = 100 };
            var maximum = new Dictionary<HitResult, int> { [HitResult.Perfect] = 100 };
            var play = new Dictionary<HitResult, int> { [HitResult.Perfect] = 90, [HitResult.Miss] = 10 };

            long score(IReadOnlyDictionary<HitResult, int> statistics, int maxCombo, double stars = 4, string? order = null)
                => StableScoreCalculator.Calculate(attributes, 3, statistics, maximum, maxCombo, 1, stars, order);

            Assert.That(score(play, 90, order: new string('P', 90) + new string('x', 10)),
                Is.EqualTo(score(play, 9, order: string.Concat(Enumerable.Repeat(new string('P', 9) + "x", 10)))));
            Assert.That(score(play, 90, stars: 6), Is.GreaterThan(score(play, 90)));

            var forged = new Dictionary<HitResult, int> { [HitResult.Perfect] = 1000 };
            Assert.That(score(forged, 1000), Is.EqualTo(StableScoreCalculator.MaximumScore(attributes, 3, 1, 4)));
        }

        private static readonly Ruleset[] rulesets ={ new OsuRuleset(), new TaikoRuleset(), new CatchRuleset(), new ManiaRuleset() };

        private static IEnumerable<TestCaseData> sharedPlays() => loadSharedPlays().Select(play => new TestCaseData(play).SetName(play.Name));

        private static List<SharedPlay> loadSharedPlays()
        {
            using (var stream = TestResources.OpenResource("scosu-stable-score-plays.json"))
            using (var reader = new StreamReader(stream))
                return JsonConvert.DeserializeObject<List<SharedPlay>>(reader.ReadToEnd())!;
        }

        public class SharedPlay
        {
            [JsonProperty("name")]
            public string Name { get; set; } = string.Empty;

            [JsonProperty("ruleset_id")]
            public int RulesetId { get; set; }

            [JsonProperty("attributes")]
            public StableScoreAttributes Attributes { get; set; } = new StableScoreAttributes();

            [JsonProperty("statistics")]
            public Dictionary<HitResult, int> Statistics { get; set; } = new Dictionary<HitResult, int>();

            [JsonProperty("maximum_statistics")]
            public Dictionary<HitResult, int> MaximumStatistics { get; set; } = new Dictionary<HitResult, int>();

            [JsonProperty("max_combo")]
            public int MaxCombo { get; set; }

            [JsonProperty("mods")]
            public List<APIMod> Mods { get; set; } = new List<APIMod>();

            [JsonProperty("judgement_order")]
            public string? JudgementOrder { get; set; }

            /// <summary>
            /// The beatmap's star rating with the play's mods (only osu!mania's score uses it).
            /// </summary>
            [JsonProperty("stars")]
            public double Stars { get; set; }

            [JsonProperty("score")]
            public long Score { get; set; }

            public override string ToString() => Name;
        }
    }
}
