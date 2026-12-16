// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Development;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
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
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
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
        private OsuColour colours { get; set; } = null!;

        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private bool wasLoggedIn;
        private int lastUserId = -1;

        private readonly List<APIBeatmapCollection> collections = new List<APIBeatmapCollection>();
        private readonly List<DrawableOnlineCollectionCard> cards = new List<DrawableOnlineCollectionCard>();

        private Container mainPanel = null!;
        private OsuSpriteText difficultyContextText = null!;
        private FillFlowContainer topActionsFlow = null!;
        private Container searchBarContainer = null!;
        private BasicSearchTextBox searchBox = null!;
        private OsuScrollContainer listScroll = null!;
        private FillFlowContainer cardsFlow = null!;
        private RoundedButton loadMoreButton = null!;
        private LoadingSpinner spinner = null!;
        private Container statusContainer = null!;
        private OsuSpriteText statusText = null!;
        private RoundedButton retryButton = null!;
        private RoundedButton signInButton = null!;
        private Container detailContainer = null!;
        private Container modalSubViewContainer = null!;

        private OnlineCollectionDetailView? activeDetailView;
        private Drawable? activeModalSubView;
        private GetBeatmapCollectionListRequest? activeListRequest;
        private ScheduledDelegate? searchDebounce;
        private int requestGeneration;
        private int selectedIndex = -1;
        private bool suppressSearchFetch;
        private bool disposed;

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
        };

        [BackgroundDependencyLoader]
        private void load()
        {
            RelativeSizeAxes = Axes.Both;

            Child = mainPanel = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                Size = new Vector2(0.84f, 0.86f),
                Masking = true,
                CornerRadius = 10,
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
                                createNavigationBar(),
                            },
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Children = new Drawable[]
                                    {
                                        createListBody(),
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

        private Drawable createHeader() => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background6,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = 24, Vertical = 16 },
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 3),
                            Children = new Drawable[]
                            {
                                new FillFlowContainer
                                {
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(8, 0),
                                    Children = new Drawable[]
                                    {
                                        new SpriteIcon
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Size = new Vector2(18),
                                            Icon = FontAwesome.Solid.LayerGroup,
                                            Colour = colourProvider.Highlight1,
                                        },
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Text = OnlineBeatmapCollectionStrings.Title,
                                            Font = OsuFont.GetFont(size: 22, weight: FontWeight.SemiBold),
                                            Colour = Color4.White,
                                        },
                                    },
                                },
                                new OsuSpriteText
                                {
                                    Text = OnlineBeatmapCollectionStrings.Subtitle,
                                    Font = OsuFont.GetFont(size: 12),
                                    Colour = colourProvider.Content2,
                                },
                                difficultyContextText = new TruncatingSpriteText
                                {
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Highlight1,
                                    MaxWidth = 620,
                                    Alpha = 0,
                                },
                            },
                        },
                        new IconButton
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            Icon = FontAwesome.Solid.Times,
                            Action = Hide,
                        },
                    },
                },
            },
        };

        private Drawable createNavigationBar() => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background4,
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 8),
                    Padding = new MarginPadding { Horizontal = 24, Vertical = 10 },
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 32,
                            Children = new Drawable[]
                            {
                                new OsuTabControl<ListMode>
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    RelativeSizeAxes = Axes.Y,
                                    Width = 420,
                                    Current = Mode,
                                },
                                topActionsFlow = new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(8, 0),
                                },
                            },
                        },
                        searchBarContainer = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 34,
                            Masking = true,
                            Child = searchBox = new BasicSearchTextBox
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 34,
                                PlaceholderText = OnlineBeatmapCollectionStrings.SearchPlaceholder,
                            },
                        },
                    },
                },
            },
        };

        private Drawable createListBody() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Children = new Drawable[]
            {
                listScroll = new OsuScrollContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = 24, Vertical = 14 },
                    Child = new FillFlowContainer
                    {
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
                                Spacing = new Vector2(0, 8),
                            },
                            loadMoreButton = new RoundedButton
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Width = 160,
                                Height = 32,
                                Text = OnlineBeatmapCollectionStrings.LoadMore,
                                Alpha = 0,
                                Action = LoadMore,
                            },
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
                                Action = () => Refresh(),
                            },
                            signInButton = new RoundedButton
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Width = 120,
                                Height = 32,
                                Text = OnlineBeatmapCollectionStrings.SignIn,
                                BackgroundColour = colours.PurpleDark,
                                Alpha = 0,
                                Action = () => loginOverlay?.Show(),
                            },
                        },
                    },
                },
            },
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Mode.BindValueChanged(e =>
            {
                closeAllSubViews();
                updateSearchBarVisibility();
                updateTopActions();

                if (State.Value == Visibility.Visible)
                    Refresh();
            }, true);

            searchBox.Current.BindValueChanged(_ =>
            {
                if (suppressSearchFetch || Mode.Value != ListMode.Browse || State.Value != Visibility.Visible)
                    return;

                searchDebounce?.Cancel();
                searchDebounce = Scheduler.AddDelayed(() => Refresh(), search_debounce_ms);
            });

            searchBox.OnCommit += (_, _) =>
            {
                if (Mode.Value == ListMode.Browse && State.Value == Visibility.Visible)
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
                requestGeneration++;
                collections.Clear();
                cards.Clear();
                cardsFlow.Clear();
                selectedIndex = -1;
                HasMore = false;
                CurrentPage = 1;
                loadMoreButton.Alpha = 0;
                closeAllSubViews();

                if (!isLoggedIn && State.Value != Visibility.Visible)
                    Status = ListStatus.LoggedOut;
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
        }

        protected override void PopOut()
        {
            base.PopOut();

            searchDebounce?.Cancel();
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

            if (immediate && Mode.Value == ListMode.Browse && State.Value == Visibility.Visible)
            {
                searchDebounce?.Cancel();
                Refresh();
            }
        }

        private void setCurrentDifficulty(BeatmapInfo? beatmap)
        {
            CurrentDifficulty = beatmap != null ? FromBeatmapInfo(beatmap) : null;
            updateDifficultyContext();
            updateTopActions();
        }

        private void updateDifficultyContext()
        {
            if (difficultyContextText == null)
                return;

            if (CurrentDifficulty != null)
            {
                difficultyContextText.Text = OnlineBeatmapCollectionStrings.CurrentDifficultyContext(CurrentDifficulty.ToString());
                difficultyContextText.Alpha = 1;
            }
            else
            {
                difficultyContextText.Alpha = 0;
            }
        }

        private void updateSearchBarVisibility()
        {
            if (searchBarContainer == null)
                return;

            searchBarContainer.Alpha = Mode.Value == ListMode.Browse ? 1 : 0;
            searchBarContainer.Height = Mode.Value == ListMode.Browse ? 34 : 0;
        }

        private void updateTopActions()
        {
            if (topActionsFlow == null)
                return;

            topActionsFlow.Clear();

            if (!api.IsLoggedIn)
                return;

            if (CurrentDifficulty != null && CurrentDifficulty.Id > 0)
            {
                topActionsFlow.Add(new RoundedButton
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Width = 172,
                    Height = 30,
                    Text = OnlineBeatmapCollectionStrings.AddCurrentDifficulty,
                    BackgroundColour = colours.PurpleDark,
                    Action = () => OpenQuickAdd(CurrentDifficulty),
                });
            }

            topActionsFlow.Add(new RoundedButton
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Width = 132,
                Height = 30,
                Text = OnlineBeatmapCollectionStrings.CreateNew,
                BackgroundColour = colours.Green3,
                Action = () => OpenCreateEditor(CurrentDifficulty != null && CurrentDifficulty.Id > 0 ? CurrentDifficulty : null),
            });
        }

        #endregion

        #region Fetching and pagination

        public void Refresh()
        {
            fetchPage(1);
        }

        public void LoadMore()
        {
            if (!HasMore || Status == ListStatus.Loading)
                return;

            fetchPage(CurrentPage + 1);
        }

        private void fetchPage(int page)
        {
            activeListRequest?.Cancel();
            searchDebounce?.Cancel();
            int generation = ++requestGeneration;

            if (page == 1)
            {
                collections.Clear();
                cards.Clear();
                cardsFlow.Clear();
                selectedIndex = -1;
                HasMore = false;
                CurrentPage = 1;
            }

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
                    ListMode.Difficulty => OnlineBeatmapCollectionStrings.LoggedOutDifficulty,
                    _ => OnlineBeatmapCollectionStrings.LoggedOutBrowse,
                };

                showStatus(ListStatus.LoggedOut, loggedOutMessage, allowSignIn: true);
                return;
            }

            GetBeatmapCollectionListRequest? request = null;

            switch (Mode.Value)
            {
                case ListMode.Browse:
                    request = new SearchBeatmapCollectionsRequest(searchBox?.Current.Value ?? string.Empty, page);
                    break;

                case ListMode.Mine:
                    request = new GetMyBeatmapCollectionsRequest(page);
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

                    request = new GetBeatmapCollectionsForBeatmapRequest(CurrentDifficulty.Id, page);
                    break;
            }

            if (request == null)
                return;

            Status = ListStatus.Loading;
            if (page == 1)
                spinner.Show();

            activeListRequest = request;

            request.Success += response => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                spinner.Hide();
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
                if (disposed || generation != requestGeneration)
                    return;

                spinner.Hide();

                if (request is GetBeatmapCollectionsForBeatmapRequest forBeatmap && forBeatmap.IsNotFound(failure))
                {
                    HasMore = false;
                    rebuildCards();
                    return;
                }

                if (collections.Count == 0)
                    showStatus(ListStatus.Failed, OnlineBeatmapCollectionStrings.LoadFailed, allowRetry: true);
                else
                    loadMoreButton.Alpha = HasMore ? 1 : 0;
            });

            api.Queue(request);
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
                    ListMode.Browse => string.IsNullOrWhiteSpace(searchBox?.Current.Value)
                        ? OnlineBeatmapCollectionStrings.EmptyBrowse
                        : OnlineBeatmapCollectionStrings.EmptyBrowseSearch(searchBox.Current.Value.Trim()),
                    ListMode.Mine => OnlineBeatmapCollectionStrings.EmptyMine,
                    ListMode.Difficulty => OnlineBeatmapCollectionStrings.EmptyDifficulty,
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
                var card = new DrawableOnlineCollectionCard(collection, api.IsLoggedIn && collection.OwnerId == myId)
                {
                    Open = c => OpenCollection(c.Id),
                    CopyShareLink = c => CopyShareLink(c),
                    RequestSelect = selectCard,
                };

                cards.Add(card);
                cardsFlow.Add(card);
            }

            loadMoreButton.Alpha = HasMore ? 1 : 0;
            selectIndex(0, scroll: false);
        }

        private void showStatus(ListStatus status, LocalisableString message, bool allowRetry = false, bool allowSignIn = false)
        {
            Status = status;
            statusText.Text = message;
            retryButton.Alpha = allowRetry ? 1 : 0;
            signInButton.Alpha = allowSignIn && loginOverlay != null ? 1 : 0;
            statusContainer.Alpha = 1;
        }

        #endregion

        #region Subviews (Detail, Editor, QuickAdd, BeatmapPicker, Delete)

        public void OpenCollection(long collectionId, APIBeatmapCollectionDetail? initialDetail = null)
        {
            if (!api.IsLoggedIn && initialDetail == null)
                return;

            closeModalSubView();
            closeDetailView();

            var detailView = new OnlineCollectionDetailView(collectionId, CurrentDifficulty, findLocalIds, initialDetail)
            {
                Back = closeDetailView,
                Navigate = Navigate,
                CopyShareLink = c => CopyShareLink(c),
                EditRequested = OpenEditEditor,
                AddBeatmapsRequested = OpenBeatmapPicker,
                DeleteRequested = RequestDelete,
                DetailChanged = onDetailChanged,
            };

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
            var request = new DeleteBeatmapCollectionRequest(collectionId);
            request.Success += () => Schedule(() =>
            {
                if (disposed)
                    return;

                closeAllSubViews();
                collections.RemoveAll(c => c.Id == collectionId);
                rebuildCards();
            });
            api.Queue(request);
        }

        private void onDetailChanged(APIBeatmapCollectionDetail detail)
        {
            upsertSummaryInList(detail);
        }

        private void upsertSummaryInList(APIBeatmapCollectionDetail detail)
        {
            int idx = collections.FindIndex(c => c.Id == detail.Id);
            var summary = detail.CopySummary();

            if (idx >= 0)
            {
                if (Mode.Value == ListMode.Browse && !summary.IsPublic)
                    collections.RemoveAt(idx);
                else
                    collections[idx] = summary;

                rebuildCards();
            }
            else if (Mode.Value == ListMode.Mine || (Mode.Value == ListMode.Browse && summary.IsPublic))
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

        private void closeDetailView()
        {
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
        }

        private void closeAllSubViews()
        {
            closeModalSubView();
            closeDetailView();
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
                        OpenCollection(SelectedCard.Collection.Id);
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
            activeListRequest?.Cancel();
            base.Dispose(isDisposing);
        }
    }
}
