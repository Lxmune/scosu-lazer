// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Tiff;

namespace osu.Game.Utils
{
    /// <summary>
    /// scosu: stops ImageSharp from reading TIFF pictures.
    /// </summary>
    /// <remarks>
    /// ImageSharp 3.1.11 can write outside its memory when it reads a crafted TIFF (CVE-2026-106118). Pictures of beatmaps and skins
    /// are recognised by their content, not their name, so a TIFF named "bg.jpg" would reach it. No beatmap or skin needs TIFF.
    /// The fixed versions (3.2.0 and later) need a Six Labors licence to build. Once on one of them, this class can go.
    /// </remarks>
    public static class ImageFormatRestrictions
    {
        /// <summary>
        /// Makes loading a TIFF fail like any other unreadable picture, everywhere in the game.
        /// </summary>
        public static void Apply()
        {
            // Formats can't be removed from ImageSharp, only given another decoder: PNG's refuses anything that isn't a PNG.
            SixLabors.ImageSharp.Configuration.Default.ImageFormatsManager.SetDecoder(TiffFormat.Instance, PngDecoder.Instance);
        }
    }
}
