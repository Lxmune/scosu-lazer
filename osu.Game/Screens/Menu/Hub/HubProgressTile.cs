// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Leaderboards;
using osu.Game.Rulesets.Scoring;
using osuTK;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// Recent plays with shortcuts to their results or beatmaps, and the player's profile statistics.
    /// </summary>
    public partial class HubProgressTile : HubTile
    {
        private readonly HubProfileProvider profile;
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();

        private const float play_height = 32;
        private const float play_spacing = 4;
        private const int max_visible_plays = 3;
        private HubScrollContainer? recentList;
        private FillFlowContainer? recentRows;
        private GridContainer? profileStats;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OsuGame? game { get; set; }

        public HubProgressTile(HubProfileProvider profile)
        {
            this.profile = profile;
            Eyebrow.Text = MenuHubStrings.PersonalProgress.ToUpper();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Schedule(refresh));
            profile.User.BindValueChanged(_ => refresh());
            profile.Recent.BindValueChanged(_ => refresh(), true);
        }

        private void refresh()
        {
            recentList = null;
            recentRows = null;
            profileStats = null;

            if (!api.IsLoggedIn || apiState.Value != APIState.Online || (profile.User.Value == null && profile.Recent.Value == null))
            {
                ShowPlaceholder(FontAwesome.Solid.History, api.IsLoggedIn ? MenuHubStrings.ProfileUnavailable : MenuHubStrings.LogInForProfile);
                return;
            }

            ShowContent();
            SetEyebrowDetail(MenuHubStrings.RecentPlays);
            SetAction(() => game?.ShowUser(api.LocalUser.Value));

            if (profile.Recent.Value is { Count: > 0 } recent)
            {
                recentRows = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, play_spacing),
                    ChildrenEnumerable = recent.Select(recentPlay),
                };
                Body.Add(recentList = new HubScrollContainer
                {
                    RelativeSizeAxes = Axes.X,
                    Height = play_height,
                    Child = recentRows,
                });
            }
            else
                Body.Add(new OsuSpriteText { Text = MenuHubStrings.NoRecent, Font = ScosuMenuStyle.Body(12), Colour = ScosuMenuStyle.TEXT_DIM });

            if (profile.User.Value is not APIUser user)
                return;

            var stats = user.Statistics;
            Body.Add(new Box
            {
                RelativeSizeAxes = Axes.X,
                Height = 1,
                Margin = new MarginPadding { Top = 4 },
                Colour = ScosuMenuStyle.OUTLINE,
            });
            Body.Add(profileStats = new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 28,
                Content = new[]
                {
                    new Drawable[]
                    {
                        stat(MenuHubStrings.Accuracy, $@"{stats.Accuracy:0.00}%"),
                        stat(MenuHubStrings.PlayCount, stats.PlayCount.ToString(@"N0")),
                        stat(MenuHubStrings.CountryRank, stats.CountryRank is int rank ? $@"#{rank:N0}" : @"—"),
                        stat(MenuHubStrings.Medals, user.Achievements?.Length.ToString(@"N0") ?? @"—"),
                    },
                },
            });
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (recentList == null || recentRows == null)
                return;

            float top = Body.ToSpaceOfOtherDrawable(Vector2.Zero, this).Y;
            float footerHeight = profileStats != null ? profileStats.Height + 5 + 2 * Body.Spacing.Y : 0;
            float available = DrawHeight - top - footerHeight - 12;
            int capacity = Math.Clamp((int)((available + play_spacing) / (play_height + play_spacing)), 1, max_visible_plays);
            int visibleCount = Math.Min(recentRows.Count, capacity);

            recentList.Height = visibleCount * (play_height + play_spacing) - play_spacing;
            recentRows.Padding = new MarginPadding { Right = recentRows.Count > visibleCount ? 14 : 0 };
        }

        private Drawable recentPlay(SoloScoreInfo score)
        {
            var set = score.Beatmap?.BeatmapSet;
            LocalisableString title = set != null ? new RomanisableString(set.TitleUnicode, set.Title) : $@"#{score.BeatmapID}";
            int misses = score.Statistics.GetValueOrDefault(HitResult.Miss);
            string accuracy = $@"{score.Accuracy * 100:0.00}%";
            var note = score.ScosuPersonalBest ? MenuHubStrings.PersonalBest : MenuHubStrings.Misses(misses);
            var detail = string.IsNullOrEmpty(score.Beatmap?.DifficultyName)
                ? LocalisableString.Interpolate($@"{accuracy} · {note}")
                : LocalisableString.Interpolate($@"{score.Beatmap.DifficultyName} · {accuracy} · {note}");

            return new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = play_height,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.Absolute, 52),
                    new Dimension(GridSizeMode.Absolute, 31),
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        cover(set),
                        new Container
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(26, 13),
                            Child = new DrawableRank(score.Rank),
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding { Right = 6 },
                            Children = new Drawable[]
                            {
                                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = title, Font = ScosuMenuStyle.Body(13, FontWeight.SemiBold) },
                                new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Text = detail,
                                    Font = ScosuMenuStyle.Body(10),
                                    Colour = score.ScosuPersonalBest ? HubTileButton.Mint : ScosuMenuStyle.TEXT_DIM,
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(4, 0),
                            Children = new Drawable[]
                            {
                                new HubTileButton(MenuHubStrings.Result, () => game?.OpenHubPlay(score, retry: false)),
                                new HubTileButton(MenuHubStrings.Retry, () => game?.OpenHubPlay(score, retry: true)),
                            },
                        },
                    },
                },
            };
        }

        private static Drawable cover(APIBeatmapSet? set) => new Container
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Size = new Vector2(46, 28),
            CornerRadius = 5,
            Masking = true,
            Child = set != null
                ? new UpdateableOnlineBeatmapSetCover(timeBeforeLoad: 120) { RelativeSizeAxes = Axes.Both, OnlineInfo = set }
                : new Box { RelativeSizeAxes = Axes.Both, Colour = ScosuMenuStyle.VIOLET.Opacity(0.15f) },
        };

        private static Drawable stat(LocalisableString caption, string value) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Children = new Drawable[]
            {
                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = caption, Font = ScosuMenuStyle.Body(10), Colour = ScosuMenuStyle.TEXT_DIM },
                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = value, Font = ScosuMenuStyle.Body(13, FontWeight.SemiBold) },
            },
        };
    }
}
