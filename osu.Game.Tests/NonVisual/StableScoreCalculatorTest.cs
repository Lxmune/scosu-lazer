// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Game.Beatmaps;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Tests.Beatmaps;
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
        [TestCase(BeatmapOnlineStatus.Ranked, true)]
        [TestCase(BeatmapOnlineStatus.Approved, true)]
        [TestCase(BeatmapOnlineStatus.Loved, false)]
        [TestCase(BeatmapOnlineStatus.Qualified, false)]
        [TestCase(BeatmapOnlineStatus.Pending, false)]
        public void TestStatusesGivingRankedScore(BeatmapOnlineStatus status, bool gives)
            => Assert.That(StableScoreCalculator.GivesRankedScore(status), Is.EqualTo(gives));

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
        // Stable's bonus is what the server sends: a play can only earn the part lazer's own judgements give.
        [TestCase(0, 10, 4, 5400)]
        [TestCase(0, 10, 40, 9900)]
        [TestCase(0, 0, 0, 0)]
        [TestCase(1, 0, 3, 9900)]
        [TestCase(1, 0, 0, 0)]
        [TestCase(2, 0, 9, 9900)]
        [TestCase(2, 0, 2, 2200)]
        public void TestTheMaximumHasOnlyTheBonusLazerGives(int rulesetId, int smallBonus, int largeBonus, long expectedBonus)
        {
            var attributes = new StableScoreAttributes { AccuracyScore = 3000, ComboScore = 20_000, BonusScore = 9900, MaxCombo = 10, ObjectCount = 10 };
            var maximum = new Dictionary<HitResult, int> { [HitResult.Great] = 10, [HitResult.SmallBonus] = smallBonus, [HitResult.LargeBonus] = largeBonus };

            Assert.That(StableScoreCalculator.MaximumScore(attributes, rulesetId, 1.06, 0, maximum), Is.EqualTo(3000 + 21_200 + expectedBonus));
            // Not known: stable's.
            Assert.That(StableScoreCalculator.MaximumScore(attributes, rulesetId, 1.06, 0), Is.EqualTo(3000 + 21_200 + 9900));
        }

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

        /// <summary>
        /// A play in progress keeps a <see cref="StableScoreCalculator.ManiaScoreTable"/>: its osu!mania score must be exactly the one summed note by note,
        /// judgement after judgement, through rewinds, the star rating changing, and plays that count more notes than the beatmap has.
        /// </summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void TestManiaTableMatchesSum(int seed)
        {
            var random = new System.Random(seed);
            HitResult[] judgements = { HitResult.Perfect, HitResult.Great, HitResult.Good, HitResult.Ok, HitResult.Meh, HitResult.Miss, HitResult.IgnoreHit };

            int notes = 3000 + random.Next(3000);
            var attributes = new StableScoreAttributes { ObjectCount = seed == 3 ? 0 : notes - random.Next(500) };
            var maximum = new Dictionary<HitResult, int> { [HitResult.Perfect] = notes };
            var statistics = new Dictionary<HitResult, int>();
            var history = new Stack<HitResult>();

            var table = new StableScoreCalculator.ManiaScoreTable();
            double multiplier = new[] { 1, 0.5, 1.06, 1.12 }[seed];
            double stars = 1 + random.NextDouble() * 9;

            for (int step = 0; step < notes + 600; step++)
            {
                if (history.Count > 0 && random.Next(10) == 0)
                {
                    // Rewind a few judgements, latest first.
                    for (int i = random.Next(1, 30); i > 0 && history.Count > 0; i--)
                        statistics[history.Peek()] = statistics[history.Pop()] - 1;
                }
                else
                {
                    // Mostly good judgements, and more of them than the beatmap has at the end.
                    var result = judgements[random.Next(3) == 0 ? random.Next(judgements.Length) : 0];
                    statistics[result] = statistics.GetValueOrDefault(result) + 1;
                    history.Push(result);
                }

                if (step == notes / 2)
                    stars += 0.37;

                long summed = StableScoreCalculator.Calculate(attributes, 3, statistics, maximum, 0, multiplier, stars);
                long tabled = StableScoreCalculator.Calculate(attributes, 3, statistics, maximum, 0, multiplier, stars, maniaTable: table);

                Assert.That(tabled, Is.EqualTo(summed), $"step {step}");
            }
        }

        /// <summary>
        /// The same for a marathon beatmap's counts (Grand osuMAD has 81,634 scoring judgements), where the weights are far along their curve.
        /// </summary>
        [Test]
        public void TestManiaTableMatchesSumOnMarathon()
        {
            var attributes = new StableScoreAttributes { ObjectCount = 81634 };
            var maximum = new Dictionary<HitResult, int> { [HitResult.Perfect] = 81634 };
            var table = new StableScoreCalculator.ManiaScoreTable();

            foreach (var statistics in new[]
                     {
                         new Dictionary<HitResult, int> { [HitResult.Perfect] = 61144 },
                         new Dictionary<HitResult, int> { [HitResult.Perfect] = 70211, [HitResult.Great] = 8000, [HitResult.Good] = 1500, [HitResult.Ok] = 400, [HitResult.Meh] = 123, [HitResult.Miss] = 1400 },
                         new Dictionary<HitResult, int> { [HitResult.Perfect] = 30000, [HitResult.Meh] = 30000, [HitResult.Miss] = 30000 },
                         new Dictionary<HitResult, int> { [HitResult.Perfect] = 90000 },
                     })
            {
                long summed = StableScoreCalculator.Calculate(attributes, 3, statistics, maximum, 0, 1, 5.40483);
                long tabled = StableScoreCalculator.Calculate(attributes, 3, statistics, maximum, 0, 1, 5.40483, maniaTable: table);

                Assert.That(tabled, Is.EqualTo(summed));
            }
        }

        /// <summary>
        /// osu!, osu!taiko and osu!catch: the judgement order kept as a play goes on (<see cref="StableScoreCalculator.JudgementOrderTracker"/>) gives exactly
        /// the score of the order read whole, as judgements come and are taken back, and also when the order doesn't fit the statistics or the max combo.
        /// </summary>
        [TestCase(0, 0)]
        [TestCase(0, 1)]
        [TestCase(1, 2)]
        [TestCase(2, 3)]
        public void TestOrderTrackerMatchesOrder(int rulesetId, int seed)
        {
            var random = new Random(seed);
            var attributes = new StableScoreAttributes
            {
                ObjectCount = 3000, SliderCount = 800, NestedCount = 2500, NestedScore = 75_000, MaxCombo = 6000,
                AccuracyScore = 900_000, ComboScore = 40_000_000, BonusScore = 10_000,
            };
            var maximum = new Dictionary<HitResult, int> { [HitResult.Great] = 3000, [HitResult.LargeTickHit] = 2500, [HitResult.SmallBonus] = 100 };
            HitResult[] others = { HitResult.Ok, HitResult.Meh, HitResult.Miss, HitResult.LargeTickHit, HitResult.LargeTickMiss, HitResult.SliderTailHit, HitResult.ComboBreak, HitResult.Perfect, HitResult.Good };

            var tracker = new StableScoreCalculator.JudgementOrderTracker();
            var order = new StringBuilder();
            var statistics = new Dictionary<HitResult, int>();

            for (int step = 0; step < 6000; step++)
            {
                if (order.Length > 0 && random.NextDouble() < 0.1)
                {
                    var last = StableScoreCalculator.DecodeJudgement(order[^1])!.Value;
                    statistics[last]--;
                    order.Length--;
                    tracker.RemoveLast();
                }
                else
                {
                    var result = random.NextDouble() < 0.7 ? HitResult.Great : others[random.Next(others.Length)];
                    statistics[result] = statistics.GetValueOrDefault(result) + 1;
                    order.Append(StableScoreCalculator.EncodeJudgement(result)!.Value);
                    tracker.Add(result);
                }

                var runs = runsOf(order.ToString());
                int maxCombo = (int)runs.Max();

                // The combo value, to the last bit.
                Assert.That(tracker.ComboValue(statistics, maxCombo), Is.EqualTo(runs.Sum(run => (double)run * Math.Max((double)run - 1, 0) / 2)));

                // The score: with the order, and with orders that don't fit (both estimate the combo instead).
                var tampered = new Dictionary<HitResult, int>(statistics) { [HitResult.Great] = statistics.GetValueOrDefault(HitResult.Great) + 1 };

                foreach (var (playStatistics, playMaxCombo) in new[] { (statistics, maxCombo), (statistics, maxCombo + 1), (tampered, maxCombo) })
                {
                    long read = StableScoreCalculator.Calculate(attributes, rulesetId, playStatistics, maximum, playMaxCombo, 1.06, 0, order.ToString());
                    long tracked = StableScoreCalculator.Calculate(attributes, rulesetId, playStatistics, maximum, playMaxCombo, 1.06, 0, orderTracker: tracker);
                    Assert.That(tracked, Is.EqualTo(read), $"step {step}");
                }

                Assert.That(tracker.ComboValue(tampered, maxCombo), Is.Null);
                Assert.That(tracker.ComboValue(statistics, maxCombo + 1), Is.Null);
            }
        }

        /// <summary>
        /// A play's live stable score (<see cref="GameplayStableScore"/>) is the score of its judgement order, as judgements are applied and reverted (rewinding).
        /// </summary>
        [Test]
        public void TestGameplayScoreMatchesOrder()
        {
            var random = new Random(4);
            var ruleset = new OsuRuleset();
            var beatmap = new TestBeatmap(ruleset.RulesetInfo) { HitObjects = Enumerable.Range(0, 2000).Select(i => (HitObject)new HitCircle { StartTime = i * 100 }).ToList() };
            var attributes = new StableScoreAttributes { ObjectCount = 2000, MaxCombo = 2000, AccuracyScore = 600_000, ComboScore = 20_000_000 };
            var difficulty = new BeatmapDifficulty();
            var mods = Array.Empty<Mod>();

            var processor = new ScoreProcessor(ruleset);
            processor.ApplyBeatmap(beatmap);
            var stableScore = new GameplayStableScore(processor, ruleset, difficulty, mods) { Attributes = attributes };
            double multiplier = StableScoreCalculator.ScoreMultiplier(ruleset, difficulty, mods);
            var applied = new Stack<JudgementResult>();

            foreach (var hitObject in beatmap.HitObjects)
            {
                if (applied.Count > 0 && random.NextDouble() < 0.1)
                    processor.RevertResult(applied.Pop());

                var result = new JudgementResult(hitObject, hitObject.Judgement) { Type = random.NextDouble() < 0.8 ? HitResult.Great : random.NextDouble() < 0.5 ? HitResult.Ok : HitResult.Miss };
                processor.ApplyResult(result);
                applied.Push(result);

                long expected = StableScoreCalculator.Calculate(attributes, 0, processor.Statistics, processor.MaximumStatistics, processor.HighestCombo.Value, multiplier, 0,
                    stableScore.JudgementOrder);

                Assert.That(StableScoreCalculator.IsValidOrder(stableScore.JudgementOrder, processor.Statistics, processor.HighestCombo.Value), Is.True);
                Assert.That(stableScore.TotalScore.Value, Is.EqualTo(expected));
            }
        }

        /// <summary>
        /// The runs of combo of an order, as the server counts them (the last one included).
        /// </summary>
        private static List<long> runsOf(string order)
        {
            var runs = new List<long>();
            long combo = 0;

            foreach (char code in order)
            {
                if (StableScoreCalculator.DecodeJudgement(code)!.Value.IncreasesCombo())
                    combo++;
                else
                {
                    runs.Add(combo);
                    combo = 0;
                }
            }

            runs.Add(combo);
            return runs;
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
