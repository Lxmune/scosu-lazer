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
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Overlays;
using osu.Game.Overlays.Dashboard;
using osu.Game.Overlays.Toolbar;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// scosu: everyone on scosu now, in two columns: each with their avatar, their status and what they are doing, the player first,
    /// then their friends, then everyone else by name. Each opens its player's profile; the list scrolls when they don't all fit.
    /// </summary>
    public partial class HubOnlineTile : HubTile
    {
        /// <summary>
        /// The list shows as many whole rows as fit at this height.
        /// </summary>
        private const float min_row_height = 34;

        /// <summary>
        /// Where the list starts: under the eyebrow.
        /// </summary>
        private const float list_top = 36;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private MetadataClient? metadataClient { get; set; }

        [Resolved]
        private UserLookupCache? userLookupCache { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private DashboardOverlay? dashboard { get; set; }

        private readonly HubScrollContainer list;
        private readonly FillFlowContainer<OnlineRow> rows;
        private readonly HubTileButton friendsShortcut;
        private bool canShowFriendsShortcut;

        private readonly IBindableDictionary<int, UserPresence> presences = new BindableDictionary<int, UserPresence>();
        private readonly IBindableList<APIRelation> friends = new BindableList<APIRelation>();
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();

        /// <summary>
        /// The players looked up so far, and those being looked up (a failed lookup isn't asked again).
        /// </summary>
        private readonly Dictionary<int, APIUser> users = new Dictionary<int, APIUser>();

        private readonly HashSet<int> requested = new HashSet<int>();

        private readonly Dictionary<int, OnlineRow> shown = new Dictionary<int, OnlineRow>();

        private IDisposable? presenceWatch;

        public HubOnlineTile()
        {
            Eyebrow.Text = MenuHubStrings.OnlineNow.ToUpper();

            // Under the eyebrow, scrolled when the players don't all fit. Its height is a whole number of rows (see UpdateAfterChildren).
            Add(list = new HubScrollContainer
            {
                RelativeSizeAxes = Axes.X,
                Y = list_top,
                // The rows' own padding (8) brings their avatars in line with the eyebrow.
                Padding = new MarginPadding { Horizontal = CONTENT_PADDING - 8 },
                Alpha = 0,
                Child = rows = new FillFlowContainer<OnlineRow>
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    // Two columns, filled a line at a time.
                    Direction = FillDirection.Full,
                    // Clear of the scrollbar.
                    Padding = new MarginPadding { Right = 8 },
                },
            });

            Add(friendsShortcut = new HubTileButton(MenuHubStrings.Friends, openFriends)
            {
                Alpha = 0,
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                Position = new Vector2(-CONTENT_PADDING, -10),
            });
        }

        internal void ShowFriendsShortcut(bool show)
        {
            canShowFriendsShortcut = show;
            updateFriendsShortcut();
        }

        private void updateFriendsShortcut() => friendsShortcut.Alpha = canShowFriendsShortcut && HasContent.Value ? 1 : 0;

        private void openFriends()
        {
            if (dashboard == null)
                return;

            dashboard.Header.Current.Value = friends.Count > 0 ? DashboardOverlayTabs.Friends : DashboardOverlayTabs.UserSearch;
            dashboard.Show();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            friends.BindTo(api.LocalUserState.Friends);
            friends.BindCollectionChanged((_, _) => Scheduler.AddOnce(refresh));

            if (metadataClient != null)
            {
                presences.BindTo(metadataClient.UserPresences);
                presences.BindCollectionChanged((_, _) => Scheduler.AddOnce(refresh));
            }

            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Schedule(() =>
            {
                updateWatch();
                refresh();
            }), true);
        }

        /// <summary>
        /// Everyone's presence only comes while someone asks for it: the tile asks while the player is online.
        /// </summary>
        private void updateWatch()
        {
            if (api.State.Value == APIState.Online)
                presenceWatch ??= metadataClient?.BeginWatchingUserPresence();
            else
            {
                presenceWatch?.Dispose();
                presenceWatch = null;
            }
        }

        private void refresh()
        {
            if (!api.IsLoggedIn)
            {
                showPlaceholder(MenuHubStrings.LogInForOnline);
                return;
            }

            if (metadataClient == null || api.State.Value != APIState.Online)
            {
                showPlaceholder(MenuHubStrings.OnlineUnavailable);
                return;
            }

            var localUser = api.LocalUser.Value;
            int localId = localUser.OnlineID;

            // The player is on too, listed or not (see ToolbarServerStatus.CountOnline).
            users[localId] = localUser;

            var online = presences.Keys.Where(id => id != localId).ToList();
            lookUp(online.Where(id => !users.ContainsKey(id) && !requested.Contains(id)).ToArray());

            var friendIds = friends.Select(f => f.TargetID).ToHashSet();

            var ordered = online.Where(users.ContainsKey)
                                .Select(id => users[id])
                                .OrderByDescending(u => friendIds.Contains(u.Id))
                                .ThenBy(u => u.Username, StringComparer.OrdinalIgnoreCase)
                                .Prepend(localUser)
                                .ToArray();

            ShowContent();
            SetEyebrowDetail(MenuHubStrings.OnlineCount(ToolbarServerStatus.CountOnline(presences.Count, presences.ContainsKey(localId), localId).ToString(@"N0")));
            SetFoot(FontAwesome.Solid.Users, MenuHubStrings.BrowseOnline, ScosuMenuStyle.VIOLET);
            SetAction(() => dashboard?.ShowCurrentlyOnline());

            // The rows are kept, not made again, so that the avatars don't load again every time someone's activity changes.
            var keep = ordered.Select(u => u.Id).ToHashSet();

            foreach (int id in shown.Keys.Where(id => !keep.Contains(id)).ToArray())
            {
                rows.Remove(shown[id], true);
                shown.Remove(id);
            }

            for (int i = 0; i < ordered.Length; i++)
            {
                var user = ordered[i];

                if (!shown.TryGetValue(user.Id, out var row))
                {
                    var target = user;
                    rows.Add(row = new OnlineRow(user, min_row_height) { Action = () => game?.ShowUser(target) });
                    shown[user.Id] = row;
                }

                bool self = user.Id == localId;
                row.SetPresence(self ? metadataClient.LocalUserPresence : presences.TryGetValue(user.Id, out var presence) ? presence : null, self, friendIds.Contains(user.Id));
                row.Width = ordered.Length > 1 ? 0.5f : 1f;
                rows.SetLayoutPosition(row, i);
            }

            list.Show();
            updateFriendsShortcut();
        }

        /// <summary>
        /// Looks up the players not known yet, then shows them.
        /// </summary>
        private void lookUp(int[] ids)
        {
            if (ids.Length == 0 || userLookupCache == null)
                return;

            requested.UnionWith(ids);

            userLookupCache.GetUsersAsync(ids).ContinueWith(task => Schedule(() =>
            {
                if (task.IsCompletedSuccessfully)
                {
                    foreach (var user in task.GetResultSafely().OfType<APIUser>())
                        users[user.Id] = user;
                }

                refresh();
            }));
        }

        private void showPlaceholder(LocalisableString text)
        {
            ShowPlaceholder(FontAwesome.Solid.Users, text);
        }

        protected override void OnPlaceholderShown()
        {
            list.Hide();
            rows.Clear();
            shown.Clear();
            updateFriendsShortcut();
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            int capacity = Math.Max(1, (int)((DrawHeight - list_top - 37) / min_row_height));
            int rowCount = (rows.Count + 1) / 2;
            list.Height = min_row_height * Math.Min(rowCount, capacity);
        }

        protected override void Dispose(bool isDisposing)
        {
            presenceWatch?.Dispose();
            base.Dispose(isDisposing);
        }

        /// <summary>
        /// One player: their avatar with their status on it, their name, and what they are doing. Half the list wide.
        /// </summary>
        public partial class OnlineRow : OsuClickableContainer
        {
            private const float avatar_size = 26;

            public readonly APIUser User;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            private readonly Box hover;
            private readonly Circle statusDot;
            private readonly TruncatingSpriteText activity;
            private readonly SpriteIcon friendIcon;
            private readonly OsuSpriteText youTag;
            private readonly TruncatingSpriteText name;

            public OnlineRow(APIUser user, float height)
            {
                User = user;

                RelativeSizeAxes = Axes.X;
                Width = 0.5f;
                Height = height;
                Masking = true;
                CornerRadius = 8;

                Children = new Drawable[]
                {
                    hover = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White,
                        Alpha = 0,
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 8 },
                        Children = new Drawable[]
                        {
                            new Container
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(avatar_size),
                                Children = new Drawable[]
                                {
                                    new CircularContainer
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Masking = true,
                                        Children = new Drawable[]
                                        {
                                            new Box
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                Colour = ScosuMenuStyle.FILL,
                                            },
                                            new UpdateableAvatar(user, false)
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                            },
                                        },
                                    },
                                    // The status, on the avatar's corner, ringed in the tile's colour.
                                    new CircularContainer
                                    {
                                        Anchor = Anchor.BottomRight,
                                        Origin = Anchor.Centre,
                                        Position = new Vector2(-4),
                                        Size = new Vector2(11),
                                        Masking = true,
                                        Children = new Drawable[]
                                        {
                                            new Box
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                Colour = ScosuMenuStyle.TILE.Opacity(1f),
                                            },
                                            statusDot = new Circle
                                            {
                                                Anchor = Anchor.Centre,
                                                Origin = Anchor.Centre,
                                                Size = new Vector2(7),
                                            },
                                        },
                                    },
                                },
                            },
                            new FillFlowContainer
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Padding = new MarginPadding { Left = avatar_size + 10, Right = 34 },
                                Children = new Drawable[]
                                {
                                    name = new TruncatingSpriteText
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Text = user.Username,
                                        Font = ScosuMenuStyle.Body(13, FontWeight.SemiBold),
                                    },
                                    activity = new TruncatingSpriteText
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Font = ScosuMenuStyle.Body(11),
                                        Colour = ScosuMenuStyle.TEXT_DIM,
                                    },
                                },
                            },
                            friendIcon = new SpriteIcon
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Icon = FontAwesome.Solid.UserFriends,
                                Size = new Vector2(11),
                                Colour = ScosuMenuStyle.TEXT_DIM,
                                Alpha = 0,
                            },
                            youTag = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Text = MenuHubStrings.OnlineYou.ToUpper(),
                                Font = ScosuMenuStyle.Body(10, FontWeight.Bold),
                                Colour = ScosuMenuStyle.TEXT_DIM,
                                Alpha = 0,
                            },
                        },
                    },
                };
            }

            /// <summary>
            /// What the player is doing now, and whether they are the player or a friend.
            /// </summary>
            public void SetPresence(UserPresence? presence, bool self, bool friend)
            {
                var status = presence?.Status ?? UserStatus.Online;
                var current = presence?.Activity;

                statusDot.Colour = status == UserStatus.DoNotDisturb ? colours.Red : colours.Lime1;

                string? details = current?.GetDetails();
                activity.Text = current == null
                    ? MenuHubStrings.OnlineIdle
                    : string.IsNullOrEmpty(details) ? current.GetStatus() : $@"{current.GetStatus()} · {details}";

                name.Colour = friend ? ScosuMenuStyle.VIOLET_INK : Color4.White;
                friendIcon.Alpha = friend && !self ? 1 : 0;
                youTag.Alpha = self ? 1 : 0;
                TooltipText = friend && !self ? MenuHubStrings.OnlineFriend : default;
            }

            protected override bool OnHover(HoverEvent e)
            {
                hover.FadeTo(0.07f, HOVER_DURATION, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                hover.FadeOut(HOVER_DURATION, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }
    }
}
