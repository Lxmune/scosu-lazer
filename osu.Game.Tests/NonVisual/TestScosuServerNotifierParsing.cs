// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Online;
using osu.Game.Online.Notifications.WebSocket.Events;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class TestScosuServerNotifierParsing
    {
        private static NewPrivateNotificationEvent create(string name, object details, ulong objectId = 0)
            => new NewPrivateNotificationEvent { Name = name, ObjectId = objectId, Details = JObject.FromObject(details) };

        private static string text(ScosuServerNotifier.ParsedNotification parsed) => parsed.Text.ToString();

        [Test]
        public void TestMapRequestAccepted()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"map_request_decided", new { title = "Artist - Title", status = "ranked", reason = "", request_id = 4 }, 1234));

            Assert.That(parsed, Is.Not.Null);
            Assert.That(text(parsed!), Is.EqualTo("Your map request for Artist - Title was approved"));
            Assert.That(parsed!.BeatmapSetId, Is.EqualTo(1234));
        }

        [Test]
        public void TestMapRequestDeclined()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"map_request_decided", new { title = "Artist - Title", status = "declined", reason = "Too short.", request_id = 4 }, 1234));

            Assert.That(text(parsed!), Is.EqualTo("Your map request for Artist - Title was declined: Too short."));
            Assert.That(parsed!.BeatmapSetId, Is.Null);
            Assert.That(parsed.WebsitePath, Is.EqualTo("/map-requests?tab=mine"));
        }

        [Test]
        public void TestWeeklyReport()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"weekly_report_ready", new { week_start = "2026-11-16" }, 9));

            Assert.That(text(parsed!), Is.EqualTo("Your weekly report is ready"));
            Assert.That(parsed!.WebsitePath, Is.EqualTo("/weekly-reports/2026-11-16"));
        }

        [Test]
        public void TestAppeal()
        {
            var accepted = ScosuServerNotifier.Parse(create(@"appeal_decided", new { appeal_id = 1, status = "accepted", reason = "Sorry." }));
            var denied = ScosuServerNotifier.Parse(create(@"appeal_decided", new { appeal_id = 1, status = "denied", reason = "Aim assist." }));

            Assert.That(text(accepted!), Is.EqualTo("Your restriction appeal was accepted"));
            Assert.That(text(denied!), Is.EqualTo("Your restriction appeal was denied: Aim assist."));
            Assert.That(denied!.WebsitePath, Is.EqualTo("/appeal"));
        }

        [Test]
        public void TestSupporterWeekKept()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"supporter_week_settled", new
            {
                week_start = "2026-12-14", full_days = 5, needed_days = 4, kept = true, hearts_before = 2, hearts_after = 3,
                days_added = 14, days_lost = 0, supporter_until = "2026-12-28T00:00:00Z",
            }));

            Assert.That(text(parsed!), Is.EqualTo("Week kept (5/4 full days): 3/5 hearts, +14 days of supporter until 2026-12-28"));
            Assert.That(parsed!.WebsitePath, Is.EqualTo("/supporter"));
        }

        [Test]
        public void TestSupporterWeekKeptOverTheCeiling()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"supporter_week_settled", new
            {
                week_start = "2026-12-14", full_days = 4, needed_days = 4, kept = true, hearts_before = 5, hearts_after = 5,
                days_added = 7, days_lost = 21, supporter_until = "2027-01-25T00:00:00Z",
            }));

            Assert.That(text(parsed!), Is.EqualTo("Week kept (4/4 full days): 5/5 hearts, +7 days of supporter until 2027-01-25 21 days over the 35-day ceiling were lost."));
        }

        [Test]
        public void TestSupporterWeekKeptWithoutTime()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"supporter_week_settled", new
            {
                week_start = "2026-12-14", full_days = 4, needed_days = 4, kept = true, hearts_before = 0, hearts_after = 1,
                days_added = 0, days_lost = 0, supporter_until = (string?)null,
            }));

            Assert.That(text(parsed!), Is.EqualTo("Week kept (4/4 full days): 1/5 hearts"));
        }

        [Test]
        public void TestSupporterWeekMissed()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"supporter_week_settled", new
            {
                week_start = "2026-12-14", full_days = 2, needed_days = 4, kept = false, hearts_before = 3, hearts_after = 1,
                days_added = 0, days_lost = 0, supporter_until = "2026-12-28T00:00:00Z",
            }));

            Assert.That(text(parsed!), Is.EqualTo("Week missed (2/4 full days): 1/5 hearts"));
        }

        [Test]
        public void TestSupporterReminders()
        {
            var atRisk = ScosuServerNotifier.Parse(create(@"supporter_week_at_risk", new { week_start = "2026-12-14", full_days = 2, needed_days = 4, days_left = 2, hearts = 3, hearts_at_stake = 2 }));
            var lastDay = ScosuServerNotifier.Parse(create(@"supporter_week_at_risk", new { week_start = "2026-12-14", full_days = 3, needed_days = 4, days_left = 1, hearts = 1, hearts_at_stake = 1 }));
            var expiring = ScosuServerNotifier.Parse(create(@"supporter_expiring", new { supporter_until = "2026-12-21T00:00:00Z", days_left = 3, full_days = 1, needed_days = 4, hearts = 1 }));

            Assert.That(text(atRisk!), Is.EqualTo("Make each of the next 2 days a full day of daily tasks to keep your week, or drop to 1/5 hearts."));
            Assert.That(text(lastDay!), Is.EqualTo("Make today a full day of daily tasks to keep your week, or drop to 0/5 hearts."));
            Assert.That(text(expiring!), Is.EqualTo("Your supporter ends in 3 days. Keep this week (1/4 full days) to extend it."));
            Assert.That(expiring!.WebsitePath, Is.EqualTo("/supporter"));
        }

        [Test]
        public void TestInviteCounted()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"invite_counted", new { username = "Kirara", counted = 1, needed = 2 }, 101));

            Assert.That(parsed, Is.Not.Null);
            Assert.That(text(parsed!), Is.EqualTo("Kirara now counts for your invite reward (1/2)"));
            Assert.That(parsed!.Icon, Is.EqualTo(FontAwesome.Solid.UserPlus));
            Assert.That(parsed.WebsitePath, Is.EqualTo("/supporter#invite"));
        }

        [Test]
        public void TestInviteRewardGranted()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"invite_reward", new
            {
                friends = new[] { "Hoshi", "rin-chan" },
                days = 30,
                held = false,
                until = "2027-02-10T00:00:00Z",
            }));

            Assert.That(parsed, Is.Not.Null);
            Assert.That(text(parsed!), Is.EqualTo("Hoshi and rin-chan both count: +30 days of supporter until 2027-02-10"));
            Assert.That(parsed!.Icon, Is.EqualTo(FontAwesome.Solid.Gift));
            Assert.That(parsed.WebsitePath, Is.EqualTo("/supporter#invite"));
        }

        [Test]
        public void TestInviteRewardGrantedWithoutUntil()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"invite_reward", new
            {
                friends = new[] { "Hoshi", "rin-chan" },
                days = 30,
                held = false,
                until = (string?)null,
            }));

            Assert.That(parsed, Is.Not.Null);
            Assert.That(text(parsed!), Is.EqualTo("Hoshi and rin-chan both count: +30 days of supporter"));
            Assert.That(parsed!.Icon, Is.EqualTo(FontAwesome.Solid.Gift));
            Assert.That(parsed.WebsitePath, Is.EqualTo("/supporter#invite"));
        }

        [Test]
        public void TestInviteRewardHeld()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"invite_reward", new
            {
                friends = new[] { "Hoshi", "rin-chan" },
                days = 30,
                held = true,
                until = (string?)null,
            }));

            Assert.That(parsed, Is.Not.Null);
            Assert.That(text(parsed!), Is.EqualTo("Hoshi and rin-chan both count: +30 days of supporter will be added once an admin confirms it."));
            Assert.That(parsed!.Icon, Is.EqualTo(FontAwesome.Solid.Gift));
            Assert.That(parsed.WebsitePath, Is.EqualTo("/supporter#invite"));
        }

        [Test]
        public void TestInviteRewardMissingFriendsIgnored()
        {
            var parsed = ScosuServerNotifier.Parse(create(@"invite_reward", new
            {
                friends = new[] { "Hoshi" },
                days = 30,
                held = false,
                until = (string?)null,
            }));

            Assert.That(parsed, Is.Null);
        }

        [Test]
        public void TestUnknownKindIgnored()
        {
            Assert.That(ScosuServerNotifier.Parse(create(@"user_achievement_unlock", new { })), Is.Null);
        }
    }
}
