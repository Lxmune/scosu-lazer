// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.Toolbar;
using osu.Game.Screens.Menu;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestSceneToolbarSupporterHearts : OsuManualInputManagerTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private ToolbarSupporterHearts hearts = null!;
        private int requests;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("scosu server", () => dummyAPI.Endpoints.RanksByStableScore = true);
            // (A test before may have logged out.)
            AddStep("log in", () =>
            {
                dummyAPI.Login(@"user", @"password");
                dummyAPI.AuthenticateSecondFactor(@"abcdefgh");
            });
            AddUntilStep("online", () => dummyAPI.State.Value == APIState.Online);
            AddStep("answer with hearts", () =>
            {
                requests = 0;
                dummyAPI.HandleRequest = request =>
                {
                    switch (request)
                    {
                        case GetSupporterStatusRequest supporter:
                            requests++;
                            supporter.TriggerSuccess(status(4, 2));
                            return true;

                        case GetDailyTasksRequest tasks:
                            tasks.TriggerSuccess(dailyTasks());
                            return true;
                    }

                    return false;
                };
            });
            // (The scene's content already shows tooltips.)
            AddStep("create", () => Child = new Container
            {
                Anchor = Anchor.TopRight,
                Origin = Anchor.TopRight,
                AutoSizeAxes = Axes.X,
                Height = Toolbar.HEIGHT,
                Child = hearts = new ToolbarSupporterHearts(),
            });
        }

        [Test]
        public void TestShowsTheHeartsAndTheirTooltip()
        {
            AddUntilStep("hearts shown", () => ((APISupporterStatus?)hearts.TooltipContent)?.Hearts == 4);
            AddAssert("one segment per day needed", () => hearts.ChildrenOfType<FillFlowContainer>().Any(f => f.Children.Count == 4 && f.Children.All(c => c is Container)));
            AddStep("hover", () => InputManager.MoveMouseTo(hearts));
            AddUntilStep("tooltip shown", () => this.ChildrenOfType<SupporterTooltip>().Any(t => t.State.Value == Visibility.Visible));
            AddUntilStep("today's tasks listed", () => this.ChildrenOfType<SupporterTooltip>().Single().ChildrenOfType<SpriteText>()
                                                           .Any(t => t.Text.ToString() == ScosuSupporterStrings.TasksDone(2, 5).ToString()));
        }

        [Test]
        public void TestHiddenOffline()
        {
            AddUntilStep("hearts shown", () => (APISupporterStatus?)hearts.TooltipContent != null);
            AddStep("log out", () => dummyAPI.Logout());
            AddUntilStep("hearts gone", () => (APISupporterStatus?)hearts.TooltipContent == null);
        }

        [Test]
        public void TestHiddenOnOtherServers()
        {
            AddStep("not a scosu server", () => dummyAPI.Endpoints.RanksByStableScore = false);
            AddStep("refresh", () => hearts.Refresh());
            AddAssert("hearts gone", () => (APISupporterStatus?)hearts.TooltipContent == null);
        }

        [Test]
        public void TestAskedAgainAfterARefresh()
        {
            AddUntilStep("asked once", () => requests == 1);
            AddStep("refresh", () => hearts.Refresh());
            AddUntilStep("asked again", () => requests == 2);
        }

        private static APIDailyTasks dailyTasks() => new APIDailyTasks
        {
            ResetsAt = DateTimeOffset.Now.AddHours(3),
            CompletedCount = 2,
            DayGoal = 4,
            Tasks = new List<APIDailyTasks.DailyTask>
            {
                new APIDailyTasks.DailyTask { Slot = 0, Kind = @"take_first", Target = 1, Progress = 1, Completed = true },
                new APIDailyTasks.DailyTask { Slot = 1, Kind = @"one_miss", Target = 1 },
                new APIDailyTasks.DailyTask { Slot = 2, Kind = @"rank_s", Target = 1, Progress = 1, Completed = true },
                new APIDailyTasks.DailyTask { Slot = 3, Kind = @"gain_ranked_score", Target = 5_000_000, Progress = 2_100_000 },
                new APIDailyTasks.DailyTask { Slot = 4, Kind = @"new_map", Target = 1 },
            },
        };

        private static APISupporterStatus status(int heartCount, int fullDays)
        {
            var monday = DateTime.UtcNow.Date.AddDays(-(((int)DateTime.UtcNow.DayOfWeek + 6) % 7));

            return new APISupporterStatus
            {
                Hearts = heartCount,
                Active = true,
                SupporterUntil = DateTimeOffset.UtcNow.AddDays(12),
                SecondsLeft = 12 * 86400 - 60,
                Rewards = new List<int> { 0, 7, 14, 21, 28 },
                Week = new APISupporterStatus.SupporterWeek
                {
                    Start = monday.ToString(@"yyyy-MM-dd"),
                    EndsAt = new DateTimeOffset(monday.AddDays(7), TimeSpan.Zero),
                    Today = monday.AddDays(4).ToString(@"yyyy-MM-dd"),
                    FullDays = fullDays,
                    Days = Enumerable.Range(0, 7).Select(i => new APISupporterStatus.SupporterDay
                    {
                        Day = monday.AddDays(i).ToString(@"yyyy-MM-dd"),
                        Complete = i >= 1 && i <= fullDays,
                    }).ToList(),
                    StillPossible = true,
                },
                IfKept = new APISupporterStatus.SupporterOutcome { Hearts = heartCount + 1, DaysAdded = 28 },
                IfMissed = new APISupporterStatus.SupporterOutcome { Hearts = heartCount - 2 },
            };
        }
    }
}
