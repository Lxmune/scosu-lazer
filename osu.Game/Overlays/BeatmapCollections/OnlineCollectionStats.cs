// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Summary statistics shown in a collection's detail header.
    /// </summary>
    public readonly record struct OnlineCollectionStats(double AverageStars, double MinBpm, double MaxBpm, int DurationSeconds)
    {
        /// <summary>
        /// Stats for <paramref name="detail"/>. Computed from its difficulties when they carry the data (so they stay correct after
        /// local adds/removes without a refetch), otherwise taken from the server's aggregates.
        /// </summary>
        public static OnlineCollectionStats From(APIBeatmapCollectionDetail detail)
        {
            var beatmaps = detail.Beatmaps;

            if (beatmaps.Count == 0)
                return new OnlineCollectionStats(detail.AverageStars, detail.MinBpm, detail.MaxBpm, detail.DurationSeconds);

            double averageStars = beatmaps.Average(b => b.Stars);

            var bpms = beatmaps.Where(b => b.Bpm > 0).Select(b => b.Bpm).ToArray();
            double minBpm = bpms.Length > 0 ? bpms.Min() : detail.MinBpm;
            double maxBpm = bpms.Length > 0 ? bpms.Max() : detail.MaxBpm;

            int duration = beatmaps.Any(b => b.LengthSeconds > 0)
                ? beatmaps.Sum(b => Math.Max(0, b.LengthSeconds))
                : detail.DurationSeconds;

            return new OnlineCollectionStats(averageStars, minBpm, maxBpm, duration);
        }

        /// <summary>
        /// Recomputes summary statistics on <paramref name="detail"/> from its current <see cref="APIBeatmapCollectionDetail.Beatmaps"/>,
        /// resetting them to zero when the collection becomes empty.
        /// </summary>
        public static void ApplyTo(APIBeatmapCollectionDetail detail)
        {
            if (detail.Beatmaps.Count == 0)
            {
                detail.AverageStars = 0;
                detail.MinBpm = 0;
                detail.MaxBpm = 0;
                detail.DurationSeconds = 0;
                return;
            }

            var stats = From(detail);
            detail.AverageStars = stats.AverageStars;
            detail.MinBpm = stats.MinBpm;
            detail.MaxBpm = stats.MaxBpm;
            detail.DurationSeconds = stats.DurationSeconds;
        }

        /// <summary>
        /// Computes full distribution stats locally from <paramref name="detail"/> as a fallback or instant preview
        /// before <c>GET /beatmap-collections/{id}/stats</c> returns. Never fabricates download sizes.
        /// </summary>
        public static APIBeatmapCollectionStats BuildLocalDistribution(APIBeatmapCollectionDetail detail)
        {
            var maps = detail.Beatmaps;
            int setCount = maps.Where(b => b.BeatmapSetId > 0).Select(b => b.BeatmapSetId).Distinct().Count();
            int totalLength = maps.Sum(b => Math.Max(0, b.LengthSeconds));

            var stars = maps.Where(b => b.Stars > 0).Select(b => b.Stars).OrderBy(s => s).ToArray();
            var bpms = maps.Where(b => b.Bpm > 0).Select(b => b.Bpm).OrderBy(b => b).ToArray();
            var lengths = maps.Where(b => b.LengthSeconds > 0).Select(b => b.LengthSeconds).OrderBy(l => l).ToArray();

            var result = new APIBeatmapCollectionStats
            {
                Revision = detail.Revision,
                BeatmapCount = maps.Count,
                BeatmapSetCount = setCount,
                TotalLengthSeconds = totalLength > 0 ? totalLength : detail.DurationSeconds,
                Download = new APIBeatmapCollectionDownloadInfo
                {
                    Available = false,
                    Reason = @"Archive sizes unavailable",
                },
            };

            if (stars.Length > 0)
            {
                var buckets = new Dictionary<int, int>();
                foreach (double s in stars)
                {
                    int b = Math.Clamp((int)Math.Floor(s), 0, 10);
                    buckets[b] = buckets.TryGetValue(b, out int c) ? c + 1 : 1;
                }

                result.Stars = new APIBeatmapCollectionStatDistribution
                {
                    Min = stars[0],
                    Max = stars[^1],
                    Median = median(stars),
                    Mean = stars.Average(),
                    Buckets = buckets.OrderBy(kv => kv.Key)
                                     .Select(kv => new APIBeatmapCollectionStatBucket
                                     {
                                         From = kv.Key,
                                         To = kv.Key >= 10 ? null : kv.Key + 1,
                                         Count = kv.Value,
                                     })
                                     .ToList(),
                };
            }

            if (bpms.Length > 0)
            {
                var buckets = new Dictionary<int, int>();
                foreach (double bpm in bpms)
                {
                    int b = Math.Max(0, ((int)Math.Floor(bpm) / 20) * 20);
                    buckets[b] = buckets.TryGetValue(b, out int c) ? c + 1 : 1;
                }

                result.Bpm = new APIBeatmapCollectionStatDistribution
                {
                    Min = bpms[0],
                    Max = bpms[^1],
                    Median = median(bpms),
                    Buckets = buckets.OrderBy(kv => kv.Key)
                                     .Select(kv => new APIBeatmapCollectionStatBucket
                                     {
                                         From = kv.Key,
                                         To = kv.Key + 20,
                                         Count = kv.Value,
                                     })
                                     .ToList(),
                };
            }

            if (lengths.Length > 0)
            {
                result.Length = new APIBeatmapCollectionLengthRange
                {
                    Min = lengths[0],
                    Max = lengths[^1],
                    Median = (int)Math.Round(median(lengths.Select(l => (double)l).ToArray())),
                };
            }

            result.Rulesets = maps
                              .Where(b => !string.IsNullOrWhiteSpace(b.Ruleset))
                              .GroupBy(b => b.Ruleset.Trim().ToLowerInvariant())
                              .OrderByDescending(g => g.Count())
                              .Select(g => new APIBeatmapCollectionRulesetCount { Ruleset = g.Key, Count = g.Count() })
                              .ToList();

            result.Statuses = maps
                              .Where(b => !string.IsNullOrWhiteSpace(b.Status))
                              .GroupBy(b => b.Status.Trim().ToLowerInvariant())
                              .OrderByDescending(g => g.Count())
                              .Select(g => new APIBeatmapCollectionStatusCount { Status = g.Key, Count = g.Count() })
                              .ToList();

            return result;
        }

        private static double median(double[] sorted)
        {
            int mid = sorted.Length / 2;
            return sorted.Length % 2 == 1
                ? sorted[mid]
                : (sorted[mid - 1] + sorted[mid]) * 0.5;
        }
    }
}
