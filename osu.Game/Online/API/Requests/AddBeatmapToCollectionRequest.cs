// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Net.Http;
using Newtonsoft.Json;
using osu.Framework.IO.Network;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Adds a difficulty to an online beatmap collection the local user owns (answered with 204).
    /// </summary>
    public class AddBeatmapToCollectionRequest : APIRequest
    {
        public readonly long CollectionId;
        public readonly long BeatmapId;

        public AddBeatmapToCollectionRequest(long collectionId, long beatmapId)
        {
            CollectionId = collectionId;
            BeatmapId = beatmapId;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/beatmaps";

        /// <summary>
        /// The JSON body sent.
        /// </summary>
        public string Body => JsonConvert.SerializeObject(new { beatmap_id = BeatmapId });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Post;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }
}
