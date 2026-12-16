// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Globalization;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Finds public online beatmap collections, matching <see cref="Query"/> when it is not empty.
    /// </summary>
    public class SearchBeatmapCollectionsRequest : GetBeatmapCollectionListRequest
    {
        public readonly string Query;

        public SearchBeatmapCollectionsRequest(string query, int page = 1)
            : base(page)
        {
            Query = query.Trim();
        }

        protected override string Target => @"beatmap-collections";

        public override IReadOnlyDictionary<string, string> QueryParameters
        {
            get
            {
                var parameters = new Dictionary<string, string>();

                if (Query.Length > 0)
                    parameters[@"q"] = Query;

                parameters[@"page"] = Page.ToString(CultureInfo.InvariantCulture);
                return parameters;
            }
        }
    }
}
