// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using System.Threading;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Models;
using Realms;

namespace osu.Game.Database
{
    /// <summary>
    /// Gives scosu its own copy of the library it shares with osu!lazer, which keeps everything.
    /// </summary>
    public class SharedLibraryCopy
    {
        private const int batch_size = 200;

        private readonly RealmAccess realm;
        private readonly Storage shared;
        private readonly Storage destination;
        private readonly LibraryFileTransfer files;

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
        /// Copy everything. scosu has to be restarted with the new folder right after this, as later changes aren't in the copy.
        /// </summary>
        /// <param name="progress">Invoked with the progress, from 0 to 1.</param>
        /// <param name="beforeBatch">Invoked before each batch, outside of any realm operation. Can be used to pause.</param>
        /// <param name="cancellationToken">Stops copying. The shared library stays in use, and the next attempt continues from there.</param>
        /// <exception cref="LazerImportException">There isn't enough space.</exception>
        public void Run(Action<float>? progress = null, Action? beforeBatch = null, CancellationToken cancellationToken = default)
        {
            // This can take a while, so only the few files added in the meantime are left for after the database has been copied.
            addFiles(progress, beforeBatch, cancellationToken);

            string temporaryFilename = $@"{OsuGameBase.CLIENT_DATABASE_FILENAME}.tmp";
            destination.Delete(temporaryFilename);
            // Unlike copying the file, this is safe while osu!lazer is running.
            realm.Run(r => r.WriteCopy(new RealmConfiguration(destination.GetFullPath(temporaryFilename, true))));

            addFiles(null, null, cancellationToken);
            copySettings();
            saveRecord();

            if (destination.Exists(OsuGameBase.CLIENT_DATABASE_FILENAME))
                destination.Move(OsuGameBase.CLIENT_DATABASE_FILENAME, $@"client_before_unsharing_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}.realm");

            destination.Move(temporaryFilename, OsuGameBase.CLIENT_DATABASE_FILENAME);

            Logger.Log($@"Copied the library shared with osu!lazer from {shared.GetFullPath(@".")} to {destination.GetFullPath(@".")}.", LoggingTarget.Database);
        }

        private string[] getFiles() => realm.Run(r => r.All<RealmFile>().AsEnumerable().Select(f => f.Hash).ToArray());

        private void addFiles(Action<float>? progress, Action? beforeBatch, CancellationToken cancellationToken)
        {
            string[] hashes = getFiles();
            int processed = 0;

            foreach (string[] batch in hashes.Chunk(batch_size))
            {
                beforeBatch?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();

                foreach (string hash in batch)
                {
                    // Nothing changes for a map which has been without some of its files already.
                    if (!files.TryAdd(hash))
                        Logger.Log($@"File {hash} is missing from the shared library.", LoggingTarget.Database);
                }

                processed += batch.Length;
                progress?.Invoke((float)processed / hashes.Length);
            }
        }

        private void copySettings()
        {
            foreach (string filename in new[] { @"game.ini", @"input.json" }.Concat(shared.ExistsDirectory(@"rulesets") ? shared.GetFiles(@"rulesets") : Enumerable.Empty<string>()))
            {
                if (shared.Exists(filename))
                    File.Copy(shared.GetFullPath(filename), destination.GetFullPath(filename, true), true);
            }
        }

        /// <summary>
        /// Everything in the copy comes from osu!lazer. Without this, what gets deleted from it would be new with the next import.
        /// </summary>
        private void saveRecord()
        {
            if (LazerLibrary.FromFolder(shared.GetFullPath(@".")) is not LazerLibrary library)
                return;

            try
            {
                using var source = library.Open();

                var record = new LazerImportRecord();
                realm.Run(r => record.Update(source, r));
                record.Save(destination);
            }
            catch (LazerImportException e)
            {
                Logger.Log($@"Could not make a record of what is in osu!lazer's library: {e.Message}", LoggingTarget.Database);
            }
        }
    }
}
