// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.IO.Network;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// scosu: fetches the ranked score the next ranks need, on the leaderboard the mods play on.
    /// </summary>
    public class GetSmartPickGoalsRequest : APIRequest<APISmartPickGoals>
    {
        private readonly string ruleset;
        private readonly string? mods;

        /// <param name="ruleset">The base ruleset's short name.</param>
        /// <param name="mods">As <see cref="GetSmartPicksRequest.ModsQueryParameter"/>.</param>
        public GetSmartPickGoalsRequest(string ruleset, string? mods)
        {
            this.ruleset = ruleset;
            this.mods = mods;
        }

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.AddParameter(@"ruleset", ruleset);

            if (!string.IsNullOrEmpty(mods))
                req.AddParameter(@"mods", mods);

            return req;
        }

        protected override string Target => @"smart-picks/goals";
    }
}
