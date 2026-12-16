// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Gets the local user's online beatmap collections, private ones included.
    /// </summary>
    public class GetMyBeatmapCollectionsRequest : GetBeatmapCollectionListRequest
    {
        public GetMyBeatmapCollectionsRequest(
            int page = 1,
            BeatmapCollectionSort? sort = null,
            string? ruleset = null,
            double? minStars = null,
            double? maxStars = null,
            IEnumerable<APIBeatmapCollectionTag>? tags = null,
            string query = "")
            : base(page, sort, ruleset, minStars, maxStars, tags)
        {
            Query = query.Trim();
        }

        public readonly string Query;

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

        protected override string Target => @"me/beatmap-collections";
    }
}
