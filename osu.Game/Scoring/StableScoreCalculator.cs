// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Game.Beatmaps;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.Scoring
{
    /// <summary>
    /// Computes the osu!stable score of a play the way servers that rank plays by it do (scosu's <c>stable_score::play_score</c>).
    /// </summary>
    /// <remarks>
    /// Stable's combo bonus depends on the order of judgements. When it isn't known, the combo part of a play
    /// that isn't a perfect full combo is the server's estimate.
    /// </remarks>
    public static class StableScoreCalculator
    {
        /// <summary>
        /// The stable score of a play so far.
        /// </summary>
        /// <param name="attributes">The beatmap's attributes, from the server.</param>
        /// <param name="rulesetId">The online ID of the ruleset played.</param>
        /// <param name="statistics">The judgements of the play.</param>
        /// <param name="maximumStatistics">The judgements of a perfect play on the beatmap.</param>
        /// <param name="maxCombo">The longest combo of the play.</param>
        /// <param name="multiplier">The <see cref="ScoreMultiplier"/> of the play's mods.</param>
        /// <param name="stars">The beatmap's star rating with the play's mods, which only osu!mania's score uses.</param>
        /// <param name="judgementOrder">The order of the play's judgements (see <see cref="EncodeJudgement"/>), if known.</param>
        public static long Calculate(StableScoreAttributes attributes, int rulesetId, IReadOnlyDictionary<HitResult, int> statistics,
                                     IReadOnlyDictionary<HitResult, int> maximumStatistics, int maxCombo, double multiplier, double stars,
                                     string? judgementOrder = null)
        {
            var play = new Play(statistics, maximumStatistics, maxCombo, parseOrder(judgementOrder, statistics, maxCombo));

            switch (rulesetId)
            {
                case 0:
                    return osuScore(attributes, play, multiplier);

                case 1:
                    return taikoScore(attributes, play, multiplier);

                case 2:
                    return catchScore(attributes, play, multiplier);

                case 3:
                    return maniaScore(attributes, play, multiplier, stars);

                default:
                    return 0;
            }
        }

        private static long osuScore(StableScoreAttributes attributes, Play play, double multiplier)
        {
            long great = play.Count(HitResult.Great);
            long ok = play.Count(HitResult.Ok);
            long meh = play.Count(HitResult.Meh);
            long hits = great + ok + meh;

            // Slider parts (heads, ticks, repeats, tails), in lazer's two layouts:
            // - normal: heads are judged like circles, ticks and repeats are large ticks, tails slider tails;
            // - Classic mod: heads, ticks and repeats are large ticks, tails small ticks (which don't add combo).
            // The share of parts hit tells how much of the beatmap's slider score the player got.
            long largeTicks = play.Count(HitResult.LargeTickHit);
            bool classicLayout = play.Has(HitResult.SmallTickHit) || play.Has(HitResult.SmallTickMiss);
            double nestedHits;
            long comboHits;

            if (classicLayout)
            {
                nestedHits = largeTicks + play.Count(HitResult.SmallTickHit);
                comboHits = hits + largeTicks;
            }
            else
            {
                long tails = play.Count(HitResult.SliderTailHit);
                // Which heads were hit is unknown: assume the same share as all circle-like judgements.
                double heads = attributes.SliderCount * ratio(hits, attributes.ObjectCount);
                nestedHits = largeTicks + tails + heads;
                comboHits = hits + largeTicks + tails;
            }

            double nestedShare = attributes.NestedCount > 0 ? Math.Clamp(nestedHits / attributes.NestedCount, 0, 1) : 1;
            long accuracyPart = 300 * great + 100 * ok + 50 * meh + round(attributes.NestedScore * nestedShare);

            // Combo bonus: the value of each hit (300 → 12, 100 → 4, 50 → 2) times its combo.
            double valueShare = hits == 0 ? 0 : (double)(12 * great + 4 * ok + 2 * meh) / (12 * hits);
            long breaks = play.Count(HitResult.Miss) + play.Count(HitResult.LargeTickMiss);
            double progress = comboProgress(attributes.MaxCombo, play, comboHits, breaks);
            long comboPart = round(attributes.ComboScore * multiplier * progress * valueShare);

            // Spinner bonus: 100 per spin, 1100 per bonus spin.
            long bonus = Math.Min(100 * play.Count(HitResult.SmallBonus) + 1100 * play.Count(HitResult.LargeBonus), attributes.BonusScore);

            return accuracyPart + comboPart + bonus;
        }

        private static long taikoScore(StableScoreAttributes attributes, Play play, double multiplier)
        {
            long great = play.Count(HitResult.Great);
            long ok = play.Count(HitResult.Ok);
            long hits = great + ok;
            // A taiko "good" (lazer's ok) is worth half a "great", including its combo bonus (150 / 25 against 300 / 25, as in osu!).
            double valueShare = hits == 0 ? 0 : (great + 0.5 * ok) / hits;
            double accuracyPart = attributes.AccuracyScore * ratio(hits, attributes.ObjectCount) * valueShare;

            double progress = comboProgress(attributes.MaxCombo, play, hits, play.Count(HitResult.Miss));
            double comboPart = attributes.ComboScore * multiplier * progress * valueShare;

            // stable and lazer count drum roll ticks and swell hits differently: use the share hit.
            long bonusHits = play.Count(HitResult.SmallBonus) + play.Count(HitResult.LargeBonus);
            long bonusMaximum = play.Maximum(HitResult.SmallBonus) + play.Maximum(HitResult.LargeBonus);
            double bonus = bonusMaximum > 0 ? attributes.BonusScore * ratio(bonusHits, bonusMaximum) : 0;

            return round(accuracyPart + comboPart + bonus);
        }

        private static long catchScore(StableScoreAttributes attributes, Play play, double multiplier)
        {
            long fruits = play.Count(HitResult.Great);
            long droplets = play.Count(HitResult.LargeTickHit);
            // Fruits 300, droplets 100, tiny droplets 10.
            long accuracyPart = 300 * fruits + 100 * droplets + 10 * play.Count(HitResult.SmallTickHit);

            long breaks = play.Count(HitResult.Miss) + play.Count(HitResult.LargeTickMiss);
            double progress = comboProgress(attributes.MaxCombo, play, fruits + droplets, breaks);
            long comboPart = round(attributes.ComboScore * multiplier * progress);

            // Bananas: 1100 each.
            long bonus = Math.Min(1100 * play.Count(HitResult.LargeBonus), attributes.BonusScore);
            return accuracyPart + comboPart + bonus;
        }

        /// <summary>
        /// The osu!mania judgements that score, best first, with their hit values. Misses are worth 0.
        /// </summary>
        private static readonly (HitResult Result, long Value)[] mania_hits =
        {
            (HitResult.Perfect, 320),
            (HitResult.Great, 300),
            (HitResult.Good, 200),
            (HitResult.Ok, 100),
            (HitResult.Meh, 50),
        };

        /// <summary>
        /// Every judgement an osu!mania note can get.
        /// </summary>
        private static readonly HitResult[] mania_judgements = mania_hits.Select(h => h.Result).Append(HitResult.Miss).ToArray();

        /// <remarks>
        /// osu!mania is scored with scosu-old's formula (scosu's <c>stable_score::mania</c>). The play's judgements are lined up best first;
        /// the note at position c (from 0) earns ⌊w(c) × value × multiplier × (1 + stars / 100) × 5⌋, where w(c) = (c / 1000)^0.3 + 2 / ((c / 1000)³ + 1).
        /// The first note earns nothing and the total stops at <see cref="int.MaxValue"/>. The combo doesn't count: a miss costs its note's value only.
        /// The beatmap's notes are the most the play's statistics account for, and never more than the server knows of (it only knows them for beatmaps
        /// made for mania, not for converted ones).
        /// </remarks>
        private static long maniaScore(StableScoreAttributes attributes, Play play, double multiplier, double stars)
        {
            long notes = Math.Max(mania_judgements.Sum(j => play.Maximum(j)), mania_judgements.Sum(j => play.Count(j)));
            if (attributes.ObjectCount > 0)
                notes = Math.Min(notes, attributes.ObjectCount);

            return maniaScore(notes, mania_hits.Select(h => (play.Count(h.Result), h.Value)), multiplier, stars);
        }

        /// <summary>
        /// scosu-old's sum over (count, value) judgements, best first. Never more than <paramref name="notes"/> judgements count.
        /// </summary>
        private static long maniaScore(long notes, IEnumerable<(long Count, long Value)> counts, double multiplier, double stars)
        {
            double difficulty = 1 + stars / 100;
            long total = 0;
            long position = 0;

            foreach (var (count, value) in counts)
            {
                for (long i = Math.Max(Math.Min(count, notes - position), 0); i > 0; i--)
                {
                    if (position > 0)
                    {
                        double x = position / 1000.0;
                        double weight = Math.Max(Math.Pow(x, 0.3), 0) + 2 / (Math.Pow(x, 3) + 1);
                        // Truncated like the server's (and scosu-old's) cast.
                        total += (long)(weight * (value * multiplier * difficulty) * 5);
                    }

                    position++;
                }
            }

            return Math.Clamp(total, 0, int.MaxValue);
        }

        /// <summary>
        /// The score multiplier of <paramref name="mods"/>: lazer's own (<see cref="Ruleset.CreateScoreMultiplierCalculator"/>), with scosu's exceptions:
        /// Relax and Autopilot count ×1 (their plays have their own leaderboards), and Difficulty Adjust's approach rate never changes it
        /// (a Difficulty Adjust that changes nothing else counts ×1). scosu's server ports the same code (<c>stable_score::mods</c>).
        /// </summary>
        /// <param name="ruleset">The ruleset played.</param>
        /// <param name="difficulty">The beatmap's own difficulty, which Difficulty Adjust is measured against.</param>
        /// <param name="mods">The mods, with their settings.</param>
        public static double ScoreMultiplier(Ruleset ruleset, IBeatmapDifficultyInfo difficulty, IEnumerable<Mod> mods)
        {
            var counted = new List<Mod>();

            foreach (var mod in mods)
            {
                if (mod.Acronym is "RX" or "AP")
                    continue;

                if (mod is ModDifficultyAdjust)
                {
                    // Settings that differ from the defaults. `extended_limits` changes nothing by itself: it only allows values outside 0-10.
                    var settings = new APIMod(mod);
                    settings.Settings.Remove("approach_rate");

                    if (settings.Settings.Keys.All(setting => setting == "extended_limits"))
                        continue;

                    counted.Add(settings.ToMod(ruleset));
                    continue;
                }

                counted.Add(mod);
            }

            return ruleset.CreateScoreMultiplierCalculator(new ScoreMultiplierContext(difficulty)).CalculateFor(counted);
        }

        /// <summary>
        /// The speeds lazer allows a speed mod (Double Time, Nightcore, Half Time, Daycore),
        /// or <c>null</c> for other mods (scosu's <c>scoring::speed_range</c>).
        /// </summary>
        private static (double Min, double Max)? speedRange(string acronym) => acronym switch
        {
            "DT" or "NC" => (1.01, 2),
            "HT" or "DC" => (0.5, 0.99),
            _ => null,
        };

        /// <summary>
        /// Whether the best scores on beatmaps with <paramref name="status"/> add up to players' ranked score (scosu's <c>scoring::RANKED_SCORE_STATUSES</c>).
        /// </summary>
        public static bool GivesRankedScore(BeatmapOnlineStatus status) => status is BeatmapOnlineStatus.Ranked or BeatmapOnlineStatus.Approved or BeatmapOnlineStatus.Loved;

        /// <summary>
        /// The score multiplier of <paramref name="mods"/> on <paramref name="beatmap"/>, and whether plays with them are ranked,
        /// on servers that rank plays by osu!stable score.
        /// </summary>
        public static (double Multiplier, bool Ranked) GetModEffects(Ruleset ruleset, IBeatmapInfo beatmap, IReadOnlyList<Mod> mods)
        {
            int rulesetId = ruleset.RulesetInfo.OnlineID;
            return (ScoreMultiplier(ruleset, beatmap.Difficulty, mods), mods.All(m => IsRankedMod(rulesetId, new APIMod(m))));
        }

        /// <summary>
        /// The stable score of a perfect play with mods of <paramref name="multiplier"/>: the most ranked score a beatmap can give with them.
        /// </summary>
        /// <param name="attributes">The beatmap's attributes, from the server.</param>
        /// <param name="rulesetId">The online ID of the ruleset played.</param>
        /// <param name="multiplier">The mods' <see cref="ScoreMultiplier"/>.</param>
        /// <param name="stars">The beatmap's star rating with the mods, which only osu!mania's maximum uses.</param>
        /// <param name="maximumStatistics">For osu!mania, the judgements of a perfect play on the beatmap as lazer converts it, which give the notes of an
        /// osu! beatmap converted to osu!mania (the server only knows them for beatmaps made for mania).</param>
        /// <returns>The maximum, or 0 where it isn't known (an osu! beatmap converted to osu!mania, without <paramref name="maximumStatistics"/>).</returns>
        public static long MaximumScore(StableScoreAttributes attributes, int rulesetId, double multiplier, double stars, IReadOnlyDictionary<HitResult, int>? maximumStatistics = null)
        {
            switch (rulesetId)
            {
                case 0:
                case 2:
                    return attributes.AccuracyScore + round(attributes.ComboScore * multiplier) + attributes.BonusScore;

                case 1:
                    return round(attributes.AccuracyScore + attributes.ComboScore * multiplier + attributes.BonusScore);

                case 3:
                    long notes = attributes.ObjectCount > 0
                        ? attributes.ObjectCount
                        : mania_judgements.Sum(j => (long)Math.Max(maximumStatistics?.GetValueOrDefault(j) ?? 0, 0));
                    return maniaScore(notes, new[] { (notes, mania_hits[0].Value) }, multiplier, stars);

                default:
                    return 0;
            }
        }

        /// <summary>
        /// Mods ranked whatever their settings, per ruleset (scosu's <c>scoring::is_ranked_mod</c>).
        /// </summary>
        private static readonly string[][] always_ranked =
        {
            new[] { "AC", "AL", "AP", "BL", "CL", "MR", "MU", "NS", "PF", "RX", "SD", "SG", "TC" },
            new[] { "AC", "CL", "MU", "PF", "RX", "SD", "SG", "SW" },
            new[] { "CL", "MU", "NS", "PF", "RX", "SD" },
            new[] { "CL", "CO", "MU", "PF", "SD" },
        };

        /// <summary>
        /// Mods ranked only with their default settings, per ruleset.
        /// </summary>
        private static readonly string[][] ranked_with_defaults =
        {
            new[] { "EZ", "FL", "HD", "HR", "NF", "SO", "TD" },
            new[] { "EZ", "FL", "HD", "HR", "NF" },
            new[] { "EZ", "FL", "HD", "HR", "NF" },
            new[] { "4K", "5K", "6K", "7K", "8K", "9K", "EZ", "FI", "FL", "HD", "MR", "NF" },
        };

        /// <summary>
        /// Whether servers that rank plays by osu!stable score rank plays with <paramref name="mod"/> (scosu's <c>scoring::is_ranked_mod</c>).
        /// Unlike lazer's <see cref="Mod.Ranked"/>: Difficulty Adjust (unless it sets an approach rate below 0), Classic,
        /// osu!'s Mirror and osu!taiko's Accuracy Challenge are ranked, so are speed mods at any speed lazer allows,
        /// and so are Relax and Autopilot, on leaderboards of their own.
        /// </summary>
        /// <param name="rulesetId">The online ID of the ruleset played.</param>
        /// <param name="mod">The mod, with the settings that differ from its defaults.</param>
        public static bool IsRankedMod(int rulesetId, APIMod mod)
        {
            if (speedRange(mod.Acronym) is { } speeds)
            {
                if (!mod.Settings.TryGetValue("speed_change", out object? value))
                    return true;

                double speedChange = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return speedChange >= speeds.Min && speedChange <= speeds.Max;
            }

            switch (mod.Acronym)
            {
                case "DA":
                    return !(mod.Settings.TryGetValue("approach_rate", out object? approachRate) && Convert.ToDouble(approachRate, CultureInfo.InvariantCulture) < 0);
            }

            if (rulesetId < 0 || rulesetId >= always_ranked.Length)
                return false;

            if (always_ranked[rulesetId].Contains(mod.Acronym))
                return true;

            return ranked_with_defaults[rulesetId].Contains(mod.Acronym) && mod.Settings.Count == 0;
        }

        /// <summary>
        /// The share of a perfect play's combo bonus that the play earned: exact when the order of its judgements is known.
        /// </summary>
        private static double comboProgress(long mapMaxCombo, Play play, long comboHits, long breaks)
            => play.Order == null
                ? ComboProgress(mapMaxCombo, play.MaxCombo, comboHits, breaks)
                : ExactComboProgress(mapMaxCombo, comboRuns(play.Order));

        /// <summary>
        /// The code of a judgement that changes the combo in the order sent to the server, or <c>null</c> for other judgements.
        /// </summary>
        public static char? EncodeJudgement(HitResult result)
        {
            foreach (var (code, judgement) in judgement_codes)
            {
                if (judgement == result)
                    return code;
            }

            return null;
        }

        /// <summary>
        /// The judgement of a code in the order sent to the server (see <see cref="EncodeJudgement"/>), or <c>null</c> for an unknown code.
        /// </summary>
        public static HitResult? DecodeJudgement(char code)
        {
            foreach (var (judgementCode, judgement) in judgement_codes)
            {
                if (judgementCode == code)
                    return judgement;
            }

            return null;
        }

        /// <summary>
        /// Every judgement that changes the combo (<see cref="HitResultExtensions.AffectsCombo"/>), by code. Shared with the server.
        /// </summary>
        private static readonly (char Code, HitResult Result)[] judgement_codes =
        {
            ('P', HitResult.Perfect),
            ('G', HitResult.Great),
            ('g', HitResult.Good),
            ('o', HitResult.Ok),
            ('m', HitResult.Meh),
            ('x', HitResult.Miss),
            ('T', HitResult.LargeTickHit),
            ('t', HitResult.LargeTickMiss),
            ('S', HitResult.SliderTailHit),
#pragma warning disable CS0618
            ('L', HitResult.LegacyComboIncrease),
#pragma warning restore CS0618
            ('b', HitResult.ComboBreak),
        };

        /// <summary>
        /// Whether <paramref name="order"/> holds exactly the play's judgements that change the combo, with <paramref name="maxCombo"/> as its longest combo:
        /// only then does <see cref="Calculate"/> use it, rather than estimating the combo bonus.
        /// </summary>
        public static bool IsValidOrder(string order, IReadOnlyDictionary<HitResult, int> statistics, int maxCombo) => parseOrder(order, statistics, maxCombo) != null;

        /// <summary>
        /// The judgements of <paramref name="order"/>, or <c>null</c> unless it holds exactly the play's judgements
        /// that change the combo, with the play's max combo as its longest combo (as the server checks).
        /// </summary>
        private static HitResult[]? parseOrder(string? order, IReadOnlyDictionary<HitResult, int> statistics, int maxCombo)
        {
            if (order == null)
                return null;

            var results = new HitResult[order.Length];

            for (int i = 0; i < order.Length; i++)
            {
                int index = Array.FindIndex(judgement_codes, j => j.Code == order[i]);
                if (index < 0)
                    return null;

                results[i] = judgement_codes[index].Result;
            }

            foreach (var (_, result) in judgement_codes)
            {
                if (results.Count(r => r == result) != Math.Max(statistics.GetValueOrDefault(result), 0))
                    return null;
            }

            return comboRuns(results).Max() == maxCombo ? results : null;
        }

        /// <summary>
        /// The length of each run of combo in <paramref name="order"/>, the last one included.
        /// </summary>
        private static List<long> comboRuns(IEnumerable<HitResult> order)
        {
            var runs = new List<long>();
            long combo = 0;

            foreach (var result in order)
            {
                if (result.IncreasesCombo())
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

        /// <summary>
        /// The share (0 to 1) of a perfect play's combo bonus that a play earned.
        /// </summary>
        /// <remarks>
        /// The longest run is known. The other hits form <paramref name="breaks"/> more runs of unknown lengths:
        /// at worst all equal (the lowest total), at best as long as the longest run allows. The result leans 70/30 towards
        /// the optimistic end and is capped at 1.2 times the midpoint. A full combo gives exactly 1.
        /// </remarks>
        /// <param name="mapMaxCombo">The beatmap's maximum combo.</param>
        /// <param name="maxCombo">The play's longest combo.</param>
        /// <param name="comboHits">Hits that added to the combo.</param>
        /// <param name="breaks">Misses that reset the combo.</param>
        public static double ComboProgress(long mapMaxCombo, long maxCombo, long comboHits, long breaks)
        {
            if (mapMaxCombo <= 0)
                return 1;

            double longest = Math.Clamp(maxCombo, 0, mapMaxCombo);
            double rest = Math.Max(comboHits - longest, 0);
            double runs = Math.Max(breaks, rest > 0 ? 1 : 0);

            double lower, upper;

            if (rest == 0 || longest == 0)
                lower = upper = runValue(longest);
            else
            {
                lower = runValue(longest) + runs * runValue(rest / runs);
                double fullRuns = Math.Min(Math.Floor(rest / longest), runs);
                double leftover = Math.Max(rest - fullRuns * longest, 0);
                upper = (1 + fullRuns) * runValue(longest) + runValue(leftover);
            }

            double estimate = Math.Min(0.3 * lower + 0.7 * upper, 1.2 * (lower + upper) / 2);
            return Math.Clamp(estimate / runValue(mapMaxCombo), 0, 1);
        }

        /// <summary>
        /// The share (0 to 1) of a perfect play's combo bonus earned by a play whose runs of combo are known.
        /// </summary>
        public static double ExactComboProgress(long mapMaxCombo, IEnumerable<long> runs)
        {
            if (mapMaxCombo <= 0)
                return 1;

            double earned = runs.Sum(run => runValue(run));
            return Math.Clamp(earned / runValue(mapMaxCombo), 0, 1);
        }

        /// <summary>
        /// The combo bonus of a run of <paramref name="length"/> hits: each hit's bonus grows with the combo (the sum of combo − 1 over the run),
        /// so a run of n is worth ~n², in every ruleset.
        /// </summary>
        private static double runValue(double length) => length * Math.Max(length - 1, 0) / 2;

        /// <summary>
        /// <paramref name="part"/> / <paramref name="whole"/>, limited to 0 to 1 (and 1 when there is nothing to hit).
        /// </summary>
        private static double ratio(long part, long whole) => whole <= 0 ? 1 : Math.Clamp((double)part / whole, 0, 1);

        /// <summary>
        /// Rounds like the server: halves away from zero.
        /// </summary>
        private static long round(double value) => (long)Math.Round(value, MidpointRounding.AwayFromZero);

        private readonly record struct Play(IReadOnlyDictionary<HitResult, int> Statistics, IReadOnlyDictionary<HitResult, int> MaximumStatistics, long MaxCombo,
                                            HitResult[]? Order)
        {
            public long Count(HitResult result) => Math.Max(Statistics.GetValueOrDefault(result), 0);

            public long Maximum(HitResult result) => Math.Max(MaximumStatistics.GetValueOrDefault(result), 0);

            /// <summary>
            /// Whether the play has <paramref name="result"/> judgements (submitted scores leave out the results they have none of).
            /// </summary>
            public bool Has(HitResult result) => Statistics.GetValueOrDefault(result) != 0;
        }
    }
}
