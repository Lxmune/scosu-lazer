// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Spectator;
using osu.Game.Rulesets.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Dashboard.Now
{
    /// <summary>
    /// scosu: someone playing right now: the beatmap, their live accuracy, combo and misses and how far into the map they are
    /// (from the spectator server's frames, so as they play), with Spectate.
    /// </summary>
    public partial class NowLivePlayCard : NowCard
    {
        public readonly APIUser User;

        public readonly bool IsFriend;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private BeatmapLookupCache beatmaps { get; set; } = null!;

        [Resolved]
        private SpectatorClient spectatorClient { get; set; } = null!;

        private UserActivity.InGame activity;
        private APIBeatmap? beatmap;
        private bool watching;
        private bool shouldWatch = true;

        private OsuSpriteText liveText = null!;
        private Box progress = null!;

        public NowLivePlayCard(APIUser user, UserActivity.InGame activity, bool isFriend)
        {
            User = user;
            IsFriend = isFriend;
            this.activity = activity;
        }

        public override NowCardKind Kind => NowCardKind.LivePlay;

        public override int Priority => IsFriend ? 1 : 5;

        public override IEnumerable<string> SearchTerms => Words(User.Username, activity.BeatmapDisplayTitle, beatmap?.BeatmapSet?.Title, beatmap?.BeatmapSet?.Artist, beatmap?.DifficultyName);

        public int BeatmapID => activity.BeatmapID;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            SetBadge(IsFriend ? ScosuDashboardStrings.FriendPlaying : ScosuDashboardStrings.Playing, Colours.Red, Color4.White);

            Content.Add(new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 36,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.Absolute, 44),
                    new Dimension(),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new UpdateableAvatar(User, isInteractive: false)
                        {
                            Size = new Vector2(36),
                            Masking = true,
                            CornerRadius = 8,
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Direction = FillDirection.Vertical,
                            Children = new Drawable[]
                            {
                                new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Text = User.Username,
                                    Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
                                    Colour = IsFriend ? ColourProvider.Light1 : Color4.White,
                                },
                                liveText = new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = ColourProvider.Content2,
                                },
                            },
                        },
                    },
                },
            });

            Content.Add(new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 4,
                Masking = true,
                CornerRadius = 2,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White.Opacity(0.1f),
                    },
                    progress = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Width = 0,
                        Colour = ColourProvider.Highlight1,
                    },
                },
            });

            SetButtons(true,
                (ScosuDashboardStrings.Spectate, () => game?.PerformFromScreen(s => s.Push(new SoloSpectatorScreen(User)))),
                (ScosuDashboardStrings.ViewMap, () => game?.ShowBeatmap(activity.BeatmapID)));

            showActivity();

            spectatorClient.OnNewFrames += onNewFrames;
            updateWatching();
        }

        /// <summary>
        /// Whether to receive their play. Turned off while the dashboard is closed: this card stays around until it opens again.
        /// </summary>
        public void SetWatching(bool value)
        {
            shouldWatch = value;

            if (IsLoaded)
                updateWatching();
        }

        private void updateWatching()
        {
            if (watching == shouldWatch)
                return;

            watching = shouldWatch;

            if (watching)
                spectatorClient.WatchUser(User.Id);
            else
                spectatorClient.StopWatchingUser(User.Id);
        }

        /// <summary>
        /// They moved on to another beatmap (or another kind of play).
        /// </summary>
        public void SetActivity(UserActivity.InGame value)
        {
            if (value.BeatmapID == activity.BeatmapID && value.GetType() == activity.GetType())
                return;

            activity = value;

            if (IsLoaded)
                showActivity();
        }

        private void showActivity()
        {
            beatmap = null;
            progress.Width = 0;
            liveText.Text = rankText();
            liveText.Colour = User.Statistics?.GlobalRank is int globalRank ? GlobalRankColours.Flat(globalRank) : ColourProvider.Content2;
            SetTitle(activity.BeatmapDisplayTitle, activity.GetStatus());
            Changed?.Invoke();

            int id = activity.BeatmapID;

            beatmaps.GetBeatmapAsync(id).ContinueWith(t => Schedule(() =>
            {
                if (activity.BeatmapID != id || t.GetResultSafely() is not APIBeatmap b)
                    return;

                beatmap = b;
                SetCover(b.BeatmapSet);
                showTitle();
                Changed?.Invoke();
            }));
        }

        private void showTitle()
        {
            if (beatmap == null)
                return;

            string mods = spectatorClient.WatchedUserStates.TryGetValue(User.Id, out var state) && state.Mods.Any()
                ? @" · " + string.Join(@"", state.Mods.Select(m => m.Acronym))
                : string.Empty;

            SetTitle(beatmap.BeatmapSet?.Title ?? activity.BeatmapDisplayTitle, $@"{beatmap.DifficultyName} · {Stars(beatmap.StarRating)}{mods}");
        }

        private LocalisableString rankText() => User.Statistics?.GlobalRank is int rank
            ? ScosuDashboardStrings.GlobalRank(rank.ToString(@"N0"))
            : ScosuDashboardStrings.JustStarted;

        private void onNewFrames(int userId, FrameDataBundle data)
        {
            if (userId != User.Id)
                return;

            var header = data.Header;
            int misses = header.Statistics.GetValueOrDefault(HitResult.Miss);

            liveText.Text = LocalisableString.Interpolate($@"{header.Accuracy * 100:0.00}% · {header.Combo:N0}x · {ScosuDashboardStrings.Misses(misses)}");
            liveText.Colour = misses == 0 ? Colours.Lime1 : ColourProvider.Content2;

            if (beatmap?.Length > 0 && data.Frames.Count > 0)
                progress.ResizeWidthTo((float)Math.Clamp(data.Frames[^1].Time / beatmap.Length, 0, 1), 200);

            showTitle();
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (spectatorClient.IsNotNull())
            {
                spectatorClient.OnNewFrames -= onNewFrames;

                if (watching)
                    spectatorClient.StopWatchingUser(User.Id);
            }
        }
    }
}
