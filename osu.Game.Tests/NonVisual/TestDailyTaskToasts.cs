// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.Toolbar;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class TestDailyTaskToasts
    {
        [Test]
        public void TestNewlyCompleted()
        {
            var before = board(@"2026-12-19", (1, @"one_miss", false), (2, @"take_first", false), (3, @"fail_then_pass", true));
            var after = board(@"2026-12-19", (1, @"one_miss", true), (2, @"take_first", false), (3, @"fail_then_pass", true));

            Assert.That(DailyTaskToasts.NewlyCompleted(before, after).Select(t => t.Slot), Is.EqualTo(new[] { 1 }));
            Assert.That(DailyTaskToasts.TaskDone(after.Tasks[0], after).ToString(), Is.EqualTo("Daily task done: Pass a map with exactly one miss (2/3)"));
        }

        [Test]
        public void TestNothingWithoutABoardOfTheSameDay()
        {
            var after = board(@"2026-12-19", (1, @"one_miss", true));

            Assert.That(DailyTaskToasts.NewlyCompleted(null, after), Is.Empty);
            Assert.That(DailyTaskToasts.NewlyCompleted(board(@"2026-12-18", (1, @"one_miss", false)), after), Is.Empty);
            Assert.That(DailyTaskToasts.BecameFull(null, after), Is.False);
        }

        [Test]
        public void TestRerolledTaskNotCounted()
        {
            var before = board(@"2026-12-19", (1, @"one_miss", false));
            var after = board(@"2026-12-19", (1, @"take_first", true));

            Assert.That(DailyTaskToasts.NewlyCompleted(before, after), Is.Empty);
        }

        [Test]
        public void TestFullDay()
        {
            var before = board(@"2026-12-19", (1, @"one_miss", false));
            var after = board(@"2026-12-19", (1, @"one_miss", true));

            Assert.That(DailyTaskToasts.BecameFull(before, after), Is.True);
            Assert.That(DailyTaskToasts.BecameFull(after, after), Is.False);

            Assert.That(DailyTaskToasts.FullDay(after, null).ToString(), Is.EqualTo("Full day: every task done today."));

            // The hearts fetched alongside may not count today yet.
            Assert.That(DailyTaskToasts.FullDay(after, status(@"2026-12-19", fullDays: 1, todayFull: false)).ToString(),
                Is.EqualTo("Full day: every task done today. 2/4 full days this week."));
            Assert.That(DailyTaskToasts.FullDay(after, status(@"2026-12-19", fullDays: 2, todayFull: true)).ToString(),
                Is.EqualTo("Full day: every task done today. 2/4 full days this week."));
            Assert.That(DailyTaskToasts.FullDay(after, status(@"2026-12-19", fullDays: 3, todayFull: false)).ToString(),
                Is.EqualTo("Full day: every task done today. 4/4 full days: this week is kept!"));

            // Hearts of another day: no count.
            Assert.That(DailyTaskToasts.FullDay(after, status(@"2026-12-18", fullDays: 1, todayFull: false)).ToString(),
                Is.EqualTo("Full day: every task done today."));
        }

        [Test]
        public void TestDayCountedForStreaksIsNotFull()
        {
            var before = board(@"2026-12-31", (0, @"gain_ranked_score", false), (1, @"take_first", true), (2, @"modded_pass", true), (3, @"new_map", false));
            var counted = board(@"2026-12-31", (0, @"gain_ranked_score", false), (1, @"take_first", true), (2, @"modded_pass", true), (3, @"new_map", true));
            var full = board(@"2026-12-31", (0, @"gain_ranked_score", true), (1, @"take_first", true), (2, @"modded_pass", true), (3, @"new_map", true));
            // The server sets this at three tasks out of four.
            counted.DayComplete = full.DayComplete = true;

            Assert.That(DailyTaskToasts.BecameFull(before, counted), Is.False);
            Assert.That(DailyTaskToasts.NewlyCompleted(before, counted).Select(t => t.Slot), Is.EqualTo(new[] { 3 }));
            Assert.That(DailyTaskToasts.BecameFull(counted, full), Is.True);
        }

        private static APIDailyTasks board(string day, params (int slot, string kind, bool completed)[] tasks) => new APIDailyTasks
        {
            Day = day,
            Tasks = tasks.Select(t => new APIDailyTasks.DailyTask { Slot = t.slot, Kind = t.kind, Target = 1, Completed = t.completed }).ToList(),
        };

        private static APISupporterStatus status(string today, int fullDays, bool todayFull) => new APISupporterStatus
        {
            NeededDays = 4,
            Week = new APISupporterStatus.SupporterWeek
            {
                Today = today,
                FullDays = fullDays,
                Days = new List<APISupporterStatus.SupporterDay> { new APISupporterStatus.SupporterDay { Day = today, Complete = todayFull } },
            },
        };
    }
}
