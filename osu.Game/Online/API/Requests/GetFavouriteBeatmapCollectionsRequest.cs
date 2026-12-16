// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Gets the local user's favourited online beatmap collections.
    /// </summary>
    public class GetFavouriteBeatmapCollectionsRequest : GetBeatmapCollectionListRequest
    {
        public GetFavouriteBeatmapCollectionsRequest(
            int page = 1,
            BeatmapCollectionSort? sort = null,
            string? ruleset = null,
            double? minStars = null,
            double? maxStars = null,
            IEnumerable<APIBeatmapCollectionTag>? tags = null)
            : base(page, sort, ruleset, minStars, maxStars, tags)
        {
        }

        protected override string Target => @"me/beatmap-collections/favourites";
    }
}
