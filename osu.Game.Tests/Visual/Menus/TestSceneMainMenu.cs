// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings.Sections.UserInterface;
using osu.Game.Screens.Backgrounds;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Menu.Hub;
using osu.Game.Screens.Ranking;
using osu.Game.Screens.Select;
using osu.Game.Tests.Resources;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestSceneMainMenu : OsuGameTestScene
    {
        private OnlineMenuBanner onlineMenuBanner => Game.ChildrenOfType<OnlineMenuBanner>().Single();

        [Test]
        public void TestVolumeControlViaScroll()
        {
            AddUntilStep("wait for volume overlay loaded", () => Game.ChildrenOfType<VolumeOverlay>().Single().IsLoaded);
            AddStep("reset volume", () => Audio.Volume.Value = 1);

            AddStep("mouse in centre", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.Centre));

            AddRepeatStep("scroll down", () => InputManager.ScrollVerticalBy(-10), 5);
            AddAssert("volume lowered down", () => Audio.Volume.Value < 1);
            AddRepeatStep("scroll up", () => InputManager.ScrollVerticalBy(10), 5);
            AddAssert("volume raised up", () => Audio.Volume.Value == 1);
        }

        [Test]
        public void TestOnlineMenuBannerTrusted()
        {
            AddStep("don't fetch online content", () => onlineMenuBanner.FetchOnlineContent = false);
            AddStep("disable return to top on idle", () => Game.ChildrenOfType<ButtonSystem>().Single().ReturnToTopOnIdle = false);
            AddStep("set online content", () => onlineMenuBanner.Current.Value = new APIMenuContent
            {
                Images = new[]
                {
                    new APIMenuImage
                    {
                        Image = @"https://assets.ppy.sh/main-menu/project-loved-2@2x.png",
                        Url = $@"{API.Endpoints.WebsiteUrl}/home/news/2023-12-21-project-loved-december-2023",
                    }
                }
            });
            AddAssert("system title not visible", () => onlineMenuBanner.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddStep("enter menu", () => InputManager.Key(Key.Enter));
            AddUntilStep("system title visible", () => onlineMenuBanner.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddUntilStep("image loaded", () => onlineMenuBanner.ChildrenOfType<OnlineMenuBanner.MenuImage>().FirstOrDefault()?.IsLoaded, () => Is.True);

            AddStep("click banner", () =>
            {
                InputManager.MoveMouseTo(onlineMenuBanner);
                InputManager.Click(MouseButton.Left);
            });

            // Might not catch every occurrence due to async nature, but works in manual testing and saves annoying test setup.
            AddAssert("no dialog", () => Game.ChildrenOfType<DialogOverlay>().SingleOrDefault()?.CurrentDialog == null);
        }

        [Test]
        public void TestOnlineMenuBannerUntrustedDomain()
        {
            AddStep("don't fetch online content", () => onlineMenuBanner.FetchOnlineContent = false);
            AddStep("disable return to top on idle", () => Game.ChildrenOfType<ButtonSystem>().Single().ReturnToTopOnIdle = false);
            AddStep("set online content", () => onlineMenuBanner.Current.Value = new APIMenuContent
            {
                Images = new[]
                {
                    new APIMenuImage
                    {
                        Image = @"https://assets.ppy.sh/main-menu/project-loved-2@2x.png",
                        Url = @"https://google.com",
                    }
                }
            });
            AddAssert("system title not visible", () => onlineMenuBanner.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddStep("enter menu", () => InputManager.Key(Key.Enter));
            AddUntilStep("system title visible", () => onlineMenuBanner.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddUntilStep("image loaded", () => onlineMenuBanner.ChildrenOfType<OnlineMenuBanner.MenuImage>().FirstOrDefault()?.IsLoaded, () => Is.True);

            AddStep("click banner", () =>
            {
                InputManager.MoveMouseTo(onlineMenuBanner);
                InputManager.Click(MouseButton.Left);
            });

            AddUntilStep("wait for dialog", () => Game.ChildrenOfType<DialogOverlay>().SingleOrDefault()?.CurrentDialog != null);
        }

        [Test]
        public void TestHub()
        {
            MenuHubPage hub() => Game.ChildrenOfType<MenuHubPage>().Single();
            HubBar bar() => Game.ChildrenOfType<HubBar>().Single();
            HubDock dock() => Game.ChildrenOfType<HubDock>().Single();
            ScoreSummaryDisplay score() => Game.ChildrenOfType<ScoreSummaryDisplay>().Single();
            ButtonSystem buttons() => Game.ChildrenOfType<ButtonSystem>().Single();

            AddStep("disable return to top on idle", () => buttons().ReturnToTopOnIdle = false);

            // The test game opens with the band out.
            AddStep("go to the logo", () => buttons().State = ButtonSystemState.Initial);
            AddAssert("no bar on the logo", () => bar().State.Value, () => Is.EqualTo(Visibility.Hidden));

            // Any key on the logo brings the band out (osu! does this), and Tab must not also open the hub then.
            AddStep("press tab on the logo", () => InputManager.Key(Key.Tab));
            AddAssert("band out", () => buttons().State, () => Is.EqualTo(ButtonSystemState.TopLevel));
            AddAssert("hub not opened by that key", () => hub().State.Value, () => Is.EqualTo(Visibility.Hidden));

            AddStep("enter menu", () => buttons().State = ButtonSystemState.TopLevel);
            AddAssert("bar shown with the band", () => bar().State.Value, () => Is.EqualTo(Visibility.Visible));

            AddStep("press tab", () => InputManager.Key(Key.Tab));
            AddAssert("hub open", () => hub().State.Value, () => Is.EqualTo(Visibility.Visible));
            AddAssert("bar stays", () => bar().State.Value, () => Is.EqualTo(Visibility.Visible));
            AddAssert("band docked", () => dock().State.Value, () => Is.EqualTo(Visibility.Visible));
            AddUntilStep("background darker on the hub", () => Game.ChildrenOfType<BackgroundScreenDefault>().Single().Colour.TopLeft.SRGB.R, () => Is.LessThan(0.45f));
            AddUntilStep("first screen scrolled away", () => score().Parent!.Y, () => Is.EqualTo(-1));

            AddStep("press escape", () => InputManager.Key(Key.Escape));
            AddAssert("hub closed", () => hub().State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("band still out", () => buttons().State, () => Is.EqualTo(ButtonSystemState.TopLevel));
            AddAssert("band undocked", () => dock().State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddUntilStep("first screen back", () => score().Parent!.Y, () => Is.EqualTo(0));
            AddUntilStep("background lighter again", () => Game.ChildrenOfType<BackgroundScreenDefault>().Single().Colour.TopLeft.SRGB.R, () => Is.GreaterThan(0.7f));

            AddStep("press H", () => InputManager.Key(Key.H));
            AddAssert("hub open", () => hub().State.Value, () => Is.EqualTo(Visibility.Visible));

            AddStep("open play's options", () => buttons().State = ButtonSystemState.Play);
            AddAssert("hub stays open with the band", () => hub().State.Value, () => Is.EqualTo(Visibility.Visible));

            AddStep("go back to the logo", () => buttons().State = ButtonSystemState.Initial);
            AddAssert("hub closed with the band", () => hub().State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("band undocked with it", () => dock().State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("bar hidden with the band", () => bar().State.Value, () => Is.EqualTo(Visibility.Hidden));
        }

        [Test]
        public void TestElementsHiddenInSettings()
        {
            ButtonSystem buttons() => Game.ChildrenOfType<ButtonSystem>().Single();
            T element<T>() where T : Drawable => Game.ChildrenOfType<T>().Single();

            AddStep("disable return to top on idle", () => buttons().ReturnToTopOnIdle = false);
            AddStep("enter menu", () => buttons().State = ButtonSystemState.TopLevel);
            assertShown(true);
            AddUntilStep("hint shown", () => element<HubHint>().Alpha, () => Is.EqualTo(1));

            AddStep("hide everything", () => setAll(false));
            assertShown(false);
            AddUntilStep("hint hidden", () => element<HubHint>().Alpha, () => Is.Zero);
            AddAssert("chat hidden", () => !element<MenuChatCard>().IsPresent || element<MenuChatCard>().DrawHeight == 0 || element<MenuChatCard>().ChildrenOfType<MenuChatCard.ResizeHandle>().All(h => !h.IsPresent));

            AddStep("go to the logo and back", () =>
            {
                buttons().State = ButtonSystemState.Initial;
                buttons().State = ButtonSystemState.TopLevel;
            });
            assertShown(false);

            AddStep("open song select", () => Game.ScreenStack.Push(new SoloSongSelect()));
            AddUntilStep("song select open", () => Game.ScreenStack.CurrentScreen is SoloSongSelect { IsLoaded: true });
            AddStep("show everything from there", () => setAll(true));
            assertShown(false);

            AddStep("back to the menu", () => Game.ScreenStack.Exit());
            AddUntilStep("menu back", () => Game.ScreenStack.CurrentScreen is MainMenu);
            assertShown(true);

            AddStep("go to the logo", () => buttons().State = ButtonSystemState.Initial);
            assertShown(false);

            void setAll(bool shown)
            {
                foreach (var setting in MenuElementsSettings.ALL)
                    Game.LocalConfig.SetValue(setting, shown);
            }

            void assertShown(bool shown) => AddUntilStep(shown ? "all shown" : "all hidden", () => new VisibilityContainer[]
            {
                element<OnlineMenuBanner>(), element<EventMenuCard>(), element<WeeklyReportMenuCard>(), element<ScoreSummaryDisplay>(), element<HubBar>(),
            }.Select(e => e.State.Value), () => Is.All.EqualTo(shown ? Visibility.Visible : Visibility.Hidden));
        }

        /// <summary>
        /// The cards of the top corners start empty (without a size) at the screen's very edge.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TestTopCards(bool loggedInOnTheLogo)
        {
            ButtonSystem buttons() => Game.ChildrenOfType<ButtonSystem>().Single();
            DummyAPIAccess api = null!;

            AddStep("disable return to top on idle", () => buttons().ReturnToTopOnIdle = false);
            AddStep("go to the logo", () => buttons().State = ButtonSystemState.Initial);
            AddStep("set up the server", () =>
            {
                api = (DummyAPIAccess)API;
                api.Endpoints.RanksByStableScore = true;
                Game.LocalConfig.SetValue(OsuSetting.ScosuSeenWeeklyReport, string.Empty);
                TestSceneBriefingMenuCard.ForgetBriefings();
                api.HandleRequest = request =>
                {
                    switch (request)
                    {
                        case GetBriefingRequest briefing:
                            briefing.TriggerSuccess(new APIBriefing { GlobalRank = new APIBriefing.RankChange { Before = 20, Now = 15 } });
                            return true;

                        case GetWeeklyReportsRequest reports:
                            reports.TriggerSuccess(new List<APIWeeklyReport> { new APIWeeklyReport { WeekStart = DateTime.UtcNow.AddDays(-7).ToString("yyyy-MM-dd") } });
                            return true;

                        case GetDailyTasksRequest tasks:
                            tasks.TriggerSuccess(new APIDailyTasks
                            {
                                ResetsAt = DateTimeOffset.Now.AddHours(3),
                                Tasks = Enumerable.Range(0, 4).Select(i => new APIDailyTasks.DailyTask { Slot = i, Kind = "rank_s", Target = 1 }).ToList(),
                            });
                            return true;
                    }

                    return false;
                };
                api.Logout();
            });

            if (!loggedInOnTheLogo)
                AddStep("enter menu", () => buttons().State = ButtonSystemState.TopLevel);

            AddStep("log in", () =>
            {
                api.Login("PlayerX", "password");
                api.AuthenticateSecondFactor("abcdefgh");
            });
            AddWaitStep("wait", 5);

            if (loggedInOnTheLogo)
                AddStep("enter menu", () => buttons().State = ButtonSystemState.TopLevel);

            assertShown<WeeklyReportMenuCard>();
            assertShown<BriefingMenuCard>();
            AddUntilStep("chat stays below the cards", () => Game.ChildrenOfType<MenuChatCard>().Single().ScreenSpaceDrawQuad.TopLeft.Y,
                () => Is.GreaterThanOrEqualTo(Game.ChildrenOfType<BriefingMenuCard>().Single().ScreenSpaceDrawQuad.BottomLeft.Y));
            AddAssert("cards above the buttons", () => new CornerCard[] { Game.ChildrenOfType<BriefingMenuCard>().Single(), Game.ChildrenOfType<WeeklyReportMenuCard>().Single() }.Max(c => c.ScreenSpaceDrawQuad.BottomLeft.Y),
                () => Is.LessThanOrEqualTo(Game.ChildrenOfType<ButtonArea>().Single().Flow.Parent!.ScreenSpaceDrawQuad.TopLeft.Y));
            AddStep("hide the card in the settings", () => Game.LocalConfig.SetValue(OsuSetting.ScosuMenuShowBriefing, false));
            AddUntilStep("card hidden", () => Game.ChildrenOfType<BriefingMenuCard>().Single().IsPresent, () => Is.False);
            AddStep("show it again", () => Game.LocalConfig.SetValue(OsuSetting.ScosuMenuShowBriefing, true));
            assertShown<BriefingMenuCard>();
            AddStep("reset server kind", () => api.Endpoints.RanksByStableScore = false);

            void assertShown<T>() where T : CornerCard => AddUntilStep($"{typeof(T).Name} shown", () =>
            {
                var card = Game.ChildrenOfType<T>().Single();
                return $"{card.State.Value} content {card.ChildrenOfType<Container>().First(c => c != card).Alpha:0.0} card {card.Alpha:0.0} size {card.DrawSize} at {card.ScreenSpaceDrawQuad.TopRight} of {Game.ScreenSpaceDrawQuad.TopRight}";
            }, () => Does.StartWith("Visible content 1").And.Contain("card 1"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestOpenHubPlay(bool retry)
        {
            SoloScoreInfo play = null!;

            AddStep("import online beatmap", () =>
            {
                var importedSet = Game.BeatmapManager.Import(new ImportTask(TestResources.GetTestBeatmapForImport())).GetResultSafely();
                var beatmap = importedSet!.Value.Beatmaps.First(b => b.OnlineID > 0);
                play = SoloScoreInfo.ForSubmission(TestResources.CreateTestScoreInfo(beatmap));
                play.User = API.LocalUser.Value;
                play.BeatmapID = beatmap.OnlineID;
                play.RulesetID = beatmap.Ruleset.OnlineID;
                play.Mods = new[] { new APIMod { Acronym = @"HD" } };
                Game.LocalConfig.SetValue(OsuSetting.UseResultsV2, false);
            });

            AddStep("open recent play", () => Game.OpenHubPlay(play, retry));
            AddUntilStep("destination opened", () => retry
                ? Game.ScreenStack.CurrentScreen is SoloSongSelect { IsLoaded: true }
                : Game.ScreenStack.CurrentScreen is SoloResultsScreen { IsLoaded: true });
            AddAssert("exact difficulty selected", () => Game.Beatmap.Value.BeatmapInfo.OnlineID, () => Is.EqualTo(play.BeatmapID));

            if (retry)
                AddAssert("mods restored", () => Game.SelectedMods.Value.Select(mod => mod.Acronym).Contains(@"HD"));
        }

        [Test]
        public void TestHintOpensTheHub()
        {
            MenuHubPage hub() => Game.ChildrenOfType<MenuHubPage>().Single();
            ButtonSystem buttons() => Game.ChildrenOfType<ButtonSystem>().Single();

            AddStep("disable return to top on idle", () => buttons().ReturnToTopOnIdle = false);
            AddStep("enter menu", () => buttons().State = ButtonSystemState.TopLevel);
            AddUntilStep("hint shown", () => hint().Alpha, () => Is.EqualTo(1));

            AddStep("click the hint", () =>
            {
                // On the text itself: the hint's margin (which keeps it above the bar) isn't part of it.
                InputManager.MoveMouseTo(hint().ScreenSpaceDrawQuad.Centre);
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("hub open", () => hub().State.Value, () => Is.EqualTo(Visibility.Visible));

            HubHint hint() => Game.ChildrenOfType<HubHint>().Single();
        }

        [Test]
        public void TestDockGoesBackUp()
        {
            MenuHubPage hub() => Game.ChildrenOfType<MenuHubPage>().Single();
            HubDock.DockButton backUp() => Game.ChildrenOfType<HubDock.DockButton>().Single(b => b.Item.Text == MenuHubStrings.BackUp);
            ButtonSystem buttons() => Game.ChildrenOfType<ButtonSystem>().Single();

            AddStep("disable return to top on idle", () => buttons().ReturnToTopOnIdle = false);
            AddStep("enter menu", () => buttons().State = ButtonSystemState.TopLevel);
            AddStep("press tab", () => InputManager.Key(Key.Tab));
            AddUntilStep("dock shown", () => backUp().IsPresent);

            AddStep("click back up", () =>
            {
                InputManager.MoveMouseTo(backUp());
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("hub closed", () => hub().State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("band still out", () => buttons().State, () => Is.EqualTo(ButtonSystemState.TopLevel));
        }

        [Test]
        public void TestHubOpensWithTheWheel()
        {
            MenuHubPage hub() => Game.ChildrenOfType<MenuHubPage>().Single();
            ButtonSystem buttons() => Game.ChildrenOfType<ButtonSystem>().Single();

            AddStep("disable return to top on idle", () => buttons().ReturnToTopOnIdle = false);
            AddStep("enter menu", () => buttons().State = ButtonSystemState.TopLevel);

            // Above the band, away from the cards.
            AddStep("mouse to an empty spot", () => InputManager.MoveMouseTo(Game.ScreenSpaceDrawQuad.TopLeft + Game.ScreenSpaceDrawQuad.Size * new Vector2(0.6f, 0.15f)));

            AddStep("scroll down", () => InputManager.ScrollVerticalBy(-1));
            AddAssert("hub open", () => hub().State.Value, () => Is.EqualTo(Visibility.Visible));

            AddStep("scroll up", () => InputManager.ScrollVerticalBy(1));
            AddAssert("hub closed", () => hub().State.Value, () => Is.EqualTo(Visibility.Hidden));
        }
    }
}
