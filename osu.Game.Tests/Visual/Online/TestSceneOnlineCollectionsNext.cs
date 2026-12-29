// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Input.States;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Overlays.Dialog;
using osu.Game.Rulesets.Mods;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using RectangleF = osu.Framework.Graphics.Primitives.RectangleF;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// Offline visual regression and native render capture tests for the expanded online collections UX:
    /// fixed 840x540 bounds across menus, narrow widths, short vs 500-map collections, long titles, missing art,
    /// loading/error states, What-should-I-play-next hero strip, and all drill-down sub-panels.
    /// Strictly zero live osu! / beatmap / external asset calls.
    /// </summary>
    public partial class TestSceneOnlineCollectionsNext : OsuManualInputManagerTestScene
    {
        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private OnlineBeatmapCollectionsOverlay overlay = null!;
        private DialogOverlay dialogOverlay = null!;
        private UserProfileOverlay userProfileOverlay = null!;
        private Container viewportHost = null!;

        private readonly List<APIRequest> receivedRequests = new List<APIRequest>();
        private Func<APIRequest, bool>? customHandler;
        private FixtureCoverResourceStore fixtureCoverStore = null!;

        private const string fixture_custom_cover = "https://scosu.invalid/covers/custom-v1.jpg";
        private const string fixture_set_cover = "https://assets.ppy.sh/beatmaps/123/covers/card@2x.jpg";

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.CacheAs<IDialogOverlay>(dialogOverlay = new DialogOverlay());
            dependencies.CacheAs(userProfileOverlay = new UserProfileOverlay());
            // Prevent any external avatar or cover HTTP requests during offline visual tests,
            // while serving in-memory PNG fixtures for known test cover URLs.
            var renderer = parent.Get<IRenderer>();
            fixtureCoverStore = new FixtureCoverResourceStore(new Dictionary<string, byte[]>
            {
                [fixture_custom_cover] = makePngBytes(new Rgba32(165, 140, 255, 255)),
                [fixture_set_cover] = makePngBytes(new Rgba32(129, 245, 208, 255)),
            });
            dependencies.Cache(new LargeTextureStore(renderer, new TextureLoaderStore(fixtureCoverStore)));
            dependencies.Cache(new OnlineAssetCachingStore(parent.Get<GameHost>(), parent.Get<RealmAccess>(), new OfflineOnlineStore()));
            return dependencies;
        }

        private static byte[] makePngBytes(Rgba32 colour)
        {
            using var img = new Image<Rgba32>(16, 16, colour);
            using var ms = new MemoryStream();
            img.SaveAsPng(ms);
            return ms.ToArray();
        }

        private sealed class FixtureCoverResourceStore : IResourceStore<byte[]>
        {
            private readonly Dictionary<string, byte[]> fixtures;
            public readonly List<string> RequestedUrls = new List<string>();

            public FixtureCoverResourceStore(Dictionary<string, byte[]> fixtures)
            {
                this.fixtures = fixtures;
            }

            public byte[] Get(string name)
            {
                RequestedUrls.Add(name);
                return fixtures.TryGetValue(name, out byte[]? data) ? data : null!;
            }

            public System.Threading.Tasks.Task<byte[]> GetAsync(string name, System.Threading.CancellationToken cancellationToken = default)
                => System.Threading.Tasks.Task.FromResult(Get(name));

            public Stream? GetStream(string name)
            {
                byte[]? data = Get(name);
                return data != null ? new MemoryStream(data, writable: false) : null;
            }

            public IEnumerable<string> GetAvailableResources() => fixtures.Keys;

            public void Dispose()
            {
            }
        }

        private sealed class OfflineOnlineStore : OnlineStore
        {
            public override byte[]? Get(string url) => null;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Add(viewportHost = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    overlay = new OnlineBeatmapCollectionsOverlay(),
                    userProfileOverlay,
                    dialogOverlay,
                },
            });
        }

        [SetUp]
        public void SetUp() => Schedule(() =>
        {
            receivedRequests.Clear();
            fixtureCoverStore.RequestedUrls.Clear();
            customHandler = null;
            viewportHost.RelativeSizeAxes = Axes.Both;
            viewportHost.Size = Vector2.One;

            dummyAPI.Endpoints.WebsiteUrl = "https://scosu.invalid";
            dummyAPI.Login("player", "password");
            dummyAPI.HandleRequest = req =>
            {
                receivedRequests.Add(req);
                if (customHandler?.Invoke(req) == true)
                    return true;

                // Never allow any unhandled request to fall through to live network.
                return true;
            };

            overlay.SetSearchQuery(string.Empty, immediate: false);
            overlay.ClearFilters(immediate: false);
            overlay.Sort.Value = BeatmapCollectionSort.Updated;
            overlay.ClearDynamicFilters();
            overlay.Hide();
        });

        [Test]
        public void TestDetailDrillDownsAndHeroStripAndOuterSizePreserved()
        {
            long myId = 0;

            AddStep("setup offline handlers", () =>
            {
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 6);
            });

            AddStep("show browse", () => overlay.ShowBrowse());
            AddUntilStep("list loaded", () => overlay.Status == OnlineBeatmapCollectionsOverlay.ListStatus.Loaded && overlay.Collections.Count == 2);

            AddStep("open detail", () => overlay.OpenCollection(42));
            AddUntilStep("detail loaded", () => overlay.ActiveDetailView?.Status == OnlineCollectionDetailView.DetailStatus.Loaded);
            AddUntilStep("progress and next pick populated", () => overlay.ActiveDetailView?.Progress != null && overlay.ActiveDetailView?.SuggestedNextPick != null);

            AddAssert("next pick answers what to play next", () =>
            {
                var pick = overlay.ActiveDetailView!.SuggestedNextPick!.Value;
                return pick.Beatmap.Id == 2 && pick.Reason == "Next unfinished map";
            });

            AddStep("toggle filter drawer", () => overlay.ActiveDetailView!.ToggleFilterDrawer());
            AddAssert("filter drawer open", () => overlay.ActiveDetailView!.FilterDrawerOpen);
            AddStep("close filter drawer", () => overlay.ActiveDetailView!.ToggleFilterDrawer());

            AddStep("switch to Smart Picks tab", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.SmartPicks));
            AddUntilStep("smart picks loaded and hero updated with mint gain", () => overlay.ActiveDetailView!.Potential != null && overlay.ActiveDetailView!.SuggestedNextPick?.ExpectedGain == 1_420_000);

            AddStep("switch to Stats tab", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Stats));
            AddAssert("stats tab active", () => overlay.ActiveDetailView!.ActiveTab == OnlineCollectionDetailTab.Stats);

            AddStep("switch to Leaderboard tab", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Leaderboard));
            AddAssert("leaderboard request sent", () => receivedRequests.OfType<GetBeatmapCollectionLeaderboardRequest>().Any());

            AddStep("switch to Updates tab", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Updates));
            AddAssert("changes request sent", () => receivedRequests.OfType<GetBeatmapCollectionChangesRequest>().Any());

            AddStep("toggle subscription", () => overlay.ActiveDetailView!.ToggleSubscription());
            AddAssert("subscription request sent", () => receivedRequests.OfType<SetBeatmapCollectionSubscriptionRequest>().Any());

            AddAssert("outer overlay size stays <= 840x540", () =>
            {
                var panel = overlay.ChildrenOfType<Container>().First(c => c.CornerRadius == 12);
                return panel.DrawWidth <= 840.5f && panel.DrawHeight <= 540.5f;
            });
        }

        [Test]
        public void Test500MapCollectionLongTitlesAndNarrowWidthNoClipping()
        {
            long myId = 0;

            AddStep("set narrow viewport 860x560", () =>
            {
                viewportHost.RelativeSizeAxes = Axes.None;
                viewportHost.Size = new Vector2(860, 560);
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 500);
            });

            AddStep("show overlay and open 500-map detail", () =>
            {
                overlay.ShowBrowse();
                overlay.OpenCollection(42);
            });

            AddUntilStep("500 maps loaded", () => overlay.ActiveDetailView?.Detail?.Beatmaps.Count == 500);
            AddStep("open stats tab on 500 maps", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Stats));
            AddAssert("outer panel fits inside narrow viewport without overflow", () =>
            {
                var panel = overlay.ChildrenOfType<Container>().First(c => c.CornerRadius == 12);
                return panel.DrawWidth <= 860 * 0.94f + 1f && panel.DrawHeight <= 560 * 0.88f + 1f;
            });
        }

        [Test]
        public void TestSubscribedAndDynamicTabsAndLoadingErrorStates()
        {
            long myId = 0;

            AddStep("configure dynamic and subscribed handlers", () =>
            {
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 3);
            });

            AddStep("switch to Subscribed tab", () =>
            {
                overlay.ShowBrowse();
                overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Subscribed;
            });
            AddUntilStep("subscribed request completed", () => receivedRequests.OfType<GetSubscribedBeatmapCollectionsRequest>().Any());

            AddStep("switch to Dynamic tab", () => overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Dynamic);
            AddUntilStep("dynamic collections loaded", () => overlay.DynamicCollections.Count == 1);

            AddStep("open dynamic detail", () => overlay.OpenDynamicCollection(overlay.DynamicCollections[0]));
            AddUntilStep("dynamic evaluation requested", () => receivedRequests.OfType<GetDynamicCollectionRequest>().Any());

            AddStep("simulate error state on browse", () =>
            {
                customHandler = req =>
                {
                    if (req is SearchBeatmapCollectionsRequest s)
                    {
                        s.TriggerFailure(new APIException("offline simulated error", null));
                        return true;
                    }

                    return true;
                };
                overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Browse;
                overlay.Refresh(bypassCooldown: true);
            });
            AddUntilStep("error state shown", () => overlay.Status == OnlineBeatmapCollectionsOverlay.ListStatus.Failed);
        }

        [Test]
        public void TestDynamicCardsOpenReadOnlyDetailWithLocalStatsAndFilters()
        {
            OnlineCollectionDetailView detail() => overlay.ActiveDetailView!;
            DrawableOnlineCollectionCard card() => overlay.ChildrenOfType<DrawableOnlineCollectionCard>().Single();

            openDynamicTab();
            AddAssert("shared card has rules and auto-updating badge", () =>
                card().Collection.Name == "One-Miss Chokes"
                && card().Collection.Description.Contains("Any stars", StringComparison.Ordinal)
                && card().ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToEnglish() == "Auto-updating"));
            AddAssert("listing doesn't evaluate", () => !receivedRequests.OfType<GetDynamicCollectionRequest>().Any());
            AddStep("click the card", () =>
            {
                InputManager.MoveMouseTo(card());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("evaluated maps in the shared detail", () => overlay.ActiveDetailView?.Rows.Select(r => r.Beatmap.Id).SequenceEqual(new long[] { 10, 11 }) == true);
            AddAssert("name and owner visible", () => detail().Detail!.Name == "One-Miss Chokes" && detail().Detail!.OwnerId == dummyAPI.LocalUser.Value.OnlineID);
            AddAssert("maps and local stats tabs only", () => detail().ChildrenOfType<OnlineCollectionDetailTabButton>().Select(b => b.Tab)
                .SequenceEqual(new[] { OnlineCollectionDetailTab.Maps, OnlineCollectionDetailTab.Stats }));
            AddAssert("collection management absent", () => !detail().CanReorder && detail().Rows.All(r => r.Remove == null && !r.DragHandle.IsPresent)
                && !detail().ChildrenOfType<OnlineCollectionFavouriteButton>().Any()
                && !detail().ChildrenOfType<CollectionPillButton>().Select(labelOf).Intersect(new[] { "Subscribe", "Save / sync" }).Any());
            AddStep("attempt unavailable actions", () =>
            {
                detail().SetActiveTab(OnlineCollectionDetailTab.Updates);
                detail().ToggleFavourite();
                detail().ToggleSubscription();
                detail().ShowMoreMenu();
            });
            AddAssert("unavailable actions ignored", () => detail().ActiveTab == OnlineCollectionDetailTab.Maps && detail().OpenFlyout == null);
            AddAssert("up next uses the evaluated maps", () => detail().SuggestedNextPick?.Beatmap.Id == 10);
            AddStep("open local stats", () => detail().SetActiveTab(OnlineCollectionDetailTab.Stats));
            AddAssert("stats built from the evaluated maps", () => detail().ChildrenOfType<OnlineCollectionStatsPanel>().Single().LoadedStats?.BeatmapCount == 2);
            AddStep("open Maps and its filters", () =>
            {
                detail().SetActiveTab(OnlineCollectionDetailTab.Maps);
                detail().ToggleFilterDrawer();
            });
            AddUntilStep("filter drawer loaded", () => detail().ChildrenOfType<StarRatingRangeControl>().Any(r => r.IsLoaded));
            AddStep("narrow by stars", () => detail().ChildrenOfType<StarRatingRangeControl>().Single().SetRange(6.5, null));
            AddUntilStep("only the higher star map is present", () => !detail().Rows[0].IsPresent && detail().Rows[1].IsPresent);
            AddStep("installed only", () => detail().InstalledOnly.Value = true);
            AddAssert("missing maps are hidden", () => detail().Rows.All(r => !r.IsPresent));
            AddAssert("no normal collection requests", () =>
                !receivedRequests.Any(r => r is GetBeatmapCollectionRequest or GetBeatmapCollectionStatsRequest or GetBeatmapCollectionProgressRequest
                    or SetBeatmapCollectionFavouriteRequest or SetBeatmapCollectionSubscriptionRequest));
            AddStep("back to the dynamic tab", () => detail().Back?.Invoke());
            AddUntilStep("card shows the known count and cover", () => card().Collection.BeatmapCount == 2 && card().Collection.CoverBeatmapSetId == 123);
        }

        [Test]
        public void TestDynamicEditRefreshAndFreezeUseTheLatestEvaluation()
        {
            GetDynamicCollectionRequest? heldRefresh = null;
            int evaluations = 0;
            OnlineCollectionDetailView? initialDetail = null;

            openDynamicTab((req, myId) =>
            {
                switch (req)
                {
                    case GetDynamicCollectionRequest evaluation:
                        evaluations++;
                        if (evaluations == 1)
                            return handleOffline(req, myId, mapCount: 3);
                        if (evaluations == 3)
                            heldRefresh = evaluation;
                        else
                            evaluation.TriggerSuccess(dynamicResult(evaluation.DynamicCollectionId, 20));
                        return true;

                    case UpdateDynamicCollectionRequest update:
                        update.TriggerSuccess(new APIDynamicCollection
                        {
                            Id = update.DynamicCollectionId,
                            Name = update.Name,
                            Rules = update.Rules,
                        });
                        return true;

                    case CreateBeatmapCollectionRequest freeze:
                        freeze.TriggerSuccess(new APIBeatmapCollectionDetail { Id = 42, Name = freeze.Name, OwnerId = myId });
                        return true;

                    default:
                        return handleOffline(req, myId, mapCount: 3);
                }
            });
            openDynamicRules();
            AddUntilStep("rule editor loaded", () => overlay.ActiveSubView is OnlineDynamicCollectionView { IsLoaded: true });
            AddAssert("editor reused the evaluation", () => evaluations == 1);
            AddStep("save rules", () =>
            {
                initialDetail = overlay.ActiveDetailView;
                ((OnlineDynamicCollectionView)overlay.ActiveSubView!).Save();
            });
            AddUntilStep("same detail view shows re-evaluated maps", () => overlay.ActiveSubView == initialDetail && initialDetail?.Rows.SingleOrDefault()?.Beatmap.Id == 20);
            AddAssert("save re-evaluated once", () => evaluations == 2);
            AddUntilStep("refresh available", () => pillIn(initialDetail!, "Refresh").Enabled.Value);
            AddStep("click refresh twice", () =>
            {
                var refresh = pillIn(initialDetail!, "Refresh");
                refresh.TriggerClick();
                refresh.TriggerClick();
            });
            AddUntilStep("refresh request pending", () => heldRefresh != null);
            AddAssert("one refresh request with old maps still visible", () => evaluations == 3 && initialDetail!.Rows.Single().Beatmap.Id == 20);
            AddAssert("freeze disabled during refresh", () => !pillIn(initialDetail!, "Freeze").Enabled.Value);
            AddStep("complete refresh", () => heldRefresh!.TriggerSuccess(dynamicResult(heldRefresh.DynamicCollectionId, 30)));
            AddUntilStep("refreshed maps shown", () => initialDetail!.Rows.Single().Beatmap.Id == 30);
            AddStep("freeze evaluated maps", () => pillIn(initialDetail!, "Freeze").TriggerClick());
            AddUntilStep("regular collection opened", () => overlay.ActiveDetailView is { IsDynamic: false, CollectionId: 42 });
            AddAssert("freeze created a private collection with current maps", () =>
                receivedRequests.OfType<CreateBeatmapCollectionRequest>().Single() is { IsPublic: false } request
                && request.BeatmapIds.SequenceEqual(new long[] { 30 }));
        }

        private void openDynamicTab(Func<APIRequest, long, bool>? handler = null)
        {
            AddStep("open Dynamic tab with offline fixtures", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handler?.Invoke(req, myId) ?? handleOffline(req, myId, mapCount: 3);
                overlay.ShowBrowse();
                overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Dynamic;
            });
            AddUntilStep("dynamic cards loaded", () => overlay.SelectedCard?.IsLoaded == true && overlay.DynamicCollections.Count == 1);
        }

        private void openDynamicRules()
        {
            AddStep("open dynamic detail", () => overlay.OpenDynamicCollection(overlay.DynamicCollections[0]));
            AddUntilStep("dynamic evaluation shown", () => overlay.ActiveDetailView?.Status == OnlineCollectionDetailView.DetailStatus.Loaded);
            AddStep("edit rules", () => pillIn(overlay.ActiveDetailView!, "Edit rules").TriggerClick());
        }

        private static APIDynamicCollectionEvaluation dynamicResult(long id, long mapId) => new APIDynamicCollectionEvaluation
        {
            Id = id,
            Total = 1,
            Beatmaps = new List<APIDynamicCollectionBeatmap>
            {
                new APIDynamicCollectionBeatmap { Id = mapId, Title = "Current match", Stars = 6.5, Ruleset = "osu" },
            },
        };

        [Test]
        public void TestDynamicTemplatePillsTrackSelectedRules()
        {
            long myId = 0;

            CollectionPillButton pill(string label) => overlay.ChildrenOfType<OnlineDynamicCollectionView>().Single()
                                                              .ChildrenOfType<CollectionPillButton>()
                                                              .Single(b => b.ChildrenOfType<OsuSpriteText>().First().Text.ToString() == label);

            AddStep("configure dynamic handlers", () =>
            {
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req =>
                {
                    if (req is PreviewDynamicCollectionRequest preview)
                    {
                        preview.TriggerSuccess(new APIDynamicCollectionEvaluation { Total = 0, Beatmaps = new List<APIDynamicCollectionBeatmap>() });
                        return true;
                    }

                    return handleOffline(req, myId, mapCount: 3);
                };
            });

            AddStep("open dynamic tab", () =>
            {
                overlay.ShowBrowse();
                overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Dynamic;
            });
            AddUntilStep("dynamic collections loaded", () => overlay.DynamicCollections.Count == 1);
            openDynamicRules();
            AddUntilStep("editor loaded", () => overlay.ChildrenOfType<OnlineDynamicCollectionView>().SingleOrDefault()?.IsLoaded == true);

            AddAssert("saved one-miss rules highlight their template", () => pill("1-Miss Chokes").Active && !pill("Short (<120s)").Active);

            AddStep("click short template", () => pill("Short (<120s)").TriggerClick());
            AddAssert("only short template highlighted", () => pill("Short (<120s)").Active && !pill("1-Miss Chokes").Active);
            AddAssert("length sort highlighted", () => pill("Length").Active && !pill("Headroom").Active);
            AddUntilStep("template ran a preview", () => receivedRequests.OfType<PreviewDynamicCollectionRequest>().Any());

            AddStep("flick through sorts quickly", () =>
            {
                receivedRequests.Clear();
                pill("Stars").TriggerClick();
                pill("Newest").TriggerClick();
                pill("Length").TriggerClick();
            });
            AddUntilStep("burst previewed", () => receivedRequests.OfType<PreviewDynamicCollectionRequest>().Any());
            AddAssert("one preview for the burst", () => receivedRequests.OfType<PreviewDynamicCollectionRequest>().Count() == 1);

            AddStep("click taiko", () => pill("taiko").TriggerClick());
            AddAssert("taiko highlighted, osu not", () => pill("taiko").Active && !pill("osu").Active);
            AddAssert("ruleset change keeps template", () => pill("Short (<120s)").Active);

            AddStep("edit max length away from template", () =>
                overlay.ChildrenOfType<OnlineDynamicCollectionView>().Single().ChildrenOfType<OsuTextBox>().Single(b => b.Text == "120").Text = "200");
            AddAssert("template highlight cleared", () => !pill("Short (<120s)").Active);
        }

        [Test]
        public void TestCustomCoverIsNeverShown()
        {
            AddStep("open a collection still carrying a custom cover", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                dummyAPI.Endpoints.APIUrl = "https://scosu.invalid";
                customHandler = req => handleOffline(req, myId, mapCount: 1);
                overlay.ShowBrowse();

                // As an older server would send it.
                overlay.OpenCollection(42, JsonConvert.DeserializeObject<APIBeatmapCollectionDetail>($@"{{
                    ""id"": 42, ""owner_id"": {myId}, ""name"": ""Old art"", ""beatmap_count"": 1,
                    ""cover_mode"": ""custom"", ""custom_cover_url"": ""{fixture_custom_cover}"", ""cover_beatmapset_id"": 123,
                    ""beatmaps"": [{{ ""id"": 1, ""beatmapset_id"": 123, ""title"": ""Song"", ""ruleset"": ""osu"" }}]
                }}")!);
            });

            AddUntilStep("set cover shown", () => overlay.ActiveDetailView?.ChildrenOfType<OnlineCollectionCover>().Any(c => c.HasLoadedTexture) == true);
            AddAssert("set cover asked for", () => fixtureCoverStore.RequestedUrls.Contains(fixture_set_cover));
            AddAssert("custom art never asked for", () => !fixtureCoverStore.RequestedUrls.Contains(fixture_custom_cover)
                                                         && !receivedRequests.OfType<GetBeatmapCollectionCoverRequest>().Any());
        }

        [Test]
        public void TestCaptureNativeVisualVerificationScreenshots()
        {
            string captureDir = Environment.GetEnvironmentVariable("SCOSU_COLLECTIONS_CAPTURE_DIR")
                                ?? "/workspace/projects/scosu/.logs/collections-next/captures";
            long myId = 0;

            AddStep("prepare capture directory and offline handlers", () =>
            {
                Directory.CreateDirectory(captureDir);
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 6);
            });

            // 1. Browse list (with missing art, long title, tags, unseen badge)
            AddStep("show browse list", () => overlay.ShowBrowse());
            AddUntilStep("browse loaded", () => overlay.Status == OnlineBeatmapCollectionsOverlay.ListStatus.Loaded);
            captureFrame(captureDir, "01-browse-list.png");

            // 2. Detail view with What-should-I-play-next hero strip + progress
            AddStep("open detail view", () => overlay.OpenCollection(42));
            AddUntilStep("detail & progress loaded", () => overlay.ActiveDetailView?.Progress != null);
            captureFrame(captureDir, "02-detail-maps-hero.png");

            // 3. Detail view with Smart Picks tab
            AddStep("open Smart Picks tab", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.SmartPicks));
            AddUntilStep("smart picks loaded", () => overlay.ActiveDetailView!.Potential != null);
            captureFrame(captureDir, "03-detail-smart-picks.png");

            // 4. Detail view with Stats tab
            AddStep("open Stats tab", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Stats));
            AddWaitStep("wait for stats render", 3);
            captureFrame(captureDir, "04-detail-stats.png");

            // 5. Detail view with Leaderboard tab
            AddStep("open Leaderboard tab", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Leaderboard));
            AddWaitStep("wait for leaderboard render", 3);
            captureFrame(captureDir, "05-detail-leaderboard.png");

            // 6. Narrow viewport (860x560) on Detail Maps with Filter Drawer open
            AddStep("narrow viewport + filter drawer", () =>
            {
                viewportHost.RelativeSizeAxes = Axes.None;
                viewportHost.Size = new Vector2(860, 560);
                overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Maps);
                overlay.ActiveDetailView!.ToggleFilterDrawer();
            });
            AddWaitStep("wait for narrow layout", 3);
            captureFrame(captureDir, "06-narrow-detail-filters.png");

            // 7. Dynamic collection view
            AddStep("open dynamic collection view", () =>
            {
                viewportHost.RelativeSizeAxes = Axes.Both;
                viewportHost.Size = Vector2.One;
                overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Dynamic;
            });
            AddUntilStep("dynamic list loaded", () => overlay.DynamicCollections.Count == 1);
            AddStep("open dynamic detail", () => overlay.OpenDynamicCollection(overlay.DynamicCollections[0]));
            AddWaitStep("wait for dynamic render", 3);
            captureFrame(captureDir, "07-dynamic-collection.png");
        }

        #region Polish

        [Test]
        public void TestSmartPicksModsStayLegalGroupedAndColoured()
        {
            OnlineCollectionSmartPicksPanel panel() => overlay.ActiveDetailView!.ChildrenOfType<OnlineCollectionSmartPicksPanel>().Single();
            OsuClickableContainer chip(string label) => chipIn(panel(), label);
            bool selected(params string[] mods) => panel().SelectedMods.SequenceEqual(mods);

            openOwnDetail(6);
            AddStep("open smart picks", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.SmartPicks));
            AddStep("park mouse", () => InputManager.MoveMouseTo(Vector2.Zero));
            AddAssert("no mods to start with", () => selected() && panel().ModSelection.Mode == CollectionModSelection.FilterMode.NoMods);
            AddAssert("no any-mods choice", () => !chipIn(panel(), "Any mods").IsPresent);
            AddStep("open the mod picker", () => panel().ToggleModPicker());
            AddUntilStep("picker open", () => panel().ModPickerOpen);

            AddAssert("difficulty reduction group", () => modGroup(panel(), "DifficultyReduction"), () => Is.EqualTo(new[] { "EZ", "HT" }));
            AddAssert("difficulty increase group", () => modGroup(panel(), "DifficultyIncrease"), () => Is.EqualTo(new[] { "HD", "HR", "DT", "FL" }));
            AddAssert("one ruleset, no ruleset pills", () => panel().ChildrenOfType<CollectionPillButton>().All(p => labelOf(p) != "taiko"));

            AddStep("EZ then HR", () =>
            {
                chip("EZ").TriggerClick();
                chip("HR").TriggerClick();
            });
            AddAssert("only HR", () => selected("HR"));
            AddAssert("button names it", () => buttonLabel(panel()) == "Mods: HR");

            AddStep("HT then DT", () =>
            {
                chip("HT").TriggerClick();
                receivedRequests.Clear();
                chip("DT").TriggerClick();
            });
            AddAssert("DT replaced HT", () => selected("DT", "HR"));
            AddUntilStep("estimate asked for the legal set", () => receivedRequests.OfType<GetBeatmapCollectionPotentialRequest>().Any(r => r.Mods == "DT,HR"));

            AddUntilStep("harder mod filled with its category colour", () => isFilled(chip("HR"), colours.ForModType(ModType.DifficultyIncrease)));
            AddAssert("unselected mod not filled", () => !isFilled(chip("EZ"), colours.ForModType(ModType.DifficultyReduction)));
            AddStep("EZ", () => chip("EZ").TriggerClick());
            AddAssert("EZ replaced HR", () => selected("DT", "EZ"));
            AddUntilStep("easier mod filled with its category colour", () => isFilled(chip("EZ"), colours.ForModType(ModType.DifficultyReduction)));

            AddStep("DT and EZ off", () =>
            {
                chip("DT").TriggerClick();
                receivedRequests.Clear();
                chip("EZ").TriggerClick();
            });
            AddAssert("last mod off: no mods", () => selected() && panel().ModSelection.Mode == CollectionModSelection.FilterMode.NoMods);
            AddUntilStep("estimate asked without mods", () => receivedRequests.OfType<GetBeatmapCollectionPotentialRequest>().Any(r => r.Mods == null));

            AddStep("HD, then no mods", () =>
            {
                chip("HD").TriggerClick();
                chip("No mods").TriggerClick();
            });
            AddAssert("selection cleared", () => selected() && buttonLabel(panel()) == "Mods: No mods");
            AddStep("close the picker", () => panel().ToggleModPicker());
            AddUntilStep("picker closed", () => !panel().ModPickerOpen);
        }

        [Test]
        public void TestSmartPicksRulesetSwitchPrunesMods()
        {
            OnlineCollectionSmartPicksPanel panel() => overlay.ActiveDetailView!.ChildrenOfType<OnlineCollectionSmartPicksPanel>().Single();
            CollectionPillButton pill(string label) => pillIn(panel(), label);
            OsuClickableContainer chip(string label) => chipIn(panel(), label);

            AddStep("open mixed ruleset collection", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 2);
                overlay.ShowBrowse();
                overlay.OpenCollection(42, new APIBeatmapCollectionDetail
                {
                    Id = 42,
                    OwnerId = myId,
                    OwnerName = "player",
                    Name = "Mixed",
                    BeatmapCount = 2,
                    Beatmaps = new List<APIBeatmapCollectionBeatmap>
                    {
                        new APIBeatmapCollectionBeatmap { Id = 1, Title = "Song 1", Ruleset = "osu" },
                        new APIBeatmapCollectionBeatmap { Id = 2, Title = "Song 2", Ruleset = "taiko" },
                    },
                });
            });
            AddUntilStep("detail loaded", () => overlay.ActiveDetailView?.Status == OnlineCollectionDetailView.DetailStatus.Loaded);
            AddStep("open smart picks", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.SmartPicks));
            AddStep("select HD and DT", () =>
            {
                chip("HD").TriggerClick();
                chip("DT").TriggerClick();
            });
            AddStep("switch to taiko", () => pill("taiko").TriggerClick());
            AddAssert("shared mods kept", () => panel().SelectedRuleset == "taiko" && panel().SelectedMods.SequenceEqual(new[] { "DT", "HD" }));
            AddStep("switch to a ruleset without them", () => panel().SetRuleset("unknown"));
            AddAssert("mods pruned", () => !panel().SelectedMods.Any());
            AddAssert("no mod offered", () => !modGroup(panel(), "DifficultyReduction").Any() && !modGroup(panel(), "DifficultyIncrease").Any());
        }

        [Test]
        public void TestWeeklyLeaderboardDatesAndLoadMore()
        {
            OnlineCollectionLeaderboardPanel panel() => overlay.ActiveDetailView!.ChildrenOfType<OnlineCollectionLeaderboardPanel>().Single();

            openOwnDetail(3, req =>
            {
                if (req is not GetBeatmapCollectionLeaderboardRequest leaderboard)
                    return false;

                // The second page stays in flight.
                if (leaderboard.Page > 1)
                    return true;

                leaderboard.TriggerSuccess(new APIBeatmapCollectionLeaderboard
                {
                    Period = "week",
                    // The end is exclusive: the Monday after the week.
                    WeekStart = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero),
                    WeekEnd = new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero),
                    MapCount = 1,
                    HasMore = true,
                    Entries = new List<APIBeatmapCollectionLeaderboardEntry>
                    {
                        new APIBeatmapCollectionLeaderboardEntry { Rank = 1, Username = "TopAce", RankedScore = 1_000_000 },
                    },
                });
                return true;
            });

            AddStep("open leaderboard", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Leaderboard));
            AddUntilStep("week shown up to Sunday", () => panel().ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToEnglish() == "1 eligible map · Weekly (Dec 14 – Dec 20)"));

            RoundedButton loadMore() => panel().ChildrenOfType<RoundedButton>().Single(b => b.Text.ToString() == "Load more");

            AddStep("click load more twice", () =>
            {
                var button = loadMore();
                button.TriggerClick();
                button.TriggerClick();
            });
            AddAssert("one request for the next page", () => receivedRequests.OfType<GetBeatmapCollectionLeaderboardRequest>().Count(r => r.Page == 2) == 1);
        }

        private OnlineCollectionEditor editor() => overlay.ChildrenOfType<OnlineCollectionEditor>().Single();

        private void openEditor(string? accent = null)
        {
            AddStep("edit", () =>
            {
                var detail = overlay.ActiveDetailView!.Detail!;
                detail.AccentColour = accent;
                overlay.OpenEditEditor(detail);
            });
            AddUntilStep("editor loaded", () => overlay.ChildrenOfType<OnlineCollectionEditor>().SingleOrDefault()?.IsLoaded == true);
        }

        private IEnumerable<string> editorTexts() => editor().ChildrenOfType<OsuSpriteText>().Select(t => t.Text.ToEnglish());

        [Test]
        public void TestEditorShowsAutomaticTagsAndNoCoverUpload()
        {
            openOwnDetail(2);
            openEditor();

            AddAssert("current tags shown", () => editor().ChildrenOfType<FillFlowContainer>().Single(f => f.Name == "Collection tags")
                                                          .ChildrenOfType<OsuSpriteText>().Select(t => t.Text.ToEnglish()),
                () => Is.EqualTo(new[] { "#stream", "#warmup" }));
            AddAssert("said to be automatic", () => editorTexts().Contains(OnlineBeatmapCollectionStrings.TagsHint.ToString()));
            AddAssert("no tag or file input", () => !editor().ChildrenOfType<OsuTextBox>().Any(b =>
                b.PlaceholderText.ToString().Contains("tag", StringComparison.OrdinalIgnoreCase)
                || b.PlaceholderText.ToString().Contains("image", StringComparison.OrdinalIgnoreCase)
                || b.PlaceholderText.ToString().Contains("#rrggbb")));
            AddAssert("no upload or tag buttons", () => !editor().ChildrenOfType<RoundedButton>()
                                                                 .Any(b => b.Text.ToString() is "Upload art" or "Remove" or "Add tag"));
            AddAssert("no tag category pills", () => editor().ChildrenOfType<CollectionPillButton>()
                                                             .All(p => !APIBeatmapCollection.ValidTagCategories.Contains(labelOf(p))));
        }

        [Test]
        public void TestNewCollectionExplainsWhenTagsAppear()
        {
            AddStep("new collection", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 1);
                overlay.ShowBrowse();
                overlay.OpenCreateEditor();
            });
            AddUntilStep("editor loaded", () => overlay.ChildrenOfType<OnlineCollectionEditor>().SingleOrDefault()?.IsLoaded == true);
            AddAssert("tags explained", () => editorTexts().Contains(OnlineBeatmapCollectionStrings.TagsPendingHint.ToString()));
            AddAssert("no tags listed", () => !editor().ChildrenOfType<FillFlowContainer>().Any(f => f.Name == "Collection tags"));
            AddStep("name it and save", () =>
            {
                editor().NameTextBox.Text = "Fresh";
                editor().Submit();
            });
            AddAssert("no tags sent, no colour", () =>
            {
                var body = JObject.Parse(receivedRequests.OfType<CreateBeatmapCollectionRequest>().Single().Body);
                return !body.ContainsKey("tags") && !body.ContainsKey("accent_colour");
            });
        }

        [Test]
        public void TestAccentDropdownKeepsCustomColourAndSaveSendsNoTags()
        {
            JObject lastSave() => JObject.Parse(receivedRequests.OfType<UpdateBeatmapCollectionRequest>().Last().Body);

            openOwnDetail(2, req =>
            {
                if (req is not UpdateBeatmapCollectionRequest update)
                    return false;

                var current = overlay.ActiveDetailView!.Detail!;
                update.TriggerSuccess(new APIBeatmapCollectionDetail
                {
                    Id = current.Id,
                    OwnerId = current.OwnerId,
                    OwnerName = current.OwnerName,
                    Name = current.Name,
                    Revision = current.Revision + 1,
                    BeatmapCount = current.BeatmapCount,
                    Beatmaps = current.Beatmaps,
                    AccentColour = update.AccentColour ?? current.AccentColour,
                });
                return true;
            });

            void save()
            {
                AddStep("save", () => editor().Submit());
                AddUntilStep("editor closed", () => !overlay.ChildrenOfType<OnlineCollectionEditor>().Any(e => e.IsAlive));
            }

            openEditor("#123456");
            AddAssert("unknown colour shown as custom", () => editor().AccentDropdown.Current.Value.Name.ToString() == "Custom (#123456)");
            AddAssert("none, palette and custom", () => editor().AccentDropdown.Items.Select(i => i.Name.ToString()), () => Is.EqualTo(new[]
            {
                "None", "Violet", "Mint", "Rose", "Gold", "Cyan", "Red", "Lime", "Orange", "Blue", "Custom (#123456)",
            }));
            save();
            AddAssert("no tags sent", () => !lastSave().ContainsKey("tags"));
            AddAssert("custom colour left alone", () => !lastSave().ContainsKey("accent_colour"));

            openEditor("#A58CFF");
            AddAssert("palette colour recognised in any case", () => editor().AccentDropdown.Current.Value.Name.ToString() == "Violet");
            AddStep("choose mint", () => editor().AccentDropdown.Current.Value = OnlineCollectionAccentPalette.For("#81f5d0"));
            save();
            AddAssert("mint sent", () => (string?)lastSave()["accent_colour"] == "#81f5d0");

            openEditor("#81f5d0");
            AddStep("choose none", () => editor().AccentDropdown.Current.Value = OnlineCollectionAccentPalette.NONE);
            save();
            AddAssert("colour cleared", () => (string?)lastSave()["accent_colour"] == string.Empty);
        }

        [Test]
        public void TestAccentMenuIsNotClipped()
        {
            Menu menu() => editor().AccentDropdown.ChildrenOfType<Menu>().First();

            openOwnDetail(2);
            openEditor();
            AddStep("open the colour menu", () =>
            {
                InputManager.MoveMouseTo(editor().AccentDropdown.ChildrenOfType<DropdownHeader>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("menu open", () => menu().State == MenuState.Open && menu().DrawHeight > 150);
            AddWaitStep("let it settle", 5);
            AddAssert("inside the form", () => isInside(editor().ChildrenOfType<OsuScrollContainer>().First().ScreenSpaceDrawQuad.AABBFloat, menu()));
        }

        [Test]
        public void TestStarSliderDrivesBrowseFilter()
        {
            StarRatingRangeControl stars() => overlay.ChildrenOfType<StarRatingRangeControl>().Single();
            IEnumerable<SearchBeatmapCollectionsRequest> searches() => receivedRequests.OfType<SearchBeatmapCollectionsRequest>();

            // The nubs, left to right, and a point a fraction along the track.
            ShearedNub nub(int index) => stars().ChildrenOfType<ShearedNub>().OrderBy(n => n.ScreenSpaceDrawQuad.Centre.X).ElementAt(index);

            void drag(int index, float to)
            {
                AddStep($"drag nub {index} to {to:P0}", () =>
                {
                    var track = nub(index).FindClosestParent<SliderBar<double>>()!.ScreenSpaceDrawQuad;
                    InputManager.MoveMouseTo(nub(index));
                    InputManager.PressButton(MouseButton.Left);
                    InputManager.MoveMouseTo(Vector2.Lerp(track.TopLeft, track.TopRight, to) + new Vector2(0, track.Height / 2));
                    InputManager.ReleaseButton(MouseButton.Left);
                });
            }

            AddStep("show browse", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 3);
                overlay.ShowBrowse();
            });
            AddUntilStep("list loaded", () => overlay.Status == OnlineBeatmapCollectionsOverlay.ListStatus.Loaded);
            AddStep("forget requests", () => receivedRequests.Clear());

            drag(0, 0.4f);
            AddAssert("minimum follows at once", () => overlay.MinStarsFilter.Value is > 2 and < 6 && overlay.MaxStarsFilter.Value == null);
            AddUntilStep("one search once settled", () => searches().Count() == 1 && searches().Single().MinStars == overlay.MinStarsFilter.Value);

            drag(1, 0.7f);
            AddAssert("maximum follows", () => overlay.MaxStarsFilter.Value is > 5 and < 9);
            AddUntilStep("searched with both", () => searches().Count() == 2 && searches().Last().MaxStars == overlay.MaxStarsFilter.Value);

            AddStep("set from code", () => overlay.SetStarRange(5, 7));
            AddAssert("slider follows", () => stars().Slider.LowerBound.Value == 5 && stars().Slider.UpperBound.Value == 7);
            AddStep("clear filters", () => overlay.ClearFilters());
            AddAssert("open range again", () => stars().Min.Value == null && stars().Max.Value == null
                                                && stars().Slider.LowerBound.Value == 0 && stars().Slider.UpperBound.Value == StarRatingRangeControl.UNBOUNDED);
            AddAssert("filters cleared", () => overlay.MinStarsFilter.Value == null && overlay.MaxStarsFilter.Value == null);
        }

        #region Smart picks

        private OnlineCollectionSmartPicksPanel picks() => overlay.ActiveDetailView!.ChildrenOfType<OnlineCollectionSmartPicksPanel>().Single();

        private IEnumerable<long> rowIds() => picks().ChildrenOfType<OnlineCollectionSmartPicksPanel.SmartPickRow>().Select(r => r.Item.BeatmapId);

        private bool picksShow(string text) => picks().ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToEnglish() == text);

        private string picksProse() => string.Concat(picks().ChildrenOfType<OsuTextFlowContainer>()
                                                            .Where(f => f.Alpha > 0)
                                                            .SelectMany(f => f.ChildrenOfType<SpriteText>())
                                                            .Select(t => t.Text.ToEnglish()));

        private OnlineCollectionSmartPicksPanel.KindSegment segment(string label)
            => picks().ChildrenOfType<OnlineCollectionSmartPicksPanel.KindSegment>().Single(k => k.Kind.Label == label);

        private static APIBeatmapCollectionPotential threePicks(GetBeatmapCollectionPotentialRequest request, bool coldStart = false)
        {
            APIBeatmapCollectionPotentialItem item(long id, string kind, long current, long gain, double rate, double stars) => new APIBeatmapCollectionPotentialItem
            {
                BeatmapId = id,
                Title = $"Offline Song {id}",
                Difficulty = "Extra",
                Kind = kind,
                CurrentScore = current,
                TargetScore = current + gain,
                Gain = gain,
                GainPerMinute = rate,
                TargetAccuracy = 98.8,
                Stars = stars,
                LengthSeconds = 120,
                Achievability = "within_range",
                Breaks = kind == "near_fc" ? 1 : null,
            };

            return new APIBeatmapCollectionPotential
            {
                Mods = request.Mods?.Split(',').ToList() ?? new List<string>(),
                TotalCandidates = 3,
                Evaluated = 3,
                ColdStart = coldStart,
                Passes = coldStart ? 2 : 80,
                AssumedAccuracy = coldStart ? 95 : 98.4,
                StarRange = new[] { 5.0, 6.8 },
                Items = new List<APIBeatmapCollectionPotentialItem>
                {
                    item(1, "near_fc", 14_000_000, 1_420_000, 580_000, 5.2),
                    item(2, "improve", 10_000_000, 3_000_000, 200_000, 6.5),
                    item(3, "unplayed", 0, 2_000_000, 900_000, 4.1),
                },
            };
        }

        private void openSmartPicks(Func<GetBeatmapCollectionPotentialRequest, bool>? answer = null)
        {
            openOwnDetail(6, req =>
            {
                if (req is not GetBeatmapCollectionPotentialRequest potential)
                    return false;

                if (answer?.Invoke(potential) != true)
                    potential.TriggerSuccess(threePicks(potential));
                return true;
            });
            AddStep("open smart picks", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.SmartPicks));
        }

        [Test]
        public void TestSmartPicksSummaryKindFilterAndSort()
        {
            openSmartPicks();
            AddUntilStep("most efficient first", () => rowIds().SequenceEqual(new long[] { 3, 1, 2 }));

            AddAssert("total gain", () => picksShow("+6.42M") && picksShow("potential from 3 picks"));
            AddAssert("accuracy, stars, mods", () => picksShow("98.4%") && picksShow("5.0–6.8★") && picksShow("No mod"));
            AddAssert("kinds counted", () => (segment("All").Picks, segment("Near FC").Picks, segment("Improve").Picks, segment("New").Picks) == (3, 1, 1, 1));
            AddAssert("near fc reason", () => picks().ChildrenOfType<OnlineCollectionSmartPicksPanel.SmartPickRow>().Single(r => r.Item.BeatmapId == 1).Reason
                                              == "1 miss away from an FC at 98.8%");
            AddAssert("rows inside the panel", () => picks().ChildrenOfType<OnlineCollectionSmartPicksPanel.SmartPickRow>().First().ChildrenOfType<OnlineCollectionSmartPicksPanel.SmartPickPlayButton>()
                                                            .All(b => isInside(panelBounds(), b)));

            AddStep("near fc only", () => segment("Near FC").TriggerClick());
            AddAssert("one row", () => rowIds().SequenceEqual(new long[] { 1 }));
            AddAssert("summary follows the filter", () => picksShow("+1.42M") && picksShow("potential from 1 pick"));
            AddStep("all", () => segment("All").TriggerClick());

            AddStep("forget requests", () => receivedRequests.Clear());
            AddStep("by total gain", () => picks().Sort.Value = SmartPickSort.Gain);
            AddAssert("biggest gain first", () => rowIds().SequenceEqual(new long[] { 2, 3, 1 }));
            AddStep("easiest first", () => picks().Sort.Value = SmartPickSort.Stars);
            AddAssert("lowest stars first", () => rowIds().SequenceEqual(new long[] { 3, 1, 2 }));
            AddStep("by efficiency", () => picks().Sort.Value = SmartPickSort.GainPerMinute);
            AddAssert("sorting asks the server nothing", () => !receivedRequests.OfType<GetBeatmapCollectionPotentialRequest>().Any());

            AddStep("play the first", () => picks().ChildrenOfType<OnlineCollectionSmartPicksPanel.SmartPickPlayButton>().First().TriggerClick());
            AddAssert("navigated away", () => overlay.State.Value == Visibility.Hidden);
        }

        [Test]
        public void TestSmartPicksSortMenuOpensOverTheList()
        {
            Menu menu() => picks().ChildrenOfType<Menu>().Single();

            openSmartPicks();
            AddUntilStep("loaded", () => rowIds().Count() == 3);
            AddStep("open the sort menu", () =>
            {
                InputManager.MoveMouseTo(picks().ChildrenOfType<DropdownHeader>().Single());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("menu open", () => menu().State == MenuState.Open && menu().DrawHeight > 50);
            AddWaitStep("let it settle", 5);
            AddAssert("inside the panel", () => isInside(panelBounds(), menu()));
            AddStep("choose total gain", () =>
            {
                InputManager.MoveMouseTo(menu().ChildrenOfType<SpriteText>().First(t => t.Text.ToEnglish() == "Total gain"));
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("reordered, no row clicked through", () => picks().Sort.Value == SmartPickSort.Gain
                                                                 && rowIds().SequenceEqual(new long[] { 2, 3, 1 })
                                                                 && overlay.State.Value == Visibility.Visible);
        }

        [Test]
        public void TestSmartPicksModClicksAreDebounced()
        {
            openSmartPicks();
            AddUntilStep("loaded", () => rowIds().Count() == 3);
            AddStep("three quick clicks", () =>
            {
                receivedRequests.Clear();
                chipIn(picks(), "HD").TriggerClick();
                chipIn(picks(), "HR").TriggerClick();
                chipIn(picks(), "FL").TriggerClick();
            });
            AddAssert("nothing asked yet", () => !receivedRequests.OfType<GetBeatmapCollectionPotentialRequest>().Any());
            AddUntilStep("loaded again", () => rowIds().Count() == 3);
            AddAssert("one request for the final mods", () => receivedRequests.OfType<GetBeatmapCollectionPotentialRequest>().Select(r => r.Mods),
                () => Is.EqualTo(new[] { "FL,HD,HR" }));
            AddAssert("mods in summary", () => picksShow("FL HD HR"));
        }

        [Test]
        public void TestSmartPicksColdStartIsExplained()
        {
            openSmartPicks(request =>
            {
                request.TriggerSuccess(threePicks(request, coldStart: true));
                return true;
            });
            AddUntilStep("loaded", () => rowIds().Count() == 3);
            AddAssert("assumption explained", () => picksProse().Contains("Only 2 recent passes to go on, so these assume 95% accuracy."));
            AddAssert("labelled as assumed", () => picksShow("assumed accuracy") && !picksShow("5.0–6.8★"));
        }

        [Test]
        public void TestSmartPicksRateLimitOffersRetry()
        {
            bool refuse = true;
            RoundedButton retry() => picks().ChildrenOfType<RoundedButton>().Single(b => b.Text.ToString() == OnlineBeatmapCollectionStrings.Retry.ToString());

            AddStep("refuse at first", () => refuse = true);
            openSmartPicks(request =>
            {
                if (!refuse)
                    return false;

                request.TriggerFailure(new APIException("slow down", null, HttpStatusCode.TooManyRequests));
                return true;
            });
            AddUntilStep("told why", () => picksProse().Contains(OnlineBeatmapCollectionStrings.ActionRateLimited.ToString()));
            AddAssert("no asking again at once", () => !retry().Enabled.Value);
            AddStep("server ready", () => refuse = false);
            AddUntilStep("retry allowed", () => retry().Enabled.Value);
            AddStep("retry", () => retry().TriggerClick());
            AddUntilStep("loaded", () => rowIds().Count() == 3);
        }

        #endregion

        [Test]
        public void TestDetailKeepsPlaceAcrossRebuildsAndEscapeClosesFlyoutFirst()
        {
            long selectedId = 0;
            int progressRequests = 0;

            openOwnDetail(6);
            AddUntilStep("progress loaded", () => overlay.ActiveDetailView!.Progress != null);
            AddStep("select the third map", () =>
            {
                InputManager.Key(Key.Down);
                InputManager.Key(Key.Down);
            });
            AddStep("note the selection", () =>
            {
                selectedId = overlay.ActiveDetailView!.SelectedRow!.Beatmap.Id;
                progressRequests = receivedRequests.OfType<GetBeatmapCollectionProgressRequest>().Count();
            });
            AddAssert("moved down", () => selectedId, () => Is.EqualTo(3));

            AddStep("rebuild", () => overlay.ActiveDetailView!.ApplyUpdatedDetail(overlay.ActiveDetailView.Detail!));
            AddAssert("same map selected", () => overlay.ActiveDetailView!.SelectedRow?.Beatmap.Id == selectedId);
            AddAssert("progress not asked for again", () => receivedRequests.OfType<GetBeatmapCollectionProgressRequest>().Count() == progressRequests);

            AddStep("keys on another tab", () =>
            {
                overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.Stats);
                InputManager.Key(Key.Down);
            });
            AddAssert("selection unmoved", () => overlay.ActiveDetailView!.SelectedRow?.Beatmap.Id == selectedId);
            AddStep("filters", () => overlay.ActiveDetailView!.ToggleFilterDrawer());
            AddAssert("back on maps with the drawer open", () => overlay.ActiveDetailView!.ActiveTab == OnlineCollectionDetailTab.Maps && overlay.ActiveDetailView!.FilterDrawerOpen);

            AddStep("open a menu", () => overlay.ActiveDetailView!.ShowDownloadMenu());
            AddAssert("menu open", () => overlay.ActiveDetailView!.OpenFlyout != null);
            AddStep("back", () => overlay.OnPressed(new KeyBindingPressEvent<GlobalAction>(new InputState(), GlobalAction.Back)));
            AddAssert("menu closed, collection still open", () => overlay.ActiveDetailView != null && overlay.ActiveDetailView.OpenFlyout == null);
            AddStep("back again", () => overlay.OnPressed(new KeyBindingPressEvent<GlobalAction>(new InputState(), GlobalAction.Back)));
            AddAssert("collection closed", () => overlay.ActiveDetailView == null);
        }

        [Test]
        public void TestListFailuresAreReportedAndRetryable()
        {
            RoundedButton moreButton() => overlay.ChildrenOfType<RoundedButton>().Single(b => b.Text.ToString() == "Couldn't load more. Retry");

            AddStep("browse with a broken second page", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req =>
                {
                    switch (req)
                    {
                        case SearchBeatmapCollectionsRequest search when search.Page > 1:
                            search.TriggerFailure(new APIException("offline simulated error", null));
                            return true;

                        case SearchBeatmapCollectionsRequest search:
                            search.TriggerSuccess(new APIBeatmapCollectionList
                            {
                                Collections = new List<APIBeatmapCollection>
                                {
                                    new APIBeatmapCollection { Id = 42, OwnerId = 999, OwnerName = "curator", Name = "First page", IsPublic = true },
                                },
                                HasMore = true,
                            });
                            return true;

                        case SetBeatmapCollectionFavouriteRequest favourite:
                            favourite.TriggerFailure(new APIException("slow down", null, HttpStatusCode.TooManyRequests));
                            return true;
                    }

                    return handleOffline(req, myId, mapCount: 1);
                };
                overlay.ShowBrowse();
            });
            AddUntilStep("list loaded", () => overlay.Status == OnlineBeatmapCollectionsOverlay.ListStatus.Loaded);

            AddStep("load more", () => overlay.LoadMore());
            AddUntilStep("failure offered as retry", () => moreButton().Enabled.Value && moreButton().Alpha > 0);
            AddStep("retry", () => moreButton().TriggerClick());
            AddUntilStep("second page asked for again", () => receivedRequests.OfType<SearchBeatmapCollectionsRequest>().Count(r => r.Page == 2) == 2);

            AddStep("favourite", () => overlay.ToggleFavourite(overlay.Collections[0]));
            AddUntilStep("told to slow down", () => overlay.ListNotice.ToString() == OnlineBeatmapCollectionStrings.ActionRateLimited.ToString());
            AddAssert("favourite put back", () => !overlay.Collections[0].IsFavourite);
        }

        [Test]
        public void TestNarrowWindowKeepsTagChipsAndHeaderInside()
        {
            var tags = new[] { "stream", "warmup", "accuracy", "tournament", "consistency", "readingpractice", "fingercontrol", "slowjump" };

            AddStep("narrow viewport", () =>
            {
                viewportHost.RelativeSizeAxes = Axes.None;
                viewportHost.Size = new Vector2(700, 500);
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 3);
                overlay.ShowBrowse();
            });
            AddStep("many tag filters", () =>
            {
                foreach (string tag in tags)
                    overlay.ToggleTagFilter(new APIBeatmapCollectionTag("skill", tag), immediate: false);
            });
            AddUntilStep("overlay settled", () => panelBounds().Width < 700);

            IEnumerable<CollectionPillButton> chips() => overlay.ChildrenOfType<CollectionPillButton>().Where(p => labelOf(p).StartsWith('#'));

            AddUntilStep("chips inside the panel", () => chips().Count() == tags.Length && chips().All(c => isInside(panelBounds(), c)));
            AddUntilStep("cards start below the chips", () => overlay.ChildrenOfType<DrawableOnlineCollectionCard>().First().ScreenSpaceDrawQuad.AABBFloat.Top
                                                            >= chips().Max(c => c.ScreenSpaceDrawQuad.AABBFloat.Bottom));

            OsuTextBox tagBox() => overlay.ChildrenOfType<OsuTextBox>().Single(b => b.PlaceholderText.ToString() == "+tag (cat:val)");

            AddStep("clear filters", () => overlay.ClearFilters(immediate: false));
            AddStep("click the tag box", () =>
            {
                InputManager.MoveMouseTo(tagBox());
                InputManager.Click(MouseButton.Left);
            });
            AddStep("type a long tag", () => tagBox().Text = "purpose:warmup");
            AddStep("press enter", () => InputManager.Key(Key.Enter));
            AddAssert("accepted whole", () => overlay.SelectedTags.Single().Value == "warmup" && overlay.SelectedTags.Single().Category == "purpose");

            AddStep("open a collection", () => overlay.OpenCollection(42));
            AddUntilStep("detail loaded", () => overlay.ActiveDetailView?.Progress != null);
            AddUntilStep("header text inside the panel", () => overlay.ActiveDetailView!.ChildrenOfType<OsuSpriteText>()
                                                                     .Where(t => t.Text.ToEnglish().StartsWith('#') || t.Text.ToEnglish().Contains("passed"))
                                                                     .All(t => isInside(panelBounds(), t)));
            AddStep("smart picks", () => overlay.ActiveDetailView!.SetActiveTab(OnlineCollectionDetailTab.SmartPicks));
            AddUntilStep("mod pills inside the panel", () => overlay.ActiveDetailView!.ChildrenOfType<OnlineCollectionSmartPicksPanel>().Single()
                                                                   .ChildrenOfType<CollectionPillButton>().All(p => isInside(panelBounds(), p)));
        }

        [Test]
        public void TestDynamicTabFiltersSortsAndShowsRules()
        {
            var now = DateTimeOffset.UtcNow;

            AddStep("three dynamic collections", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req =>
                {
                    if (req is GetDynamicCollectionsRequest list)
                    {
                        list.TriggerSuccess(new APIDynamicCollectionList
                        {
                            DynamicCollections = new List<APIDynamicCollection>
                            {
                                new APIDynamicCollection
                                {
                                    Id = 601, Name = "Chokes", UpdatedAt = now.AddHours(-2),
                                    Rules = new APIDynamicCollectionRules { Ruleset = "osu", State = "passed", MinMisses = 1, MaxMisses = 1 },
                                },
                                new APIDynamicCollection
                                {
                                    Id = 602, Name = "Farm 6 stars", UpdatedAt = now.AddDays(-3),
                                    Rules = new APIDynamicCollectionRules { Ruleset = "osu", MinStars = 6, MaxStars = 7, MinBpm = 180 },
                                },
                                new APIDynamicCollection
                                {
                                    Id = 603, Name = "Mania backlog", UpdatedAt = now.AddMinutes(-5),
                                    Rules = new APIDynamicCollectionRules { Ruleset = "mania", State = "unplayed", NewDays = 30 },
                                },
                            },
                        });
                        return true;
                    }

                    return handleOffline(req, myId, mapCount: 3);
                };
                overlay.ShowBrowse();
                overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Dynamic;
            });
            AddUntilStep("all shown, most recently updated first", () => shown(), () => Is.EqualTo(new[] { "Mania backlog", "Chokes", "Farm 6 stars" }));
            AddAssert("dynamic toolbar shown", () => overlay.ChildrenOfType<OnlineCollectionLeaderboardPanel.ToolbarDropdown<DynamicCollectionSort>>().Single().IsPresent);
            AddAssert("slots used", () => toolbarShows("3 / 30 saved"));

            AddAssert("rules as chips", () => card("Farm 6 stars").ChildrenOfType<Container>().Single(c => c.Name == "rule chips")
                                                                  .ChildrenOfType<SpriteText>().Select(t => t.Text.ToEnglish()),
                () => Is.EqualTo(new[] { "osu!", "6–7★", "180+ BPM" }));
            AddAssert("when it was updated", () => card("Farm 6 stars").ChildrenOfType<SpriteText>().Any(t => t.Text.ToEnglish() == "Updated 3d ago"));

            AddStep("search a rule", () => overlay.SetDynamicSearch("unplayed"));
            AddAssert("found by its rule", () => shown(), () => Is.EqualTo(new[] { "Mania backlog" }));
            AddAssert("count of shown", () => toolbarShows("1 of 3 shown"));

            AddStep("osu! only", () =>
            {
                overlay.SetDynamicSearch(string.Empty);
                overlay.SetDynamicRuleset("osu");
            });
            AddAssert("mania hidden", () => shown(), () => Is.EqualTo(new[] { "Chokes", "Farm 6 stars" }));

            AddStep("star rules", () => overlay.ChildrenOfType<OnlineCollectionLeaderboardPanel.ToolbarDropdown<DynamicCollectionCriteriaFilter>>().Single()
                                               .Current.Value = DynamicCollectionCriteriaFilter.Stars);
            AddAssert("only the star range", () => shown(), () => Is.EqualTo(new[] { "Farm 6 stars" }));

            AddStep("mania with star rules", () => overlay.SetDynamicRuleset("mania"));
            AddUntilStep("nothing matches, offer to clear", () => overlay.Status == OnlineBeatmapCollectionsOverlay.ListStatus.Empty
                                                                  && overlay.ChildrenOfType<RoundedButton>().Any(b => b.IsPresent && b.Text.ToString() == "Clear filters"));
            AddStep("clear", () => overlay.ChildrenOfType<RoundedButton>().First(b => b.IsPresent && b.Text.ToString() == "Clear filters").TriggerClick());
            AddAssert("all back", () => shown().Length == 3 && overlay.Status == OnlineBeatmapCollectionsOverlay.ListStatus.Loaded);

            AddStep("sort by name", () => overlay.ChildrenOfType<OnlineCollectionLeaderboardPanel.ToolbarDropdown<DynamicCollectionSort>>().Single()
                                                 .Current.Value = DynamicCollectionSort.Name);
            AddAssert("by name", () => shown(), () => Is.EqualTo(new[] { "Chokes", "Farm 6 stars", "Mania backlog" }));
            AddStep("sort back", () => overlay.ChildrenOfType<OnlineCollectionLeaderboardPanel.ToolbarDropdown<DynamicCollectionSort>>().Single()
                                              .Current.Value = DynamicCollectionSort.Updated);

            AddStep("edit rules from the card", () => card("Chokes").ChildrenOfType<IconButton>().Single(b => b.TooltipText.ToString() == "Edit rules").TriggerClick());
            AddUntilStep("rules editor open", () => overlay.ChildrenOfType<OnlineDynamicCollectionView>().SingleOrDefault()?.IsLoaded == true);

            string[] shown() => overlay.VisibleDynamicCollections.Select(c => c.Name).ToArray();

            DrawableOnlineCollectionCard card(string name) => overlay.ChildrenOfType<DrawableOnlineCollectionCard>().Single(c => c.Collection.Name == name);

            bool toolbarShows(string text) => overlay.ChildrenOfType<SpriteText>().Any(t => t.IsPresent && t.Text.ToEnglish() == text);
        }

        [Test]
        public void TestDynamicDeleteAsksFirst()
        {
            AddStep("configure handlers", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => handleOffline(req, myId, mapCount: 3);
                overlay.ShowBrowse();
                overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Dynamic;
            });
            AddUntilStep("dynamic collections loaded", () => overlay.DynamicCollections.Count == 1);
            openDynamicRules();
            AddUntilStep("editor loaded", () => overlay.ChildrenOfType<OnlineDynamicCollectionView>().SingleOrDefault()?.IsLoaded == true);
            AddStep("click delete", () => overlay.ChildrenOfType<OnlineDynamicCollectionView>().Single()
                                                 .ChildrenOfType<IconButton>().Single(b => b.Icon.Equals(FontAwesome.Solid.Trash)).TriggerClick());
            AddUntilStep("confirmation shown", () => dialogOverlay.CurrentDialog is OnlineCollectionDeleteDialog);
            AddAssert("nothing deleted yet", () => !receivedRequests.OfType<DeleteDynamicCollectionRequest>().Any());
            AddStep("dismiss", () => dialogOverlay.Hide());
        }

        private void openOwnDetail(int mapCount, Func<APIRequest, bool>? first = null)
        {
            AddStep("open own collection", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req => first?.Invoke(req) == true || handleOffline(req, myId, mapCount);
                overlay.ShowBrowse();
                overlay.OpenCollection(42);
            });
            AddUntilStep("detail loaded", () => overlay.ActiveDetailView?.Status == OnlineCollectionDetailView.DetailStatus.Loaded);
        }

        private static string labelOf(CollectionPillButton pill) => pill.ChildrenOfType<OsuSpriteText>().FirstOrDefault()?.Text.ToString() ?? string.Empty;

        private static CollectionPillButton pillIn(Drawable parent, string label) => parent.ChildrenOfType<CollectionPillButton>().Single(p => labelOf(p) == label);

        private static string[] modGroup(Drawable panel, string type)
            => panel.ChildrenOfType<CollectionModPicker>().Single()
                    .ChildrenOfType<FillFlowContainer>()
                    .Where(f => f.Name == $"{type} mods")
                    .SelectMany(f => f.ChildrenOfType<OsuClickableContainer>())
                    .Select(c => c.ChildrenOfType<SpriteText>().First().Text.ToString())
                    .ToArray();

        /// <summary>
        /// A mod or mode chip in a panel's mod picker, by its text.
        /// </summary>
        private static OsuClickableContainer chipIn(Drawable panel, string label)
            => panel.ChildrenOfType<CollectionModPicker>().Single()
                    .ChildrenOfType<OsuClickableContainer>()
                    .Single(c => c.ChildrenOfType<SpriteText>().FirstOrDefault()?.Text.ToString() == label);

        private static string buttonLabel(Drawable panel) => panel.ChildrenOfType<CollectionModButton>().Single().ChildrenOfType<SpriteText>().First().Text.ToString();

        private static bool isFilled(Drawable button, Color4 colour) => button.ChildrenOfType<Box>().First().Colour.Equals((ColourInfo)colour);

        private RectangleF panelBounds() => overlay.ChildrenOfType<Container>().First(c => c.CornerRadius == 12).ScreenSpaceDrawQuad.AABBFloat;

        private static bool isInside(RectangleF bounds, Drawable drawable) => bounds.Inflate(0.5f).Contains(drawable.ScreenSpaceDrawQuad.AABBFloat);

        #endregion

        private void captureFrame(string dir, string filename)
        {
            System.Threading.Tasks.Task<Image<SixLabors.ImageSharp.PixelFormats.Rgba32>>? screenshotTask = null;

            AddStep($"start capture {filename}", () =>
            {
                if (host.Window == null)
                {
                    screenshotTask = null;
                    return;
                }

                try
                {
                    screenshotTask = host.TakeScreenshotAsync();
                }
                catch
                {
                    screenshotTask = null;
                }
            });

            AddUntilStep($"wait capture {filename}", () => screenshotTask == null || screenshotTask.IsCompleted);

            AddStep($"save capture {filename}", () =>
            {
                if (screenshotTask is { IsCompletedSuccessfully: true })
                {
                    using var img = screenshotTask.GetResultSafely();
                    img?.SaveAsPng(Path.Combine(dir, filename));
                }
            });
        }

        private static bool handleOffline(APIRequest req, long myId, int mapCount)
        {
            switch (req)
            {
                case SearchBeatmapCollectionsRequest search:
                    search.TriggerSuccess(new APIBeatmapCollectionList
                    {
                        Collections = new List<APIBeatmapCollection>
                        {
                            new APIBeatmapCollection
                            {
                                Id = 42,
                                OwnerId = myId,
                                OwnerName = "player",
                                Name = "Extremely Long Collection Title That Tests Clean Truncation Without Ever Clipping Or Overflowing The Compact 840x540 Panel",
                                Description = "Offline test collection with missing artwork (cover 0), tags, and accent.",
                                IsPublic = true,
                                BeatmapCount = mapCount,
                                CoverBeatmapSetId = 0, // Missing art test
                                AverageStars = 6.12,
                                MinBpm = 175,
                                MaxBpm = 220,
                                DurationSeconds = 1240,
                                Revision = 4,
                                AccentColour = "#a58cff",
                                IsSubscribed = true,
                                UnseenChanges = 2,
                                Tags = new List<APIBeatmapCollectionTag>
                                {
                                    new APIBeatmapCollectionTag("skill", "stream"),
                                    new APIBeatmapCollectionTag("purpose", "warmup"),
                                },
                            },
                            new APIBeatmapCollection
                            {
                                Id = 43,
                                OwnerId = 999,
                                OwnerName = "curator",
                                Name = "Tech & Finger Control",
                                Description = "Short collection for warmups.",
                                IsPublic = true,
                                BeatmapCount = 3,
                                CoverBeatmapSetId = 0,
                                AverageStars = 5.4,
                                MinBpm = 160,
                                MaxBpm = 190,
                                DurationSeconds = 420,
                                AccentColour = "#81f5d0",
                            },
                        },
                        HasMore = false,
                    });
                    return true;

                case GetSubscribedBeatmapCollectionsRequest sub:
                    sub.TriggerSuccess(new APIBeatmapCollectionList { Collections = new List<APIBeatmapCollection>(), HasMore = false });
                    return true;

                case GetBeatmapCollectionUpdatesRequest upd:
                    upd.TriggerSuccess(new APIBeatmapCollectionUpdatesSummary { UnseenCollections = 1, UnseenChanges = 2 });
                    return true;

                case GetBeatmapCollectionRequest get:
                    var beatmaps = Enumerable.Range(1, mapCount).Select(i => new APIBeatmapCollectionBeatmap
                    {
                        Id = i,
                        BeatmapSetId = 0, // Zero external cover requests!
                        Title = i == 1 ? "Very Long Beatmap Song Title That Must Truncate Gracefully Inside Compact Rows" : $"Offline Song {i}",
                        Artist = "Offline Artist",
                        Mapper = "OfflineMapper",
                        Difficulty = $"Extra {i}",
                        Stars = 4.0 + (i % 50) * 0.1,
                        Bpm = 160 + (i % 8) * 10,
                        LengthSeconds = 120 + (i % 120),
                        Ruleset = "osu",
                        Status = "ranked",
                    }).ToList();

                    get.TriggerSuccess(new APIBeatmapCollectionDetail
                    {
                        Id = get.CollectionId,
                        OwnerId = myId,
                        OwnerName = "player",
                        Name = mapCount > 100
                            ? "500-Map Stress Collection With A Very Long Title To Verify Truncation And Compact Header Fit"
                            : "Stream & Tech Warmups",
                        Description = "Curated offline test collection with progressive disclosure.",
                        IsPublic = true,
                        BeatmapCount = mapCount,
                        CoverBeatmapSetId = 0,
                        AverageStars = 6.12,
                        MinBpm = 160,
                        MaxBpm = 230,
                        DurationSeconds = beatmaps.Sum(b => b.LengthSeconds),
                        Revision = 4,
                        AccentColour = "#a58cff",
                        IsSubscribed = true,
                        UnseenChanges = 2,
                        Tags = new List<APIBeatmapCollectionTag>
                        {
                            new APIBeatmapCollectionTag("skill", "stream"),
                            new APIBeatmapCollectionTag("purpose", "warmup"),
                        },
                        Beatmaps = beatmaps,
                    });
                    return true;

                case GetBeatmapCollectionProgressRequest prog:
                    prog.TriggerSuccess(new APIBeatmapCollectionProgress
                    {
                        Revision = 4,
                        Variant = "vanilla",
                        Total = mapCount,
                        Played = 3,
                        Passed = 2,
                        FullCombos = 1,
                        Ss = 1,
                        RankedScore = 48_250_000,
                        RankedMaps = mapCount,
                        Completion = 2.0 / Math.Max(1, mapCount),
                        Continue = new List<long> { 2, 3 },
                        Beatmaps = new List<APIBeatmapCollectionBeatmapProgress>
                        {
                            new APIBeatmapCollectionBeatmapProgress { BeatmapId = 1, Played = true, Passed = true, FullCombo = true, Ss = true, Score = 25_000_000, Accuracy = 1.0, Grade = "XH", Misses = 0 },
                            new APIBeatmapCollectionBeatmapProgress { BeatmapId = 2, Played = true, Passed = false, FullCombo = false, Ss = false, Score = null, Accuracy = null, Grade = null, Misses = 2 },
                        },
                    });
                    return true;

                case GetBeatmapCollectionPotentialRequest pot:
                    pot.TriggerSuccess(new APIBeatmapCollectionPotential
                    {
                        Revision = 4,
                        Ruleset = "osu",
                        Mods = string.IsNullOrWhiteSpace(pot.Mods)
                            ? new List<string>()
                            : pot.Mods.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                        TotalCandidates = mapCount,
                        Evaluated = Math.Min(30, mapCount),
                        ColdStart = false,
                        Items = new List<APIBeatmapCollectionPotentialItem>
                        {
                            new APIBeatmapCollectionPotentialItem
                            {
                                BeatmapId = 2,
                                BeatmapSetId = 0,
                                Title = "Offline Song 2",
                                Artist = "Offline Artist",
                                Difficulty = "Extra 2",
                                Kind = "near_fc",
                                CurrentScore = 14_200_000,
                                TargetScore = 15_620_000,
                                Gain = 1_420_000,
                                Value = 15_620_000,
                                GainPerMinute = 580_000,
                                TargetAccuracy = 98.8,
                                Stars = 5.2,
                                LengthSeconds = 147,
                                Achievability = "within_range",
                                Breaks = 1,
                            },
                        },
                    });
                    return true;

                case GetBeatmapCollectionStatsRequest statsReq:
                    statsReq.TriggerSuccess(new APIBeatmapCollectionStats
                    {
                        Revision = 4,
                        BeatmapCount = mapCount,
                        BeatmapSetCount = Math.Max(1, mapCount / 2),
                        TotalLengthSeconds = mapCount * 150,
                        Stars = new APIBeatmapCollectionStatDistribution
                        {
                            Min = 4.1,
                            Max = 8.9,
                            Median = 6.0,
                            Mean = 6.12,
                            Buckets = new List<APIBeatmapCollectionStatBucket>
                            {
                                new APIBeatmapCollectionStatBucket { From = 4, To = 5, Count = Math.Max(1, mapCount / 5) },
                                new APIBeatmapCollectionStatBucket { From = 5, To = 6, Count = Math.Max(1, mapCount / 3) },
                                new APIBeatmapCollectionStatBucket { From = 6, To = 7, Count = Math.Max(1, mapCount / 3) },
                                new APIBeatmapCollectionStatBucket { From = 7, To = 8, Count = Math.Max(1, mapCount / 7) },
                            },
                        },
                        Bpm = new APIBeatmapCollectionStatDistribution
                        {
                            Min = 160,
                            Max = 230,
                            Median = 190,
                            Buckets = new List<APIBeatmapCollectionStatBucket>
                            {
                                new APIBeatmapCollectionStatBucket { From = 160, To = 180, Count = Math.Max(1, mapCount / 4) },
                                new APIBeatmapCollectionStatBucket { From = 180, To = 200, Count = Math.Max(1, mapCount / 2) },
                                new APIBeatmapCollectionStatBucket { From = 200, To = 220, Count = Math.Max(1, mapCount / 4) },
                            },
                        },
                        Download = new APIBeatmapCollectionDownloadInfo { Available = false, Reason = "Archive sizes unavailable" },
                    });
                    return true;

                case GetBeatmapCollectionLeaderboardRequest lbReq:
                    lbReq.TriggerSuccess(new APIBeatmapCollectionLeaderboard
                    {
                        Revision = 4,
                        Metric = lbReq.Metric,
                        Ruleset = "osu",
                        Scope = lbReq.Scope,
                        Period = lbReq.Period,
                        MapCount = mapCount,
                        Page = 1,
                        HasMore = false,
                        Me = new APIBeatmapCollectionLeaderboardEntry { Rank = 2, UserId = 0, Username = "player", RankedScore = 48_250_000, Completions = 2, FullCombos = 1, AverageAccuracy = 0.9865 },
                        Entries = new List<APIBeatmapCollectionLeaderboardEntry>
                        {
                            new APIBeatmapCollectionLeaderboardEntry { Rank = 1, UserId = 0, Username = "TopAce", RankedScore = 92_100_000, Completions = 6, FullCombos = 5, AverageAccuracy = 0.9942 },
                            new APIBeatmapCollectionLeaderboardEntry { Rank = 2, UserId = 0, Username = "player", RankedScore = 48_250_000, Completions = 2, FullCombos = 1, AverageAccuracy = 0.9865 },
                        },
                    });
                    return true;

                case GetBeatmapCollectionChangesRequest chReq:
                    chReq.TriggerSuccess(new APIBeatmapCollectionChangesResponse
                    {
                        Revision = 4,
                        Since = 2,
                        Reset = false,
                        HasMore = false,
                        Changes = new List<APIBeatmapCollectionChange>
                        {
                            new APIBeatmapCollectionChange { Revision = 3, At = DateTimeOffset.UtcNow.AddHours(-3), Added = new List<long> { 5, 6 } },
                            new APIBeatmapCollectionChange { Revision = 4, At = DateTimeOffset.UtcNow.AddMinutes(-20), Fields = new List<string> { "tags", "appearance" } },
                        },
                    });
                    return true;

                case SetBeatmapCollectionSubscriptionRequest subToggle:
                    subToggle.TriggerSuccess();
                    return true;

                case GetDynamicCollectionsRequest dynList:
                    dynList.TriggerSuccess(new APIDynamicCollectionList
                    {
                        DynamicCollections = new List<APIDynamicCollection>
                        {
                            new APIDynamicCollection
                            {
                                Id = 501,
                                Name = "One-Miss Chokes",
                                Rules = new APIDynamicCollectionRules { Ruleset = "osu", State = "passed", MinMisses = 1, MaxMisses = 1, Sort = "headroom", Limit = 100 },
                            },
                        },
                    });
                    return true;

                case GetDynamicCollectionRequest dynEval:
                    dynEval.TriggerSuccess(new APIDynamicCollectionEvaluation
                    {
                        Id = dynEval.DynamicCollectionId,
                        Name = "One-Miss Chokes",
                        Total = 2,
                        Truncated = false,
                        Beatmaps = new List<APIDynamicCollectionBeatmap>
                        {
                            new APIDynamicCollectionBeatmap { Id = 10, BeatmapSetId = 123, Title = "Choke Map A", Artist = "Artist A", Difficulty = "Insane", Stars = 6.1, Ruleset = "osu", Misses = 1, Accuracy = 0.985, Value = 28_500_000 },
                            new APIDynamicCollectionBeatmap { Id = 11, BeatmapSetId = 0, Title = "Choke Map B", Artist = "Artist B", Difficulty = "Extra", Stars = 6.7, Ruleset = "osu", Misses = 1, Accuracy = 0.979, Value = 34_100_000 },
                        },
                    });
                    return true;

                case GetCollectionFilterPresetsRequest presetsReq:
                    presetsReq.TriggerSuccess(new APIBeatmapCollectionFilterPresetList
                    {
                        Presets = new List<APIBeatmapCollectionFilterPreset>
                        {
                            new APIBeatmapCollectionFilterPreset
                            {
                                Id = 1,
                                Name = "Unplayed 6★+",
                                Filters = new APIBeatmapCollectionFilterValues { MinStars = 6, State = "unplayed" },
                            },
                        },
                    });
                    return true;
            }

            return false;
        }
    }
}
