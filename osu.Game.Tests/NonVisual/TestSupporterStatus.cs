// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Screens.Menu;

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
                history = new object[0],
            });

            return JsonConvert.DeserializeObject<APISupporterStatus>(json)!;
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
            Assert.That(status("2026-12-17", new int[0]).DaysLeft, Is.EqualTo(0));
            Assert.That(status("2026-12-17", new int[0], 86400 * 10).DaysLeft, Is.EqualTo(10));
            Assert.That(status("2026-12-17", new int[0], 86400 * 10 + 1).DaysLeft, Is.EqualTo(11));
        }

        [Test]
        public void TestLabels()
        {
            Assert.That(SupporterHeartsRow.StateLabel(status("2026-12-17", new[] { 14, 16 })).ToString(), Is.EqualTo("2/4 full days"));
            Assert.That(SupporterHeartsRow.StateLabel(status("2026-12-19", new[] { 14, 16 })).ToString(), Is.EqualTo("At risk · 2/4 full days"));
            Assert.That(SupporterHeartsRow.StateLabel(status("2026-12-17", new[] { 14, 15, 16, 17 })).ToString(), Is.EqualTo("Kept · +14 days"));
            Assert.That(SupporterHeartsRow.StateLabel(status("2026-12-19", new[] { 14 })).ToString(), Is.EqualTo("Week lost"));

            Assert.That(SupporterHeartsRow.TimeText(status("2026-12-17", new int[0], 86400 * 10)).ToString(), Is.EqualTo("10 days of supporter"));
            Assert.That(SupporterHeartsRow.TimeText(status("2026-12-17", new int[0], 86400)).ToString(), Is.EqualTo("1 day of supporter"));
            Assert.That(SupporterHeartsRow.TimeText(status("2026-12-17", new int[0], tag: true)).ToString(), Is.EqualTo("Supporter tag"));
            Assert.That(SupporterHeartsRow.TimeText(status("2026-12-17", new int[0])).ToString(), Is.EqualTo("No supporter time yet"));
            Assert.That(SupporterHeartsRow.ShortTimeText(status("2026-12-17", new int[0], 86400 * 10)).ToString(), Is.EqualTo("10 days left"));
            Assert.That(SupporterHeartsRow.ShortTimeText(status("2026-12-17", new int[0], tag: true)).ToString(), Is.EqualTo("Supporter tag"));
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
    }
}
