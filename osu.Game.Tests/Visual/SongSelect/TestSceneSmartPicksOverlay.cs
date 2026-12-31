// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Graphics.Containers;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Taiko;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Select.SmartPicks;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneSmartPicksOverlay : OsuManualInputManagerTestScene
    {
        private SmartPicksOverlay overlay = null!;
        private ScreenFooter footer = null!;

        private readonly List<GetSmartPicksRequest> requests = new List<GetSmartPicksRequest>();
        private APISmartPick? lastConfirmedPick;
        private TestSession session = null!;
        private TestDownloader downloader = null!;
        private readonly List<ReportSmartPicksUseRequest> reports = new List<ReportSmartPicksUseRequest>();

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("setup smart picks overlay", () =>
            {
                requests.Clear();
                lastConfirmedPick = null;

                var dummyApi = (DummyAPIAccess)API;
                dummyApi.HandleRequest = null;
                dummyApi.Endpoints.RanksByStableScore = true;
                dummyApi.Login(@"test", @"test");
                dummyApi.AuthenticateSecondFactor(@"abcdefgh");

                Clear();
                reports.Clear();

                downloader = new TestDownloader(beatmaps, API);
                Add(new DependencyProvidingContainer
                {
                    CachedDependencies = new (Type, object)[] { (typeof(BeatmapModelDownloader), downloader) },
                    Child = session = new TestSession(),
                });
                createOverlay();
            });
        }

        [Resolved]
        private BeatmapManager beatmaps { get; set; } = null!;

        private void createOverlay()
        {
            overlayContainer?.Expire();

            footer = new ScreenFooter();
            overlay = new SmartPicksOverlay
            {
                PickSelected = p => lastConfirmedPick = p,
            };

            overlay.Ruleset.Value = new OsuRuleset().RulesetInfo;
            overlay.Mods.Value = Array.Empty<Mod>();

            Add(overlayContainer = new DependencyProvidingContainer
            {
                RelativeSizeAxes = Axes.Both,
                CachedDependencies = new (Type, object)[] { (typeof(ScreenFooter), footer), (typeof(SmartPicksSession), session) },
                Children = new Drawable[]
                {
                    overlay,
                    footer,
                }
            });
        }

        private Drawable? overlayContainer;

        [Test]
        public void TestLoadNavigateAndConfirm()
        {
            AddStep("configure API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is GetSmartPicksRequest smartReq)
                    {
                        requests.Add(smartReq);
                        smartReq.TriggerSuccess(createSampleResponse());
                        return true;
                    }

                    return false;
                };
            });

            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("picks loaded", () => overlay.CurrentPicks.Count == 5);
            AddAssert("first pick selected", () => overlay.SelectedPick?.BeatmapId == 101);
            AddAssert("request used default params with no mods", () =>
                requests.Count == 1
                && requests[0].Ruleset == @"osu"
                && requests[0].Category == SmartPicksCategory.ForYou
                && requests[0].ModsQueryParameter == null);

            AddStep("press down arrow", () => InputManager.Key(Key.Down));
            AddAssert("second pick selected", () => overlay.SelectedPick?.BeatmapId == 102);

            AddStep("press up arrow twice (wraps to last)", () =>
            {
                InputManager.Key(Key.Up);
                InputManager.Key(Key.Up);
            });
            AddAssert("last pick selected", () => overlay.SelectedPick?.BeatmapId == 105);

            AddStep("select random pick", () => overlay.SelectRandom());
            AddAssert("random changed selection", () => overlay.SelectedPick != null && overlay.SelectedPick.BeatmapId != 105);

            AddStep("install the selected map", () => session.Install(overlay.SelectedPick!.BeatmapId));
            AddStep("press enter to confirm", () => InputManager.Key(Key.Enter));
            AddAssert("confirmed selected pick", () => lastConfirmedPick?.BeatmapId == overlay.SelectedPick?.BeatmapId);

            AddStep("press escape to close", () => InputManager.Key(Key.Escape));
            AddAssert("overlay hidden", () => overlay.State.Value == Visibility.Hidden);
        }

        [Test]
        public void TestCategoryFiltersAndStaleResponseIgnored()
        {
            GetSmartPicksRequest? firstReq = null;
            GetSmartPicksRequest? secondReq = null;

            AddStep("configure manual completion API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is GetSmartPicksRequest smartReq)
                    {
                        requests.Add(smartReq);

                        if (firstReq == null)
                            firstReq = smartReq;
                        else
                            secondReq = smartReq;

                        return true;
                    }

                    return false;
                };
            });

            AddStep("show overlay (starts ForYou)", () => overlay.Show());
            AddUntilStep("first request queued", () => firstReq != null);

            AddStep("switch to BestGains before ForYou completes", () => overlay.SelectCategory(SmartPicksCategory.BestGains));
            AddUntilStep("second request queued", () => secondReq != null);
            AddAssert("second request has best_gains", () => secondReq!.Category == SmartPicksCategory.BestGains);

            AddStep("complete second request first", () => secondReq!.TriggerSuccess(new APISmartPicksResponse
            {
                Picks = new List<APISmartPick>
                {
                    createPick(201, 2001, @"Best Gain Map", @"Unplayed", 0, 5_000_000),
                }
            }));

            AddUntilStep("best gains pick displayed", () => overlay.SelectedPick?.BeatmapId == 201);

            AddStep("complete stale first request", () => firstReq!.TriggerSuccess(createSampleResponse()));
            AddWaitStep("wait a few frames", 3);
            AddAssert("stale response was ignored", () => overlay.SelectedPick?.BeatmapId == 201 && overlay.CurrentPicks.Count == 1);
        }

        [Test]
        public void TestModsAndRulesetRefetch()
        {
            AddStep("configure API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is GetSmartPicksRequest smartReq)
                    {
                        requests.Add(smartReq);
                        smartReq.TriggerSuccess(createSampleResponse());
                        return true;
                    }

                    return false;
                };
            });

            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("initial request sent", () => requests.Count == 1);

            AddStep("apply HD + RX mods", () => overlay.Mods.Value = new Mod[] { new OsuModHidden(), new OsuModRelax() });
            AddUntilStep("second request sent with HD,RX", () =>
                requests.Count == 2 && requests[1].ModsQueryParameter == @"HD,RX");

            AddStep("switch ruleset to taiko and clear mods", () =>
            {
                overlay.Mods.Value = Array.Empty<Mod>();
                overlay.Ruleset.Value = new TaikoRuleset().RulesetInfo;
            });
            AddUntilStep("latest request is taiko with omitted mods", () =>
                requests.Last().Ruleset == @"taiko" && requests.Last().ModsQueryParameter == null);
        }

        [Test]
        public void TestModSettingChangesRefetchWithSettings()
        {
            OsuModDoubleTime doubleTime = null!;

            AddStep("configure API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is GetSmartPicksRequest smartReq)
                    {
                        requests.Add(smartReq);
                        smartReq.TriggerSuccess(createSampleResponse());
                        return true;
                    }

                    return false;
                };
            });

            AddStep("select DT", () => overlay.Mods.Value = new Mod[] { doubleTime = new OsuModDoubleTime() });
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("default DT sent as acronym", () => requests.Count == 1 && requests[0].ModsQueryParameter == @"DT");

            AddStep("drag speed through 1.3x to 1.2x", () =>
            {
                doubleTime.SpeedChange.Value = 1.3;
                doubleTime.SpeedChange.Value = 1.2;
            });
            AddUntilStep("one request with the final speed", () =>
                requests.Count == 2 && requests[1].ModsQueryParameter == @"[{""acronym"":""DT"",""settings"":{""speed_change"":1.2}}]");
            AddWaitStep("wait past the settle delay", 5);
            AddAssert("no extra request", () => requests.Count == 2);

            AddStep("hide overlay", () => overlay.Hide());
            AddStep("reset speed while hidden", () => doubleTime.SpeedChange.SetDefault());
            AddWaitStep("wait past the settle delay", 5);
            AddAssert("nothing sent while hidden", () => requests.Count == 2);
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("default DT requested again", () => requests.Count == 3 && requests[2].ModsQueryParameter == @"DT");
        }

        [Test]
        public void TestErrorRetryAndEmptyStates()
        {
            bool failNext = true;
            bool returnEmpty = false;

            AddStep("configure API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is GetSmartPicksRequest smartReq)
                    {
                        requests.Add(smartReq);

                        if (failNext)
                            smartReq.TriggerFailure(new InvalidOperationException(@"simulated error"));
                        else if (returnEmpty)
                            smartReq.TriggerSuccess(new APISmartPicksResponse { Picks = new List<APISmartPick>() });
                        else
                            smartReq.TriggerSuccess(createSampleResponse());

                        return true;
                    }

                    return false;
                };
            });

            AddStep("show overlay (fails)", () => overlay.Show());
            AddUntilStep("error state has no selection", () => requests.Count == 1 && !overlay.HasSelection.Value);

            AddStep("retry succeeds with empty list", () =>
            {
                failNext = false;
                returnEmpty = true;
                overlay.Retry();
            });
            AddUntilStep("empty list handled", () => requests.Count == 2 && overlay.CurrentPicks.Count == 0 && !overlay.HasSelection.Value);

            AddStep("retry succeeds with picks", () =>
            {
                returnEmpty = false;
                overlay.Retry();
            });
            AddUntilStep("picks restored", () => requests.Count == 3 && overlay.CurrentPicks.Count == 5 && overlay.HasSelection.Value);
        }

        [Test]
        public void TestSignInAndOutFromApiThreadWhileOpen()
        {
            AddStep("configure API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is GetSmartPicksRequest smartReq)
                    {
                        requests.Add(smartReq);
                        smartReq.TriggerSuccess(createSampleResponse());
                        return true;
                    }

                    return false;
                };
            });

            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("picks loaded", () => overlay.CurrentPicks.Count == 5);

            // The real API signs in and out from its own thread.
            AddStep("sign out from the API thread", () => Task.Run(() => ((DummyAPIAccess)API).Logout()).WaitSafely());
            AddUntilStep("picks cleared", () => overlay.CurrentPicks.Count == 0 && !overlay.HasSelection.Value);

            AddStep("sign in from the API thread", () => Task.Run(() => ((DummyAPIAccess)API).Login(@"test", @"test")).WaitSafely());
            AddUntilStep("picks loaded again", () => overlay.CurrentPicks.Count == 5);
        }

        [Test]
        public void TestRefusedSelectionShowsServerReasonWithoutRetry()
        {
            AddStep("configure API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is GetSmartPicksRequest smartReq)
                    {
                        requests.Add(smartReq);

                        if (smartReq.Mods.Contains(@"WU"))
                            smartReq.TriggerFailure(new APIException(@"mod `WU` is unranked: plays with it don't count for ranked score", null, HttpStatusCode.BadRequest));
                        else
                            smartReq.TriggerFailure(new APIException(@"Internal Server Error", null, HttpStatusCode.InternalServerError));

                        return true;
                    }

                    return false;
                };
            });

            AddStep("select an unranked mod", () => overlay.Mods.Value = new Mod[] { new ModWindUp() });
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("server's reason shown", () => requests.Count == 1 && overlay.StatusSubtitle.Contains(@"unranked"));
            AddAssert("no retry offered", () => !overlay.RetryAvailable);
            AddAssert("no selection", () => !overlay.HasSelection.Value);

            AddStep("explicit retry", () => overlay.Retry());
            AddUntilStep("only an explicit retry asks again", () => requests.Count == 2 && !overlay.RetryAvailable);

            AddStep("other failures keep the retry", () => overlay.Mods.Value = Array.Empty<Mod>());
            AddUntilStep("connection error shown", () => requests.Count == 3 && overlay.StatusTitle.Contains(@"Couldn't load"));
            AddAssert("retry offered", () => overlay.RetryAvailable);
        }

        [Test]
        public void TestLoggedOutDoesNotSendRequest()
        {
            AddStep("logout and configure API handler", () =>
            {
                ((DummyAPIAccess)API).Logout();
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is GetSmartPicksRequest smartReq)
                    {
                        requests.Add(smartReq);
                        return true;
                    }

                    return false;
                };
            });

            AddStep("show overlay", () => overlay.Show());
            AddWaitStep("wait a few frames", 3);
            AddAssert("no request sent while logged out", () => requests.Count == 0 && !overlay.HasSelection.Value);
        }

        /// <summary>
        /// Answers like a current server: 45 maps, 20 at a time, the best gains first.
        /// </summary>
        private void handleLikeCurrentServer() => ((DummyAPIAccess)API).HandleRequest = req =>
        {
            switch (req)
            {
                case GetSmartPicksRequest smartReq:
                    requests.Add(smartReq);
                    var left = Enumerable.Range(1, 45).Where(i => !smartReq.Exclude.Contains(i)).ToArray();
                    if (smartReq.Options.ContainsKey(@"min_stars"))
                        left = left.Where(i => i <= 3).ToArray();

                    smartReq.TriggerSuccess(new APISmartPicksResponse
                    {
                        Picks = left.Take(smartReq.Limit!.Value).Select(i =>
                        {
                            var pick = createPick(i, 1000 + i, $@"Song {i}", i % 3 == 0 ? @"One miss" : @"Fits your level", i % 3 == 0 ? 2_000_000 : 0, 40_000_000 - i * 700_000);
                            pick.LikelyGain = pick.EstimatedGain / 3;
                            return pick;
                        }).ToList(),
                        HasMore = left.Length > smartReq.Limit,
                    });
                    return true;

                case GetSmartPickGoalsRequest goalsReq:
                    goalsReq.TriggerSuccess(new APISmartPickGoals
                    {
                        Rank = 12,
                        Goals = new List<APISmartPickGoal>
                        {
                            new APISmartPickGoal { Rank = 11, Username = @"Next player", Needed = 20_000_000 },
                            new APISmartPickGoal { Rank = 10, Username = @"Tenth", Needed = 60_000_000 },
                        },
                    });
                    return true;

                case ReportSmartPicksUseRequest report:
                    reports.Add(report);
                    report.TriggerSuccess();
                    return true;
            }

            return false;
        };

        [Test]
        public void TestScrollingLoadsMore()
        {
            AddStep("configure API handler", handleLikeCurrentServer);
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("first page", () => overlay.CurrentPicks.Count >= 20);
            AddAssert("asked for a full page, leaving nothing out", () => requests[0].Limit == 20 && requests[0].ExcludeQueryParameter == null);
            AddStep("select the third", () => overlay.SelectIndex(2));

            AddUntilStep("scroll to the end", () =>
            {
                overlay.ChildrenOfType<OsuScrollContainer>().First(s => s.ChildrenOfType<SmartPickRow>().Any()).ScrollToEnd(false);
                return overlay.CurrentPicks.Count == 45;
            });
            AddAssert("each page left out the ones before", () => requests.Count == 3 && requests[1].Exclude.Count == 20 && requests[2].Exclude.Count == 40);
            AddAssert("no map twice", () => overlay.Rows.Select(r => r.Pick.BeatmapId).SequenceEqual(Enumerable.Range(1, 45)));
            AddAssert("that is all", () => !overlay.HasMore);
            AddAssert("selection kept", () => overlay.SelectedPick?.BeatmapId == 3);

            AddStep("press F5", () => InputManager.Key(Key.F5));
            AddUntilStep("loaded again from the top", () => overlay.CurrentPicks.Count < 45 && requests.Count >= 4 && requests[3].ExcludeQueryParameter == null);
        }

        [Test]
        public void TestServerFilters()
        {
            AddStep("configure API handler", handleLikeCurrentServer);
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("loaded", () => overlay.CurrentPicks.Count >= 20);
            AddStep("forget requests", () => requests.Clear());

            AddStep("click through star ranges", () =>
            {
                overlay.Filters.Set(c => c.Stars = SmartPickStarsFilter.Below3);
                overlay.Filters.Set(c => c.Stars = SmartPickStarsFilter.From3To4);
            });
            AddUntilStep("the matching maps", () => overlay.CurrentPicks.Count == 3);
            AddAssert("asked once, for the last range", () => requests.Count == 1 && requests[0].Options[@"min_stars"] == @"3" && requests[0].Options[@"max_stars"] == @"4");

            AddStep("only installed", () => overlay.Filters.Set(c => c.InstalledOnly = true));
            AddAssert("none are", () => overlay.CurrentPicks.Count == 0 && requests.Count == 1);
            AddStep("install one", () => session.Install(2));
            AddUntilStep("it shows up", () => overlay.CurrentPicks.Select(p => p.BeatmapId).SequenceEqual(new[] { 2 }));

            AddStep("reset", () => overlay.Filters.Reset());
            AddUntilStep("whole list back", () => overlay.CurrentPicks.Count >= 20);
            AddStep("sort by a column", () => overlay.ChildrenOfType<SmartPickTableHeader>().Single().SortRequested!(SmartPickSortMode.Longest));
            AddUntilStep("the server sorts", () => requests.Last().Options.TryGetValue(@"sort", out string? sort) && sort == @"longest");
        }

        [Test]
        public void TestDownloadInPlace()
        {
            AddStep("configure API handler", handleLikeCurrentServer);
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("loaded", () => overlay.CurrentPicks.Count >= 20);
            AddAssert("opening counted", () => reports.Single().Action == ReportSmartPicksUseRequest.OPEN);

            AddStep("click the second row's button", () => overlay.Rows[1].ChildrenOfType<SmartPickActionButton>().Single().TriggerClick());
            AddUntilStep("downloading", () => overlay.Rows[1].MapState.Download == SmartPickDownloadState.Downloading && downloader.Requested.Count == 1);
            AddAssert("list still open", () => overlay.State.Value == Visibility.Visible && lastConfirmedPick == null);
            AddAssert("download counted", () => reports.Count == 2 && reports[1].Action == ReportSmartPicksUseRequest.DOWNLOAD);
            AddStep("half way", () => downloader.Get(1002).SetProgress(0.5f));
            AddUntilStep("progress shown", () => overlay.Rows[1].MapState.Progress == 0.5f && overlay.SelectedMap.Value.Progress == 0.5f);

            AddStep("click again", () => overlay.Rows[1].ChildrenOfType<SmartPickActionButton>().Single().TriggerClick());
            AddAssert("no second download", () => downloader.Requested.Count == 1);

            AddStep("imported", () => session.Install(2));
            AddUntilStep("ready to play", () => overlay.SelectedMap.Value.IsInstalled);
            AddAssert("the difficulty to present is known", () => session.WasChosen(2) && !session.WasChosen(1));
            AddStep("click the button", () => overlay.Rows[1].ChildrenOfType<SmartPickActionButton>().Single().TriggerClick());
            AddAssert("selected", () => lastConfirmedPick?.BeatmapId == 2);

            AddStep("download one that fails", () =>
            {
                overlay.SelectIndex(0);
                InputManager.Key(Key.Enter);
            });
            AddUntilStep("started", () => downloader.Requested.Count == 2);
            AddStep("fail", () => downloader.Get(1001).Fail(new InvalidOperationException()));
            AddUntilStep("can be tried again", () => overlay.SelectedMap.Value.Download == SmartPickDownloadState.Failed && overlay.SelectedMap.Value.CanDownload);

            AddStep("download the missing from the top", () => overlay.DownloadTop());
            AddUntilStep("three at a time", () => downloader.Requested.Count == 5 && session.WaitingCount == 6);
            AddStep("cancel the waiting ones", () => session.CancelWaiting());
            AddUntilStep("none waiting", () => session.WaitingCount == 0);
        }

        [Test]
        public void TestListAndDownloadsOutliveSongSelect()
        {
            AddStep("configure API handler", handleLikeCurrentServer);
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("loaded", () => overlay.CurrentPicks.Count >= 20);
            AddStep("open the score farm", () => overlay.SelectCategory(SmartPicksCategory.BestGains));
            AddUntilStep("loaded", () => overlay.CurrentPicks.Count >= 20);
            AddStep("only unplayed", () => overlay.Filters.Set(c => c.Played = SmartPickPlayedFilter.Unplayed));
            AddUntilStep("loaded", () => requests.Last().Options.ContainsKey(@"played") && overlay.CurrentPicks.Count >= 20);
            AddStep("select the 15th and download it", () =>
            {
                overlay.SelectIndex(14);
                overlay.ConfirmSelected();
            });
            AddWaitStep("let it scroll", 5);
            AddStep("close", () => overlay.Hide());
            AddStep("forget requests", () => requests.Clear());

            AddStep("a new song select", () => createOverlay());
            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("same list", () => overlay.CurrentPicks.Count >= 20 && overlay.CurrentCategory == SmartPicksCategory.BestGains
                                                                             && overlay.Filters.Criteria.Played == SmartPickPlayedFilter.Unplayed);
            AddAssert("same map selected", () => overlay.SelectedIndex == 14);
            AddAssert("nothing loaded again", () => requests.All(r => r.Exclude.Count > 0));
            AddAssert("still downloading", () => overlay.SelectedMap.Value.Download == SmartPickDownloadState.Downloading);
        }

        [Test]
        public void TestScoreFarmGoals()
        {
            AddStep("configure API handler", handleLikeCurrentServer);
            AddStep("open the score farm", () =>
            {
                overlay.SelectCategory(SmartPicksCategory.BestGains);
                overlay.Show();
            });
            AddUntilStep("loaded", () => overlay.CurrentPicks.Count >= 20);
            AddAssert("ranked by likely gain", () => requests[0].Options[@"sort"] == @"gain" && requests[0].Options[@"basis"] == @"likely");
            AddUntilStep("next rank shown", () => overlay.GoalText.ToEnglish(), () => Is.EqualTo(@"You're #12  ·  20.00M to pass Next player (#11)"));
            AddStep("another category", () => overlay.SelectCategory(SmartPicksCategory.Unplayed));
            AddUntilStep("no goals", () => overlay.CurrentPicks.Count >= 20 && overlay.GoalText.ToEnglish() == string.Empty);
        }

        [Test]
        public void TestFilterSortHideAndSaveWithoutRefetching()
        {
            AddStep("configure API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    if (req is not GetSmartPicksRequest smartReq)
                        return false;

                    requests.Add(smartReq);
                    smartReq.TriggerSuccess(createSampleResponse());
                    return true;
                };
            });

            AddStep("show overlay", () => overlay.Show());
            AddUntilStep("picks loaded", () => overlay.CurrentPicks.Count == 5);
            AddStep("forget earlier saved and hidden picks", () =>
            {
                overlay.Filters.Reset();
                overlay.RestoreHidden();

                foreach (var pick in overlay.CurrentPicks.Where(p => overlay.Library.IsSaved(p.BeatmapId)).ToArray())
                    overlay.Library.ToggleSaved(pick);
            });

            AddStep("only unplayed", () => overlay.Filters.Set(c => c.Played = SmartPickPlayedFilter.Unplayed));
            AddAssert("unplayed picks in server order", () => overlay.CurrentPicks.Select(p => p.BeatmapId).SequenceEqual(new[] { 102, 105 }));
            AddAssert("first remaining pick selected", () => overlay.SelectedPick?.BeatmapId == 102);

            AddStep("sort by easiest", () => overlay.Filters.Set(c => c.Sort = SmartPickSortMode.Easiest));
            AddAssert("easiest first", () => overlay.CurrentPicks.Select(p => p.BeatmapId).SequenceEqual(new[] { 105, 102 }));
            AddAssert("selection follows the map", () => overlay.SelectedPick?.BeatmapId == 102);

            AddStep("reset filters", () => overlay.Filters.Reset());
            AddAssert("every pick back in server order", () => overlay.CurrentPicks.Select(p => p.BeatmapId).SequenceEqual(new[] { 101, 102, 103, 104, 105 }));
            AddAssert("selection kept", () => overlay.SelectedPick?.BeatmapId == 102);

            AddStep("type a search", () => overlay.Filters.SearchBox.Current.Value = @"moon");
            AddUntilStep("search applied after typing pauses", () => overlay.CurrentPicks.Count == 1 && overlay.SelectedPick?.BeatmapId == 104);

            AddStep("search for nothing", () => overlay.Filters.SearchBox.Current.Value = @"zzzz");
            AddUntilStep("says nothing matches", () => overlay.CurrentPicks.Count == 0 && overlay.StatusTitle == @"No maps match these filters");
            AddStep("reset filters", () => overlay.Filters.Reset());
            AddUntilStep("picks back", () => overlay.CurrentPicks.Count == 5 && overlay.Filters.SearchBox.Current.Value == string.Empty);

            AddStep("hide first pick", () =>
            {
                overlay.SelectIndex(0);
                overlay.HideSelected();
            });
            AddAssert("hidden pick left out", () => overlay.CurrentPicks.Count == 4 && overlay.CurrentPicks.All(p => p.BeatmapId != 101));
            AddAssert("library remembers it", () => overlay.Library.IsHidden(101) && overlay.Library.HiddenCount == 1);

            AddStep("save Snow Drive", () =>
            {
                overlay.SelectIndex(overlay.CurrentPicks.ToList().FindIndex(p => p.BeatmapId == 102));
                overlay.ToggleSavedSelected();
            });
            AddAssert("saved", () => overlay.Library.IsSaved(102));

            AddStep("show saved picks", () => overlay.ShowSaved());
            AddAssert("only the saved pick", () => overlay.ShowingSaved && overlay.CurrentPicks.Select(p => p.BeatmapId).SequenceEqual(new[] { 102 }));

            AddStep("back to recommendations", () => overlay.SelectCategory(SmartPicksCategory.ForYou));
            AddAssert("recommendations shown without hidden pick", () => !overlay.ShowingSaved && overlay.CurrentPicks.Count == 4);

            AddStep("restore hidden", () => overlay.RestoreHidden());
            AddAssert("every pick back", () => overlay.CurrentPicks.Count == 5 && overlay.Library.HiddenCount == 0);

            AddAssert("nothing refetched", () => requests.Count == 1);

            AddStep("unsave", () =>
            {
                overlay.SelectIndex(overlay.CurrentPicks.ToList().FindIndex(p => p.BeatmapId == 102));
                overlay.ToggleSavedSelected();
            });
            AddAssert("no longer saved", () => !overlay.Library.IsSaved(102));
        }

        private static APISmartPicksResponse createSampleResponse() => new APISmartPicksResponse
        {
            Picks = new List<APISmartPick>
            {
                createPick(101, 1001, @"Black Rover", @"One miss", 1_240_000, 2_480_000),
                createPick(102, 1002, @"Snow Drive", @"Unplayed", 0, 5_240_000),
                createPick(103, 1003, @"The Big Black", @"Push limit", 3_450_000, 4_250_000),
                createPick(104, 1004, @"Moonlight", @"One miss", 2_170_000, 3_860_000),
                createPick(105, 1005, @"Crimson Sky", @"Unplayed", 0, 3_120_000, stars: 4.2),
            }
        };

        private static APISmartPick createPick(int beatmapId, int beatmapSetId, string title, string reason, long bestScore, long targetScore, double stars = 5.64) => new APISmartPick
        {
            BeatmapId = beatmapId,
            BeatmapSetId = beatmapSetId,
            Title = title,
            Artist = @"Artist",
            Creator = @"Mapper",
            Difficulty = @"Extra",
            Status = @"ranked",
            Stars = stars,
            LengthSeconds = 89,
            BPM = 180.0,
            AR = 9.3,
            OD = 8.5,
            Reason = reason,
            Explanation = @"You missed once near the end. Holding combo adds significant ranked score.",
            BestScore = bestScore,
            TargetScore = targetScore,
            EstimatedGain = targetScore - bestScore,
            Accuracy = 98.2,
            Kind = bestScore == 0 ? @"discover" : reason == @"One miss" ? @"almost_fc" : @"improve",
            Tags = bestScore == 0 ? new List<string> { @"New to you", @"3 similar players", @"Your level" } : new List<string> { @"Almost FC", @"Long combo" },
            Combo = bestScore == 0 ? 0 : 640,
            MaxCombo = bestScore == 0 ? 0 : 712,
        };

        internal partial class TestSession : SmartPicksSession
        {
            private readonly HashSet<int> library = new HashSet<int>();

            public void Install(int beatmapId)
            {
                library.Add(beatmapId);
                RefreshInstalled();
            }

            protected override HashSet<int> FindInstalled(IReadOnlyCollection<int> ids) => ids.Where(library.Contains).ToHashSet();
        }

        internal class TestDownloader : BeatmapModelDownloader
        {
            public readonly List<IBeatmapSetInfo> Requested = new List<IBeatmapSetInfo>();

            public TestDownloader(BeatmapManager importer, IAPIProvider api)
                : base(importer, api)
            {
            }

            public override void Download(IBeatmapSetInfo model, bool isAutomaticDownload = false, bool? noVideoOverride = null)
            {
                Requested.Add(model);
                base.Download(new TestDownloadRequest(model), null);
            }

            public TestDownloadRequest Get(int setId) => (TestDownloadRequest)GetExistingDownload(new APIBeatmapSet { OnlineID = setId })!;
        }

        internal class TestDownloadRequest : ArchiveDownloadRequest<IBeatmapSetInfo>
        {
            public TestDownloadRequest(IBeatmapSetInfo model)
                : base(model)
            {
            }

            public new void SetProgress(float progress) => base.SetProgress(progress);

            public new void Fail(Exception e) => TriggerFailure(e);

            protected override string Target => string.Empty;
        }
    }
}
