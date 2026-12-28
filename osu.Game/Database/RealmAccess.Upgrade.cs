// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using osu.Framework.Logging;
using Realms;
using Realms.Exceptions;

namespace osu.Game.Database
{
    // scosu: a library from an older version is never changed without a copy of it, nor at all if osu!lazer uses it too.
    public partial class RealmAccess
    {
        /// <summary>
        /// Whether scosu uses its own copy of the library, next to the one of an osu!lazer which may not be able to read an upgraded one.
        /// The files are still those of osu!lazer.
        /// </summary>
        public bool HasOwnCopy { get; private set; }

        /// <summary>
        /// Whether that copy was made during this start.
        /// </summary>
        public bool OwnCopyIsNew { get; private set; }

        /// <summary>
        /// The libraries which can be upgraded, as there's a copy of each.
        /// </summary>
        private readonly HashSet<string> upgradableFilenames = new HashSet<string>();

        /// <summary>
        /// Stay with scosu's own copy if there is one. Make it if the shared library would have to be upgraded.
        /// </summary>
        private void leaveOutdatedLibraryToLazer()
        {
            string ownFilename = $@"{Path.GetFileNameWithoutExtension(Filename)}_scosu_copy{realm_extension}";

            if (!storage.Exists(ownFilename))
            {
                if (!storage.Exists(Filename) || !needsUpgrade())
                    return;

                makeOwnCopy(ownFilename);
                OwnCopyIsNew = true;
            }

            Logger.Log($@"Using scosu's own copy of the library ({ownFilename}).", LoggingTarget.Database);
            Filename = ownFilename;
            HasOwnCopy = true;
        }

        private bool needsUpgrade()
        {
            try
            {
                using (openRealmWithRetry(getRealmInstance))
                    return false;
            }
            catch (Exception e) when (isUpgradePending(e, out _))
            {
                return true;
            }
            // From a newer version, or damaged. Both are handled when it's opened to be used.
            catch (RealmException)
            {
                return false;
            }
        }

        private void makeOwnCopy(string ownFilename)
        {
            Logger.Log($@"{Filename} is from an older version of osu!lazer, which may not be able to use it after an upgrade. Copying it to {ownFilename}.", LoggingTarget.Database);

            // Under another name until it's complete.
            string temporaryFilename = $@"{ownFilename}.tmp";

            try
            {
                storage.Delete(temporaryFilename);

                // Without models, realm leaves the version and the layout alone. Unlike copying the file, this is safe while osu!lazer is running.
                using (var library = Realm.GetInstance(new RealmConfiguration(storage.GetFullPath(Filename)) { IsDynamic = true, FallbackPipePath = getConfiguration().FallbackPipePath }))
                    library.WriteCopy(new RealmConfiguration(storage.GetFullPath(temporaryFilename)));

                // The recovery replaces the library and deletes what it came from, and osu!lazer still needs both.
                string setAsideFilename = getNewerVersionFilename(Filename);
                string ownSetAsideFilename = getNewerVersionFilename(ownFilename);

                if (storage.Exists(setAsideFilename))
                {
                    using (var source = storage.GetStream(setAsideFilename))
                    using (var destination = storage.CreateFileSafely(ownSetAsideFilename))
                        source.CopyTo(destination);

                    upgradableFilenames.Add(ownSetAsideFilename);
                }

                storage.Move(temporaryFilename, ownFilename);
                upgradableFilenames.Add(ownFilename);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or RealmException)
            {
                throw new IOException($"Could not copy the library shared with osu!lazer ({Filename}). Check that the drive has enough free space, then restart scosu. The library has been left in place.", e);
            }
        }

        private void backupBeforeUpgrade(string filename, ulong version)
        {
            string backupFilename = $@"{Path.GetFileNameWithoutExtension(filename)}_v{version}_before_update_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{realm_extension}";
            string temporaryFilename = $@"{backupFilename}.tmp";

            try
            {
                createBackup(temporaryFilename, filename);
                storage.Move(temporaryFilename, backupFilename);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                storage.Delete(temporaryFilename);
                throw new IOException($"Could not back up the library ({filename}) before updating it. Check that the drive has enough free space, then restart scosu. The library has been left in place.", e);
            }

            upgradableFilenames.Add(filename);
        }

        private static string getNewerVersionFilename(string filename) => $"{filename.Replace(realm_extension, string.Empty)}_newer_version{realm_extension}";

        private static bool isUpgradePending(Exception error, out ulong version)
        {
            // Realm wraps what is thrown during a migration.
            for (Exception? e = error; e != null; e = e.InnerException)
            {
                if (e is UpgradePendingException pending)
                {
                    version = pending.Version;
                    return true;
                }
            }

            version = 0;
            return false;
        }

        /// <summary>
        /// Stops a migration before it changes anything, as there's no copy of the library yet.
        /// </summary>
        private class UpgradePendingException : Exception
        {
            public readonly ulong Version;

            public UpgradePendingException(ulong version)
                : base($@"The library is at version {version} and has to be copied before it's upgraded.")
            {
                Version = version;
            }
        }
    }
}
