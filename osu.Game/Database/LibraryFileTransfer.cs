// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Humanizer;
using osu.Framework.Extensions;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Extensions;
using osu.Game.IO;
using osu.Game.Models;
using FileInfo = System.IO.FileInfo;

namespace osu.Game.Database
{
    /// <summary>
    /// Brings the stored files of a library into another one: as hard links, which take no space, or as copies where that isn't possible.
    /// </summary>
    public class LibraryFileTransfer
    {
        private readonly Storage source;
        private readonly Storage destination;
        private readonly Func<IEnumerable<string>> getAllHashes;

        /// <summary>
        /// Whether files can be linked. <c>null</c> until the first one.
        /// </summary>
        private bool? canLink;

        /// <param name="source">The folder of the library to get files from.</param>
        /// <param name="destination">The folder of the library to add files to.</param>
        /// <param name="getAllHashes">The hashes of every file which will be added. Used to check the free space before the first copy.</param>
        public LibraryFileTransfer(Storage source, Storage destination, Func<IEnumerable<string>> getAllHashes)
        {
            this.source = source.GetStorageForDirectory(@"files");
            this.destination = destination.GetStorageForDirectory(@"files");
            this.getAllHashes = getAllHashes;
        }

        /// <summary>
        /// Add a file, unless it is already there.
        /// </summary>
        /// <returns>Whether the file is available. It isn't if the other library has lost it.</returns>
        /// <exception cref="LazerImportException">There isn't enough space to copy all files.</exception>
        public bool TryAdd(string hash)
        {
            var original = getFile(source, hash);
            var file = getFile(destination, hash);

            if (!original.Exists)
                return file.Exists;

            if (file.Exists)
            {
                // A file which was only partly written can be in either library.
                if (file.Length == original.Length || isIntact(file, hash))
                    return true;

                file.Delete();
            }

            file.Directory!.Create();

            if (canLink != false && TryLink(original.FullName, file.FullName))
            {
                canLink = true;
                return true;
            }

            if (canLink == null)
            {
                canLink = false;
                checkSpace();
            }

            string temporary = $@"{file.FullName}.tmp";

            try
            {
                original.CopyTo(temporary, true);
                File.Move(temporary, file.FullName, true);
            }
            catch
            {
                File.Delete(temporary);
                throw;
            }

            return true;
        }

        private static bool isIntact(FileInfo file, string hash)
        {
            using var stream = file.OpenRead();
            return stream.ComputeSHA2Hash() == hash;
        }

        private static FileInfo getFile(Storage storage, string hash) => new FileInfo(storage.GetFullPath(new RealmFile { Hash = hash }.GetStoragePath()));

        private void checkSpace()
        {
            long available = GetAvailableSpace();
            long needed = getAllHashes().Distinct()
                                        .Where(hash => !getFile(destination, hash).Exists)
                                        .Select(hash => getFile(source, hash))
                                        .Where(file => file.Exists)
                                        .Sum(file => file.Length);

            if (needed > available)
            {
                throw new LazerImportException(
                    $@"The files have to be copied, as both libraries aren't on the same drive. This needs {needed.Bytes().Humanize(@"0.#")}, and only {available.Bytes().Humanize(@"0.#")} are free.");
            }
        }

        /// <summary>
        /// Create a hard link to a file.
        /// </summary>
        /// <returns>Whether it worked. It can't across drives.</returns>
        protected virtual bool TryLink(string original, string link) => HardLinkHelper.TryCreateHardLink(link, original);

        /// <summary>
        /// The free space for copies, in bytes.
        /// </summary>
        protected virtual long GetAvailableSpace()
        {
            string path = destination.GetFullPath(@".");

            try
            {
                return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(path)! : path).AvailableFreeSpace;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Network locations don't always tell.
                Logger.Log($@"Could not get the free space of {path}: {e.Message}", LoggingTarget.Database);
                return long.MaxValue;
            }
        }
    }
}
