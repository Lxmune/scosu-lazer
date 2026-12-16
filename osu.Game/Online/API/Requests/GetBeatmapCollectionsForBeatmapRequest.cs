// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Net;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Gets the online beatmap collections holding a difficulty: public ones, and the local user's own.
    /// </summary>
    public class GetBeatmapCollectionsForBeatmapRequest : GetBeatmapCollectionListRequest
    {
        public readonly long BeatmapId;

        public GetBeatmapCollectionsForBeatmapRequest(long beatmapId, int page = 1)
            : base(page)
        {
            BeatmapId = beatmapId;
        }

        protected override string Target => $@"beatmaps/{BeatmapId}/collections";

        /// <summary>
        /// Whether <paramref name="failure"/> (this request's) means the server answered HTTP 404:
        /// it does not know the difficulty yet, so no collection holds it.
        /// </summary>
        public bool IsNotFound(Exception failure)
            => (failure as APIException)?.StatusCode == HttpStatusCode.NotFound
               || WebRequest?.ResponseStatusCode == HttpStatusCode.NotFound;
    }
}
