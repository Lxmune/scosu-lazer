// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Screens.Menu;
using osu.Game.Users;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class TestSupporterStatus
    {
        /// <summary>
        /// The status on <paramref name="today"/> of the week starting Monday 2026-12-14, with the given full days.
        /// </summary>
        private static APISupporterStatus status(string today, int[] fullDays, long secondsLeft = 0, bool tag = false)
        {
            var days = Enumerable.Range(0, 7).Select(i => new { day = $"2026-12-{14 + i}", complete = fullDays.Contains(14 + i) }).ToArray();
            int available = days.Count(d => string.CompareOrdinal(d.day, today) >= 0 && !d.complete);
            bool secured = fullDays.Length >= 4;

            string json = JsonConvert.SerializeObject(new
            {
                hearts = 2, max_hearts = 5, tag, active = tag || secondsLeft > 0, supporter_until = secondsLeft > 0 ? "2026-12-28T00:00:00Z" : null,
                seconds_left = secondsLeft, ceiling_days = 35, needed_days = 4, rewards = new[] { 0, 7, 14, 21, 28 },
                week = new
                {
                    start = "2026-12-14", ends_at = "2026-12-21T00:00:00Z", today, full_days = fullDays.Length, days, secured,
                    still_possible = secured || 4 - fullDays.Length <= available,
                },
                if_kept = new { hearts = 3, days_added = 14, days_lost = 0, supporter_until = "2027-01-04T00:00:00Z" },
                if_missed = new { hearts = 0, days_added = 0, days_lost = 0, supporter_until = (string?)null },
                history = Array.Empty<object>(),
            });

            return JsonConvert.DeserializeObject<APISupporterStatus>(json)!;
        }

        [Test]
        public void TestInviteTimeAndBank()
        {
            var player = status("2026-12-15", Array.Empty<int>());
            player.Invites = new APISupporterStatus.SupporterInvites { BankedDays = 30 };
            Assert.That(player.DaysLeft, Is.Zero);
            player.Invites.InviteSupporterUntil = DateTimeOffset.UtcNow.AddHours(857);
            Assert.That(player.DaysLeft, Is.EqualTo(36));
            Assert.That(player.RunningUntil, Is.EqualTo(player.Invites.InviteSupporterUntil));
            player.SupporterUntil = DateTimeOffset.UtcNow.AddDays(40);
            player.SecondsLeft = 40 * 86400;
            Assert.That(player.DaysLeft, Is.EqualTo(40));
        }

        [Test]
        public void TestWeekStates()
        {
            Assert.That(status("2026-12-18", new[] { 14, 15, 16, 17 }).WeekState, Is.EqualTo(SupporterWeekState.Secured));
            Assert.That(status("2026-12-18", new[] { 14, 16 }).WeekState, Is.EqualTo(SupporterWeekState.OnTrack));
            Assert.That(status("2026-12-19", new[] { 14, 16 }).WeekState, Is.EqualTo(SupporterWeekState.AtRisk));
            Assert.That(status("2026-12-19", new[] { 14 }).WeekState, Is.EqualTo(SupporterWeekState.Lost));
            // Today, once full, is done rather than a day left.
            Assert.That(status("2026-12-19", new[] { 14, 16, 19 }).WeekState, Is.EqualTo(SupporterWeekState.AtRisk));
        }

        [Test]
        public void TestDaysLeftRoundUp()
        {
            Assert.That(status("2026-12-17", Array.Empty<int>()).DaysLeft, Is.EqualTo(0));
            Assert.That(status("2026-12-17", Array.Empty<int>(), 86400 * 10).DaysLeft, Is.EqualTo(10));
            Assert.That(status("2026-12-17", Array.Empty<int>(), 86400 * 10 + 1).DaysLeft, Is.EqualTo(11));
        }

        [Test]
        public void TestLabels()
        {
            Assert.That(SupporterHeartsRow.StateLabel(status("2026-12-17", new[] { 14, 16 })).ToString(), Is.EqualTo("2/4 full days"));
            Assert.That(SupporterHeartsRow.StateLabel(status("2026-12-19", new[] { 14, 16 })).ToString(), Is.EqualTo("At risk · 2/4 full days"));
            Assert.That(SupporterHeartsRow.StateLabel(status("2026-12-17", new[] { 14, 15, 16, 17 })).ToString(), Is.EqualTo("Kept · +14 days"));
            Assert.That(SupporterHeartsRow.StateLabel(status("2026-12-19", new[] { 14 })).ToString(), Is.EqualTo("Week lost"));

            Assert.That(SupporterHeartsRow.TimeText(status("2026-12-17", Array.Empty<int>(), 86400 * 10)).ToString(), Is.EqualTo("10 days of supporter"));
            Assert.That(SupporterHeartsRow.TimeText(status("2026-12-17", Array.Empty<int>(), 86400)).ToString(), Is.EqualTo("1 day of supporter"));
            Assert.That(SupporterHeartsRow.TimeText(status("2026-12-17", Array.Empty<int>(), tag: true)).ToString(), Is.EqualTo("Supporter tag"));
            Assert.That(SupporterHeartsRow.TimeText(status("2026-12-17", Array.Empty<int>())).ToString(), Is.EqualTo("No supporter time yet"));
            Assert.That(SupporterHeartsRow.ShortTimeText(status("2026-12-17", Array.Empty<int>(), 86400 * 10)).ToString(), Is.EqualTo("10 days left"));
            Assert.That(SupporterHeartsRow.ShortTimeText(status("2026-12-17", Array.Empty<int>(), tag: true)).ToString(), Is.EqualTo("Supporter tag"));
        }

        [Test]
        public void TestStatusSentences()
        {
            // Thursday, 2 full days: 2 more needed out of the 4 left (today included).
            Assert.That(SupporterHeartsRow.StatusSentence(status("2026-12-17", new[] { 14, 16 })).ToString(),
                Is.EqualTo("2 more full days needed, 4 days left to make them."));
            Assert.That(SupporterHeartsRow.StatusSentence(status("2026-12-19", new[] { 14, 16 })).ToString(),
                Is.EqualTo("At risk: every day left has to be full (2 more)."));
            // Sunday, one more needed: today is the last chance.
            Assert.That(SupporterHeartsRow.StatusSentence(status("2026-12-20", new[] { 14, 15, 16 })).ToString(),
                Is.EqualTo("At risk: finish all of today's tasks to keep the week."));
            Assert.That(SupporterHeartsRow.StatusSentence(status("2026-12-17", new[] { 14, 15, 16, 17 })).ToString(),
                Is.EqualTo("Kept. On Monday: 3/5 hearts and +14 days."));
            Assert.That(SupporterHeartsRow.StatusSentence(status("2026-12-19", new[] { 14 })).ToString(),
                Is.EqualTo("Lost. On Monday: 0/5 hearts."));
        }

        [Test]
        public void TestInvitesDeserialisation()
        {
            string json = JsonConvert.SerializeObject(new
            {
                hearts = 3,
                max_hearts = 5,
                tag = false,
                active = true,
                supporter_until = "2026-12-28T00:00:00Z",
                seconds_left = 86400 * 10,
                ceiling_days = 35,
                needed_days = 4,
                rewards = new[] { 0, 7, 14, 21, 28 },
                week = new
                {
                    start = "2026-12-14",
                    ends_at = "2026-12-21T00:00:00Z",
                    today = "2026-12-18",
                    full_days = 2,
                    days = Array.Empty<object>(),
                    secured = false,
                    still_possible = true,
                },
                if_kept = new { hearts = 4, days_added = 21, days_lost = 0, supporter_until = "2027-01-18T00:00:00Z" },
                if_missed = new { hearts = 1, days_added = 0, days_lost = 0, supporter_until = (string?)null },
                invites = new
                {
                    link = "https://scosu.net/r/Lxmune",
                    needed_friends = 2,
                    needed_days = 3,
                    reward_days = 30,
                    counted = 1,
                    friends = new object[]
                    {
                        new
                        {
                            user = new { id = 101, username = "Kirara", avatar_url = "https://scosu.net/a/101", country_code = "JP" },
                            joined_at = "2026-12-09T12:00:00Z",
                            days = 3,
                            state = "counted",
                        },
                        new
                        {
                            user = new { id = 102, username = "nekoyuki", avatar_url = (string?)null, country_code = "US" },
                            joined_at = "2026-12-17T08:30:00Z",
                            days = 1,
                            state = "playing",
                        },
                        new
                        {
                            user = new { id = 103, username = "Sora_", avatar_url = (string?)null, country_code = "DE" },
                            joined_at = "2026-12-11T00:00:00Z",
                            days = 3,
                            state = "checking",
                        },
                        new
                        {
                            user = new { id = 104, username = "mochipan", avatar_url = (string?)null, country_code = "FR" },
                            joined_at = "2026-12-19T15:00:00Z",
                            days = 0,
                            state = "email",
                        },
                    },
                    rewards = new object[]
                    {
                        new
                        {
                            id = 7,
                            created_at = "2026-12-18T00:00:00Z",
                            days = 30,
                            status = "granted",
                            friends = new[] { "Hoshi", "rin-chan" },
                        },
                        new
                        {
                            id = 6,
                            created_at = "2026-11-01T00:00:00Z",
                            days = 30,
                            status = "held",
                            friends = new[] { "Aki", "Yui" },
                        },
                    },
                    banked_days = 30,
                    invite_supporter_until = "2027-02-10T00:00:00Z",
                },
            });

            var parsed = JsonConvert.DeserializeObject<APISupporterStatus>(json)!;

            Assert.That(parsed.Invites, Is.Not.Null);
            var invites = parsed.Invites!;

            Assert.That(invites.Link, Is.EqualTo("https://scosu.net/r/Lxmune"));
            Assert.That(invites.NeededFriends, Is.EqualTo(2));
            Assert.That(invites.NeededDays, Is.EqualTo(3));
            Assert.That(invites.RewardDays, Is.EqualTo(30));
            Assert.That(invites.Counted, Is.EqualTo(1));
            Assert.That(invites.BankedDays, Is.EqualTo(30));
            Assert.That(invites.InviteSupporterUntil, Is.EqualTo(new DateTimeOffset(2027, 2, 10, 0, 0, 0, TimeSpan.Zero)));

            Assert.That(invites.Friends, Has.Count.EqualTo(4));
            Assert.That(invites.Friends[0].User.Id, Is.EqualTo(101));
            Assert.That(invites.Friends[0].User.Username, Is.EqualTo("Kirara"));
            Assert.That(invites.Friends[0].User.AvatarUrl, Is.EqualTo("https://scosu.net/a/101"));
            Assert.That(invites.Friends[0].User.CountryCode, Is.EqualTo(CountryCode.JP));
            Assert.That(invites.Friends[0].JoinedAt, Is.EqualTo(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero)));
            Assert.That(invites.Friends[0].Days, Is.EqualTo(3));
            Assert.That(invites.Friends[0].State, Is.EqualTo("counted"));

            Assert.That(invites.Friends[1].User.AvatarUrl, Is.Null);
            Assert.That(invites.Friends[1].User.CountryCode, Is.EqualTo(CountryCode.US));
            Assert.That(invites.Friends[1].State, Is.EqualTo("playing"));

            Assert.That(invites.Friends[2].State, Is.EqualTo("checking"));
            Assert.That(invites.Friends[3].State, Is.EqualTo("email"));

            Assert.That(invites.Rewards, Has.Count.EqualTo(2));
            Assert.That(invites.Rewards[0].Id, Is.EqualTo(7));
            Assert.That(invites.Rewards[0].CreatedAt, Is.EqualTo(new DateTimeOffset(2026, 12, 18, 0, 0, 0, TimeSpan.Zero)));
            Assert.That(invites.Rewards[0].Days, Is.EqualTo(30));
            Assert.That(invites.Rewards[0].Status, Is.EqualTo("granted"));
            Assert.That(invites.Rewards[0].Friends, Is.EqualTo(new[] { "Hoshi", "rin-chan" }));
            Assert.That(invites.Rewards[1].Status, Is.EqualTo("held"));
        }

        [Test]
        public void TestInvitesAbsentStaysNull()
        {
            Assert.That(status("2026-12-18", new[] { 14 }).Invites, Is.Null);
        }
    }
}
