// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.IO.Stores;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.BeatmapCollections;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// Interaction tests for <see cref="OnlineCollectionDetailView"/>: stats, live installed state and filter, downloading missing maps,
    /// play menu, favourites, the ⋯ menu, owner drag-and-drop ordering and layout at compact sizes.
    /// </summary>
    public partial class TestSceneOnlineCollectionDetail : OsuManualInputManagerTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Aquamarine);

        private TestDownloader downloader = null!;

        private readonly List<APIRequest> requests = new List<APIRequest>();
        private readonly HashSet<long> installed = new HashSet<long>();
        private readonly List<APIBeatmapCollectionDetail> changes = new List<APIBeatmapCollectionDetail>();
        private readonly List<APIBeatmapCollectionDetail> deleteRequests = new List<APIBeatmapCollectionDetail>();
        private readonly List<APIBeatmapCollectionDetail> editRequests = new List<APIBeatmapCollectionDetail>();
        private readonly List<OnlineCollectionPlayQueue> plays = new List<OnlineCollectionPlayQueue>();

        private Container host = null!;
        private OnlineCollectionDetailView view = null!;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            // Covers and avatars resolve to nothing: these tests stay offline.
            dependencies.Cache(new LargeTextureStore(dependencies.Get<IRenderer>()));
            dependencies.Cache(new OnlineAssetCachingStore(dependencies.Get<GameHost>(), dependencies.Get<RealmAccess>(), new OfflineStore()));
            // The scene's own (dummy) API, not the host game's.
            dependencies.CacheAs<BeatmapModelDownloader>(downloader = new TestDownloader(dependencies.Get<BeatmapManager>(), dependencies.Get<IAPIProvider>()));
            return dependencies;
        }

        [SetUp]
        public void SetUp() => Schedule(() =>
        {
            requests.Clear();
            installed.Clear();
            changes.Clear();
            deleteRequests.Clear();
            editRequests.Clear();
            plays.Clear();
            downloader.Reset();

            dummyAPI.Login("player", "password");
            dummyAPI.HandleRequest = request =>
            {
                // Downloads are driven by the test through TestDownloadRequest.
                if (request is ArchiveDownloadRequest<IBeatmapSetInfo>)
                    return true;

                // Held for the test to answer.
                requests.Add(request);
                return true;
            };

            Child = host = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(840, 464),
            };
        });

        private long myId => dummyAPI.LocalUser.Value.OnlineID;

        private void loadView(bool own = true, bool isPublic = true, int count = 4, Action<APIBeatmapCollectionDetail>? configure = null, APIBeatmapCollectionBeatmap? currentDifficulty = null)
        {
            AddStep("load detail", () =>
            {
                var detail = makeDetail(own ? myId : 999, isPublic, count);
                configure?.Invoke(detail);

                host.Child = view = new OnlineCollectionDetailView(detail.Id, currentDifficulty, ids => ids.Where(installed.Contains).ToHashSet(), detail)
                {
                    DetailChanged = changes.Add,
                    DeleteRequested = deleteRequests.Add,
                    EditRequested = editRequests.Add,
                    CopyShareLink = _ => { },
                    PlayRequested = plays.Add,
                };
            });
            AddUntilStep("loaded", () => view.IsLoaded && view.Rows.Count == count);
        }

        private static APIBeatmapCollectionDetail makeDetail(long ownerId, bool isPublic, int count)
        {
            var beatmaps = new List<APIBeatmapCollectionBeatmap>();

            for (int i = 1; i <= count; i++)
            {
                beatmaps.Add(new APIBeatmapCollectionBeatmap
                {
                    Id = i,
                    // maps 1 and 2 share a set.
                    BeatmapSetId = i <= 2 ? 100 : i * 100,
                    Title = $"Long Song Title Number {i}",
                    Artist = "Some Artist",
                    Difficulty = $"Diff {i}",
                    Stars = 3 + i,
                    Bpm = 160 + i * 10,
                    LengthSeconds = 120 + i * 30,
                    Ruleset = "osu",
                });
            }

            return new APIBeatmapCollectionDetail
            {
                Id = 42,
                OwnerId = ownerId,
                OwnerName = "owner",
                Name = "Evening warmups for streams and tech",
                Description = "A compact set of maps.",
                IsPublic = isPublic,
                BeatmapCount = count,
                CoverBeatmapSetId = 100,
                FavouriteCount = 7,
                Beatmaps = beatmaps,
            };
        }

        private T? lastRequest<T>() where T : APIRequest => requests.OfType<T>().LastOrDefault();

        private void click(Func<Drawable> target)
        {
            AddStep("move to target", () => InputManager.MoveMouseTo(target()));
            AddStep("click", () => InputManager.Click(MouseButton.Left));
        }

        private RoundedButton headerButton(Func<string> text) => view.ChildrenOfType<RoundedButton>().First(b => b.Text.ToString() == text());

        /// <summary>
        /// All text in the open menu, without spaces (text flows split words into separate sprites).
        /// </summary>
        private string flyoutText() => view.OpenFlyout == null
            ? string.Empty
            : string.Concat(view.OpenFlyout.ChildrenOfType<SpriteText>().Where(t => t.IsPresent).Select(t => t.Text.ToString())).Replace(" ", string.Empty);

        private static string squash(string text) => text.Replace(" ", string.Empty);

        private long[] rowOrder() => view.Rows.Select(r => r.Beatmap.Id).ToArray();

        #region Stats, installed, filter

        [Test]
        public void TestStatsAndLiveInstalledState()
        {
            AddStep("maps 1 and 3 installed", () => installed.UnionWith(new long[] { 1, 3 }));
            loadView();

            AddAssert("stats shown from beatmaps", () => view.StatsDisplay, () => Is.EqualTo("5.50|170–200|13:00"));
            AddAssert("indicator 2/4", () => view.ChildrenOfType<OnlineCollectionInstalledIndicator>().Single().Text.ToString(), () => Is.EqualTo("2/4 installed"));
            AddAssert("row buttons reflect installed", () => view.Rows.Select(r => r.ChildrenOfType<RoundedButton>().Single().Text.ToString()),
                () => Is.EqualTo(new[] { "Open", "Download", "Open", "Download" }));

            AddStep("map 2 gets installed", () =>
            {
                installed.Add(2);
                view.RefreshInstalled();
            });

            AddAssert("indicator 3/4", () => view.InstalledCount, () => Is.EqualTo(3));
            AddAssert("row 2 now opens", () => view.Rows[1].ChildrenOfType<RoundedButton>().Single().Text.ToString(), () => Is.EqualTo("Open"));
        }

        [Test]
        public void TestInstalledOnlyFilter()
        {
            AddStep("maps 2 and 4 installed", () => installed.UnionWith(new long[] { 2, 4 }));
            loadView();

            click(() => view.ChildrenOfType<OnlineCollectionFilterToggle>().Single());

            AddAssert("filter on", () => view.InstalledOnly.Value);
            AddUntilStep("only installed rows present", () => view.Rows.Where(r => r.IsPresent).Select(r => r.Beatmap.Id), () => Is.EqualTo(new long[] { 2, 4 }));
            AddAssert("selection moved to a visible row", () => view.SelectedRow?.Beatmap.Id, () => Is.EqualTo(2));

            AddStep("press down", () => InputManager.Key(Key.Down));
            AddAssert("keyboard skips hidden rows", () => view.SelectedRow?.Beatmap.Id, () => Is.EqualTo(4));

            AddStep("map 1 installed while filtered", () =>
            {
                installed.Add(1);
                view.RefreshInstalled();
            });
            AddUntilStep("newly installed row appears", () => view.Rows.Where(r => r.IsPresent).Select(r => r.Beatmap.Id), () => Is.EqualTo(new long[] { 1, 2, 4 }));

            AddStep("nothing installed", () =>
            {
                installed.Clear();
                view.RefreshInstalled();
            });
            AddUntilStep("empty message shown", () => view.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString() == OnlineCollectionDetailStrings.NoInstalledMaps.ToString() && t.Alpha > 0));

            click(() => view.ChildrenOfType<OnlineCollectionFilterToggle>().Single());
            AddUntilStep("all rows back", () => view.Rows.Count(r => r.IsPresent), () => Is.EqualTo(4));
        }

        #endregion

        #region Download missing

        [Test]
        public void TestDownloadMissingDeduplicatesSetsAndTracksProgress()
        {
            AddStep("map 3 installed", () => installed.Add(3));
            loadView();

            click(() => headerButton(() => OnlineCollectionDetailStrings.DownloadMissing.ToString()));
            AddUntilStep("download menu open", () => view.OpenFlyout?.ChildrenOfType<OnlineCollectionDownloadPanel>().Any() == true);
            AddAssert("panel describes missing", () => flyoutText(), () => Does.Contain(squash("3 missing difficulties from 2 beatmap sets.")));

            click(() => view.OpenFlyout!.ChildrenOfType<RoundedButton>().First(b => b.Text.ToString() == OnlineCollectionDetailStrings.DownloadAll.ToString()));

            AddUntilStep("one download per set", () => downloader.Requested.Select(s => (long)s.OnlineID), () => Is.EqualTo(new long[] { 100, 400 }));
            AddAssert("download named for notifications", () => downloader.Requested[0].Metadata.Title, () => Is.EqualTo("Long Song Title Number 1"));
            AddAssert("queue active", () => view.DownloadQueue.IsActive);

            AddStep("set 100 at 50%", () => downloader.Get(100).SetProgress(0.5f));
            AddUntilStep("overall progress 25%", () => view.DownloadQueue.OverallProgress, () => Is.EqualTo(0.25f).Within(0.001f));
            AddUntilStep("button shows progress", () => view.ChildrenOfType<RoundedButton>().Any(b => b.Text.ToString() == "Downloading 25%"));

            AddStep("set 400 fails", () => downloader.Get(400).Fail(new WebException("boom")));
            AddUntilStep("failure recorded", () => view.DownloadQueue.FailedCount, () => Is.EqualTo(1));

            AddStep("set 100 imported", () =>
            {
                installed.UnionWith(new long[] { 1, 2 });
                view.RefreshInstalled();
            });

            AddUntilStep("set 100 done", () => view.DownloadQueue.Entries.Single(e => e.SetId == 100).State, () => Is.EqualTo(OnlineCollectionDownloadQueue.EntryState.Done));
            AddAssert("queue idle", () => !view.DownloadQueue.IsActive);
            AddUntilStep("failure listed with retry", () => view.OpenFlyout!.ChildrenOfType<RoundedButton>().Any(b => b.Text.ToString() == OnlineCollectionDetailStrings.RetryFailed.ToString() && b.Alpha > 0));
            AddAssert("failed set named", () => flyoutText(), () => Does.Contain(squash("Some Artist - Long Song Title Number 4")));

            click(() => view.OpenFlyout!.ChildrenOfType<RoundedButton>().First(b => b.Text.ToString() == OnlineCollectionDetailStrings.RetryFailed.ToString()));
            AddUntilStep("failed set requested again", () => downloader.Requested.Count(s => s.OnlineID == 400), () => Is.EqualTo(2));

            AddStep("set 400 imported", () =>
            {
                installed.Add(4);
                view.RefreshInstalled();
            });
            AddUntilStep("all installed", () => view.InstalledCount, () => Is.EqualTo(4));
            AddUntilStep("download button gives way to the chip", () => !view.ChildrenOfType<RoundedButton>().Any(b => b.IsPresent && b.FindClosestParent<OnlineCollectionDownloadPanel>() == null
                && (b.Text.ToString() == OnlineCollectionDetailStrings.AllInstalled.ToString() || b.Text.ToString() == OnlineCollectionDetailStrings.DownloadMissing.ToString())));
            AddAssert("chip says all installed", () => view.ChildrenOfType<OnlineCollectionInstalledIndicator>().Single().Text.ToString(), () => Is.EqualTo("4/4 installed"));
            AddStep("close the menu", () => view.CloseFlyout());
            click(() => view.ChildrenOfType<OnlineCollectionInstalledIndicator>().Single());
            AddUntilStep("download menu still reachable", () => view.OpenFlyout?.ChildrenOfType<OnlineCollectionDownloadPanel>().Any() == true);
        }

        [Test]
        public void TestDownloadsLimitedToFewAtATime()
        {
            loadView(count: 8);

            AddStep("download missing", () => view.DownloadMissing());

            // 8 maps over 7 sets (1 and 2 share one).
            AddAssert("seven sets queued", () => view.DownloadQueue.Entries.Count, () => Is.EqualTo(7));
            AddAssert("only three started", () => downloader.Requested.Count, () => Is.EqualTo(OnlineCollectionDownloadQueue.MAX_CONCURRENT));

            AddStep("first finishes downloading", () => downloader.Get(100).Fail(new WebException("x")));
            AddUntilStep("next one starts", () => downloader.Requested.Count, () => Is.EqualTo(OnlineCollectionDownloadQueue.MAX_CONCURRENT + 1));

            AddStep("cancel pending", () => view.DownloadQueue.CancelPending());
            AddAssert("only started sets remain", () => view.DownloadQueue.Entries.Count, () => Is.EqualTo(4));
        }

        [Test]
        public void TestImportWithoutTheDifficultyIsReportedUnavailable()
        {
            loadView(count: 1);

            AddStep("download missing", () => view.DownloadMissing());
            AddStep("download completes (import fails or lacks map)", () => downloader.Get(100).Succeed());
            AddUntilStep("entry unavailable or failed", () => view.DownloadQueue.Entries.Single().State,
                () => Is.AnyOf(OnlineCollectionDownloadQueue.EntryState.Unavailable, OnlineCollectionDownloadQueue.EntryState.Failed));
            AddAssert("queue idle", () => !view.DownloadQueue.IsActive);
        }

        #endregion

        #region Play

        [Test]
        public void TestDynamicDetailPlaysAndDownloadsEvaluatedMaps()
        {
            var navigated = new List<long>();
            AddStep("open dynamic detail with one installed difficulty", () =>
            {
                installed.Add(11);
                host.Child = view = new OnlineCollectionDetailView(new APIDynamicCollection { Id = 42, Name = "Practice" },
                    ids => ids.Where(installed.Contains).ToHashSet())
                {
                    Navigate = map => navigated.Add(map.Id),
                    PlayRequested = plays.Add,
                };
            });
            AddUntilStep("evaluation requested", () => lastRequest<GetDynamicCollectionRequest>() != null);
            AddStep("return two evaluated maps", () => lastRequest<GetDynamicCollectionRequest>()!.TriggerSuccess(new APIDynamicCollectionEvaluation
            {
                Beatmaps = new List<APIDynamicCollectionBeatmap>
                {
                    new APIDynamicCollectionBeatmap { Id = 10, BeatmapSetId = 100, Title = "Missing map" },
                    new APIDynamicCollectionBeatmap { Id = 11, BeatmapSetId = 101, Title = "Installed map" },
                },
            }));
            AddUntilStep("evaluated rows loaded", () => view.Rows.Count == 2);
            AddStep("continue with installed map", () => view.PlayNextSuggested());
            AddAssert("continue navigated to installed map", () => navigated.SequenceEqual(new long[] { 11 }));
            AddStep("play evaluated collection", () => view.StartPlay(OnlineCollectionPlayOrder.Sequential));
            AddAssert("play uses the evaluated collection", () => plays.Count == 1 && plays[0].CollectionName == "Practice");
            AddStep("download missing", () => view.DownloadMissing());
            AddUntilStep("only the missing set requested", () => downloader.Requested.Select(set => set.OnlineID).SequenceEqual(new[] { 100 }));
        }

        [Test]
        public void TestPlayMenu()
        {
            AddStep("maps 2 and 3 installed", () => installed.UnionWith(new long[] { 2, 3 }));
            loadView();

            click(() => headerButton(() => OnlineCollectionDetailStrings.Play.ToString()));
            AddUntilStep("play menu open", () => view.OpenFlyout?.ChildrenOfType<OnlineCollectionFlyoutItem>().Count(), () => Is.EqualTo(2));
            AddAssert("skip note shown", () => flyoutText(), () => Does.Contain(squash("2 missing maps will be skipped.")));

            click(() => view.OpenFlyout!.ChildrenOfType<OnlineCollectionFlyoutItem>().Single(i => i.Title == OnlineCollectionDetailStrings.PlayShuffled));
            AddAssert("shuffle session requested", () => plays.Single().Order, () => Is.EqualTo(OnlineCollectionPlayOrder.Shuffle));
            AddAssert("session has whole collection", () => plays.Single().Items.Select(i => i.Id), () => Is.EquivalentTo(new long[] { 1, 2, 3, 4 }));
            AddAssert("menu closed", () => view.OpenFlyout, () => Is.Null);

            click(() => headerButton(() => OnlineCollectionDetailStrings.Play.ToString()));
            click(() => view.OpenFlyout!.ChildrenOfType<OnlineCollectionFlyoutItem>().Single(i => i.Title == OnlineCollectionDetailStrings.PlayInOrder));
            AddAssert("in-order session follows collection order", () => plays.Last().Items.Select(i => i.Id), () => Is.EqualTo(new long[] { 1, 2, 3, 4 }));
        }

        [Test]
        public void TestPlayDisabledWithNothingInstalled()
        {
            loadView();

            AddAssert("play button disabled", () => !headerButton(() => OnlineCollectionDetailStrings.Play.ToString()).Enabled.Value);
            AddStep("start anyway", () => view.StartPlay(OnlineCollectionPlayOrder.Sequential));
            AddAssert("no session", () => plays, () => Is.Empty);
        }

        #endregion

        #region Favourite

        [Test]
        public void TestFavouriteToggleIsOptimisticAndRevertsOnFailure()
        {
            loadView(own: false);

            click(() => view.ChildrenOfType<OnlineCollectionFavouriteButton>().Single());

            AddAssert("favourite request sent", () => lastRequest<SetBeatmapCollectionFavouriteRequest>() is { Favourite: true, CollectionId: 42 });
            AddAssert("shown immediately", () => view.ChildrenOfType<OnlineCollectionFavouriteButton>().Single().FavouriteCount.Value, () => Is.EqualTo(8));
            AddAssert("button disabled while saving", () => !view.ChildrenOfType<OnlineCollectionFavouriteButton>().Single().Enabled.Value);

            AddStep("server fails", () => lastRequest<SetBeatmapCollectionFavouriteRequest>()!.TriggerFailure(new WebException("nope")));
            AddUntilStep("reverted", () => view.Detail!.IsFavourite, () => Is.False);
            AddAssert("count reverted", () => view.ChildrenOfType<OnlineCollectionFavouriteButton>().Single().FavouriteCount.Value, () => Is.EqualTo(7));
            AddAssert("error shown", () => view.ActionStatus.ToString(), () => Is.EqualTo(OnlineCollectionDetailStrings.FavouriteFailed.ToString()));
            AddAssert("no change reported", () => changes, () => Is.Empty);

            click(() => view.ChildrenOfType<OnlineCollectionFavouriteButton>().Single());
            AddStep("server accepts", () => lastRequest<SetBeatmapCollectionFavouriteRequest>()!.TriggerSuccess());
            AddUntilStep("change reported", () => changes.LastOrDefault()?.IsFavourite, () => Is.True);
            AddAssert("count persisted", () => view.Detail!.FavouriteCount, () => Is.EqualTo(8));

            click(() => view.ChildrenOfType<OnlineCollectionFavouriteButton>().Single());
            AddAssert("unfavourite request sent", () => lastRequest<SetBeatmapCollectionFavouriteRequest>()!.Favourite, () => Is.False);
            AddStep("server accepts", () => lastRequest<SetBeatmapCollectionFavouriteRequest>()!.TriggerSuccess());
            AddUntilStep("unfavourited", () => changes.Last().IsFavourite, () => Is.False);
            AddAssert("count back", () => view.Detail!.FavouriteCount, () => Is.EqualTo(7));
        }

        [Test]
        public void TestFavouriteDisabledWhenLoggedOut()
        {
            loadView(own: false);
            AddStep("log out", () => dummyAPI.Logout());
            loadView(own: false);
            AddAssert("disabled", () => !view.ChildrenOfType<OnlineCollectionFavouriteButton>().Single().Enabled.Value);
            AddStep("toggle", () => view.ToggleFavourite());
            AddAssert("no request", () => requests.OfType<SetBeatmapCollectionFavouriteRequest>(), () => Is.Empty);
        }

        #endregion

        #region More menu

        [Test]
        public void TestOwnerMoreMenu()
        {
            loadView();

            click(() => view.ChildrenOfType<IconButton>().Single(b => b.TooltipText == OnlineCollectionDetailStrings.More));
            AddUntilStep("menu lists actions", () => view.OpenFlyout?.ChildrenOfType<OnlineCollectionFlyoutItem>().Select(i => i.Title.ToString()),
                () => Is.EqualTo(new[] { "Copy link", "Add beatmaps", "Edit", "Delete" }));

            AddStep("press escape", () => InputManager.Key(Key.Escape));
            AddAssert("menu closed by escape (detail stays)", () => view.OpenFlyout, () => Is.Null);

            click(() => view.ChildrenOfType<IconButton>().Single(b => b.TooltipText == OnlineCollectionDetailStrings.More));
            click(() => view.OpenFlyout!.ChildrenOfType<OnlineCollectionFlyoutItem>().Single(i => i.Title == OnlineBeatmapCollectionStrings.Edit));
            AddAssert("edit requested", () => editRequests.Count, () => Is.EqualTo(1));

            click(() => view.ChildrenOfType<IconButton>().Single(b => b.TooltipText == OnlineCollectionDetailStrings.More));
            click(() => view.OpenFlyout!.ChildrenOfType<OnlineCollectionFlyoutItem>().Single(i => i.Title == OnlineBeatmapCollectionStrings.Delete));
            AddAssert("delete requested (overlay confirms)", () => deleteRequests.Count, () => Is.EqualTo(1));

            click(() => view.ChildrenOfType<IconButton>().Single(b => b.TooltipText == OnlineCollectionDetailStrings.More));
            AddStep("click outside", () =>
            {
                InputManager.MoveMouseTo(view.ScreenSpaceDrawQuad.BottomLeft + new Vector2(30, -30));
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("menu closed by outside click", () => view.OpenFlyout, () => Is.Null);

            // Straight after a menu closes, the next click must reach what's under it.
            click(() => view.ChildrenOfType<IconButton>().Single(b => b.TooltipText == OnlineCollectionDetailStrings.More));
            AddStep("close menu", () => view.CloseFlyout());
            click(() => view.ChildrenOfType<OnlineCollectionFilterToggle>().Single());
            AddAssert("click went through", () => view.InstalledOnly.Value);
        }

        [Test]
        public void TestMoreMenuForOthers()
        {
            loadView(own: false);
            click(() => view.ChildrenOfType<IconButton>().Single(b => b.TooltipText == OnlineCollectionDetailStrings.More));
            AddUntilStep("only copy link", () => view.OpenFlyout?.ChildrenOfType<OnlineCollectionFlyoutItem>().Select(i => i.Title.ToString()), () => Is.EqualTo(new[] { "Copy link" }));

            loadView(own: false, isPublic: false);
            AddAssert("more hidden when nothing to do", () => view.ChildrenOfType<IconButton>().Single(b => b.TooltipText == OnlineCollectionDetailStrings.More).Alpha, () => Is.Zero);
        }

        #endregion

        #region Reordering

        private void dragRow(int from, int to)
        {
            AddStep($"grab row {from + 1}", () =>
            {
                InputManager.MoveMouseTo(view.Rows[from].DragHandle);
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("start drag", () => InputManager.MoveMouseTo(view.Rows[from].DragHandle.ScreenSpaceDrawQuad.Centre + new Vector2(0, 10)));
            AddStep($"move to row {to + 1}", () => InputManager.MoveMouseTo(view.Rows[to].DragHandle.ScreenSpaceDrawQuad.Centre + new Vector2(0, from < to ? 5 : -5)));
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
        }

        [Test]
        public void TestOwnerDragReorderPersists()
        {
            loadView();

            AddUntilStep("handles shown", () => view.Rows.All(r => r.DragHandle.Alpha == 1));
            dragRow(0, 2);

            AddAssert("rows reordered", rowOrder, () => Is.EqualTo(new long[] { 2, 3, 1, 4 }));
            AddAssert("order sent", () => lastRequest<ReorderBeatmapCollectionRequest>()?.BeatmapIds, () => Is.EqualTo(new long[] { 2, 3, 1, 4 }));
            AddAssert("dragging didn't open a map", () => requests.OfType<GetBeatmapCollectionRequest>(), () => Is.Empty);
            AddAssert("further reordering blocked while saving", () => !view.CanReorder);

            AddStep("server accepts", () => lastRequest<ReorderBeatmapCollectionRequest>()!.TriggerSuccess());
            AddUntilStep("saved", () => !view.ReorderInFlight);
            AddAssert("detail order updated", () => view.Detail!.Beatmaps.Select(b => b.Id), () => Is.EqualTo(new long[] { 2, 3, 1, 4 }));
            AddAssert("cover follows first map", () => view.Detail!.CoverBeatmapSetId, () => Is.EqualTo(100));
            AddAssert("change reported", () => changes.Single().Beatmaps.Select(b => b.Id), () => Is.EqualTo(new long[] { 2, 3, 1, 4 }));

            dragRow(3, 0);
            AddAssert("moved last to top", rowOrder, () => Is.EqualTo(new long[] { 4, 2, 3, 1 }));
            AddStep("server accepts", () => lastRequest<ReorderBeatmapCollectionRequest>()!.TriggerSuccess());
            AddUntilStep("cover follows new first map", () => view.Detail!.CoverBeatmapSetId, () => Is.EqualTo(400));
        }

        [Test]
        public void TestReorderFailureReverts()
        {
            loadView();
            dragRow(0, 3);

            AddAssert("optimistic order", rowOrder, () => Is.EqualTo(new long[] { 2, 3, 4, 1 }));
            AddStep("server fails", () => lastRequest<ReorderBeatmapCollectionRequest>()!.TriggerFailure(new WebException("down")));
            AddUntilStep("order put back", rowOrder, () => Is.EqualTo(new long[] { 1, 2, 3, 4 }));
            AddAssert("detail put back", () => view.Detail!.Beatmaps.Select(b => b.Id), () => Is.EqualTo(new long[] { 1, 2, 3, 4 }));
            AddAssert("error shown", () => view.ActionStatus.ToString(), () => Is.EqualTo(OnlineCollectionDetailStrings.ReorderFailed.ToString()));
            AddAssert("can reorder again", () => view.CanReorder);
            AddAssert("no change reported", () => changes, () => Is.Empty);
        }

        [Test]
        public void TestReorderConflictReloads()
        {
            loadView();
            dragRow(1, 0);

            AddStep("server says stale", () => lastRequest<ReorderBeatmapCollectionRequest>()!.TriggerFailure(new APIException("stale", null, HttpStatusCode.Conflict)));
            AddUntilStep("detail refetched", () => lastRequest<GetBeatmapCollectionRequest>()?.CollectionId, () => Is.EqualTo(42));
            AddStep("server sends current state", () =>
            {
                var fresh = makeDetail(myId, true, 3);
                lastRequest<GetBeatmapCollectionRequest>()!.TriggerSuccess(fresh);
            });
            AddUntilStep("fresh rows", () => view.Rows.Count, () => Is.EqualTo(3));
        }

        [Test]
        public void TestKeyboardReorder()
        {
            loadView();
            AddStep("select row 2", () => InputManager.Key(Key.Down));
            AddStep("alt+up", () =>
            {
                InputManager.PressKey(Key.AltLeft);
                InputManager.Key(Key.Up);
                InputManager.ReleaseKey(Key.AltLeft);
            });
            AddAssert("moved up", rowOrder, () => Is.EqualTo(new long[] { 2, 1, 3, 4 }));
            AddAssert("selection follows", () => view.SelectedRow?.Beatmap.Id, () => Is.EqualTo(2));
            AddAssert("order sent", () => lastRequest<ReorderBeatmapCollectionRequest>()?.BeatmapIds, () => Is.EqualTo(new long[] { 2, 1, 3, 4 }));
        }

        [Test]
        public void TestNoReorderForOthersOrWhileFiltered()
        {
            loadView(own: false);
            AddAssert("no handles", () => view.Rows.All(r => r.DragHandle.Alpha == 0));
            dragRow(0, 2);
            AddAssert("order unchanged", rowOrder, () => Is.EqualTo(new long[] { 1, 2, 3, 4 }));
            AddAssert("nothing sent", () => requests.OfType<ReorderBeatmapCollectionRequest>(), () => Is.Empty);

            AddStep("everything installed", () => installed.UnionWith(new long[] { 1, 2, 3, 4 }));
            loadView();
            AddStep("filter installed", () => view.InstalledOnly.Value = true);
            AddUntilStep("handles dimmed", () => view.Rows.All(r => r.DragHandle.Alpha < 1));
            dragRow(0, 2);
            AddAssert("order unchanged", rowOrder, () => Is.EqualTo(new long[] { 1, 2, 3, 4 }));
            AddAssert("nothing sent", () => requests.OfType<ReorderBeatmapCollectionRequest>(), () => Is.Empty);
        }

        #endregion

        #region Tabs, leaderboard, updates, filters

        private OnlineCollectionDetailTabButton tabButton(OnlineCollectionDetailTab tab)
            => view.ChildrenOfType<OnlineCollectionDetailTabButton>().Single(b => b.Tab == tab);

        [Test]
        public void TestMapsAndLeaderboardLeadTheTabs()
        {
            loadView();

            AddAssert("order", () => view.ChildrenOfType<OnlineCollectionDetailTabButton>().OrderBy(b => b.ScreenSpaceDrawQuad.TopLeft.X).Select(b => b.Tab),
                () => Is.EqualTo(new[]
                {
                    OnlineCollectionDetailTab.Maps,
                    OnlineCollectionDetailTab.Leaderboard,
                    OnlineCollectionDetailTab.SmartPicks,
                    OnlineCollectionDetailTab.Stats,
                    OnlineCollectionDetailTab.Updates,
                }));
            AddAssert("two primary tabs", () => view.ChildrenOfType<OnlineCollectionDetailTabButton>().Where(b => b.Primary).Select(b => b.Tab),
                () => Is.EquivalentTo(new[] { OnlineCollectionDetailTab.Maps, OnlineCollectionDetailTab.Leaderboard }));
            AddAssert("primary tabs have an icon and are larger", () =>
                tabButton(OnlineCollectionDetailTab.Leaderboard).ChildrenOfType<SpriteIcon>().Any()
                && !tabButton(OnlineCollectionDetailTab.Stats).ChildrenOfType<SpriteIcon>().Any()
                && tabButton(OnlineCollectionDetailTab.Leaderboard).DrawWidth > tabButton(OnlineCollectionDetailTab.Stats).DrawWidth);

            click(() => tabButton(OnlineCollectionDetailTab.Leaderboard));
            AddAssert("leaderboard open", () => view.ActiveTab == OnlineCollectionDetailTab.Leaderboard && tabButton(OnlineCollectionDetailTab.Leaderboard).Active);
        }

        private OnlineCollectionLeaderboardPanel leaderboard => view.ChildrenOfType<OnlineCollectionLeaderboardPanel>().Single();

        private T dropdown<T>()
            where T : Drawable => leaderboard.ChildrenOfType<T>().Single();

        private IReadOnlyDictionary<string, string> leaderboardQuery => lastRequest<GetBeatmapCollectionLeaderboardRequest>()!.QueryParameters;

        private bool asked(string key, string value) => leaderboardQuery.TryGetValue(key, out string? actual) && actual == value;

        private static string isoWeek(DateTime day) => $"{ISOWeek.GetYear(day)}-W{ISOWeek.GetWeekOfYear(day):00}";

        [Test]
        public void TestLeaderboardToolbarDrivesTheRequest()
        {
            loadView();
            AddStep("open leaderboard", () => view.SetActiveTab(OnlineCollectionDetailTab.Leaderboard));
            AddUntilStep("requested with defaults", () => lastRequest<GetBeatmapCollectionLeaderboardRequest>() != null
                                                          && asked("metric", "ranked_score") && asked("scope", "global") && asked("period", "all")
                                                          && !leaderboardQuery.ContainsKey("mods") && !leaderboardQuery.ContainsKey("week"));

            AddUntilStep("one toolbar row", () => new Drawable[]
            {
                dropdown<OnlineCollectionLeaderboardPanel.ToolbarDropdown<OnlineCollectionLeaderboardPanel.LeaderboardMetric>>(),
                dropdown<OnlineCollectionSegmentedToggle>(),
                dropdown<CollectionModButton>(),
            }.Select(d => (int)d.ScreenSpaceDrawQuad.TopLeft.Y).Distinct().Count() == 1);

            AddStep("rank by accuracy", () => dropdown<OnlineCollectionLeaderboardPanel.ToolbarDropdown<OnlineCollectionLeaderboardPanel.LeaderboardMetric>>()
                                              .Current.Value = OnlineCollectionLeaderboardPanel.LeaderboardMetric.Accuracy);
            AddUntilStep("asked by accuracy", () => asked("metric", "accuracy"));

            click(() => leaderboard.ChildrenOfType<CollectionPillButton>().Single(p => p.ChildrenOfType<SpriteText>().First().Text.ToString() == "Friends"));
            AddUntilStep("asked for friends", () => asked("scope", "friends"));

            // Real clicks through the picker: it has to draw over the list and take the input.
            click(() => dropdown<CollectionModButton>());
            AddUntilStep("picker open", () => leaderboard.ModPickerOpen);
            AddUntilStep("picker inside the view", () => view.ScreenSpaceDrawQuad.AABBFloat.Contains(modChip("DT").ScreenSpaceDrawQuad.Centre));
            click(() => modChip("HD"));
            AddUntilStep("asked for HD", () => asked("mods", "HD"));
            click(() => modChip("DT"));
            AddUntilStep("asked for HD,DT", () => asked("mods", "HD,DT"));
            AddAssert("button names the combination", () => dropdown<CollectionModButton>().ChildrenOfType<SpriteText>().First().Text.ToString() == "Mods: HDDT");

            click(() => modChip("HT"));
            AddUntilStep("half time replaced double time", () => asked("mods", "HD,HT"));
            click(() => modChip("HD"));
            click(() => modChip("HT"));
            AddUntilStep("nothing picked: any mods", () => !leaderboardQuery.ContainsKey("mods"));
            click(() => modeChip("No mods"));
            AddUntilStep("asked for no mods", () => asked("mods", "NM"));

            AddStep("click the list's corner", () =>
            {
                InputManager.MoveMouseTo(leaderboard.ScreenSpaceDrawQuad.BottomLeft + new Vector2(30, -12));
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("clicking elsewhere closes it", () => !leaderboard.ModPickerOpen);

            AddAssert("no week arrows for all time", () => leaderboard.ChildrenOfType<IconButton>().All(b => !b.Parent!.IsPresent));
            AddStep("weekly", () => dropdown<OnlineCollectionLeaderboardPanel.ToolbarDropdown<OnlineCollectionLeaderboardPanel.LeaderboardPeriod>>()
                                    .Current.Value = OnlineCollectionLeaderboardPanel.LeaderboardPeriod.Week);
            AddUntilStep("asked for this week", () => asked("period", "week") && !leaderboardQuery.ContainsKey("week"));
            AddUntilStep("next week disabled", () => !weekButton("Next week").Enabled.Value);
            AddStep("previous week", () => weekButton("Previous week").TriggerClick());
            AddUntilStep("asked for last week", () => asked("week", isoWeek(DateTime.UtcNow.AddDays(-7))));
            AddStep("next week", () => weekButton("Next week").TriggerClick());
            AddUntilStep("back to this week", () => !leaderboardQuery.ContainsKey("week"));

            Drawable modChip(string acronym) => leaderboard.ChildrenOfType<CollectionModPicker>().Single()
                                                           .ChildrenOfType<OsuClickableContainer>()
                                                           .Single(c => c.Width == 44 && c.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString() == acronym));

            Drawable modeChip(string text) => leaderboard.ChildrenOfType<CollectionModPicker>().Single()
                                                         .ChildrenOfType<OsuClickableContainer>()
                                                         .Single(c => c.Width == 96 && c.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString() == text));

            IconButton weekButton(string tooltip) => leaderboard.ChildrenOfType<IconButton>().Single(b => b.TooltipText.ToString() == tooltip);
        }

        [TestCase(840, 464)]
        [TestCase(600, 420)]
        public void TestLeaderboardToolbarFits(float width, float height)
        {
            AddStep("size host", () => host.Size = new Vector2(width, height));
            loadView();
            AddStep("open leaderboard", () => view.SetActiveTab(OnlineCollectionDetailTab.Leaderboard));
            AddStep("weekly, longest labels", () =>
            {
                dropdown<OnlineCollectionLeaderboardPanel.ToolbarDropdown<OnlineCollectionLeaderboardPanel.LeaderboardPeriod>>()
                    .Current.Value = OnlineCollectionLeaderboardPanel.LeaderboardPeriod.Week;
                dropdown<OnlineCollectionLeaderboardPanel.ToolbarDropdown<OnlineCollectionLeaderboardPanel.LeaderboardMetric>>()
                    .Current.Value = OnlineCollectionLeaderboardPanel.LeaderboardMetric.Accuracy;
            });
            AddWaitStep("layout", 3);
            AddAssert("toolbar and tabs inside view", () =>
            {
                var bounds = view.ScreenSpaceDrawQuad.AABBFloat.Inflate(0.5f);
                return leaderboard.ChildrenOfType<DropdownHeader>().Cast<Drawable>()
                                  .Concat(view.ChildrenOfType<OnlineCollectionDetailTabButton>())
                                  .All(d => bounds.Contains(d.ScreenSpaceDrawQuad.AABBFloat));
            });
        }

        private static APIBeatmapCollectionLeaderboardEntry entry(int rank, long userId, string name)
            => new APIBeatmapCollectionLeaderboardEntry { Rank = rank, UserId = userId, Username = name, RankedScore = 1000 };

        private IEnumerable<OnlineCollectionLeaderboardPanel.LeaderboardRow> leaderboardRows => leaderboard.ChildrenOfType<OnlineCollectionLeaderboardPanel.LeaderboardRow>();

        private void respondLeaderboard(bool hasMore, APIBeatmapCollectionLeaderboardEntry? me, params APIBeatmapCollectionLeaderboardEntry[] entries)
        {
            AddUntilStep("requested", () => lastRequest<GetBeatmapCollectionLeaderboardRequest>()?.CompletionState == APIRequestCompletionState.Waiting);
            AddStep("respond", () => lastRequest<GetBeatmapCollectionLeaderboardRequest>()!.TriggerSuccess(new APIBeatmapCollectionLeaderboard
            {
                MapCount = 4,
                HasMore = hasMore,
                Me = me,
                Entries = entries.ToList(),
            }));
        }

        [Test]
        public void TestLeaderboardBreakdown()
        {
            loadView();
            AddStep("open leaderboard", () => view.SetActiveTab(OnlineCollectionDetailTab.Leaderboard));
            var user = entry(1, 5, "other");
            user.BeatmapScores.Add(new APICollectionMapScore { BeatmapId = 1, Score = 1000, Accuracy = 0.95, CountsRanked = true });
            respondLeaderboard(false, null, user);
            AddUntilStep("player visible", () => leaderboardRows.Any());
            click(() => leaderboardRows.Single());
            AddUntilStep("map visible", () => leaderboard.ChildrenOfType<CollectionScoreLine>().Any());
            click(() => leaderboardRows.Single());
            AddUntilStep("collapsed", () => !leaderboard.ChildrenOfType<CollectionScoreLine>().Any());
        }

        [Test]
        public void TestViewerListedOnce()
        {
            loadView();
            AddStep("open leaderboard", () => view.SetActiveTab(OnlineCollectionDetailTab.Leaderboard));
            AddStep("a new request", () => requests.Clear());
            AddStep("refetch", () => leaderboard.Fetch(reset: true));

            AddUntilStep("requested", () => lastRequest<GetBeatmapCollectionLeaderboardRequest>() != null);
            AddStep("respond with the viewer listed", () => lastRequest<GetBeatmapCollectionLeaderboardRequest>()!.TriggerSuccess(new APIBeatmapCollectionLeaderboard
            {
                Me = entry(1, myId, "player"),
                Entries = new List<APIBeatmapCollectionLeaderboardEntry> { entry(1, myId, "player"), entry(2, 5, "other") },
            }));
            AddUntilStep("two rows, one highlighted", () => leaderboardRows.Count() == 2 && leaderboardRows.Count(r => r.IsViewer) == 1);

            AddStep("viewer further down", () => leaderboard.Fetch(reset: true));
            respondLeaderboard(true, entry(60, myId, "player"), entry(1, 5, "other"));
            AddUntilStep("pinned above", () => leaderboardRows.Select(r => r.UserId), () => Is.EquivalentTo(new[] { myId, 5L }));
            AddStep("load more", () => leaderboard.Fetch(reset: false));
            respondLeaderboard(false, entry(60, myId, "player"), entry(60, myId, "player"));
            AddUntilStep("pin replaced by the loaded row", () => leaderboardRows.Count(r => r.UserId == myId), () => Is.EqualTo(1));
        }

        private OnlineCollectionUpdatesPanel updates => view.ChildrenOfType<OnlineCollectionUpdatesPanel>().Single();

        private RoundedButton updatesButton => updates.ChildrenOfType<RoundedButton>().First();

        private void openUpdates(params long[] added)
        {
            AddStep("open updates", () => view.SetActiveTab(OnlineCollectionDetailTab.Updates));
            AddUntilStep("changes requested", () => lastRequest<GetBeatmapCollectionChangesRequest>() != null);
            AddStep("respond", () => lastRequest<GetBeatmapCollectionChangesRequest>()!.TriggerSuccess(new APIBeatmapCollectionChangesResponse
            {
                Changes = new List<APIBeatmapCollectionChange>
                {
                    new APIBeatmapCollectionChange { Revision = 1, At = DateTimeOffset.UtcNow, Added = added.ToList() },
                },
            }));
        }

        [Test]
        public void TestUpdatesDownloadFollowsProgress()
        {
            loadView();
            openUpdates(3, 4);
            AddUntilStep("offers the new maps", () => updatesButton.Text.ToString() == "Download 2 new" && updatesButton.Enabled.Value);

            AddStep("press", () => updatesButton.TriggerClick());
            AddUntilStep("downloading 0/2", () => updatesButton.Text.ToString(), () => Is.EqualTo("Downloading 0/2"));
            AddAssert("sets requested", () => downloader.Requested.Select(r => r.OnlineID), () => Is.EquivalentTo(new[] { 300, 400 }));

            AddStep("first installed", () =>
            {
                installed.Add(3);
                view.RefreshInstalled();
            });
            AddUntilStep("downloading 1/2", () => updatesButton.Text.ToString(), () => Is.EqualTo("Downloading 1/2"));

            AddStep("second fails", () => downloader.Get(400).Fail(new WebException("boom")));
            AddUntilStep("offers retry", () => updatesButton.Text.ToString() == "Retry" && updatesButton.Enabled.Value);

            AddStep("retry", () => updatesButton.TriggerClick());
            AddUntilStep("requested again", () => downloader.Requested.Count(r => r.OnlineID == 400), () => Is.EqualTo(2));
            AddUntilStep("downloading again", () => updatesButton.Text.ToString(), () => Is.EqualTo("Downloading 1/2"));

            AddStep("second installed", () =>
            {
                installed.Add(4);
                view.RefreshInstalled();
            });
            AddUntilStep("downloaded", () => updatesButton.Text.ToString() == "Downloaded" && !updatesButton.Enabled.Value);
        }

        [Test]
        public void TestUpdatesDownloadWithNothingToFetch()
        {
            AddStep("new map installed", () => installed.Add(3));
            loadView();
            openUpdates(3);
            AddUntilStep("already installed", () => updatesButton.Text.ToString() == "Already installed" && !updatesButton.Enabled.Value);
            AddAssert("nothing downloaded", () => downloader.Requested, () => Is.Empty);
        }

        private OnlineCollectionFilterButton filterButton => view.ChildrenOfType<OnlineCollectionFilterButton>().Single();

        [Test]
        public void TestFiltersButtonCountsActiveFilters()
        {
            loadView();
            AddAssert("no badge", () => !filterButton.BadgeShown && filterButton.ChildrenOfType<SpriteIcon>().Any(i => i.Icon.Equals(FontAwesome.Solid.Filter)));

            click(() => filterButton);
            AddAssert("drawer open", () => view.FilterDrawerOpen && filterButton.Open);
            AddStep("filter by stars", () => starRange.Min.Value = 5);
            AddUntilStep("badge shows one", () => filterButton.BadgeShown && filterButton.ActiveCount == 1);

            click(() => filterButton);
            AddAssert("count stays while closed", () => !view.FilterDrawerOpen && filterButton.BadgeShown);
        }

        private StarRatingRangeControl starRange => view.ChildrenOfType<StarRatingRangeControl>().Single();

        [Test]
        public void TestStarRangeSliderAndPreset()
        {
            loadView();
            AddStep("open filters", () => view.ToggleFilterDrawer());
            AddUntilStep("presets requested", () => lastRequest<GetCollectionFilterPresetsRequest>() != null);
            AddStep("respond", () => lastRequest<GetCollectionFilterPresetsRequest>()!.TriggerSuccess(new APIBeatmapCollectionFilterPresetList
            {
                Presets = new List<APIBeatmapCollectionFilterPreset>
                {
                    new APIBeatmapCollectionFilterPreset { Id = 1, Name = "hard", Filters = new APIBeatmapCollectionFilterValues { MinStars = 5.5, MaxStars = 6.5 } },
                },
            }));
            AddWaitStep("layout", 3);

            AddStep("grab the lower end", () =>
            {
                InputManager.MoveMouseTo(starRange.ChildrenOfType<ShearedNub>().OrderBy(n => n.ScreenSpaceDrawQuad.Centre.X).First());
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("drag to the middle", () => InputManager.MoveMouseTo(starRange.ScreenSpaceDrawQuad.Centre));
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
            AddAssert("state follows", () => view.FilterState.MinStars is > 0 && view.FilterState.MinStars == starRange.Min.Value && view.FilterState.MaxStars == null);
            AddUntilStep("list refiltered", () => view.Rows.Where(r => r.IsPresent).All(r => r.Beatmap.Stars >= view.FilterState.MinStars));

            AddStep("apply preset", () => view.ChildrenOfType<CollectionPillButton>().Single(p => p.ChildrenOfType<SpriteText>().First().Text.ToString() == "hard").TriggerClick());
            AddAssert("slider restored", () => starRange.Min.Value == 5.5 && starRange.Max.Value == 6.5 && view.FilterState.MinStars == 5.5 && view.FilterState.MaxStars == 6.5);
            AddUntilStep("only matching maps", () => view.Rows.Where(r => r.IsPresent).Select(r => r.Beatmap.Stars), () => Is.EqualTo(new[] { 6.0 }));

            AddStep("clear", () => view.ChildrenOfType<OnlineCollectionFilterDrawer>().Single().ClearAll());
            AddAssert("slider reset", () => starRange.Min.Value == null && starRange.Max.Value == null && view.FilterState.MinStars == null);
        }

        #endregion

        #region Layout

        [TestCase(840, 464)]
        [TestCase(600, 420)]
        public void TestHeaderFitsWithoutClipping(float width, float height)
        {
            AddStep("size host", () => host.Size = new Vector2(width, height));
            loadView(configure: d => d.Name = "An extremely long collection name that would never fit on one line at all, ever, in any layout");

            AddUntilStep("layout settled", () => view.ChildrenOfType<OnlineCollectionInstalledIndicator>().Single().DrawWidth > 0);

            AddAssert("header buttons inside view", () =>
            {
                var bounds = view.ScreenSpaceDrawQuad.AABBFloat.Inflate(0.5f);
                return view.ChildrenOfType<RoundedButton>().Where(b => b.IsPresent && b.FindClosestParent<OnlineCollectionDetailView.DrawableCollectionBeatmapRow>() == null)
                           .All(b => bounds.Contains(b.ScreenSpaceDrawQuad.AABBFloat));
            });

            AddAssert("button labels fit", () => view.ChildrenOfType<RoundedButton>().Where(b => b.IsPresent).All(b =>
                b.ChildrenOfType<SpriteText>().All(t => t.DrawWidth <= b.DrawWidth - 8)));

            AddAssert("title truncated before right controls", () =>
            {
                var title = view.ChildrenOfType<TruncatingSpriteText>().First(t => t.Text.ToString().StartsWith("An extremely", StringComparison.Ordinal));
                var favourite = view.ChildrenOfType<OnlineCollectionFavouriteButton>().Single();
                return title.ScreenSpaceDrawQuad.AABBFloat.Right <= favourite.ScreenSpaceDrawQuad.AABBFloat.Left;
            });

            AddAssert("rows keep compact height", () => view.Rows.All(r => Math.Abs(r.DrawHeight - 56) < 0.01f));
        }

        #endregion

        internal class OfflineStore : OnlineStore
        {
            protected override string GetLookupUrl(string url) => string.Empty;
        }

        private class TestDownloader : BeatmapModelDownloader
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

            /// <summary>
            /// Forgets downloads left unfinished by an earlier test.
            /// </summary>
            public void Reset()
            {
                CurrentDownloads.Clear();
                Requested.Clear();
            }

            public TestDownloadRequest Get(long setId) => (TestDownloadRequest)GetExistingDownload(new APIBeatmapSet { OnlineID = (int)setId })!;
        }

        private class TestDownloadRequest : ArchiveDownloadRequest<IBeatmapSetInfo>
        {
            public TestDownloadRequest(IBeatmapSetInfo model)
                : base(model)
            {
            }

            public new void SetProgress(float progress) => base.SetProgress(progress);

            public new void Fail(Exception e) => TriggerFailure(e);

            public void Succeed() => TriggerSuccess(System.IO.Path.GetTempFileName());

            protected override string Target => string.Empty;
        }
    }
}
