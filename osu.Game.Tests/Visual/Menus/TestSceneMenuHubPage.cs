// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Configuration;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Online;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Online.Rooms;
using osu.Game.Overlays.Settings.Sections.UserInterface;
using osu.Game.Overlays.Toolbar;
using osu.Game.Scoring;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Menu.Hub;
using osu.Game.Screens.Select.SmartPicks;
using osu.Game.Tests.Visual.Metadata;
using osu.Game.Tests.Visual.SongSelect;
using osu.Game.Users;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestSceneMenuHubPage : OsuManualInputManagerTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private MenuHubPage page = null!;
        private TestMetadataClient metadataClient = null!;
        private ScoreSummaryProvider scoreProvider = null!;
        private WeeklyReportProvider reportProvider = null!;
        private ScosuEventProvider eventProvider = null!;
        private HubBar bar = null!;

        private TestSceneSmartPicksOverlay.TestSession smartPicks = null!;
        private TestSceneSmartPicksOverlay.TestDownloader downloader = null!;

        private Room? openedRoom;

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private FrameworkConfigManager frameworkConfig { get; set; } = null!;

        private static string lastMonday()
        {
            var today = DateTime.UtcNow.Date;
            return today.AddDays(-(((int)today.DayOfWeek + 6) % 7) - 7).ToString("yyyy-MM-dd");
        }

        [SetUpSteps]
        public void SetUpSteps()
        {
            // Logged in for real: a test that logged out leaves a guest behind, who isn't counted online.
            AddStep("log in", () =>
            {
                dummyAPI.Login(@"user", @"password");
                dummyAPI.AuthenticateSecondFactor(@"abcdefgh");
            });
            AddUntilStep("online", () => dummyAPI.State.Value == APIState.Online);
            AddStep("rank by stable score", () => dummyAPI.Endpoints.RanksByStableScore = true);
            AddStep("forget opened room", () => openedRoom = null);
            AddStep("show everything", () =>
            {
                foreach (var setting in MenuElementsSettings.ALL)
                    config.SetValue(setting, true);
            });
        }

        [TearDownSteps]
        public void TearDownSteps()
        {
            AddStep("reset server kind", () => dummyAPI.Endpoints.RanksByStableScore = false);
            AddStep("clear friends", () => dummyAPI.LocalUserState.Friends.Clear());
        }

        // Text flows split their text into one sprite per word, so the sprites are joined back before looking.
        private bool shows(string text) => string.Concat(this.ChildrenOfType<OsuSpriteText>().Where(t => t.IsPresent).Select(t => t.Text.ToString())).Contains(text);

        private bool tileShows<T>(string text) where T : HubTile
            => string.Concat(this.ChildrenOfType<T>().Single().ChildrenOfType<OsuSpriteText>().Where(t => t.IsPresent).Select(t => t.Text.ToString())).Contains(text);

        private bool barShows(string text) => string.Concat(bar.ChildrenOfType<OsuSpriteText>().Where(t => t.IsPresent).Select(t => t.Text.ToString())).Contains(text);

        private void createPage() => AddStep("create page", () =>
        {
            metadataClient = new TestMetadataClient();
            scoreProvider = new ScoreSummaryProvider();
            reportProvider = new WeeklyReportProvider();
            eventProvider = new ScosuEventProvider();
            var userLookupCache = new UserLookupCache();
            downloader = new TestSceneSmartPicksOverlay.TestDownloader(beatmaps, API);

            Children = new Drawable[]
            {
                metadataClient,
                scoreProvider,
                reportProvider,
                eventProvider,
                userLookupCache,
                new DependencyProvidingContainer
                {
                    CachedDependencies = new (Type, object)[] { (typeof(BeatmapModelDownloader), downloader) },
                    Child = smartPicks = new TestSceneSmartPicksOverlay.TestSession(),
                },
                new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[]
                    {
                        (typeof(MetadataClient), metadataClient),
                        (typeof(ScoreSummaryProvider), scoreProvider),
                        (typeof(WeeklyReportProvider), reportProvider),
                        (typeof(ScosuEventProvider), eventProvider),
                        (typeof(UserLookupCache), userLookupCache),
                        (typeof(SmartPicksSession), smartPicks),
                    },
                    Child = new OsuContextMenuContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = new Drawable[]
                        {
                            // As in the menu: the page is drawn behind the bar.
                            new ToolbarServerStatus
                            {
                                RelativeSizeAxes = Axes.None,
                                Height = 32,
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                            },
                            page = new MenuHubPage
                            {
                                OnDailyChallenge = room => openedRoom = room,
                            },
                            bar = new HubBar
                            {
                                Anchor = Anchor.BottomCentre,
                                Origin = Anchor.BottomCentre,
                            },
                        },
                    },
                },
            };

            page.Show();
            bar.Show();
        });

        [Test]
        public void TestTilesShowData()
        {
            bool eventAvailable = true;

            AddStep("respond", () => dummyAPI.HandleRequest = request =>
            {
                switch (request)
                {
                    case GetScoreSummaryRequest summary:
                        summary.TriggerSuccess(new APIScoreSummary
                        {
                            Today = new APIScoreSummary.Period { RankedScore = 4_812_330, PlayCount = 23, RankStart = 45 },
                            Week = new APIScoreSummary.Period { RankedScore = 18_204_112, PlayCount = 97 },
                            History = new APIScoreSummary.TotalScoreHistory
                            {
                                TotalScore = 12_487_236_519,
                                Daily = Enumerable.Range(0, 30)
                                                  .Select(i => new APIScoreSummary.DailyTotal { Day = DateTime.UtcNow.Date.AddDays(-29 + i), Score = 2_000_000 })
                                                  .ToList(),
                            },
                            Rank = 41,
                            Next = new APIScoreSummary.NextRank { Rank = 40, UserId = 7, Username = "PlayerY", RankedScoreNeeded = 1_203_442 },
                        });
                        return true;

                    case GetWeeklyReportsRequest reports:
                        reports.TriggerSuccess(new List<APIWeeklyReport>
                        {
                            new APIWeeklyReport
                            {
                                WeekStart = lastMonday(),
                                HubMetrics = new APIWeeklyReport.Metrics { Plays = 38, PersonalBests = 5, MainMode = "osu", RankChange = 12 },
                                Highlights = new List<APIWeeklyReport.Highlight>
                                {
                                    new APIWeeklyReport.Highlight { Measure = "ranked_score", Change = "improved", Value = 4_200_000, Before = 1_000_000 },
                                },
                            },
                        });
                        return true;

                    case GetScosuEventRequest ev:
                        ev.TriggerSuccess(new GetScosuEventRequest.CurrentEvent
                        {
                            Event = eventAvailable ? new APIScosuEvent
                            {
                                Title = "Advent Rush 2026",
                                Tagline = "Five weeks of snow and ranked score.",
                                Status = ScosuEventStatus.Upcoming,
                                StartsAt = DateTimeOffset.Now.AddDays(7).AddHours(5),
                                EndsAt = DateTimeOffset.Now.AddDays(40),
                                Objectives = new List<APIScosuEvent.Objective> { new APIScosuEvent.Objective { Label = "Gain 200M", TargetText = "200M" } },
                            } : null,
                        });
                        return true;

                    case GetUserRequest user:
                        user.TriggerSuccess(new APIUser
                        {
                            Id = user.Lookup == null ? 1 : int.Parse(user.Lookup),
                            Statistics = new UserStatistics
                            {
                                PlayCount = 1234,
                                Accuracy = 98.45,
                                CountryRank = 12,
                                GradesCount = new UserStatistics.Grades { SS = 5, S = 20, A = 30 },
                                RankHistory = new APIRankHistory { Mode = "osu", Data = Enumerable.Range(0, 60).Select(i => 100 - i).ToArray() },
                            },
                            MonthlyPlayCounts = new[]
                            {
                                new APIUserHistoryCount { Date = DateTime.Today.AddMonths(-1), Count = 200 },
                                new APIUserHistoryCount { Date = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), Count = 321 },
                            },
                            Achievements = new[] { new APIUserAchievement { ID = 1, AchievedAt = DateTimeOffset.Now.AddDays(-3) } },
                        });
                        return true;

                    case GetUserScoresRequest scores:
                        scores.TriggerSuccess(new List<SoloScoreInfo>
                        {
                            new SoloScoreInfo
                            {
                                BeatmapID = 77,
                                ScosuPersonalBest = true,
                                TotalScore = 1_234_567,
                                Accuracy = 0.9876,
                                PP = 345.6,
                                Rank = ScoreRank.S,
                                Beatmap = new APIBeatmap
                                {
                                    DifficultyName = "Another",
                                    BeatmapSet = new APIBeatmapSet { Title = "Best Song", Artist = "Someone" },
                                },
                            },
                        });
                        return true;

                    case GetNewsRequest news:
                        news.TriggerSuccess(new GetNewsResponse
                        {
                            NewsPosts = new[] { new APINewsPost { Title = "Welcome to scosu", Slug = "welcome", PublishedAt = DateTimeOffset.Now.AddDays(-2) } },
                        });
                        return true;

                    case GetDailyTasksRequest tasks:
                        tasks.TriggerSuccess(new APIDailyTasks
                        {
                            ResetsAt = DateTimeOffset.Now.AddHours(3),
                            CompletedCount = 1,
                            Tasks = new List<APIDailyTasks.DailyTask>
                            {
                                new APIDailyTasks.DailyTask { Kind = "take_first", Target = 1, Progress = 1, Completed = true },
                                new APIDailyTasks.DailyTask { Kind = "one_miss", Target = 1 },
                                new APIDailyTasks.DailyTask { Kind = "rank_s", Target = 1 },
                                new APIDailyTasks.DailyTask { Kind = "new_map", Target = 1 },
                                new APIDailyTasks.DailyTask { Kind = "modded_pass", Target = 1 },
                            },
                        });
                        return true;

                    case GetSupporterStatusRequest supporter:
                        supporter.TriggerSuccess(new APISupporterStatus
                        {
                            Hearts = 3,
                            Active = true,
                            SupporterUntil = DateTimeOffset.UtcNow.AddDays(12),
                            SecondsLeft = 12 * 86400 - 60,
                            Rewards = new List<int> { 0, 7, 14, 21, 28 },
                            Week = new APISupporterStatus.SupporterWeek { FullDays = 4, Secured = true, StillPossible = true },
                        });
                        return true;

                    case LookupUsersRequest lookup:
                        lookup.TriggerSuccess(new GetUsersResponse
                        {
                            Users = lookup.UserIds.Select(id => new APIUser { Id = id, Username = id == 3003 ? "Three" : $"Player{id}" }).ToList(),
                        });
                        return true;

                    case GetRoomRequest room:
                        room.TriggerSuccess(new Room
                        {
                            RoomID = room.RoomId,
                            Name = "Daily challenge",
                            EndDate = DateTimeOffset.Now.AddHours(6),
                            Playlist = new[]
                            {
                                new PlaylistItem(new APIBeatmap
                                {
                                    DifficultyName = "Insane",
                                    StarRating = 5.4,
                                    BeatmapSet = new APIBeatmapSet { Title = "Innocent Sorrow", Artist = "abingdon boys school" },
                                }),
                            },
                        });
                        return true;
                }

                return false;
            });

            AddStep("friends", () =>
            {
                dummyAPI.LocalUserState.Friends.Clear();
                dummyAPI.LocalUserState.Friends.Add(new APIRelation { TargetID = 3001, TargetUser = new APIUser { Id = 3001, Username = "One" } });
                dummyAPI.LocalUserState.Friends.Add(new APIRelation { TargetID = 3002, TargetUser = new APIUser { Id = 3002, Username = "Two" } });
            });

            createPage();

            AddStep("friend online", () => metadataClient.FriendPresenceUpdated(3001, new UserPresence
            {
                Status = UserStatus.Online,
                Activity = new UserActivity.InLobby { RoomID = 42, RoomName = "Chill room" },
            }));
            AddStep("other player online", () => metadataClient.UserPresenceUpdated(3003, new UserPresence { Status = UserStatus.Online }));
            AddStep("daily challenge starts", () => metadataClient.DailyChallengeUpdated(new DailyChallengeInfo { RoomID = 1234 }));

            AddUntilStep("score shown", () => tileShows<HubScoreTile>("12,487,236,519") && tileShows<HubScoreTile>("+14,000,000"));
            AddUntilStep("best play shown", () => tileShows<HubBestTile>("Best Song") && tileShows<HubBestTile>("Another") && tileShows<HubBestTile>("98.76%"));
            AddUntilStep("medals shown", () => tileShows<HubMedalsTile>("1") && tileShows<HubMedalsTile>("medals"));
            AddStep("show 30 days of score history", () =>
            {
                var button = this.ChildrenOfType<HubScoreTile>().Single().ChildrenOfType<HubTileButton>()
                                 .Single(b => b.ChildrenOfType<OsuSpriteText>().Single().Text.ToString() == "30 days");
                InputManager.MoveMouseTo(button);
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("30 day gain", () => tileShows<HubScoreTile>("+60,000,000"));
            AddUntilStep("event shown", () => shows("Advent Rush 2026") && shows("Gain 200M"));
            AddAssert("event tile in the grid", () => this.ChildrenOfType<HubEventTile>().Single().Parent!.Alpha, () => Is.EqualTo(1));
            AddAssert("progress occupies one third of the grid", () => this.ChildrenOfType<HubProgressTile>().Single().Parent!.Width, () => Is.EqualTo(1f / 3));
            AddUntilStep("daily challenge shown", () => shows("Innocent Sorrow") && shows("Insane"));
            // The cover fades from dark under the text (left) to visible (right).
            AddAssert("daily cover faded", () => this.ChildrenOfType<HubDailyTile>().Single().ChildrenOfType<Box>()
                                                     .Any(b => b.Colour.TopLeft.SRGB.A > 0.9f && b.Colour.TopRight.SRGB.A < 0.5f));
            AddUntilStep("friends shown", () => tileShows<HubFriendsTile>("1 of 2 online") && tileShows<HubFriendsTile>("Chill room") && tileShows<HubFriendsTile>("Join"));
            AddUntilStep("report shown", () => tileShows<HubReportTile>("Read weekly report") && tileShows<HubReportTile>("4.2M") && tileShows<HubReportTile>("+12"));
            AddAssert("report tile in the grid", () => this.ChildrenOfType<HubReportTile>().Single().Parent!.Alpha, () => Is.EqualTo(1));
            AddUntilStep("news shown", () => shows("Welcome to scosu"));
            AddUntilStep("online count", () => tileShows<HubOnlineTile>("2 online"));
            AddUntilStep("player listed", () => tileShows<HubOnlineTile>("YOU"));
            AddUntilStep("other player listed", () => tileShows<HubOnlineTile>("Three"));
            AddAssert("two columns", () => this.ChildrenOfType<HubOnlineTile.OnlineRow>().All(r => r.Width == 0.5f));
            AddUntilStep("supporter hearts in their own tile", () => tileShows<HubSupporterTile>("Week kept") && tileShows<HubSupporterTile>("12 days left"));
            foreach (string language in new[] { @"es", @"pt-BR", @"de" })
            {
                AddStep($"set language to {language}", () => frameworkConfig.SetValue(FrameworkSetting.Locale, language));
                AddUntilStep("heading fits", () =>
                {
                    var heading = this.ChildrenOfType<HubSupporterTile>().Single().ChildrenOfType<Container>().First(c => c.Count == 2 && c.All(d => d is OsuSpriteText)).Children.Cast<OsuSpriteText>().Select(t => t.ScreenSpaceDrawQuad.AABBFloat).ToArray();
                    return heading[0].Right < heading[1].Left;
                });
            }

            AddStep("reset language", () => frameworkConfig.SetValue(FrameworkSetting.Locale, string.Empty));
            AddUntilStep("back in English", () => tileShows<HubSupporterTile>("12 days left"));
            AddUntilStep("all five tasks fit", () =>
            {
                var tile = this.ChildrenOfType<HubTasksTile>().Single();
                var rows = tile.ChildrenOfType<DailyTaskRow>().ToArray();
                return rows.Length == 5 && rows.All(row => row.ScreenSpaceDrawQuad.BottomLeft.Y <= tile.ScreenSpaceDrawQuad.BottomLeft.Y);
            });
            AddAssert("not under the tasks", () => !this.ChildrenOfType<HubTasksTile>().Single().ChildrenOfType<SupporterHeartsRow>().Any());

            AddUntilStep("profile stats shown", () => tileShows<HubProgressTile>("1,234") && tileShows<HubProgressTile>("98.45%") && tileShows<HubProgressTile>("#12"));
            AddUntilStep("recent plays shown", () => tileShows<HubProgressTile>("Best Song") && tileShows<HubProgressTile>("98.76%") && tileShows<HubProgressTile>("Personal best")
                                                      && tileShows<HubProgressTile>(1_234_567.ToString("N0")));
            AddAssert("online roster shortcut", () => tileShows<HubOnlineTile>("Browse online players"));
            AddAssert("recent play uses its beatmap cover", () => this.ChildrenOfType<HubProgressTile>().Single()
                .ChildrenOfType<UpdateableOnlineBeatmapSetCover>().Single().OnlineInfo is APIBeatmapSet { Title: "Best Song" });

            AddUntilStep("bar shows today", () => barShows("+4,812,330") && barShows("PlayerY"));
            AddUntilStep("bar shows event and friends", () => barShows("Advent Rush 2026") && barShows("starts in") && barShows("1 of 2 online"));

            AddUntilStep("page settled", () => page.ChildrenOfType<HubDailyTile>().Single().Alpha, () => Is.EqualTo(1));
            AddStep("click daily challenge", () =>
            {
                InputManager.MoveMouseTo(page.ChildrenOfType<HubDailyTile>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("challenge opened", () => openedRoom?.RoomID, () => Is.EqualTo(1234));

            AddStep("event disappears", () =>
            {
                eventAvailable = false;
                eventProvider.Refresh();
            });
            AddUntilStep("event card left out", () => this.ChildrenOfType<HubEventTile>().Single().Parent!.Alpha, () => Is.Zero);
            AddAssert("progress takes two rows of its column", () => this.ChildrenOfType<HubProgressTile>().Single().Parent!.Size,
                () => Is.EqualTo(new Vector2(1f / 3, 2f / 4)));
        }

        [Test]
        public void TestNoEventGivesItsRoomToProgress()
        {
            AddStep("clear friends", () => dummyAPI.LocalUserState.Friends.Clear());
            AddStep("respond without an event or score history", () => dummyAPI.HandleRequest = request =>
            {
                switch (request)
                {
                    case GetScosuEventRequest ev:
                        ev.TriggerSuccess(new GetScosuEventRequest.CurrentEvent());
                        return true;

                    case GetWeeklyReportsRequest reports:
                        reports.TriggerSuccess(new List<APIWeeklyReport>());
                        return true;

                    case GetNewsRequest news:
                        news.TriggerSuccess(new GetNewsResponse { NewsPosts = Array.Empty<APINewsPost>() });
                        return true;

                    case GetScoreSummaryRequest score:
                        score.TriggerSuccess(new APIScoreSummary { Week = new APIScoreSummary.Period { RankedScore = 123_456 } });
                        return true;

                    case GetUserScoresRequest scores:
                        scores.TriggerSuccess(Enumerable.Range(1, 10).Select(id => new SoloScoreInfo { BeatmapID = id }).ToList());
                        return true;

                    case GetUserRequest user:
                        user.TriggerSuccess(new APIUser
                        {
                            Id = dummyAPI.LocalUser.Value.Id,
                            Statistics = new UserStatistics { TotalScore = 2_500_000, RankedScore = 1_750_000 },
                        });
                        return true;
                }

                return false;
            });

            createPage();

            AddUntilStep("progress spans two rows", () => this.ChildrenOfType<HubProgressTile>().Single().Parent!.Height, () => Is.EqualTo(2f / 4).Within(0.001f));
            AddUntilStep("progress shows more than two plays", () =>
                this.ChildrenOfType<HubProgressTile>().Single().ChildrenOfType<HubScrollContainer>().SingleOrDefault()?.DrawHeight,
                () => Is.GreaterThan(3 * 36f));
            AddAssert("event card left out", () => this.ChildrenOfType<HubEventTile>().Single().Parent!.Alpha, () => Is.Zero);
            // Neither the daily tasks nor the supporter hearts are available here: the daily challenge and the news take their room.
            AddUntilStep("score, progress and friends across the top, best play and medals at the bottom", () =>
            {
                var cells = shownTiles().Select(tile => tile.Parent!).ToArray();
                return cells.GroupBy(cell => cell.Y).OrderBy(row => row.Key).Select(row => row.Count()).SequenceEqual(new[] { 3, 2, 2, 2 })
                       && this.ChildrenOfType<HubScoreTile>().Single().Parent!.X == 0
                       && this.ChildrenOfType<HubFriendsTile>().Single().Parent!.X > 0.6f;
            });
            AddUntilStep("empty friends card", () => tileShows<HubFriendsTile>("No friends added yet"));
            AddUntilStep("empty report card", () => tileShows<HubReportTile>("No weekly report yet"));
            AddUntilStep("empty news card", () => tileShows<HubNewsTile>("No news right now"));
            AddUntilStep("ranked score fills the score history fallback", () =>
                tileShows<HubScoreTile>("2,500,000") && tileShows<HubScoreTile>("1,750,000") && tileShows<HubScoreTile>("+123,456"));
        }

        private HubTile[] shownTiles() => page.ChildrenOfType<HubTile>().Where(tile => tile.Parent!.Alpha > 0).ToArray();

        /// <summary>
        /// Every cell of the 6x4 grid is covered by exactly one shown tile.
        /// </summary>
        private bool gridIsFull()
        {
            int[] covered = new int[6 * 4];

            foreach (var cell in shownTiles().Select(tile => tile.Parent!))
            {
                int column = (int)Math.Round(cell.X * 6), row = (int)Math.Round(cell.Y * 4);

                for (int x = 0; x < (int)Math.Round(cell.Width * 6); x++)
                {
                    for (int y = 0; y < (int)Math.Round(cell.Height * 4); y++)
                        covered[(row + y) * 6 + column + x]++;
                }
            }

            return covered.All(count => count == 1);
        }

        [Test]
        public void TestEmptyTilesLeaveTheirRoom([Values] bool withEvent, [Values] bool hasFriends, [Values] bool hasReport, [Values] bool hasTasks, [Values] bool hasSupporter)
        {
            AddStep("friends", () =>
            {
                dummyAPI.LocalUserState.Friends.Clear();
                if (hasFriends)
                    dummyAPI.LocalUserState.Friends.Add(new APIRelation { TargetID = 3001, TargetUser = new APIUser { Id = 3001, Username = "One" } });
            });
            AddStep("respond", () => dummyAPI.HandleRequest = request => respondPartly(request, withEvent, hasReport, hasTasks, hasSupporter, picks: 8));
            createPage();

            bool picksWanted = !hasFriends || !hasReport;

            AddUntilStep("event settled", () => this.ChildrenOfType<HubEventTile>().Single().Parent!.Alpha, () => Is.EqualTo(withEvent ? 1 : 0));
            AddUntilStep("only tiles with something to show", () => shownTiles().Select(tile => tile.GetType()).ToHashSet(), () => Is.EquivalentTo(new[]
            {
                (typeof(HubScoreTile), true), (typeof(HubOnlineTile), true), (typeof(HubProgressTile), true), (typeof(HubDailyTile), true),
                (typeof(HubNewsTile), true), (typeof(HubBestTile), true), (typeof(HubMedalsTile), true),
                (typeof(HubEventTile), withEvent), (typeof(HubFriendsTile), hasFriends), (typeof(HubReportTile), hasReport),
                (typeof(HubTasksTile), hasTasks), (typeof(HubSupporterTile), hasSupporter), (typeof(HubSmartPickTile), picksWanted),
            }.Where(t => t.Item2).Select(t => t.Item1)));
            AddAssert("no holes and no overlaps", gridIsFull);

            if (picksWanted)
                AddUntilStep("pick shown", () => tileShows<HubSmartPickTile>("Pick 1") && tileShows<HubSmartPickTile>("+3.10M"));

            if (!hasFriends && !hasReport)
            {
                AddUntilStep("several picks listed", () => this.ChildrenOfType<HubSmartPickTile.PickRow>().Count(row => row.IsPresent), () => Is.GreaterThan(2));
                AddAssert("only whole rows", () =>
                {
                    var tile = this.ChildrenOfType<HubSmartPickTile>().Single();
                    return this.ChildrenOfType<HubSmartPickTile.PickRow>().Where(row => row.IsPresent)
                               .All(row => row.ScreenSpaceDrawQuad.BottomLeft.Y <= tile.ScreenSpaceDrawQuad.BottomLeft.Y);
                });
            }
        }

        [Test]
        public void TestSmartPickDownloadsInPlace()
        {
            HubSmartPickTile.PickRow row() => this.ChildrenOfType<HubSmartPickTile.PickRow>().First();

            AddStep("clear friends", () => dummyAPI.LocalUserState.Friends.Clear());
            AddStep("respond", () => dummyAPI.HandleRequest = request => respondPartly(request, true, false, true, true, picks: 8));
            createPage();

            AddUntilStep("picks listed", () => tileShows<HubSmartPickTile>("Pick 1") && this.ChildrenOfType<HubSmartPickTile.PickRow>().Any());
            AddStep("click the first", () => row().TriggerClick());
            AddUntilStep("its map downloads", () => downloader.Requested.Select(s => s.OnlineID).SequenceEqual(new[] { 1 }));
            AddStep("half way", () => downloader.Get(1).SetProgress(0.5f));
            AddUntilStep("progress shown", () => tileShows<HubSmartPickTile>("50%"));
            AddStep("installed", () => smartPicks.Install(1));
            AddUntilStep("gain shown again", () => !tileShows<HubSmartPickTile>("50%") && tileShows<HubSmartPickTile>("+3.10M"));
        }

        [Test]
        public void TestNoSmartPicksKeepsEmptyTiles()
        {
            AddStep("clear friends", () => dummyAPI.LocalUserState.Friends.Clear());
            AddStep("respond without picks", () => dummyAPI.HandleRequest = request => respondPartly(request, true, false, true, true, picks: 0));
            createPage();

            AddUntilStep("friends and report still there", () => tileShows<HubFriendsTile>("No friends added yet") && tileShows<HubReportTile>("No weekly report yet")
                                                                 && this.ChildrenOfType<HubFriendsTile>().Single().Parent!.Alpha == 1
                                                                 && this.ChildrenOfType<HubReportTile>().Single().Parent!.Alpha == 1);
            AddUntilStep("picks left out", () => this.ChildrenOfType<HubSmartPickTile>().Single().Parent!.Alpha, () => Is.Zero);
            AddAssert("no holes and no overlaps", gridIsFull);

            AddStep("add a friend", () => dummyAPI.LocalUserState.Friends.Add(new APIRelation { TargetID = 3001, TargetUser = new APIUser { Id = 3001, Username = "One" } }));
            AddUntilStep("friends listed", () => tileShows<HubFriendsTile>("0 of 1 online"));
        }

        private bool respondPartly(APIRequest request, bool withEvent, bool hasReport, bool hasTasks, bool hasSupporter, int picks)
        {
            switch (request)
            {
                case GetScosuEventRequest ev:
                    ev.TriggerSuccess(new GetScosuEventRequest.CurrentEvent
                    {
                        Event = withEvent ? new APIScosuEvent { Title = "Advent Rush 2026", Status = ScosuEventStatus.Live, EndsAt = DateTimeOffset.Now.AddDays(4) } : null,
                    });
                    return true;

                case GetWeeklyReportsRequest reports:
                    reports.TriggerSuccess(hasReport ? new List<APIWeeklyReport> { new APIWeeklyReport { WeekStart = lastMonday() } } : new List<APIWeeklyReport>());
                    return true;

                case GetDailyTasksRequest tasks when hasTasks:
                    tasks.TriggerSuccess(new APIDailyTasks { Tasks = new List<APIDailyTasks.DailyTask> { new APIDailyTasks.DailyTask { Kind = "one_miss", Target = 1 } } });
                    return true;

                case GetSupporterStatusRequest supporter when hasSupporter:
                    supporter.TriggerSuccess(new APISupporterStatus { Hearts = 2, Rewards = new List<int> { 0, 7, 14, 21, 28 }, Week = new APISupporterStatus.SupporterWeek { StillPossible = true } });
                    return true;

                case GetSmartPicksRequest smartPicks:
                    smartPicks.TriggerSuccess(new APISmartPicksResponse
                    {
                        Picks = Enumerable.Range(1, picks).Select(i => new APISmartPick
                        {
                            BeatmapId = i,
                            BeatmapSetId = i,
                            Title = $"Pick {i}",
                            Artist = "Someone",
                            Difficulty = "Extra",
                            Stars = 5.5,
                            LengthSeconds = 90,
                            EstimatedGain = 3_000_000 + i * 100_000,
                            Explanation = "You missed once near the end.",
                            Kind = "almost_fc",
                        }).ToList(),
                    });
                    return true;
            }

            return false;
        }

        private static readonly (OsuSetting setting, Type tile)[] tile_settings =
        {
            (OsuSetting.ScosuHubShowScore, typeof(HubScoreTile)),
            (OsuSetting.ScosuHubShowFriends, typeof(HubFriendsTile)),
            (OsuSetting.ScosuHubShowEvent, typeof(HubEventTile)),
            (OsuSetting.ScosuHubShowOnline, typeof(HubOnlineTile)),
            (OsuSetting.ScosuHubShowProgress, typeof(HubProgressTile)),
            (OsuSetting.ScosuHubShowReport, typeof(HubReportTile)),
            (OsuSetting.ScosuHubShowDailyChallenge, typeof(HubDailyTile)),
            (OsuSetting.ScosuHubShowTasks, typeof(HubTasksTile)),
            (OsuSetting.ScosuHubShowSupporter, typeof(HubSupporterTile)),
            (OsuSetting.ScosuHubShowNews, typeof(HubNewsTile)),
            (OsuSetting.ScosuHubShowBestPlay, typeof(HubBestTile)),
            (OsuSetting.ScosuHubShowMedals, typeof(HubMedalsTile)),
            (OsuSetting.ScosuHubShowSmartPicks, typeof(HubSmartPickTile)),
        };

        [Test]
        public void TestTilesHiddenInSettings()
        {
            AddStep("a friend", () =>
            {
                dummyAPI.LocalUserState.Friends.Clear();
                dummyAPI.LocalUserState.Friends.Add(new APIRelation { TargetID = 3001, TargetUser = new APIUser { Id = 3001, Username = "One" } });
            });
            AddStep("respond", () => dummyAPI.HandleRequest = request => respondPartly(request, true, true, true, true, picks: 8));
            createPage();
            AddUntilStep("everything but smart picks", () => shownTiles().Length, () => Is.EqualTo(12));

            foreach (var (setting, tile) in tile_settings.Where(t => t.tile != typeof(HubSmartPickTile)))
            {
                AddStep($"hide {tile.Name}", () => config.SetValue(setting, false));
                AddUntilStep("left out", () => shownTiles().All(t => t.GetType() != tile));
                AddAssert("no holes and no overlaps", rowsAreFull);
                AddStep("show it again", () => config.SetValue(setting, true));
                AddUntilStep("back", () => shownTiles().Length, () => Is.EqualTo(12));
            }

            foreach (var (setting, tile) in tile_settings)
            {
                AddStep($"also hide {tile.Name}", () => config.SetValue(setting, false));
                AddUntilStep("left out", () => shownTiles().All(t => t.GetType() != tile));
                AddAssert("no holes and no overlaps", rowsAreFull);
            }

            AddAssert("no tile left", () => shownTiles(), () => Is.Empty);
            AddAssert("says where to get them back", () => shows("Choose what the hub shows"));

            AddStep("show one", () => config.SetValue(OsuSetting.ScosuHubShowMedals, true));
            AddAssert("alone on its row", () => shownTiles().Single().Parent!.Width, () => Is.EqualTo(1).Within(0.001f));
        }

        [Test]
        public void TestBarPiecesHiddenInSettings()
        {
            AddStep("respond", () => dummyAPI.HandleRequest = request => respondPartly(request, true, true, true, true, picks: 0));
            createPage();
            AddUntilStep("event in the bar", () => eventInBar());
            AddStep("hide it", () => config.SetValue(OsuSetting.ScosuMenuShowBarEvent, false));
            AddUntilStep("gone", () => !eventInBar());
            AddStep("show it", () => config.SetValue(OsuSetting.ScosuMenuShowBarEvent, true));
            AddUntilStep("back", () => eventInBar());

            // The piece as a whole is hidden, with its text still in it.
            bool eventInBar()
            {
                Drawable? drawable = bar.ChildrenOfType<OsuSpriteText>().FirstOrDefault(t => t.Text.ToString() == "Advent Rush 2026");

                while (drawable != null && drawable != bar && drawable.IsPresent)
                    drawable = drawable.Parent;

                return drawable == bar;
            }
        }

        /// <summary>
        /// Each row in use is covered from side to side, by tiles that don't overlap.
        /// </summary>
        private bool rowsAreFull()
        {
            var cells = shownTiles().Select(tile => tile.Parent!).ToArray();
            float[] edges = cells.SelectMany(c => new[] { c.Y, c.Y + c.Height }).OrderBy(y => y).ToArray();

            for (int i = 0; i + 1 < edges.Length; i++)
            {
                float middle = (edges[i] + edges[i + 1]) / 2;

                if (edges[i + 1] - edges[i] < 0.01f)
                    continue;

                float x = 0;

                foreach (var cell in cells.Where(c => c.Y < middle && c.Y + c.Height > middle).OrderBy(c => c.X))
                {
                    if (Math.Abs(cell.X - x) > 0.001f)
                        return false;

                    x += cell.Width;
                }

                if (Math.Abs(x - 1) > 0.001f)
                    return false;
            }

            return true;
        }

        [Test]
        public void TestPlaceholdersWhenLoggedOut()
        {
            AddStep("log out", () => dummyAPI.Logout());
            AddStep("no answers", () => dummyAPI.HandleRequest = _ => false);
            createPage();

            AddUntilStep("score placeholder", () => shows("Log in to see your score"));
            AddUntilStep("event placeholder", () => tileShows<HubEventTile>("There is no event right now."));
            AddUntilStep("daily challenge placeholder", () => shows("No daily challenge today"));
            AddUntilStep("friends placeholder", () => shows("Log in to see your friends"));
            AddUntilStep("report placeholder", () => tileShows<HubReportTile>("Log in to see your weekly report"));
            AddUntilStep("news placeholder", () => shows("No news right now"));
            AddAssert("bar has no friends line", () => !barShows("of 2 online"));

            AddStep("hide bar", () => bar.Hide());
            AddUntilStep("bar hidden", () => bar.Alpha, () => Is.Zero);
            AddStep("close page", () => page.Hide());
            AddUntilStep("panel invisible when closed", () => page.ChildrenOfType<Container>().First(c => c.Y > 0.99f || c.Alpha == 0).Alpha, () => Is.Zero);
        }

        [Test]
        public void TestOnlineCountInToolbar()
        {
            createPage();

            // The toolbar shows how many players are online: the bar doesn't repeat it.
            AddStep("other player online", () => metadataClient.UserPresenceUpdated(3001, new UserPresence { Status = UserStatus.Online }));
            AddUntilStep("count in toolbar", () => this.ChildrenOfType<ToolbarServerStatus>().Single().ChildrenOfType<OsuSpriteText>()
                                                      .Any(t => t.IsPresent && t.Text.ToString() == ToolbarServerStatus.FormatOnlineLabel(
                                                          ToolbarServerStatus.CountOnline(1, false, dummyAPI.LocalUser.Value.OnlineID))));
            AddAssert("no online count in the bar", () => !barShows("1 online"));
        }
    }
}
