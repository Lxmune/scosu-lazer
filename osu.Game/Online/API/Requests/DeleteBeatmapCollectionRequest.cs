// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Net.Http;
using osu.Framework.IO.Network;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Deletes an online beatmap collection the local user owns (answered with 204).
    /// </summary>
    public class DeleteBeatmapCollectionRequest : APIRequest
    {
        public readonly long CollectionId;

        public DeleteBeatmapCollectionRequest(long collectionId)
        {
            CollectionId = collectionId;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Delete;
            return req;
        }
    }
}
