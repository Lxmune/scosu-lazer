// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using osu.Framework.IO.Network;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    public enum BeatmapCollectionSort
    {
        Updated,
        Popular,
        Difficulty,
    }

    /// <summary>
    /// Gets a page of a list of online beatmap collections (a scosu server endpoint); pages hold
    /// <see cref="APIBeatmapCollection.PAGE_SIZE"/> collections and count from 1.
    /// </summary>
    public abstract class GetBeatmapCollectionListRequest : APIRequest<APIBeatmapCollectionList>
    {
        public readonly int Page;
        public readonly BeatmapCollectionSort? Sort;
        public readonly string? Ruleset;
        public readonly double? MinStars;
        public readonly double? MaxStars;
        public readonly string? TagsQuery;

        protected GetBeatmapCollectionListRequest(
            int page,
            BeatmapCollectionSort? sort = null,
            string? ruleset = null,
            double? minStars = null,
            double? maxStars = null,
            IEnumerable<APIBeatmapCollectionTag>? tags = null)
        {
            Page = Math.Max(1, page);
            Sort = sort;
            Ruleset = normaliseRuleset(ruleset);
            MinStars = normaliseStars(minStars);
            MaxStars = normaliseStars(maxStars);

            if (MinStars.HasValue && MaxStars.HasValue && MinStars.Value > MaxStars.Value)
                (MinStars, MaxStars) = (MaxStars, MinStars);

            string formattedTags = APIBeatmapCollection.FormatTagQuery(tags);
            TagsQuery = formattedTags.Length > 0 ? formattedTags : null;
        }

        /// <summary>
        /// The query string parameters sent.
        /// </summary>
        public virtual IReadOnlyDictionary<string, string> QueryParameters => BuildBaseQueryParameters();

        protected Dictionary<string, string> BuildBaseQueryParameters()
        {
            var parameters = new Dictionary<string, string>
            {
                [@"page"] = Page.ToString(CultureInfo.InvariantCulture),
            };

            if (Sort.HasValue)
            {
                parameters[@"sort"] = Sort.Value switch
                {
                    BeatmapCollectionSort.Popular => @"popular",
                    BeatmapCollectionSort.Difficulty => @"difficulty",
                    _ => @"updated",
                };
            }

            if (!string.IsNullOrEmpty(Ruleset))
                parameters[@"ruleset"] = Ruleset;

            if (MinStars.HasValue)
                parameters[@"min_stars"] = MinStars.Value.ToString(@"0.##", CultureInfo.InvariantCulture);

            if (MaxStars.HasValue)
                parameters[@"max_stars"] = MaxStars.Value.ToString(@"0.##", CultureInfo.InvariantCulture);

            if (!string.IsNullOrEmpty(TagsQuery))
                parameters[@"tags"] = TagsQuery;

            return parameters;
        }

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();

            foreach (var (key, value) in QueryParameters)
                req.AddParameter(key, value, RequestParameterType.Query);

            return req;
        }

        private static string? normaliseRuleset(string? ruleset)
        {
            if (string.IsNullOrWhiteSpace(ruleset))
                return null;

            string trimmed = ruleset.Trim().ToLowerInvariant();
            return trimmed is @"osu" or @"taiko" or @"fruits" or @"mania" ? trimmed : null;
        }

        private static double? normaliseStars(double? stars)
        {
            if (!stars.HasValue || !double.IsFinite(stars.Value))
                return null;

            return Math.Clamp(stars.Value, 0, 1000);
        }
    }
}
