// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Net.Http;
using osu.Framework.IO.Network;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Removes a difficulty from an online beatmap collection the local user owns (answered with 204).
    /// </summary>
    public class RemoveBeatmapFromCollectionRequest : APIRequest
    {
        public readonly long CollectionId;
        public readonly long BeatmapId;

        public RemoveBeatmapFromCollectionRequest(long collectionId, long beatmapId)
        {
            CollectionId = collectionId;
            BeatmapId = beatmapId;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/beatmaps/{BeatmapId}";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Delete;
            return req;
        }
    }
}
