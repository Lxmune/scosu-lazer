// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Development;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Framework.Threading;
using osu.Framework.Utils;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.Mods;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Screens.Select.SmartPicks
{
    public partial class SmartPicksOverlay : ShearedOverlayContainer, IKeyBindingHandler<GlobalAction>
    {
        /// <summary>
        /// How many picks one request asks for. More load when scrolling down.
        /// </summary>
        public const int PICKS_PER_REQUEST = GetSmartPicksRequest.MAX_LIMIT;

        /// <summary>
        /// The most picks one list holds: the server can't leave out more than this.
        /// </summary>
        public const int MAX_PICKS = GetSmartPicksRequest.MAX_EXCLUDED;

        /// <summary>
        /// How long the filters must stay unchanged (while clicking through their values) before the list is loaded again.
        /// </summary>
        public const double FILTER_REFRESH_DELAY = 250;

        /// <summary>
        /// "Download the missing ones" looks at this many picks from the top.
        /// </summary>
        private const int top_count = 10;

        /// <summary>
        /// How close to the end of the list scrolling loads more.
        /// </summary>
        private const float load_more_distance = 500;

        /// <summary>
        /// How many pages in a row may load without the "installed" filter letting any pick through before the player is asked.
        /// </summary>
        private const int max_empty_pages = 4;

        private static readonly Color4 ink_bg = Color4Extensions.FromHex(@"151222");
        private static readonly Color4 header_bg = Color4Extensions.FromHex(@"161420").Opacity(0.84f);
        private static readonly Color4 fade_colour = Color4Extensions.FromHex(@"c3bdd5");
        private static readonly Color4 label_colour = Color4Extensions.FromHex(@"e2d9fd");
        private static readonly Color4 goal_colour = Color4Extensions.FromHex(@"ffcb78");
        private static readonly Color4 filter_inactive_bg = Color4.White.Opacity(0.08f);
        private static readonly Color4 filter_hover_bg = Color4.White.Opacity(0.16f);

        private static readonly SmartPicksCategory[] all_categories =
        {
            SmartPicksCategory.ForYou,
            SmartPicksCategory.BestGains,
            SmartPicksCategory.AlmostFc,
            SmartPicksCategory.Unplayed,
        };

        public readonly Bindable<RulesetInfo?> Ruleset = new Bindable<RulesetInfo?>();
        public readonly Bindable<IReadOnlyList<Mod>> Mods = new Bindable<IReadOnlyList<Mod>>(Array.Empty<Mod>());

        private readonly BindableBool hasSelection = new BindableBool();
        public IBindable<bool> HasSelection => hasSelection;

        /// <summary>
        /// Called to play an installed pick.
        /// </summary>
        public Action<APISmartPick>? PickSelected { get; set; }

        /// <summary>
        /// Called to open a map's page.
        /// </summary>
        public Action<APISmartPick>? PageRequested { get; set; }

        private readonly Bindable<SmartPickMapState> selectedMap = new Bindable<SmartPickMapState>();

        /// <summary>
        /// Whether the selected pick's map is installed or on its way.
        /// </summary>
        public IBindable<SmartPickMapState> SelectedMap => selectedMap;

        public SmartPicksCategory CurrentCategory { get; private set; } = SmartPicksCategory.ForYou;

        private IReadOnlyList<APISmartPick> currentPicks = Array.Empty<APISmartPick>();
        public IReadOnlyList<APISmartPick> CurrentPicks => currentPicks;

        public APISmartPick? SelectedPick => selectedIndex >= 0 && selectedIndex < currentPicks.Count ? currentPicks[selectedIndex] : null;

        public int SelectedIndex => selectedIndex;

        public string StatusTitle => statusTitleText.Text.ToEnglish();

        public string StatusSubtitle => statusSubtitleText.Text.ToEnglish();

        public bool RetryAvailable => retryButton.Alpha > 0;

        /// <summary>
        /// Whether saved picks are shown instead of recommendations.
        /// </summary>
        public bool ShowingSaved => showingSaved;

        internal SmartPickFilterBar Filters => filters;

        internal SmartPickLibrary Library => library;

        /// <summary>
        /// Whether scrolling down can load more picks.
        /// </summary>
        public bool HasMore { get; private set; }

        private readonly BindableBool canRefresh = new BindableBool();

        /// <summary>
        /// Whether <see cref="Refresh"/> can load the list again now (picks are shown and nothing is loading).
        /// </summary>
        public IBindable<bool> CanRefresh => canRefresh;

        private int selectedIndex = -1;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        private UpdateableOnlineBeatmapSetCover ambientCover = null!;
        private Container rulesetIconContainer = null!;
        private OsuSpriteText rulesetAndModsText = null!;
        private readonly Dictionary<SmartPicksCategory, CategoryTabButton> categoryButtons = new Dictionary<SmartPicksCategory, CategoryTabButton>();

        private SmartPickLibrary library = null!;
        private SmartPickFilterBar filters = null!;
        private CategoryTabButton savedTab = null!;
        private CategoryTabButton saveButton = null!;
        private CategoryTabButton hideButton = null!;
        private CategoryTabButton restoreButton = null!;
        private bool showingSaved;

        /// <summary>
        /// Every pick loaded for the current list, in the server's order.
        /// </summary>
        private List<APISmartPick>? recommendations;

        /// <summary>
        /// Whether the server filters and sorts. Older ones don't: then the loaded picks are filtered and sorted here.
        /// </summary>
        private bool serverFilters = true;

        private bool loadingMore;
        private int emptyPages;
        private OsuScrollContainer detailScroll = null!;

        [Resolved(CanBeNull = true)]
        private SmartPicksSession? gameSession { get; set; }

        /// <summary>
        /// The game's, so downloads and the list outlive this screen. One of its own where there is none (tests).
        /// </summary>
        private SmartPicksSession session = null!;

        internal SmartPicksSession Session => session;

        private GridContainer contentGrid = null!;
        private SmartPickDetailCard detailCard = null!;
        private OsuSpriteText picksCountLabel = null!;
        private readonly List<SmartPickRow> rows = new List<SmartPickRow>();
        private readonly List<GoalLine> goalLines = new List<GoalLine>();
        private FillFlowContainer rowsFlow = null!;
        private OsuScrollContainer rowsScroll = null!;
        private MoreLine moreLine = null!;
        private SmartPickTableHeader tableHeader = null!;

        private Container goalStrip = null!;
        private OsuSpriteText goalText = null!;
        private CategoryTabButton downloadTopButton = null!;
        private GetSmartPickGoalsRequest? goalsRequest;
        private APISmartPickGoals? goals;

        internal IReadOnlyList<SmartPickRow> Rows => rows;

        internal LocalisableString GoalText => goalText.Text;

        private Container statusContainer = null!;
        private LoadingSpinner loadingSpinner = null!;
        private SpriteIcon statusIcon = null!;
        private OsuSpriteText statusTitleText = null!;
        private OsuSpriteText statusSubtitleText = null!;
        private RetryButton retryButton = null!;

        private GetSmartPicksRequest? currentRequest;
        private int requestGeneration;
        private RequestKey? lastCompletedKey;
        private RequestKey? inFlightKey;

        private Func<DateTimeOffset> clock = () => DateTimeOffset.UtcNow;
        private readonly ScopedCooldownTracker<string> cooldownTracker;

        private ModSettingChangeTracker? modSettingChangeTracker;
        private ScheduledDelegate? pendingSettingsRefresh;
        private ScheduledDelegate? pendingFilterRefresh;

        /// <summary>
        /// How long mod settings must stay unchanged (e.g. while dragging a speed slider) before picks are refetched.
        /// </summary>
        public const double SETTINGS_REFRESH_DELAY = 300;

        public SmartPicksOverlay()
            : base(OverlayColourScheme.Purple)
        {
            cooldownTracker = new ScopedCooldownTracker<string>(() => clock());
        }

        internal Func<DateTimeOffset> TimeProvider
        {
            get => clock;
            set => clock = value ?? (() => DateTimeOffset.UtcNow);
        }

        [BackgroundDependencyLoader]
        private void load(TextureStore textures, Storage storage)
        {
            library = new SmartPickLibrary(storage);

            if (gameSession != null)
                session = gameSession;
            else
                MainAreaContent.Add(session = new SmartPicksSession());

            Header.Hide();
            Header.BypassAutoSizeAxes = Axes.Both;

            MainAreaContent.Padding = new MarginPadding { Bottom = ScreenFooter.HEIGHT };

            MainAreaContent.Add(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ink_bg,
                    },
                    new BufferedContainer(cachedFrameBuffer: true)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0.23f,
                        BlurSigma = new Vector2(18),
                        Child = ambientCover = new UpdateableOnlineBeatmapSetCover(BeatmapSetCoverType.Cover, timeBeforeLoad: 0, timeBeforeUnload: 60_000)
                        {
                            RelativeSizeAxes = Axes.Both,
                        }
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ink_bg.Opacity(0.45f),
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 58),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.Distributed),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                createHeaderBar(textures)
                            },
                            new Drawable[]
                            {
                                createFilterBar()
                            },
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Horizontal = 28, Bottom = 10 },
                                    Children = new Drawable[]
                                    {
                                        contentGrid = new GridContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Alpha = 0,
                                            ColumnDimensions = new[]
                                            {
                                                new Dimension(GridSizeMode.Relative, 0.66f),
                                                new Dimension(GridSizeMode.Absolute, 14),
                                                new Dimension(),
                                            },
                                            Content = new[]
                                            {
                                                new[] { createTable(), Empty(), createDetail() },
                                            },
                                        },
                                        statusContainer = createStatusContainer(),
                                    }
                                }
                            }
                        }
                    }
                }
            });
        }

        private Drawable createHeaderBar(TextureStore textures) => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = header_bg,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = 34 },
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(12, 0),
                            Children = new Drawable[]
                            {
                                new Sprite
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(36),
                                    Texture = textures.Get(@"Menu/scosu-logo"),
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = ScosuSmartPicksStrings.SongSelect,
                                    Font = OsuFont.GetFont(size: 20, weight: FontWeight.Bold, italics: true),
                                    Colour = Color4.White,
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = @"/",
                                    Font = OsuFont.GetFont(size: 17, weight: FontWeight.Regular),
                                    Colour = fade_colour,
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = ScosuSmartPicksStrings.SmartPicks,
                                    Font = OsuFont.GetFont(size: 17, weight: FontWeight.Bold),
                                    Colour = fade_colour,
                                },
                            }
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(10, 0),
                            Children = new Drawable[]
                            {
                                rulesetIconContainer = new Container
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(18),
                                    Colour = fade_colour,
                                },
                                rulesetAndModsText = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 16, weight: FontWeight.Medium),
                                    Colour = fade_colour,
                                },
                                new IconButton
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Margin = new MarginPadding { Left = 8 },
                                    Icon = FontAwesome.Solid.Times,
                                    Action = Hide,
                                }
                            }
                        }
                    }
                }
            }
        };

        private Drawable createTable() => new GridContainer
        {
            RelativeSizeAxes = Axes.Both,
            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize), new Dimension(GridSizeMode.AutoSize), new Dimension() },
            Content = new[]
            {
                new Drawable[]
                {
                    goalStrip = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 34,
                        Padding = new MarginPadding { Left = 16, Right = 12 },
                        Child = new GridContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                            Content = new[]
                            {
                                new Drawable[]
                                {
                                    goalText = new TruncatingSpriteText
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        RelativeSizeAxes = Axes.X,
                                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.Bold),
                                        Colour = label_colour,
                                    },
                                    downloadTopButton = new CategoryTabButton(ScosuSmartPicksStrings.Download, 28, 13)
                                    {
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Alpha = 0,
                                    },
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
                        Padding = new MarginPadding { Left = 6, Right = 12 },
                        Child = tableHeader = new SmartPickTableHeader
                        {
                            SortRequested = sort => filters.Set(c => c.Sort = sort),
                        },
                    },
                },
                new Drawable[]
                {
                    rowsScroll = new OsuScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding { Left = 6, Right = 12, Top = 4, Bottom = 8 },
                            Children = new Drawable[]
                            {
                                rowsFlow = new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 4),
                                },
                                moreLine = new MoreLine { Action = () => loadMore(asked: true) },
                            },
                        },
                    },
                },
            },
        };

        private Drawable createDetail() => new GridContainer
        {
            RelativeSizeAxes = Axes.Both,
            RowDimensions = new[] { new Dimension(GridSizeMode.Absolute, 34), new Dimension() },
            Content = new[]
            {
                new Drawable[]
                {
                    picksCountLabel = new TruncatingSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        RelativeSizeAxes = Axes.X,
                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                        Colour = label_colour,
                        Spacing = new Vector2(1, 0),
                    },
                },
                new Drawable[]
                {
                    detailScroll = new OsuScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding { Right = 8, Bottom = 12 },
                            Child = detailCard = new SmartPickDetailCard
                            {
                                PageRequested = () =>
                                {
                                    if (SelectedPick is APISmartPick pick)
                                        PageRequested?.Invoke(pick);
                                },
                            },
                        },
                    },
                },
            },
        };

        private Drawable createFilterBar()
        {
            var tabs = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
            };

            foreach (var category in all_categories)
            {
                var button = new CategoryTabButton(category.ToDisplayLabel())
                {
                    Action = () => SelectCategory(category),
                };
                categoryButtons[category] = button;
                tabs.Add(button);
            }

            tabs.Add(savedTab = new CategoryTabButton(ScosuSmartPicksStrings.Saved) { Action = ShowSaved });
            return new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Padding = new MarginPadding { Horizontal = 34, Top = 10, Bottom = 4 },
                Spacing = new Vector2(0, 8),
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 36,
                        Children = new Drawable[]
                        {
                            tabs,
                            new FillFlowContainer
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(8, 0),
                                Children = new Drawable[]
                                {
                                    restoreButton = new CategoryTabButton(ScosuSmartPicksStrings.RestoreHidden) { Action = RestoreHidden, Alpha = 0 },
                                    hideButton = new CategoryTabButton(ScosuSmartPicksStrings.HideMap) { Action = HideSelected, Alpha = 0 },
                                    saveButton = new CategoryTabButton(ScosuSmartPicksStrings.SaveMap) { Action = ToggleSavedSelected, Alpha = 0 },
                                },
                            },
                        },
                    },
                    filters = new SmartPickFilterBar { Changed = onFiltersChanged },
                },
            };
        }

        private Container createStatusContainer() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Child = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
                Children = new Drawable[]
                {
                    loadingSpinner = new LoadingSpinner
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Size = new Vector2(42),
                    },
                    statusIcon = new SpriteIcon
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Size = new Vector2(36),
                        Colour = fade_colour,
                        Alpha = 0,
                    },
                    statusTitleText = new OsuSpriteText
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Font = OsuFont.GetFont(size: 20, weight: FontWeight.Bold),
                        Colour = Color4.White,
                    },
                    statusSubtitleText = new OsuSpriteText
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Font = OsuFont.GetFont(size: 15, weight: FontWeight.Regular),
                        Colour = fade_colour,
                    },
                    retryButton = new RetryButton
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Margin = new MarginPadding { Top = 6 },
                        Action = Retry,
                        Alpha = 0,
                    }
                }
            }
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState.BindTo(api.State);
            // The API changes its state from its own thread (as when the game starts): the list can only change
            // on the update thread, so a change from elsewhere is handled there, once per frame.
            apiState.BindValueChanged(_ =>
            {
                if (ThreadSafety.IsUpdateThread)
                    onApiStateChanged();
                else
                    Scheduler.AddOnce(onApiStateChanged);
            });

            Ruleset.BindValueChanged(_ =>
            {
                updateHeaderContext();

                if (State.Value == Visibility.Visible)
                    fetchIfNeeded(force: false);
            }, true);

            Mods.BindValueChanged(m =>
            {
                // A mod's settings (Double Time's speed, Difficulty Adjust's values, ...) change the estimates as much
                // as the mods themselves, but don't replace the selection: follow them as well.
                modSettingChangeTracker?.Dispose();
                modSettingChangeTracker = new ModSettingChangeTracker(m.NewValue);
                modSettingChangeTracker.SettingChanged += _ => onModSettingChanged();

                updateHeaderContext();

                if (State.Value == Visibility.Visible)
                    fetchIfNeeded(force: false);
            }, true);

            session.Changed += onMapStatesChanged;
            session.InstalledChanged += onInstalledChanged;

            // Song select makes a new overlay each time it opens: continue with the list the last one showed.
            if (session.LastList is Snapshot last)
            {
                CurrentCategory = last.Category;
                showingSaved = last.ShowingSaved;
                filters.Restore(last.Criteria);
            }

            updateCategoryButtons();
        }

        /// <summary>
        /// The server filters, so other filters are another list. Only what this computer alone knows applies right away.
        /// </summary>
        private void onFiltersChanged()
        {
            tableHeader.Sort = SmartPickFilterCriteria.EffectiveSort(filters.Criteria.Sort, CurrentCategory);
            pendingFilterRefresh?.Cancel();

            if (State.Value != Visibility.Visible)
                return;

            if (showingSaved || !serverFilters || createKey() is not RequestKey key || (key == lastCompletedKey && inFlightKey == null))
            {
                applyFilters();
                return;
            }

            pendingFilterRefresh = Scheduler.AddDelayed(() =>
            {
                if (State.Value == Visibility.Visible)
                    fetchIfNeeded(force: false);
            }, FILTER_REFRESH_DELAY);
        }

        private void onModSettingChanged()
        {
            updateHeaderContext();

            pendingSettingsRefresh?.Cancel();
            pendingSettingsRefresh = Scheduler.AddDelayed(() =>
            {
                if (State.Value == Visibility.Visible)
                    fetchIfNeeded(force: false);
            }, SETTINGS_REFRESH_DELAY);
        }

        public override VisibilityContainer CreateFooterContent() => new SmartPicksFooterContent(this);

        protected override void PopIn()
        {
            base.PopIn();
            updateHeaderContext();
            fetchIfNeeded(force: false);
            session.Report(ReportSmartPicksUseRequest.OPEN);
        }

        protected override void PopOut()
        {
            // Also called once while loading, before there is a list.
            if (IsLoaded)
                rememberList();

            cancelActiveRequest();
            base.PopOut();
        }

        protected override bool OnClick(ClickEvent e) => true;

        public void SelectCategory(SmartPicksCategory category)
        {
            if (!showingSaved && CurrentCategory == category)
                return;

            showingSaved = false;
            CurrentCategory = category;
            pendingFilterRefresh?.Cancel();
            updateCategoryButtons();

            if (State.Value == Visibility.Visible)
                fetchIfNeeded(force: false);
        }

        public void SelectIndex(int index)
        {
            if (currentPicks.Count == 0)
            {
                selectedIndex = -1;
                hasSelection.Value = false;
                detailCard.SetPick(null);
                ambientCover.OnlineInfo = null;
                return;
            }

            int clamped = ((index % currentPicks.Count) + currentPicks.Count) % currentPicks.Count;
            selectedIndex = clamped;
            hasSelection.Value = true;

            var pick = currentPicks[selectedIndex];
            detailScroll.ScrollToStart(false);
            detailCard.SetPick(pick);
            updateActions();
            ambientCover.OnlineInfo = SmartPicksFormatting.CreateCoverInfo(pick.BeatmapSetId);

            for (int i = 0; i < rows.Count; i++)
                rows[i].Selected = i == selectedIndex;

            // With more picks than fit, keep the selected one in view (browsing with the arrow keys).
            if (selectedIndex < rows.Count)
                rowsScroll.ScrollIntoView(rows[selectedIndex]);
        }

        public void SelectNext()
        {
            if (currentPicks.Count == 0)
                return;

            // The end isn't one while more is loading: going down must not jump back to the top.
            if (selectedIndex == currentPicks.Count - 1 && !showingSaved && HasMore)
            {
                loadMore();
                return;
            }

            SelectIndex(selectedIndex + 1);
        }

        public void SelectPrevious()
        {
            if (currentPicks.Count == 0)
                return;

            SelectIndex(selectedIndex - 1);
        }

        public void SelectRandom()
        {
            if (currentPicks.Count <= 1)
                return;

            int offset = RNG.Next(1, currentPicks.Count);
            SelectIndex(selectedIndex + offset);
        }

        /// <summary>
        /// Plays the selected pick, or downloads it first. The list stays open while it does.
        /// </summary>
        public void ConfirmSelected()
        {
            if (SelectedPick is not APISmartPick pick)
                return;

            var state = session.GetState(pick);

            if (state.IsInstalled)
            {
                session.Choose(pick);
                PickSelected?.Invoke(pick);
            }
            else if (state.CanDownload)
                session.Download(pick);
            else if (state.Download == SmartPickDownloadState.Unavailable)
                PageRequested?.Invoke(pick);
        }

        /// <summary>
        /// The picks at the top of the list that still have to be downloaded.
        /// </summary>
        private APISmartPick[] missingTop() => currentPicks.Take(top_count).Where(p => session.GetState(p).CanDownload).ToArray();

        /// <summary>
        /// Downloads every missing map among the first picks.
        /// </summary>
        public void DownloadTop() => session.Download(missingTop());

        public void Retry()
        {
            if (State.Value == Visibility.Visible)
                fetchIfNeeded(force: true);
        }

        /// <summary>
        /// Loads the list again, with what the latest plays changed.
        /// </summary>
        public void Refresh()
        {
            if (State.Value == Visibility.Visible && canRefresh.Value)
                fetchIfNeeded(force: true);
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (State.Value != Visibility.Visible)
                return base.OnKeyDown(e);

            switch (e.Key)
            {
                case Key.Down:
                    SelectNext();
                    return true;

                case Key.Up:
                    SelectPrevious();
                    return true;

                case Key.Enter:
                case Key.KeypadEnter:
                    if (!e.Repeat)
                        ConfirmSelected();
                    return true;

                case Key.Escape:
                    if (!e.Repeat)
                        Hide();
                    return true;

                case Key.F5:
                    if (!e.Repeat)
                        Refresh();
                    return true;
            }

            return base.OnKeyDown(e);
        }

        public override bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (State.Value != Visibility.Visible)
                return false;

            switch (e.Action)
            {
                case GlobalAction.Select:
                    if (!e.Repeat)
                        ConfirmSelected();
                    return true;

                case GlobalAction.Back:
                    if (!e.Repeat)
                        Hide();
                    return true;
            }

            return base.OnPressed(e);
        }

        private void updateHeaderContext()
        {
            rulesetIconContainer.Clear();

            string rulesetName = Ruleset.Value?.Name ?? @"osu!";
            if (Ruleset.Value != null)
            {
                try
                {
                    var icon = Ruleset.Value.CreateInstance().CreateIcon();
                    icon.RelativeSizeAxes = Axes.Both;
                    rulesetIconContainer.Add(icon);
                }
                catch
                {
                    // Non-instantiable ruleset info in minimal test setups.
                }
            }

            LocalisableString modsSummary = SmartPicksFormatting.FormatModsSummaryText(Mods.Value);
            rulesetAndModsText.Text = LocalisableString.Interpolate($@"{rulesetName}  ·  {modsSummary}");
        }

        private void updateCategoryButtons()
        {
            foreach (var (category, button) in categoryButtons)
                button.Active = !showingSaved && category == CurrentCategory;

            savedTab.Active = showingSaved;
            filters.Category = CurrentCategory;
            tableHeader.Sort = SmartPickFilterCriteria.EffectiveSort(filters.Criteria.Sort, CurrentCategory);
        }

        private void onApiStateChanged()
        {
            cooldownTracker.Clear();

            if (api.State.Value != APIState.Online)
                lastCompletedKey = null;

            if (State.Value == Visibility.Visible)
                fetchIfNeeded(force: false);
        }

        private void fetchIfNeeded(bool force)
        {
            if (!api.Endpoints.RanksByStableScore)
            {
                cancelActiveRequest();
                clearPicks();
                showStatus(FontAwesome.Solid.InfoCircle, ScosuSmartPicksStrings.ScosuOnly, ScosuSmartPicksStrings.SwitchServer, showRetry: false);
                return;
            }

            if (!api.IsLoggedIn)
            {
                cancelActiveRequest();
                clearPicks();
                showStatus(FontAwesome.Solid.UserLock, ScosuSmartPicksStrings.LoginRequired, ScosuSmartPicksStrings.SignIn, showRetry: false);
                return;
            }

            if (createKey() is not RequestKey key)
            {
                cancelActiveRequest();
                clearPicks();
                showStatus(FontAwesome.Solid.Gamepad, ScosuSmartPicksStrings.UnsupportedRuleset, ScosuSmartPicksStrings.SupportedRulesets, showRetry: false);
                return;
            }

            library.SetScope(key.UserId, key.Ruleset, key.Mods);

            if (showingSaved)
            {
                session.Track(library.Saved);
                applyFilters();
                return;
            }

            if (!force && inFlightKey == key)
                return;

            if (!force && lastCompletedKey == key)
            {
                // Back to the list on screen, from one that was still loading.
                cancelActiveRequest();
                applyFilters();
                return;
            }

            if (!force && restoreList(key))
                return;

            string cooldownKey = key.ToString();

            if (!force && (api.State.Value == APIState.Failing || cooldownTracker.IsInCooldown(cooldownKey, out _)))
            {
                cancelActiveRequest();
                clearPicks();
                showStatus(FontAwesome.Solid.ExclamationTriangle, ScosuSmartPicksStrings.LoadFailed, ScosuSmartPicksStrings.CheckConnection, showRetry: true);
                return;
            }

            cancelActiveRequest();

            inFlightKey = key;
            clearPicks();
            showLoading();

            fetchGoals(key);
            fetchPage(key, cooldownKey, Array.Empty<int>(), response =>
            {
                inFlightKey = null;

                if (serverFilters != (response.HasMore != null))
                {
                    // The filters are no longer part of the request, or are again.
                    serverFilters = response.HasMore != null;
                    key = createKey() ?? key;
                }

                lastCompletedKey = key;

                if (response.Picks.Count == 0)
                {
                    clearPicks();
                    lastCompletedKey = key;

                    if (serverFilters && filters.Criteria.HasFilters)
                        showStatus(FontAwesome.Solid.Search, ScosuSmartPicksStrings.NoMapsMatch, ScosuSmartPicksStrings.WidenFilters, showRetry: false);
                    else
                        showStatus(FontAwesome.Solid.Search, ScosuSmartPicksStrings.FilterEmpty, ScosuSmartPicksStrings.TryOtherMods, showRetry: false);
                    return;
                }

                session.ForgetPlayed();
                recommendations = new List<APISmartPick>();
                emptyPages = 0;
                addPage(response);
                rowsScroll.ScrollToStart(false);
            }, (request, e) =>
            {
                inFlightKey = null;
                clearPicks();

                // The server refuses selections it can't pick for (unranked or incompatible mods) with a reason.
                // Retrying can't help, so say why instead of blaming the connection.
                if (e is APIException { StatusCode: HttpStatusCode.BadRequest } && !string.IsNullOrWhiteSpace(e.Message))
                {
                    lastCompletedKey = key;
                    showStatus(FontAwesome.Solid.Ban, ScosuSmartPicksStrings.NoSmartPicksForTheseMods, e.Message, showRetry: false);
                    return;
                }

                showStatus(FontAwesome.Solid.ExclamationTriangle, ScosuSmartPicksStrings.LoadFailed, ScosuSmartPicksStrings.CheckConnection, showRetry: true);
            });
        }

        /// <summary>
        /// What the list on screen depends on, or <c>null</c> for a ruleset without Smart picks.
        /// </summary>
        private RequestKey? createKey()
        {
            string? ruleset = SmartPicksFormatting.GetBaseRulesetShortName(Ruleset.Value);

            if (ruleset == null)
                return null;

            // Settings that differ from their defaults are sent too, so a custom speed or Difficulty Adjust is estimated
            // as set (and a different setting is a different request).
            string mods = new GetSmartPicksRequest(ruleset, CurrentCategory, SmartPicksFormatting.ExtractApiMods(Mods.Value)).ModsQueryParameter ?? string.Empty;
            string options = serverFilters
                ? string.Join('&', filters.Criteria.CreateServerOptions(CurrentCategory).Select(o => $@"{o.Key}={o.Value}"))
                : string.Empty;

            return new RequestKey(api.SessionIdentifier, api.LocalUser.Value.Id, ruleset, CurrentCategory, mods, options);
        }

        private void fetchPage(RequestKey key, string cooldownKey, int[] exclude, Action<APISmartPicksResponse> onSuccess, Action<GetSmartPicksRequest, Exception> onFailure)
        {
            var request = new GetSmartPicksRequest(key.Ruleset, key.Category, SmartPicksFormatting.ExtractApiMods(Mods.Value))
            {
                Limit = PICKS_PER_REQUEST,
                Exclude = exclude,
                // Always sent: this is how an updated server is noticed.
                Options = filters.Criteria.CreateServerOptions(key.Category),
            };

            int generation = ++requestGeneration;
            currentRequest = request;

            request.Success += response => Schedule(() =>
            {
                cooldownTracker.RecordSuccess(cooldownKey);

                if (generation != requestGeneration)
                    return;

                currentRequest = null;
                onSuccess(response ?? new APISmartPicksResponse());
            });

            request.Failure += e => Schedule(() =>
            {
                if (e is not OperationCanceledException && APIRequestBackoff.IsRateLimitOrUpstreamFailure(request.ResponseStatusCode, e))
                {
                    var statusCode = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, e);
                    cooldownTracker.RecordFailure(cooldownKey, statusCode, request.RetryAfter);
                }

                if (generation != requestGeneration)
                    return;

                currentRequest = null;
                onFailure(request, e);
            });

            api.Queue(request);
        }

        private void addPage(APISmartPicksResponse response)
        {
            var known = recommendations!.Select(p => p.BeatmapId).ToHashSet();
            var added = response.Picks.Where(p => known.Add(p.BeatmapId)).ToArray();

            recommendations!.AddRange(added);
            library.Update(added);
            session.Track(added);

            // A page of nothing new would come again and again.
            HasMore = added.Length > 0 && recommendations.Count < MAX_PICKS && (response.HasMore ?? response.Picks.Count >= PICKS_PER_REQUEST);

            int before = currentPicks.Count;
            applyFilters();
            emptyPages = currentPicks.Count > before ? 0 : emptyPages + 1;

            // Enough pages without a match, or no more of them: say so.
            if (currentPicks.Count == 0)
                applyFilters();
        }

        /// <summary>
        /// Loads the next picks and adds them below the ones there are.
        /// </summary>
        private void loadMore(bool asked = false)
        {
            if (loadingMore || !HasMore || showingSaved || recommendations == null || lastCompletedKey is not RequestKey key || inFlightKey != null)
                return;

            if (asked)
                emptyPages = 0;

            loadingMore = true;
            updateMoreLine();

            fetchPage(key, key.ToString(), recommendations.Select(p => p.BeatmapId).ToArray(), response =>
            {
                loadingMore = false;
                addPage(response);
            }, (_, _) =>
            {
                loadingMore = false;
                moreLine.ShowRetry();
            });
        }

        protected override void Update()
        {
            base.Update();

            if (State.Value == Visibility.Visible && moreLine.LoadsWhenSeen && emptyPages < max_empty_pages
                && rowsScroll.ScrollableExtent - rowsScroll.Current < load_more_distance)
                loadMore();
        }

        private void updateMoreLine()
        {
            if (showingSaved || recommendations == null)
                moreLine.ShowNothing();
            else if (loadingMore)
                moreLine.ShowLoading();
            else if (HasMore)
                moreLine.ShowMore();
            else
                moreLine.ShowEnd();
        }

        private void cancelActiveRequest()
        {
            requestGeneration++;
            currentRequest?.Cancel();
            currentRequest = null;
            inFlightKey = null;

            if (loadingMore)
            {
                loadingMore = false;
                updateMoreLine();
            }
        }

        private void rememberList()
        {
            session.LastList = new Snapshot(CurrentCategory, showingSaved, filters.Criteria.Clone(), lastCompletedKey, recommendations?.ToArray(), HasMore, serverFilters,
                goals, SelectedPick?.BeatmapId, rowsScroll.Current);
        }

        /// <summary>
        /// Shows the list Smart picks was closed with, if it is the one asked for.
        /// </summary>
        private bool restoreList(RequestKey key)
        {
            if (session.LastList is not Snapshot last || last.Picks == null || last.Key is not RequestKey lastKey)
                return false;

            // The server may filter, which only its first answer tells.
            if (lastKey != (last.ServerFilters ? key : key with { Options = string.Empty }))
                return false;

            cancelActiveRequest();
            clearPicks();

            serverFilters = last.ServerFilters;
            lastCompletedKey = lastKey;
            recommendations = last.Picks.ToList();
            HasMore = last.HasMore;
            goals = last.Goals;
            session.Track(recommendations);
            applyFilters();

            int selected = rows.FindIndex(row => row.Pick.BeatmapId == last.SelectedId);

            if (selected >= 0)
                SelectIndex(selected);

            // Once the rows have their heights.
            ScheduleAfterChildren(() => rowsScroll.ScrollTo(last.Scroll, false));
            return true;
        }

        private void fetchGoals(RequestKey key)
        {
            goalsRequest?.Cancel();
            goalsRequest = null;
            goals = null;

            if (key.Category != SmartPicksCategory.BestGains)
                return;

            var request = goalsRequest = new GetSmartPickGoalsRequest(key.Ruleset, key.Mods);

            // Without them (an older server) the list just doesn't show any.
            request.Success += response => Schedule(() =>
            {
                if (request != goalsRequest)
                    return;

                goals = response;
                updateGoals();
            });

            api.Queue(request);
        }

        /// <summary>
        /// Shows the next rank, and marks where in the list the likely gains add up to each.
        /// </summary>
        private void updateGoals()
        {
            foreach (var line in goalLines)
                line.Expire();
            goalLines.Clear();

            bool shown = !showingSaved && CurrentCategory == SmartPicksCategory.BestGains && goals != null;
            var next = shown ? goals!.Goals.FirstOrDefault() : null;

            if (next == null)
            {
                goalText.Text = string.Empty;
                updateStrip();
                return;
            }

            LocalisableString text = ScosuSmartPicksStrings.GoalNext(SmartPicksFormatting.FormatGain(next.Needed).TrimStart('+'), next.Username ?? @"?", next.Rank);
            goalText.Text = goals!.Rank is int rank ? ScosuSmartPicksStrings.GoalWithRank(rank, text) : text;

            updateStrip();

            var left = new Queue<APISmartPickGoal>(goals.Goals.OrderBy(g => g.Needed));
            long total = 0;

            for (int i = 0; i < rows.Count && left.Count > 0; i++)
            {
                total += SmartPicksFormatting.GetLikelyGain(rows[i].Pick);
                APISmartPickGoal? reached = null;

                while (left.Count > 0 && left.Peek().Needed <= total)
                    reached = left.Dequeue();

                if (reached == null)
                    continue;

                var line = new GoalLine(ScosuSmartPicksStrings.GoalReached(reached.Username ?? @"?", reached.Rank));
                goalLines.Add(line);
                rowsFlow.Insert((int)rowsFlow.GetLayoutPosition(rows[i]) + 1, line);
            }
        }

        /// <summary>
        /// The line above the table takes no room without anything on it.
        /// </summary>
        private void updateStrip()
        {
            bool shown = !LocalisableString.IsNullOrEmpty(goalText.Text) || downloadTopButton.Alpha > 0;
            goalStrip.Height = shown ? 34 : 0;
            goalStrip.Alpha = shown ? 1 : 0;
        }

        private void onInstalledChanged()
        {
            if (State.Value == Visibility.Visible && filters.Criteria.InstalledOnly)
                applyFilters();
        }

        private void onMapStatesChanged()
        {
            foreach (var row in rows)
                row.MapState = session.GetState(row.Pick);

            updateMapActions();
        }

        private void updateMapActions()
        {
            selectedMap.Value = SelectedPick is APISmartPick pick ? session.GetState(pick) : default;

            int waiting = session.WaitingCount;
            int missing = missingTop().Length;

            downloadTopButton.Alpha = waiting > 0 || missing > 0 ? 1 : 0;

            if (waiting > 0)
            {
                downloadTopButton.Title = ScosuSmartPicksStrings.CancelWaiting(waiting);
                downloadTopButton.Action = session.CancelWaiting;
            }
            else
            {
                downloadTopButton.Title = ScosuSmartPicksStrings.DownloadTop(missing, Math.Min(top_count, currentPicks.Count));
                downloadTopButton.Action = DownloadTop;
            }

            updateStrip();
        }

        private void clearPicks()
        {
            recommendations = null;
            lastCompletedKey = null;
            HasMore = false;
            resetRows();
            updateActions();
        }

        private void resetRows()
        {
            currentPicks = Array.Empty<APISmartPick>();
            selectedIndex = -1;
            hasSelection.Value = false;
            canRefresh.Value = false;
            rows.Clear();
            goalLines.Clear();
            rowsFlow.Clear();
            updateMoreLine();
            detailCard.SetPick(null);
            ambientCover.OnlineInfo = null;
            contentGrid.FadeOut(120, Easing.OutQuint);
        }

        /// <summary>
        /// Shows the picks saved for the current account, ruleset and mods instead of recommendations.
        /// </summary>
        public void ShowSaved()
        {
            if (showingSaved)
                return;

            cancelActiveRequest();
            showingSaved = true;
            pendingFilterRefresh?.Cancel();
            updateCategoryButtons();
            fetchIfNeeded(force: false);
        }

        /// <summary>
        /// Saves the selected pick, or removes it from the saved picks.
        /// </summary>
        public void ToggleSavedSelected()
        {
            if (SelectedPick == null)
                return;

            library.ToggleSaved(SelectedPick);
            if (showingSaved)
                applyFilters();
            else
                updateActions();
        }

        /// <summary>
        /// Leaves the selected pick out of recommendations until hidden picks are restored.
        /// </summary>
        public void HideSelected()
        {
            if (SelectedPick == null || showingSaved)
                return;

            library.Hide(SelectedPick.BeatmapId);
            applyFilters();
        }

        public void RestoreHidden()
        {
            library.ClearHidden();
            applyFilters();
        }

        private void updateActions()
        {
            bool available = api.IsLoggedIn && api.Endpoints.RanksByStableScore && (recommendations != null || showingSaved);
            int hidden = available ? library.HiddenCount : 0;
            restoreButton.Alpha = !showingSaved && hidden > 0 ? 1 : 0;
            restoreButton.Title = ScosuSmartPicksStrings.RestoreCount(hidden);
            hideButton.Alpha = !showingSaved && SelectedPick != null ? 1 : 0;
            saveButton.Alpha = SelectedPick != null ? 1 : 0;
            saveButton.Active = SelectedPick != null && library.IsSaved(SelectedPick.BeatmapId);
            saveButton.Title = saveButton.Active ? ScosuSmartPicksStrings.Unsave : ScosuSmartPicksStrings.SaveMap;
            savedTab.Title = available ? ScosuSmartPicksStrings.SavedCount(library.Saved.Count) : ScosuSmartPicksStrings.Saved;
            updateMapActions();
        }

        private void applyFilters()
        {
            if ((!showingSaved && recommendations == null) || !api.IsLoggedIn || !api.Endpoints.RanksByStableScore)
                return;

            var source = showingSaved ? library.Saved : recommendations!.Where(p => !library.IsHidden(p.BeatmapId)).ToArray();

            // The server has filtered and sorted already.
            var criteria = showingSaved || !serverFilters ? filters.Criteria : new SmartPickFilterCriteria { InstalledOnly = filters.Criteria.InstalledOnly };
            var picks = criteria.Apply(source, id => source.Any(p => p.BeatmapId == id && session.GetState(p).IsInstalled));
            int previousId = SelectedPick?.BeatmapId ?? -1;
            int previousIndex = selectedIndex;
            if (picks.Count == 0)
            {
                resetRows();
                canRefresh.Value = !showingSaved;
                updateActions();

                // The next pages may still have some.
                if (!showingSaved && source.Count > 0 && HasMore && emptyPages < max_empty_pages)
                {
                    showLoading();
                    return;
                }

                if (showingSaved && source.Count == 0)
                    showStatus(FontAwesome.Solid.Star, ScosuSmartPicksStrings.NoSavedPicks, ScosuSmartPicksStrings.SaveHint, false);
                else if (source.Count == 0)
                    showStatus(FontAwesome.Solid.Search, ScosuSmartPicksStrings.AllHidden, ScosuSmartPicksStrings.RestoreHiddenHint, false);
                else
                    showStatus(FontAwesome.Solid.Search, ScosuSmartPicksStrings.NoMapsMatch, showingSaved ? ScosuSmartPicksStrings.ResetSaved : ScosuSmartPicksStrings.WidenFilters, false);
                return;
            }

            currentPicks = picks;
            canRefresh.Value = !showingSaved;
            picksCountLabel.Text = showingSaved
                ? ScosuSmartPicksStrings.SavedEstimates(source.Count > picks.Count ? ScosuSmartPicksStrings.ShownPicks(picks.Count, source.Count) : SmartPicksFormatting.FormatPicksCountText(source.Count))
                : SmartPicksFormatting.FormatPicksHeaderText(picks, source.Count);

            // Rows that stay are left alone, and the scroll position with them: more picks at the end, or one hidden.
            var kept = rows.Where(row => picks.Contains(row.Pick)).ToList();
            bool inPlace = kept.Count > 0 && kept.Select(row => row.Pick).SequenceEqual(picks.Take(kept.Count));

            if (!inPlace)
                kept.Clear();

            foreach (var row in rows.Except(kept))
                row.Expire();

            rows.Clear();
            rows.AddRange(kept);

            // Odd positions are for the lines that mark goals.
            float position = rows.Count == 0 ? 0 : rowsFlow.GetLayoutPosition(rows[^1]) + 2;

            foreach (var pick in picks.Skip(rows.Count))
            {
                var row = new SmartPickRow(pick) { MapState = session.GetState(pick) };
                row.Action = () => SelectIndex(rows.IndexOf(row));
                row.Confirmed = () =>
                {
                    SelectIndex(rows.IndexOf(row));
                    ConfirmSelected();
                };

                rows.Add(row);
                rowsFlow.Insert((int)position, row);
                position += 2;
            }

            loadingSpinner.Hide();
            statusContainer.FadeOut(120, Easing.OutQuint);
            contentGrid.FadeIn(180, Easing.OutQuint);
            updateGoals();
            updateMoreLine();

            if (!inPlace)
                rowsScroll.ScrollToStart(false);

            int retained = rows.FindIndex(row => row.Pick.BeatmapId == previousId);

            if (inPlace && retained >= 0)
            {
                selectedIndex = retained;
                updateActions();
                return;
            }

            SelectIndex(retained >= 0 ? retained : Math.Clamp(previousIndex, 0, picks.Count - 1));
        }

        private void showLoading()
        {
            statusContainer.FadeIn(120, Easing.OutQuint);
            loadingSpinner.Show();
            statusIcon.Alpha = 0;
            retryButton.Alpha = 0;
            statusTitleText.Text = ScosuSmartPicksStrings.Loading;
            statusSubtitleText.Text = string.Empty;
        }

        private void showStatus(IconUsage icon, LocalisableString title, LocalisableString subtitle, bool showRetry)
        {
            statusContainer.FadeIn(120, Easing.OutQuint);
            loadingSpinner.Hide();
            statusIcon.Icon = icon;
            statusIcon.Alpha = 1;
            statusTitleText.Text = title;
            statusSubtitleText.Text = subtitle;
            retryButton.Alpha = showRetry ? 1 : 0;
        }

        protected override void Dispose(bool isDisposing)
        {
            // Not loaded: nothing to stop.
            if (session != null)
            {
                session.Changed -= onMapStatesChanged;
                session.InstalledChanged -= onInstalledChanged;
                cancelActiveRequest();
            }

            goalsRequest?.Cancel();
            pendingSettingsRefresh?.Cancel();
            pendingFilterRefresh?.Cancel();
            modSettingChangeTracker?.Dispose();
            base.Dispose(isDisposing);
        }

        internal readonly record struct RequestKey(Guid Session, int UserId, string Ruleset, SmartPicksCategory Category, string Mods, string Options);

        /// <summary>
        /// A list as it was left.
        /// </summary>
        internal record Snapshot(SmartPicksCategory Category, bool ShowingSaved, SmartPickFilterCriteria Criteria, RequestKey? Key, APISmartPick[]? Picks, bool HasMore,
                                 bool ServerFilters, APISmartPickGoals? Goals, int? SelectedId, double Scroll);

        /// <summary>
        /// Between two rows: the likely gains above it are enough to pass a player.
        /// </summary>
        private partial class GoalLine : CompositeDrawable
        {
            public GoalLine(LocalisableString text)
            {
                RelativeSizeAxes = Axes.X;
                Height = 22;

                InternalChild = new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize), new Dimension() },
                    Content = new[] { new Drawable[] { createRule(), createText(text), createRule() } },
                };
            }

            private static Drawable createText(LocalisableString text) => new OsuSpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Margin = new MarginPadding { Horizontal = 12 },
                Text = text,
                Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
                Colour = goal_colour,
            };

            private static Drawable createRule() => new Box
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.X,
                Height = 1,
                Colour = goal_colour.Opacity(0.45f),
            };
        }

        /// <summary>
        /// Under the last row: whether more is loading, can be loaded or doesn't exist.
        /// </summary>
        private partial class MoreLine : OsuClickableContainer
        {
            /// <summary>
            /// Whether reaching this line loads more.
            /// </summary>
            public bool LoadsWhenSeen { get; private set; }

            private readonly OsuSpriteText text;

            public MoreLine()
            {
                RelativeSizeAxes = Axes.X;
                Height = 40;
                Child = text = new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                    Colour = fade_colour,
                };
            }

            public void ShowLoading() => set(ScosuSmartPicksStrings.LoadingMore, false);

            public void ShowMore() => set(ScosuSmartPicksStrings.LoadMore, true, loadsWhenSeen: true);

            public void ShowRetry() => set(ScosuSmartPicksStrings.LoadMoreFailed, true);

            public void ShowEnd() => set(ScosuSmartPicksStrings.EndOfList, false);

            public void ShowNothing() => set(string.Empty, false);

            private void set(LocalisableString value, bool enabled, bool loadsWhenSeen = false)
            {
                text.Text = value;
                Enabled.Value = enabled;
                LoadsWhenSeen = loadsWhenSeen;
            }
        }

        private partial class CategoryTabButton : OsuClickableContainer
        {
            private LocalisableString title;

            public LocalisableString Title
            {
                set
                {
                    title = value;
                    if (label != null)
                        label.Text = value;
                }
            }

            private bool active;

            public bool Active
            {
                get => active;
                set
                {
                    if (active == value)
                        return;

                    active = value;

                    if (IsLoaded)
                        updateAppearance(animate: true);
                }
            }

            private Box background = null!;
            private OsuSpriteText label = null!;
            private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

            private readonly float fontSize;

            public CategoryTabButton(LocalisableString title, float height = 36, float fontSize = 16)
            {
                this.title = title;
                this.fontSize = fontSize;
                AutoSizeAxes = Axes.X;
                Height = height;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Child = new Container
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Shear = OsuGame.SHEAR,
                    Masking = true,
                    CornerRadius = 9,
                    Children = new Drawable[]
                    {
                        background = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = filter_inactive_bg,
                        },
                        new Container
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Shear = -OsuGame.SHEAR,
                            Padding = new MarginPadding { Horizontal = 15 },
                            Child = label = new OsuSpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Text = title,
                                Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Bold),
                            }
                        }
                    }
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                accentHue.BindValueChanged(_ => updateAppearance(animate: false), true);
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateAppearance(animate: true);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateAppearance(animate: true);
                base.OnHoverLost(e);
            }

            private void updateAppearance(bool animate)
            {
                double duration = animate ? 130 : 0;
                Color4 violet = ScosuMenuStyle.HueColour(accentHue.Value, 1.0f, 0.79f);

                background.FadeColour(active ? violet : IsHovered ? filter_hover_bg : filter_inactive_bg, duration, Easing.OutQuint);
                label.FadeColour(active ? ink_bg : Color4.White, duration, Easing.OutQuint);
            }
        }

        private partial class RetryButton : OsuClickableContainer
        {
            private Box background = null!;
            private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

            public RetryButton()
            {
                AutoSizeAxes = Axes.X;
                Height = 38;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Child = new Container
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Shear = OsuGame.SHEAR,
                    Masking = true,
                    CornerRadius = 9,
                    Children = new Drawable[]
                    {
                        background = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                        },
                        new Container
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Shear = -OsuGame.SHEAR,
                            Padding = new MarginPadding { Horizontal = 22 },
                            Child = new OsuSpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Text = ScosuSmartPicksStrings.Retry,
                                Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
                                Colour = ink_bg,
                            }
                        }
                    }
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                accentHue.BindValueChanged(_ => updateColour(false), true);
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateColour(true);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateColour(true);
                base.OnHoverLost(e);
            }

            private void updateColour(bool animate)
            {
                Color4 violet = ScosuMenuStyle.HueColour(accentHue.Value, 1.0f, 0.79f);
                background.FadeColour(IsHovered ? Color4.White : violet, animate ? 120 : 0, Easing.OutQuint);
            }
        }
    }
}
