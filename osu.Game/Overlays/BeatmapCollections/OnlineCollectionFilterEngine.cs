// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Localisation;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    public enum CollectionInstalledFilter
    {
        All,
        InstalledOnly,
        MissingOnly,
    }

    /// <summary>
    /// Combined server + local client filter state for searching inside an online collection.
    /// </summary>
    public class OnlineCollectionFilterState
    {
        public string Query { get; set; } = string.Empty;
        public string? Ruleset { get; set; }
        public string? Status { get; set; }
        public double? MinStars { get; set; }
        public double? MaxStars { get; set; }
        public double? MinBpm { get; set; }
        public double? MaxBpm { get; set; }
        public int? MinLength { get; set; }
        public int? MaxLength { get; set; }
        public string? State { get; set; }
        public string Variant { get; set; } = @"vanilla";
        public CollectionInstalledFilter InstalledFilter { get; set; } = CollectionInstalledFilter.All;

        public bool HasAnyFilter =>
            !string.IsNullOrWhiteSpace(Query)
            || !string.IsNullOrWhiteSpace(Ruleset)
            || !string.IsNullOrWhiteSpace(Status)
            || MinStars.HasValue || MaxStars.HasValue
            || MinBpm.HasValue || MaxBpm.HasValue
            || MinLength.HasValue || MaxLength.HasValue
            || !string.IsNullOrWhiteSpace(State)
            || InstalledFilter != CollectionInstalledFilter.All;

        public int ActiveFilterCount
        {
            get
            {
                int count = 0;
                if (!string.IsNullOrWhiteSpace(Query)) count++;
                if (!string.IsNullOrWhiteSpace(Ruleset)) count++;
                if (!string.IsNullOrWhiteSpace(Status)) count++;
                if (MinStars.HasValue || MaxStars.HasValue) count++;
                if (MinBpm.HasValue || MaxBpm.HasValue) count++;
                if (MinLength.HasValue || MaxLength.HasValue) count++;
                if (!string.IsNullOrWhiteSpace(State)) count++;
                if (InstalledFilter != CollectionInstalledFilter.All) count++;
                return count;
            }
        }

        public void Clear()
        {
            Query = string.Empty;
            Ruleset = null;
            Status = null;
            MinStars = null;
            MaxStars = null;
            MinBpm = null;
            MaxBpm = null;
            MinLength = null;
            MaxLength = null;
            State = null;
            InstalledFilter = CollectionInstalledFilter.All;
        }

        public APIBeatmapCollectionFilterValues ToApiValues() => new APIBeatmapCollectionFilterValues
        {
            Query = string.IsNullOrWhiteSpace(Query) ? null : Query.Trim(),
            Ruleset = string.IsNullOrWhiteSpace(Ruleset) ? null : Ruleset.Trim().ToLowerInvariant(),
            Status = string.IsNullOrWhiteSpace(Status) ? null : Status.Trim().ToLowerInvariant(),
            MinStars = MinStars,
            MaxStars = MaxStars,
            MinBpm = MinBpm,
            MaxBpm = MaxBpm,
            MinLength = MinLength,
            MaxLength = MaxLength,
            State = string.IsNullOrWhiteSpace(State) ? null : State.Trim().ToLowerInvariant(),
            Variant = Variant,
        };

        public void ApplyFromApi(APIBeatmapCollectionFilterValues values)
        {
            Query = values.Query ?? string.Empty;
            Ruleset = values.Ruleset;
            Status = values.Status;
            MinStars = values.MinStars;
            MaxStars = values.MaxStars;
            MinBpm = values.MinBpm;
            MaxBpm = values.MaxBpm;
            MinLength = values.MinLength;
            MaxLength = values.MaxLength;
            State = values.State;
            if (!string.IsNullOrWhiteSpace(values.Variant))
                Variant = values.Variant;
        }
    }

    /// <summary>
    /// Answers "What should I play next?" inside a collection with a clear reason and optional score gain.
    /// </summary>
    public readonly record struct OnlineCollectionNextPick(
        APIBeatmapCollectionBeatmap Beatmap,
        LocalisableString ReasonText,
        long? ExpectedGain,
        double? GainPerMinute,
        bool IsInstalled,
        bool IsSmartPick)
    {
        public string Reason => ReasonText.ToEnglish();
    }

    /// <summary>
    /// Pure offline-safe filtering, recommendation, and formatting helpers for online collections.
    /// </summary>
    public static class OnlineCollectionFilterEngine
    {
        /// <summary>
        /// Scosu mint colour used consistently for positive score gains.
        /// </summary>
        public static readonly Color4 MINT_GAIN_COLOUR = Color4Extensions.FromHex(@"81f5d0");

        /// <summary>
        /// Scosu violet accent colour.
        /// </summary>
        public static readonly Color4 VIOLET_ACCENT_COLOUR = Color4Extensions.FromHex(@"a58cff");

        public static bool Matches(
            APIBeatmapCollectionBeatmap beatmap,
            OnlineCollectionFilterState filter,
            bool isInstalled,
            APIBeatmapCollectionBeatmapProgress? progress = null)
        {
            switch (filter.InstalledFilter)
            {
                case CollectionInstalledFilter.InstalledOnly when !isInstalled:
                case CollectionInstalledFilter.MissingOnly when isInstalled:
                    return false;
            }

            if (!string.IsNullOrWhiteSpace(filter.Query))
            {
                string q = filter.Query.Trim();
                bool textMatch =
                    (beatmap.Title?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (beatmap.Artist?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (beatmap.Mapper?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (beatmap.Difficulty?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);

                if (!textMatch)
                    return false;
            }

            if (!string.IsNullOrWhiteSpace(filter.Ruleset)
                && !string.Equals(beatmap.Ruleset, filter.Ruleset.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                var allowed = filter.Status.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (allowed.Length > 0 && !allowed.Any(s => string.Equals(beatmap.Status, s, StringComparison.OrdinalIgnoreCase)))
                    return false;
            }

            if (filter.MinStars.HasValue && beatmap.Stars < filter.MinStars.Value)
                return false;
            if (filter.MaxStars.HasValue && beatmap.Stars > filter.MaxStars.Value)
                return false;

            if (filter.MinBpm.HasValue && (beatmap.Bpm <= 0 || beatmap.Bpm < filter.MinBpm.Value))
                return false;
            if (filter.MaxBpm.HasValue && (beatmap.Bpm <= 0 || beatmap.Bpm > filter.MaxBpm.Value))
                return false;

            if (filter.MinLength.HasValue && (beatmap.LengthSeconds <= 0 || beatmap.LengthSeconds < filter.MinLength.Value))
                return false;
            if (filter.MaxLength.HasValue && (beatmap.LengthSeconds <= 0 || beatmap.LengthSeconds > filter.MaxLength.Value))
                return false;

            if (!string.IsNullOrWhiteSpace(filter.State))
            {
                string state = filter.State.Trim().ToLowerInvariant();
                bool played = progress?.Played ?? false;
                bool passed = progress?.Passed ?? false;
                bool fc = progress?.FullCombo ?? false;

                bool stateMatch = state switch
                {
                    @"played" => played,
                    @"unplayed" => !played,
                    @"passed" => passed,
                    @"not_passed" => !passed,
                    @"fc" => fc,
                    @"not_fc" => !fc,
                    _ => true,
                };

                if (!stateMatch)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Selects the single best suggested next map to answer "What should I play next?".
        /// Prioritises installed Smart Picks with positive gain, then installed unfinished maps from progress.Continue,
        /// then any installed map, then the top non-installed candidate.
        /// </summary>
        public static OnlineCollectionNextPick? RecommendNextMap(
            IReadOnlyList<APIBeatmapCollectionBeatmap> beatmaps,
            HashSet<long> installedIds,
            APIBeatmapCollectionProgress? progress = null,
            APIBeatmapCollectionPotential? potential = null)
        {
            if (beatmaps.Count == 0)
                return null;

            var byId = new Dictionary<long, APIBeatmapCollectionBeatmap>(beatmaps.Count);
            foreach (var b in beatmaps)
                byId.TryAdd(b.Id, b);

            // 1. Smart Picks potential (highest value/gain_per_minute item)
            if (potential?.Items is { Count: > 0 } items)
            {
                var installedPick = items.FirstOrDefault(i => i.Gain > 0 && installedIds.Contains(i.BeatmapId) && byId.ContainsKey(i.BeatmapId));
                var chosen = installedPick ?? items.FirstOrDefault(i => i.Gain > 0 && byId.ContainsKey(i.BeatmapId));

                if (chosen != null && byId.TryGetValue(chosen.BeatmapId, out var map))
                {
                    return new OnlineCollectionNextPick(
                        map,
                        FormatPotentialKindReason(chosen.Kind),
                        chosen.Gain,
                        chosen.GainPerMinute is > 0 ? chosen.GainPerMinute : null,
                        installedIds.Contains(map.Id),
                        IsSmartPick: true);
                }
            }

            // 2. Personal progress Continue queue (first not-yet-passed map in collection order)
            if (progress?.Continue is { Count: > 0 } continueIds)
            {
                var installedContinue = continueIds.FirstOrDefault(id => installedIds.Contains(id) && byId.ContainsKey(id));
                long targetId = installedContinue > 0 ? installedContinue : continueIds.FirstOrDefault(id => byId.ContainsKey(id));

                if (targetId > 0 && byId.TryGetValue(targetId, out var map))
                {
                    return new OnlineCollectionNextPick(
                        map,
                        ScosuCollectionDetailStrings.NextUnfinishedMap,
                        null,
                        null,
                        installedIds.Contains(map.Id),
                        IsSmartPick: false);
                }
            }

            // 3. Fallback: first installed map, or first map overall
            var firstInstalled = beatmaps.FirstOrDefault(b => installedIds.Contains(b.Id));
            if (firstInstalled != null)
            {
                return new OnlineCollectionNextPick(
                    firstInstalled,
                    ScosuCollectionDetailStrings.UpNextInCollection,
                    null,
                    null,
                    IsInstalled: true,
                    IsSmartPick: false);
            }

            return new OnlineCollectionNextPick(
                beatmaps[0],
                ScosuCollectionDetailStrings.InstallToStartPlaying,
                null,
                null,
                IsInstalled: false,
                IsSmartPick: false);
        }

        public static LocalisableString FormatPotentialKindReason(string? kind) => kind switch
        {
            @"near_fc" => ScosuCollectionDetailStrings.NearFc,
            @"unplayed" => ScosuCollectionDetailStrings.HighValueUnplayed,
            @"improve" => ScosuCollectionDetailStrings.EasyImprovement,
            _ => ScosuCollectionDetailStrings.SmartPick,
        };

        /// <summary>
        /// Re-sorts merged Smart Picks batches across pages per contract:
        /// every <c>within_range</c> item before <c>above_range</c>, then by <paramref name="sort"/> descending
        /// (with null <c>gain_per_minute</c> ordered after known values), tie-broken by BeatmapId.
        /// </summary>
        public static List<APIBeatmapCollectionPotentialItem> SortPotentialItems(
            IEnumerable<APIBeatmapCollectionPotentialItem> items,
            string sort)
        {
            return items
                   .OrderBy(i => string.Equals(i.Achievability, @"within_range", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                   .ThenByDescending(i => sort switch
                   {
                       @"gain" => (double)i.Gain,
                       @"value" => (double)(i.Value > 0 ? i.Value : i.TargetScore),
                       _ => i.GainPerMinute ?? double.NegativeInfinity,
                   })
                   .ThenByDescending(i => i.Gain)
                   .ThenBy(i => i.BeatmapId)
                   .ToList();
        }

        public static string FormatPotentialMods(IReadOnlyList<string>? mods)
            => mods is { Count: > 0 } ? string.Join(@",", mods) : @"NM";

        public static string FormatCompactScore(long score)
        {
            long abs = Math.Abs(score);
            string sign = score < 0 ? @"-" : string.Empty;

            if (abs >= 1_000_000_000)
                return $@"{sign}{(abs / 1_000_000_000.0).ToString(@"0.00", CultureInfo.InvariantCulture)}B";
            if (abs >= 1_000_000)
                return $@"{sign}{(abs / 1_000_000.0).ToString(@"0.00", CultureInfo.InvariantCulture)}M";
            if (abs >= 1_000)
                return $@"{sign}{(abs / 1_000.0).ToString(@"0.#", CultureInfo.InvariantCulture)}k";

            return score.ToString(@"N0", CultureInfo.InvariantCulture);
        }

        public static string FormatScoreGain(long gain) => $@"+{FormatCompactScore(Math.Max(0, gain))}";

        public static string FormatAccuracy(double accuracyRatio)
            => $@"{Math.Clamp(accuracyRatio * 100, 0, 100).ToString(@"0.00", CultureInfo.InvariantCulture)}%";

        public static string FormatDownloadEstimate(APIBeatmapCollectionDownloadInfo? download) => FormatDownloadEstimateText(download).ToEnglish();

        public static LocalisableString FormatDownloadEstimateText(APIBeatmapCollectionDownloadInfo? download)
        {
            if (download == null || !download.Available || !download.Bytes.HasValue || download.Bytes.Value <= 0)
                return ScosuCollectionDetailStrings.Unknown;

            double mb = download.Bytes.Value / (1024.0 * 1024.0);
            if (mb >= 1024)
                return $@"{(mb / 1024.0).ToString(@"0.0", CultureInfo.InvariantCulture)} GB";
            return $@"{mb.ToString(@"0.#", CultureInfo.InvariantCulture)} MB";
        }

        public static Color4? TryParseAccentColour(string? hex)
        {
            if (!APIBeatmapCollection.IsValidAccentColour(hex))
                return null;

            try
            {
                return Color4Extensions.FromHex(hex!);
            }
            catch
            {
                return null;
            }
        }
    }
}
