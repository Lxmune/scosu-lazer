// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Newtonsoft.Json;
using osu.Framework.IO.Network;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Creates an online beatmap collection owned by the local user, holding <see cref="BeatmapIds"/> to start with.
    /// </summary>
    public class CreateBeatmapCollectionRequest : APIRequest<APIBeatmapCollectionDetail>
    {
        public readonly string Name;
        public readonly string Description;
        public readonly bool IsPublic;
        public readonly IReadOnlyList<long> BeatmapIds;

        public CreateBeatmapCollectionRequest(string name, string description, bool isPublic, IEnumerable<long>? beatmapIds = null)
        {
            Name = APIBeatmapCollection.NormaliseName(name);
            Description = APIBeatmapCollection.NormaliseDescription(description);
            IsPublic = isPublic;
            BeatmapIds = beatmapIds?.Where(id => id > 0).Distinct().ToArray() ?? Array.Empty<long>();
        }

        protected override string Target => @"beatmap-collections";

        /// <summary>
        /// The JSON body sent.
        /// </summary>
        public string Body => BeatmapIds.Count > 0
            ? JsonConvert.SerializeObject(new
            {
                name = Name,
                description = Description,
                is_public = IsPublic,
                beatmap_ids = BeatmapIds,
            })
            : JsonConvert.SerializeObject(new
            {
                name = Name,
                description = Description,
                is_public = IsPublic,
            });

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
