// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Net.Http;
using Newtonsoft.Json;
using osu.Framework.IO.Network;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Reorders the difficulties in an online beatmap collection the local user owns (answered with 204).
    /// </summary>
    public class ReorderBeatmapCollectionRequest : APIRequest
    {
        public readonly long CollectionId;
        public readonly long[] BeatmapIds;

        public ReorderBeatmapCollectionRequest(long collectionId, long[] beatmapIds)
        {
            CollectionId = collectionId;
            BeatmapIds = beatmapIds?.Where(id => id > 0).Distinct().ToArray() ?? Array.Empty<long>();
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/order";

        /// <summary>
        /// The JSON body sent.
        /// </summary>
        public string Body => JsonConvert.SerializeObject(new
        {
            beatmap_ids = BeatmapIds,
        });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Put;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }
}
