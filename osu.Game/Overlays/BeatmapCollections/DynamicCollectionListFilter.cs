// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Localisation;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Overlays.BeatmapCollections
{
    public enum DynamicCollectionSort
    {
        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.Updated))]
        Updated,

        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.Newest))]
        Newest,

        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.Name))]
        Name,

        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.MostMaps))]
        MatchCount,
    }

    /// <summary>
    /// Dynamic collections using a kind of rule.
    /// </summary>
    public enum DynamicCollectionCriteriaFilter
    {
        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.Any))]
        All,

        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.StarRange))]
        Stars,

        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.ScoreState))]
        Scores,

        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.NewMaps))]
        NewMaps,

        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.LengthBpm))]
        LengthOrBpm,

        [LocalisableDescription(typeof(ScosuDynamicCollectionsStrings), nameof(ScosuDynamicCollectionsStrings.Value))]
        Value,
    }

    public enum DynamicRuleChipKind
    {
        Ruleset,
        Stars,
        Score,
        Timing,
        Meta,
    }

    public readonly record struct DynamicRuleChip(LocalisableString Label, DynamicRuleChipKind Kind);

    public sealed class DynamicCollectionFilterCriteria
    {
        public string Query { get; set; } = string.Empty;
        public string? Ruleset { get; set; }
        public DynamicCollectionCriteriaFilter Criteria { get; set; } = DynamicCollectionCriteriaFilter.All;
        public DynamicCollectionSort Sort { get; set; } = DynamicCollectionSort.Updated;

        public void Reset()
        {
            Query = string.Empty;
            Ruleset = null;
            Criteria = DynamicCollectionCriteriaFilter.All;
        }

        public bool HasActiveFilters => !string.IsNullOrWhiteSpace(Query)
                                        || !string.IsNullOrWhiteSpace(Ruleset)
                                        || Criteria != DynamicCollectionCriteriaFilter.All;
    }

    /// <summary>
    /// Pure client-side filtering, sorting, rule-chip extraction, and timestamp formatting for saved dynamic collections.
    /// </summary>
    public static class DynamicCollectionListFilter
    {
        public static List<APIDynamicCollection> Apply(
            IEnumerable<APIDynamicCollection> source,
            DynamicCollectionFilterCriteria? criteria,
            IReadOnlyDictionary<long, int>? evaluatedMatchCounts = null)
        {
            var effective = criteria ?? new DynamicCollectionFilterCriteria();
            var filtered = source.Where(c => Matches(c, effective));

            IOrderedEnumerable<APIDynamicCollection> ordered = effective.Sort switch
            {
                DynamicCollectionSort.Newest => filtered
                                                .OrderByDescending(c => c.CreatedAt ?? c.UpdatedAt ?? DateTimeOffset.MinValue)
                                                .ThenByDescending(c => c.Id),

                DynamicCollectionSort.Name => filtered
                                              .OrderBy(c => c.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                                              .ThenBy(c => c.Id),

                DynamicCollectionSort.MatchCount => filtered
                                                    .OrderBy(c => evaluatedMatchCounts != null && evaluatedMatchCounts.ContainsKey(c.Id) ? 0 : 1)
                                                    .ThenByDescending(c => evaluatedMatchCounts != null && evaluatedMatchCounts.TryGetValue(c.Id, out int count) ? count : -1)
                                                    .ThenByDescending(c => c.UpdatedAt ?? c.CreatedAt ?? DateTimeOffset.MinValue)
                                                    .ThenByDescending(c => c.Id),

                _ => filtered
                     .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt ?? DateTimeOffset.MinValue)
                     .ThenByDescending(c => c.Id),
            };

            return ordered.ToList();
        }

        public static bool Matches(APIDynamicCollection collection, DynamicCollectionFilterCriteria? criteria)
        {
            if (criteria == null)
                return true;

            var rules = collection.Rules;

            if (!string.IsNullOrWhiteSpace(criteria.Ruleset))
            {
                string filterRuleset = NormaliseRuleset(criteria.Ruleset);
                string collectionRuleset = NormaliseRuleset(rules?.Ruleset);

                if (!string.Equals(filterRuleset, collectionRuleset, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            if (!MatchesCriteria(rules, criteria.Criteria))
                return false;

            if (!string.IsNullOrWhiteSpace(criteria.Query))
            {
                string searchable = BuildSearchableText(collection);
                string[] tokens = criteria.Query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

                foreach (string token in tokens)
                {
                    if (!searchable.Contains(token, StringComparison.OrdinalIgnoreCase))
                        return false;
                }
            }

            return true;
        }

        public static bool MatchesCriteria(APIDynamicCollectionRules? rules, DynamicCollectionCriteriaFilter criteria)
        {
            if (criteria == DynamicCollectionCriteriaFilter.All)
                return true;

            if (rules == null)
                return false;

            return criteria switch
            {
                DynamicCollectionCriteriaFilter.Stars => rules.MinStars.HasValue || rules.MaxStars.HasValue,
                DynamicCollectionCriteriaFilter.Scores => !string.IsNullOrWhiteSpace(rules.State)
                                                          || rules.MinMisses.HasValue
                                                          || rules.MaxMisses.HasValue
                                                          || rules.MinAccuracy.HasValue
                                                          || rules.MaxAccuracy.HasValue
                                                          || rules.MinHeadroom.HasValue,
                DynamicCollectionCriteriaFilter.NewMaps => rules.NewDays is > 0,
                DynamicCollectionCriteriaFilter.LengthOrBpm => rules.MinLength.HasValue
                                                               || rules.MaxLength.HasValue
                                                               || rules.MinBpm.HasValue
                                                               || rules.MaxBpm.HasValue,
                DynamicCollectionCriteriaFilter.Value => rules.MinValue.HasValue || rules.MaxValue.HasValue,
                _ => true,
            };
        }

        public static string BuildSearchableText(APIDynamicCollection collection)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(collection.Name))
                parts.Add(collection.Name);

            if (collection.Rules != null)
            {
                parts.Add(OnlineDynamicCollectionView.FormatRulesSummary(collection.Rules));
                parts.Add(NormaliseRuleset(collection.Rules.Ruleset));
                parts.Add(FormatRulesetDisplayName(collection.Rules.Ruleset));

                if (!string.IsNullOrWhiteSpace(collection.Rules.Query))
                    parts.Add(collection.Rules.Query);

                if (!string.IsNullOrWhiteSpace(collection.Rules.State))
                    parts.Add(collection.Rules.State);

                if (!string.IsNullOrWhiteSpace(collection.Rules.Sort))
                    parts.Add(collection.Rules.Sort);

                if (!string.IsNullOrWhiteSpace(collection.Rules.Variant))
                    parts.Add(collection.Rules.Variant);

                if (collection.Rules.Status is { Count: > 0 })
                    parts.AddRange(collection.Rules.Status);

                foreach (var chip in ExtractRuleChips(collection.Rules))
                    parts.Add(chip.Label.ToString());
            }

            return string.Join(' ', parts);
        }

        public static IReadOnlyList<DynamicRuleChip> ExtractRuleChips(APIDynamicCollectionRules? rules)
        {
            var chips = new List<DynamicRuleChip>();

            if (rules == null)
                return chips;

            chips.Add(new DynamicRuleChip(FormatRulesetDisplayName(rules.Ruleset), DynamicRuleChipKind.Ruleset));

            if (!string.IsNullOrWhiteSpace(rules.Variant) && !string.Equals(rules.Variant.Trim(), @"vanilla", StringComparison.OrdinalIgnoreCase))
                chips.Add(new DynamicRuleChip(rules.Variant.Trim(), DynamicRuleChipKind.Ruleset));

            string? starsChip = formatStarRange(rules.MinStars, rules.MaxStars);
            if (starsChip != null)
                chips.Add(new DynamicRuleChip(starsChip, DynamicRuleChipKind.Stars));

            string? bpmChip = formatBpmRange(rules.MinBpm, rules.MaxBpm);
            if (bpmChip != null)
                chips.Add(new DynamicRuleChip(bpmChip, DynamicRuleChipKind.Timing));

            string? lengthChip = formatLengthRange(rules.MinLength, rules.MaxLength);
            if (lengthChip != null)
                chips.Add(new DynamicRuleChip(lengthChip, DynamicRuleChipKind.Timing));

            if (rules.NewDays is > 0)
                chips.Add(new DynamicRuleChip(ScosuDynamicCollectionsStrings.NewSince(rules.NewDays.Value), DynamicRuleChipKind.Meta));

            LocalisableString? stateChip = formatState(rules.State);
            if (stateChip != null)
                chips.Add(new DynamicRuleChip(stateChip.Value, DynamicRuleChipKind.Score));

            LocalisableString? missesChip = formatMissRange(rules.MinMisses, rules.MaxMisses);
            if (missesChip != null)
                chips.Add(new DynamicRuleChip(missesChip.Value, DynamicRuleChipKind.Score));

            LocalisableString? accChip = formatAccuracyRange(rules.MinAccuracy, rules.MaxAccuracy);
            if (accChip != null)
                chips.Add(new DynamicRuleChip(accChip.Value, DynamicRuleChipKind.Score));

            LocalisableString? valueChip = formatValueRange(rules.MinValue, rules.MaxValue);
            if (valueChip != null)
                chips.Add(new DynamicRuleChip(valueChip.Value, DynamicRuleChipKind.Score));

            if (rules.MinHeadroom is > 0)
                chips.Add(new DynamicRuleChip(ScosuDynamicCollectionsStrings.MinimumGain(OnlineCollectionFilterEngine.FormatCompactScore(rules.MinHeadroom.Value)), DynamicRuleChipKind.Score));

            if (rules.Status is { Count: > 0 })
            {
                var statuses = rules.Status
                                    .Where(s => !string.IsNullOrWhiteSpace(s))
                                    .Select(formatCapitalisedWord)
                                    .Distinct(StringComparer.OrdinalIgnoreCase)
                                    .ToArray();

                if (statuses.Length > 0)
                    chips.Add(new DynamicRuleChip(ScosuTextFormatting.Join(statuses.Select(Screens.Select.SmartPicks.SmartPicksFormatting.FormatStatusText), @", "), DynamicRuleChipKind.Meta));
            }

            if (!string.IsNullOrWhiteSpace(rules.Query))
                chips.Add(new DynamicRuleChip($@"""{rules.Query.Trim()}""", DynamicRuleChipKind.Meta));

            if (rules.SourceCollectionId is > 0)
                chips.Add(new DynamicRuleChip(ScosuDynamicCollectionsStrings.Source(rules.SourceCollectionId.Value), DynamicRuleChipKind.Meta));

            if (!string.IsNullOrWhiteSpace(rules.Sort))
                chips.Add(new DynamicRuleChip(ScosuDynamicCollectionsStrings.Sort(formatSortLabel(rules.Sort)), DynamicRuleChipKind.Meta));

            return chips;
        }

        public static LocalisableString FormatRelativeUpdatedTime(DateTimeOffset? timestamp, DateTimeOffset now)
        {
            if (!timestamp.HasValue)
                return string.Empty;

            var delta = now - timestamp.Value;

            if (delta.TotalMinutes < 1)
                return ScosuDynamicCollectionsStrings.UpdatedJustNow;

            if (delta.TotalHours < 1)
                return ScosuDynamicCollectionsStrings.UpdatedMinutes((int)delta.TotalMinutes);

            if (delta.TotalDays < 1)
                return ScosuDynamicCollectionsStrings.UpdatedHours((int)delta.TotalHours);

            if (delta.TotalDays < 30)
                return ScosuDynamicCollectionsStrings.UpdatedDays((int)delta.TotalDays);

            if (delta.TotalDays < 365)
                return ScosuDynamicCollectionsStrings.UpdatedMonths(Math.Max(1, (int)(delta.TotalDays / 30)));

            return ScosuDynamicCollectionsStrings.UpdatedDate(timestamp.Value.ToLocalisableString(@"MMM yyyy"));
        }

        public static string NormaliseRuleset(string? ruleset)
        {
            if (string.IsNullOrWhiteSpace(ruleset))
                return @"osu";

            string trimmed = ruleset.Trim().ToLowerInvariant();
            return trimmed == @"catch" ? @"fruits" : trimmed;
        }

        public static string FormatRulesetDisplayName(string? ruleset) => NormaliseRuleset(ruleset) switch
        {
            @"osu" => @"osu!",
            @"taiko" => @"taiko",
            @"fruits" => @"catch",
            @"mania" => @"mania",
            var other => other,
        };

        private static string? formatStarRange(double? min, double? max) => (min, max) switch
        {
            (double lo, double hi) => $@"{lo.ToString(@"0.#", CultureInfo.InvariantCulture)}–{hi.ToString(@"0.#", CultureInfo.InvariantCulture)}★",
            (double lo, null) => $@"{lo.ToString(@"0.#", CultureInfo.InvariantCulture)}★+",
            (null, double hi) => $@"≤{hi.ToString(@"0.#", CultureInfo.InvariantCulture)}★",
            _ => null,
        };

        private static string? formatBpmRange(double? min, double? max)
        {
            if (!min.HasValue && !max.HasValue)
                return null;

            if (min.HasValue && max.HasValue)
            {
                int lo = (int)Math.Round(min.Value);
                int hi = (int)Math.Round(max.Value);
                return lo == hi ? $@"{lo} BPM" : $@"{lo}–{hi} BPM";
            }

            if (min.HasValue)
                return $@"{(int)Math.Round(min.Value)}+ BPM";

            return $@"≤{(int)Math.Round(max!.Value)} BPM";
        }

        private static string? formatLengthRange(int? min, int? max) => (min, max) switch
        {
            (int lo, int hi) => $@"{formatLength(lo)}–{formatLength(hi)}",
            (int lo, null) => $@"{formatLength(lo)}+",
            (null, int hi) => $@"≤{formatLength(hi)}",
            _ => null,
        };

        private static string formatLength(int seconds)
        {
            if (seconds < 60)
                return $@"{seconds.ToString(CultureInfo.InvariantCulture)}s";

            return OnlineBeatmapCollectionStrings.FormatDuration(seconds);
        }

        private static LocalisableString? formatState(string? state)
        {
            if (string.IsNullOrWhiteSpace(state))
                return null;

            return state.Trim().ToLowerInvariant() switch
            {
                @"passed" => ScosuDynamicCollectionsStrings.Passed,
                @"unplayed" => ScosuDynamicCollectionsStrings.Unplayed,
                @"played" => ScosuDynamicCollectionsStrings.Played,
                @"not_passed" => ScosuDynamicCollectionsStrings.NotPassed,
                @"fc" => @"FC",
                @"not_fc" => ScosuDynamicCollectionsStrings.NoFc,
                var other => formatCapitalisedWord(other),
            };
        }

        private static LocalisableString? formatMissRange(int? min, int? max) => (min, max) switch
        {
            (int lo, int hi) when lo == hi => (LocalisableString?)ScosuDynamicCollectionsStrings.Misses(lo),
            (int lo, int hi) => ScosuDynamicCollectionsStrings.MissRange(lo, hi),
            (int lo, null) => ScosuDynamicCollectionsStrings.MinMisses(lo),
            (null, int hi) => ScosuDynamicCollectionsStrings.MaxMisses(hi),
            _ => null,
        };

        private static LocalisableString? formatAccuracyRange(double? min, double? max) => (min, max) switch
        {
            (double lo, double hi) => (LocalisableString?)ScosuDynamicCollectionsStrings.AccuracyRange(lo, hi),
            (double lo, null) => ScosuDynamicCollectionsStrings.MinAccuracy(lo),
            (null, double hi) => ScosuDynamicCollectionsStrings.MaxAccuracy(hi),
            _ => null,
        };

        private static LocalisableString? formatValueRange(long? min, long? max) => (min, max) switch
        {
            (long lo, long hi) => (LocalisableString?)ScosuDynamicCollectionsStrings.ValueRange(OnlineCollectionFilterEngine.FormatCompactScore(lo), OnlineCollectionFilterEngine.FormatCompactScore(hi)),
            (long lo, null) => ScosuDynamicCollectionsStrings.MinValue(OnlineCollectionFilterEngine.FormatCompactScore(lo)),
            (null, long hi) => ScosuDynamicCollectionsStrings.MaxValue(OnlineCollectionFilterEngine.FormatCompactScore(hi)),
            _ => null,
        };

        private static LocalisableString formatSortLabel(string sort) => sort.Trim().ToLowerInvariant() switch
        {
            @"headroom" => ScosuDynamicCollectionsStrings.Headroom,
            @"newest" => ScosuDynamicCollectionsStrings.Newest,
            @"stars" => ScosuDynamicCollectionsStrings.Stars,
            @"accuracy" => ScosuDynamicCollectionsStrings.Accuracy,
            @"length" => ScosuDynamicCollectionsStrings.Length,
            var other => formatCapitalisedWord(other),
        };

        private static string formatCapitalisedWord(string word)
        {
            string trimmed = word.Trim();
            if (trimmed.Length == 0)
                return string.Empty;

            return char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
        }
    }
}
