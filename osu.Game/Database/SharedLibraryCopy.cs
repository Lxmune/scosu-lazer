// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Collections.Sync;
using osu.Game.Collections.Transfer;
using osu.Game.Models;
using osu.Game.Online.Solo;
using osu.Game.Screens.Select.SmartPicks;
using Realms;

namespace osu.Game.Database
{
    /// <summary>
    /// Gives scosu its own copy of the library it shares with osu!lazer, which keeps everything.
    /// </summary>
    public class SharedLibraryCopy
    {
        private const int batch_size = 200;

        /// <summary>
        /// The files and folders which scosu keeps next to the library. Screenshots and exports aren't needed by the game, so they stay where the player knows them to be.
        /// </summary>
        private static readonly string[] own_data =
        {
            @"game.ini",
            @"input.json",
            @"rulesets",
            ScoreSubmissionQueue.DIRECTORY,
            CollectionLinkStore.FILENAME,
            CollectionBackups.DIRECTORY,
            SmartPickLibrary.FILENAME,
        };

        private readonly RealmAccess realm;
        private readonly Storage shared;
        private readonly Storage destination;
        private readonly LibraryFileTransfer files;

        private readonly HashSet<string> copied = new HashSet<string>();

        /// <param name="realm">The library in use.</param>
        /// <param name="shared">The folder it is in.</param>
        /// <param name="destination">scosu's own folder.</param>
        public SharedLibraryCopy(RealmAccess realm, Storage shared, Storage destination)
        {
            this.realm = realm;
            this.shared = shared;
            this.destination = destination;

            files = new LibraryFileTransfer(shared, destination, getFiles);
        }

        /// <summary>
        /// Copy the files, which can take a while. The library can be used in the meantime.
        /// </summary>
        /// <param name="progress">Invoked with the progress, from 0 to 1.</param>
        /// <param name="beforeBatch">Invoked before each batch, outside of any realm operation. Can wait to pause, or throw to stop: the next attempt continues from there.</param>
        /// <exception cref="LazerImportException">There isn't enough space.</exception>
        public void CopyFiles(Action<float>? progress = null, Action? beforeBatch = null)
        {
            string[] hashes = getFiles();
            int processed = 0;

            foreach (string[] batch in hashes.Chunk(batch_size))
            {
                beforeBatch?.Invoke();

                foreach (string hash in batch)
                    addFile(hash);

                processed += batch.Length;
                progress?.Invoke((float)processed / hashes.Length);
            }
        }

        /// <summary>
        /// Copy everything else, along with what changed since <see cref="CopyFiles"/>.
        /// scosu has to restart with the new folder right after this, as later changes aren't in the copy.
        /// </summary>
        public void Finish()
        {
            string temporaryFilename = $@"{OsuGameBase.CLIENT_DATABASE_FILENAME}.tmp";
            destination.Delete(temporaryFilename);

            realm.Run(r =>
            {
                r.Refresh();
                // Unlike copying the file, this is safe while osu!lazer is running.
                r.WriteCopy(new RealmConfiguration(destination.GetFullPath(temporaryFilename, true)));
            });

            foreach (string hash in getFiles().Where(hash => !copied.Contains(hash)))
                addFile(hash);

            foreach (string path in own_data)
                copyData(path);

            saveRecord();

            if (destination.Exists(OsuGameBase.CLIENT_DATABASE_FILENAME))
                destination.Move(OsuGameBase.CLIENT_DATABASE_FILENAME, $@"client_before_unsharing_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}.realm");

            destination.Move(temporaryFilename, OsuGameBase.CLIENT_DATABASE_FILENAME);

            Logger.Log($@"Copied the library shared with osu!lazer from {shared.GetFullPath(@".")} to {destination.GetFullPath(@".")}.", LoggingTarget.Database);
        }

        private string[] getFiles() => realm.Run(r => r.All<RealmFile>().AsEnumerable().Select(f => f.Hash).ToArray());

        private void addFile(string hash)
        {
            // Nothing changes for a map which has been without some of its files already.
            if (!files.TryAdd(hash))
                Logger.Log($@"File {hash} is missing from the shared library.", LoggingTarget.Database);

            copied.Add(hash);
        }

        private void copyData(string path)
        {
            if (shared.Exists(path))
                File.Copy(shared.GetFullPath(path), destination.GetFullPath(path, true), true);
            else if (shared.ExistsDirectory(path))
            {
                foreach (string filename in shared.GetFiles(path))
                    copyData(filename);
            }
        }

        /// <summary>
        /// Everything in the copy comes from osu!lazer. Without this, what gets deleted from it would be new with the next import.
        /// </summary>
        private void saveRecord()
        {
            var record = new LazerImportRecord();
            realm.Run(r => record.Update(r, r));
            record.Save(destination);
        }
    }
}
