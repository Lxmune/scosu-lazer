// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Database;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Rooms;
using osu.Game.Users.Drawables;
using osuTK;

namespace osu.Game.Overlays.Dashboard.Now
{
    /// <summary>
    /// scosu: an open multiplayer room: its current beatmap, who's in, and Join.
    /// </summary>
    public partial class NowRoomCard : NowCard
    {
        public readonly Room Room;

        private readonly bool hasFriend;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private BeatmapLookupCache beatmaps { get; set; } = null!;

        private APIBeatmap? beatmap;

        public NowRoomCard(Room room, bool hasFriend)
        {
            Room = room;
            this.hasFriend = hasFriend;
        }

        public override NowCardKind Kind => NowCardKind.Room;

        private bool isFull => Room.MaxParticipants is byte max && Room.ParticipantCount >= max;

        public override int Priority => isFull ? 6 : hasFriend ? 0 : 2;

        public override IEnumerable<string> SearchTerms => Words(Room.Name, Room.Host?.Username, beatmap?.BeatmapSet?.Title, beatmap?.BeatmapSet?.Artist, beatmap?.DifficultyName)
            .Concat(Room.RecentParticipants.Select(u => u.Username));

        protected override void LoadComplete()
        {
            base.LoadComplete();

            var badge = Room.MaxParticipants is byte max
                ? ScosuDashboardStrings.RoomBadge(Room.ParticipantCount, max)
                : ScosuDashboardStrings.RoomBadgeOpen(Room.ParticipantCount);

            if (isFull)
                badge = LocalisableString.Interpolate($@"{badge} · {ScosuDashboardStrings.Full}");
            else if (hasFriend)
                badge = LocalisableString.Interpolate($@"{badge} · {ScosuDashboardStrings.FriendInside}");
            else
                badge = LocalisableString.Interpolate($@"{badge} · {ScosuDashboardStrings.Joinable}");

            SetBadge(badge, Colours.Blue1, Colours.Gray0);
            SetTitle(Room.Name, Room.Type.GetLocalisableDescription());

            Content.Add(participants());

            SetButtons(!isFull, (ScosuDashboardStrings.Join, () => game?.JoinRoom(Room.RoomID ?? 0)));

            var item = Room.CurrentPlaylistItem ?? Room.Playlist.FirstOrDefault(p => !p.Expired) ?? Room.Playlist.LastOrDefault();

            if (item?.Beatmap is APIBeatmap { BeatmapSet: not null } known)
                showBeatmap(known);
            else if (item != null)
            {
                beatmaps.GetBeatmapAsync(item.Beatmap.OnlineID).ContinueWith(t => Schedule(() =>
                {
                    if (t.GetResultSafely() is APIBeatmap b)
                        showBeatmap(b);
                }));
            }
        }

        private void showBeatmap(APIBeatmap b)
        {
            beatmap = b;
            SetCover(b.BeatmapSet);
            SetTitle(Room.Name, $@"{MapTitle(b)} [{b.DifficultyName}] · {Stars(b.StarRating)}");
            Changed?.Invoke();
        }

        private Drawable participants()
        {
            var shown = Room.RecentParticipants.Take(5).ToArray();
            string? host = Room.Host?.Username;

            LocalisableString who = host == null
                ? default
                : Room.ParticipantCount > 1
                    ? ScosuDashboardStrings.AndMore(host, Room.ParticipantCount - 1)
                    : ScosuDashboardStrings.HostedBy(host);

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(4, 0),
            };

            foreach (var user in shown)
                flow.Add(avatar(user));

            flow.Add(new OsuSpriteText
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Margin = new MarginPadding { Left = 4 },
                Text = who,
                Font = Graphics.OsuFont.GetFont(size: 12, weight: Graphics.FontWeight.SemiBold),
                Colour = ColourProvider.Content2,
            });

            return flow;
        }

        private static Drawable avatar(APIUser user) => new UpdateableAvatar(user, isInteractive: false)
        {
            Size = new Vector2(24),
            Masking = true,
            CornerRadius = 6,
        };
    }
}
