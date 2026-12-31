// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Graphics;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class GlobalRankColoursTest
    {
        [TestCase(1, 2)]
        [TestCase(2, 3)]
        [TestCase(3, 4)]
        [TestCase(10, 11)]
        [TestCase(50, 51)]
        [TestCase(100, 101)]
        public void TestTiersDiffer(int last, int first)
        {
            Assert.That(GlobalRankColours.Flat(last), Is.Not.EqualTo(GlobalRankColours.Flat(first)));
            Assert.That(GlobalRankColours.Gradient(last), Is.Not.EqualTo(GlobalRankColours.Gradient(first)));
        }

        [TestCase(4, 10)]
        [TestCase(11, 50)]
        [TestCase(51, 100)]
        [TestCase(101, 1_234_567)]
        public void TestSameWithinTier(int first, int last)
        {
            Assert.That(GlobalRankColours.Flat(first), Is.EqualTo(GlobalRankColours.Flat(last)));
            Assert.That(GlobalRankColours.Gradient(first), Is.EqualTo(GlobalRankColours.Gradient(last)));
        }
    }
}
