// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using osu.Framework.IO.Network;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Gets a page of a list of online beatmap collections (a scosu server endpoint); pages hold
    /// <see cref="APIBeatmapCollection.PAGE_SIZE"/> collections and count from 1.
    /// </summary>
    public abstract class GetBeatmapCollectionListRequest : APIRequest<APIBeatmapCollectionList>
    {
        public readonly int Page;

        protected GetBeatmapCollectionListRequest(int page)
        {
            Page = Math.Max(1, page);
        }

        /// <summary>
        /// The query string parameters sent.
        /// </summary>
        public virtual IReadOnlyDictionary<string, string> QueryParameters => new Dictionary<string, string>
        {
            [@"page"] = Page.ToString(CultureInfo.InvariantCulture),
        };

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();

            foreach (var (key, value) in QueryParameters)
                req.AddParameter(key, value, RequestParameterType.Query);

            return req;
        }
    }
}
