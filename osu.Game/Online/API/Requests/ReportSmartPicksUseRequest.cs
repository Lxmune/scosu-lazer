// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Net.Http;
using Newtonsoft.Json;
using osu.Framework.IO.Network;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// scosu: counts one use of Smart picks in the server's daily totals (it doesn't store who).
    /// </summary>
    public class ReportSmartPicksUseRequest : APIRequest
    {
        public const string OPEN = @"open";
        public const string DOWNLOAD = @"download";
        public const string PLAY = @"play";

        public readonly string Action;

        public ReportSmartPicksUseRequest(string action)
        {
            Action = action;
        }

        protected override string Target => @"smart-picks/used";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Post;
            req.ContentType = @"application/json";
            req.AddRaw(JsonConvert.SerializeObject(new { action = Action }));
            return req;
        }
    }
}
