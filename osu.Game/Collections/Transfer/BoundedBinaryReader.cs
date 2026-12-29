// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using osu.Framework.Localisation;
using osu.Game.Localisation;

namespace osu.Game.Collections.Transfer
{
    /// <summary>
    /// Reads the little-endian primitives of collection files from memory, checking every length before using it.
    /// </summary>
    internal class BoundedBinaryReader
    {
        private readonly byte[] data;
        private int position;

        public BoundedBinaryReader(byte[] data, int position = 0)
        {
            this.data = data;
            this.position = position;
        }

        /// <summary>How many bytes have been consumed.</summary>
        public int Position => position;

        /// <summary>How many bytes are left.</summary>
        public int Remaining => data.Length - position;

        public byte ReadByte() => take(1)[0];
        public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(take(4));
        public double ReadDouble() => BinaryPrimitives.ReadDoubleLittleEndian(take(8));

        /// <summary>
        /// Reads an element count, rejecting values which the rest of the file could not possibly hold.
        /// </summary>
        public int ReadCount(int maximum, int minimumElementBytes, Func<int, LocalisableString> outOfRange, Func<int, LocalisableString> truncated)
        {
            int count = ReadInt32();

            if (count < 0 || count > maximum)
                throw new CollectionFileException(outOfRange(count));

            if ((long)count * minimumElementBytes > Remaining)
                throw new CollectionFileException(truncated(count));

            return count;
        }

        /// <summary>
        /// A .NET <see cref="BinaryWriter"/> string: 7-bit encoded byte length followed by UTF-8.
        /// </summary>
        public string ReadString(int maximumBytes = CollectionFileLimits.MAX_STRING_BYTES)
        {
            int length = 0;

            for (int shift = 0;; shift += 7)
            {
                if (shift > 28)
                    throw new CollectionFileException(ScosuCollectionErrorStrings.FileMalformedString);

                byte b = ReadByte();

                // A fifth byte can only supply the top three bits of a positive length; anything more would be silently lost.
                if (shift == 28 && (b & 0x7F) > 0x07)
                    throw new CollectionFileException(ScosuCollectionErrorStrings.FileMalformedString);

                length |= (b & 0x7F) << shift;

                if ((b & 0x80) == 0)
                    break;
            }

            if (length < 0 || length > maximumBytes)
                throw new CollectionFileException(ScosuCollectionErrorStrings.FileStringTooLong);

            return Encoding.UTF8.GetString(take(length));
        }

        /// <summary>
        /// An osu!stable string: 0x00 for none, otherwise 0x0B followed by a <see cref="ReadString"/> string.
        /// </summary>
        public string ReadStableString(int maximumBytes)
        {
            switch (ReadByte())
            {
                case 0x00:
                    return string.Empty;

                case 0x0B:
                    return ReadString(maximumBytes);

                default:
                    throw new CollectionFileException(ScosuCollectionErrorStrings.FileInvalidDatabase);
            }
        }

        private ReadOnlySpan<byte> take(int count)
        {
            if (count > Remaining)
                throw new CollectionFileException(ScosuCollectionErrorStrings.FileEndsUnexpectedly);

            var span = new ReadOnlySpan<byte>(data, position, count);
            position += count;
            return span;
        }
    }
}
