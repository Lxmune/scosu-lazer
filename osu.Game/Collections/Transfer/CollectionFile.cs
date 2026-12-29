// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using osu.Game.Localisation;

namespace osu.Game.Collections.Transfer
{
    /// <summary>
    /// The collection file formats which can be written. Both can be read.
    /// </summary>
    public enum CollectionFileFormat
    {
        /// <summary>
        /// osu!stable's collection.db: names and difficulty hashes.
        /// </summary>
        Stable,

        /// <summary>
        /// Collection Manager's .osdb sharing format: hashes plus beatmap IDs and names.
        /// </summary>
        Osdb,
    }

    /// <summary>
    /// Reads and writes collection files. The .osdb layout follows Collection Manager's <c>OsdbCollectionHandler</c>.
    /// </summary>
    public static class CollectionFile
    {
        public const string EXTENSION_OSDB = @".osdb";
        public const string EXTENSION_STABLE = @".db";

        /// <summary>
        /// The version of collection.db written (osu!stable only uses it to decide on upgrades).
        /// </summary>
        private const int stable_version = 20150203;

        private const string osdb_footer = @"By Piotrekol";
        private const string osdb_write_version = @"o!dm8";

        // The numbers matter: Collection Manager compares them with "at least" checks, so the "min" variants count as newest.
        private static readonly Dictionary<string, int> osdb_versions = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { @"o!dm", 1 },
            { @"o!dm2", 2 },
            { @"o!dm3", 3 },
            { @"o!dm4", 4 },
            { @"o!dm5", 5 },
            { @"o!dm6", 6 },
            { @"o!dm7", 7 },
            { @"o!dm8", 8 },
            { @"o!dm7min", 1007 },
            { @"o!dm8min", 1008 },
        };

        /// <summary>
        /// Reads either supported format, recognised by content rather than file name.
        /// </summary>
        /// <exception cref="CollectionFileException">The file is damaged, unsupported or too large.</exception>
        public static List<TransferCollection> Read(Stream stream, CancellationToken cancellationToken = default)
        {
            byte[] data = readBounded(stream, CollectionFileLimits.MAX_FILE_BYTES, cancellationToken);

            if (data.Length == 0)
                throw new CollectionFileException(ScosuCollectionErrorStrings.FileEmpty);

            // .osdb begins with a short length-prefixed "o!dm…" string.
            bool isOsdb = data.Length > 5 && data[0] >= 4 && data[0] <= 8 && data[1] == 'o' && data[2] == '!' && data[3] == 'd' && data[4] == 'm';

            return isOsdb ? readOsdb(data, cancellationToken) : readStable(data, cancellationToken);
        }

