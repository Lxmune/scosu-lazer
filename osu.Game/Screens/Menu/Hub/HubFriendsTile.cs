// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Overlays;
using osu.Game.Overlays.Dashboard;
using osu.Game.Screens.Play;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osuTK;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// A preview of online friends, with live activity and shortcuts to play together.
    /// </summary>
    public partial class HubFriendsTile : HubTile
    {
        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private MetadataClient? metadataClient { get; set; }

        [Resolved]
        private DashboardOverlay? dashboard { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        private readonly IBindableList<APIRelation> friends = new BindableList<APIRelation>();
        private readonly IBindableDictionary<int, UserPresence> presences = new BindableDictionary<int, UserPresence>();
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();

        public HubFriendsTile()
        {
            Eyebrow.Text = MenuHubStrings.Friends.ToUpper();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            friends.BindTo(api.LocalUserState.Friends);
            friends.BindCollectionChanged((_, _) => Scheduler.AddOnce(refresh));

            if (metadataClient != null)
            {
                presences.BindTo(metadataClient.FriendPresences);
                presences.BindCollectionChanged((_, _) => Scheduler.AddOnce(refresh));
            }

            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Schedule(refresh));

            refresh();
        }

        private void refresh()
        {
            if (!api.IsLoggedIn)
            {
                ShowPlaceholder(FontAwesome.Solid.UserFriends, MenuHubStrings.LogInForFriends);
                return;
            }

            if (friends.Count == 0)
            {
                ShowPlaceholder(FontAwesome.Solid.UserFriends, MenuHubStrings.NoFriends);
                SetAction(openFriends);
                return;
            }

            var online = friends.Where(f => presences.ContainsKey(f.TargetID)).ToArray();
            if (online.Length == 0)
            {
                ShowPlaceholder(FontAwesome.Solid.UserFriends, MenuHubStrings.FriendsOnline(@"0", friends.Count.ToString(@"N0")));
                return;
            }

            ShowContent();
            SetEyebrowDetail(MenuHubStrings.FriendsOnline(online.Length.ToString(@"N0"), friends.Count.ToString(@"N0")));

            foreach (var friend in online.Where(f => f.TargetUser != null)
                                         .OrderBy(f => activityOrder(presences[f.TargetID].Activity))
                                         .ThenBy(f => f.TargetUser!.Username, StringComparer.OrdinalIgnoreCase)
                                         .Take(2))
                Body.Add(friendRow(friend.TargetUser!, presences[friend.TargetID].Activity));

            SetFoot(FontAwesome.Solid.UserFriends, MenuHubStrings.OpenFriends, ScosuMenuStyle.VIOLET);
            SetAction(openFriends);
        }

        private static bool canSpectate(UserActivity? activity) => activity is UserActivity.InSoloGame or UserActivity.InMultiplayerGame
            or UserActivity.PlayingDailyChallenge or UserActivity.InPlaylistGame;

        private static int activityOrder(UserActivity? activity) => activity switch
        {
            UserActivity.InLobby { RoomID: > 0 } => 0,
            _ when canSpectate(activity) => 1,
            _ => 2,
        };

        private Drawable friendRow(APIUser user, UserActivity? activity)
        {
            LocalisableString activityText = activity == null ? MenuHubStrings.OnlineNow
                : string.IsNullOrWhiteSpace(activity.GetDetails()) ? activity.GetStatus()
                : LocalisableString.Interpolate($@"{activity.GetStatus()} · {activity.GetDetails()}");

            Drawable button = activity switch
            {
                UserActivity.InLobby { RoomID: > 0 } lobby => new HubTileButton(MenuHubStrings.Join, () => game?.JoinRoom(lobby.RoomID), highlighted: true),
                _ when canSpectate(activity) => new HubTileButton(ContextMenuStrings.SpectatePlayer, () => game?.PerformFromScreen(s => s.Push(new SoloSpectatorScreen(user)))),
                _ => Empty(),
            };

            button.Anchor = Anchor.CentreRight;
            button.Origin = Anchor.CentreRight;

            return new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 32,
                ColumnDimensions = new[] { new Dimension(GridSizeMode.Absolute, 36), new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new CircularContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(28),
                            Masking = true,
                            Child = new UpdateableAvatar(user, false) { RelativeSizeAxes = Axes.Both },
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding { Right = 6 },
                            Children = new Drawable[]
                            {
                                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = user.Username, Font = ScosuMenuStyle.Body(13, FontWeight.SemiBold) },
                                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = activityText, Font = ScosuMenuStyle.Body(10), Colour = ScosuMenuStyle.TEXT_DIM },
                            },
                        },
                        button,
                    },
                },
            };
        }

        private void openFriends()
        {
            if (dashboard == null)
                return;

            dashboard.Header.Current.Value = DashboardOverlayTabs.Friends;
            dashboard.Show();
        }
    }
}
