// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Logging;
using osu.Game.Utils;
using Realms;
using Realms.Exceptions;

namespace osu.Game.Database
{
    // scosu: a library from an older version is never changed without a copy of it, nor at all if an osu!lazer which needs it that way uses it too.
    public partial class RealmAccess
    {
        /// <summary>
        /// The first osu!lazer known to use <see cref="schema_version"/>.
        /// </summary>
        private static readonly Version first_lazer_version = new Version(2026, 1204, 0);

        /// <summary>
        /// Whether osu!lazer uses the same folder.
        /// </summary>
        public bool IsSharedWithLazer { get; }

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
        /// Stay with scosu's own copy if there is one, even if osu!lazer is gone: what was done since is only in there.
        /// Make it if the shared library would have to be upgraded, unless osu!lazer can use it afterwards.
        /// </summary>
        private void leaveOutdatedLibraryToLazer(bool sharedWithLazer)
        {
            string ownFilename = $@"{Path.GetFileNameWithoutExtension(Filename)}_scosu_copy{realm_extension}";

            if (!storage.Exists(ownFilename))
            {
                if (!sharedWithLazer || !storage.Exists(Filename) || needsUpgrade(Filename) != true)
                    return;

                var lazerVersion = LazerLibrary.GetLastUsedVersion(storage.GetFullPath(@"."));
                Logger.Log($@"{Filename} is from an older version, and the last osu!lazer to use it was {lazerVersion?.ToString() ?? "unknown"}.", LoggingTarget.Database);

                if (lazerVersion >= first_lazer_version)
                    return;

                makeOwnCopy(ownFilename);
            }

            Logger.Log($@"Using scosu's own copy of the library ({ownFilename}).", LoggingTarget.Database);
            Filename = ownFilename;
            HasOwnCopy = true;
        }

        /// <returns><c>null</c> if the library can't be used: it's from a newer version, or damaged.</returns>
        private bool? needsUpgrade(string filename)
        {
            try
            {
                using (openRealmWithRetry(() => Realm.GetInstance(getConfiguration(filename))))
                    return false;
            }
            catch (Exception e) when (isUpgradePending(e, out _))
            {
                return true;
            }
            catch (RealmException e)
            {
                Logger.Log($@"{filename} can't be used: {e.Message}", LoggingTarget.Database);
                return null;
            }
        }

        private void makeOwnCopy(string ownFilename)
        {
            string temporaryFilename = $@"{ownFilename}.tmp";

            try
            {
                FileStream? making = null;

                // When starting twice at once, the second waits for the copy of the first.
                FileUtils.AttemptOperation(() => making = new FileStream(storage.GetFullPath($@"{ownFilename}.making"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose), attempts: 40);

                using (making)
                {
                    if (storage.Exists(ownFilename))
                        return;

                    string source = Filename;
                    string setAsideFilename = $"{Filename.Replace(realm_extension, string.Empty)}_newer_version{realm_extension}";

                    // An outdated osu!lazer sets the actual library aside and starts an empty one, which may have a few things in it by now.
                    // Both stay as they are, as osu!lazer takes its own back when it's updated.
                    if (storage.Exists(setAsideFilename) && needsUpgrade(setAsideFilename) != null && countItems(setAsideFilename) > countItems(Filename))
                        source = setAsideFilename;

                    Logger.Log($@"An older osu!lazer may not be able to use {Filename} after an upgrade. Copying {source} to {ownFilename}.", LoggingTarget.Database);
                    copyLibrary(source, temporaryFilename, ownFilename);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or RealmException)
            {
                throw new IOException($"Could not copy the library shared with osu!lazer ({Filename}). Check that the drive has enough free space, then restart scosu. The library has been left in place.", e);
            }

            // osu!lazer's is the backup.
            upgradableFilenames.Add(ownFilename);
            OwnCopyIsNew = true;
        }

        private int countItems(string filename)
        {
            using var library = openWithoutModels(filename);
            return new[] { @"BeatmapSet", @"Score", @"Skin", @"BeatmapCollection" }.Sum(table => library.DynamicApi.All(table).Count());
        }

        private void backupBeforeUpgrade(string filename, ulong version)
        {
            string name = Path.GetFileNameWithoutExtension(filename);

            try
            {
                copyLibrary(filename, $@"{name}_before_update{realm_extension}.tmp", $@"{name}_v{version}_before_update_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{realm_extension}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or RealmException)
            {
                throw new IOException($"Could not back up the library ({filename}) before updating it. Check that the drive has enough free space, then restart scosu. The library has been left in place.", e);
            }

            upgradableFilenames.Add(filename);
        }

        /// <summary>
        /// Copy a library as it is. Unlike copying the file, this is safe while osu!lazer is using it.
        /// </summary>
        /// <param name="filename">The library.</param>
        /// <param name="temporaryFilename">The name of the copy until it's complete. One left from an earlier attempt is replaced.</param>
        /// <param name="copyFilename">The name of the copy.</param>
        private void copyLibrary(string filename, string temporaryFilename, string copyFilename)
        {
            string temporaryPath = storage.GetFullPath(temporaryFilename);

            try
            {
                using (var library = openWithoutModels(filename))
                    WriteCopy(library, temporaryPath);

                // The file may take a moment to be released.
                FileUtils.AttemptOperation(() => storage.Move(temporaryFilename, copyFilename));
            }
            catch
            {
                deleteUnfinishedCopy(temporaryPath);
                throw;
            }
        }

        /// <summary>
        /// Without models, realm leaves the version and the layout of a library alone.
        /// </summary>
        private Realm openWithoutModels(string filename) => Realm.GetInstance(new RealmConfiguration(storage.GetFullPath(filename)) { IsDynamic = true, FallbackPipePath = fallbackPipePath });

        /// <summary>
        /// Write a copy which can be opened from then on, whatever happens.
        /// </summary>
        internal static void WriteCopy(Realm library, string path)
        {
            deleteUnfinishedCopy(path);
            library.WriteCopy(new RealmConfiguration(path));

            // Realm changes the form of a copy when it's first opened. If that gets interrupted, the file is unusable for good.
            // So this has to happen before the copy gets its final name.
            using (Realm.GetInstance(new RealmConfiguration(path) { IsDynamic = true, FallbackPipePath = fallbackPipePath }))
            {
            }

            deleteRealmFiles(path);
        }

        private static void deleteUnfinishedCopy(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Logger.Log($@"Could not delete {path}: {e.Message}", LoggingTarget.Database);
            }

            deleteRealmFiles(path);
        }

        /// <summary>
        /// Delete what realm keeps next to an open library.
        /// </summary>
        private static void deleteRealmFiles(string path)
        {
            try
            {
                File.Delete($@"{path}.lock");
                File.Delete($@"{path}.note");

                if (Directory.Exists($@"{path}.management"))
                    Directory.Delete($@"{path}.management", true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // They do no harm.
            }
        }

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
