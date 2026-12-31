// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using NUnit.Framework;
using osu.Game.Online;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class WebsiteBrowserSessionTest
    {
        private const string home = "https://scosu.example/";
        private const string profile = home + "users/42";
        private const string official = "https://osu.ppy.sh/users/42";
        private static readonly WebsiteSessionCookies alice = new WebsiteSessionCookies("alice", "alice-csrf");
        private static readonly WebsiteSessionCookies bob = new WebsiteSessionCookies("bob", "bob-csrf");

        private WebsiteBrowserSession session = null!;
        private Queue<Action<WebsiteSessionResult>> exchanges = null!;
        private Queue<Action> timers = null!;
        private List<WebsiteSessionCookies> revoked = null!;
        private WebsiteSessionCookies? cookies;
        private Queue<Action> installs = null!;
        private bool installLater;
        private bool cookiesKept;
        private string? page;
        private bool forced;
        private int navigations;

        [SetUp]
        public void SetUp()
        {
            exchanges = new Queue<Action<WebsiteSessionResult>>();
            timers = new Queue<Action>();
            revoked = new List<WebsiteSessionCookies>();
            cookies = null;
            installs = new Queue<Action>();
            installLater = false;
            cookiesKept = true;
            page = null;
            navigations = 0;
            session = new WebsiteBrowserSession(new Uri(home), () => page, (url, reload) =>
            {
                page = url;
                forced = reload;
                navigations++;
            }, () => { }, (value, installed) =>
            {
                if (installLater)
                {
                    installs.Enqueue(() =>
                    {
                        cookies = value;
                        installed(true);
                    });
                    return;
                }

                if (cookiesKept)
                    cookies = value;

                installed(cookiesKept);
            }, () => cookies = null, exchanges.Enqueue, revoked.Add, (action, _) => timers.Enqueue(action));
        }

        [Test]
        public void TestFirstPageWaitsForLoginAndCookies()
        {
            session.Open(home);
            session.Open(profile);
            Assert.That(page, Is.Null);

            session.SetLogin(42, false);
            Assert.That(page, Is.Null);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));

            Assert.That(cookies, Is.SameAs(alice));
            Assert.That(page, Is.EqualTo(profile));
            Assert.That(navigations, Is.EqualTo(1));
        }

        [Test]
        public void TestGuestAfterTimeoutThenReloadOnLogin()
        {
            session.Open(profile);
            timers.Dequeue()();
            Assert.That(page, Is.EqualTo(profile));
            Assert.That(cookies, Is.Null);

            session.SetLogin(42, false);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));

            Assert.That(cookies, Is.SameAs(alice));
            Assert.That(forced, Is.True);
            Assert.That(navigations, Is.EqualTo(2));
        }

        [Test]
        public void TestSwitchAndLogoutDiscardPendingCredentials()
        {
            session.SetLogin(42, false);
            session.Open(profile);
            session.SetLogin(43, false);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));

            Assert.That(revoked, Is.EqualTo(new[] { alice }));
            Assert.That(cookies, Is.Null);
            Assert.That(page, Is.Null);

            exchanges.Dequeue()(new WebsiteSessionResult(43, bob));
            Assert.That(cookies, Is.SameAs(bob));

            session.SetLogin(null, false);
            Assert.That(cookies, Is.Null);
            Assert.That(revoked, Is.EqualTo(new[] { alice, bob }));
            Assert.That(page, Is.EqualTo(profile));
            Assert.That(forced, Is.True);
        }

        [Test]
        public void TestReuseAndWebsiteLogout()
        {
            session.SetLogin(42, false);
            session.Open(home);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));
            session.Open(profile);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice, AlreadyInBrowser: true));
            Assert.That(forced, Is.False);

            var renewed = new WebsiteSessionCookies("renewed", "renewed-csrf");
            session.Open(profile);
            exchanges.Dequeue()(new WebsiteSessionResult(42, renewed));
            Assert.That(cookies, Is.SameAs(renewed));
            Assert.That(forced, Is.True);
            Assert.That(exchanges, Is.Empty);
        }

        [Test]
        public void TestFailureOpensGuestAndNextOpeningRetries()
        {
            session.SetLogin(42, false);
            session.Open(home);
            exchanges.Dequeue()(default);
            Assert.That(page, Is.EqualTo(home));
            Assert.That(cookies, Is.Null);

            session.Open(profile);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));
            Assert.That(page, Is.EqualTo(profile));
            Assert.That(cookies, Is.SameAs(alice));
        }

        [Test]
        public void TestFailureKeepsALoginGotEarlier()
        {
            session.SetLogin(42, false);
            session.Open(home);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));

            session.Open(profile);
            exchanges.Dequeue()(default);
            Assert.That(page, Is.EqualTo(profile));
            Assert.That(cookies, Is.SameAs(alice));
            Assert.That(forced, Is.False);

            // The connection is lost, and a page opened meanwhile.
            session.SetLogin(42, true);
            session.Open(home);
            timers.Dequeue()();
            Assert.That(page, Is.EqualTo(home));
            Assert.That(cookies, Is.SameAs(alice));
            Assert.That(forced, Is.False);
        }

        [Test]
        public void TestPageWaitsForCookiesToBeKept()
        {
            installLater = true;
            session.SetLogin(42, false);
            session.Open(profile);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));
            Assert.That(page, Is.Null);

            installs.Dequeue()();
            Assert.That(page, Is.EqualTo(profile));
            Assert.That(cookies, Is.SameAs(alice));
        }

        [Test]
        public void TestAccountSwitchedWhileCookiesAreWritten()
        {
            installLater = true;
            session.SetLogin(42, false);
            session.Open(profile);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));
            session.SetLogin(43, false);
            installs.Dequeue()();

            Assert.That(cookies, Is.Null);
            Assert.That(revoked, Is.EqualTo(new[] { alice }));
            Assert.That(page, Is.Null);

            exchanges.Dequeue()(new WebsiteSessionResult(43, bob));
            installs.Dequeue()();
            Assert.That(cookies, Is.SameAs(bob));
            Assert.That(page, Is.EqualTo(profile));
        }

        [Test]
        public void TestCookiesNotKeptShowsGuestPage()
        {
            cookiesKept = false;
            session.SetLogin(42, false);
            session.Open(profile);
            exchanges.Dequeue()(new WebsiteSessionResult(42, alice));

            Assert.That(page, Is.EqualTo(profile));
            Assert.That(cookies, Is.Null);
            Assert.That(revoked, Is.EqualTo(new[] { alice }));
            Assert.That(exchanges, Is.Empty);
        }

        [Test]
        public void TestOlderServerAndOtherOrigins()
        {
            session.SetLogin(42, false);
            session.Open(official);
            session.Open("https://sub.scosu.example/");
            session.Open("https://scosu.example:8443/");
            session.Open("http://scosu.example/");
            Assert.That(exchanges, Is.Empty);

            session.Open(home);
            exchanges.Dequeue()(new WebsiteSessionResult(0, null, Unsupported: true));
            Assert.That(page, Is.EqualTo(home));
            Assert.That(cookies, Is.Null);
            session.Open(profile);
            Assert.That(exchanges, Is.Empty);
            Assert.That(page, Is.EqualTo(profile));
        }

        [TestCase("http://scosu.example/", home)]
        [TestCase(home, "https://other.example/")]
        [TestCase(official, official)]
        public void TestInvalidExchangeOrigin(string website, string api)
        {
            var request = new WebsiteSessionRequest(website, api, () => throw new InvalidOperationException());
            Assert.That(request.Origin, Is.Null);
        }
    }
}
