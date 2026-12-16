// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Gets an online beatmap collection with its difficulties.
    /// </summary>
    public class GetBeatmapCollectionRequest : APIRequest<APIBeatmapCollectionDetail>
    {
        public readonly long CollectionId;

        public GetBeatmapCollectionRequest(long collectionId)
        {
            CollectionId = collectionId;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}";
    }
}
