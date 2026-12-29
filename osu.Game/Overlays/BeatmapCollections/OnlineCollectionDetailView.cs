// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Framework.Threading;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Screens.Select;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Displays an online beatmap collection: its metadata and stats, actions (play, download missing, favourite, and for the owner
    /// add/edit/delete and drag-and-drop ordering), and its beatmaps in the owner's order.
    /// </summary>
    public partial class OnlineCollectionDetailView : CompositeDrawable
    {
        public enum DetailStatus
        {
            Loading,
            Loaded,
            Failed,
        }

        private const float row_height = 56;
        private const float row_spacing = 5;
        private const float min_drawer_height = 120;

        public readonly long CollectionId;
        private readonly APIBeatmapCollectionBeatmap? currentDifficulty;
        private readonly Func<long[], HashSet<long>> findLocalIds;

        public APIBeatmapCollectionDetail? Detail { get; private set; }
        public DetailStatus Status { get; private set; } = DetailStatus.Loading;

        public Action? Back { get; init; }
        public Action<APIBeatmapCollectionBeatmap>? Navigate { get; init; }
        public Action<APIBeatmapCollectionDetail>? CopyShareLink { get; init; }
        public Action<APIBeatmapCollectionDetail>? EditRequested { get; init; }
        public Action<APIBeatmapCollectionDetail>? AddBeatmapsRequested { get; init; }

        /// <summary>
        /// Asks for the collection to be deleted. The receiver is expected to confirm with the user first (the overlay shows a dialog).
        /// </summary>
        public Action<APIBeatmapCollectionDetail>? DeleteRequested { get; init; }

        /// <summary>
        /// Fired whenever this view changes the collection (beatmaps added/removed/reordered, edited, favourite toggled).
        /// </summary>
        public Action<APIBeatmapCollectionDetail>? DetailChanged { get; init; }

        /// <summary>
        /// Starts a play session. When unset, the session screen is pushed through <see cref="OsuGame.PerformFromScreen"/> and the
        /// containing overlay is hidden.
        /// </summary>
        public Action<OnlineCollectionPlayQueue>? PlayRequested { get; init; }

        /// <summary>
        /// Opens the collection library / local sync view preselected to this collection.
        /// </summary>
        public Action<APIBeatmapCollectionDetail>? LibraryRequested { get; init; }

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private RulesetStore? rulesets { get; set; }

        [Resolved(CanBeNull = true)]
        private RealmAccess? realm { get; set; }

        [Resolved(CanBeNull = true)]
        private OsuGame? game { get; set; }

        private Container contentContainer = null!;
        private LoadingSpinner spinner = null!;
        private Container errorContainer = null!;
        private Container flyoutLayer = null!;
        private OsuScrollContainer? beatmapScroll;
        private FillFlowContainer? rowsFlow;
        private OsuSpriteText? actionStatusText;
        private OsuSpriteText? filterEmptyText;
        private OnlineCollectionInstalledIndicator? installedIndicator;
        private OnlineCollectionFavouriteButton? favouriteButton;
        private RoundedButton? playButton;
        private RoundedButton? downloadButton;
        private RoundedButton? addCurrentButton;
        private IconButton? moreButton;
        private OnlineCollectionFilterToggle? installedOnlyToggle;
        private OsuSpriteText? statsStarsText;
        private OsuSpriteText? statsBpmText;
        private OsuSpriteText? statsLengthText;
        private OnlineCollectionDownloadPanel? downloadPanel;
        private CollectionPillButton? subscribeButton;
        private OnlineCollectionFilterButton? filtersToggleButton;
        private OnlineCollectionFilterDrawer? filterDrawer;
        private Container? filterDrawerHost;
        private Container? nextPickContainer;
        private OsuSpriteText? progressSummaryText;
        private Container? mapsPanel;
        private OnlineCollectionSmartPicksPanel? smartPicksPanel;
        private OnlineCollectionStatsPanel? statsPanel;
        private OnlineCollectionLeaderboardPanel? leaderboardPanel;
        private OnlineCollectionUpdatesPanel? updatesPanel;
        private readonly List<OnlineCollectionDetailTabButton> detailTabButtons = new List<OnlineCollectionDetailTabButton>();
        private ScheduledDelegate? statusExpiry;

        private readonly Dictionary<long, APIBeatmapCollectionBeatmapProgress> progressByBeatmapId = new Dictionary<long, APIBeatmapCollectionBeatmapProgress>();
        private bool subscribeInFlight;

        // What the progress on hand was asked for, so rebuilding the view doesn't ask again.
        private string? progressKey;
        private OsuSpriteText errorText = null!;
        private RoundedButton retryButton = null!;

        public OnlineCollectionDetailTab ActiveTab { get; private set; } = OnlineCollectionDetailTab.Maps;
        public APIBeatmapCollectionProgress? Progress { get; private set; }
        public APIBeatmapCollectionPotential? Potential { get; private set; }
        public OnlineCollectionNextPick? SuggestedNextPick { get; private set; }
        public readonly OnlineCollectionFilterState FilterState = new OnlineCollectionFilterState();
        public bool FilterDrawerOpen { get; private set; }

        private readonly List<DrawableCollectionBeatmapRow> rows = new List<DrawableCollectionBeatmapRow>();
        private readonly HashSet<long> removingBeatmapIds = new HashSet<long>();
        private HashSet<long> installedIds = new HashSet<long>();
        private bool addingCurrent;
        private bool favouriteInFlight;
        private int selectedIndex = -1;
        private int requestGeneration;
        private GetBeatmapCollectionRequest? activeRequest;
        private ReorderBeatmapCollectionRequest? activeReorder;
        private IDisposable? realmSubscription;
        private bool disposed;

        private DrawableCollectionBeatmapRow? draggedRow;
        private long[]? orderBeforeDrag;
        private Vector2? lastDragScreenPosition;

        /// <summary>
        /// Whether only installed difficulties are listed.
        /// </summary>
        public readonly BindableBool InstalledOnly = new BindableBool();

        public readonly OnlineCollectionDownloadQueue DownloadQueue;

        public bool IsOwn => Detail != null && api.IsLoggedIn && api.LocalUser.Value.OnlineID == Detail.OwnerId;

        public DrawableCollectionBeatmapRow? SelectedRow => selectedIndex >= 0 && selectedIndex < rows.Count ? rows[selectedIndex] : null;

        /// <summary>
        /// The beatmap rows, in display order.
        /// </summary>
        public IReadOnlyList<DrawableCollectionBeatmapRow> Rows => rows;

        public int InstalledCount => Detail?.Beatmaps.Count(b => installedIds.Contains(b.Id)) ?? 0;

        public OnlineCollectionDetailFlyout? OpenFlyout { get; private set; }

        public bool ReorderInFlight => activeReorder != null;

        /// <summary>
        /// Whether the owner can drag beatmaps into a new order right now.
        /// </summary>
        public bool CanReorder => !IsDynamic && IsOwn && !InstalledOnly.Value && !FilterState.HasAnyFilter && activeReorder == null && removingBeatmapIds.Count == 0 && rows.Count > 1;

        public LocalisableString ActionStatus => actionStatusText?.Alpha > 0 ? actionStatusText.Text : default;

        public OnlineCollectionDetailView(long collectionId, APIBeatmapCollectionBeatmap? currentDifficulty, Func<long[], HashSet<long>> findLocalIds, APIBeatmapCollectionDetail? initialDetail = null)
        {
            CollectionId = collectionId;
            this.currentDifficulty = currentDifficulty;
            this.findLocalIds = findLocalIds;
            Detail = initialDetail;

            RelativeSizeAxes = Axes.Both;

            DownloadQueue = new OnlineCollectionDownloadQueue(id => installedIds.Contains(id));
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                DownloadQueue,
                contentContainer = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                },
                spinner = new LoadingSpinner
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(40),
                },
                errorContainer = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Alpha = 0,
                    Child = new FillFlowContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 12),
                        Children = new Drawable[]
                        {
                            errorText = new OsuSpriteText
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Text = OnlineBeatmapCollectionStrings.DetailLoadFailed,
                                Font = OsuFont.GetFont(size: 16),
                                Colour = colourProvider.Content2,
                            },
                            new FillFlowContainer
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(10, 0),
                                Children = new Drawable[]
                                {
                                    retryButton = new RoundedButton
                                    {
                                        Width = 110,
                                        Height = 32,
                                        Text = OnlineBeatmapCollectionStrings.Retry,
                                        Action = Fetch,
                                    },
                                    new RoundedButton
                                    {
                                        Width = 110,
                                        Height = 32,
                                        BackgroundColour = colourProvider.Background3,
                                        Text = OnlineBeatmapCollectionStrings.Back,
                                        Action = () => Back?.Invoke(),
                                    },
                                    IsDynamic ? new RoundedButton
                                    {
                                        Width = 110,
                                        Height = 32,
                                        BackgroundColour = colourProvider.Background3,
                                        Text = ScosuCollectionDetailStrings.EditRules,
                                        Action = () => EditRulesRequested?.Invoke(this),
                                    } : Empty(),
                                },
                            },
                        },
                    },
                },
                flyoutLayer = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                },
            };

            if (Detail != null)
            {
                Status = DetailStatus.Loaded;
                rebuildView();
            }
            else
            {
                Fetch();
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            DownloadQueue.Changed += onDownloadQueueChanged;
            InstalledOnly.BindValueChanged(e =>
            {
                FilterState.InstalledFilter = e.NewValue
                    ? CollectionInstalledFilter.InstalledOnly
                    : FilterState.InstalledFilter == CollectionInstalledFilter.InstalledOnly
                        ? CollectionInstalledFilter.All
                        : FilterState.InstalledFilter;
                filterDrawer?.SyncFromState();
                SetActiveTab(OnlineCollectionDetailTab.Maps);
                applyFilter();
            });

            // Keep "installed" live: re-check whenever local beatmap sets change (imports finishing, deletions).
            realmSubscription = realm?.RegisterForNotifications(r => r.All<BeatmapSetInfo>(), (_, changes) =>
            {
                if (changes == null)
                    return;

                Scheduler.AddOnce(RefreshInstalled);
            });
        }

        public void ApplyUpdatedDetail(APIBeatmapCollectionDetail detail)
        {
            Detail = detail;
            Status = DetailStatus.Loaded;
            spinner.Hide();
            errorContainer.Alpha = 0;
            rebuildView();
            DetailChanged?.Invoke(detail);
        }

        public void ApplyBeatmapAdded(APIBeatmapCollectionBeatmap beatmap)
        {
            if (Detail == null || IsDynamic)
                return;

            if (Detail.Beatmaps.All(b => b.Id != beatmap.Id))
            {
                Detail.Beatmaps.Add(beatmap);
                Detail.BeatmapCount = Detail.Beatmaps.Count;

                if (Detail.CoverBeatmapSetId <= 0 && beatmap.BeatmapSetId > 0)
                    Detail.CoverBeatmapSetId = beatmap.BeatmapSetId;

                OnlineCollectionStats.ApplyTo(Detail);

                rebuildView();
                DetailChanged?.Invoke(Detail);
            }
        }

        public void Fetch()
        {
            if (IsDynamic)
            {
                fetchDynamic();
                return;
            }

            activeRequest?.Cancel();
            int generation = ++requestGeneration;

            Status = DetailStatus.Loading;
            CloseFlyout();
            contentContainer.Clear();
            rows.Clear();
            selectedIndex = -1;
            progressKey = null;
            errorContainer.Alpha = 0;
            spinner.Show();

            contentContainer.Child = createLoadingBackButton();

            var request = new GetBeatmapCollectionRequest(CollectionId);
            activeRequest = request;

            request.Success += detail => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                Detail = detail;
                Status = DetailStatus.Loaded;
                spinner.Hide();
                rebuildView();
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                Status = DetailStatus.Failed;
                spinner.Hide();
                contentContainer.Clear();
                errorText.Text = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, error) == HttpStatusCode.NotFound
                    ? OnlineBeatmapCollectionStrings.ActionCollectionNotFound
                    : OnlineBeatmapCollectionStrings.DescribeFailure(request, error, OnlineBeatmapCollectionStrings.DetailLoadFailed);
                errorContainer.Alpha = 1;
            });

            api.Queue(request);
        }

        private Drawable createLoadingBackButton()
        {
            return new RoundedButton
            {
                Margin = new MarginPadding { Horizontal = 16, Vertical = 8 },
                Width = 72,
                Height = 28,
                BackgroundColour = colourProvider.Background3,
                Text = OnlineBeatmapCollectionStrings.Back,
                Action = () => Back?.Invoke(),
            };
        }

        #region Installed state

        /// <summary>
        /// Re-checks which of the collection's difficulties are installed, updating rows, the indicator, filter and downloads.
        /// </summary>
        public void RefreshInstalled()
        {
            if (Detail == null || disposed)
                return;

            installedIds = findLocalIds(Detail.Beatmaps.Select(b => b.Id).ToArray());

            foreach (var row in rows)
                row.Installed.Value = installedIds.Contains(row.Beatmap.Id);

            DownloadQueue.RefreshInstalled();
            updatesPanel?.RefreshDownloadState();
            updateInstalledDisplay();
            updateNextPickHero();
            applyFilter();
        }

        private (int sets, int difficulties) countMissing()
        {
            if (Detail == null)
                return (0, 0);

            var missing = OnlineCollectionDownloadQueue.FindMissingSets(Detail.Beatmaps, id => installedIds.Contains(id));
            return (missing.Count, missing.Sum(m => m.Beatmaps.Count));
        }

        private void updateInstalledDisplay()
        {
            if (Detail == null)
                return;

            int total = Detail.Beatmaps.Count;
            int installed = InstalledCount;

            installedIndicator?.SetInstalled(installed, total);

            if (downloadButton != null)
            {
                bool anyMissing = installed < total;
                downloadButton.Text = DownloadQueue.IsActive
                    ? $@"{OnlineCollectionDetailStrings.Downloading} {(int)Math.Round(DownloadQueue.OverallProgress * 100)}%"
                    : anyMissing ? OnlineCollectionDetailStrings.DownloadMissing : OnlineCollectionDetailStrings.AllInstalled;
                downloadButton.Enabled.Value = anyMissing || DownloadQueue.IsActive || DownloadQueue.FailedCount > 0;
                // With nothing to fetch, the "x/y installed" chip says so on its own (and still opens the menu).
                downloadButton.Alpha = downloadButton.Enabled.Value ? 1 : 0;
            }

            if (playButton != null)
                playButton.Enabled.Value = installed > 0;

            downloadPanel?.Refresh();
        }

        private void onDownloadQueueChanged()
        {
            installedIndicator?.SetDownloadProgress(DownloadQueue.IsActive ? DownloadQueue.OverallProgress : null);
            updateInstalledDisplay();
        }

        private void applyFilter()
        {
            bool onlyInstalled = InstalledOnly.Value;
            int visible = 0;

            foreach (var row in rows)
            {
                progressByBeatmapId.TryGetValue(row.Beatmap.Id, out var mapProgress);
                bool show = OnlineCollectionFilterEngine.Matches(row.Beatmap, FilterState, row.Installed.Value, mapProgress);
                if (onlyInstalled && !row.Installed.Value)
                    show = false;

                row.Alpha = show ? 1 : 0;
                if (show) visible++;
            }

            foreach (var row in rows)
                row.ReorderEnabled.Value = CanReorder;

            if (filterEmptyText != null)
            {
                bool anyFilter = onlyInstalled || FilterState.HasAnyFilter;
                bool installedOnlyActive = onlyInstalled
                                           && FilterState.ActiveFilterCount <= (FilterState.InstalledFilter == CollectionInstalledFilter.InstalledOnly ? 1 : 0);
                filterEmptyText.Text = installedOnlyActive
                    ? OnlineCollectionDetailStrings.NoInstalledMaps
                    : ScosuCollectionDetailStrings.NoMatches;
                filterEmptyText.Alpha = anyFilter && visible == 0 && rows.Count > 0 ? 1 : 0;
            }

            updateFilterToggleButton();

            if (SelectedRow != null && !SelectedRow.IsPresent)
                selectIndex(nextVisible(selectedIndex, 1, includeStart: true), scroll: false);
        }

        public void SetActiveTab(OnlineCollectionDetailTab tab)
        {
            if (IsDynamic && tab is not (OnlineCollectionDetailTab.Maps or OnlineCollectionDetailTab.Stats))
                return;

            // A message about one tab shouldn't follow the player to another.
            if (tab != ActiveTab)
                hideStatus();

            ActiveTab = tab;

            if (mapsPanel != null) mapsPanel.Alpha = tab == OnlineCollectionDetailTab.Maps ? 1 : 0;
            if (smartPicksPanel != null) smartPicksPanel.Alpha = tab == OnlineCollectionDetailTab.SmartPicks ? 1 : 0;
            if (statsPanel != null) statsPanel.Alpha = tab == OnlineCollectionDetailTab.Stats ? 1 : 0;
            if (leaderboardPanel != null) leaderboardPanel.Alpha = tab == OnlineCollectionDetailTab.Leaderboard ? 1 : 0;
            if (updatesPanel != null) updatesPanel.Alpha = tab == OnlineCollectionDetailTab.Updates ? 1 : 0;

            foreach (var button in detailTabButtons)
                button.SetActive(button.Tab == tab);

            switch (tab)
            {
                case OnlineCollectionDetailTab.SmartPicks:
                    smartPicksPanel?.EnsureFetched();
                    break;

                case OnlineCollectionDetailTab.Stats:
                    statsPanel?.EnsureFetched();
                    break;

                case OnlineCollectionDetailTab.Leaderboard:
                    leaderboardPanel?.EnsureFetched();
                    break;

                case OnlineCollectionDetailTab.Updates:
                    updatesPanel?.EnsureFetched();
                    break;
            }
        }

        public void ToggleFilterDrawer()
        {
            // The drawer lives on the maps tab. From another tab, go there rather than toggling something unseen.
            if (ActiveTab != OnlineCollectionDetailTab.Maps)
            {
                SetActiveTab(OnlineCollectionDetailTab.Maps);

                if (FilterDrawerOpen)
                    return;
            }

            FilterDrawerOpen = !FilterDrawerOpen;
            updateFilterDrawerVisibility();

            if (FilterDrawerOpen)
                filterDrawer?.EnsurePresetsLoaded();

            updateFilterToggleButton();
        }

        private void updateFilterDrawerVisibility()
        {
            if (filterDrawerHost == null)
                return;

            filterDrawerHost.Alpha = FilterDrawerOpen ? 1 : 0;
            updateFilterDrawerHeight();
        }

        /// <summary>
        /// The drawer takes what it needs, but in a short view it scrolls rather than squeeze the maps out.
        /// </summary>
        private void updateFilterDrawerHeight()
        {
            if (filterDrawerHost == null || filterDrawer == null || mapsPanel == null)
                return;

            float height = 0;

            if (FilterDrawerOpen)
            {
                float room = Math.Max(min_drawer_height, mapsPanel.DrawHeight - row_height - 16);
                height = Math.Min(filterDrawer.DrawHeight + filterDrawerHost.Padding.Top, room);
            }

            if (filterDrawerHost.Height != height)
                filterDrawerHost.Height = height;
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();
            updateFilterDrawerHeight();
        }

        private void updateFilterToggleButton()
        {
            if (filtersToggleButton == null)
                return;

            filtersToggleButton.SetState(FilterState.ActiveFilterCount, FilterDrawerOpen);
        }

        public void PlayNextSuggested()
        {
            if (Detail == null || SuggestedNextPick == null)
                return;

            var pick = SuggestedNextPick.Value;
            if (pick.IsInstalled)
                Navigate?.Invoke(pick.Beatmap);
            else
                DownloadQueue.Enqueue(new[] { pick.Beatmap });
        }

        public void ToggleSubscription()
        {
            if (Detail == null || IsDynamic || subscribeInFlight || !api.IsLoggedIn)
                return;

            var detail = Detail;
            bool wasSubscribed = detail.IsSubscribed;
            bool target = !wasSubscribed;

            subscribeInFlight = true;
            hideStatus();
            detail.IsSubscribed = target;
            if (target)
                detail.UnseenChanges = 0;
            updateSubscribeButton();
            updateUpdatesTabLabel();

            var req = new SetBeatmapCollectionSubscriptionRequest(detail.Id, target);
            req.Success += () => Schedule(() =>
            {
                if (disposed) return;
                subscribeInFlight = false;
                updateSubscribeButton();
                DetailChanged?.Invoke(detail);
            });
            req.Failure += error => Schedule(() =>
            {
                if (disposed) return;
                subscribeInFlight = false;
                detail.IsSubscribed = wasSubscribed;
                updateSubscribeButton();
                showStatus(OnlineBeatmapCollectionStrings.DescribeFailure(req, error, ScosuCollectionDetailStrings.UpdateSubscriptionFailed));
            });
            api.Queue(req);
        }

        private static LocalisableString updatesTabLabel(APIBeatmapCollectionDetail detail)
            => detail.UnseenChanges is > 0 ? ScosuCollectionDetailStrings.UpdatesCount(detail.UnseenChanges.Value) : ScosuCollectionDetailStrings.Updates;

        private void updateUpdatesTabLabel()
        {
            if (Detail == null)
                return;

            foreach (var button in detailTabButtons)
            {
                if (button.Tab == OnlineCollectionDetailTab.Updates)
                    button.SetText(updatesTabLabel(Detail));
            }
        }

        private void updateSubscribeButton()
        {
            if (subscribeButton == null || Detail == null)
                return;

            subscribeButton.SetText(Detail.IsSubscribed ? ScosuCollectionDetailStrings.Subscribed : ScosuCollectionDetailStrings.Subscribe);
            subscribeButton.SetActive(Detail.IsSubscribed);
            subscribeButton.Enabled.Value = api.IsLoggedIn && !subscribeInFlight;
        }

        private void fetchProgress()
        {
            if (Detail == null || IsDynamic || !api.IsLoggedIn)
                return;

            long targetId = Detail.Id;
            string key = $@"{FilterState.Variant}:{string.Join(',', Detail.Beatmaps.Select(b => b.Id).OrderBy(id => id))}";

            if (key == progressKey)
                return;

            progressKey = key;

            var req = new GetBeatmapCollectionProgressRequest(targetId, FilterState.Variant);
            req.Success += res => Schedule(() =>
            {
                if (disposed || Detail == null || Detail.Id != targetId)
                    return;

                Progress = res;
                progressByBeatmapId.Clear();
                foreach (var b in res.Beatmaps)
                    progressByBeatmapId[b.BeatmapId] = b;

                updateNextPickHero();
                applyFilter();
            });
            req.Failure += _ => Schedule(() =>
            {
                // Try again at the next rebuild.
                if (progressKey == key)
                    progressKey = null;
            });
            api.Queue(req);
        }

        private void updateNextPickHero()
        {
            if (Detail == null)
                return;

            SuggestedNextPick = OnlineCollectionFilterEngine.RecommendNextMap(Detail.Beatmaps, installedIds, Progress, Potential);

            if (progressSummaryText != null)
            {
                if (Progress != null && Progress.Total > 0)
                {
                    var progress = ScosuCollectionDetailStrings.Progress(Progress.Passed, Progress.Total, Progress.FullCombos, Progress.Ss);
                    progressSummaryText.Text = Progress.RankedScore > 0
                        ? LocalisableString.Interpolate($@"{progress} · {ScosuCollectionDetailStrings.RankedScore(OnlineCollectionFilterEngine.FormatCompactScore(Progress.RankedScore))}")
                        : progress;
                    progressSummaryText.Alpha = 1;
                }
                else
                {
                    progressSummaryText.Alpha = 0;
                }
            }

            if (nextPickContainer == null)
                return;

            nextPickContainer.Clear();

            if (SuggestedNextPick == null)
            {
                nextPickContainer.Alpha = 0;
                return;
            }

            var pick = SuggestedNextPick.Value;
            nextPickContainer.Alpha = 1;

            var gainText = pick.ExpectedGain is > 0
                ? new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Text = pick.GainPerMinute is > 0
                        ? $@"{OnlineCollectionFilterEngine.FormatScoreGain(pick.ExpectedGain.Value)} ({OnlineCollectionFilterEngine.FormatCompactScore((long)Math.Round(pick.GainPerMinute.Value))}/min)"
                        : OnlineCollectionFilterEngine.FormatScoreGain(pick.ExpectedGain.Value),
                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
                    Colour = OnlineCollectionFilterEngine.MINT_GAIN_COLOUR,
                }
                : null;

            var infoFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
                // Narrow views: cut off before the button rather than run under it.
                Masking = true,
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = ScosuCollectionDetailStrings.UpNext,
                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                        Colour = colourProvider.Content2,
                    },
                    new TruncatingSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        MaxWidth = 280,
                        Text = $@"{pick.Beatmap.Title} [{pick.Beatmap.Difficulty}]",
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        Colour = Color4.White,
                    },
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = LocalisableString.Interpolate($@"· {pick.ReasonText}"),
                        Font = OsuFont.GetFont(size: 11),
                        Colour = colourProvider.Content2,
                    },
                },
            };

            if (gainText != null)
                infoFlow.Add(gainText);

            nextPickContainer.Child = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 28,
                Masking = true,
                CornerRadius = 6,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background5,
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.Y,
                        Width = 3,
                        Colour = colourProvider.Highlight1,
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 10, Right = 6 },
                        ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                infoFlow,
                                new RoundedButton
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Width = 86,
                                    Height = 22,
                                    BackgroundColour = colourProvider.Background3,
                                    Text = pick.IsInstalled ? ScosuCollectionDetailStrings.Continue : ScosuCollectionDetailStrings.Download,
                                    Action = PlayNextSuggested,
                                },
                            },
                        },
                    },
                },
            };
        }

        #endregion

        #region Layout

        private void rebuildView()
        {
            // Adding or removing a map rebuilds everything. Stay where the player was.
            double scrollPosition = beatmapScroll?.Current ?? 0;
            long? selectedId = SelectedRow?.Beatmap.Id;
            int previousIndex = selectedIndex;

            CloseFlyout();
            contentContainer.Clear();
            rows.Clear();
            selectedIndex = -1;
            draggedRow = null;

            if (Detail == null)
                return;

            var detail = Detail;
            bool canEditMaps = IsOwn && !IsDynamic;

            installedIds = findLocalIds(detail.Beatmaps.Select(b => b.Id).ToArray());

            var stats = OnlineCollectionStats.From(detail);

            // Row 1: back, title, privacy, favourite, more.
            var titleRow = new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 28,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(GridSizeMode.Absolute, 10),
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                Content = new[]
                {
                    new[]
                    {
                        new RoundedButton
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Width = 72,
                            Height = 28,
                            BackgroundColour = colourProvider.Background3,
                            Text = OnlineBeatmapCollectionStrings.Back,
                            Action = () => Back?.Invoke(),
                        },
                        Empty(),
                        new TruncatingSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            RelativeSizeAxes = Axes.X,
                            Text = detail.Name,
                            Font = OsuFont.GetFont(size: 20, weight: FontWeight.SemiBold),
                            Colour = Color4.White,
                        },
                        IsDynamic ? createDynamicActions() : new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Margin = new MarginPadding { Left = 10 },
                            Children = new Drawable[]
                            {
                                DrawableOnlineCollectionCard.CreatePrivacyBadge(detail.IsPublic, colourProvider).With(d =>
                                {
                                    d.Anchor = Anchor.CentreLeft;
                                    d.Origin = Anchor.CentreLeft;
                                }),
                                favouriteButton = new OnlineCollectionFavouriteButton
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    IsFavourite = { Value = detail.IsFavourite },
                                    FavouriteCount = { Value = detail.FavouriteCount },
                                    // Action first: assigning it re-enables a clickable.
                                    Action = ToggleFavourite,
                                    Enabled = { Value = api.IsLoggedIn },
                                },
                                subscribeButton = new CollectionPillButton(detail.IsSubscribed ? ScosuCollectionDetailStrings.Subscribed : ScosuCollectionDetailStrings.Subscribe)
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Action = ToggleSubscription,
                                },
                                new CollectionPillButton(ScosuCollectionDetailStrings.SaveSync)
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Alpha = LibraryRequested != null ? 1 : 0,
                                    Action = () => LibraryRequested?.Invoke(detail),
                                },
                                moreButton = new IconButton
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Icon = FontAwesome.Solid.EllipsisH,
                                    IconScale = new Vector2(0.9f),
                                    TooltipText = OnlineCollectionDetailStrings.More,
                                    Alpha = createMoreMenuItems(detail).Any() ? 1 : 0,
                                    Action = ShowMoreMenu,
                                },
                            },
                        },
                    },
                },
            };

            // Row 2: owner, count, stats.
            var metaRow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(8, 4),
                Children = new Drawable[]
                {
                    DrawableOnlineCollectionCard.CreateOwner(detail, colourProvider),
                    createMetaSeparator(),
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = IsDynamic
                            ? DynamicEvaluation?.Truncated == true
                                ? ScosuCollectionDetailStrings.RuleLimitReached(detail.BeatmapCount)
                                : OnlineBeatmapCollectionStrings.BeatmapCount(detail.BeatmapCount)
                            : OnlineBeatmapCollectionStrings.BeatmapCountOfMax(detail.BeatmapCount),
                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Highlight1,
                    },
                    createMetaSeparator(),
                    createStat(FontAwesome.Solid.Star, OnlineCollectionDetailStrings.FormatStars(stats.AverageStars), OnlineCollectionDetailStrings.StatStars, out statsStarsText),
                    createStat(FontAwesome.Solid.Drum, OnlineCollectionDetailStrings.FormatBpmRange(stats.MinBpm, stats.MaxBpm), OnlineCollectionDetailStrings.StatBpm, out statsBpmText),
                    createStat(FontAwesome.Regular.Clock, OnlineCollectionDetailStrings.FormatDuration(stats.DurationSeconds), OnlineCollectionDetailStrings.StatLength, out statsLengthText),
                    progressSummaryText = new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Content1,
                        Alpha = 0,
                    },
                }.Select(createMetaCell).ToArray(),
            };

            var tagRow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(6, 4),
            };

            if (detail.Tags is { Count: > 0 })
            {
                foreach (var tag in detail.Tags.Take(5))
                    tagRow.Add(new OnlineCollectionTagChip(tag.Value));
            }

            // Row 3: primary actions on the left, installed state and filter on the right.
            var leftActions = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(8, 6),
                Children = new Drawable[]
                {
                    playButton = new RoundedButton
                    {
                        Width = 84,
                        Height = 28,
                        BackgroundColour = colourProvider.Colour3,
                        Text = OnlineCollectionDetailStrings.Play,
                        Action = ShowPlayMenu,
                    },
                    downloadButton = new RoundedButton
                    {
                        Width = 140,
                        Height = 28,
                        BackgroundColour = colourProvider.Background3,
                        Text = OnlineCollectionDetailStrings.DownloadMissing,
                        Action = ShowDownloadMenu,
                    },
                },
            };

            addCurrentButton = null;
            Drawable? currentDifficultyState = null;

            if (canEditMaps && currentDifficulty != null && currentDifficulty.Id > 0)
            {
                bool alreadyIn = detail.Beatmaps.Any(b => b.Id == currentDifficulty.Id);
                bool full = detail.IsFull && !alreadyIn;

                // Only something to press when pressing it would do something; otherwise a quiet note.
                if (alreadyIn || full)
                    currentDifficultyState = createCurrentDifficultyState(alreadyIn);
                else
                {
                    leftActions.Add(addCurrentButton = new RoundedButton
                    {
                        Width = 168,
                        Height = 28,
                        Text = OnlineBeatmapCollectionStrings.AddCurrentDifficulty,
                        BackgroundColour = colourProvider.Background3,
                        Action = addCurrentDifficulty,
                        Enabled = { Value = !addingCurrent },
                    });
                }
            }

            var actionsRow = new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                ColumnDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    new Drawable[]
                    {
                        leftActions,
                        new FillFlowContainer
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Margin = new MarginPadding { Left = 8, Top = 1 },
                            Children = new[]
                            {
                                currentDifficultyState ?? Empty(),
                                installedIndicator = new OnlineCollectionInstalledIndicator
                                {
                                    Action = ShowDownloadMenu,
                                },
                                installedOnlyToggle = new OnlineCollectionFilterToggle(OnlineCollectionDetailStrings.InstalledOnly)
                                {
                                    Current = { BindTarget = InstalledOnly },
                                },
                                filtersToggleButton = new OnlineCollectionFilterButton
                                {
                                    Action = ToggleFilterDrawer,
                                },
                            },
                        },
                    },
                },
            };

            rowsFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, row_spacing),
            };

            var listFlow = new FillFlowContainer
            {
                Padding = new MarginPadding { Horizontal = 16 },
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 5),
            };

            if (!string.IsNullOrWhiteSpace(detail.Description))
            {
                listFlow.Add(new OsuTextFlowContainer(s =>
                {
                    s.Font = OsuFont.GetFont(size: 13);
                    s.Colour = colourProvider.Content1;
                })
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Text = detail.Description,
                });
            }

            if (detail.Beatmaps.Count == 0)
            {
                listFlow.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 140,
                    Child = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = IsDynamic ? ScosuCollectionDetailStrings.NoRuleMatches : OnlineBeatmapCollectionStrings.EmptyCollectionBeatmaps,
                        Font = OsuFont.GetFont(size: 15),
                        Colour = colourProvider.Content2,
                    },
                });
            }
            else
            {
                foreach (var beatmap in detail.Beatmaps)
                {
                    var row = new DrawableCollectionBeatmapRow(beatmap, installedIds.Contains(beatmap.Id), canEditMaps, removingBeatmapIds.Contains(beatmap.Id), rulesets)
                    {
                        Navigate = b => Navigate?.Invoke(b),
                        Remove = canEditMaps ? removeBeatmap : null,
                        RequestSelect = selectRow,
                        DragStarted = onRowDragStarted,
                        Dragged = onRowDragged,
                        DragEnded = onRowDragEnded,
                    };
                    rows.Add(row);
                    rowsFlow.Add(row);
                }

                listFlow.Add(rowsFlow);
                listFlow.Add(filterEmptyText = new OsuSpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Margin = new MarginPadding { Top = 40 },
                    Text = OnlineCollectionDetailStrings.NoInstalledMaps,
                    Font = OsuFont.GetFont(size: 15),
                    Colour = colourProvider.Content2,
                    Alpha = 0,
                });
            }

            detailTabButtons.Clear();
            var tabBar = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Padding = new MarginPadding { Horizontal = 16, Top = 3, Bottom = 1 },
                Spacing = new Vector2(4, 0),
            };

            detailTabButtons.Add(new OnlineCollectionDetailTabButton(OnlineCollectionDetailTab.Maps, ScosuCollectionDetailStrings.Maps, FontAwesome.Solid.List));
            if (!IsDynamic)
            {
                detailTabButtons.Add(new OnlineCollectionDetailTabButton(OnlineCollectionDetailTab.Leaderboard, ScosuCollectionDetailStrings.Leaderboard, FontAwesome.Solid.Trophy));
                detailTabButtons.Add(new OnlineCollectionDetailTabButton(OnlineCollectionDetailTab.SmartPicks, ScosuCollectionDetailStrings.SmartPicks));
            }

            detailTabButtons.Add(new OnlineCollectionDetailTabButton(OnlineCollectionDetailTab.Stats, ScosuCollectionDetailStrings.Stats));
            if (!IsDynamic)
                detailTabButtons.Add(new OnlineCollectionDetailTabButton(OnlineCollectionDetailTab.Updates, updatesTabLabel(detail)));

            foreach (var button in detailTabButtons)
            {
                var tab = button.Tab;
                button.Action = () => SetActiveTab(tab);

                if (tab == OnlineCollectionDetailTab.SmartPicks)
                {
                    tabBar.Add(new Container
                    {
                        Width = 9,
                        Height = 30,
                        Child = new Box
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Width = 1,
                            Height = 16,
                            Colour = Color4.White.Opacity(0.15f),
                        },
                    });
                }

                tabBar.Add(button);
            }

            filterDrawer = new OnlineCollectionFilterDrawer(FilterState, applyFilter, () => api.IsLoggedIn, supportsPlayState: !IsDynamic);
            filterDrawerHost = new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 0,
                Padding = new MarginPadding { Horizontal = 16, Top = 6 },
                Masking = true,
                Alpha = FilterDrawerOpen ? 1 : 0,
                Child = new OsuScrollContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = filterDrawer,
                },
            };

            mapsPanel = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Child = new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(),
                    },
                    Content = new[]
                    {
                        new Drawable[] { filterDrawerHost },
                        new Drawable[]
                        {
                            beatmapScroll = new OsuScrollContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                Padding = new MarginPadding { Vertical = 8 },
                                Child = listFlow,
                            },
                        },
                    },
                },
            };

            statsPanel = new OnlineCollectionStatsPanel(detail, localOnly: IsDynamic) { Alpha = 0 };
            var tabPanels = new Container { RelativeSizeAxes = Axes.Both };
            tabPanels.Add(mapsPanel);
            tabPanels.Add(statsPanel);

            if (!IsDynamic)
            {
                smartPicksPanel = new OnlineCollectionSmartPicksPanel(detail, b => Navigate?.Invoke(b), potential =>
                {
                    Potential = potential;
                    updateNextPickHero();
                })
                {
                    Alpha = 0,
                };

                leaderboardPanel = new OnlineCollectionLeaderboardPanel(detail)
                {
                    Alpha = 0,
                };

                updatesPanel = new OnlineCollectionUpdatesPanel(
                    detail,
                    addedIds =>
                    {
                        var addedMaps = detail.Beatmaps.Where(b => addedIds.Contains(b.Id)).ToList();
                        if (addedMaps.Count > 0)
                            DownloadQueue.Enqueue(addedMaps);
                    },
                    _ =>
                    {
                        updateUpdatesTabLabel();
                        DetailChanged?.Invoke(detail);
                    },
                    Fetch,
                    DownloadQueue,
                    id => installedIds.Contains(id))
                {
                    Alpha = 0,
                };

                tabPanels.Add(smartPicksPanel);
                tabPanels.Add(leaderboardPanel);
                tabPanels.Add(updatesPanel);
            }

            Color4? accent = OnlineCollectionFilterEngine.TryParseAccentColour(detail.AccentColour);

            contentContainer.Child = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Masking = true,
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = colourProvider.Background4,
                                },
                                new Container
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    RelativeSizeAxes = Axes.Both,
                                    Width = 0.55f,
                                    Alpha = 0.42f,
                                    Child = new OnlineCollectionCover(detail.CoverBeatmapSetId, IsDynamic ? accent : null)
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                    },
                                },
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = ColourInfo.GradientHorizontal(colourProvider.Background4, colourProvider.Background4.Opacity(0.55f)),
                                },
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Y,
                                    Width = accent.HasValue ? 4 : 0,
                                    Colour = accent ?? Color4.Transparent,
                                },
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Padding = new MarginPadding { Horizontal = 16, Vertical = 8 },
                                    Spacing = new Vector2(0, 5),
                                    Children = new Drawable[]
                                    {
                                        titleRow,
                                        metaRow,
                                        tagRow,
                                        nextPickContainer = new Container
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                        },
                                        actionsRow,
                                    },
                                },
                            },
                        },
                    },
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Children = new Drawable[]
                            {
                                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background5 },
                                tabBar,
                                new Box
                                {
                                    Anchor = Anchor.BottomLeft,
                                    Origin = Anchor.BottomLeft,
                                    RelativeSizeAxes = Axes.X,
                                    Height = 1,
                                    Colour = Color4.White.Opacity(0.08f),
                                },
                            },
                        },
                    },
                    new Drawable[]
                    {
                        actionStatusText = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Padding = new MarginPadding { Horizontal = 16, Top = 4 },
                            Font = OsuFont.GetFont(size: 13),
                            Colour = colours.Red1,
                            Alpha = 0,
                        },
                    },
                    new Drawable[] { tabPanels },
                },
            };

            if (rows.Count > 0)
            {
                int kept = rows.FindIndex(r => r.Beatmap.Id == selectedId);
                selectIndex(kept >= 0 ? kept : Math.Max(previousIndex, 0), scroll: false);
            }

            updateSubscribeButton();
            updateDynamicActions();
            updateInstalledDisplay();
            updateNextPickHero();
            installedIndicator.SetDownloadProgress(DownloadQueue.IsActive ? DownloadQueue.OverallProgress : null);
            SetActiveTab(ActiveTab);
            applyFilter();
            fetchProgress();

            // A rebuilt drawer starts without its saved presets.
            if (FilterDrawerOpen)
                filterDrawer.EnsurePresetsLoaded();

            // Once laid out, as there's nothing to scroll before that.
            if (scrollPosition > 0)
                ScheduleAfterChildren(() => beatmapScroll?.ScrollTo(scrollPosition, false));
        }

        private static Drawable createMetaCell(Drawable content)
        {
            content.Anchor = Anchor.CentreLeft;
            content.Origin = Anchor.CentreLeft;

            // Wrapping needs every item anchored alike, at one height.
            return new Container
            {
                AutoSizeAxes = Axes.X,
                Height = 20,
                Child = content,
            };
        }

        private Drawable createMetaSeparator() => new OsuSpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Text = @"•",
            Font = OsuFont.GetFont(size: 13),
            Colour = colourProvider.Content2,
        };

        private Drawable createCurrentDifficultyState(bool added) => new OnlineCollectionNote(
            added ? FontAwesome.Solid.Check : FontAwesome.Solid.Ban,
            added ? OnlineBeatmapCollectionStrings.Added : OnlineBeatmapCollectionStrings.Full,
            added ? OnlineCollectionDetailStrings.CurrentDifficultyAdded : default)
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

        private Drawable createStat(IconUsage icon, string value, LocalisableString label, out OsuSpriteText valueText) => new FillFlowContainer
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(4, 0),
            Margin = new MarginPadding { Right = 4 },
            Children = new Drawable[]
            {
                new SpriteIcon
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Size = new Vector2(11),
                    Icon = icon,
                    Colour = colourProvider.Content2,
                },
                valueText = new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Text = value,
                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                    Colour = colourProvider.Content1,
                },
                new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Text = label,
                    Font = OsuFont.GetFont(size: 12),
                    Colour = colourProvider.Content2,
                },
            },
        };

        /// <summary>
        /// The displayed stats, as "stars|bpm|length" (for tests).
        /// </summary>
        public string StatsDisplay => $@"{statsStarsText?.Text}|{statsBpmText?.Text}|{statsLengthText?.Text}";

        private void showStatus(LocalisableString text, bool error = true)
        {
            if (actionStatusText == null)
                return;

            statusExpiry?.Cancel();
            actionStatusText.Text = text;
            actionStatusText.Colour = error ? colours.Red1 : colourProvider.Content2;
            actionStatusText.Alpha = 1;

            // Errors stay until something else happens; a confirmation like "Copied!" goes by itself.
            if (!error)
                statusExpiry = Scheduler.AddDelayed(hideStatus, 2500);
        }

        /// <summary>
        /// Reports an action on this collection which failed outside the view (deleting it).
        /// </summary>
        public void ShowError(LocalisableString text) => showStatus(text);

        private void hideStatus()
        {
            if (actionStatusText != null)
                actionStatusText.Alpha = 0;
        }

        #endregion

        #region Flyouts (play, download, more)

        public void ShowPlayMenu()
        {
            if (Detail == null || playButton == null)
                return;

            int installed = InstalledCount;
            int missing = Detail.Beatmaps.Count - installed;

            var flyout = new OnlineCollectionDetailFlyout(playButton, 260);

            flyout.Add(new OnlineCollectionFlyoutItem(FontAwesome.Solid.Play, OnlineCollectionDetailStrings.PlayInOrder, OnlineCollectionDetailStrings.PlayInOrderDescription)
            {
                Action = () => StartPlay(OnlineCollectionPlayOrder.Sequential),
                Enabled = { Value = installed > 0 },
            });
            flyout.Add(new OnlineCollectionFlyoutItem(FontAwesome.Solid.Random, OnlineCollectionDetailStrings.PlayShuffled, OnlineCollectionDetailStrings.PlayShuffledDescription)
            {
                Action = () => StartPlay(OnlineCollectionPlayOrder.Shuffle),
                Enabled = { Value = installed > 0 },
            });

            LocalisableString note = installed == 0
                ? OnlineCollectionDetailStrings.NothingToPlay
                : missing > 0 ? OnlineCollectionDetailStrings.PlaySkipsMissing(missing) : default;

            if (!string.IsNullOrEmpty(note.ToString()))
            {
                flyout.Add(new OsuTextFlowContainer(s =>
                {
                    s.Font = OsuFont.GetFont(size: 12);
                    s.Colour = installed == 0 ? colours.Yellow : colourProvider.Content2;
                })
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = 8, Vertical = 5 },
                    Text = note,
                });
            }

            showFlyout(flyout);
        }

        public void ShowDownloadMenu()
        {
            if (Detail == null || downloadButton == null || installedIndicator == null)
                return;

            var flyout = new OnlineCollectionDetailFlyout(downloadButton.Alpha > 0 ? downloadButton : installedIndicator, 300);
            flyout.Add(downloadPanel = new OnlineCollectionDownloadPanel(DownloadQueue, countMissing, DownloadMissing));
            showFlyout(flyout);
        }

        public void ShowMoreMenu()
        {
            if (Detail == null || moreButton == null)
                return;

            var items = createMoreMenuItems(Detail).ToArray();
            if (items.Length == 0)
                return;

            var flyout = new OnlineCollectionDetailFlyout(moreButton, 200);
            flyout.AddRange(items);
            showFlyout(flyout);
        }

        private IEnumerable<OnlineCollectionFlyoutItem> createMoreMenuItems(APIBeatmapCollectionDetail detail)
        {
            if (IsDynamic)
                yield break;

            if (detail.IsPublic && CopyShareLink != null)
            {
                yield return new OnlineCollectionFlyoutItem(FontAwesome.Solid.Link, OnlineBeatmapCollectionStrings.CopyShareLink)
                {
                    Action = () =>
                    {
                        CloseFlyout();
                        CopyShareLink(detail);
                        showStatus(OnlineBeatmapCollectionStrings.LinkCopied, error: false);
                    },
                };
            }

            if (!IsOwn)
                yield break;

            yield return new OnlineCollectionFlyoutItem(FontAwesome.Solid.Plus, OnlineBeatmapCollectionStrings.AddBeatmap)
            {
                Action = () =>
                {
                    CloseFlyout();
                    AddBeatmapsRequested?.Invoke(detail);
                },
                Enabled = { Value = !detail.IsFull },
            };

            yield return new OnlineCollectionFlyoutItem(FontAwesome.Solid.PencilAlt, OnlineBeatmapCollectionStrings.Edit)
            {
                Action = () =>
                {
                    CloseFlyout();
                    EditRequested?.Invoke(detail);
                },
            };

            yield return new OnlineCollectionFlyoutItem(FontAwesome.Solid.Trash, OnlineBeatmapCollectionStrings.Delete, dangerous: true)
            {
                Action = () =>
                {
                    CloseFlyout();
                    DeleteRequested?.Invoke(detail);
                },
            };
        }

        private void showFlyout(OnlineCollectionDetailFlyout flyout)
        {
            CloseFlyout();

            OpenFlyout = flyout;

            flyoutLayer.Add(new FlyoutDismissArea { Dismiss = CloseFlyout });
            flyoutLayer.Add(flyout);

            // Below the button, kept inside the view (right-aligned to the button when there's no room to its right).
            var quad = flyout.AnchorDrawable.ScreenSpaceDrawQuad;
            var bottomLeft = flyoutLayer.ToLocalSpace(quad.BottomLeft);
            var bottomRight = flyoutLayer.ToLocalSpace(quad.BottomRight);

            float x = bottomLeft.X;
            if (x + flyout.Width > flyoutLayer.DrawWidth - 8)
                x = Math.Max(8, bottomRight.X - flyout.Width);

            flyout.Position = new Vector2(x, bottomLeft.Y + 6);
        }

        public void CloseFlyout()
        {
            if (OpenFlyout == null)
                return;

            OpenFlyout = null;
            downloadPanel = null;

            foreach (var child in flyoutLayer.Children.ToArray())
            {
                // The click catcher goes at once so it can't swallow the next click; the panel just fades.
                if (child is FlyoutDismissArea)
                    flyoutLayer.Remove(child, true);
                else
                    child.FadeOut(100).Expire();
            }
        }

        private partial class FlyoutDismissArea : Drawable
        {
            public Action? Dismiss;

            public FlyoutDismissArea()
            {
                RelativeSizeAxes = Axes.Both;
                AlwaysPresent = true;
            }

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                Dismiss?.Invoke();
                return true;
            }

            protected override bool OnScroll(ScrollEvent e)
            {
                Dismiss?.Invoke();
                return false;
            }
        }

        #endregion

        #region Play, download, favourite

        /// <summary>
        /// Starts playing the collection's installed difficulties (in the current order, or shuffled), skipping missing ones.
        /// </summary>
        public void StartPlay(OnlineCollectionPlayOrder order)
        {
            CloseFlyout();

            if (Detail == null || InstalledCount == 0)
                return;

            var queue = new OnlineCollectionPlayQueue(Detail.Name, Detail.Beatmaps.ToList(), order);

            if (PlayRequested != null)
            {
                PlayRequested(queue);
                return;
            }

            if (game == null)
                return;

            game.PerformFromScreen(screen => screen.Push(new OnlineCollectionPlaySessionScreen(queue)), new[] { typeof(SongSelect) });
            this.FindClosestParent<OnlineBeatmapCollectionsOverlay>()?.Hide();
        }

        /// <summary>
        /// Queues every set the collection is missing for download.
        /// </summary>
        public void DownloadMissing()
        {
            if (Detail == null)
                return;

            DownloadQueue.Enqueue(Detail.Beatmaps);
        }

        public void ToggleFavourite()
        {
            if (Detail == null || IsDynamic || favouriteInFlight || !api.IsLoggedIn)
                return;

            var detail = Detail;
            bool wasFavourite = detail.IsFavourite;
            int previousCount = detail.FavouriteCount;
            bool target = !wasFavourite;

            favouriteInFlight = true;
            hideStatus();

            // Optimistic; put back if the server says no.
            applyFavourite(target, Math.Max(0, previousCount + (target ? 1 : -1)));
            if (favouriteButton != null)
                favouriteButton.Enabled.Value = false;

            var request = new SetBeatmapCollectionFavouriteRequest(detail.Id, target);
            request.Success += () => Schedule(() =>
            {
                if (disposed)
                    return;

                favouriteInFlight = false;
                if (favouriteButton != null)
                    favouriteButton.Enabled.Value = true;

                DetailChanged?.Invoke(detail);
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed)
                    return;

                favouriteInFlight = false;
                applyFavourite(wasFavourite, previousCount);
                if (favouriteButton != null)
                    favouriteButton.Enabled.Value = true;
                showStatus(OnlineBeatmapCollectionStrings.DescribeFailure(request, error, OnlineCollectionDetailStrings.FavouriteFailed));
            });

            api.Queue(request);

            void applyFavourite(bool favourite, int count)
            {
                detail.IsFavourite = favourite;
                detail.FavouriteCount = count;

                if (favouriteButton != null)
                {
                    favouriteButton.IsFavourite.Value = favourite;
                    favouriteButton.FavouriteCount.Value = count;
                }
            }
        }

        #endregion

        #region Add / remove

        private void addCurrentDifficulty()
        {
            if (Detail == null || currentDifficulty == null || currentDifficulty.Id <= 0 || addingCurrent || Detail.IsFull)
                return;

            if (Detail.Beatmaps.Any(b => b.Id == currentDifficulty.Id))
                return;

            addingCurrent = true;
            if (addCurrentButton != null)
                addCurrentButton.Enabled.Value = false;
            hideStatus();

            var beatmapToAdd = currentDifficulty;
            var request = new AddBeatmapToCollectionRequest(Detail.Id, beatmapToAdd.Id);
            request.Success += () => Schedule(() =>
            {
                if (disposed)
                    return;

                addingCurrent = false;
                ApplyBeatmapAdded(beatmapToAdd);
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed)
                    return;

                addingCurrent = false;
                if (addCurrentButton != null && Detail != null && currentDifficulty != null)
                    addCurrentButton.Enabled.Value = !Detail.IsFull && Detail.Beatmaps.All(b => b.Id != currentDifficulty.Id);
                showStatus(OnlineBeatmapCollectionStrings.DescribeActionError(error));
            });

            api.Queue(request);
        }

        private void removeBeatmap(APIBeatmapCollectionBeatmap beatmap)
        {
            if (Detail == null || removingBeatmapIds.Contains(beatmap.Id))
                return;

            removingBeatmapIds.Add(beatmap.Id);
            hideStatus();

            rebuildView();

            var request = new RemoveBeatmapFromCollectionRequest(Detail.Id, beatmap.Id);
            request.Success += () => Schedule(() =>
            {
                if (disposed || Detail == null)
                    return;

                removingBeatmapIds.Remove(beatmap.Id);
                Detail.Beatmaps.RemoveAll(b => b.Id == beatmap.Id);
                Detail.BeatmapCount = Detail.Beatmaps.Count;
                Detail.CoverBeatmapSetId = Detail.Beatmaps.FirstOrDefault()?.BeatmapSetId ?? 0;
                OnlineCollectionStats.ApplyTo(Detail);

                rebuildView();
                DetailChanged?.Invoke(Detail);
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed)
                    return;

                removingBeatmapIds.Remove(beatmap.Id);
                rebuildView();
                showStatus(OnlineBeatmapCollectionStrings.DescribeActionError(error));
            });

            api.Queue(request);
        }

        #endregion

        #region Reordering

        private void onRowDragStarted(DrawableCollectionBeatmapRow row)
        {
            if (!CanReorder)
                return;

            CloseFlyout();
            draggedRow = row;
            orderBeforeDrag = rows.Select(r => r.Beatmap.Id).ToArray();
            row.Dragging.Value = true;
            selectRow(row);

            if (rowsFlow != null)
            {
                rowsFlow.LayoutDuration = 160;
                rowsFlow.LayoutEasing = Easing.OutQuint;
            }
        }

        private void onRowDragged(DrawableCollectionBeatmapRow row, Vector2 screenSpacePosition)
        {
            if (row != draggedRow || rowsFlow == null)
                return;

            lastDragScreenPosition = screenSpacePosition;

            float y = rowsFlow.ToLocalSpace(screenSpacePosition).Y;
            int target = Math.Clamp((int)Math.Floor(y / (row_height + row_spacing)), 0, rows.Count - 1);

            moveRow(row, target);
        }

        private void onRowDragEnded(DrawableCollectionBeatmapRow row)
        {
            if (row != draggedRow)
                return;

            row.Dragging.Value = false;
            draggedRow = null;
            lastDragScreenPosition = null;

            Scheduler.AddDelayed(() =>
            {
                if (rowsFlow != null && draggedRow == null)
                    rowsFlow.LayoutDuration = 0;
            }, 200);

            var before = orderBeforeDrag;
            orderBeforeDrag = null;

            if (before != null)
                commitOrder(before);
        }

        /// <summary>
        /// Moves the selected beatmap up or down by one and saves the order (owner only).
        /// </summary>
        public bool MoveSelected(int delta)
        {
            if (!CanReorder || SelectedRow == null)
                return false;

            var row = SelectedRow;
            int target = Math.Clamp(selectedIndex + delta, 0, rows.Count - 1);
            if (target == selectedIndex)
                return false;

            var before = rows.Select(r => r.Beatmap.Id).ToArray();
            moveRow(row, target);
            commitOrder(before);
            beatmapScroll?.ScrollIntoView(row);
            return true;
        }

        private void moveRow(DrawableCollectionBeatmapRow row, int target)
        {
            int current = rows.IndexOf(row);
            if (current < 0 || current == target)
                return;

            bool wasSelected = selectedIndex == current;

            rows.RemoveAt(current);
            rows.Insert(target, row);
            applyRowLayoutOrder();

            if (wasSelected)
                selectedIndex = target;
            else
                selectedIndex = rows.FindIndex(r => r.Selected.Value);
        }

        private void applyRowLayoutOrder()
        {
            if (rowsFlow == null)
                return;

            for (int i = 0; i < rows.Count; i++)
                rowsFlow.SetLayoutPosition(rows[i], i);
        }

        private void commitOrder(long[] before)
        {
            if (Detail == null)
                return;

            var detail = Detail;
            long[] after = rows.Select(r => r.Beatmap.Id).ToArray();

            if (before.SequenceEqual(after))
                return;

            var previousBeatmaps = detail.Beatmaps.ToList();
            long previousCover = detail.CoverBeatmapSetId;

            // Optimistic: the list already shows the new order.
            var byId = detail.Beatmaps.ToDictionary(b => b.Id);
            detail.Beatmaps = after.Where(byId.ContainsKey).Select(id => byId[id]).ToList();
            detail.CoverBeatmapSetId = detail.Beatmaps.FirstOrDefault()?.BeatmapSetId ?? 0;

            showStatus(OnlineCollectionDetailStrings.ReorderSaving, error: false);

            var request = new ReorderBeatmapCollectionRequest(detail.Id, after);
            activeReorder = request;
            applyFilter();

            request.Success += () => Schedule(() =>
            {
                if (disposed || activeReorder != request)
                    return;

                activeReorder = null;
                hideStatus();
                applyFilter();
                DetailChanged?.Invoke(detail);
            });
            request.Failure += e => Schedule(() =>
            {
                if (disposed || activeReorder != request)
                    return;

                activeReorder = null;

                if ((e as APIException)?.StatusCode == HttpStatusCode.Conflict)
                {
                    // Our copy is stale (a beatmap was added or removed elsewhere): reload the server's truth.
                    Fetch();
                    Schedule(() => showStatus(OnlineCollectionDetailStrings.ReorderStale));
                    return;
                }

                detail.Beatmaps = previousBeatmaps;
                detail.CoverBeatmapSetId = previousCover;

                var rowById = rows.ToDictionary(r => r.Beatmap.Id);
                var selected = SelectedRow;

                rows.Clear();
                rows.AddRange(before.Where(rowById.ContainsKey).Select(id => rowById[id]));
                applyRowLayoutOrder();
                selectedIndex = selected != null ? rows.IndexOf(selected) : -1;

                applyFilter();
                showStatus(OnlineCollectionDetailStrings.ReorderFailed);
            });

            api.Queue(request);
        }

        protected override void Update()
        {
            base.Update();

            // Scroll while dragging near the top or bottom of the list.
            if (draggedRow != null && lastDragScreenPosition is Vector2 pos && beatmapScroll != null)
            {
                var local = beatmapScroll.ToLocalSpace(pos);
                const float edge = 40;
                float delta = 0;

                if (local.Y < edge)
                    delta = -(edge - local.Y);
                else if (local.Y > beatmapScroll.DrawHeight - edge)
                    delta = local.Y - (beatmapScroll.DrawHeight - edge);

                if (delta != 0)
                {
                    beatmapScroll.ScrollBy((float)(delta * Time.Elapsed / 60));
                    onRowDragged(draggedRow, pos);
                }
            }
        }

        #endregion

        #region Selection and keyboard

        private void selectRow(DrawableCollectionBeatmapRow row)
        {
            int idx = rows.IndexOf(row);
            if (idx >= 0)
                selectIndex(idx, scroll: false);
        }

        private void selectIndex(int index, bool scroll)
        {
            if (rows.Count == 0 || index < 0)
            {
                if (selectedIndex >= 0 && selectedIndex < rows.Count)
                    rows[selectedIndex].Selected.Value = false;

                selectedIndex = -1;
                return;
            }

            index = Math.Clamp(index, 0, rows.Count - 1);

            if (selectedIndex >= 0 && selectedIndex < rows.Count)
                rows[selectedIndex].Selected.Value = false;

            selectedIndex = index;
            rows[selectedIndex].Selected.Value = true;

            if (scroll)
                beatmapScroll?.ScrollIntoView(rows[selectedIndex]);
        }

        // Alpha is what applyFilter() hides rows with, whichever filter did it.
        private bool isVisible(DrawableCollectionBeatmapRow row) => row.Alpha > 0;

        /// <summary>
        /// The next visible row from <paramref name="start"/> in <paramref name="direction"/>, wrapping around; -1 if none.
        /// </summary>
        private int nextVisible(int start, int direction, bool includeStart = false)
        {
            if (rows.Count == 0)
                return -1;

            int index = start;

            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0 || !includeStart)
                    index = ((index + direction) % rows.Count + rows.Count) % rows.Count;

                if (index >= 0 && isVisible(rows[index]))
                    return index;
            }

            return -1;
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            // The map list's keys mean nothing while it's behind another tab.
            if (e.Key != Key.Escape && ActiveTab != OnlineCollectionDetailTab.Maps)
                return base.OnKeyDown(e);

            switch (e.Key)
            {
                case Key.Escape:
                    if (OpenFlyout != null)
                    {
                        CloseFlyout();
                        return true;
                    }

                    Back?.Invoke();
                    return true;

                case Key.Up:
                    if (e.AltPressed && MoveSelected(-1))
                        return true;

                    if (rows.Count > 0)
                    {
                        selectIndex(nextVisible(Math.Max(selectedIndex, 0), -1), scroll: true);
                        return true;
                    }

                    break;

                case Key.Down:
                    if (e.AltPressed && MoveSelected(1))
                        return true;

                    if (rows.Count > 0)
                    {
                        selectIndex(nextVisible(selectedIndex < 0 ? rows.Count - 1 : selectedIndex, 1), scroll: true);
                        return true;
                    }

                    break;

                case Key.Enter:
                case Key.KeypadEnter:
                    if (SelectedRow != null && isVisible(SelectedRow))
                    {
                        Navigate?.Invoke(SelectedRow.Beatmap);
                        return true;
                    }

                    break;
            }

            return base.OnKeyDown(e);
        }

        #endregion

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            activeRequest?.Cancel();
            dynamicRequest?.Cancel();
            dynamicRefreshCooldown?.Cancel();
            realmSubscription?.Dispose();
            DownloadQueue.Changed -= onDownloadQueueChanged;
            base.Dispose(isDisposing);
        }

        public partial class DrawableCollectionBeatmapRow : CompositeDrawable
        {
            private const float handle_width = 22;

            public readonly APIBeatmapCollectionBeatmap Beatmap;
            public readonly bool IsOwn;
            private readonly bool isRemoving;
            private readonly RulesetStore? rulesets;

            public readonly BindableBool Selected = new BindableBool();

            /// <summary>
            /// Whether this difficulty is installed locally. Updates live.
            /// </summary>
            public readonly BindableBool Installed = new BindableBool();

            /// <summary>
            /// Whether the drag handle is shown and usable.
            /// </summary>
            public readonly BindableBool ReorderEnabled = new BindableBool();

            public readonly BindableBool Dragging = new BindableBool();

            public bool IsLocal => Installed.Value;

            public Action<APIBeatmapCollectionBeatmap>? Navigate { get; init; }
            public Action<APIBeatmapCollectionBeatmap>? Remove { get; init; }
            public Action<DrawableCollectionBeatmapRow>? RequestSelect { get; init; }
            public Action<DrawableCollectionBeatmapRow>? DragStarted { get; init; }
            public Action<DrawableCollectionBeatmapRow, Vector2>? Dragged { get; init; }
            public Action<DrawableCollectionBeatmapRow>? DragEnded { get; init; }

            private Container border = null!;
            private Box hoverLayer = null!;
            private RoundedButton actionButton = null!;
            private Container body = null!;

            /// <summary>
            /// The grip used to drag the row (owner only).
            /// </summary>
            public Drawable DragHandle { get; private set; } = null!;

            [Resolved]
            private OverlayColourProvider colourProvider { get; set; } = null!;

            public DrawableCollectionBeatmapRow(APIBeatmapCollectionBeatmap beatmap, bool isLocal, bool isOwn, bool isRemoving, RulesetStore? rulesets)
            {
                Beatmap = beatmap;
                Installed.Value = isLocal;
                IsOwn = isOwn;
                this.isRemoving = isRemoving;
                this.rulesets = rulesets;

                RelativeSizeAxes = Axes.X;
                Height = row_height;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                var actions = new FillFlowContainer
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Padding = new MarginPadding { Right = 12 },
                    Children = new Drawable[]
                    {
                        actionButton = new RoundedButton
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Width = 92,
                            Height = 28,
                            Action = () => Navigate?.Invoke(Beatmap),
                        },
                    },
                };

                if (IsOwn && Remove != null)
                {
                    actions.Add(new IconButton
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Icon = FontAwesome.Solid.Times,
                        TooltipText = OnlineBeatmapCollectionStrings.Remove,
                        Action = () => Remove(Beatmap),
                        Enabled = { Value = !isRemoving },
                    });
                }

                Drawable rulesetDrawable;
                var rulesetInfo = rulesets?.GetRuleset(Beatmap.Ruleset);
                if (rulesetInfo != null)
                {
                    rulesetDrawable = rulesetInfo.CreateInstance().CreateIcon();
                    rulesetDrawable.Size = new Vector2(14);
                    rulesetDrawable.Anchor = Anchor.CentreLeft;
                    rulesetDrawable.Origin = Anchor.CentreLeft;
                    rulesetDrawable.Colour = colourProvider.Content1;
                }
                else
                {
                    rulesetDrawable = new SpriteIcon
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Size = new Vector2(12),
                        Icon = FontAwesome.Solid.Music,
                        Colour = colourProvider.Content2,
                    };
                }

                InternalChild = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 6,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = colourProvider.Background3,
                        },
                        DragHandle = new DragHandleArea
                        {
                            Width = handle_width,
                            RelativeSizeAxes = Axes.Y,
                            Alpha = 0,
                            Child = new SpriteIcon
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Size = new Vector2(11),
                                Icon = FontAwesome.Solid.GripVertical,
                                Colour = colourProvider.Content2,
                            },
                        },
                        body = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Children = new Drawable[]
                            {
                                new Container
                                {
                                    X = 6,
                                    Y = 6,
                                    Width = 76,
                                    Height = 44,
                                    CornerRadius = 5,
                                    Masking = true,
                                    Children = new Drawable[]
                                    {
                                        new OnlineCollectionCover(Beatmap.BeatmapSetId)
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                        },
                                        new Box
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Colour = ColourInfo.GradientHorizontal(Color4.Black.Opacity(0.15f), Color4.Black.Opacity(0.05f)),
                                        },
                                    },
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Padding = new MarginPadding { Left = 94, Right = IsOwn ? 156 : 118 },
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 4),
                                    Children = new Drawable[]
                                    {
                                        new TruncatingSpriteText
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Text = $@"{Beatmap.Artist} - {Beatmap.Title}",
                                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                            Colour = colourProvider.Content1,
                                        },
                                        new FillFlowContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Horizontal,
                                            Spacing = new Vector2(6, 0),
                                            Children = new Drawable[]
                                            {
                                                rulesetDrawable,
                                                new StarRatingDisplay(new StarDifficulty(Beatmap.Stars, 0), StarRatingDisplaySize.Small)
                                                {
                                                    Anchor = Anchor.CentreLeft,
                                                    Origin = Anchor.CentreLeft,
                                                },
                                                new TruncatingSpriteText
                                                {
                                                    Anchor = Anchor.CentreLeft,
                                                    Origin = Anchor.CentreLeft,
                                                    Text = Beatmap is APIDynamicCollectionBeatmap dynamicBeatmap
                                                        ? ScosuTextFormatting.Join(new LocalisableString[] { $@"[{Beatmap.Difficulty}]" }.Concat(OnlineDynamicCollectionView.FormatEvaluationMetrics(dynamicBeatmap)))
                                                        : $@"[{Beatmap.Difficulty}]",
                                                    Font = OsuFont.GetFont(size: 12),
                                                    Colour = colourProvider.Content2,
                                                    MaxWidth = Beatmap is APIDynamicCollectionBeatmap ? 340 : 260,
                                                },
                                            },
                                        },
                                    },
                                },
                                actions,
                            },
                        },
                        hoverLayer = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.White,
                            Alpha = 0,
                        },
                        border = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 6,
                            BorderThickness = 1.5f,
                            BorderColour = colourProvider.Highlight1,
                            Alpha = 0,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Alpha = 0,
                                AlwaysPresent = true,
                            },
                        },
                    },
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                Selected.BindValueChanged(_ => updateBorder(), true);
                Dragging.BindValueChanged(d =>
                {
                    updateBorder();
                    this.ScaleTo(d.NewValue ? 1.01f : 1, 150, Easing.OutQuint);
                    hoverLayer.FadeTo(d.NewValue ? 0.06f : 0, 150, Easing.OutQuint);
                }, true);

                Installed.BindValueChanged(i =>
                {
                    actionButton.Text = i.NewValue ? OnlineBeatmapCollectionStrings.Open : OnlineBeatmapCollectionStrings.Download;
                    actionButton.BackgroundColour = i.NewValue ? colourProvider.Colour3 : colourProvider.Background2;
                }, true);

                ReorderEnabled.BindValueChanged(r =>
                {
                    // The grip only takes room for the owner; it dims while ordering is unavailable (filtered, saving).
                    DragHandle.Alpha = IsOwn ? (r.NewValue ? 1 : 0.3f) : 0;
                    body.Padding = new MarginPadding { Left = IsOwn ? handle_width - 6 : 0 };
                }, true);
            }

            private void updateBorder() => border.FadeTo(Selected.Value || Dragging.Value ? 1 : 0, 150, Easing.OutQuint);

            protected override bool OnHover(HoverEvent e)
            {
                if (!Dragging.Value)
                    hoverLayer.FadeTo(0.05f, 150, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                if (!Dragging.Value)
                    hoverLayer.FadeOut(150, Easing.OutQuint);
            }

            protected override bool OnDragStart(DragStartEvent e)
            {
                if (!ReorderEnabled.Value || !DragHandle.ReceivePositionalInputAt(e.ScreenSpaceMouseDownPosition))
                    return false;

                DragStarted?.Invoke(this);
                return Dragging.Value;
            }

            protected override void OnDrag(DragEvent e) => Dragged?.Invoke(this, e.ScreenSpaceMousePosition);

            protected override void OnDragEnd(DragEndEvent e) => DragEnded?.Invoke(this);

            protected override bool OnClick(ClickEvent e)
            {
                RequestSelect?.Invoke(this);
                Navigate?.Invoke(Beatmap);
                return true;
            }

            /// <summary>
            /// Clicking the grip selects nothing and never opens the map.
            /// </summary>
            private partial class DragHandleArea : Container
            {
                protected override bool OnClick(ClickEvent e) => true;
            }
        }
    }
}
