// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;

namespace osu.Game.Collections.Sync
{
    /// <summary>
    /// The signed-in player on one server. Links belong to exactly one of these.
    /// </summary>
    public record CollectionAccount(string Server, int UserId);

    /// <summary>
    /// Ties a local collection to an online one.
    /// </summary>
    public class CollectionLink
    {
        public string Server { get; set; } = string.Empty;
        public int UserId { get; set; }
        public Guid LocalId { get; set; }
        public long OnlineId { get; set; }
        public long OwnerId { get; set; }
        public string OwnerName { get; set; } = string.Empty;
        public string OnlineName { get; set; } = string.Empty;

        /// <summary>The online revision last seen.</summary>
        public long Revision { get; set; }

        /// <summary>What both sides last agreed on.</summary>
        public List<SyncEntry> Base { get; set; } = new List<SyncEntry>();

        /// <summary>Whether maps added online are appended locally without asking.</summary>
        public bool AutoUpdate { get; set; }

        public DateTimeOffset? LastSynced { get; set; }
        public DateTimeOffset? LastChecked { get; set; }

        /// <summary>The online collection was deleted or made private. The local copy is kept.</summary>
        public bool Unavailable { get; set; }

        [JsonIgnore]
        public bool IsOwned => OwnerId == UserId;

        public bool BelongsTo(CollectionAccount account) => Server == account.Server && UserId == account.UserId;

        public CollectionLink Clone() => JsonConvert.DeserializeObject<CollectionLink>(JsonConvert.SerializeObject(this))!;
    }

    /// <summary>
    /// Persists <see cref="CollectionLink"/>s in a small JSON file beside the database. Holds no credentials.
    /// </summary>
    public class CollectionLinkStore
    {
        public const string FILENAME = @"collection-sync.json";

        private const int format_version = 1;

        // Shared by every instance: all of them read and write the same file.
        private static readonly object file_lock = new object();

        private readonly Storage storage;

        public CollectionLinkStore(Storage storage)
        {
            this.storage = storage;
        }

        private class Document
        {
            public int Version { get; set; } = format_version;
            public List<CollectionLink> Links { get; set; } = new List<CollectionLink>();
        }

        /// <summary>
        /// The account's links. Empty if the file can't be read at the moment, or was saved by a newer version of the game.
        /// </summary>
        public IReadOnlyList<CollectionLink> ForAccount(CollectionAccount account)
        {
            lock (file_lock)
            {
                try
                {
                    var document = read();

                    return document.Version > format_version
                        ? Array.Empty<CollectionLink>()
                        : document.Links.Where(l => l.BelongsTo(account)).ToList();
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Listing happens while drawing the library; a file held by another program must not end the game.
                    Logger.Log($"Collection links could not be read: {e.Message}");
                    return Array.Empty<CollectionLink>();
                }
            }
        }

        /// <summary>
        /// Throws if links can't be saved, so that nothing is uploaded which could not then be remembered.
        /// </summary>
        /// <exception cref="InvalidOperationException">The file was saved by a newer version of the game.</exception>
        public void EnsureWritable()
        {
            lock (file_lock)
                requireCurrentVersion(read());
        }

        private static void requireCurrentVersion(Document document)
        {
            if (document.Version > format_version)
                throw new InvalidOperationException("Collection links were saved by a newer version of the game.");
        }

        /// <summary>The account's link for a local collection, if any.</summary>

        public CollectionLink? Get(CollectionAccount account, Guid localId) => ForAccount(account).FirstOrDefault(l => l.LocalId == localId);

        /// <summary>
        /// Adds or replaces the account's link for <see cref="CollectionLink.LocalId"/>.
        /// </summary>
        public void Save(CollectionLink link) => modify(document =>
        {
            document.Links.RemoveAll(l => l.Server == link.Server && l.UserId == link.UserId && l.LocalId == link.LocalId);
            document.Links.Add(link);
        });

        /// <summary>
        /// Changes an existing link in one step; does nothing if there is none.
        /// </summary>
        public void Update(CollectionAccount account, Guid localId, Action<CollectionLink> change) => modify(document =>
        {
            var link = document.Links.FirstOrDefault(l => l.BelongsTo(account) && l.LocalId == localId);

            if (link != null)
                change(link);
        });

        public void Remove(CollectionAccount account, Guid localId) => modify(document => document.Links.RemoveAll(l => l.BelongsTo(account) && l.LocalId == localId));

        private void modify(Action<Document> change)
        {
            lock (file_lock)
            {
                var document = read();
                requireCurrentVersion(document);
                change(document);

                using (var stream = storage.CreateFileSafely(FILENAME))
                using (var writer = new StreamWriter(stream))
                    writer.Write(JsonConvert.SerializeObject(document));
            }
        }

        private Document read()
        {
            if (!storage.Exists(FILENAME))
                return new Document();

            try
            {
                using var stream = storage.GetStream(FILENAME);
                using var reader = new StreamReader(stream);

                var document = JsonConvert.DeserializeObject<Document>(reader.ReadToEnd()) ?? new Document();
                document.Links = sanitise(document.Links);
                return document;
            }
            catch (JsonException e)
            {
                // Keep the damaged file for recovery; the collections themselves live in the database and are unaffected.
                Logger.Error(e, "Collection links could not be read; starting afresh.");
                string backup = $"{FILENAME}.damaged";
                storage.Delete(backup);
                File.Move(storage.GetFullPath(FILENAME), storage.GetFullPath(backup));
                return new Document();
            }
        }

        /// <summary>
        /// Valid JSON may still hold nulls (a hand edit, or another tool); none of the sync code expects them.
        /// </summary>
        private static List<CollectionLink> sanitise(List<CollectionLink>? links)
        {
            var result = links?.Where(l => l != null).ToList() ?? new List<CollectionLink>();

            foreach (var link in result)
            {
                link.Server ??= string.Empty;
                link.OwnerName ??= string.Empty;
                link.OnlineName ??= string.Empty;
                link.Base = link.Base?.Where(e => e != null).Select(e => e with { Md5 = e.Md5 ?? string.Empty, Label = e.Label ?? string.Empty }).ToList()
                            ?? new List<SyncEntry>();
            }

            return result;
        }
    }
}
