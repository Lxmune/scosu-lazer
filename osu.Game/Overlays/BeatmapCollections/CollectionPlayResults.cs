// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Utils;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// What happened to one map of a collection play session.
    /// </summary>
    public enum CollectionMapOutcome
    {
        /// <summary>Passed: it has a score.</summary>
        Cleared,

        /// <summary>Started, then failed or quit.</summary>
        NotCleared,

        /// <summary>Not installed, or couldn't be loaded.</summary>
        Skipped,

        /// <summary>The session ended before it came up.</summary>
        NotReached,
    }

    /// <summary>
    /// The passes of a collection play session, and their totals. Only passes count; a retried map keeps its latest pass.
    /// </summary>
    public class CollectionPlayResults
    {
        public class Play
        {
            public readonly APIBeatmapCollectionBeatmap Map;
            public readonly ScoreInfo Score;

            /// <summary>
            /// The player's best score on this map before this pass (same ruleset), or null for a first clear.
            /// </summary>
            public readonly long? PreviousBest;

            public Play(APIBeatmapCollectionBeatmap map, ScoreInfo score, long? previousBest)
            {
                Map = map;
                Score = score;
                PreviousBest = previousBest;
            }

            /// <summary>
            /// The score leaderboards rank by: classic score where there is one.
            /// </summary>
            public long TotalScore => GetDisplayScore(Score);

            public double Accuracy => Score.Accuracy;

            public int Combo => Score.MaxCombo;

            public int MaxCombo => Score.GetMaximumAchievableCombo();

            public int Misses => Score.Statistics.GetValueOrDefault(HitResult.Miss);

            public ScoreRank Rank => Score.Rank;

            public bool IsFullCombo => Misses == 0 && MaxCombo > 0 && Combo >= MaxCombo;

            public bool IsNewBest => PreviousBest == null || TotalScore > PreviousBest;

            /// <summary>
            /// The change against <see cref="PreviousBest"/>, or null for a first clear.
            /// </summary>
            public long? Delta => PreviousBest is long best ? TotalScore - best : null;

            /// <summary>
            /// How long the map plays with the pass's mods, in seconds.
            /// </summary>
            public double PlaySeconds
            {
                get
                {
                    double rate = ModUtils.CalculateRateWithMods(Score.Mods);
                    return Map.LengthSeconds / (rate > 0 ? rate : 1);
                }
            }

            /// <summary>
            /// How much the pass weighs in the overall accuracy: its number of judged objects.
            /// </summary>
            internal double AccuracyWeight
            {
                get
                {
                    int judged = Score.MaximumStatistics.Where(kvp => kvp.Key.IsBasic()).Sum(kvp => kvp.Value);
                    return judged > 0 ? judged : 1;
                }
            }
        }

        public static long GetDisplayScore(ScoreInfo score) => score.LegacyTotalScore ?? score.TotalScore;

        private readonly List<Play> plays = new List<Play>();

        /// <summary>
        /// Passes in the order they were first cleared.
        /// </summary>
        public IReadOnlyList<Play> Plays => plays;

        public long Total => plays.Sum(p => p.TotalScore);

        /// <summary>
        /// Accuracy over every judged object of every pass, so a long map weighs more than a short one.
        /// </summary>
        public double Accuracy
        {
            get
            {
                double weight = plays.Sum(p => p.AccuracyWeight);
                return weight > 0 ? plays.Sum(p => p.Accuracy * p.AccuracyWeight) / weight : 0;
            }
        }

        public int BestCombo => plays.Count == 0 ? 0 : plays.Max(p => p.Combo);

        public int Misses => plays.Sum(p => p.Misses);

        public int FullCombos => plays.Count(p => p.IsFullCombo);

        public int NewBests => plays.Count(p => p.PreviousBest != null && p.IsNewBest);

        public int FirstClears => plays.Count(p => p.PreviousBest == null);

        public double PlaySeconds => plays.Sum(p => p.PlaySeconds);

        /// <summary>
        /// The sum of the changes against previous bests, over passes that had one.
        /// </summary>
        public long BestsDelta => plays.Sum(p => p.Delta ?? 0);

        /// <summary>
        /// One grade for the session: SS only when every pass is SS, otherwise the rounded average grade (at most S).
        /// Silver when every pass is silver.
        /// </summary>
        public ScoreRank OverallRank
        {
            get
            {
                if (plays.Count == 0)
                    return ScoreRank.F;

                var ranks = plays.Select(p => p.Rank).ToArray();
                bool silver = ranks.All(r => r == ScoreRank.SH || r == ScoreRank.XH);

                if (ranks.All(r => r == ScoreRank.X || r == ScoreRank.XH))
                    return silver ? ScoreRank.XH : ScoreRank.X;

                double average = ranks.Average(r => (double)gradeStep(r));
                var rank = grade_steps[Math.Clamp((int)Math.Round(average, MidpointRounding.AwayFromZero), 0, 4)];

                return rank == ScoreRank.S && silver ? ScoreRank.SH : rank;
            }
        }

        /// <summary>
        /// How many passes got each grade, silver grades counted with their gold ones (SS, S, A, B, C, D order).
        /// </summary>
        public IReadOnlyList<(ScoreRank Rank, int Count)> GradeCounts
        {
            get
            {
                return Enumerable.Reverse(grade_steps).Select(rank => (rank, plays.Count(p => gradeStep(p.Rank) == gradeStep(rank)))).Where(x => x.Item2 > 0).ToArray();
            }
        }

        public Play? GetPlay(long beatmapId) => plays.FirstOrDefault(p => p.Map.Id == beatmapId);

        public void Record(APIBeatmapCollectionBeatmap map, ScoreInfo score, long? previousBest = null)
        {
            var play = new Play(map, score, previousBest);
            int existing = plays.FindIndex(p => p.Map.Id == map.Id);

            // Retrying from the results screen replaces this map's pass, keeping its place.
            if (existing >= 0)
                plays[existing] = new Play(map, score, plays[existing].PreviousBest);
            else
                plays.Add(play);
        }

        /// <summary>
        /// Grades from worst to best, one step apart.
        /// </summary>
        private static readonly ScoreRank[] grade_steps = { ScoreRank.D, ScoreRank.C, ScoreRank.B, ScoreRank.A, ScoreRank.S, ScoreRank.X };

        /// <summary>
        /// A grade's step in <see cref="grade_steps"/>: silver grades count as their gold ones, F as D.
        /// </summary>
        private static int gradeStep(ScoreRank rank) => rank switch
        {
            ScoreRank.XH or ScoreRank.X => 5,
            ScoreRank.SH or ScoreRank.S => 4,
            ScoreRank.A => 3,
            ScoreRank.B => 2,
            ScoreRank.C => 1,
            _ => 0,
        };
    }
}
