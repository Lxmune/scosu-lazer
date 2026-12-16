// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Net.Http;
using Newtonsoft.Json;
using osu.Framework.IO.Network;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Changes the name, description and visibility of an online beatmap collection the local user owns.
    /// </summary>
    public class UpdateBeatmapCollectionRequest : APIRequest<APIBeatmapCollectionDetail>
    {
        public readonly long CollectionId;
        public readonly string Name;
        public readonly string Description;
        public readonly bool IsPublic;

        public UpdateBeatmapCollectionRequest(long collectionId, string name, string description, bool isPublic)
        {
            CollectionId = collectionId;
            Name = APIBeatmapCollection.NormaliseName(name);
            Description = APIBeatmapCollection.NormaliseDescription(description);
            IsPublic = isPublic;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}";

        /// <summary>
        /// The JSON body sent.
        /// </summary>
        public string Body => JsonConvert.SerializeObject(new
        {
            name = Name,
            description = Description,
            is_public = IsPublic,
        });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Patch;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }
}
