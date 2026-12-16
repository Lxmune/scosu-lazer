// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Net.Http;
using osu.Framework.IO.Network;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// Favourites or unfavourites an online beatmap collection for the local user (answered with 204).
    /// </summary>
    public class SetBeatmapCollectionFavouriteRequest : APIRequest
    {
        public readonly long CollectionId;
        public readonly bool Favourite;

        public SetBeatmapCollectionFavouriteRequest(long collectionId, bool favourite)
        {
            CollectionId = collectionId;
            Favourite = favourite;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/favourite";

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = Favourite ? HttpMethod.Put : HttpMethod.Delete;
            return req;
        }
    }
}
