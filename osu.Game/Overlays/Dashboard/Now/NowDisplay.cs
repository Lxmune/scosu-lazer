// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Framework.Threading;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Online.Rooms;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.OnlinePlay.Lounge.Components;
using osu.Game.Screens.OnlinePlay.Multiplayer;
using osu.Game.Users;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Dashboard.Now
{
    /// <summary>
    /// scosu: the dashboard's "now" tab. One grid of what can be joined, watched or played right now (open rooms, players playing,
    /// the daily challenge and the current event), easiest to join first; beside it the local user's ladder and their week among friends.
    /// It fills the overlay below its header without scrolling (down to 1920x1080 and alike): cards that don't fit go to further pages.
    /// </summary>
    public partial class NowDisplay : CompositeDrawable
    {
        private const float min_card_width = 230;
        private const float spacing = 14;
        private const float side_width = 310;
        private const float search_height = 34;
        private const float top_padding = 16;
        private const float bottom_padding = 16;

        private static readonly TimeSpan rooms_interval = TimeSpan.FromSeconds(30);

        public IBindable<bool> Loading => loading;
        private readonly BindableBool loading = new BindableBool(true);

        /// <summary>
        /// The state of the <see cref="DashboardOverlay"/>: presence and rooms are only kept up to date while it is <see cref="Visibility.Visible"/>.
        /// </summary>
        public readonly Bindable<Visibility> OverlayState = new Bindable<Visibility>(Visibility.Visible);

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private MetadataClient metadataClient { get; set; } = null!;

        // Own lookups, as the currently online list has (see RealtimeUserList): made through this overlay's API.
        [Cached(typeof(UserLookupCache))]
        private readonly UserLookupCache users = new UserLookupCache();

        [Cached(typeof(BeatmapLookupCache))]
        private readonly BeatmapLookupCache beatmapCache = new BeatmapLookupCache();

        [Resolved]
        private ScosuEventProvider? eventProvider { get; set; }

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuGame? game { get; set; }

        private readonly IBindable<bool> isConnected = new Bindable<bool>();
        private readonly IBindableDictionary<int, UserPresence> presences = new BindableDictionary<int, UserPresence>();
        private readonly IBindableDictionary<int, UserPresence> friendPresences = new BindableDictionary<int, UserPresence>();
        private readonly IBindable<DailyChallengeInfo?> dailyChallenge = new Bindable<DailyChallengeInfo?>();
        private readonly IBindable<APIScosuEvent?> currentEvent = new Bindable<APIScosuEvent?>();
        private readonly Bindable<NowCardKind?> kindFilter = new Bindable<NowCardKind?>();

        private BasicSearchTextBox searchBox = null!;
        private FillFlowContainer<NowCard> grid = null!;
        private Container gridArea = null!;
        private FillFlowContainer side = null!;
        private Container empty = null!;
        private NowPager pager = null!;
        private NowPill allPill = null!;
        private NowPill roomsPill = null!;
        private NowPill livePill = null!;

        private readonly Dictionary<int, NowLivePlayCard> liveCards = new Dictionary<int, NowLivePlayCard>();
        private readonly Dictionary<long, NowRoomCard> roomCards = new Dictionary<long, NowRoomCard>();
        private NowDailyChallengeCard? challengeCard;
        private NowEventCard? eventCard;

        private IDisposable? presenceWatch;
        private GetRoomsRequest? roomsRequest;
        private GetRoomRequest? challengeRequest;
        private bool roomsShown;
        private ScheduledDelegate? roomsPoll;

        private ScrollContainer<Drawable>? scroll;
        private int perPage = 1;
        private int page;
        private int pageCount = 1;

        public NowDisplay()
        {
            RelativeSizeAxes = Axes.X;
            Height = 600;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                users,
                beatmapCache,
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background4,
                },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING, Top = top_padding, Bottom = bottom_padding },
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.Absolute, search_height),
                        new Dimension(GridSizeMode.Absolute, spacing),
                        new Dimension(),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                ColumnDimensions = new[]
                                {
                                    new Dimension(),
                                    new Dimension(GridSizeMode.Absolute, 16),
                                    new Dimension(GridSizeMode.AutoSize),
                                    new Dimension(GridSizeMode.Absolute, 12),
                                    new Dimension(GridSizeMode.AutoSize),
                                },
                                Content = new[]
                                {
                                    new Drawable[]
                                    {
                                        searchBox = new BasicSearchTextBox
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Height = search_height,
                                            PlaceholderText = ScosuDashboardStrings.SearchPlaceholder,
                                        },
                                        Empty(),
                                        pager = new NowPager(delta => flipPage(delta))
                                        {
                                            Anchor = Anchor.CentreRight,
                                            Origin = Anchor.CentreRight,
                                        },
                                        Empty(),
                                        new FillFlowContainer
                                        {
                                            Anchor = Anchor.CentreRight,
                                            Origin = Anchor.CentreRight,
                                            AutoSizeAxes = Axes.Both,
                                            Direction = FillDirection.Horizontal,
                                            Spacing = new Vector2(6, 0),
                                            Children = new Drawable[]
                                            {
                                                allPill = new NowPill(ScosuDashboardStrings.FilterAll, () => kindFilter.Value = null),
                                                roomsPill = new NowPill(ScosuDashboardStrings.FilterRooms, () => kindFilter.Value = NowCardKind.Room),
                                                livePill = new NowPill(ScosuDashboardStrings.FilterLive, () => kindFilter.Value = NowCardKind.LivePlay),
                                            },
                                        },
                                    },
                                },
                            },
                        },
                        new[] { Empty() },
                        new Drawable[]
                        {
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                ColumnDimensions = new[]
                                {
                                    new Dimension(),
                                    new Dimension(GridSizeMode.Absolute, 18),
                                    new Dimension(GridSizeMode.Absolute, side_width),
                                },
                                Content = new[]
                                {
                                    new Drawable[]
                                    {
                                        gridArea = new PageScrollArea(flipPage)
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Children = new Drawable[]
                                            {
                                                grid = new FillFlowContainer<NowCard>
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Spacing = new Vector2(spacing),
                                                },
                                                empty = createEmptyState(),
                                            },
                                        },
                                        Empty(),
                                        side = new FillFlowContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Vertical,
                                            Spacing = new Vector2(0, 14),
                                            Children = new Drawable[]
                                            {
                                                new NowLadder(),
                                                new NowWeekPanel { Alpha = api.Endpoints.RanksByStableScore ? 1 : 0 },
                                            },
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            searchBox.Current.BindValueChanged(_ =>
            {
                page = 0;
                applyFilters();
            });
            kindFilter.BindValueChanged(k =>
            {
                page = 0;
                allPill.Selected = k.NewValue == null;
                roomsPill.Selected = k.NewValue == NowCardKind.Room;
                livePill.Selected = k.NewValue == NowCardKind.LivePlay;
                applyFilters();
            }, true);

            isConnected.BindTo(metadataClient.IsConnected);
            isConnected.BindValueChanged(_ => updatePresenceWatch());
            OverlayState.BindValueChanged(state =>
            {
                updatePresenceWatch();

                // Here rather than when they are disposed: a closed dashboard doesn't update, so its cards stay until it opens again.
                foreach (var card in liveCards.Values)
                    card.SetWatching(state.NewValue == Visibility.Visible);

                if (state.NewValue == Visibility.Visible)
                    pollRooms();
                else
                {
                    roomsPoll?.Cancel();
                    roomsPoll = null;
                }
            }, true);

            presences.BindTo(metadataClient.UserPresences);
            presences.BindCollectionChanged((_, _) => Scheduler.AddOnce(updateLivePlays), true);

            // Friends' presence comes apart from everyone else's.
            friendPresences.BindTo(metadataClient.FriendPresences);
            friendPresences.BindCollectionChanged((_, _) => Scheduler.AddOnce(updateLivePlays), true);

            dailyChallenge.BindTo(metadataClient.DailyChallengeInfo);
            dailyChallenge.BindValueChanged(_ => updateDailyChallenge(), true);

            if (eventProvider != null)
                currentEvent.BindTo(eventProvider.Event);
            currentEvent.BindValueChanged(_ => updateEvent(), true);
        }

        private void updatePresenceWatch()
        {
            if (isConnected.Value && OverlayState.Value == Visibility.Visible)
                presenceWatch ??= metadataClient.BeginWatchingUserPresence();
            else
            {
                presenceWatch?.Dispose();
                presenceWatch = null;
            }
        }

        #region Live plays

        private static bool isPlaying(UserActivity? activity) => activity is UserActivity.InGame and not UserActivity.SpectatingMultiplayerGame;

        private readonly HashSet<int> lookingUp = new HashSet<int>();

        private void updateLivePlays()
        {
            var playing = new Dictionary<int, UserActivity.InGame>();

            foreach (var (id, presence) in presences.Concat(friendPresences))
            {
                if (id != api.LocalUser.Value.Id && isPlaying(presence.Activity))
                    playing[id] = (UserActivity.InGame)presence.Activity!;
            }

            foreach (int id in liveCards.Keys.Where(id => !playing.ContainsKey(id)).ToArray())
            {
                liveCards.Remove(id, out var card);
                grid.Remove(card!, true);
            }

            var missing = new List<int>();

            foreach (var (id, activity) in playing)
            {
                if (liveCards.TryGetValue(id, out var card))
                    card.SetActivity(activity);
                else if (lookingUp.Add(id))
                    missing.Add(id);
            }

            if (missing.Count == 0)
                return;

            users.GetUsersAsync(missing.ToArray()).ContinueWith(t => Schedule(() =>
            {
                foreach (int id in missing)
                    lookingUp.Remove(id);

                foreach (var user in t.GetResultSafely())
                {
                    if (user == null || liveCards.ContainsKey(user.Id))
                        continue;

                    if (metadataClient.GetPresence(user.Id)?.Activity is not UserActivity.InGame activity || !isPlaying(activity))
                        continue;

                    var card = new NowLivePlayCard(user, activity, isFriend(user.Id));
                    card.SetWatching(OverlayState.Value == Visibility.Visible);
                    addCard(liveCards[user.Id] = card);
                }
            }));
        }

        private bool isFriend(int userId) => api.LocalUserState.Friends.Any(f => f.TargetID == userId);

        #endregion

        #region Rooms

        private void pollRooms()
        {
            roomsPoll?.Cancel();
            fetchRooms();
            roomsPoll = Scheduler.AddDelayed(fetchRooms, rooms_interval.TotalMilliseconds, true);
        }

        private void fetchRooms()
        {
            if (roomsRequest != null || !api.IsLoggedIn)
                return;

            var req = roomsRequest = new GetRoomsRequest(new LoungeFilterCriteria { Category = @"realtime" });
            req.Success += rooms => Schedule(() =>
            {
                roomsRequest = null;
                showRooms(rooms);
            });
            req.Failure += _ => Schedule(() =>
            {
                roomsRequest = null;
                roomsShown = true;
                updateLoading();
            });
            api.Queue(req);
        }

        private void showRooms(List<Room> rooms)
        {
            var open = rooms.Where(r => r.RoomID != null && !r.HasPassword && !r.HasEnded && r.Category != RoomCategory.DailyChallenge
)
                            .ToDictionary(r => r.RoomID!.Value);

            // Rooms come and go, and their players change: cards are made again each time (rooms are few).
            foreach (var card in roomCards.Values)
                grid.Remove(card, true);

            roomCards.Clear();

            foreach (var (id, room) in open)
            {
                bool friendInside = room.RecentParticipants.Any(u => isFriend(u.Id)) || (room.Host != null && isFriend(room.Host.Id));
                addCard(roomCards[id] = new NowRoomCard(room, friendInside));
            }

            roomsShown = true;
            updateLoading();
        }

        #endregion

        #region Daily challenge and event

        private void updateDailyChallenge()
        {
            challengeRequest?.Cancel();

            if (challengeCard != null)
            {
                grid.Remove(challengeCard, true);
                challengeCard = null;
            }

            if (dailyChallenge.Value is not DailyChallengeInfo info)
                return;

            var req = challengeRequest = new GetRoomRequest(info.RoomID);
            req.Success += room => Schedule(() =>
            {
                if (req != challengeRequest || room.HasEnded)
                    return;

                addCard(challengeCard = new NowDailyChallengeCard(room));
            });
            api.Queue(req);
        }

        private void updateEvent()
        {
            if (eventCard != null)
            {
                grid.Remove(eventCard, true);
                eventCard = null;
            }

            if (currentEvent.Value is APIScosuEvent ev && ev.Status != ScosuEventStatus.Ended)
                addCard(eventCard = new NowEventCard(ev));
        }

        #endregion

        #region Grid

        private void addCard(NowCard card)
        {
            card.Changed = () => Scheduler.AddOnce(applyFilters);
            grid.Add(card);
            Scheduler.AddOnce(applyFilters);
        }

        private void applyFilters()
        {
            string[] terms = (searchBox.Current.Value ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);

            foreach (var card in grid)
            {
                bool kindMatches = kindFilter.Value == null || card.Kind == kindFilter.Value;
                bool searchMatches = terms.All(term => card.SearchTerms.Any(t => t.Contains(term, StringComparison.OrdinalIgnoreCase)));

                card.Alpha = kindMatches && searchMatches ? 1 : 0;
            }

            // Easiest to join first; then friends, then the more players in a room, then by name so the order holds still.
            var ordered = grid.OrderBy(c => c.Priority)
                              .ThenByDescending(c => (c as NowRoomCard)?.Room.ParticipantCount ?? 0)
                              .ThenBy(c => (c as NowLivePlayCard)?.User.Username ?? (c as NowRoomCard)?.Room.Name ?? string.Empty)
                              .ToArray();

            for (int i = 0; i < ordered.Length; i++)
                grid.SetLayoutPosition(ordered[i], i);

            // What doesn't fit on screen goes to further pages.
            var matching = ordered.Where(c => c.Alpha > 0).ToList();
            pageCount = Math.Max(1, (matching.Count + perPage - 1) / perPage);
            page = Math.Clamp(page, 0, pageCount - 1);

            for (int i = 0; i < matching.Count; i++)
                matching[i].Alpha = i / perPage == page ? 1 : 0;

            pager.SetPage(page, pageCount);

            empty.Alpha = matching.Count > 0 ? 0 : 1;
            updateLoading();
        }

        private bool flipPage(int delta)
        {
            if (pageCount <= 1)
                return false;

            page = Math.Clamp(page + delta, 0, pageCount - 1);
            applyFilters();
            return true;
        }

        // The spinner stays until the rooms are in (they're most of the page).
        private void updateLoading() => loading.Value = !roomsShown && api.IsLoggedIn;

        protected override void Update()
        {
            base.Update();

            // Fill what the overlay shows below its header, so there's nothing to scroll (unless the window is too small for the side panels).
            scroll ??= findScroll();

            if (scroll != null)
            {
                float above = scroll.ScrollContent.ToLocalSpace(ScreenSpaceDrawQuad.TopLeft).Y;
                float least = top_padding + search_height + spacing + Math.Max(side.DrawHeight, NowCard.MIN_HEIGHT) + bottom_padding;
                float height = Math.Max(least, scroll.DrawHeight - above);

                if (Math.Abs(Height - height) > 0.5f)
                    Height = height;
            }

            // As many columns as fit, sharing the width; as many rows as fit, sharing the height.
            float width = gridArea.DrawWidth;
            int columns = Math.Max(1, (int)((width + spacing) / (min_card_width + spacing)));
            float cardWidth = (width - spacing * (columns - 1)) / columns;

            float areaHeight = gridArea.DrawHeight;
            int rows = Math.Max(1, (int)((areaHeight + spacing) / (NowCard.MIN_HEIGHT + spacing)));
            float cardHeight = Math.Clamp((areaHeight - spacing * (rows - 1)) / rows, NowCard.MIN_HEIGHT, NowCard.MAX_HEIGHT);

            foreach (var card in grid)
            {
                if (card.Width != cardWidth)
                    card.Width = cardWidth;
                if (card.Height != cardHeight)
                    card.Height = cardHeight;
            }

            if (perPage != rows * columns)
            {
                perPage = rows * columns;
                Scheduler.AddOnce(applyFilters);
            }
        }

        private ScrollContainer<Drawable>? findScroll()
        {
            for (var d = Parent; d != null; d = d.Parent)
            {
                if (d is ScrollContainer<Drawable> s)
                    return s;
            }

            return null;
        }

        private Container createEmptyState() => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = NowCard.MAX_HEIGHT,
            Masking = true,
            CornerRadius = 10,
            Alpha = 0,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background3,
                },
                new FillFlowContainer
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 8),
                    Children = new Drawable[]
                    {
                        new SpriteIcon
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Icon = FontAwesome.Solid.DoorOpen,
                            Size = new Vector2(28),
                            Colour = colourProvider.Content2,
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Text = ScosuDashboardStrings.NothingNow,
                            Font = OsuFont.GetFont(size: 18, weight: FontWeight.Bold),
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Text = ScosuDashboardStrings.NothingNowHint,
                            Font = OsuFont.GetFont(size: 13),
                            Colour = colourProvider.Content2,
                        },
                        new RoundedButton
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Width = 180,
                            Height = 34,
                            Margin = new MarginPadding { Top = 6 },
                            Text = ScosuDashboardStrings.CreateRoom,
                            Action = () => game?.PerformFromScreen(s => s.Push(new Multiplayer())),
                        },
                    },
                },
            },
        };

        /// <summary>
        /// The leaderboard the selected ruleset and mods play on. Relax and Autopilot only have their own on servers that rank plays by osu!stable score.
        /// </summary>
        public static RulesetInfo SelectedLeaderboard(RulesetInfo ruleset, IReadOnlyList<Mod> mods, IAPIProvider api)
            => api.Endpoints.RanksByStableScore ? ruleset.GetLeaderboardRuleset(mods.Select(m => m.Acronym)) : ruleset;

        /// <summary>
        /// A small caps heading, for the side panels.
        /// </summary>
        public static OsuSpriteText Label(LocalisableString text, OverlayColourProvider colourProvider) => new OsuSpriteText
        {
            Text = text.ToUpper(),
            Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
            Spacing = new Vector2(1.2f, 0),
            Colour = colourProvider.Content2,
        };

        #endregion

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            presenceWatch?.Dispose();
            roomsRequest?.Cancel();
            challengeRequest?.Cancel();
        }
    }

    /// <summary>
    /// The page of cards shown, with arrows to the others. Hidden when they all fit.
    /// </summary>
    public partial class NowPager : FillFlowContainer
    {
        private readonly Action<int> flip;
        private IconButton previous = null!;
        private IconButton next = null!;
        private OsuSpriteText text = null!;

        public NowPager(Action<int> flip)
        {
            this.flip = flip;
            AutoSizeAxes = Axes.Both;
            Direction = FillDirection.Horizontal;
            Spacing = new Vector2(4, 0);
            Alpha = 0;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                previous = new IconButton
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Icon = FontAwesome.Solid.ChevronLeft,
                    Action = () => flip(-1),
                },
                text = new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                },
                next = new IconButton
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Icon = FontAwesome.Solid.ChevronRight,
                    Action = () => flip(1),
                },
            };
        }

        public void SetPage(int page, int pages)
        {
            Alpha = pages > 1 ? 1 : 0;
            text.Text = $@"{page + 1} / {pages}";
            previous.Enabled.Value = page > 0;
            next.Enabled.Value = page < pages - 1;
        }
    }

    /// <summary>
    /// The cards' area: the mouse wheel over it turns the page.
    /// </summary>
    public partial class PageScrollArea : Container
    {
        private readonly Func<int, bool> flip;

        public PageScrollArea(Func<int, bool> flip)
        {
            this.flip = flip;
        }

        protected override bool OnScroll(ScrollEvent e) => e.ScrollDelta.Y != 0 && flip(e.ScrollDelta.Y < 0 ? 1 : -1);
    }

    /// <summary>
    /// A small toggle in a row of filters.
    /// </summary>
    public partial class NowPill : OsuClickableContainer
    {
        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        private readonly LocalisableString text;
        private Box background = null!;
        private OsuSpriteText label = null!;
        private bool selected;

        public NowPill(LocalisableString text, Action action)
        {
            this.text = text;
            Action = action;
            AutoSizeAxes = Axes.Both;
            Masking = true;
            CornerRadius = 13;
        }

        public bool Selected
        {
            get => selected;
            set
            {
                selected = value;
                if (IsLoaded)
                    updateState();
            }
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                label = new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 12, Vertical = 5 },
                    Text = text,
                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            updateState();
        }

        private void updateState()
        {
            background.Colour = selected ? colourProvider.Highlight1.Opacity(0.3f) : colourProvider.Background2;
            label.Colour = selected ? colourProvider.Content1 : colourProvider.Content2;
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (!selected)
                background.FadeColour(colourProvider.Background1, 100);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            base.OnHoverLost(e);
            updateState();
        }
    }
}
