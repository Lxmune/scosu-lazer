// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics.Colour;
using osu.Framework.Utils;
using osuTK.Graphics;

namespace osu.Game.Graphics
{
    /// <summary>
    /// scosu: the colours of a global rank, the same as on the website (its <c>.rank-*</c> styles): gold, apricot and rose for the
    /// top three, then violets that fade to grey as the rank drops. Places in other lists (a beatmap's leaderboard, a country) don't have them.
    /// </summary>
    public static class GlobalRankColours
    {
        /// <summary>
        /// The lowest rank with a colour of its own: the ones below are grey.
        /// </summary>
        public const int LOWEST_COLOURED = 100;

        /// <summary>
        /// For large numbers: light to dark, top to bottom.
        /// </summary>
        public static ColourInfo Gradient(long rank)
        {
            var (light, dark) = coloursFor(rank);
            return ColourInfo.GradientVertical(light, dark);
        }

        /// <summary>
        /// For small text: one colour, light enough to read.
        /// </summary>
        public static Color4 Flat(long rank)
        {
            var (light, dark) = coloursFor(rank);
            return Interpolation.ValueAt(0.3, light, dark, 0, 1);
        }

        private static (Color4 light, Color4 dark) coloursFor(long rank)
        {
            switch (rank)
            {
                case <= 1:
                    return (Color4Extensions.FromHex(@"ffe58a"), Color4Extensions.FromHex(@"f0a92e"));

                case 2:
                    return (Color4Extensions.FromHex(@"ffc88e"), Color4Extensions.FromHex(@"fc8446"));

                case 3:
                    return (Color4Extensions.FromHex(@"ffa8d2"), Color4Extensions.FromHex(@"e0559c"));

                case <= 10:
                    return (Color4Extensions.FromHex(@"cbb0ff"), Color4Extensions.FromHex(@"9465f2"));

                case <= 50:
                    return (Color4Extensions.FromHex(@"a996e6"), Color4Extensions.FromHex(@"7a63c4"));

                case <= LOWEST_COLOURED:
                    return (Color4Extensions.FromHex(@"9088b4"), Color4Extensions.FromHex(@"6a6190"));

                default:
                    return (Color4Extensions.FromHex(@"96929f"), Color4Extensions.FromHex(@"6e6a78"));
            }
        }
    }
}
