// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Graphics.Containers;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Osu;
using osu.Game.Screens.Menu;
using osu.Game.Users;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Menus
{
    /// <summary>
    /// scosu: the main menu's permanent card: ranks, score and what changed, and today's tasks, which open and close under their line.
    /// </summary>
    public partial class TestSceneBriefingMenuCard : OsuManualInputManagerTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private BriefingMenuCard card = null!;
        private StatisticsProvider statistics = null!;

        private APIBriefing? briefing;
        private APIDailyTasks? tasks;
        private int briefingRequests;

        private Container content => card.ChildrenOfType<Container>().First(c => c != card);

        private Drawable tasksRow => card.ChildrenOfType<OsuClickableContainer>().Last(r => r.GetType().Name == "BriefingRow");

        private Drawable taskList => card.ChildrenOfType<Container>().Single(c => c.GetType().Name == "TaskList");

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("set up the server", () =>
            {
                briefing = new APIBriefing
                {
                    Since = DateTimeOffset.Now.AddDays(-1),
                    GlobalRank = new APIBriefing.RankChange { Before = 20, Now = 15 },
                    RankedScore = new APIBriefing.ScoreChange { Before = 1_000_000, Now = 1_000_000 },
                };
                tasks = board(false);
                briefingRequests = 0;

                dummyAPI.Endpoints.RanksByStableScore = true;
                dummyAPI.HandleRequest = request =>
                {
                    switch (request)
                    {
                        case GetBriefingRequest briefingRequest:
                            briefingRequests++;
                            respond(briefingRequest, briefing);
                            return true;

                        case GetDailyTasksRequest tasksRequest:
                            respond(tasksRequest, tasks);
                            return true;
                    }

                    return false;
                };

                static void respond<T>(APIRequest<T> request, T? answer) where T : class
                {
                    if (answer != null)
                        request.TriggerSuccess(answer);
                    else
                        request.TriggerFailure(new InvalidOperationException());
                }
            });
            AddStep("log in", login);
            AddStep("select osu!", () => Ruleset.Value = new OsuRuleset().RulesetInfo);
            AddStep("forget the briefings given", ForgetBriefings);
        }

        [TearDownSteps]
        public void TearDownSteps()
        {
            AddStep("reset server kind", () => dummyAPI.Endpoints.RanksByStableScore = false);
        }

        [Test]
        public void TestTasksOpenAndClose()
        {
            createCard();

            // Open from the start.
            AddUntilStep("tasks listed", () => taskList.ChildrenOfType<DailyTaskRow>().Count(), () => Is.EqualTo(2));
            AddUntilStep("list open", () => taskList.DrawHeight, () => Is.GreaterThan(40));

            clickTasks();
            AddUntilStep("list closed", () => taskList.DrawHeight, () => Is.LessThan(1));

            AddStep("return to the menu", () => card.Refresh());
            AddWaitStep("wait", 3);
            AddAssert("list still closed", () => taskList.DrawHeight, () => Is.LessThan(1));

            clickTasks();
            AddUntilStep("list open again", () => taskList.DrawHeight, () => Is.GreaterThan(40));
        }

        /// <summary>
        /// Opening the list again while it is still closing crashed the game (2026.1125.2).
        /// </summary>
        [Test]
        public void TestTogglingQuickly()
        {
            createCard();
            AddWaitStep("let it open", 5);

            // Closed and opened again twice, each before the last transition ended: open from the start, so it ends open.
            for (int i = 0; i < 4; i++)
                clickTasks();

            AddWaitStep("let the transitions run", 10);
            AddUntilStep("list open", () => taskList.DrawHeight, () => Is.GreaterThan(40));
        }

        [Test]
        public void TestShownWhenNothingChanged()
        {
            AddStep("nothing changed", () => briefing!.GlobalRank!.Before = 15);
            createCard();
            assertLine("Global rank #15");
            assertLine("1M ranked score");
            assertLine("Daily tasks: 1/2 done, day streak 3");
        }

        [Test]
        public void TestFollowsPlays()
        {
            createCard();
            assertLine("Global rank #15 (+5)");
            assertLine("Last played", true);

            AddStep("finish the tasks in a play", () =>
            {
                tasks = board(true);
                statistics.Set(new UserStatistics { GlobalRank = 15, RankedScore = 1_000_000, PlayCount = 10 });
                statistics.Set(new UserStatistics { GlobalRank = 12, RankedScore = 3_400_000, PlayCount = 11 });
            });
            assertLine("Global rank #12 (+8)");
            assertLine("3.4M ranked score (+2.4M)");
            assertLine("Daily tasks: 2/2 done, day streak 3");
            AddAssert("last played gone", () => !lines().Any(l => l.StartsWith("Last played", StringComparison.Ordinal)));
            AddAssert("one session started", () => briefingRequests, () => Is.EqualTo(1));
        }

        /// <summary>
        /// A play that isn't in the play count can still finish a task.
        /// </summary>
        [Test]
        public void TestFollowsPlaysOutsideThePlayCount()
        {
            createCard();
            assertLine("Daily tasks: 1/2 done, day streak 3");
            AddStep("finish the tasks, same play count", () =>
            {
                tasks = board(true);
                statistics.Set(new UserStatistics { GlobalRank = 15, RankedScore = 1_000_000, PlayCount = 10 });
                statistics.Set(new UserStatistics { GlobalRank = 15, RankedScore = 1_000_000, PlayCount = 10 });
            });
            assertLine("Daily tasks: 2/2 done, day streak 3");
        }

        [Test]
        public void TestRefreshesWhileOpen()
        {
            createCard();
            assertLine("Daily tasks: 1/2 done, day streak 3");
            AddStep("finish the tasks on another computer", () => tasks = board(true));
            AddWaitStep("wait", 3);
            assertLine("Daily tasks: 1/2 done, day streak 3");
            AddStep("ten minutes pass", () =>
                typeof(BriefingMenuCard).GetField("lastTasksRequest", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(card, card.Time.Current - 10 * 60 * 1000 - 1));
            assertLine("Daily tasks: 2/2 done, day streak 3");
        }

        [Test]
        public void TestNewDay()
        {
            AddStep("the day is about to end", () => tasks!.ResetsAt = DateTimeOffset.Now.AddSeconds(-1));
            createCard();
            assertLine("Daily tasks: 1/2 done, day streak 3");
            AddStep("new tasks", () =>
            {
                tasks = board(false);
                tasks.Tasks[0].Completed = false;
                typeof(BriefingMenuCard).GetField("lastTasksRequest", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(card, -1000000d);
            });
            assertLine("Daily tasks: 0/2 done, day streak 3");
        }

        [Test]
        public void TestServerProblems()
        {
            AddStep("nothing answers", () =>
            {
                briefing = null;
                tasks = null;
            });
            createCard();
            assertLine("Daily tasks aren't available right now");

            AddStep("server is back", () =>
            {
                briefing = new APIBriefing { GlobalRank = new APIBriefing.RankChange { Before = 20, Now = 15 } };
                tasks = board(false);
                card.Refresh();
            });
            assertLine("Global rank #15 (+5)");
            assertLine("Daily tasks: 1/2 done, day streak 3");

            AddStep("tasks fail again", () =>
            {
                tasks = null;
                card.Refresh();
            });
            AddWaitStep("wait", 3);
            assertLine("Daily tasks: 1/2 done, day streak 3");
        }

        [Test]
        public void TestOnlyWhileLoggedIn()
        {
            createCard();
            AddUntilStep("card shown", () => content.Alpha, () => Is.EqualTo(1));
            AddStep("log out", () => dummyAPI.Logout());
            AddUntilStep("card hidden", () => content.Alpha, () => Is.Zero);
            AddStep("log in", login);
            AddUntilStep("card shown", () => content.Alpha, () => Is.EqualTo(1));
            AddAssert("same session", () => briefingRequests, () => Is.EqualTo(1));
        }

        /// <summary>
        /// Makes the card ask for the briefings again, as in a new game run.
        /// </summary>
        public static void ForgetBriefings() => ((IDictionary)typeof(BriefingMenuCard).GetField("briefings", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!).Clear();

        private void login()
        {
            dummyAPI.Login("PlayerX", "password");
            dummyAPI.AuthenticateSecondFactor("abcdefgh");
        }

        private static APIDailyTasks board(bool done) => new APIDailyTasks
        {
            ResetsAt = DateTimeOffset.Now.AddHours(3),
            Streaks = new APIDailyTasks.TaskStreaks { Daily = 3 },
            Tasks = new List<APIDailyTasks.DailyTask>
            {
                new APIDailyTasks.DailyTask { Kind = "take_first", Target = 1, Progress = 1, Completed = true },
                new APIDailyTasks.DailyTask { Kind = "one_miss", Target = 1, Completed = done },
            },
        };

        [Test]
        public void TestFoldsWithoutRoom()
        {
            float room = 1000;

            createCard();
            AddStep("limit the room", () => card.AvailableHeight = () => room);
            AddUntilStep("list open", () => taskList.DrawHeight, () => Is.GreaterThan(40));
            AddStep("little room", () => room = 180);
            AddUntilStep("list closed", () => taskList.DrawHeight, () => Is.LessThan(1));
            clickTasks();
            AddUntilStep("opened by the user", () => taskList.DrawHeight, () => Is.GreaterThan(40));
        }

        private void createCard()
        {
            AddStep("create card", () => Child = new DependencyProvidingContainer
            {
                RelativeSizeAxes = Axes.Both,
                CachedDependencies = new (Type, object)[] { (typeof(LocalUserStatisticsProvider), statistics = new StatisticsProvider()) },
                Child = card = new BriefingMenuCard
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                }.With(c => c.Show()),
            });
            AddUntilStep("card shown", () => content.Alpha, () => Is.EqualTo(1));
        }

        private IEnumerable<string> lines() => card.ChildrenOfType<OsuTextFlowContainer>().Select(f => string.Concat(f.ChildrenOfType<SpriteText>().Select(t => t.Text.ToString())).Trim())
                                                   .Concat(card.ChildrenOfType<SpriteText>().Select(t => t.Text.ToString()));

        private void assertLine(string text, bool start = false)
            => AddUntilStep($"says \"{text}\"", () => lines().Select(l => l.Replace(" ", "")).ToList(),
                () => start ? Has.Some.StartsWith(text.Replace(" ", "")) : Has.Some.EqualTo(text.Replace(" ", "")));

        private void clickTasks() => AddStep("click the tasks line", () =>
        {
            InputManager.MoveMouseTo(tasksRow);
            InputManager.Click(MouseButton.Left);
        });

        private partial class StatisticsProvider : LocalUserStatisticsProvider
        {
            public void Set(UserStatistics statistics) => UpdateStatistics(statistics, new OsuRuleset().RulesetInfo);
        }
    }
}
