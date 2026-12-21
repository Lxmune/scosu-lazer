// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using NUnit.Framework;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>
    /// scosu: profiles open on the website.
    /// </summary>
    [TestFixture]
    public class ScosuProfileUrlTest
    {
        [Test]
        public void TestProfileUrl()
        {
            var user = new APIUser { Id = 42, Username = "test123" };

            Assert.That(OsuGame.GetProfileUrl("https://scosu.net", user), Is.EqualTo("https://scosu.net/users/42"));
            Assert.That(OsuGame.GetProfileUrl("https://scosu.net/", user, new RulesetInfo { ShortName = "osurx" }), Is.EqualTo("https://scosu.net/users/42/osurx"));
            Assert.That(OsuGame.GetProfileUrl("https://scosu.net", new APIUser { Username = "a kay" }), Is.EqualTo("https://scosu.net/users/a%20kay"));
        }
    }
}
