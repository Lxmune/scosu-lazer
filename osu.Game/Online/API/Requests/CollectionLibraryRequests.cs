// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// Requests of the collection library (local/online transfer and sync). They have their own response types so that
// they carry the revision and difficulty hashes sync depends on, independently of what the browser shows.

using System;
using System.Collections.Generic;
using System.Net.Http;
using Newtonsoft.Json;
using osu.Framework.IO.Network;

namespace osu.Game.Online.API.Requests
{
    /// <summary>
    /// The parts of an online collection which sync needs.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APILibraryCollection
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("owner_id")]
        public int OwnerId { get; set; }

        [JsonProperty("owner_name")]
        public string OwnerName { get; set; } = string.Empty;

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("is_public")]
        public bool IsPublic { get; set; }

        /// <summary>
        /// Increases with every change; null from a server without sync support.
        /// </summary>
        [JsonProperty("revision")]
        public long? Revision { get; set; }

        [JsonProperty("beatmaps")]
        public List<APILibraryBeatmap> Beatmaps { get; set; } = new List<APILibraryBeatmap>();
    }

    /// <summary>
    /// A difficulty as sync needs it.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APILibraryBeatmap
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("beatmapset_id")]
        public long BeatmapSetId { get; set; }

        [JsonProperty("checksum")]
        public string? Checksum { get; set; }

        [JsonProperty("artist")]
        public string Artist { get; set; } = string.Empty;

        [JsonProperty("title")]
        public string Title { get; set; } = string.Empty;

        [JsonProperty("difficulty")]
        public string Difficulty { get; set; } = string.Empty;
    }

    /// <summary>
    /// The difficulties the server recognised. Those it did not are left out.
    /// </summary>
    [JsonObject(ItemNullValueHandling = NullValueHandling.Ignore)]
    public class APILibraryResolution
    {
        [JsonProperty("beatmaps")]
        public List<APILibraryBeatmap> Beatmaps { get; set; } = new List<APILibraryBeatmap>();
    }

    /// <summary>Fetches an online collection for sync.</summary>
    public class GetLibraryCollectionRequest : APIRequest<APILibraryCollection>
    {
        public readonly long CollectionId;

        public GetLibraryCollectionRequest(long collectionId)
        {
            CollectionId = collectionId;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}";
    }

    /// <summary>
    /// Matches hashes and IDs to difficulties the server already knows.
    /// </summary>
    public class ResolveLibraryBeatmapsRequest : APIRequest<APILibraryResolution>
    {
        /// <summary>
        /// The most of each kind a single request may hold.
        /// </summary>
        public const int MAX_PER_REQUEST = 500;

        public readonly IReadOnlyList<string> Checksums;
        public readonly IReadOnlyList<long> BeatmapIds;

        public ResolveLibraryBeatmapsRequest(IReadOnlyList<string> checksums, IReadOnlyList<long> beatmapIds)
        {
            Checksums = checksums;
            BeatmapIds = beatmapIds;
        }

        protected override string Target => @"beatmap-collections/resolve";

        public string Body => JsonConvert.SerializeObject(new { checksums = Checksums, beatmap_ids = BeatmapIds });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Post;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }

    /// <summary>
    /// Creates a collection from the library. Always private: making it public is a separate, deliberate step.
    /// </summary>
    public class PublishLibraryCollectionRequest : APIRequest<APILibraryCollection>
    {
        public readonly string Name;
        public readonly IReadOnlyList<long> BeatmapIds;

        public PublishLibraryCollectionRequest(string name, IReadOnlyList<long> beatmapIds)
        {
            Name = name;
            BeatmapIds = beatmapIds;
        }

        protected override string Target => @"beatmap-collections";

        public string Body => JsonConvert.SerializeObject(new { name = Name, description = string.Empty, is_public = false, beatmap_ids = BeatmapIds });

        protected override WebRequest CreateWebRequest()
        {
            var req = base.CreateWebRequest();
            req.Method = HttpMethod.Post;
            req.ContentType = @"application/json";
            req.AddRaw(Body);
            return req;
        }
    }

    /// <summary>
    /// Replaces an owned collection's difficulties, only if nothing changed since <see cref="ExpectedRevision"/> (409 otherwise).
    /// </summary>
    public class ReplaceLibraryBeatmapsRequest : APIRequest<APILibraryCollection>
    {
        public readonly long CollectionId;
        public readonly long ExpectedRevision;
        public readonly IReadOnlyList<long> BeatmapIds;

        public ReplaceLibraryBeatmapsRequest(long collectionId, long expectedRevision, IReadOnlyList<long> beatmapIds)
        {
            CollectionId = collectionId;
            ExpectedRevision = expectedRevision;
            BeatmapIds = beatmapIds;
        }

        protected override string Target => $@"beatmap-collections/{CollectionId}/beatmaps";

        public string Body => JsonConvert.SerializeObject(new { expected_revision = ExpectedRevision, beatmap_ids = BeatmapIds, mode = @"replace" });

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
