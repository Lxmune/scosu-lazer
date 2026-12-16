// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Newtonsoft.Json;
using osu.Framework.IO.Network;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Changes the name, description, visibility, and appearance of an online beatmap collection the local user owns.
    /// </summary>
    public class UpdateBeatmapCollectionRequest : APIRequest<APIBeatmapCollectionDetail>
    {
        public readonly long CollectionId;
        public readonly string Name;
        public readonly string Description;
        public readonly bool IsPublic;
        public readonly long? CoverBeatmapSetId;
        public readonly string? AccentColour;
        public readonly int? ExpectedRevision;

        public UpdateBeatmapCollectionRequest(
            long collectionId,
            string name,
            string description,
            bool isPublic,
            long? coverBeatmapSetId = null,
            string? accentColour = null,
            int? expectedRevision = null)
        {
            CollectionId = collectionId;
            Name = APIBeatmapCollection.NormaliseName(name);
            Description = APIBeatmapCollection.NormaliseDescription(description);
            IsPublic = isPublic;
            CoverBeatmapSetId = coverBeatmapSetId;
            AccentColour = accentColour == string.Empty
                ? string.Empty
                : APIBeatmapCollection.IsValidAccentColour(accentColour) ? accentColour : null;
            ExpectedRevision = expectedRevision;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}";

        /// <summary>
        /// The JSON body sent.
        /// </summary>
        public string Body
        {
            get
            {
                var payload = new Dictionary<string, object>
                {
                    [@"name"] = Name,
                    [@"description"] = Description,
                    [@"is_public"] = IsPublic,
                };

                if (CoverBeatmapSetId.HasValue)
                    payload[@"cover_beatmapset_id"] = CoverBeatmapSetId.Value;

                if (AccentColour != null)
                    payload[@"accent_colour"] = AccentColour;

                if (ExpectedRevision.HasValue)
                    payload[@"expected_revision"] = ExpectedRevision.Value;

                return JsonConvert.SerializeObject(payload);
            }
        }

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
