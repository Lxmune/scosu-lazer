// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// The order picks are shown in. <see cref="Recommended"/> keeps the server's order.
    /// </summary>
    public enum SmartPickSortMode
    {
        Recommended,
        Gain,
        GainPerMinute,
        Shortest,
        Longest,
        Easiest,
        Hardest,
    }

    public enum SmartPickLengthFilter
    {
        Any,
        UpTo2Minutes,
        UpTo3Minutes,
        UpTo5Minutes,
        Over5Minutes,
    }

    public enum SmartPickStarsFilter
    {
        Any,
        Below3,
        From3To4,
        From4To5,
        From5To6,
        From6,
    }

    public enum SmartPickBpmFilter
    {
        Any,
        Below150,
        From150To180,
        From180To220,
        From220,
    }

    public enum SmartPickPlayedFilter
    {
        Any,
        Played,
        Unplayed,
    }

    /// <summary>
    /// Local sorting and filtering of the picks the server sent. Pure logic, without drawables.
    /// </summary>
    public class SmartPickFilterCriteria
    {
        public SmartPickSortMode Sort { get; set; }

        public SmartPickLengthFilter Length { get; set; }

        public SmartPickStarsFilter Stars { get; set; }

        public SmartPickBpmFilter Bpm { get; set; }

        public SmartPickPlayedFilter Played { get; set; }

        /// <summary>
        /// Only picks whose beatmap is in the local library, as the lookup passed to <see cref="Apply"/> says.
        /// </summary>
        public bool InstalledOnly { get; set; }

        private string searchText = string.Empty;

        /// <summary>
        /// Words that must all appear in the title, artist, mapper, difficulty name, tags or beatmap ID (ignoring case).
        /// </summary>
        public string SearchText
        {
            get => searchText;
            set => searchText = value ?? string.Empty;
        }

        /// <summary>
        /// Whether anything can leave picks out. The sort order alone doesn't count.
        /// </summary>
        public bool HasFilters
            => Length != SmartPickLengthFilter.Any
               || Stars != SmartPickStarsFilter.Any
               || Bpm != SmartPickBpmFilter.Any
               || Played != SmartPickPlayedFilter.Any
               || InstalledOnly
               || searchTerms().Length > 0;

        /// <summary>
        /// Whether everything, the sort order included, is as after <see cref="Reset"/>.
        /// </summary>
        public bool IsDefault => !HasFilters && Sort == SmartPickSortMode.Recommended;

        public void Reset()
        {
            Sort = SmartPickSortMode.Recommended;
            Length = SmartPickLengthFilter.Any;
            Stars = SmartPickStarsFilter.Any;
            Bpm = SmartPickBpmFilter.Any;
            Played = SmartPickPlayedFilter.Any;
            InstalledOnly = false;
            SearchText = string.Empty;
        }

        public SmartPickFilterCriteria Clone() => (SmartPickFilterCriteria)MemberwiseClone();

        /// <summary>
        /// The picks that pass every filter, in the chosen order. Ties keep the server's order.
        /// </summary>
        /// <param name="source">The picks in the server's (recommended) order. Null entries are skipped.</param>
        /// <param name="isInstalled">Whether a beatmap ID is in the local library. Only called while <see cref="InstalledOnly"/> is on.</param>
        public IReadOnlyList<APISmartPick> Apply(IEnumerable<APISmartPick?>? source, Func<int, bool>? isInstalled)
        {
            if (source == null)
                return Array.Empty<APISmartPick>();

            string[] terms = searchTerms();

            var matching = source.Where(p => p != null)
                                 .Select(p => p!)
                                 .Where(p => matches(p, terms, isInstalled))
                                 .Select((pick, index) => (pick, index));

            IEnumerable<(APISmartPick pick, int index)> ordered = Sort switch
            {
                SmartPickSortMode.Gain => matching.OrderByDescending(x => Math.Max(0, x.pick.EstimatedGain)).ThenBy(x => x.index),
                SmartPickSortMode.GainPerMinute => matching.OrderByDescending(x => GainPerMinute(x.pick)).ThenBy(x => x.index),
                // Unknown lengths go last in both directions.
                SmartPickSortMode.Shortest => matching.OrderBy(x => x.pick.LengthSeconds > 0 ? 0 : 1).ThenBy(x => x.pick.LengthSeconds).ThenBy(x => x.index),
                SmartPickSortMode.Longest => matching.OrderBy(x => x.pick.LengthSeconds > 0 ? 0 : 1).ThenByDescending(x => x.pick.LengthSeconds).ThenBy(x => x.index),
                SmartPickSortMode.Easiest => matching.OrderBy(x => finite(x.pick.Stars)).ThenBy(x => x.index),
                SmartPickSortMode.Hardest => matching.OrderByDescending(x => finite(x.pick.Stars)).ThenBy(x => x.index),
                _ => matching,
            };

            return ordered.Select(x => x.pick).ToArray();
        }

        /// <summary>
        /// Estimated gain per minute of play, or -1 when the length is unknown (sorted after every known rate).
        /// </summary>
        public static double GainPerMinute(APISmartPick pick)
        {
            if (pick.LengthSeconds <= 0)
                return -1;

            return Math.Max(0, pick.EstimatedGain) * 60.0 / pick.LengthSeconds;
        }

        public static bool MatchesLength(SmartPickLengthFilter filter, int lengthSeconds)
        {
            if (filter == SmartPickLengthFilter.Any)
                return true;

            if (lengthSeconds <= 0)
                return false;

            return filter switch
            {
                SmartPickLengthFilter.UpTo2Minutes => lengthSeconds <= 120,
                SmartPickLengthFilter.UpTo3Minutes => lengthSeconds <= 180,
                SmartPickLengthFilter.UpTo5Minutes => lengthSeconds <= 300,
                SmartPickLengthFilter.Over5Minutes => lengthSeconds > 300,
                _ => true,
            };
        }

        public static bool MatchesStars(SmartPickStarsFilter filter, double stars)
        {
            if (filter == SmartPickStarsFilter.Any)
                return true;

            if (double.IsNaN(stars) || stars < 0)
                return false;

            return filter switch
            {
                SmartPickStarsFilter.Below3 => stars < 3,
                SmartPickStarsFilter.From3To4 => stars >= 3 && stars < 4,
                SmartPickStarsFilter.From4To5 => stars >= 4 && stars < 5,
                SmartPickStarsFilter.From5To6 => stars >= 5 && stars < 6,
                SmartPickStarsFilter.From6 => stars >= 6,
                _ => true,
            };
        }

        public static bool MatchesBpm(SmartPickBpmFilter filter, double bpm)
        {
            if (filter == SmartPickBpmFilter.Any)
                return true;

            if (double.IsNaN(bpm) || bpm <= 0)
                return false;

            return filter switch
            {
                SmartPickBpmFilter.Below150 => bpm < 150,
                SmartPickBpmFilter.From150To180 => bpm >= 150 && bpm < 180,
                SmartPickBpmFilter.From180To220 => bpm >= 180 && bpm < 220,
                SmartPickBpmFilter.From220 => bpm >= 220,
                _ => true,
            };
        }

        /// <summary>
        /// A pick counts as played when it has a best score.
        /// </summary>
        public static bool MatchesPlayed(SmartPickPlayedFilter filter, APISmartPick pick) => filter switch
        {
            SmartPickPlayedFilter.Played => pick.BestScore > 0,
            SmartPickPlayedFilter.Unplayed => pick.BestScore <= 0,
            _ => true,
        };

        public static bool MatchesSearch(APISmartPick pick, string? search) => matchesSearch(pick, splitTerms(search));

        private bool matches(APISmartPick pick, string[] terms, Func<int, bool>? isInstalled)
        {
            if (!MatchesLength(Length, pick.LengthSeconds)
                || !MatchesStars(Stars, pick.Stars)
                || !MatchesBpm(Bpm, pick.BPM)
                || !MatchesPlayed(Played, pick)
                || !matchesSearch(pick, terms))
                return false;

            // Last, since the lookup may hit the database.
            if (InstalledOnly && (isInstalled == null || !isInstalled(pick.BeatmapId)))
                return false;

            return true;
        }

        private string[] searchTerms() => splitTerms(searchText);

        private static string[] splitTerms(string? search)
            => string.IsNullOrWhiteSpace(search)
                ? Array.Empty<string>()
                : search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        private static bool matchesSearch(APISmartPick pick, string[] terms)
        {
            if (terms.Length == 0)
                return true;

            var fields = new List<string?>
            {
                pick.Title,
                pick.Artist,
                pick.Creator,
                pick.Difficulty,
                pick.BeatmapId > 0 ? pick.BeatmapId.ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
            };

            if (pick.Tags != null)
                fields.AddRange(pick.Tags);

            return terms.All(term => fields.Any(f => f != null && f.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        private static double finite(double value) => double.IsNaN(value) ? 0 : value;
    }
}
