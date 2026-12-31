// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.SmartPicks
{
    public static class SmartPicksFormatting
    {
        public static string FormatGain(long gain)
        {
            long clamped = Math.Max(0, gain);

            if (clamped >= 1_000_000_000)
                return $@"+{(clamped / 1_000_000_000.0).ToString(@"0.00", CultureInfo.InvariantCulture)}B";

            if (clamped >= 100_000)
                return $@"+{(clamped / 1_000_000.0).ToString(@"0.00", CultureInfo.InvariantCulture)}M";

            if (clamped >= 1_000)
                return $@"+{(clamped / 1_000.0).ToString(@"0.#", CultureInfo.InvariantCulture)}K";

            return $@"+{clamped.ToString(CultureInfo.InvariantCulture)}";
        }

        public static string FormatLength(int lengthSeconds)
        {
            int clamped = Math.Max(0, lengthSeconds);
            var span = TimeSpan.FromSeconds(clamped);

            return span.TotalHours >= 1
                ? $@"{(int)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}"
                : $@"{span.Minutes}:{span.Seconds:00}";
        }

        public static string FormatBPM(double bpm)
            => $@"{bpm.ToString(@"0.#", CultureInfo.InvariantCulture)} BPM";

        public static string FormatDifficultyStat(double value)
            => value.ToString(@"0.#", CultureInfo.InvariantCulture);

        public static string FormatStars(double stars)
            => stars.ToString(@"0.00", CultureInfo.InvariantCulture);

        public static string FormatStatus(string? status) => FormatStatusText(status).ToEnglish();

        public static LocalisableString FormatStatusText(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return ScosuSmartPicksStrings.Ranked;

            string trimmed = status.Trim().Replace('_', ' ');
            return trimmed.ToLowerInvariant() switch
            {
                @"ranked" => ScosuSmartPicksStrings.Ranked,
                @"loved" => ScosuSmartPicksStrings.Loved,
                @"approved" => ScosuSmartPicksStrings.Approved,
                @"qualified" => ScosuSmartPicksStrings.Qualified,
                @"pending" => ScosuSmartPicksStrings.Pending,
                @"graveyard" => ScosuSmartPicksStrings.Graveyard,
                @"wip" => ScosuSmartPicksStrings.Wip,
                _ => char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant(),
            };
        }

        public static string FormatScoreSummary(long bestScore, long targetScore, double accuracy) => FormatScoreSummaryText(bestScore, targetScore, accuracy).ToEnglish();

        public static LocalisableString FormatScoreSummaryText(long bestScore, long targetScore, double accuracy)
        {
            string target = Math.Max(0, targetScore).ToString(@"N0", CultureInfo.InvariantCulture);
            string acc = accuracy.ToString(@"0.#", CultureInfo.InvariantCulture);

            if (bestScore > 0)
            {
                string best = bestScore.ToString(@"N0", CultureInfo.InvariantCulture);
                return ScosuSmartPicksStrings.BestToTarget(best, target, acc);
            }

            return ScosuSmartPicksStrings.NoBestToTarget(target, acc);
        }

        public static string FormatPicksCount(int count) => FormatPicksCountText(count).ToEnglish();

        public static LocalisableString FormatPicksCountText(int count)
            => ScosuSmartPicksStrings.PickCount(count);

        /// <summary>
        /// "up to +133K" over all picks, for the list's header.
        /// </summary>
        public static string FormatTotalGain(IEnumerable<APISmartPick> picks) => FormatTotalGainText(picks).ToEnglish();

        public static LocalisableString FormatTotalGainText(IEnumerable<APISmartPick> picks)
            => ScosuSmartPicksStrings.TotalGain(FormatGain(picks.Sum(p => Math.Max(0, p.EstimatedGain))));

        /// <summary>
        /// The list's header: "40 PICKS  ·  UP TO +1.2M", or "4 OF 40 PICKS" when some are left out here.
        /// </summary>
        public static string FormatPicksHeader(IReadOnlyList<APISmartPick> picks, int? total = null) => FormatPicksHeaderText(picks, total).ToEnglish();

        public static LocalisableString FormatPicksHeaderText(IReadOnlyList<APISmartPick> picks, int? total = null)
        {
            LocalisableString count = total > picks.Count ? ScosuSmartPicksStrings.ShownPicks(picks.Count, total.Value) : FormatPicksCountText(picks.Count);
            return LocalisableString.Interpolate($@"{count}  ·  {FormatTotalGainText(picks).ToUpper()}");
        }

        /// <summary>
        /// What the player would likely gain, or a full combo's gain from servers that only send that.
        /// </summary>
        public static long GetLikelyGain(APISmartPick pick) => Math.Max(0, pick.LikelyGain ?? pick.EstimatedGain);

        /// <summary>
        /// The estimated gain per minute of play ("+12.4K / min"), or empty when the length is unknown.
        /// </summary>
        public static string FormatGainPerMinute(long gain, int lengthSeconds) => FormatGainPerMinuteText(gain, lengthSeconds).ToEnglish();

        public static LocalisableString FormatGainPerMinuteText(long gain, int lengthSeconds)
        {
            if (lengthSeconds <= 0 || gain <= 0)
                return string.Empty;

            return ScosuSmartPicksStrings.PerMinute(FormatGain((long)Math.Round(gain * 60.0 / lengthSeconds)));
        }

        /// <summary>
        /// What the button for a pick in this state does, or how far its download is.
        /// </summary>
        public static LocalisableString FormatMapStateTooltip(SmartPickMapState state) => state.Download switch
        {
            SmartPickDownloadState.Installed => state.PlayedSince ? ScosuSmartPicksStrings.PlayedTick : ScosuSmartPicksStrings.SelectMap,
            SmartPickDownloadState.Queued => ScosuSmartPicksStrings.Queued,
            SmartPickDownloadState.Downloading => ScosuSmartPicksStrings.Downloading(FormatPercent(state.Progress)),
            SmartPickDownloadState.Importing => ScosuSmartPicksStrings.Importing,
            SmartPickDownloadState.Failed => ScosuSmartPicksStrings.DownloadFailed,
            SmartPickDownloadState.Unavailable => ScosuSmartPicksStrings.NotInDownload,
            _ => ScosuSmartPicksStrings.DownloadTooltip,
        };

        public static int FormatPercent(float progress) => (int)Math.Floor(Math.Clamp(progress, 0, 1) * 100);

        public const string KIND_ALMOST_FC = @"almost_fc";
        public const string KIND_IMPROVE = @"improve";
        public const string KIND_DISCOVER = @"discover";

        /// <summary>
        /// The pick's kind, also for servers that don't send one (a pick without a best score is a discovery).
        /// </summary>
        public static string GetKind(APISmartPick pick)
        {
            if (!string.IsNullOrEmpty(pick.Kind))
                return pick.Kind;

            return pick.BestScore > 0 ? KIND_IMPROVE : KIND_DISCOVER;
        }

        public static string FormatKind(string kind) => FormatKindText(kind).ToEnglish();

        public static LocalisableString FormatKindText(string kind) => kind switch
        {
            KIND_ALMOST_FC => ScosuSmartPicksStrings.KindAlmostFc,
            KIND_DISCOVER => ScosuSmartPicksStrings.KindDiscover,
            _ => ScosuSmartPicksStrings.KindImprove,
        };

        public static Color4 GetKindColour(string kind) => kind switch
        {
            KIND_ALMOST_FC => Color4Extensions.FromHex(@"ffcb78"),
            KIND_DISCOVER => Color4Extensions.FromHex(@"81f5d0"),
            _ => Color4Extensions.FromHex(@"8fc8ff"),
        };

        public static string FormatCombo(int combo, int maxCombo)
        {
            string current = Math.Max(0, combo).ToString(@"N0", CultureInfo.InvariantCulture);
            return maxCombo > 0 ? $@"{current}x / {maxCombo.ToString(@"N0", CultureInfo.InvariantCulture)}x" : $@"{current}x";
        }

        public static IReadOnlyList<string> ExtractModAcronyms(IEnumerable<Mod>? mods)
        {
            if (mods == null)
                return Array.Empty<string>();

            return mods.Select(m => m.Acronym?.Trim().ToUpperInvariant())
                       .Where(a => !string.IsNullOrEmpty(a) && !string.Equals(a, @"NM", StringComparison.Ordinal))
                       .Select(a => a!)
                       .Distinct(StringComparer.Ordinal)
                       .OrderBy(a => a, StringComparer.Ordinal)
                       .ToArray();
        }

        /// <summary>
        /// The selected mods as the server reads them: with the settings that differ from their defaults.
        /// </summary>
        public static IReadOnlyList<APIMod> ExtractApiMods(IEnumerable<Mod>? mods)
            => mods?.Select(m => new APIMod(m)).ToArray() ?? Array.Empty<APIMod>();

        public static string FormatModsSummary(IEnumerable<Mod>? mods) => FormatModsSummaryText(mods).ToEnglish();

        public static LocalisableString FormatModsSummaryText(IEnumerable<Mod>? mods)
        {
            var selected = (mods ?? Enumerable.Empty<Mod>())
                           .Where(m => !string.IsNullOrWhiteSpace(m.Acronym) && !string.Equals(m.Acronym.Trim(), @"NM", StringComparison.OrdinalIgnoreCase))
                           .DistinctBy(m => m.Acronym.Trim().ToUpperInvariant())
                           .OrderBy(m => m.Acronym.Trim().ToUpperInvariant(), StringComparer.Ordinal)
                           .ToArray();

            return selected.Length == 0 ? ScosuSmartPicksStrings.NoMod : ScosuTextFormatting.Join(selected.Select(formatMod), @", ");

            // Custom settings are part of what the picks are for: "DT 1.20x", or "DA (custom)" when they don't fit in a word.
            static LocalisableString formatMod(Mod mod)
            {
                string acronym = mod.Acronym.Trim().ToUpperInvariant();

                if (mod.UsesDefaultConfiguration)
                    return acronym;

                return string.IsNullOrEmpty(mod.ExtendedIconInformation) ? ScosuSmartPicksStrings.CustomMod(acronym) : $@"{acronym} {mod.ExtendedIconInformation}";
            }
        }

        public static string? GetBaseRulesetShortName(RulesetInfo? ruleset)
        {
            if (ruleset == null || ruleset.OnlineID < 0 || ruleset.OnlineID > 3)
                return null;

            return ruleset.ShortName switch
            {
                @"osu" or @"taiko" or @"fruits" or @"mania" => ruleset.ShortName,
                _ => null,
            };
        }

        public static IBeatmapSetOnlineInfo? CreateCoverInfo(int beatmapSetId)
        {
            if (beatmapSetId <= 0)
                return null;

            return new APIBeatmapSet
            {
                OnlineID = beatmapSetId,
                Covers = new BeatmapSetOnlineCovers
                {
                    Cover = $@"https://assets.ppy.sh/beatmaps/{beatmapSetId}/covers/cover@2x.jpg",
                    CoverLowRes = $@"https://assets.ppy.sh/beatmaps/{beatmapSetId}/covers/cover.jpg",
                    Card = $@"https://assets.ppy.sh/beatmaps/{beatmapSetId}/covers/card@2x.jpg",
                    CardLowRes = $@"https://assets.ppy.sh/beatmaps/{beatmapSetId}/covers/card.jpg",
                    List = $@"https://assets.ppy.sh/beatmaps/{beatmapSetId}/covers/list@2x.jpg",
                    ListLowRes = $@"https://assets.ppy.sh/beatmaps/{beatmapSetId}/covers/list.jpg",
                }
            };
        }
    }
}
