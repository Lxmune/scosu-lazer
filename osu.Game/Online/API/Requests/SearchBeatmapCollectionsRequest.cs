// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Finds public online beatmap collections, matching <see cref="Query"/> when it is not empty.
    /// </summary>
    public class SearchBeatmapCollectionsRequest : GetBeatmapCollectionListRequest
    {
        public readonly string Query;

        public SearchBeatmapCollectionsRequest(
            string query,
            int page = 1,
            BeatmapCollectionSort? sort = null,
            string? ruleset = null,
            double? minStars = null,
            double? maxStars = null,
            IEnumerable<APIBeatmapCollectionTag>? tags = null)
            : base(page, sort, ruleset, minStars, maxStars, tags)
        {
            Query = query.Trim();
        }

        protected override string Target => @"beatmap-collections";

        public override IReadOnlyDictionary<string, string> QueryParameters
        {
            get
            {
                var parameters = BuildBaseQueryParameters();

                if (Query.Length > 0)
                    parameters[@"q"] = Query;

                return parameters;
            }
        }
    }
}
