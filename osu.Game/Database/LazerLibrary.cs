// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using osu.Framework;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.IO;
using Realms;
using Realms.Schema;

namespace osu.Game.Database
{
    /// <summary>
    /// The data folder of osu!lazer, to import from. Nothing in it is ever changed.
    /// </summary>
    public class LazerLibrary
    {
        private const string database_filename = @"client.realm";

        /// <summary>
        /// The file format of the version of realm in use. Opening a library in an older one would upgrade it, which osu!lazer may not be able to read afterwards.
        /// </summary>
        private const byte file_format = 24;

        /// <summary>
        /// The full path of the folder, which has the database and the files.
        /// </summary>
        public string Path { get; }

        public string DatabasePath => System.IO.Path.Combine(Path, database_filename);

        private LazerLibrary(string path)
        {
            Path = path;
        }

        /// <summary>
        /// Find osu!lazer's library, in the folder chosen by the player or else where osu!lazer keeps it.
        /// </summary>
        public static LazerLibrary? Find(GameHost host, OsuConfigManager config)
        {
            if (!RuntimeInfo.IsDesktop)
                return null;

            return fromChosenFolder(config) ?? Locate(getDataPaths(host));
        }

        private static LazerLibrary? fromChosenFolder(OsuConfigManager config) => config.Get<string>(OsuSetting.LazerImportPath) is { Length: > 0 } chosen ? FromFolder(chosen) : null;

        private static IEnumerable<string> getDataPaths(GameHost host) => RuntimeInfo.OS == RuntimeInfo.Platform.Linux
            // osu!lazer from Flathub.
            ? host.UserStoragePaths.Append(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @".var/app/sh.ppy.osu/data"))
            : host.UserStoragePaths;

        /// <summary>
        /// Whether osu!lazer uses the folder scosu has its data in.
        /// </summary>
        public static bool IsSharedWith(Storage storage, GameHost host, OsuConfigManager config)
        {
            if (!RuntimeInfo.IsDesktop)
                return false;

            string folder = storage.GetFullPath(@".");

            if (getDataPaths(host).Select(path => fromDataFolder(System.IO.Path.Combine(path, @"osu"))).Append(fromChosenFolder(config)).Any(library => library?.IsSameAs(folder) == true))
                return true;

            // osu!lazer may be somewhere else entirely, or have been told to use another folder since.
            return storage is OsuStorage osuStorage && !IsSameFolder(osuStorage.DefaultStoragePath, folder) && IsUsedByLazer(folder);
        }

