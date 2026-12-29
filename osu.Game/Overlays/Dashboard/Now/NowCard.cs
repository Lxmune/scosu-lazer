// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Dashboard.Now
{
    /// <summary>
    /// What a <see cref="NowCard"/> shows, for the "now" tab's filters.
    /// </summary>
    public enum NowCardKind
    {
        Room,
        LivePlay,
        DailyChallenge,
        Event,
    }

    /// <summary>
    /// scosu: one thing on the dashboard's "now" tab that the player can join, watch or play:
    /// a cover with a badge, a title and a line under it; what's inside; and its buttons along the bottom.
    /// The grid sets its height to fit the screen: the cover gives up its height first.
    /// </summary>
    public abstract partial class NowCard : CompositeDrawable
    {
        public const float MIN_HEIGHT = 170;
        public const float MAX_HEIGHT = 236;

        private const float min_cover_height = 70;
        private const float max_cover_height = 108;

        // What's under the cover: the space before the content, the content (two lines, or a player with a progress bar), and the buttons.
        private const float below_cover = MIN_HEIGHT - min_cover_height;

        public abstract NowCardKind Kind { get; }

        /// <summary>
        /// Where the card goes in the grid: lower first (what's easiest to join first).
        /// </summary>
        public abstract int Priority { get; }

        /// <summary>
        /// Words the search box matches: player names, room names, beatmap titles.
        /// </summary>
        public abstract IEnumerable<string> SearchTerms { get; }

        /// <summary>
        /// Called when <see cref="Priority"/> or <see cref="SearchTerms"/> change, so the grid can sort and filter again.
        /// </summary>
        public Action? Changed;

        [Resolved]
        protected OverlayColourProvider ColourProvider { get; private set; } = null!;

        [Resolved]
        protected OsuColour Colours { get; private set; } = null!;

        private Container cover = null!;
        private Container coverContainer = null!;
        private Container badgeHolder = null!;
        private TruncatingSpriteText title = null!;
        private TruncatingSpriteText subtitle = null!;
        private FillFlowContainer buttons = null!;

        /// <summary>
        /// The space between the cover and the buttons.
        /// </summary>
        protected FillFlowContainer Content { get; private set; } = null!;

        protected NowCard()
        {
            Height = MAX_HEIGHT;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 10;

            InternalChildren = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = ColourProvider.Background3,
                },
                cover = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = max_cover_height,
                    // Pictures keep their proportions, so they are larger than this.
                    Masking = true,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = ColourProvider.Background2,
                        },
                        coverContainer = new Container { RelativeSizeAxes = Axes.Both },
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = ColourInfo.GradientVertical(Color4.Black.Opacity(0.1f), Color4.Black.Opacity(0.8f)),
                        },
                        badgeHolder = new Container
                        {
                            AutoSizeAxes = Axes.Both,
                            Margin = new MarginPadding(8),
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding { Horizontal = 12, Bottom = 6 },
                            Children = new Drawable[]
                            {
                                title = new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                                },
                                subtitle = new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = Color4.White.Opacity(0.85f),
                                },
                            },
                        },
                    },
                },
                Content = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Padding = new MarginPadding { Horizontal = 12, Top = max_cover_height + 8 },
                },
                buttons = new FillFlowContainer
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Padding = new MarginPadding(12),
                },
            };
        }

        protected void SetCover(APIBeatmapSet? set)
        {
            if (set == null)
                return;

            SetCover(new UpdateableOnlineBeatmapSetCover(timeBeforeLoad: 0)
            {
                RelativeSizeAxes = Axes.Both,
                OnlineInfo = set,
            });
        }

        protected void SetCover(Drawable cover) => coverContainer.Child = cover;

        protected void SetBadge(LocalisableString text, Color4 background, Color4 foreground) => badgeHolder.Child = new CircularContainer
        {
            AutoSizeAxes = Axes.Both,
            Masking = true,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = background,
                },
                new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 8, Vertical = 3 },
                    Text = text.ToUpper(),
                    Font = OsuFont.GetFont(size: 10, weight: FontWeight.Bold),
                    Spacing = new Vector2(0.8f, 0),
                    Colour = foreground,
                },
            },
        };

        protected void SetTitle(LocalisableString text, LocalisableString sub)
        {
            title.Text = text;
            subtitle.Text = sub;
        }

        /// <summary>
        /// The buttons along the bottom, sharing the width. The first is <paramref name="primary"/> (filled with the highlight).
        /// </summary>
        protected void SetButtons(bool primary, params (LocalisableString text, Action action)[] list)
        {
            buttons.Clear();

            float width = 1f / list.Length;

            for (int i = 0; i < list.Length; i++)
            {
                var (text, action) = list[i];
                var button = new RoundedButton
                {
                    RelativeSizeAxes = Axes.X,
                    Width = width,
                    Height = 28,
                    Text = text,
                    Action = action,
                };

                if (i == 0 && primary)
                    button.BackgroundColour = ColourProvider.Highlight1;
                else
                    button.BackgroundColour = ColourProvider.Background1;

                buttons.Add(button);
            }

            // Make room for the spacing between them.
            buttons.Padding = new MarginPadding { Horizontal = 12, Bottom = 10, Right = 12 + buttons.Spacing.X * (list.Length - 1) };
        }

        protected override void Update()
        {
            base.Update();

            float coverHeight = Math.Clamp(DrawHeight - below_cover, min_cover_height, max_cover_height);

            if (cover.Height != coverHeight)
            {
                cover.Height = coverHeight;
                Content.Padding = new MarginPadding { Horizontal = 12, Top = coverHeight + 8 };
            }
        }

        /// <summary>
        /// A line of small dim text, for <see cref="Content"/>.
        /// </summary>
        protected TruncatingSpriteText Line(LocalisableString text = default) => new TruncatingSpriteText
        {
            RelativeSizeAxes = Axes.X,
            Text = text,
            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
            Colour = ColourProvider.Content2,
        };

        protected static string Stars(double stars) => $@"{stars:0.00}★";

        protected static string MapTitle(APIBeatmap beatmap)
        {
            var set = beatmap.BeatmapSet;
            return set == null ? beatmap.DifficultyName : $@"{set.Artist} - {set.Title}";
        }

        protected static IEnumerable<string> Words(params string?[] terms) => terms.Where(t => !string.IsNullOrEmpty(t))!;
    }
}
