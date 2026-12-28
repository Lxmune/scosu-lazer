// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Extensions;
using osu.Framework.IO.Stores;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Extensions;
using osu.Game.IO;
using osu.Game.Models;
using Realms;

namespace osu.Game.Database
{
    /// <summary>
    /// Handles the storing of files to the file system (and database) backing.
    /// </summary>
    public class RealmFileStore
    {
        /// <summary>
        /// The number of files to check for usages in one go during <see cref="Cleanup"/>.
        /// </summary>
        private const int cleanup_find_batch_size = 2000;

        /// <summary>
        /// The number of files to delete in one write transaction during <see cref="Cleanup"/>.
        /// </summary>
        private const int cleanup_delete_batch_size = 50;

        private readonly RealmAccess realm;

        public readonly IResourceStore<byte[]> Store;

        public readonly Storage Storage;

        public RealmFileStore(RealmAccess realm, Storage storage)
        {
            this.realm = realm;

            Storage = storage.GetStorageForDirectory(@"files");
            Store = new StorageBackedResourceStore(Storage);
        }

        /// <summary>
        /// Add a new file to the game-wide database, copying it to permanent storage if not already present.
        /// </summary>
        /// <param name="data">The file data stream.</param>
        /// <param name="realm">The realm instance to add to. Should already be in a transaction.</param>
        /// <param name="addToRealm">Whether the <see cref="RealmFile"/> should immediately be added to the underlying realm. If <c>false</c> is provided here, the instance must be manually added.</param>
        /// <param name="preferHardLinks">Whether this import should use hard links rather than file copy operations if available.</param>
        public RealmFile Add(Stream data, Realm realm, bool addToRealm = true, bool preferHardLinks = false)
        {
            string hash = data.ComputeSHA2Hash();

            var existing = realm.Find<RealmFile>(hash);

            var file = existing ?? new RealmFile { Hash = hash };

            if (!checkFileExistsAndMatchesHash(file))
                copyToStore(file, data, preferHardLinks);

            if (addToRealm && !file.IsManaged)
                realm.Add(file);

            return file;
        }

        private void copyToStore(RealmFile file, Stream data, bool preferHardLinks)
        {
            if (data is FileStream fs && preferHardLinks)
            {
                // attempt to do a fast hard link rather than copy.
                if (HardLinkHelper.TryCreateHardLink(Storage.GetFullPath(file.GetStoragePath(), true), fs.Name))
                    return;
            }

            data.Seek(0, SeekOrigin.Begin);

            using (var output = Storage.CreateFileSafely(file.GetStoragePath()))
                data.CopyTo(output);

            data.Seek(0, SeekOrigin.Begin);
        }

        private bool checkFileExistsAndMatchesHash(RealmFile file)
        {
            string path = file.GetStoragePath();

            // we may be re-adding a file to fix missing store entries.
            if (!Storage.Exists(path))
                return false;

            // even if the file already exists, check the existing checksum for safety.
            using (var stream = Storage.GetStream(path))
                return stream.ComputeSHA2Hash() == file.Hash;
        }

        /// <summary>
        /// Delete all files which are no longer referenced by any model.
        /// </summary>
        /// <remarks>
        /// This needs to read the backlinks of every file in the database. If the database is large and not cached by the operating system,
        /// that can take minutes on a slow drive. Never run this where a user would have to wait on it.
        ///
        /// Work is split into small batches to avoid blocking other realm writes or <see cref="RealmAccess.BlockAllOperations"/> for the whole duration.
        /// </remarks>
        /// <param name="beforeBatch">Invoked before each batch, outside of any realm operation. Can be used to pause the cleanup.</param>
        public void Cleanup(Action? beforeBatch = null)
        {
            // The files are shared with osu!lazer. A newer version of it may use some in ways which can't be seen from here,
            // and a separate library or a copy doesn't know what the shared one uses.
            if (realm.LibraryState != RealmLibraryState.Current || realm.HasOwnCopy)
            {
                Logger.Log($@"Skipping realm file store cleanup ({(realm.HasOwnCopy ? @"own copy of the" : realm.LibraryState.ToString())} library)");
                return;
            }

            Logger.Log(@"Beginning realm file store cleanup");

            var unusedHashes = findUnusedFiles(beforeBatch);
            int removedFiles = 0;

            foreach (string[] batch in unusedHashes.Chunk(cleanup_delete_batch_size))
            {
                beforeBatch?.Invoke();
                removedFiles += deleteIfUnused(batch);
            }

            Logger.Log($@"Finished realm file store cleanup ({removedFiles} of {unusedHashes.Count} deleted)");
        }

        private HashSet<string> findUnusedFiles(Action? beforeBatch)
        {
            // Files added or removed between batches can shift the order, causing some to be skipped or seen twice.
            // This is fine, as usages are checked again before deletion and anything skipped will be found by the next cleanup.
            var hashes = new HashSet<string>();
            int position = 0;
            bool finished = false;

            while (!finished)
            {
                beforeBatch?.Invoke();

                realm.Run(r =>
                {
                    var files = r.All<RealmFile>().AsRealmCollection();
                    int end = Math.Min(files.Count, position + cleanup_find_batch_size);

                    for (; position < end; position++)
                    {
                        var file = files[position];

                        if (file.BacklinksCount == 0)
                            hashes.Add(file.Hash);
                    }

                    finished = position >= files.Count;
                });
            }

            return hashes;
        }

        private int deleteIfUnused(string[] hashes) => realm.Write(r =>
        {
            // Archive imports hold on to files for some time before referencing them.
            // Only attempt to take the lock, as an import holding it may be waiting on the write transaction we are in.
            if (!realm.ArchiveImportLock.TryEnterWriteLock(0))
            {
                Logger.Log(@"Skipping deletion of unused files due to an ongoing import");
                return 0;
            }

            try
            {
                int removedFiles = 0;

                foreach (string hash in hashes)
                {
                    var file = r.Find<RealmFile>(hash);

                    // May have been removed or used since it was found.
                    if (file == null || file.BacklinksCount > 0)
                        continue;

                    try
                    {
                        Storage.Delete(file.GetStoragePath());
                        r.Remove(file);
                        removedFiles++;
                    }
                    catch (Exception e)
                    {
                        Logger.Error(e, $@"Could not delete databased file {hash}");
                    }
                }

                return removedFiles;
            }
            finally
            {
                realm.ArchiveImportLock.ExitWriteLock();
            }
        });
    }
}
