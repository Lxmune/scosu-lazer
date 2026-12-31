// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Framework.Localisation;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Users;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// scosu: what the daily tasks tile and the login briefing card say, apart from how they look.
    /// </summary>
    public static class DailyTaskFormatting
    {
        /// <summary>
        /// How many lost first places the briefing names (it counts the rest).
        /// </summary>
        public const int MAX_SNIPES_SHOWN = 2;

        /// <summary>
        /// The task in words, with its number, after the mode it is about if that isn't the board's: "standard RX · Gain 76M ranked score".
        /// </summary>
        public static LocalisableString Describe(APIDailyTasks.DailyTask task, string boardMode)
        {
            if (string.IsNullOrEmpty(task.Mode) || task.Mode == boardMode)
                return Describe(task);

            return LocalisableString.Interpolate($@"{modeName(task.Mode)} · {Describe(task)}");
        }

        /// <summary>
        /// A ruleset or a Relax or Autopilot leaderboard, by the names the ruleset selector uses.
        /// </summary>
        private static string modeName(string shortName)
        {
            var mode = new RulesetInfo { ShortName = shortName };
            string played = mode.GetPlayedRulesetShortName();
            string name = played switch
            {
                @"osu" => @"standard",
                @"fruits" => @"catch",
                _ => played,
            };

            return mode.GetRelaxLeaderboardMod() is string mod ? $@"{name} {mod}" : name;
        }

        /// <summary>
        /// The task in words, with its number.
        /// </summary>
        public static LocalisableString Describe(APIDailyTasks.DailyTask task)
        {
            switch (task.Kind)
            {
                case @"gain_ranked_score":
                    return ScosuDailyStrings.GainRankedScore(ScosuMenuFormatting.CompactScore(task.Target));

                case @"improve_best":
                    return ScosuDailyStrings.ImproveBest(task.Param);

                case @"fail_then_pass":
                    return ScosuDailyStrings.FailThenPass;

                case @"return_to_map":
                    return task.Param == 0 ? ScosuDailyStrings.ReplayMap : ScosuDailyStrings.ReturnToMap(task.Param);

                case @"one_miss":
                    return ScosuDailyStrings.OneMiss;

                case @"daily_challenge_pass":
                    return ScosuDailyStrings.DailyChallengePass;

                case @"daily_challenge_top":
                    return ScosuDailyStrings.DailyChallengeTop(task.Param);

                case @"take_first":
                    return ScosuDailyStrings.TakeFirst;

                case @"rising_stars":
                    return ScosuDailyStrings.RisingStars(task.Target);

                case @"full_combo_above":
                    return ScosuDailyStrings.FullComboAbove((task.Param / 100.0).ToString(@"0.#", CultureInfo.InvariantCulture));

                case @"high_accuracy":
                    return ScosuDailyStrings.HighAccuracy(task.Param);

                case @"rank_s":
                    return ScosuDailyStrings.RankS;

                case @"modded_pass":
                    return ScosuDailyStrings.ModdedPass;

                case @"new_map":
                    return ScosuDailyStrings.NewMap;

                case @"combo_above":
                    return ScosuDailyStrings.ComboAbove(task.Param.ToString(@"N0", CultureInfo.InvariantCulture));

                case @"different_maps":
                    return task.Param == 0
                        ? ScosuDailyStrings.DifferentMaps(task.Target)
                        : ScosuDailyStrings.Variety(task.Target, (task.Param / 100.0).ToString(@"0.#", CultureInfo.InvariantCulture));

                case @"long_map":
                    return ScosuDailyStrings.LongMap(Math.Round(task.Param / 60.0).ToString(CultureInfo.InvariantCulture));

                default:
                    // A task this build doesn't know yet: its key is better than nothing.
                    return task.Kind;
            }
        }

        /// <summary>
        /// How far along the task is, from 0 to 1.
        /// </summary>
        public static float Progress(APIDailyTasks.DailyTask task)
        {
            if (task.Completed)
                return 1;

            if (task.Target <= 0)
                return 0;

            return Math.Clamp((float)task.Progress / task.Target, 0, 1);
        }

        /// <summary>
        /// A rank change, better (lower) being positive: "+3", "-12"; null when either rank is unknown or it didn't change.
        /// </summary>
        public static string? RankDelta(long? before, long? now)
        {
            if (before is not long then || now is not long current || then == current)
                return null;

            long up = then - current;
            return up > 0 ? $@"+{up.ToString(@"N0", CultureInfo.InvariantCulture)}" : $@"-{(-up).ToString(@"N0", CultureInfo.InvariantCulture)}";
        }

        /// <summary>
        /// Where the user stands and what changed since the last session, one line each: ranks, ranked score, first places lost.
        /// The daily tasks and the account standing aren't in it.
        /// </summary>
        /// <param name="briefing">What the server said at the start of the session; null when it couldn't be asked.</param>
        /// <param name="statistics">The user's statistics now, on the briefing's leaderboard; null until they are known.</param>
        public static IReadOnlyList<BriefingChange> BriefingLines(APIBriefing? briefing, UserStatistics? statistics)
        {
            var lines = new List<BriefingChange>();

            addRank(BriefingChangeKind.GlobalRank, briefing?.GlobalRank, statistics?.GlobalRank, ScosuDailyStrings.GlobalRank, ScosuDailyStrings.GlobalRankChange);
            addRank(BriefingChangeKind.CountryRank, briefing?.CountryRank, statistics?.CountryRank, ScosuDailyStrings.CountryRank, ScosuDailyStrings.CountryRankChange);

            long? score = statistics?.RankedScore ?? briefing?.RankedScore?.Now;
            long gain = score - briefing?.RankedScore?.Before ?? 0;

            if (score > 0 || gain != 0)
            {
                string total = ScosuMenuFormatting.CompactScore(score ?? 0);

                lines.Add(gain == 0
                    ? new BriefingChange(BriefingChangeKind.RankedScore, ScosuDailyStrings.RankedScore(total))
                    : new BriefingChange(BriefingChangeKind.RankedScore,
                        ScosuDailyStrings.RankedScoreChange(total, $@"{(gain > 0 ? @"+" : string.Empty)}{ScosuMenuFormatting.CompactScore(gain)}"), gain > 0));
            }

            if (briefing == null)
                return lines;

            var named = briefing.Snipes.Take(MAX_SNIPES_SHOWN).ToList();

            foreach (var snipe in named)
            {
                lines.Add(new BriefingChange(BriefingChangeKind.LostFirst,
                    snipe.By != null ? ScosuDailyStrings.Sniped(snipe.By.Username, snipe.Title) : ScosuDailyStrings.LostFirst(snipe.Title), false, snipe.BeatmapId));
            }

            int unnamed = Math.Max(briefing.SnipeCount, named.Count) - named.Count;

            if (unnamed > 0)
                lines.Add(new BriefingChange(BriefingChangeKind.MoreLostFirsts, ScosuDailyStrings.MoreSnipes(unnamed), false));

            return lines;

            void addRank(BriefingChangeKind kind, APIBriefing.RankChange? change, long? current, Func<string, LocalisableString> same, Func<string, string, LocalisableString> changed)
            {
                if ((current ?? change?.Now) is not long now)
                    return;

                lines.Add(RankDelta(change?.Before, now) is string delta
                    ? new BriefingChange(kind, changed(formatRank(now), delta), now < change!.Before)
                    : new BriefingChange(kind, same(formatRank(now))));
            }
        }

        /// <summary>
        /// One line of the briefing.
        /// </summary>
        /// <param name="Kind">What it is about, which is where clicking it goes.</param>
        /// <param name="Text">It in words.</param>
        /// <param name="Improved">Whether it got better (a rank up, score gained) or worse (a rank down, a first place lost); null when neither or the same.</param>
        /// <param name="BeatmapId">The beatmap of a lost first place.</param>
        public readonly record struct BriefingChange(BriefingChangeKind Kind, LocalisableString Text, bool? Improved = null, long BeatmapId = 0);

        public enum BriefingChangeKind
        {
            GlobalRank,
            CountryRank,
            RankedScore,
            LostFirst,
            MoreLostFirsts,
        }

        private static string formatRank(long rank) => $@"#{rank.ToString(@"N0", CultureInfo.InvariantCulture)}";
    }
}