        /// <summary>
        /// Writes <paramref name="collections"/> in <paramref name="format"/>, leaving <paramref name="output"/> open.
        /// Text longer than the reader accepts is shortened, so that a written file can always be read back.
        /// </summary>
        public static void Write(Stream output, IReadOnlyList<TransferCollection> collections, CollectionFileFormat format)
        {
            switch (format)
            {
                case CollectionFileFormat.Stable:
                    writeStable(output, collections);
                    break;

                case CollectionFileFormat.Osdb:
                    writeOsdb(output, collections);
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(format), format, null);
            }
        }

        private static bool isHashOnly(TransferBeatmap b) => b.Title.Length == 0 && b.Artist.Length == 0 && b.Difficulty.Length == 0
                                                              && b.Comment.Length == 0 && b.BeatmapSetId <= 0 && b.BeatmapId <= 0;

        private static byte[] readBounded(Stream stream, int maximum, CancellationToken cancellationToken)
        {
            var result = new MemoryStream();
            byte[] buffer = new byte[81920];
            int read;

            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (result.Length + read > maximum)
                    throw new CollectionFileException(ScosuCollectionErrorStrings.FileTooLarge(maximum / (1024 * 1024)));

                result.Write(buffer, 0, read);
            }

            return result.ToArray();
        }

        /// <summary>
        /// Adds an entry unless it identifies nothing.
        /// </summary>
        private static void addEntry(TransferCollection collection, TransferBeatmap beatmap, ref int total)
        {
            if (++total > CollectionFileLimits.MAX_TOTAL_BEATMAPS)
                throw new CollectionFileException(ScosuCollectionErrorStrings.FileTooManyMaps(CollectionFileLimits.MAX_TOTAL_BEATMAPS));

            beatmap.Md5 = NormaliseHash(beatmap.Md5);

            if (beatmap.Md5.Length == 0 && beatmap.BeatmapId <= 0)
                collection.InvalidEntries++;
            else
                collection.Beatmaps.Add(beatmap);
        }

        /// <summary>
        /// MD5 hex is lowercased to match how the game stores it; anything else is kept as is so no player data is altered.
        /// </summary>
        public static string NormaliseHash(string? hash)
        {
            if (string.IsNullOrWhiteSpace(hash) || hash.Length > CollectionFileLimits.MAX_HASH_LENGTH)
                return string.Empty;

            return IsMd5(hash) ? hash.ToLowerInvariant() : hash;
        }

        /// <summary>Whether <paramref name="hash"/> is 32 hexadecimal characters.</summary>
        public static bool IsMd5(string hash) => hash.Length == 32 && hash.All(Uri.IsHexDigit);

        /// <summary>
        /// <paramref name="text"/> cut at a character boundary so that its UTF-8 form is at most <paramref name="maximumBytes"/> long.
        /// </summary>
        private static string fit(string text, int maximumBytes)
        {
            if (Encoding.UTF8.GetByteCount(text) <= maximumBytes)
                return text;

            int bytes = 0;
            int length = 0;

            foreach (var rune in text.EnumerateRunes())
            {
                if (bytes + rune.Utf8SequenceLength > maximumBytes)
                    break;

                bytes += rune.Utf8SequenceLength;
                length += rune.Utf16SequenceLength;
            }

            return text[..length];
        }

        private static List<TransferCollection> readStable(byte[] data, CancellationToken cancellationToken)
        {
            var reader = new BoundedBinaryReader(data);

            int version = reader.ReadInt32();

            // Versions are dates (yyyymmdd), or 0 from Collection Manager for sets it didn't load from a file.
            // Anything else means this is some other file.
            if (version != 0 && (version < 20000000 || version > 30000000))
                throw new CollectionFileException(ScosuCollectionErrorStrings.FileUnknownFormat);

            int count = reader.ReadCount(CollectionFileLimits.MAX_COLLECTIONS, 5, ScosuCollectionErrorStrings.CollectionsOutOfRange, ScosuCollectionErrorStrings.CollectionsTruncated);
            var result = new List<TransferCollection>(count);
            int total = 0;

            for (int i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var collection = new TransferCollection { Name = reader.ReadStableString(CollectionFileLimits.MAX_NAME_BYTES) };
                int maps = reader.ReadCount(CollectionFileLimits.MAX_TOTAL_BEATMAPS, 1, ScosuCollectionErrorStrings.MapsOutOfRange, ScosuCollectionErrorStrings.MapsTruncated);

                for (int j = 0; j < maps; j++)
                    addEntry(collection, new TransferBeatmap { Md5 = reader.ReadStableString(CollectionFileLimits.MAX_STRING_BYTES) }, ref total);

                result.Add(collection);
            }

            if (reader.Remaining != 0)
                throw new CollectionFileException(ScosuCollectionErrorStrings.FileTrailingData);

            return result;
        }

        private static void writeStable(Stream output, IReadOnlyList<TransferCollection> collections)
        {
            using var writer = new BinaryWriter(output, Encoding.UTF8, true);

            writer.Write(stable_version);
            writer.Write(collections.Count);

            foreach (var collection in collections)
            {
                writer.Write((byte)0x0B);
                writer.Write(fit(collection.Name, CollectionFileLimits.MAX_NAME_BYTES));

                var hashes = collection.Beatmaps.Where(b => b.Md5.Length > 0).Select(b => b.Md5).ToList();
                writer.Write(hashes.Count);

                foreach (string hash in hashes)
                {
                    writer.Write((byte)0x0B);
                    writer.Write(hash);
                }
            }
        }

        private static List<TransferCollection> readOsdb(byte[] data, CancellationToken cancellationToken)
        {
            var reader = new BoundedBinaryReader(data);
            string versionString = reader.ReadString(16);

            if (!osdb_versions.TryGetValue(versionString, out int version))
                throw new CollectionFileException(ScosuCollectionErrorStrings.OsdbUnsupportedVersion(versionString));

            bool minimal = versionString.EndsWith(@"min", StringComparison.Ordinal);

            if (version >= 7)
            {
                // Newer versions gzip everything after the version string, which is then repeated inside.
                try
                {
                    using var gzip = new GZipStream(new MemoryStream(data, reader.Position, data.Length - reader.Position), CompressionMode.Decompress);
                    reader = new BoundedBinaryReader(readBounded(gzip, CollectionFileLimits.MAX_UNCOMPRESSED_BYTES, cancellationToken));
                }
                catch (InvalidDataException e)
                {
                    throw new CollectionFileException(ScosuCollectionErrorStrings.OsdbDamagedData, e);
                }

                if (reader.ReadString(16) != versionString)
                    throw new CollectionFileException(ScosuCollectionErrorStrings.OsdbInconsistentHeader);
            }

            reader.ReadDouble(); // save date
            reader.ReadString(); // last editor

            int count = reader.ReadCount(CollectionFileLimits.MAX_COLLECTIONS, 5, ScosuCollectionErrorStrings.CollectionsOutOfRange, ScosuCollectionErrorStrings.CollectionsTruncated);
            var result = new List<TransferCollection>(count);
            int total = 0;

            for (int i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var collection = new TransferCollection { Name = reader.ReadString(CollectionFileLimits.MAX_NAME_BYTES) };

                if (version >= 7)
                    collection.FileOnlineId = reader.ReadInt32();

                int maps = reader.ReadCount(CollectionFileLimits.MAX_TOTAL_BEATMAPS, 5, ScosuCollectionErrorStrings.MapsOutOfRange, ScosuCollectionErrorStrings.MapsTruncated);

                for (int j = 0; j < maps; j++)
                {
                    var beatmap = new TransferBeatmap { BeatmapId = reader.ReadInt32() };

                    if (version >= 2)
                        beatmap.BeatmapSetId = reader.ReadInt32();

                    if (!minimal)
                    {
                        beatmap.Artist = reader.ReadString();
                        beatmap.Title = reader.ReadString();
                        beatmap.Difficulty = reader.ReadString();
                    }

                    beatmap.Md5 = reader.ReadString();

                    if (version >= 4)
                        beatmap.Comment = reader.ReadString();

                    if (version >= 8 || (version >= 5 && !minimal))
                        beatmap.RulesetId = reader.ReadByte();

                    if (version >= 8 || (version >= 6 && !minimal))
                    {
                        // -1 means "not known".
                        double stars = reader.ReadDouble();
                        beatmap.Stars = double.IsFinite(stars) && stars > 0 ? stars : 0;
                    }

                    addEntry(collection, beatmap, ref total);
                }

                if (version >= 3)
                {
                    int hashes = reader.ReadCount(CollectionFileLimits.MAX_TOTAL_BEATMAPS, 1, ScosuCollectionErrorStrings.HashesOutOfRange, ScosuCollectionErrorStrings.HashesTruncated);

                    for (int j = 0; j < hashes; j++)
                        addEntry(collection, new TransferBeatmap { Md5 = reader.ReadString() }, ref total);
                }

                result.Add(collection);
            }

            if (reader.ReadString(64) != osdb_footer)
                throw new CollectionFileException(ScosuCollectionErrorStrings.OsdbInvalidFooter);

            return result;
        }

        private static void writeOsdb(Stream output, IReadOnlyList<TransferCollection> collections)
        {
            var body = new MemoryStream();

            using (var writer = new BinaryWriter(body, Encoding.UTF8, true))
            {
                writer.Write(osdb_write_version);
                writer.Write(DateTime.Now.ToOADate());
                // The "last editor" field. Deliberately not the player's name: exported files get shared.
                writer.Write(@"scosu");
                writer.Write(collections.Count);

                foreach (var collection in collections)
                {
                    writer.Write(fit(collection.Name, CollectionFileLimits.MAX_NAME_BYTES));
                    writer.Write(collection.FileOnlineId);

                    // As in the reference writer, entries with nothing but a hash go in the trailing hash list.
                    // Only the run at the end can, as readers append that list: moving any other would reorder the collection.
                    int full = collection.Beatmaps.Count;

                    while (full > 0 && isHashOnly(collection.Beatmaps[full - 1]))
                        full--;

                    writer.Write(full);

                    foreach (var b in collection.Beatmaps.Take(full))
                    {
                        writer.Write(b.BeatmapId);
                        writer.Write(b.BeatmapSetId);
                        writer.Write(fit(b.Artist, CollectionFileLimits.MAX_STRING_BYTES));
                        writer.Write(fit(b.Title, CollectionFileLimits.MAX_STRING_BYTES));
                        writer.Write(fit(b.Difficulty, CollectionFileLimits.MAX_STRING_BYTES));
                        writer.Write(b.Md5);
                        writer.Write(fit(b.Comment, CollectionFileLimits.MAX_STRING_BYTES));
                        writer.Write(b.RulesetId);
                        writer.Write(b.Stars);
                    }

                    writer.Write(collection.Beatmaps.Count - full);

                    foreach (var b in collection.Beatmaps.Skip(full))
                        writer.Write(b.Md5);
                }

                writer.Write(osdb_footer);
            }

            using (var header = new BinaryWriter(output, Encoding.UTF8, true))
                header.Write(osdb_write_version);

            using (var gzip = new GZipStream(output, CompressionLevel.Optimal, true))
                gzip.Write(body.GetBuffer(), 0, (int)body.Length);
        }
    }
}
