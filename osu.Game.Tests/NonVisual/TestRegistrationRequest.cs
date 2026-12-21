// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Game.Online.API;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class TestRegistrationRequest
    {
        [Test]
        public void TestInviterOmittedWhenEmpty()
        {
            var req = new RegistrationRequest
            {
                Username = "new_user",
                Email = "new@example.com",
                Password = "password123",
                Inviter = "   ",
            };

            var parameters = req.BuildParameters().ToDictionary(p => p.key, p => p.value);

            Assert.That(parameters["user[username]"], Is.EqualTo("new_user"));
            Assert.That(parameters["user[user_email]"], Is.EqualTo("new@example.com"));
            Assert.That(parameters["user[password]"], Is.EqualTo("password123"));
            Assert.That(parameters.ContainsKey("user[inviter]"), Is.False);
        }

        [Test]
        public void TestInviterIncludedAndTrimmedWhenFilled()
        {
            var req = new RegistrationRequest
            {
                Username = "new_user",
                Email = "new@example.com",
                Password = "password123",
                Inviter = "  Lxmune  ",
            };

            var parameters = req.BuildParameters().ToDictionary(p => p.key, p => p.value);

            Assert.That(parameters["user[inviter]"], Is.EqualTo("Lxmune"));
        }

        [Test]
        public void TestInviterFormErrorDeserialises()
        {
            const string json = @"{ ""form_error"": { ""user"": { ""inviter"": [""No player found with that username.""] } } }";
            var errors = JObject.Parse(json).SelectToken(@"form_error", true)!.ToObject<RegistrationRequest.RegistrationRequestErrors>();

            Assert.That(errors?.User?.Inviter, Is.EqualTo(new[] { "No player found with that username." }));
        }
    }
}
