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
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Framework.Threading;
using osu.Game.Beatmaps;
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
using osu.Game.Overlays.BeatmapCollections.Library;
using osu.Game.Rulesets;
using osu.Game.Screens.Footer;
using osu.Game.Users;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;
using Realms;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Native overlay for scosu online beatmap collections: browse/search public collections,
    /// manage the local user's own collections (including private ones), view collections containing
    /// the selected difficulty, and open or download difficulties directly.
    /// Distinct from local <see cref="Collections.BeatmapCollection"/>.
    /// </summary>
    [Cached]
    public partial class OnlineBeatmapCollectionsOverlay : OsuFocusedOverlayContainer
    {
        public enum ListMode
        {
            [LocalisableDescription(typeof(OnlineBeatmapCollectionStrings), nameof(OnlineBeatmapCollectionStrings.TabBrowse))]
            Browse,

            [LocalisableDescription(typeof(OnlineBeatmapCollectionStrings), nameof(OnlineBeatmapCollectionStrings.TabMine))]
            Mine,

            [LocalisableDescription(typeof(OnlineBeatmapCollectionStrings), nameof(OnlineBeatmapCollectionStrings.TabFavourites))]
            Favourites,

            [LocalisableDescription(typeof(OnlineBeatmapCollectionStrings), nameof(OnlineBeatmapCollectionStrings.TabSubscribed))]
            Subscribed,

            [LocalisableDescription(typeof(OnlineBeatmapCollectionStrings), nameof(OnlineBeatmapCollectionStrings.TabDynamic))]
            Dynamic,

            [LocalisableDescription(typeof(OnlineBeatmapCollectionStrings), nameof(OnlineBeatmapCollectionStrings.TabThisDifficulty))]
            Difficulty,
        }

        public enum ListStatus
        {
            Idle,
            Loading,
            Loaded,
            Empty,
            Failed,
            LoggedOut,
            NoDifficulty,
            NotOnline,
        }

        private const double enter_duration = 400;
        private const double exit_duration = 200;
        private const double search_debounce_ms = 250;

        protected override string PopInSampleName => @"UI/overlay-big-pop-in";
        protected override string PopOutSampleName => @"UI/overlay-big-pop-out";

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Purple);

        public readonly Bindable<ListMode> Mode = new Bindable<ListMode>(ListMode.Browse);
        public readonly Bindable<BeatmapCollectionSort> Sort = new Bindable<BeatmapCollectionSort>(BeatmapCollectionSort.Updated);
        public readonly Bindable<string?> RulesetFilter = new Bindable<string?>();
        public readonly Bindable<double?> MinStarsFilter = new Bindable<double?>();
        public readonly Bindable<double?> MaxStarsFilter = new Bindable<double?>();
        public IReadOnlyList<APIBeatmapCollectionTag> SelectedTags => selectedTags;
        public APIBeatmapCollectionUpdatesSummary? UpdatesSummary { get; private set; }
        public IReadOnlyList<APIDynamicCollection> DynamicCollections => dynamicCollections;

        /// <summary>
        /// Optional factory override for the Library / Local Sync view (defaults to <see cref="OnlineCollectionLibraryView"/>).
        /// </summary>
        public Func<APIBeatmapCollectionDetail?, Action, Action?, Drawable>? LibraryViewFactory { get; set; }

        private bool hasLibraryView => true;

        public APIBeatmapCollectionBeatmap? CurrentDifficulty { get; private set; }

        public ListStatus Status { get; private set; } = ListStatus.Idle;

        public IReadOnlyList<APIBeatmapCollection> Collections => collections;

        public bool HasMore { get; private set; }
        public int CurrentPage { get; private set; } = 1;

        public OnlineCollectionDetailView? ActiveDetailView => activeDetailView;
        public Drawable? ActiveSubView => activeModalSubView ?? (Drawable?)activeDetailView;
        public DrawableOnlineCollectionCard? SelectedCard => selectedIndex >= 0 && selectedIndex < cards.Count ? cards[selectedIndex] : null;
        public string? LastCopiedShareUrl { get; private set; }

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private BeatmapSetOverlay? beatmapSetOverlay { get; set; }

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        [Resolved]
        private LoginOverlay? loginOverlay { get; set; }

        [Resolved]
        private Clipboard? clipboard { get; set; }

        [Resolved]
        private RulesetStore? rulesets { get; set; }

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private ScreenFooter? footer { get; set; }

        /// <summary>
        /// The height the footer's buttons cover at the bottom of the screen (they stand above the footer bar itself).
        /// </summary>
        private const float footer_clearance = ScreenFooter.HEIGHT + 12;

        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private bool wasLoggedIn;
        private int lastUserId = -1;

        private readonly List<APIBeatmapCollection> collections = new List<APIBeatmapCollection>();
        private readonly List<APIDynamicCollection> dynamicCollections = new List<APIDynamicCollection>();
        private readonly Dictionary<long, (DateTimeOffset? updatedAt, int count, long coverId)> dynamicCardResults = new Dictionary<long, (DateTimeOffset?, int, long)>();
        private readonly List<APIBeatmapCollectionTag> selectedTags = new List<APIBeatmapCollectionTag>();
        private readonly List<DrawableOnlineCollectionCard> cards = new List<DrawableOnlineCollectionCard>();
        private readonly HashSet<long> pendingFavouriteIds = new HashSet<long>();
        private readonly Dictionary<long, long[]> knownCollectionBeatmapIds = new Dictionary<long, long[]>();
        private UpdatesBadge? updatesBadgeText;
        private OsuTextBox? tagFilterBox;
        private FillFlowContainer? activeTagsFlow;
        private GetDynamicCollectionsRequest? activeDynamicRequest;

        private Container mainPanel = null!;
        private const float header_height = 76;
        private const float navigation_height = 50;
        private const float card_gap = 6;
        private const float list_inset = 10;
        private const float star_row_height = 30;
        private const float star_filter_width = 280;

        private Container navigation = null!;
        private Drawable listBody = null!;
        private Container noticeContainer = null!;
        private OsuSpriteText noticeText = null!;
        private readonly HashSet<long> pendingDeleteIds = new HashSet<long>();
        private bool listRateLimited;
        private Container headerArt = null!;
        private TruncatingSpriteText difficultyContextText = null!;
        private FillFlowContainer topActionsFlow = null!;
        private Container filterToolbarContainer = null!;
        private Container searchRowContainer = null!;
        private Container starFilterContainer = null!;
        private BasicSearchTextBox searchBox = null!;
        private StarRatingRangeControl starFilter = null!;

        // Set while the slider writes to the filters, so they don't write back to it mid-drag.
        private bool starSliderWriting;
        private FilterChipButton clearFiltersButton = null!;
        private readonly List<(BeatmapCollectionSort sort, FilterChipButton button)> sortButtons = new List<(BeatmapCollectionSort, FilterChipButton)>();
        private readonly List<(string? ruleset, FilterChipButton button)> rulesetButtons = new List<(string?, FilterChipButton)>();
        private Container listArea = null!;

        private Container dynamicToolbarContainer = null!;
        private BasicSearchTextBox dynamicSearchBox = null!;
        private OsuSpriteText dynamicCountText = null!;
        private FilterChipButton dynamicClearButton = null!;
        private OnlineCollectionLeaderboardPanel.ToolbarDropdown<DynamicCollectionSort> dynamicSortDropdown = null!;
        private OnlineCollectionLeaderboardPanel.ToolbarDropdown<DynamicCollectionCriteriaFilter> dynamicRulesDropdown = null!;
        private readonly List<(string? ruleset, FilterChipButton button)> dynamicRulesetButtons = new List<(string?, FilterChipButton)>();
        private ScheduledDelegate? dynamicSearchDebounce;
        private List<APIDynamicCollection> visibleDynamicCollections = new List<APIDynamicCollection>();
        private bool dynamicListLoaded;

        /// <summary>
        /// The Dynamic tab's search, ruleset, kind of rule and order. Applied on the client: the list is at most
        /// <see cref="APIDynamicCollection.MAX_COUNT"/> long.
        /// </summary>
        public readonly DynamicCollectionFilterCriteria DynamicFilter = new DynamicCollectionFilterCriteria();

        /// <summary>
        /// The dynamic collections shown, after <see cref="DynamicFilter"/>.
        /// </summary>
        public IReadOnlyList<APIDynamicCollection> VisibleDynamicCollections => visibleDynamicCollections;
        private OsuScrollContainer listScroll = null!;
        private FillFlowContainer cardsFlow = null!;
        private RoundedButton loadMoreButton = null!;
        private LoadingSpinner spinner = null!;
        private Container statusContainer = null!;
        private OsuSpriteText statusText = null!;
        private RoundedButton retryButton = null!;
        private RoundedButton signInButton = null!;
        private RoundedButton statusActionButton = null!;
        private Container detailContainer = null!;
        private Container modalSubViewContainer = null!;

        private OnlineCollectionDetailView? activeDetailView;
        private Drawable? activeModalSubView;
        private GetBeatmapCollectionListRequest? activeListRequest;
        private ScheduledDelegate? searchDebounce;
        private ScheduledDelegate? starRangeDebounce;
        private int requestGeneration;
        private int selectedIndex = -1;
        private bool canSearch => Mode.Value is ListMode.Browse or ListMode.Mine;
        private bool suppressSearchFetch;
        private bool suppressStarRefresh;
        private bool detailMutated;
        private bool disposed;

        private Func<DateTimeOffset> clock = () => DateTimeOffset.UtcNow;
        private readonly ScopedCooldownTracker<string> listCooldownTracker;

        public OnlineBeatmapCollectionsOverlay()
        {
            listCooldownTracker = new ScopedCooldownTracker<string>(() => clock());
        }

        internal Func<DateTimeOffset> TimeProvider
        {
            get => clock;
            set => clock = value ?? (() => DateTimeOffset.UtcNow);
        }

        public static string GetShareUrl(IAPIProvider api, long collectionId)
            => $@"{api.Endpoints.WebsiteUrl.TrimEnd('/')}/beatmap-collections/{collectionId}";

        public static APIBeatmapCollectionBeatmap FromBeatmapInfo(BeatmapInfo beatmap) => new APIBeatmapCollectionBeatmap
        {
            Id = beatmap.OnlineID,
            BeatmapSetId = beatmap.BeatmapSet?.OnlineID ?? 0,
            Title = beatmap.Metadata.Title,
            Artist = beatmap.Metadata.Artist,
            Difficulty = beatmap.DifficultyName,
            Stars = beatmap.StarRating,
            Ruleset = string.IsNullOrEmpty(beatmap.Ruleset.ShortName) ? @"osu" : beatmap.Ruleset.ShortName,
            Bpm = beatmap.BPM,
            LengthSeconds = beatmap.Length > 0 ? (int)Math.Round(beatmap.Length / 1000.0) : 0,
        };

        [BackgroundDependencyLoader]
        private void load()
        {
            RelativeSizeAxes = Axes.Both;

            Child = mainPanel = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Masking = true,
                CornerRadius = 12,
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Colour = Color4.Black.Opacity(0.55f),
                    Radius = 32,
                },
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background6,
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                createHeader(),
                            },
                            new Drawable[]
                            {
                                navigation = createNavigationBar(),
                            },
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Children = new Drawable[]
                                    {
                                        listBody = createListBody(),
                                        detailContainer = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Alpha = 0,
                                            Children = new Drawable[]
                                            {
                                                new Box
                                                {
                                                    RelativeSizeAxes = Axes.Both,
                                                    Colour = colourProvider.Background5,
                                                },
                                            },
                                        },
                                        modalSubViewContainer = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Alpha = 0,
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void Update()
        {
            base.Update();

            bool expanded = activeDetailView != null || activeModalSubView != null;
            navigation.Height = expanded ? 0 : navigation_height;
            navigation.Alpha = listBody.Alpha = expanded ? 0 : 1;
            difficultyContextText.MaxWidth = Math.Max(0, mainPanel.DrawWidth - 140);

            // The toolbar grows with the tag chips. The Dynamic tab has its own.
            var toolbar = Mode.Value == ListMode.Dynamic ? dynamicToolbarContainer : filterToolbarContainer;
            if (toolbar.DrawHeight > 0)
                listArea.Padding = new MarginPadding { Top = toolbar.DrawHeight };

            // Centre the window in the space the footer leaves, when song select's footer is shown. Only viewport changes and
            // the footer appearing or leaving move the window or its close button (not the footer's own animation).
            float bottom = footer?.State.Value == Visibility.Visible ? footer_clearance : 0;
            float available = Math.Max(0, DrawHeight - bottom);

            mainPanel.Size = new Vector2(Math.Min(DrawWidth * 0.94f, 840), Math.Min(available * 0.88f, 540));
            mainPanel.Y = -bottom / 2;
        }

        private Drawable createHeader() => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = header_height,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = ColourInfo.GradientHorizontal(colourProvider.Background6, colourProvider.Colour3),
                },
                headerArt = new Container
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 12,
                },
                new Box
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    RelativeSizeAxes = Axes.Both,
                    Colour = ColourInfo.GradientHorizontal(colourProvider.Dark6, colourProvider.Dark6.Opacity(0.15f)),
                },
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = ColourInfo.GradientVertical(Color4.Black.Opacity(0.12f), colourProvider.Background6.Opacity(0.68f)),
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = 16 },
                    Children = new Drawable[]
                    {
                        new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(26),
                            Icon = FontAwesome.Solid.CompactDisc,
                            Colour = colourProvider.Highlight1,
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            X = 38,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 5),
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Text = OnlineBeatmapCollectionStrings.Title,
                                    Font = OsuFont.GetFont(size: 24, weight: FontWeight.Bold),
                                },
                                difficultyContextText = new TruncatingSpriteText
                                {
                                    Font = OsuFont.GetFont(size: 15, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content2,
                                    MaxWidth = 500,
                                },
                            },
                        },
                        new IconButton
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            Icon = FontAwesome.Solid.Times,
                            TooltipText = ScosuCollectionsStrings.Close,
                            Action = Hide,
                        },
                    },
                },
            },
        };

        private partial class CollectionTabs : OsuTabControl<ListMode>
        {
            public CollectionTabs()
            {
                TabContainer.Spacing = new Vector2(10, 0);
            }

            protected override osu.Framework.Graphics.UserInterface.TabItem<ListMode> CreateTabItem(ListMode value) => new CollectionTab(value);

            private partial class CollectionTab : OsuTabItem
            {
                public CollectionTab(ListMode value)
                    : base(value)
                {
                    Text.Font = OsuFont.GetFont(size: 13.5f, weight: FontWeight.SemiBold);
                    Text.Margin = new MarginPadding { Bottom = 8 };
                    Bar.Height = 3;
                }
            }
        }

        private Container createNavigationBar() => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = navigation_height,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background5,
                },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = 14 },
                    ColumnDimensions = new[]
                    {
                        new Dimension(),
                        new Dimension(GridSizeMode.AutoSize),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new FillFlowContainer
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(6, 0),
                                Children = new Drawable[]
                                {
                                    new CollectionTabs
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Width = 400,
                                        Height = 32,
                                        AccentColour = colourProvider.Content2,
                                        Current = Mode,
                                    },
                                    updatesBadgeText = new UpdatesBadge
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                                        Colour = OnlineCollectionFilterEngine.MINT_GAIN_COLOUR,
                                        Alpha = 0,
                                    },
                                },
                            },
                            topActionsFlow = new FillFlowContainer
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(6, 0),
                            },
                        },
                    },
                },
                new Box
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    Height = 1,
                    Colour = Color4.White.Opacity(0.08f),
                },
            },
        };

        private Drawable createListBody()
        {
            sortButtons.Clear();
            rulesetButtons.Clear();

            var sortFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(4, 0),
            };

            foreach (var (sortValue, label) in new[]
            {
                (BeatmapCollectionSort.Updated, OnlineBeatmapCollectionStrings.SortUpdated),
                (BeatmapCollectionSort.Popular, OnlineBeatmapCollectionStrings.SortPopular),
                (BeatmapCollectionSort.Difficulty, OnlineBeatmapCollectionStrings.SortDifficulty),
            })
            {
                var btn = new FilterChipButton(colourProvider, label: label)
                {
                    Action = () => Sort.Value = sortValue,
                };
                sortButtons.Add((sortValue, btn));
                sortFlow.Add(btn);
            }

            var rulesetFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(4, 0),
            };

            var allModesBtn = new FilterChipButton(colourProvider, label: ScosuCollectionsStrings.All, tooltip: OnlineBeatmapCollectionStrings.FilterAllRulesets)
            {
                Action = () => RulesetFilter.Value = null,
            };
            rulesetButtons.Add((null, allModesBtn));
            rulesetFlow.Add(allModesBtn);

            foreach (var (shortName, fallbackLabel, displayName) in new[]
            {
                (@"osu", @"O", @"osu!"),
                (@"taiko", @"T", @"osu!taiko"),
                (@"fruits", @"C", @"osu!catch"),
                (@"mania", @"M", @"osu!mania"),
            })
            {
                Drawable? iconDrawable = null;
                var rulesetInfo = rulesets?.GetRuleset(shortName);
                if (rulesetInfo != null)
                {
                    iconDrawable = rulesetInfo.CreateInstance().CreateIcon();
                    iconDrawable.Size = new Vector2(13);
                }

                string targetRuleset = shortName;
                var btn = new FilterChipButton(colourProvider, label: iconDrawable == null ? (LocalisableString)fallbackLabel : default, icon: iconDrawable, tooltip: displayName)
                {
                    Action = () => RulesetFilter.Value = RulesetFilter.Value == targetRuleset ? null : targetRuleset,
                };
                rulesetButtons.Add((shortName, btn));
                rulesetFlow.Add(btn);
            }

            var controlsRow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 28,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Children = new Drawable[]
                {
                    sortFlow,
                    createToolbarDivider(),
                    rulesetFlow,
                    clearFiltersButton = new FilterChipButton(colourProvider, label: OnlineBeatmapCollectionStrings.ClearFilters)
                    {
                        Alpha = 0,
                        Action = () => ClearFilters(),
                    },
                    createToolbarDivider(),
                    tagFilterBox = new CompactFilterTextBox(colourProvider)
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Width = 104,
                        Height = 24,
                        PlaceholderText = ScosuCollectionsStrings.TagPlaceholder,
                        // Room for "purpose:" and the longest tag.
                        LengthLimit = APIBeatmapCollection.MAX_TAG_VALUE_LENGTH + 8,
                    },
                },
            };

            // Their own row, as there can be more of them than fit beside the other controls.
            activeTagsFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(4),
                Alpha = 0,
            };

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    filterToolbarContainer = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding { Top = 8, Bottom = 2, Horizontal = 16 },
                        Child = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 6),
                            Children = new Drawable[]
                            {
                                // The star range shares the search row. Search is only for browsing.
                                new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Height = star_row_height,
                                    Children = new Drawable[]
                                    {
                                        searchRowContainer = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Padding = new MarginPadding { Right = star_filter_width + 10 },
                                            Child = searchBox = new BasicSearchTextBox
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                Height = star_row_height,
                                                PlaceholderText = OnlineBeatmapCollectionStrings.SearchPlaceholder,
                                            },
                                        },
                                        starFilterContainer = new Container
                                        {
                                            Width = star_filter_width,
                                            AutoSizeAxes = Axes.Y,
                                            Child = starFilter = new StarRatingRangeControl(),
                                        },
                                    },
                                },
                                controlsRow,
                                activeTagsFlow,
                            },
                        },
                    },
                    listArea = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = new Drawable[]
                        {
                            listScroll = new OsuScrollContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                Padding = new MarginPadding { Vertical = list_inset },
                                Child = new FillFlowContainer
                                {
                                    Padding = new MarginPadding { Horizontal = 16 },
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 12),
                                    Children = new Drawable[]
                                    {
                                        cardsFlow = new FillFlowContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Vertical,
                                            Spacing = new Vector2(0, card_gap),
                                        },
                                        loadMoreButton = new RoundedButton
                                        {
                                            Anchor = Anchor.TopCentre,
                                            Origin = Anchor.TopCentre,
                                            Width = 240,
                                            Height = 32,
                                            Text = OnlineBeatmapCollectionStrings.LoadMore,
                                            Alpha = 0,
                                            Action = LoadMore,
                                        },
                                    },
                                },
                            },
                            noticeContainer = new Container
                            {
                                Anchor = Anchor.BottomCentre,
                                Origin = Anchor.BottomCentre,
                                Margin = new MarginPadding { Bottom = 12 },
                                AutoSizeAxes = Axes.Both,
                                Masking = true,
                                CornerRadius = 6,
                                Alpha = 0,
                                Children = new Drawable[]
                                {
                                    new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background3 },
                                    noticeText = new OsuSpriteText
                                    {
                                        Margin = new MarginPadding { Horizontal = 12, Vertical = 7 },
                                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                        Colour = colourProvider.Content1,
                                    },
                                },
                            },
                            spinner = new LoadingSpinner
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Size = new Vector2(40),
                            },
                            statusContainer = new Container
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
                                        statusText = new OsuSpriteText
                                        {
                                            Anchor = Anchor.TopCentre,
                                            Origin = Anchor.TopCentre,
                                            Font = OsuFont.GetFont(size: 16),
                                            Colour = colourProvider.Content2,
                                        },
                                        retryButton = new RoundedButton
                                        {
                                            Anchor = Anchor.TopCentre,
                                            Origin = Anchor.TopCentre,
                                            Width = 110,
                                            Height = 32,
                                            Text = OnlineBeatmapCollectionStrings.Retry,
                                            Alpha = 0,
                                            Action = () => Refresh(bypassCooldown: true),
                                        },
                                        signInButton = new RoundedButton
                                        {
                                            Anchor = Anchor.TopCentre,
                                            Origin = Anchor.TopCentre,
                                            Width = 120,
                                            Height = 32,
                                            Text = OnlineBeatmapCollectionStrings.SignIn,
                                            BackgroundColour = colourProvider.Background3,
                                            Alpha = 0,
                                            Action = () => loginOverlay?.Show(),
                                        },
                                        statusActionButton = new RoundedButton
                                        {
                                            Anchor = Anchor.TopCentre,
                                            Origin = Anchor.TopCentre,
                                            Width = 200,
                                            Height = 32,
                                            Alpha = 0,
                                        },
                                    },
                                },
                            },
                        },
                    },
                    // After the list, so the dropdowns' menus open over it.
                    createDynamicToolbar(),
                },
            };
        }

        /// <summary>
        /// The Dynamic tab's own toolbar: search, order, ruleset and kind of rule, all applied on the client.
        /// </summary>
        private Drawable createDynamicToolbar()
        {
            dynamicRulesetButtons.Clear();

            var rulesetFlow = new FillFlowContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(4, 0),
            };

            var allButton = new FilterChipButton(colourProvider, label: ScosuCollectionsStrings.All, tooltip: OnlineBeatmapCollectionStrings.FilterAllRulesets)
            {
                Action = () => SetDynamicRuleset(null),
            };
            dynamicRulesetButtons.Add((null, allButton));
            rulesetFlow.Add(allButton);

            foreach (var (shortName, fallbackLabel, displayName) in new[]
            {
                (@"osu", @"O", @"osu!"),
                (@"taiko", @"T", @"osu!taiko"),
                (@"fruits", @"C", @"osu!catch"),
                (@"mania", @"M", @"osu!mania"),
            })
            {
                Drawable? icon = null;

                if (rulesets?.GetRuleset(shortName) is RulesetInfo info)
                {
                    icon = info.CreateInstance().CreateIcon();
                    icon.Size = new Vector2(13);
                }

                string target = shortName;
                var button = new FilterChipButton(colourProvider, label: icon == null ? (LocalisableString)fallbackLabel : default, icon: icon, tooltip: displayName)
                {
                    Action = () => SetDynamicRuleset(DynamicFilter.Ruleset == target ? null : target),
                };
                dynamicRulesetButtons.Add((shortName, button));
                rulesetFlow.Add(button);
            }

            return dynamicToolbarContainer = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Alpha = 0,
                Padding = new MarginPadding { Top = 8, Bottom = 2, Horizontal = 16 },
                Child = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = star_row_height,
                            Children = new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Right = 120 },
                                    Child = dynamicSearchBox = new BasicSearchTextBox
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Height = star_row_height,
                                    },
                                },
                                dynamicCountText = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content2,
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 28,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(8, 0),
                            Children = new Drawable[]
                            {
                                dynamicSortDropdown = new OnlineCollectionLeaderboardPanel.ToolbarDropdown<DynamicCollectionSort>(ScosuCollectionsStrings.SortPrefix) { Width = 140 },
                                createToolbarDivider(),
                                rulesetFlow,
                                createToolbarDivider(),
                                dynamicRulesDropdown = new OnlineCollectionLeaderboardPanel.ToolbarDropdown<DynamicCollectionCriteriaFilter>(ScosuCollectionsStrings.RulesPrefix) { Width = 160 },
                                dynamicClearButton = new FilterChipButton(colourProvider, label: OnlineBeatmapCollectionStrings.ClearFilters)
                                {
                                    Alpha = 0,
                                    Action = ClearDynamicFilters,
                                },
                            },
                        },
                    },
                },
            };
        }

        /// <summary>
        /// Shows dynamic collections whose name or rules contain every word typed.
        /// </summary>
        public void SetDynamicSearch(string query)
        {
            dynamicSearchDebounce?.Cancel();
            dynamicSearchBox.Current.Value = query;
            DynamicFilter.Query = query;
            applyDynamicFilters();
        }

        /// <summary>
        /// Shows only dynamic collections for a ruleset, or for all with null.
        /// </summary>
        public void SetDynamicRuleset(string? ruleset)
        {
            DynamicFilter.Ruleset = ruleset;
            applyDynamicFilters();
        }

        public void ClearDynamicFilters()
        {
            dynamicSearchDebounce?.Cancel();
            DynamicFilter.Reset();
            dynamicSearchBox.Current.Value = string.Empty;
            dynamicRulesDropdown.Current.Value = DynamicCollectionCriteriaFilter.All;
            applyDynamicFilters();
        }

        private void applyDynamicFilters()
        {
            if (Mode.Value == ListMode.Dynamic && dynamicListLoaded)
                rebuildDynamicCards();
            else
                updateDynamicToolbar();
        }

        private void updateDynamicToolbar()
        {
            foreach (var (ruleset, button) in dynamicRulesetButtons)
                button.Active = ruleset == DynamicFilter.Ruleset;

            dynamicClearButton.Alpha = DynamicFilter.HasActiveFilters ? 1 : 0;
            dynamicCountText.Text = !dynamicListLoaded
                ? string.Empty
                : DynamicFilter.HasActiveFilters
                    ? ScosuCollectionsStrings.Shown(visibleDynamicCollections.Count, dynamicCollections.Count)
                    : ScosuCollectionsStrings.SavedCount(dynamicCollections.Count, APIDynamicCollection.MAX_COUNT);
        }

        private Drawable createToolbarDivider() => new Box
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Width = 1,
            Height = 16,
            Colour = Color4.White.Opacity(0.12f),
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Mode.BindValueChanged(e =>
            {
                searchDebounce?.Cancel();
                SetSearchQuery(string.Empty, false);
                closeAllSubViews();
                updateSearchBarVisibility();
                updateTopActions();

                if (State.Value == Visibility.Visible)
                    Refresh();
            }, true);

            Sort.BindValueChanged(_ =>
            {
                updateFilterChipStates();
                if (State.Value == Visibility.Visible)
                    Refresh();
            }, true);

            RulesetFilter.BindValueChanged(_ =>
            {
                updateFilterChipStates();
                if (State.Value == Visibility.Visible)
                    Refresh();
            }, true);

            MinStarsFilter.BindValueChanged(_ =>
            {
                syncStarSlider();
                updateFilterChipStates();
                if (!suppressStarRefresh && State.Value == Visibility.Visible)
                    Refresh();
            });

            MaxStarsFilter.BindValueChanged(_ =>
            {
                syncStarSlider();
                updateFilterChipStates();
                if (!suppressStarRefresh && State.Value == Visibility.Visible)
                    Refresh();
            });

            starFilter.Min.BindValueChanged(_ => onStarSliderMoved());
            starFilter.Max.BindValueChanged(_ => onStarSliderMoved());

            if (tagFilterBox != null)
            {
                tagFilterBox.OnCommit += (_, _) =>
                {
                    string raw = tagFilterBox.Text.Trim();

                    if (string.IsNullOrEmpty(raw))
                        return;

                    int colon = raw.IndexOf(':');
                    var tag = colon > 0
                        ? new APIBeatmapCollectionTag(raw[..colon], raw[(colon + 1)..])
                        : new APIBeatmapCollectionTag(@"skill", raw);

                    // A refused tag stays in the box to be fixed.
                    if (!APIBeatmapCollection.IsValidTag(tag))
                    {
                        tagFilterBox.FlashColour(colours.Red1, 300);
                        showNotice(ScosuCollectionsStrings.InvalidTag);
                        return;
                    }

                    tagFilterBox.Text = string.Empty;

                    // Typing one that's already on shouldn't switch it off.
                    if (!selectedTags.Any(t => t.Equals(tag)))
                        ToggleTagFilter(tag);
                };
            }

            dynamicSearchBox.PlaceholderText = ScosuCollectionsStrings.DynamicSearch;
            dynamicSearchBox.Current.BindValueChanged(e =>
            {
                dynamicSearchDebounce?.Cancel();
                dynamicSearchDebounce = Scheduler.AddDelayed(() =>
                {
                    DynamicFilter.Query = e.NewValue ?? string.Empty;
                    applyDynamicFilters();
                }, 150);
            });
            dynamicSortDropdown.Current.BindValueChanged(e =>
            {
                DynamicFilter.Sort = e.NewValue;
                applyDynamicFilters();
            });
            dynamicRulesDropdown.Current.BindValueChanged(e =>
            {
                DynamicFilter.Criteria = e.NewValue;
                applyDynamicFilters();
            });
            updateDynamicToolbar();

            searchBox.Current.BindValueChanged(_ =>
            {
                if (suppressSearchFetch || !canSearch || State.Value != Visibility.Visible)
                    return;

                searchDebounce?.Cancel();
                searchDebounce = Scheduler.AddDelayed(() => Refresh(), search_debounce_ms);
            });

            searchBox.OnCommit += (_, _) =>
            {
                if (canSearch && State.Value == Visibility.Visible)
                {
                    searchDebounce?.Cancel();
                    Refresh();
                }
            };

            localUser.BindTo(api.LocalUser);
            apiState.BindTo(api.State);
            wasLoggedIn = api.IsLoggedIn;
            lastUserId = wasLoggedIn ? localUser.Value.OnlineID : -1;

            localUser.BindValueChanged(_ => onAccountOrStateChanged());
            apiState.BindValueChanged(_ => onAccountOrStateChanged());

            updateFilterChipStates();
            updateTopActions();
        }

        /// <summary>
        /// The API signs in and out from its own thread (as when the game starts): the list can only change on the
        /// update thread, so a change from elsewhere is handled there, once per frame.
        /// </summary>
        private void onAccountOrStateChanged()
        {
            if (ThreadSafety.IsUpdateThread)
                handleAccountOrStateChange();
            else
                Scheduler.AddOnce(handleAccountOrStateChange);
        }

        private void handleAccountOrStateChange()
        {
            listCooldownTracker.Clear();

            bool isLoggedIn = api.IsLoggedIn;
            int newUserId = isLoggedIn ? localUser.Value.OnlineID : -1;
            bool accountChanged = isLoggedIn != wasLoggedIn || newUserId != lastUserId;
            wasLoggedIn = isLoggedIn;
            lastUserId = newUserId;

            if (accountChanged)
            {
                // Immediately purge private/account-scoped state on logout or account switch.
                activeListRequest?.Cancel();
                searchDebounce?.Cancel();
                starRangeDebounce?.Cancel();
                requestGeneration++;
                collections.Clear();
                dynamicCollections.Clear();
                dynamicCardResults.Clear();
                dynamicListLoaded = false;
                activeDynamicRequest?.Cancel();
                cards.Clear();
                cardsFlow.Clear();
                pendingFavouriteIds.Clear();
                pendingDeleteIds.Clear();
                knownCollectionBeatmapIds.Clear();
                clearUpdatesBadge();
                noticeContainer.Alpha = 0;
                detailMutated = false;
                selectedIndex = -1;
                HasMore = false;
                CurrentPage = 1;
                loadMoreButton.Alpha = 0;
                closeAllSubViews();

                if (!isLoggedIn && State.Value != Visibility.Visible)
                    Status = ListStatus.LoggedOut;
                else if (State.Value == Visibility.Visible)
                    fetchUpdatesBadge();
            }

            updateTopActions();

            if (State.Value == Visibility.Visible)
                Refresh();
        }

        protected override void PopIn()
        {
            this.FadeIn(enter_duration, Easing.OutQuint);
            mainPanel.ScaleTo(0.95f).ScaleTo(1f, enter_duration, Easing.OutQuint);

            updateDifficultyContext();
            updateSearchBarVisibility();
            updateTopActions();
            Refresh();
            fetchUpdatesBadge();
        }

        protected override void PopOut()
        {
            base.PopOut();

            searchDebounce?.Cancel();
            starRangeDebounce?.Cancel();
            activeListRequest?.Cancel();
            requestGeneration++;

            this.FadeOut(exit_duration, Easing.OutQuint);
        }

        #region Public entry points

        public void ShowBrowse(BeatmapInfo? currentDifficulty = null)
        {
            setCurrentDifficulty(currentDifficulty);
            closeAllSubViews();
            Mode.Value = ListMode.Browse;

            if (State.Value == Visibility.Visible)
                Refresh();
            else
                Show();
        }

        public void ShowMine(BeatmapInfo? currentDifficulty = null)
        {
            setCurrentDifficulty(currentDifficulty);
            closeAllSubViews();
            Mode.Value = ListMode.Mine;

            if (State.Value == Visibility.Visible)
                Refresh();
            else
                Show();
        }

        public void ShowFavourites(BeatmapInfo? currentDifficulty = null)
        {
            setCurrentDifficulty(currentDifficulty);
            closeAllSubViews();
            Mode.Value = ListMode.Favourites;

            if (State.Value == Visibility.Visible)
                Refresh();
            else
                Show();
        }

        public void ShowFor(BeatmapInfo? beatmap)
        {
            setCurrentDifficulty(beatmap);
            closeAllSubViews();

            Mode.Value = CurrentDifficulty != null && CurrentDifficulty.Id > 0
                ? ListMode.Difficulty
                : ListMode.Browse;

            if (State.Value == Visibility.Visible)
                Refresh();
            else
                Show();
        }

        public void ShowQuickAdd(BeatmapInfo beatmap)
        {
            setCurrentDifficulty(beatmap);
            closeAllSubViews();

            if (State.Value != Visibility.Visible)
                Show();

            if (CurrentDifficulty != null && CurrentDifficulty.Id > 0 && api.IsLoggedIn)
                OpenQuickAdd(CurrentDifficulty);
        }

        public void SetSearchQuery(string query, bool immediate = true)
        {
            suppressSearchFetch = true;
            searchBox.Current.Value = query;
            suppressSearchFetch = false;

            if (immediate && canSearch && State.Value == Visibility.Visible)
            {
                searchDebounce?.Cancel();
                Refresh();
            }
        }

        public void SetStarRange(double? minStars, double? maxStars, bool immediate = true)
        {
            starRangeDebounce?.Cancel();
            suppressStarRefresh = true;
            MinStarsFilter.Value = minStars;
            MaxStarsFilter.Value = maxStars;
            syncStarSlider();
            suppressStarRefresh = false;
            updateFilterChipStates();

            if (immediate && State.Value == Visibility.Visible)
                Refresh();
        }

        public void ToggleTagFilter(APIBeatmapCollectionTag tag, bool immediate = true)
        {
            if (selectedTags.RemoveAll(t => t.Equals(tag)) == 0 && selectedTags.Count < APIBeatmapCollection.MAX_TAGS)
                selectedTags.Add(new APIBeatmapCollectionTag(tag.Category, tag.Value));

            rebuildActiveTagChips();
            updateFilterChipStates();

            if (immediate && State.Value == Visibility.Visible)
                Refresh();
        }

        public void ClearFilters(bool immediate = true)
        {
            starRangeDebounce?.Cancel();
            suppressStarRefresh = true;
            RulesetFilter.Value = null;
            MinStarsFilter.Value = null;
            MaxStarsFilter.Value = null;
            selectedTags.Clear();
            rebuildActiveTagChips();
            syncStarSlider();
            suppressStarRefresh = false;
            updateFilterChipStates();

            if (immediate && State.Value == Visibility.Visible)
                Refresh();
        }

        public bool HasActiveFilters => !string.IsNullOrEmpty(RulesetFilter.Value)
                                        || MinStarsFilter.Value.HasValue
                                        || MaxStarsFilter.Value.HasValue
                                        || selectedTags.Count > 0;

        private void rebuildActiveTagChips()
        {
            if (activeTagsFlow == null)
                return;

            activeTagsFlow.Clear();

            foreach (var tag in selectedTags)
            {
                var captured = tag;
                activeTagsFlow.Add(new CollectionPillButton($@"#{tag.Value} ×", colourProvider.Colour3)
                {
                    Action = () => ToggleTagFilter(captured),
                });
            }

            activeTagsFlow.Alpha = selectedTags.Count > 0 ? 1 : 0;
        }

        private void syncStarSlider()
        {
            if (starFilter == null || starSliderWriting)
                return;

            starFilter.SetRange(MinStarsFilter.Value, MaxStarsFilter.Value);
        }

        /// <summary>
        /// The filters follow the slider at once, but the list is only asked for again once the drag settles.
        /// </summary>
        private void onStarSliderMoved()
        {
            // Also raised while the filters are being written to the slider, when both already agree.
            if (starFilter.Min.Value == MinStarsFilter.Value && starFilter.Max.Value == MaxStarsFilter.Value)
                return;

            if (suppressStarRefresh)
                return;

            starSliderWriting = true;
            suppressStarRefresh = true;
            MinStarsFilter.Value = starFilter.Min.Value;
            MaxStarsFilter.Value = starFilter.Max.Value;
            suppressStarRefresh = false;
            starSliderWriting = false;

            starRangeDebounce?.Cancel();
            starRangeDebounce = Scheduler.AddDelayed(() =>
            {
                if (State.Value == Visibility.Visible)
                    Refresh();
            }, search_debounce_ms);
        }

        private void updateFilterChipStates()
        {
            foreach (var (sortValue, button) in sortButtons)
                button.Active = Sort.Value == sortValue;

            foreach (var (rulesetValue, button) in rulesetButtons)
                button.Active = RulesetFilter.Value == rulesetValue;

            if (clearFiltersButton != null)
                clearFiltersButton.Alpha = HasActiveFilters ? 1 : 0;
        }

        private void setCurrentDifficulty(BeatmapInfo? beatmap)
        {
            CurrentDifficulty = beatmap != null ? FromBeatmapInfo(beatmap) : null;
            updateDifficultyContext();
            updateTopActions();
        }

        private long displayedSet;

        private void updateDifficultyContext()
        {
            if (difficultyContextText == null)
                return;

            if (CurrentDifficulty != null)
            {
                difficultyContextText.Text = CurrentDifficulty.ToString();
                if (displayedSet != CurrentDifficulty.BeatmapSetId)
                {
                    displayedSet = CurrentDifficulty.BeatmapSetId;
                    headerArt.Clear();
                    if (displayedSet > 0)
                        headerArt.Add(new OnlineCollectionCover(displayedSet) { RelativeSizeAxes = Axes.Both });
                }
            }
            else
            {
                headerArt.Clear();
                displayedSet = 0;
                difficultyContextText.Text = OnlineBeatmapCollectionStrings.Subtitle;
            }
        }

        private void updateSearchBarVisibility()
        {
            if (filterToolbarContainer == null || searchRowContainer == null)
                return;

            bool isDynamic = Mode.Value == ListMode.Dynamic;
            filterToolbarContainer.Alpha = isDynamic ? 0 : 1;
            dynamicToolbarContainer.Alpha = isDynamic ? 1 : 0;

            bool showSearch = canSearch;
            searchBox.PlaceholderText = Mode.Value == ListMode.Mine ? ScosuCollectionsStrings.SearchMine : OnlineBeatmapCollectionStrings.SearchPlaceholder;
            searchRowContainer.Alpha = showSearch ? 1 : 0;

            // Beside the search box, or alone at the start of the row.
            starFilterContainer.Anchor = starFilterContainer.Origin = showSearch ? Anchor.TopRight : Anchor.TopLeft;

            float toolbarHeight = 74;
            listArea.Padding = new MarginPadding { Top = toolbarHeight };
        }

        private void updateTopActions()
        {
            if (topActionsFlow == null)
                return;

            topActionsFlow.Clear();

            if (hasLibraryView)
            {
                topActionsFlow.Add(new RoundedButton
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Width = 76,
                    Height = 28,
                    Text = OnlineBeatmapCollectionStrings.Library,
                    BackgroundColour = colourProvider.Background3,
                    Action = () => OpenLibrary(null),
                });
            }

            if (!api.IsLoggedIn)
                return;

            if (Mode.Value == ListMode.Dynamic)
            {
                topActionsFlow.Add(new RoundedButton
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Width = 112,
                    Height = 28,
                    Text = OnlineBeatmapCollectionStrings.NewDynamic,
                    BackgroundColour = colourProvider.Colour3,
                    Action = () => OpenDynamicCollection(null),
                });
                return;
            }

            if (CurrentDifficulty != null && CurrentDifficulty.Id > 0)
            {
                topActionsFlow.Add(new RoundedButton
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Width = 132,
                    Height = 28,
                    Text = OnlineBeatmapCollectionStrings.AddCurrentDifficulty,
                    BackgroundColour = colourProvider.Background3,
                    Action = () => OpenQuickAdd(CurrentDifficulty),
                });
            }

            topActionsFlow.Add(new RoundedButton
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Width = 112,
                Height = 28,
                Text = OnlineBeatmapCollectionStrings.CreateNew,
                BackgroundColour = colourProvider.Colour3,
                Action = () => OpenCreateEditor(CurrentDifficulty != null && CurrentDifficulty.Id > 0 ? CurrentDifficulty : null),
            });
        }

        private void fetchUpdatesBadge()
        {
            if (!api.IsLoggedIn || updatesBadgeText == null)
                return;

            int accountUserId = api.LocalUser.Value.OnlineID;

            var req = new GetBeatmapCollectionUpdatesRequest();
            req.Success += summary => Schedule(() =>
            {
                if (disposed || !api.IsLoggedIn || api.LocalUser.Value.OnlineID != accountUserId) return;

                UpdatesSummary = summary;

                if (summary.UnseenChanges > 0)
                {
                    updatesBadgeText.Text = $@"+{summary.UnseenChanges:N0}";
                    updatesBadgeText.TooltipText = ScosuCollectionsStrings.UnseenChanges(summary.UnseenChanges);
                    updatesBadgeText.Alpha = 1;
                }
                else
                {
                    updatesBadgeText.Alpha = 0;
                }
            });
            api.Queue(req);
        }

        private void clearUpdatesBadge()
        {
            UpdatesSummary = null;

            if (updatesBadgeText != null)
                updatesBadgeText.Alpha = 0;
        }

        /// <summary>
        /// The message shown briefly over the list after an action on it failed (for tests).
        /// </summary>
        public LocalisableString ListNotice => noticeContainer?.Alpha > 0 ? noticeText.Text : default;

        private void showNotice(LocalisableString message)
        {
            noticeText.Text = message;
            noticeContainer.ClearTransforms();
            noticeContainer.Alpha = 1;
            noticeContainer.Delay(5000).FadeOut(400);
        }

        #endregion

        #region Fetching and pagination

        public void Refresh() => Refresh(bypassCooldown: false);

        public void Refresh(bool bypassCooldown)
        {
            fetchPage(1, bypassCooldown);
        }

        public void LoadMore()
        {
            if (!HasMore || Status == ListStatus.Loading)
                return;

            fetchPage(CurrentPage + 1, bypassCooldown: false);
        }

        private void fetchPage(int page, bool bypassCooldown = false)
        {
            activeListRequest?.Cancel();
            activeDynamicRequest?.Cancel();
            searchDebounce?.Cancel();
            int generation = ++requestGeneration;

            if (page == 1)
            {
                collections.Clear();
                dynamicCollections.Clear();
                cards.Clear();
                cardsFlow.Clear();
                selectedIndex = -1;
                HasMore = false;
                CurrentPage = 1;
            }

            if (page == 1)
                loadMoreButton.Alpha = 0;

            statusContainer.Alpha = 0;
            retryButton.Alpha = 0;
            signInButton.Alpha = 0;

            if (!api.IsLoggedIn)
            {
                spinner.Hide();

                LocalisableString loggedOutMessage = Mode.Value switch
                {
                    ListMode.Mine => OnlineBeatmapCollectionStrings.LoggedOutMine,
                    ListMode.Favourites => OnlineBeatmapCollectionStrings.LoggedOutFavourites,
                    ListMode.Subscribed => OnlineBeatmapCollectionStrings.LoggedOutSubscribed,
                    ListMode.Dynamic => OnlineBeatmapCollectionStrings.LoggedOutDynamic,
                    ListMode.Difficulty => OnlineBeatmapCollectionStrings.LoggedOutDifficulty,
                    _ => OnlineBeatmapCollectionStrings.LoggedOutBrowse,
                };

                showStatus(ListStatus.LoggedOut, loggedOutMessage, allowSignIn: true);
                return;
            }

            if (Mode.Value == ListMode.Dynamic)
            {
                fetchDynamicCollections(generation);
                return;
            }

            GetBeatmapCollectionListRequest? request = null;
            var sort = Sort.Value;
            string? ruleset = RulesetFilter.Value;
            double? minStars = MinStarsFilter.Value;
            double? maxStars = MaxStarsFilter.Value;
            var tags = selectedTags.Count > 0 ? selectedTags : null;

            switch (Mode.Value)
            {
                case ListMode.Browse:
                    request = new SearchBeatmapCollectionsRequest(searchBox?.Current.Value ?? string.Empty, page, sort, ruleset, minStars, maxStars, tags);
                    break;

                case ListMode.Mine:
                    request = new GetMyBeatmapCollectionsRequest(page, sort, ruleset, minStars, maxStars, tags, searchBox.Current.Value);
                    break;

                case ListMode.Favourites:
                    request = new GetFavouriteBeatmapCollectionsRequest(page, sort, ruleset, minStars, maxStars, tags);
                    break;

                case ListMode.Subscribed:
                    request = new GetSubscribedBeatmapCollectionsRequest(page, sort, ruleset, minStars, maxStars, tags);
                    break;

                case ListMode.Difficulty:
                    if (CurrentDifficulty == null)
                    {
                        spinner.Hide();
                        showStatus(ListStatus.NoDifficulty, OnlineBeatmapCollectionStrings.NoDifficultySelected);
                        return;
                    }

                    if (CurrentDifficulty.Id <= 0)
                    {
                        spinner.Hide();
                        showStatus(ListStatus.NotOnline, OnlineBeatmapCollectionStrings.LocalOnlyDifficulty);
                        return;
                    }

                    request = new GetBeatmapCollectionsForBeatmapRequest(CurrentDifficulty.Id, page, sort, ruleset, minStars, maxStars, tags);
                    break;
            }

            if (request == null)
                return;

            string tagsKey = APIBeatmapCollection.FormatTagQuery(tags);
            string cooldownKey = $@"{api.SessionIdentifier}:{api.LocalUser.Value.Id}:{Mode.Value}:{CurrentDifficulty?.Id ?? 0}:{page}:{sort}:{ruleset}:{minStars}:{maxStars}:{tagsKey}:{searchBox?.Current.Value ?? string.Empty}";

            if (!bypassCooldown && (api.State.Value == APIState.Failing || listCooldownTracker.IsInCooldown(cooldownKey, out _)))
            {
                spinner.Hide();

                if (collections.Count == 0)
                    showStatus(ListStatus.Failed, listRateLimited ? OnlineBeatmapCollectionStrings.ActionRateLimited : OnlineBeatmapCollectionStrings.LoadFailed, allowRetry: true);
                else
                    showLoadMoreFailed();

                return;
            }

            Status = ListStatus.Loading;

            if (page == 1)
                spinner.Show();
            else
            {
                loadMoreButton.Text = OnlineBeatmapCollectionStrings.LoadingMore;
                loadMoreButton.Enabled.Value = false;
            }

            activeListRequest = request;

            request.Success += response => Schedule(() =>
            {
                listCooldownTracker.RecordSuccess(cooldownKey);

                if (disposed || generation != requestGeneration)
                    return;

                spinner.Hide();
                Status = ListStatus.Loaded;
                CurrentPage = page;
                HasMore = response.HasMore;

                foreach (var item in response.Collections)
                {
                    if (collections.All(c => c.Id != item.Id))
                        collections.Add(item);
                }

                rebuildCards();
            });

            request.Failure += failure => Schedule(() =>
            {
                if (failure is not OperationCanceledException && APIRequestBackoff.IsRateLimitOrUpstreamFailure(request.ResponseStatusCode, failure))
                {
                    var statusCode = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, failure);
                    listCooldownTracker.RecordFailure(cooldownKey, statusCode, request.RetryAfter);
                }

                if (disposed || generation != requestGeneration)
                    return;

                spinner.Hide();

                listRateLimited = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, failure) == HttpStatusCode.TooManyRequests;

                if (request is GetBeatmapCollectionsForBeatmapRequest forBeatmap && forBeatmap.IsNotFound(failure))
                {
                    HasMore = false;
                    rebuildCards();
                    return;
                }

                if (collections.Count == 0)
                    showStatus(ListStatus.Failed, OnlineBeatmapCollectionStrings.DescribeFailure(request, failure, OnlineBeatmapCollectionStrings.LoadFailed), allowRetry: true);
                else
                {
                    Status = ListStatus.Loaded;
                    showLoadMoreFailed();
                }
            });

            api.Queue(request);
        }

        private void showLoadMoreFailed()
        {
            loadMoreButton.Text = listRateLimited ? ScosuCollectionsStrings.RetryShortly : ScosuCollectionsStrings.RetryLoadMore;
            loadMoreButton.Enabled.Value = true;
            loadMoreButton.Alpha = HasMore ? 1 : 0;
        }

        private void showLoadMore()
        {
            // A page may still be on its way (adding a favourite rebuilds the cards meanwhile).
            if (Status != ListStatus.Loading)
            {
                loadMoreButton.Text = OnlineBeatmapCollectionStrings.LoadMore;
                loadMoreButton.Enabled.Value = true;
            }

            loadMoreButton.Alpha = HasMore ? 1 : 0;
        }

        private void rebuildCards()
        {
            cards.Clear();
            cardsFlow.Clear();
            selectedIndex = -1;

            if (collections.Count == 0)
            {
                LocalisableString emptyText = Mode.Value switch
                {
                    ListMode.Browse => !string.IsNullOrWhiteSpace(searchBox?.Current.Value)
                        ? OnlineBeatmapCollectionStrings.EmptyBrowseSearch(searchBox.Current.Value.Trim())
                        : HasActiveFilters
                            ? OnlineBeatmapCollectionStrings.EmptyBrowseFiltered
                            : OnlineBeatmapCollectionStrings.EmptyBrowse,
                    ListMode.Mine => HasActiveFilters || !string.IsNullOrWhiteSpace(searchBox.Current.Value)
                        ? OnlineBeatmapCollectionStrings.EmptyFiltered
                        : OnlineBeatmapCollectionStrings.EmptyMine,
                    ListMode.Favourites => HasActiveFilters
                        ? OnlineBeatmapCollectionStrings.EmptyFiltered
                        : OnlineBeatmapCollectionStrings.EmptyFavourites,
                    ListMode.Subscribed => HasActiveFilters
                        ? OnlineBeatmapCollectionStrings.EmptyFiltered
                        : OnlineBeatmapCollectionStrings.EmptySubscribed,
                    ListMode.Difficulty => HasActiveFilters
                        ? OnlineBeatmapCollectionStrings.EmptyFiltered
                        : OnlineBeatmapCollectionStrings.EmptyDifficulty,
                    _ => OnlineBeatmapCollectionStrings.EmptyBrowse,
                };

                showStatus(ListStatus.Empty, emptyText);
                loadMoreButton.Alpha = 0;
                return;
            }

            Status = ListStatus.Loaded;
            statusContainer.Alpha = 0;

            int myId = api.IsLoggedIn ? api.LocalUser.Value.OnlineID : -1;

            foreach (var collection in collections)
            {
                int? installedCount = tryGetKnownInstalledCount(collection);
                var card = new DrawableOnlineCollectionCard(collection, api.IsLoggedIn && collection.OwnerId == myId, installedCount)
                {
                    Open = c => OpenCollection(c.Id),
                    CopyShareLink = c => CopyShareLink(c),
                    ToggleFavourite = api.IsLoggedIn ? ToggleFavourite : null,
                    RequestSelect = selectCard,
                };

                if (pendingFavouriteIds.Contains(collection.Id))
                    card.UpdateFavourite(collection.IsFavourite, collection.FavouriteCount, pending: true);

                cards.Add(card);
                cardsFlow.Add(card);
            }

            showLoadMore();
            selectIndex(0, scroll: false);
        }

        private int? tryGetKnownInstalledCount(APIBeatmapCollection collection)
        {
            if (collection.BeatmapCount <= 0)
                return null;

            if (!knownCollectionBeatmapIds.TryGetValue(collection.Id, out long[]? beatmapIds) || beatmapIds.Length != collection.BeatmapCount)
                return null;

            return findLocalIds(beatmapIds).Count;
        }

        public void ToggleFavourite(APIBeatmapCollection collection)
        {
            if (!api.IsLoggedIn || pendingFavouriteIds.Contains(collection.Id))
                return;

            bool previousFavourite = collection.IsFavourite;
            int previousCount = collection.FavouriteCount;
            bool nextFavourite = !previousFavourite;
            int nextCount = Math.Max(0, previousCount + (nextFavourite ? 1 : -1));
            int accountUserId = api.LocalUser.Value.OnlineID;

            pendingFavouriteIds.Add(collection.Id);
            applyFavouriteStateToList(collection.Id, nextFavourite, nextCount, pending: true);

            var request = new SetBeatmapCollectionFavouriteRequest(collection.Id, nextFavourite);
            request.Success += () => Schedule(() =>
            {
                pendingFavouriteIds.Remove(collection.Id);
                if (disposed || !api.IsLoggedIn || api.LocalUser.Value.OnlineID != accountUserId)
                    return;

                if (Mode.Value == ListMode.Favourites && !nextFavourite)
                {
                    collections.RemoveAll(c => c.Id == collection.Id);
                    rebuildCards();
                    return;
                }

                applyFavouriteStateToList(collection.Id, nextFavourite, nextCount, pending: false);
            });
            request.Failure += error => Schedule(() =>
            {
                pendingFavouriteIds.Remove(collection.Id);
                if (disposed || !api.IsLoggedIn || api.LocalUser.Value.OnlineID != accountUserId)
                    return;

                applyFavouriteStateToList(collection.Id, previousFavourite, previousCount, pending: false);
                showNotice(OnlineBeatmapCollectionStrings.DescribeFailure(request, error, OnlineCollectionDetailStrings.FavouriteFailed));
            });

            api.Queue(request);
        }

        private void applyFavouriteStateToList(long collectionId, bool isFavourite, int favouriteCount, bool pending)
        {
            foreach (var item in collections)
            {
                if (item.Id == collectionId)
                {
                    item.IsFavourite = isFavourite;
                    item.FavouriteCount = favouriteCount;
                }
            }

            foreach (var card in cards)
            {
                if (card.Collection.Id == collectionId)
                    card.UpdateFavourite(isFavourite, favouriteCount, pending);
            }
        }

        private void showStatus(ListStatus status, LocalisableString message, bool allowRetry = false, bool allowSignIn = false,
                                (LocalisableString text, Action action)? statusAction = null)
        {
            Status = status;
            statusText.Text = message;
            retryButton.Alpha = allowRetry ? 1 : 0;
            signInButton.Alpha = allowSignIn && loginOverlay != null ? 1 : 0;
            statusActionButton.Alpha = statusAction != null ? 1 : 0;

            if (statusAction is var (actionText, action))
            {
                statusActionButton.Text = actionText;
                statusActionButton.Action = action;
            }

            statusContainer.Alpha = 1;
        }

        #endregion

        #region Subviews (Detail, Editor, QuickAdd, BeatmapPicker, Delete)

        public void OpenCollection(long collectionId, APIBeatmapCollectionDetail? initialDetail = null)
        {
            if (!api.IsLoggedIn && initialDetail == null)
                return;

            closeModalSubView();
            closeDetailView(refreshIfMutated: false);
            detailMutated = false;

            if (initialDetail != null)
                knownCollectionBeatmapIds[initialDetail.Id] = initialDetail.Beatmaps.Select(b => b.Id).ToArray();

            var detailView = new OnlineCollectionDetailView(collectionId, CurrentDifficulty, findLocalIds, initialDetail)
            {
                Back = closeDetailView,
                Navigate = Navigate,
                CopyShareLink = c => CopyShareLink(c),
                EditRequested = OpenEditEditor,
                AddBeatmapsRequested = OpenBeatmapPicker,
                DeleteRequested = RequestDelete,
                DetailChanged = onDetailChanged,
                LibraryRequested = hasLibraryView ? d => OpenLibrary(d) : null,
            };

            showDetailView(detailView);
        }

        private void showDetailView(OnlineCollectionDetailView detailView)
        {
            activeDetailView = detailView;
            detailContainer.Clear();
            detailContainer.Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = colourProvider.Background5,
            });
            detailContainer.Add(detailView);
            detailContainer.FadeIn(150, Easing.OutQuint);
        }

        public void OpenCreateEditor(APIBeatmapCollectionBeatmap? initialBeatmap = null)
        {
            if (!api.IsLoggedIn)
                return;

            OnlineCollectionEditor editor = null!;
            editor = new OnlineCollectionEditor(existing: null, initialBeatmap: initialBeatmap)
            {
                Saved = created =>
                {
                    closeModalSubView();
                    upsertSummaryInList(created);
                    OpenCollection(created.Id, created);
                },
                Cancel = closeModalSubView,
            };

            showModalSubView(editor);
            editor.FocusName();
        }

        public void OpenEditEditor(APIBeatmapCollectionDetail detail)
        {
            if (!api.IsLoggedIn || detail.OwnerId != api.LocalUser.Value.OnlineID)
                return;

            OnlineCollectionEditor editor = null!;
            editor = new OnlineCollectionEditor(existing: detail)
            {
                Saved = updated =>
                {
                    closeModalSubView();
                    activeDetailView?.ApplyUpdatedDetail(updated);
                    upsertSummaryInList(updated);
                },
                Cancel = closeModalSubView,
            };

            showModalSubView(editor);
            editor.FocusName();
        }

        public void OpenQuickAdd(APIBeatmapCollectionBeatmap beatmap)
        {
            if (!api.IsLoggedIn || beatmap.Id <= 0)
                return;

            var quickAdd = new OnlineCollectionQuickAddView(beatmap)
            {
                CreateNewRequested = b => OpenCreateEditor(b),
                BeatmapAddedToCollection = _ => Refresh(),
                Close = closeModalSubView,
            };

            showModalSubView(quickAdd);
        }

        public void OpenBeatmapPicker(APIBeatmapCollectionDetail detail)
        {
            if (!api.IsLoggedIn || detail.OwnerId != api.LocalUser.Value.OnlineID)
                return;

            var picker = new OnlineCollectionBeatmapPicker(detail)
            {
                BeatmapAdded = beatmap => activeDetailView?.ApplyBeatmapAdded(beatmap),
                Close = closeModalSubView,
            };

            showModalSubView(picker);
            picker.FocusSearch();
        }

        public void OpenDynamicCollection(APIDynamicCollection? existing = null)
        {
            if (!api.IsLoggedIn)
                return;

            if (existing == null)
            {
                openDynamicEditor(null, null);
                return;
            }

            closeModalSubView();
            closeDetailView(refreshIfMutated: false);
            detailMutated = false;

            OnlineCollectionDetailView view = null!;
            view = new OnlineCollectionDetailView(existing, findLocalIds)
            {
                Back = closeDetailView,
                Navigate = Navigate,
                EditRulesRequested = source => openDynamicEditor(source.DynamicCollection, source),
                FrozenToStatic = created =>
                {
                    if (activeDetailView == view)
                        OpenCollection(created.Id, created);
                },
                DetailChanged = detail =>
                {
                    if (activeDetailView != view || view.DynamicCollection is not { } current)
                        return;

                    dynamicCardResults[detail.Id] = (current.UpdatedAt, detail.BeatmapCount, detail.CoverBeatmapSetId);
                    if (Mode.Value == ListMode.Dynamic)
                        rebuildDynamicCards();
                },
            };

            showDetailView(view);
        }

        private void openDynamicEditor(APIDynamicCollection? existing, OnlineCollectionDetailView? source)
        {
            OnlineDynamicCollectionView view = null!;
            view = new OnlineDynamicCollectionView(existing, source?.DynamicEvaluation)
            {
                Back = closeModalSubView,
                Saved = updated =>
                {
                    if (activeModalSubView != view)
                        return;

                    closeModalSubView();
                    dynamicCardResults.Remove(updated.Id);

                    if (source != null && activeDetailView == source)
                    {
                        int index = dynamicCollections.FindIndex(c => c.Id == updated.Id);
                        if (index >= 0)
                            dynamicCollections[index] = updated;

                        if (Mode.Value == ListMode.Dynamic)
                            rebuildDynamicCards();
                        source.ApplyUpdatedRules(updated);
                    }
                    else if (Mode.Value == ListMode.Dynamic)
                        Refresh(bypassCooldown: true);
                },
                Deleted = id =>
                {
                    if (activeModalSubView != view)
                        return;

                    closeModalSubView();
                    if (activeDetailView == source)
                        closeDetailView(refreshIfMutated: false);
                    dynamicCardResults.Remove(id);
                    if (Mode.Value == ListMode.Dynamic)
                        Refresh(bypassCooldown: true);
                },
                FrozenToStatic = created =>
                {
                    if (activeModalSubView == view)
                        OpenCollection(created.Id, created);
                },
                Navigate = Navigate,
            };

            showModalSubView(view);
        }

        public void OpenLibrary(APIBeatmapCollectionDetail? detail = null)
        {
            Action onRefresh = () =>
            {
                if (activeDetailView != null)
                    activeDetailView.Fetch();
                Refresh(bypassCooldown: true);
            };

            Drawable view = LibraryViewFactory != null
                ? LibraryViewFactory(detail, closeModalSubView, onRefresh)
                : new OnlineCollectionLibraryView(detail, closeModalSubView, onRefresh);

            showModalSubView(view);
        }

        private void fetchDynamicCollections(int generation)
        {
            Status = ListStatus.Loading;
            spinner.Show();

            var req = new GetDynamicCollectionsRequest();
            activeDynamicRequest = req;
            dynamicListLoaded = false;
            updateDynamicToolbar();

            req.Success += res => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                spinner.Hide();
                dynamicCollections.Clear();
                dynamicCollections.AddRange(res.DynamicCollections);
                dynamicListLoaded = true;
                foreach (long id in dynamicCardResults.Keys.Where(id => dynamicCollections.All(c => c.Id != id)).ToArray())
                    dynamicCardResults.Remove(id);

                rebuildDynamicCards();
            });

            req.Failure += error => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                spinner.Hide();
                showStatus(ListStatus.Failed, OnlineBeatmapCollectionStrings.DescribeFailure(req, error, OnlineBeatmapCollectionStrings.LoadFailed), allowRetry: true);
            });

            api.Queue(req);
        }

        private void rebuildDynamicCards()
        {
            long? selectedId = SelectedCard?.Collection.Id;
            cards.Clear();
            cardsFlow.Clear();
            selectedIndex = -1;

            // Counts only for collections whose rules haven't changed since they were opened.
            var evaluatedCounts = dynamicCardResults.Where(r => dynamicCollections.Any(c => c.Id == r.Key && c.UpdatedAt == r.Value.updatedAt))
                                                    .ToDictionary(r => r.Key, r => r.Value.count);

            visibleDynamicCollections = DynamicCollectionListFilter.Apply(dynamicCollections, DynamicFilter, evaluatedCounts);
            updateDynamicToolbar();

            if (dynamicCollections.Count == 0)
            {
                showStatus(ListStatus.Empty, OnlineBeatmapCollectionStrings.EmptyDynamic,
                    statusAction: api.IsLoggedIn ? (ScosuCollectionsStrings.NewDynamicCollection, () => OpenDynamicCollection(null)) : null);
                return;
            }

            if (visibleDynamicCollections.Count == 0)
            {
                showStatus(ListStatus.Empty, ScosuCollectionsStrings.NoDynamicMatches, statusAction: (ScosuCollectionsStrings.ClearDynamicFilters, ClearDynamicFilters));
                return;
            }

            Status = ListStatus.Loaded;
            statusContainer.Alpha = 0;

            var now = clock();

            foreach (var dynamicCollection in visibleDynamicCollections)
            {
                bool hasEvaluation = dynamicCardResults.TryGetValue(dynamicCollection.Id, out var result)
                                     && result.updatedAt == dynamicCollection.UpdatedAt;
                var card = new DrawableOnlineCollectionCard(new APIBeatmapCollection
                {
                    Id = dynamicCollection.Id,
                    Name = dynamicCollection.Name,
                    Description = OnlineDynamicCollectionView.FormatRulesSummary(dynamicCollection.Rules),
                    BeatmapCount = hasEvaluation ? result.count : 0,
                    CoverBeatmapSetId = hasEvaluation ? result.coverId : 0,
                    AccentColour = OnlineDynamicCollectionView.AccentColour,
                }, isOwn: true)
                {
                    IsDynamic = true,
                    HasEvaluatedCount = hasEvaluation,
                    RuleChips = DynamicCollectionListFilter.ExtractRuleChips(dynamicCollection.Rules),
                    UpdatedText = DynamicCollectionListFilter.FormatRelativeUpdatedTime(dynamicCollection.UpdatedAt ?? dynamicCollection.CreatedAt, now),
                    EditRules = _ => openDynamicEditor(dynamicCollection, null),
                    Open = _ => OpenDynamicCollection(dynamicCollection),
                    RequestSelect = selectCard,
                };

                cards.Add(card);
                cardsFlow.Add(card);
            }

            selectIndex(Math.Max(cards.FindIndex(c => c.Collection.Id == selectedId), 0), scroll: false);
        }

        public void RequestDelete(APIBeatmapCollectionDetail detail)
        {
            if (!api.IsLoggedIn || detail.OwnerId != api.LocalUser.Value.OnlineID)
                return;

            if (dialogOverlay != null)
                dialogOverlay.Push(new OnlineCollectionDeleteDialog(detail.Name, () => performDelete(detail.Id)));
            else
                performDelete(detail.Id);
        }

        private void performDelete(long collectionId)
        {
            if (!pendingDeleteIds.Add(collectionId))
                return;

            var request = new DeleteBeatmapCollectionRequest(collectionId);
            request.Success += () => Schedule(() =>
            {
                pendingDeleteIds.Remove(collectionId);
                if (disposed)
                    return;

                closeAllSubViews();
                collections.RemoveAll(c => c.Id == collectionId);
                rebuildCards();
            });
            request.Failure += error => Schedule(() =>
            {
                pendingDeleteIds.Remove(collectionId);
                if (disposed)
                    return;

                var message = OnlineBeatmapCollectionStrings.DescribeFailure(request, error, ScosuCollectionsStrings.DeleteFailed);

                if (activeDetailView is { IsDynamic: false } && activeDetailView.CollectionId == collectionId)
                    activeDetailView.ShowError(message);
                else
                    showNotice(message);
            });
            api.Queue(request);
        }

        private void onDetailChanged(APIBeatmapCollectionDetail detail)
        {
            detailMutated = true;
            knownCollectionBeatmapIds[detail.Id] = detail.Beatmaps.Select(b => b.Id).ToArray();
            upsertSummaryInList(detail);
        }

        private void upsertSummaryInList(APIBeatmapCollectionDetail detail)
        {
            int idx = collections.FindIndex(c => c.Id == detail.Id);
            var summary = detail.CopySummary();

            if (idx >= 0)
            {
                if ((Mode.Value == ListMode.Browse && !summary.IsPublic)
                    || (Mode.Value == ListMode.Favourites && !summary.IsFavourite))
                    collections.RemoveAt(idx);
                else
                    collections[idx] = summary;

                rebuildCards();
            }
            else if (Mode.Value == ListMode.Mine
                     || (Mode.Value == ListMode.Browse && summary.IsPublic)
                     || (Mode.Value == ListMode.Favourites && summary.IsFavourite))
            {
                collections.Insert(0, summary);
                rebuildCards();
            }
        }

        private void showModalSubView(Drawable view)
        {
            activeModalSubView = view;
            modalSubViewContainer.Clear();
            modalSubViewContainer.Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = colourProvider.Background5,
            });
            modalSubViewContainer.Add(view);
            modalSubViewContainer.FadeIn(150, Easing.OutQuint);
        }

        private void closeModalSubView()
        {
            activeModalSubView = null;
            var removed = modalSubViewContainer.Children.ToArray();
            modalSubViewContainer.Clear(false);
            modalSubViewContainer.Alpha = 0;

            if (removed.Length > 0)
            {
                Schedule(() =>
                {
                    foreach (var d in removed)
                        d.Dispose();
                });
            }
        }

        private void closeDetailView() => closeDetailView(refreshIfMutated: true);

        private void closeDetailView(bool refreshIfMutated)
        {
            var closingDetail = activeDetailView?.IsDynamic == false ? activeDetailView.Detail : null;
            bool cachedInstalledUpdated = false;

            if (closingDetail != null && api.IsLoggedIn)
            {
                long[] ids = closingDetail.Beatmaps.Select(b => b.Id).ToArray();
                cachedInstalledUpdated = !knownCollectionBeatmapIds.TryGetValue(closingDetail.Id, out long[]? prev) || !prev.SequenceEqual(ids);
                knownCollectionBeatmapIds[closingDetail.Id] = ids;
            }

            activeDetailView = null;
            var removed = detailContainer.Children.ToArray();
            detailContainer.Clear(false);
            detailContainer.Alpha = 0;

            if (removed.Length > 0)
            {
                Schedule(() =>
                {
                    foreach (var d in removed)
                        d.Dispose();
                });
            }

            if (refreshIfMutated && detailMutated)
            {
                detailMutated = false;

                if (State.Value == Visibility.Visible && api.IsLoggedIn)
                {
                    Refresh();
                    // Subscribing or catching up in there changes the count.
                    fetchUpdatesBadge();
                }
            }
            else if (refreshIfMutated && cachedInstalledUpdated && collections.Count > 0)
            {
                rebuildCards();
            }
        }

        private void closeAllSubViews()
        {
            closeModalSubView();
            closeDetailView(refreshIfMutated: false);
            detailMutated = false;
        }

        #endregion

        #region Navigation and sharing

        /// <summary>
        /// Opens the exact difficulty in song select if installed locally, or opens the beatmap overlay download path otherwise.
        /// </summary>
        public void Navigate(APIBeatmapCollectionBeatmap beatmap)
        {
            var localSet = realm.Run(r => r.All<BeatmapInfo>()
                                           .Filter($@"{nameof(BeatmapInfo.OnlineID)} == $0 AND {nameof(BeatmapInfo.Hidden)} == false AND {nameof(BeatmapInfo.BeatmapSet)}.{nameof(BeatmapSetInfo.DeletePending)} == false", beatmap.Id)
                                           .AsEnumerable()
                                           .Select(b => b.BeatmapSet?.Detach())
                                           .FirstOrDefault(s => s != null));

            Hide();

            if (localSet != null)
                game?.PresentBeatmap(localSet, b => b.OnlineID == beatmap.Id);
            else
                beatmapSetOverlay?.FetchAndShowBeatmap((int)beatmap.Id);
        }

        /// <summary>
        /// Copies the website share link for a public collection (<c>/beatmap-collections/{id}</c>).
        /// Private collections are never shareable.
        /// </summary>
        public bool CopyShareLink(APIBeatmapCollection collection)
        {
            if (!collection.IsPublic)
                return false;

            string url = GetShareUrl(api, collection.Id);
            LastCopiedShareUrl = url;

            if (game != null)
                game.CopyToClipboard(url);
            else
                clipboard?.SetText(url);

            return true;
        }

        private HashSet<long> findLocalIds(long[] ids)
        {
            if (ids.Length == 0)
                return new HashSet<long>();

            return realm.Run(r => r.All<BeatmapInfo>()
                                   .Filter(string.Join(@" OR ", ids.Select(id => $@"({nameof(BeatmapInfo.OnlineID)} == {id})")))
                                   .AsEnumerable()
                                   .Where(b => !b.Hidden && b.BeatmapSet?.DeletePending == false)
                                   .Select(b => (long)b.OnlineID)
                                   .ToHashSet());
        }

        #endregion

        #region Keyboard navigation

        private void selectCard(DrawableOnlineCollectionCard card)
        {
            int idx = cards.IndexOf(card);
            if (idx >= 0)
                selectIndex(idx, scroll: false);
        }

        private void selectIndex(int index, bool scroll)
        {
            if (cards.Count == 0)
            {
                selectedIndex = -1;
                return;
            }

            index = Math.Clamp(index, 0, cards.Count - 1);

            if (selectedIndex >= 0 && selectedIndex < cards.Count)
                cards[selectedIndex].Selected.Value = false;

            selectedIndex = index;
            cards[selectedIndex].Selected.Value = true;

            if (scroll)
                listScroll.ScrollIntoView(cards[selectedIndex]);
        }

        public override bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (e.Action == GlobalAction.Back)
            {
                if (modalSubViewContainer.Alpha > 0)
                {
                    closeModalSubView();
                    return true;
                }

                if (activeDetailView != null)
                {
                    if (activeDetailView.OpenFlyout != null)
                        activeDetailView.CloseFlyout();
                    else
                        closeDetailView();

                    return true;
                }

                Hide();
                return true;
            }

            return base.OnPressed(e);
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (modalSubViewContainer.Alpha > 0 || activeDetailView != null)
                return base.OnKeyDown(e);

            switch (e.Key)
            {
                case Key.Up:
                    if (cards.Count > 0)
                    {
                        selectIndex(selectedIndex <= 0 ? cards.Count - 1 : selectedIndex - 1, scroll: true);
                        return true;
                    }

                    break;

                case Key.Down:
                    if (cards.Count > 0)
                    {
                        selectIndex(selectedIndex >= cards.Count - 1 ? 0 : selectedIndex + 1, scroll: true);
                        return true;
                    }

                    break;

                case Key.Enter:
                case Key.KeypadEnter:
                    if (SelectedCard != null)
                    {
                        SelectedCard.Open?.Invoke(SelectedCard.Collection);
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
            searchDebounce?.Cancel();
            starRangeDebounce?.Cancel();
            activeListRequest?.Cancel();
            activeDynamicRequest?.Cancel();
            base.Dispose(isDisposing);
        }

        private partial class UpdatesBadge : OsuSpriteText, IHasTooltip
        {
            public LocalisableString TooltipText { get; set; }
        }

        private partial class FilterChipButton : OsuClickableContainer, IHasTooltip
        {
            private readonly OverlayColourProvider colourProvider;
            private readonly LocalisableString label;
            private readonly Drawable? icon;
            private readonly LocalisableString tooltip;

            private Box background = null!;
            private Box hoverLayer = null!;
            private OsuSpriteText? textDrawable;
            private bool active;

            public override LocalisableString TooltipText => tooltip;

            public bool Active
            {
                get => active;
                set
                {
                    if (active == value)
                        return;

                    active = value;
                    if (IsLoaded)
                        updateAppearance();
                }
            }

            public FilterChipButton(OverlayColourProvider colourProvider, LocalisableString label = default, Drawable? icon = null, LocalisableString tooltip = default)
            {
                this.colourProvider = colourProvider;
                this.label = label;
                this.icon = icon;
                this.tooltip = tooltip;

                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;
                AutoSizeAxes = Axes.X;
                Height = 24;
                Masking = true;
                CornerRadius = 12;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                var contentFlow = new FillFlowContainer
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4, 0),
                    Padding = new MarginPadding { Horizontal = icon != null && label == default ? 7 : 9 },
                };

                if (icon != null)
                {
                    icon.Anchor = Anchor.CentreLeft;
                    icon.Origin = Anchor.CentreLeft;
                    contentFlow.Add(icon);
                }

                if (label != default)
                {
                    contentFlow.Add(textDrawable = new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = label,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                    });
                }

                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    hoverLayer = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White,
                        Alpha = 0,
                    },
                    contentFlow,
                };

                updateAppearance();
            }

            private void updateAppearance()
            {
                background.Colour = active ? colourProvider.Colour3 : colourProvider.Background4;
                var fg = active ? Color4.White : colourProvider.Content2;

                if (textDrawable != null)
                    textDrawable.Colour = fg;

                if (icon != null)
                    icon.Colour = fg;
            }

            protected override bool OnHover(HoverEvent e)
            {
                hoverLayer.FadeTo(0.08f, 120, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                hoverLayer.FadeOut(120, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }

        private partial class CompactFilterTextBox : OsuTextBox
        {
            private readonly OverlayColourProvider colourProvider;

            public CompactFilterTextBox(OverlayColourProvider colourProvider)
            {
                this.colourProvider = colourProvider;
                CornerRadius = 6;
                LengthLimit = 6;
                FontSize = 12;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                BackgroundUnfocused = colourProvider.Background4;
                BackgroundFocused = colourProvider.Background3;
                Placeholder.Font = OsuFont.GetFont(size: 11);
                Placeholder.Colour = colourProvider.Content2.Opacity(0.75f);
            }
        }
    }
}