        /// <summary>
        /// Whether there are traces of osu!lazer in a folder with a library, rather than only of scosu.
        /// </summary>
        public static bool IsUsedByLazer(string path) =>
            // Its folder is always named like this, unless it was moved.
            string.Equals(System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path))), @"osu", StringComparison.OrdinalIgnoreCase)
            || hasLazerSettings(path)
            || GetLastUsedVersion(path) != null;

        /// <summary>
        /// The version of osu!lazer which last used a folder, from the logs it keeps there for some days.
        /// </summary>
        public static Version? GetLastUsedVersion(string path)
        {
            string logs = System.IO.Path.Combine(path, @"logs");

            try
            {
                if (!Directory.Exists(logs))
                    return null;

                return Directory.EnumerateFiles(logs, @"*.runtime.log")
                                .Select(log => (time: File.GetLastWriteTimeUtc(log), version: getVersion(log)))
                                .Where(log => log.version != null)
                                .OrderByDescending(log => log.time)
                                .FirstOrDefault().version;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Logger.Log($@"Could not read the logs in {logs}: {e.Message}", LoggingTarget.Database);
                return null;
            }

            // Such as "Running osu 2026.1215.0.0 on .NET 10.0.12". scosu's start with its own name.
            static Version? getVersion(string log)
            {
                using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);

                for (int i = 0; i < 10 && reader.ReadLine() is string line; i++)
                {
                    if (line.StartsWith(@"Running osu ", StringComparison.Ordinal))
                        return Version.TryParse(line.Split(' ')[2], out var version) ? version : null;
                }

                return null;
            }
        }

        /// <summary>
        /// Whether the settings in a folder were saved by osu!lazer, which doesn't keep those of scosu.
        /// </summary>
        private static bool hasLazerSettings(string path)
        {
            string config = System.IO.Path.Combine(path, @"game.ini");

            try
            {
                return File.Exists(config) && !File.ReadLines(config).Any(line => line.Split('=')[0].Contains(@"Scosu", StringComparison.Ordinal));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Logger.Log($@"Could not read the settings in {path}: {e.Message}", LoggingTarget.Database);
                return false;
            }
        }

        /// <summary>
        /// Find the library where osu!lazer keeps it, or where it was moved to from osu!lazer's settings.
        /// </summary>
        /// <param name="userStoragePaths">The folders where games keep their data, best first.</param>
        public static LazerLibrary? Locate(IEnumerable<string> userStoragePaths) =>
            userStoragePaths.Select(path => fromDataFolder(System.IO.Path.Combine(path, @"osu"))).FirstOrDefault(library => library != null);

        /// <summary>
        /// Get the library in a folder picked by the user, which may also be one of the folders inside of it.
        /// </summary>
        public static LazerLibrary? FromFolder(string path) =>
            fromDataFolder(path) ?? (System.IO.Path.GetDirectoryName(System.IO.Path.TrimEndingDirectorySeparator(path)) is { Length: > 0 } parent ? fromDataFolder(parent) : null);

        private static LazerLibrary? fromDataFolder(string path)
        {
            try
            {
                if (getMovedPath(path) is { Length: > 0 } moved && File.Exists(System.IO.Path.Combine(moved, database_filename)))
                    return new LazerLibrary(moved);

                return File.Exists(System.IO.Path.Combine(path, database_filename)) ? new LazerLibrary(path) : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Logger.Log($@"Could not look for osu!lazer's library in {path}: {e.Message}", LoggingTarget.Database);
                return null;
            }
        }

        private static string? getMovedPath(string path)
        {
            string config = System.IO.Path.Combine(path, @"storage.ini");

            if (!File.Exists(config))
                return null;

            return File.ReadLines(config)
                       .Select(line => line.Split('=', 2, StringSplitOptions.TrimEntries))
                       .FirstOrDefault(pair => pair.Length == 2 && pair[0] == @"FullPath")?[1];
        }

        /// <summary>
        /// Whether this is the library in a certain folder. This is the case for scosu's own when it is shared with osu!lazer.
        /// </summary>
        public bool IsSameAs(string path) => IsSameFolder(Path, path);

        public static bool IsSameFolder(string first, string second) => string.Equals(resolve(first), resolve(second), RuntimeInfo.OS == RuntimeInfo.Platform.Linux ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

        private static string resolve(string path)
        {
            path = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path));

            try
            {
                string resolved = System.IO.Path.GetPathRoot(path) ?? string.Empty;

                // Any folder on the way there can be a link.
                foreach (string part in System.IO.Path.GetRelativePath(resolved, path).Split(System.IO.Path.DirectorySeparatorChar))
                {
                    resolved = System.IO.Path.Combine(resolved, part);
                    resolved = Directory.ResolveLinkTarget(resolved, true)?.FullName ?? resolved;
                }

                return System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(resolved));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return path;
            }
        }

        /// <summary>
        /// Open the library as it is, whichever version of osu!lazer it is from. osu!lazer may be running.
        /// </summary>
        /// <exception cref="LazerImportException">The library can't be used. The message is for the user.</exception>
        public Realm Open()
        {
            try
            {
                checkFileFormat();

                // Without models, realm takes the version and the layout from the file and leaves both alone.
                // Opening it as read-only instead isn't safe with osu!lazer running.
                var realm = Realm.GetInstance(new RealmConfiguration(DatabasePath) { IsDynamic = true });

                try
                {
                    checkLayout(realm.Schema);
                    return realm;
                }
                catch
                {
                    realm.Dispose();
                    throw;
                }
            }
            catch (Exception e) when (e is not LazerImportException)
            {
                throw new LazerImportException(@"osu!lazer's library could not be opened. Close osu!lazer, then try again.", e);
            }
        }

        private void checkFileFormat()
        {
            // Two addresses, the name of the format, the file format for each address, and which of the two is in use.
            byte[] header = new byte[24];

            using (var stream = new FileStream(DatabasePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.ReadAtLeast(header, header.Length, false) < header.Length || Encoding.ASCII.GetString(header, 16, 4) != @"T-DB")
                    throw new LazerImportException(@"osu!lazer's library is damaged. Start osu!lazer to have it repaired, then try again.");
            }

            byte format = header[20 + (header[23] & 1)];

            if (format < file_format)
                throw new LazerImportException(@"osu!lazer's library is from an old version. Update osu!lazer and start it once, then try again.");

            if (format > file_format)
                throw new LazerImportException(@"osu!lazer's library is from a newer version. It can be imported once scosu has been updated.");
        }

        private static void checkLayout(RealmSchema stored)
        {
            var problems = new List<string>();

            foreach (var table in new RealmConfiguration().Schema)
            {
                if (!stored.TryFindObjectSchema(table.Name, out var storedTable) || storedTable.BaseType != table.BaseType)
                {
                    problems.Add(table.Name);
                    continue;
                }

                foreach (var property in table)
                {
                    // Links from the other side only exist in the models.
                    if (property.LinkOriginPropertyName != null)
                        continue;

                    if (storedTable.TryFindProperty(property.Name, out var storedProperty))
                    {
                        if (!RealmLibraryLayout.IsSameField(property, storedProperty))
                            problems.Add($@"{table.Name}.{property.Name}");
                    }
                    // Not in every version yet, and fine to be without.
                    else if (!property.Type.HasFlag(PropertyType.Array) && $@"{table.Name}.{property.Name}" != @"BeatmapSet.OnlineOffset")
                        problems.Add($@"{table.Name}.{property.Name}");
                }
            }

            if (problems.Count == 0)
                return;

            Logger.Log($@"osu!lazer's library can't be imported because of {string.Join(@", ", problems)}.", LoggingTarget.Database);
            throw new LazerImportException(@"osu!lazer's library is from a version which scosu can't import. Update both games, then try again.");
        }
    }
}
