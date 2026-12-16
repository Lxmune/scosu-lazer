// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Gets the local user's online beatmap collections, private ones included.
    /// </summary>
    public class GetMyBeatmapCollectionsRequest : GetBeatmapCollectionListRequest
    {
        public GetMyBeatmapCollectionsRequest(int page = 1)
            : base(page)
        {
        }

        protected override string Target => @"me/beatmap-collections";
    }
}
