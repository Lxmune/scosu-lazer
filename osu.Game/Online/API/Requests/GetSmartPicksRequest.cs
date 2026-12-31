// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.IO.Network;
using osu.Framework.Localisation;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    public enum SmartPicksCategory
    {
        ForYou,
        BestGains,
        AlmostFc,
        Unplayed,
    }

    public static class SmartPicksCategoryExtensions
    {
        public static string ToApiParameter(this SmartPicksCategory category) => category switch
        {
            SmartPicksCategory.ForYou => @"for_you",
            SmartPicksCategory.BestGains => @"best_gains",
            SmartPicksCategory.AlmostFc => @"almost_fc",
            SmartPicksCategory.Unplayed => @"unplayed",
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };

        public static LocalisableString ToDisplayLabel(this SmartPicksCategory category) => category switch
        {
            SmartPicksCategory.ForYou => ScosuSmartPicksStrings.ForYou,
            SmartPicksCategory.BestGains => ScosuSmartPicksStrings.ScoreFarm,
            SmartPicksCategory.AlmostFc => ScosuSmartPicksStrings.AlmostFc,
            SmartPicksCategory.Unplayed => ScosuSmartPicksStrings.Discover,
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };
    }

    /// <summary>
    /// scosu: fetches personalised beatmap recommendations from <c>GET /api/v2/smart-picks</c>.
    /// </summary>
    /// <remarks>
    /// Mods with default settings go as acronyms (<c>mods=DT,HD</c>), as they always have. As soon as one mod has
    /// custom settings (a Double Time speed, Difficulty Adjust values, ...) the whole selection goes as the
    /// <see cref="APIMod"/> list lazer submits scores with (only the settings that differ from their defaults),
    /// so the server estimates exactly what will be played.
    /// </remarks>
    public class GetSmartPicksRequest : APIRequest<APISmartPicksResponse>
    {
        public string Ruleset { get; }
        public SmartPicksCategory Category { get; }
        public IReadOnlyList<string> Mods { get; }

        /// <summary>
        /// The selected mods with their settings, sorted by acronym, without No Mod.
        /// </summary>
        public IReadOnlyList<APIMod> ModsWithSettings { get; }

        public string? ModsQueryParameter { get; }

        /// <summary>
        /// The most picks a request may ask for (the server refuses more).
        /// </summary>
        public const int MAX_LIMIT = 20;

        /// <summary>
        /// The most already-shown picks a request may leave out (the server refuses more).
        /// </summary>
        public const int MAX_EXCLUDED = 300;

        /// <summary>
        /// How many picks to ask for, or <c>null</c> for the server's default (5).
        /// </summary>
        public int? Limit { get; set; }

        /// <summary>
        /// Filters and the sort order, as query parameters (see <c>SmartPickFilterCriteria.CreateServerOptions</c>).
        /// Servers that don't know them ignore them.
        /// </summary>
        public IReadOnlyDictionary<string, string> Options { get; set; } = new Dictionary<string, string>();

        private IReadOnlyList<int> exclude = Array.Empty<int>();

        /// <summary>
        /// Beatmap IDs of picks already shown, so a refresh gets others. Only the latest <see cref="MAX_EXCLUDED"/> are sent.
        /// </summary>
        public IReadOnlyList<int> Exclude
        {
            get => exclude;
            set => exclude = value.Distinct().TakeLast(MAX_EXCLUDED).ToArray();
        }

        /// <summary>
        /// The <c>exclude</c> query parameter, or <c>null</c> when nothing is left out.
        /// </summary>
        public string? ExcludeQueryParameter => Exclude.Count == 0 ? null : string.Join(',', Exclude.Select(id => id.ToString(CultureInfo.InvariantCulture)));

        public GetSmartPicksRequest(string ruleset, SmartPicksCategory category, IEnumerable<string>? mods = null)
            : this(ruleset, category, mods?.Select(acronym => new APIMod { Acronym = acronym }))
        {
        }

        public GetSmartPicksRequest(string ruleset, SmartPicksCategory category, IEnumerable<APIMod>? mods)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ruleset);

            Ruleset = ruleset.Trim().ToLowerInvariant();
            Category = category;
            ModsWithSettings = normalizeMods(mods);
            Mods = ModsWithSettings.Select(m => m.Acronym).ToArray();
            ModsQueryParameter = CreateModsQueryParameter(ModsWithSettings);
        }

        /// <summary>
        /// The <c>mods</c> query parameter for <paramref name="mods"/> (already normalised), or <c>null</c> for No Mod.
        /// </summary>
        public static string? CreateModsQueryParameter(IReadOnlyList<APIMod> mods)
        {
            if (mods.Count == 0)
                return null;

            if (mods.All(m => m.Settings.Count == 0))
                return string.Join(',', mods.Select(m => m.Acronym));

            return JsonConvert.SerializeObject(mods.Select(m => new APIMod
            {
                Acronym = m.Acronym,
                // Sorted, so the same settings always make the same request.
                Settings = m.Settings.OrderBy(s => s.Key, StringComparer.Ordinal).ToDictionary(s => s.Key, s => s.Value),
            }), Formatting.None);
        }

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.AddParameter(@"ruleset", Ruleset);
            req.AddParameter(@"category", Category.ToApiParameter());

            if (ModsQueryParameter != null)
                req.AddParameter(@"mods", ModsQueryParameter);

            if (Limit is int limit)
                req.AddParameter(@"limit", Math.Clamp(limit, 1, MAX_LIMIT).ToString(CultureInfo.InvariantCulture));

            if (ExcludeQueryParameter != null)
                req.AddParameter(@"exclude", ExcludeQueryParameter);

            foreach (var (name, value) in Options)
                req.AddParameter(name, value);

            return req;
        }

        protected override string Target => @"smart-picks";

        private static IReadOnlyList<APIMod> normalizeMods(IEnumerable<APIMod>? mods)
        {
            if (mods == null)
                return Array.Empty<APIMod>();

            return mods.Where(m => m != null)
                       .Select(m => new APIMod { Acronym = m.Acronym?.Trim().ToUpperInvariant() ?? string.Empty, Settings = m.Settings })
                       .Where(m => !string.IsNullOrEmpty(m.Acronym) && !string.Equals(m.Acronym, @"NM", StringComparison.Ordinal))
                       .DistinctBy(m => m.Acronym, StringComparer.Ordinal)
                       .OrderBy(m => m.Acronym, StringComparer.Ordinal)
                       .ToArray();
        }
    }
}
