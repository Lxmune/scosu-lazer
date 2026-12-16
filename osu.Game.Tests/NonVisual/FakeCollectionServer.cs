// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using osu.Game.Collections.Sync;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>
    /// An in-memory stand-in for the server's collection routes, following its published contract. Nothing leaves the process.
    /// </summary>
    public class FakeCollectionServer : ICollectionRemote
    {
        public CollectionAccount? Account { get; set; } = new CollectionAccount("https://fake.invalid", 100);

        /// <summary>
        /// Difficulties the server knows, by ID. Difficulty <c>n</c> has <see cref="Hash"/>(n).
        /// </summary>
        public readonly HashSet<long> Known = new HashSet<long>(Enumerable.Range(1, 2000).Select(i => (long)i));

        public readonly Dictionary<long, Collection> Collections = new Dictionary<long, Collection>();

        public readonly List<object> Requests = new List<object>();

        /// <summary>
        /// Runs before a request is answered, to simulate things happening meanwhile.
        /// </summary>
        public Action<object>? Before;

        /// <summary>
        /// Answer collections as an empty JSON object would deserialise, as a broken server or proxy might.
        /// </summary>
        public bool AnswerEmpty;

        private long nextId = 1000;

        public class Collection
        {
            public long Id;
            public int OwnerId;
            public string Name = string.Empty;
            public bool IsPublic;
            public long Revision = 1;
            public List<long> Beatmaps = new List<long>();
        }

        public static string Hash(long id) => $"{id:x32}";

        public Collection Add(int ownerId, string name, params long[] beatmaps)
        {
            var collection = new Collection { Id = nextId++, OwnerId = ownerId, Name = name, IsPublic = true, Beatmaps = beatmaps.ToList() };
            Collections[collection.Id] = collection;
            return collection;
        }

        public Task<T> RequestAsync<T>(APIRequest<T> request, CancellationToken cancellationToken = default) where T : class
        {
            Requests.Add(request);
            Before?.Invoke(request);

            try
            {
                return Task.FromResult((T)answer(request));
            }
            catch (CollectionRemoteException e)
            {
                return Task.FromException<T>(e);
            }
        }

        private object answer(object request)
        {
            switch (request)
            {
                case GetLibraryCollectionRequest get:
                    return AnswerEmpty ? new APILibraryCollection() : describe(visible(get.CollectionId));

                case ResolveLibraryBeatmapsRequest resolve:
                    return new APILibraryResolution
                    {
                        Beatmaps = Known.Where(id => resolve.BeatmapIds.Contains(id) || resolve.Checksums.Contains(Hash(id))).Select(beatmap).ToList()
                    };

                case PublishLibraryCollectionRequest publish:
                    var created = Add(Account!.UserId, publish.Name, publish.BeatmapIds.ToArray());
                    created.IsPublic = false;
                    return describe(created);

                case ReplaceLibraryBeatmapsRequest replace:
                    var collection = visible(replace.CollectionId);

                    if (collection.OwnerId != Account!.UserId)
                        throw new CollectionRemoteException("collection not found", HttpStatusCode.NotFound);

                    if (collection.Revision != replace.ExpectedRevision)
                        throw new CollectionRemoteException("changed", HttpStatusCode.Conflict);

                    collection.Beatmaps = replace.BeatmapIds.ToList();
                    collection.Revision++;
                    return describe(collection);

                default:
                    throw new InvalidOperationException($"Unexpected request {request.GetType().Name}");
            }
        }

        private Collection visible(long id)
        {
            if (Collections.TryGetValue(id, out var collection) && (collection.IsPublic || collection.OwnerId == Account!.UserId))
                return collection;

            throw new CollectionRemoteException("collection not found", HttpStatusCode.NotFound);
        }

        private static APILibraryBeatmap beatmap(long id) => new APILibraryBeatmap { Id = id, Checksum = Hash(id), Artist = "Artist", Title = $"Song {id}", Difficulty = "Hard" };

        private APILibraryCollection describe(Collection c) => new APILibraryCollection
        {
            Id = c.Id,
            OwnerId = c.OwnerId,
            OwnerName = $"player{c.OwnerId}",
            Name = c.Name,
            IsPublic = c.IsPublic,
            Revision = c.Revision,
            Beatmaps = c.Beatmaps.Select(beatmap).ToList(),
        };
    }
}
