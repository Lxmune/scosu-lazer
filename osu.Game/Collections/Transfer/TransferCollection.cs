// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Collections.Transfer
{
    /// <summary>
    /// A collection as read from, or written to, a collection file. Difficulties keep their order.
    /// </summary>
    public class TransferCollection
    {
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// The online collection ID stored by .osdb files (-1 for none). Informational only; never used to link or overwrite anything.
        /// </summary>
        public int FileOnlineId { get; set; } = -1;

        public List<TransferBeatmap> Beatmaps { get; } = new List<TransferBeatmap>();

        /// <summary>
        /// Entries of the file which identify no difficulty at all (no usable hash and no beatmap ID) and were left out.
        /// </summary>
        public int InvalidEntries { get; set; }

        public TransferCollection()
        {
        }

        public TransferCollection(string name, IEnumerable<string>? hashes = null)
        {
            Name = name;

            foreach (string hash in hashes ?? Array.Empty<string>())
                Beatmaps.Add(new TransferBeatmap { Md5 = hash });
        }
    }

    /// <summary>One difficulty of a <see cref="TransferCollection"/>.</summary>
    public class TransferBeatmap
    {
        /// <summary>
        /// The difficulty's MD5 hash; empty when the file only gives a beatmap ID.
        /// </summary>
        public string Md5 { get; set; } = string.Empty;

        public int BeatmapId { get; set; }
        public int BeatmapSetId { get; set; }
        public string Artist { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Difficulty { get; set; } = string.Empty;
        public byte RulesetId { get; set; }
        public double Stars { get; set; }
        public string Comment { get; set; } = string.Empty;

        /// <summary>
        /// A human readable name, falling back to whatever identifies the difficulty.
        /// </summary>
        public LocalisableString DisplayName
        {
            get
            {
                if (Title.Length > 0)
                    return $"{(Artist.Length > 0 ? $"{Artist} - " : string.Empty)}{Title}{(Difficulty.Length > 0 ? $" [{Difficulty}]" : string.Empty)}";

                return BeatmapId > 0 ? ScosuCollectionPicksStrings.BeatmapId(BeatmapId) : ScosuCollectionLibraryStrings.UnknownMap(Md5[..Math.Min(8, Md5.Length)]);
            }
        }
    }

    /// <summary>
    /// A collection file that is damaged, unsupported, or larger than what is safe to load.
    /// </summary>
    public class CollectionFileException : IOException, IHasLocalisableMessage
    {
        public LocalisableString LocalisableMessage { get; }

        public CollectionFileException(LocalisableString message, Exception? inner = null)
            : base(message.ToEnglish(), inner)
        {
            LocalisableMessage = message;
        }
    }

    /// <summary>
    /// Bounds applied to every collection file, so a damaged or hostile one can't exhaust memory.
    /// </summary>
    public static class CollectionFileLimits
    {
        public const int MAX_FILE_BYTES = 64 * 1024 * 1024;
        public const int MAX_UNCOMPRESSED_BYTES = 128 * 1024 * 1024;
        public const int MAX_COLLECTIONS = 20_000;
        public const int MAX_TOTAL_BEATMAPS = 1_000_000;
        public const int MAX_STRING_BYTES = 64 * 1024;
        public const int MAX_NAME_BYTES = 4 * 1024;
        public const int MAX_HASH_LENGTH = 128;
    }
}
