// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Online;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class ProductionEndpointConfigurationTest
    {
        [TestCase(null, true)]
        [TestCase("https://scosu.net", true)]
        [TestCase("https://dev.scosu.net", true)]
        [TestCase("https://DEV.SCOSU.NET/", true)]
        [TestCase("https://notscosu.net", false)]
        [TestCase("https://scosu.net.example.com", false)]
        [TestCase("https://osu.example.com", false)]
        public void TestScosuServersRankByStableScore(string? serverUrl, bool expected)
            => Assert.That(new ProductionEndpointConfiguration(serverUrl).RanksByStableScore, Is.EqualTo(expected));
    }
}
