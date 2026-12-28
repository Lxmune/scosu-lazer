// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using Realms;
using Realms.Exceptions;
using Realms.Schema;

namespace osu.Game.Database
{
    // scosu: keeps the library usable by both games, whichever has the later version of it.
    public partial class RealmAccess
    {
        /// <summary>
        /// How the library shared with osu!lazer is being used.
        /// </summary>
        public RealmLibraryState LibraryState { get; private set; }

        /// <summary>
        /// The version and layout to open the library with when it is <see cref="RealmLibraryState.Newer"/>.
        /// </summary>
        private (ulong version, RealmSchema schema)? newerLibrary;

        /// <summary>
        /// Whether opening a library failed because a later version of osu!lazer has updated it.
        /// </summary>
        /// <param name="error">The error reported by realm.</param>
        /// <param name="version">The version of the library. <c>null</c> if the file itself is in a format which this version of realm can't read.</param>
        private static bool isFromNewerVersion(RealmException error, out ulong? version)
        {
            version = null;

            // Realm has no other way of telling these apart, nor of getting the version.
            var match = Regex.Match(error.Message, @"^Provided schema version \d+ is less than last set version (\d+)");

            if (match.Success)
            {
                version = ulong.Parse(match.Groups[1].Value);
                return true;
            }

            return error.Message.StartsWith(@"Database has an unsupported version", StringComparison.Ordinal);
        }

        /// <summary>
        /// Open the library which osu!lazer updated to a version scosu doesn't know, or a separate one if scosu can't use it.
        /// </summary>
        /// <remarks>
        /// The library stays at its version, with everything in it: otherwise osu!lazer sets it aside or loses data.
        /// </remarks>
        private Realm openNewerLibrary(ulong? version)
        {
            Logger.Log($@"{Filename} is from a newer version of osu!lazer ({version?.ToString() ?? "unknown file format"}, this version of scosu knows {schema_version}).", LoggingTarget.Database);

            if (version != null && tryUseNewerLibrary(version.Value, out var realm))
                return realm;

            newerLibrary = null;
            LibraryState = RealmLibraryState.Separate;
            Filename = $@"{Path.GetFileNameWithoutExtension(Filename)}_scosu{realm_extension}";

            Logger.Log($@"Using a separate library ({Filename}) until scosu is updated.", LoggingTarget.Database);
            return openCompatibleRealm(getRealmInstance, Filename);
        }

        private bool tryUseNewerLibrary(ulong version, [NotNullWhen(true)] out Realm? realm)
        {
            realm = null;

            try
            {
                var schema = readNewerLayout(out var problems);

                if (problems.Count > 0)
                {
                    Logger.Log($@"The library can't be used by this version of scosu: {string.Join(@", ", problems)}.", LoggingTarget.Database);
                    return false;
                }

                backupNewerLibrary(version);

                newerLibrary = (version, schema);
                LibraryState = RealmLibraryState.Newer;

                realm = openRealmWithRetry(getRealmInstance);
                Logger.Log(@"The library only has additions, so it can be used as it is.", LoggingTarget.Database);
                return true;
            }
            // Without access to the library, starting with a separate one would only hide the actual issue.
            catch (RealmException e) when (!isStorageAccessFailure(e))
            {
                Logger.Log($@"The library can't be used by this version of scosu: {e}", LoggingTarget.Database);
                return false;
            }
        }

        private RealmSchema readNewerLayout(out IReadOnlyList<string> problems)
        {
            var configuration = getConfiguration();
            configuration.IsDynamic = true;

            using var realm = openRealmWithRetry(() => Realm.GetInstance(configuration));
            return RealmLibraryLayout.Merge(getConfiguration().Schema, realm.Schema, out problems);
        }

        /// <summary>
        /// Keep the library as osu!lazer left it, before scosu first writes to a version it doesn't know.
        /// </summary>
        private void backupNewerLibrary(ulong version)
        {
            string backupFilename = $@"{Path.GetFileNameWithoutExtension(Filename)}_v{version}_before_scosu{realm_extension}";

            if (storage.Exists(backupFilename))
                return;

            try
            {
                copyLibrary(Filename, $@"{backupFilename}.tmp", backupFilename);
            }
            // Starting with a separate library would look as if everything was gone.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or RealmException)
            {
                throw new IOException($"Could not back up the library ({Filename}) before using it. Check that the drive has enough free space, then restart scosu. The library has been left in place.", e);
            }
        }

        private readonly string onlineOffsetsFilename;

        /// <summary>
        /// Whether the library was just upgraded from a version without online offsets.
        /// </summary>
        private bool hasNoOnlineOffsets;

        /// <summary>
        /// Before version 53, scosu kept the online offsets in a file next to the library.
        /// Without them, each offset would look like a new one, which resets the player's own offset.
        /// </summary>
        /// <remarks>
        /// osu!lazer may have upgraded the library first, which leaves all of them at zero. So this isn't part of the migration.
        /// </remarks>
        private void importOnlineOffsets(Realm realm)
        {
            string importedFilename = Path.ChangeExtension(Filename, @"online-offsets.imported");

            if (!storage.Exists(onlineOffsetsFilename))
                return;

            try
            {
                // Only again if an older scosu has been in use since.
                if (!hasNoOnlineOffsets && storage.Exists(importedFilename)
                                        && File.GetLastWriteTimeUtc(storage.GetFullPath(importedFilename)) >= File.GetLastWriteTimeUtc(storage.GetFullPath(onlineOffsetsFilename)))
                    return;

                Dictionary<Guid, short> offsets;

                using (var stream = storage.GetStream(onlineOffsetsFilename))
                using (var reader = new StreamReader(stream))
                    offsets = JsonConvert.DeserializeObject<Dictionary<Guid, short>>(reader.ReadToEnd()) ?? new Dictionary<Guid, short>();

                realm.Write(() =>
                {
                    foreach ((Guid id, short offset) in offsets)
                    {
                        if (realm.Find<BeatmapSetInfo>(id) is BeatmapSetInfo set && set.OnlineOffset == 0)
                            set.OnlineOffset = offset;
                    }
                });

                using (storage.CreateFileSafely(importedFilename))
                {
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                Logger.Log($"Could not read the online beatmap offsets: {e.Message}", LoggingTarget.Database);
            }
        }
    }
}
