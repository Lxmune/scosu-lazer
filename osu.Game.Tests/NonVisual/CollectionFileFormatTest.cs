// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NUnit.Framework;
using osu.Game.Collections.Transfer;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class CollectionFileFormatTest
    {
        private const string md5_a = "0123456789abcdef0123456789abcdef";
        private const string md5_b = "fedcba9876543210fedcba9876543210";

        private static List<TransferCollection> sample()
        {
            var first = new TransferCollection { Name = "ストリーム practice ✨", FileOnlineId = 12 };
            first.Beatmaps.Add(new TransferBeatmap
            {
                Md5 = md5_b, BeatmapId = 200, BeatmapSetId = 20, Artist = "Artist", Title = "Title", Difficulty = "Insane", RulesetId = 3, Stars = 5.25, Comment = "hard part at 1:20"
            });
            first.Beatmaps.Add(new TransferBeatmap { Md5 = md5_a });

            return new List<TransferCollection> { first, new TransferCollection("empty") };
        }

        private static byte[] write(CollectionFileFormat format, IReadOnlyList<TransferCollection>? collections = null)
        {
            var stream = new MemoryStream();
            CollectionFile.Write(stream, collections ?? sample(), format);
            return stream.ToArray();
        }

        private static List<TransferCollection> read(byte[] data) => CollectionFile.Read(new MemoryStream(data));

        [Test]
        public void TestStableRoundtripKeepsNamesAndOrder()
        {
            var result = read(write(CollectionFileFormat.Stable));

            Assert.That(result.Select(c => c.Name), Is.EqualTo(new[] { "ストリーム practice ✨", "empty" }));
            Assert.That(result[0].Beatmaps.Select(b => b.Md5), Is.EqualTo(new[] { md5_b, md5_a }));
            Assert.That(result[1].Beatmaps, Is.Empty);
        }

        [Test]
        public void TestOsdbRoundtripKeepsDetails()
        {
            var result = read(write(CollectionFileFormat.Osdb));

            Assert.That(result.Select(c => c.Name), Is.EqualTo(new[] { "ストリーム practice ✨", "empty" }));
            Assert.That(result[0].FileOnlineId, Is.EqualTo(12));
            Assert.That(result[0].Beatmaps.Select(b => b.Md5), Is.EqualTo(new[] { md5_b, md5_a }));

            var map = result[0].Beatmaps[0];
            Assert.That((map.BeatmapId, map.BeatmapSetId, map.Artist, map.Title, map.Difficulty, map.RulesetId, map.Stars, map.Comment),
                Is.EqualTo((200, 20, "Artist", "Title", "Insane", (byte)3, 5.25, "hard part at 1:20")));
        }

        [Test]
        public void TestReadsGenuineStableDatabase()
        {
            // The fixture used by the game's own collection.db import tests.
            using var stream = TestResources.OpenResource("Collections/collections.db");
            var result = CollectionFile.Read(stream);

            Assert.That(result.Select(c => (c.Name, c.Beatmaps.Count)), Is.EqualTo(new[] { ("First", 1), ("Second", 12) }));
        }

        [TestCase("reference-v8.osdb", true)]
        [TestCase("reference-v8min.osdb", false)]
        [TestCase("reference-stable.db", false)]
        public void TestReadsFilesWrittenByCollectionManager(string file, bool hasNames)
        {
            // Written by Collection Manager's own OsdbCollectionHandler / OsuCollectionHandler from made-up data.
            using var stream = TestResources.OpenResource($"Collections/{file}");
            var result = CollectionFile.Read(stream);

            Assert.That(result.Select(c => c.Name), Is.EqualTo(new[] { "Reference ☆ streams", "empty" }));
            Assert.That(result[0].Beatmaps.Select(b => b.Md5), Is.EqualTo(new[] { md5_a, md5_b, "00000000000000000000000000000abc" }));

            var first = result[0].Beatmaps[0];

            if (file.EndsWith(".osdb", StringComparison.Ordinal))
                Assert.That((first.BeatmapId, first.BeatmapSetId, first.RulesetId, first.Stars, result[0].FileOnlineId), Is.EqualTo((101, 11, (byte)3, 4.5, 42)));

            Assert.That(first.Title, Is.EqualTo(hasNames ? "Synthetic Title" : string.Empty));
        }

        [TestCase("o!dm", false)]
        [TestCase("o!dm2", false)]
        [TestCase("o!dm3", false)]
        [TestCase("o!dm4", false)]
        [TestCase("o!dm5", false)]
        [TestCase("o!dm6", false)]
        [TestCase("o!dm7", true)]
        [TestCase("o!dm8", true)]
        [TestCase("o!dm7min", true)]
        [TestCase("o!dm8min", true)]
        public void TestReadsEveryOsdbVersion(string version, bool compressed)
        {
            // Hand-built to the layout Collection Manager's reader expects for each version.
            int number = version switch { "o!dm" => 1, "o!dm7min" => 1007, "o!dm8min" => 1008, _ => version[4] - '0' };
            bool minimal = version.EndsWith("min", StringComparison.Ordinal);

            var body = new MemoryStream();

            using (var w = new BinaryWriter(body, Encoding.UTF8, true))
            {
                if (compressed)
                    w.Write(version);

                w.Write(45000.5);
                w.Write("someone");
                w.Write(1);
                w.Write("old");
                if (number >= 7) w.Write(-1);
                w.Write(1);
                w.Write(77);
                if (number >= 2) w.Write(7);

                if (!minimal)
                {
                    w.Write("a");
                    w.Write("t");
                    w.Write("d");
                }

                w.Write(md5_a);
                if (number >= 4) w.Write("");
                if (number >= 8 || (number >= 5 && !minimal)) w.Write((byte)1);
                if (number >= 8 || (number >= 6 && !minimal)) w.Write(2.5);

                if (number >= 3)
                {
                    w.Write(1);
                    w.Write(md5_b);
                }

                w.Write("By Piotrekol");
            }

            var file = new MemoryStream();

            using (var w = new BinaryWriter(file, Encoding.UTF8, true))
                w.Write(version);

            if (compressed)
            {
                using var gzip = new GZipStream(file, CompressionLevel.Fastest, true);
                gzip.Write(body.ToArray());
            }
            else
                file.Write(body.ToArray());

            var result = read(file.ToArray()).Single();

            Assert.That(result.Name, Is.EqualTo("old"));
            Assert.That(result.Beatmaps.Select(b => b.Md5), Is.EqualTo(number >= 3 ? new[] { md5_a, md5_b } : new[] { md5_a }));
            Assert.That(result.Beatmaps[0].BeatmapId, Is.EqualTo(77));
        }

        [TestCase(CollectionFileFormat.Stable)]
        [TestCase(CollectionFileFormat.Osdb)]
        public void TestEveryTruncationIsRejectedOrComplete(CollectionFileFormat format)
        {
            byte[] data = write(format);
            string expected = describe(read(data));

            for (int length = 0; length < data.Length; length++)
            {
                try
                {
                    var result = read(data.AsSpan(0, length).ToArray());

                    // Only a gzip trailer can be lost without losing anything; nothing may ever be silently partial.
                    Assert.That(describe(result), Is.EqualTo(expected), $"truncated to {length} of {data.Length}");
                    Assert.That(format, Is.EqualTo(CollectionFileFormat.Osdb));
                }
                catch (CollectionFileException)
                {
                }
            }

            static string describe(List<TransferCollection> c) => string.Join("|", c.Select(x => x.Name + ":" + string.Join(",", x.Beatmaps.Select(b => b.Md5))));
        }

        private static byte[] stable(Action<BinaryWriter> body)
        {
            var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write(20150203);
            body(w);
            w.Flush();
            return stream.ToArray();
        }

        [Test]
        public void TestMalformedStableFiles()
        {
            var cases = new Dictionary<string, byte[]>
            {
                ["text"] = Encoding.UTF8.GetBytes("this is just a text file"),
                ["huge collection count"] = stable(w => w.Write(int.MaxValue)),
                ["negative collection count"] = stable(w => w.Write(-1)),
                ["huge map count"] = stable(w =>
                {
                    w.Write(1);
                    w.Write((byte)0x0B);
                    w.Write("x");
                    w.Write(1_000_000_000);
                }),
                ["bad string marker"] = stable(w =>
                {
                    w.Write(1);
                    w.Write((byte)0x42);
                    w.Write(0);
                }),
                ["oversized name"] = stable(w =>
                {
                    w.Write(1);
                    w.Write((byte)0x0B);
                    w.Write(new string('a', CollectionFileLimits.MAX_NAME_BYTES + 1));
                    w.Write(0);
                }),
                ["endless length"] = stable(w =>
                {
                    w.Write(1);
                    w.Write((byte)0x0B);
                    w.Write(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01 });
                }),
                ["trailing data"] = stable(w =>
                {
                    w.Write(0);
                    w.Write(5);
                }),
            };

            foreach (var (name, data) in cases)
                Assert.That(() => read(data), Throws.InstanceOf<CollectionFileException>(), name);
        }

        [Test]
        public void TestMalformedOsdbFiles()
        {
            byte[] good = write(CollectionFileFormat.Osdb);

            byte[] future = (byte[])good.Clone();
            future[5] = (byte)'9';
            Assert.That(() => read(future), Throws.InstanceOf<CollectionFileException>().With.Message.Contains("o!dm9"));

            byte[] corrupt = (byte[])good.Clone();
            for (int i = 16; i < 40; i++) corrupt[i] ^= 0x5A;
            Assert.That(() => read(corrupt), Throws.InstanceOf<CollectionFileException>());
        }

        [Test]
        public void TestOversizedFilesAreRefused()
        {
            Assert.That(() => CollectionFile.Read(new MemoryStream(new byte[CollectionFileLimits.MAX_FILE_BYTES + 1])),
                Throws.InstanceOf<CollectionFileException>().With.Message.Contains("larger"));

            // A small file which inflates enormously.
            var bomb = new MemoryStream();
            using (var w = new BinaryWriter(bomb, Encoding.UTF8, true))
                w.Write("o!dm8");

            using (var gzip = new GZipStream(bomb, CompressionLevel.Optimal, true))
            {
                byte[] zeros = new byte[1024 * 1024];

                for (int i = 0; i <= CollectionFileLimits.MAX_UNCOMPRESSED_BYTES / zeros.Length; i++)
                    gzip.Write(zeros);
            }

            Assert.That(bomb.Length, Is.LessThan(1024 * 1024));
            Assert.That(() => read(bomb.ToArray()), Throws.InstanceOf<CollectionFileException>().With.Message.Contains("larger"));
        }

        [TestCase(CollectionFileFormat.Stable)]
        [TestCase(CollectionFileFormat.Osdb)]
        public void TestRoundtripKeepsOrderDuplicatesAndEmptyNames(CollectionFileFormat format)
        {
            var mixed = new TransferCollection { Name = string.Empty };
            mixed.Beatmaps.Add(new TransferBeatmap { Md5 = md5_a });
            mixed.Beatmaps.Add(new TransferBeatmap { Md5 = md5_b, BeatmapId = 1, Title = "installed" });
            mixed.Beatmaps.Add(new TransferBeatmap { Md5 = md5_a });
            mixed.Beatmaps.Add(new TransferBeatmap { Md5 = md5_b, Comment = "only a comment" });
            mixed.Beatmaps.Add(new TransferBeatmap { Md5 = md5_a });

            var result = read(write(format, new[] { mixed, new TransferCollection("𝔘𝔫𝔦𝔠𝔬𝔡𝔢 🎵") }));

            Assert.That(result.Select(c => c.Name), Is.EqualTo(new[] { string.Empty, "𝔘𝔫𝔦𝔠𝔬𝔡𝔢 🎵" }));
            Assert.That(result[0].Beatmaps.Select(b => b.Md5), Is.EqualTo(new[] { md5_a, md5_b, md5_a, md5_b, md5_a }));

            if (format == CollectionFileFormat.Osdb)
                Assert.That(result[0].Beatmaps[3].Comment, Is.EqualTo("only a comment"));
        }

        [TestCase(CollectionFileFormat.Stable)]
        [TestCase(CollectionFileFormat.Osdb)]
        public void TestOverlongTextIsShortenedSoTheFileCanBeReadBack(CollectionFileFormat format)
        {
            // Local collection names have no length limit; exports and backups of them must still open.
            var huge = new TransferCollection { Name = new string('あ', CollectionFileLimits.MAX_NAME_BYTES) };
            huge.Beatmaps.Add(new TransferBeatmap { Md5 = md5_a, BeatmapId = 1, Title = string.Concat(Enumerable.Repeat("🎵", CollectionFileLimits.MAX_STRING_BYTES)) });

            var result = read(write(format, new[] { huge })).Single();

            Assert.That(Encoding.UTF8.GetByteCount(result.Name), Is.InRange(CollectionFileLimits.MAX_NAME_BYTES - 3, CollectionFileLimits.MAX_NAME_BYTES));
            Assert.That(huge.Name, Does.StartWith(result.Name));
            Assert.That(result.Beatmaps.Single().Md5, Is.EqualTo(md5_a));

            // No character is cut in half.
            Assert.That(result.Beatmaps.Single().Title, Does.Not.Contain("\uFFFD"));
        }

        [Test]
        public void TestStringLengthWhichOverflowsIsRejected()
        {
            byte[] data = stable(w =>
            {
                w.Write(1);
                w.Write((byte)0x0B);
                // Would read as zero if the bits above 32 were dropped.
                w.Write(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x10 });
                w.Write(0);
            });

            Assert.That(() => read(data), Throws.InstanceOf<CollectionFileException>().With.Message.Contains("malformed string length"));
        }

        [Test]
        public void TestEntriesWhichIdentifyNothingAreCounted()
        {
            var result = read(stable(w =>
            {
                w.Write(1);
                w.Write((byte)0x0B);
                w.Write("x");
                w.Write(3);
                w.Write((byte)0x00);
                w.Write((byte)0x0B);
                w.Write("");
                w.Write((byte)0x0B);
                w.Write(md5_a.ToUpperInvariant());
            })).Single();

            Assert.That(result.InvalidEntries, Is.EqualTo(2));
            Assert.That(result.Beatmaps.Single().Md5, Is.EqualTo(md5_a));
        }
    }
}
