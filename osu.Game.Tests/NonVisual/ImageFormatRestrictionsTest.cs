// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using osu.Framework.Graphics.Textures;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class ImageFormatRestrictionsTest
    {
        [OneTimeSetUp]
        public void SetUp() => RuntimeHelpers.RunClassConstructor(typeof(OsuGameBase).TypeHandle);

        [Test]
        public void TestTiffIsRefused()
        {
            using var stream = encode(new TiffEncoder());

            Assert.Catch<Exception>(() => Image.Load<Rgba32>(stream).Dispose());

            stream.Position = 0;
            // How the game loads beatmap backgrounds and skin elements.
            Assert.Catch<Exception>(() => new TextureUpload(stream).Dispose());
        }

        [TestCase(typeof(PngEncoder))]
        [TestCase(typeof(JpegEncoder))]
        [TestCase(typeof(GifEncoder))]
        [TestCase(typeof(BmpEncoder))]
        [TestCase(typeof(WebpEncoder))]
        public void TestOtherFormatsStillLoad(Type encoder)
        {
            using var stream = encode((IImageEncoder)Activator.CreateInstance(encoder)!);
            using var upload = new TextureUpload(stream);

            Assert.That(upload.Width, Is.EqualTo(8));
            Assert.That(upload.Height, Is.EqualTo(4));
        }

        private static MemoryStream encode(IImageEncoder encoder)
        {
            var stream = new MemoryStream();
            using (var image = new Image<Rgba32>(8, 4))
                image.Save(stream, encoder);
            stream.Position = 0;
            return stream;
        }
    }
}
