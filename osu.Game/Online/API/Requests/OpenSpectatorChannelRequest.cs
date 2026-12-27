// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Net.Http;
using osu.Framework.IO.Network;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// scosu: joins the chat of the players watching someone play, which that player is in as well.
    /// </summary>
    public class OpenSpectatorChannelRequest : APIRequest<APIChatChannel>
    {
        public readonly int UserId;

        public OpenSpectatorChannelRequest(int userId)
        {
            UserId = userId;
        }

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Post;

            req.AddParameter("type", "SPECTATOR");
            req.AddParameter("target_id", $"{UserId}");

            return req;
        }

        protected override string Target => @"chat/channels";
    }
}
