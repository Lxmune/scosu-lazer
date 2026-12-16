// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// One pick in the list: the kind's colour on the left edge, the map, and the gain with its short reason.
    /// </summary>
    public partial class SmartPickRow : OsuClickableContainer
    {
        public const float ROW_HEIGHT = 74;

        private static readonly Color4 row_bg = Color4Extensions.FromHex(@"221e31");
        private static readonly Color4 row_selected_bg = Color4Extensions.FromHex(@"3a2f5c");
        private static readonly Color4 row_hover_bg = Color4Extensions.FromHex(@"2e2842");
        private static readonly Color4 mint_colour = Color4Extensions.FromHex(@"81f5d0");
        private static readonly Color4 sub_colour = Color4Extensions.FromHex(@"b9b1d0");

        public APISmartPick Pick { get; }

        public Action<APISmartPick>? OnDoubleClicked { get; init; }

        private bool selected;

        public bool Selected
        {
            get => selected;
            set
            {
                if (selected == value)
                    return;

                selected = value;

                if (IsLoaded)
                    updateAppearance(animate: true);
            }
        }

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private Container cardContainer = null!;
        private Box backgroundBox = null!;
        private Box coverFade = null!;
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        public SmartPickRow(APISmartPick pick)
        {
            Pick = pick;
            RelativeSizeAxes = Axes.X;
            Height = ROW_HEIGHT;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            string kind = SmartPicksFormatting.GetKind(Pick);
            StarPill starPill;

            Child = cardContainer = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 12,
                BorderThickness = 2,
                BorderColour = Color4.Transparent,
                Children = new Drawable[]
                {
                    backgroundBox = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = row_bg,
                    },
                    // The cover fades into the row from the left, behind the text.
                    new Container
                    {
                        RelativeSizeAxes = Axes.Y,
                        Width = 190,
                        // Covers are wider than this slot: without masking their edge shows past the fade.
                        Masking = true,
                        Children = new Drawable[]
                        {
                            // Seen while the cover loads, and for sets without one.
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ColourInfo.GradientHorizontal(SmartPicksFormatting.GetKindColour(kind).Opacity(0.22f), row_bg),
                            },
                            new UpdateableOnlineBeatmapSetCover(BeatmapSetCoverType.Card, timeBeforeLoad: 0, timeBeforeUnload: 60_000)
                            {
                                RelativeSizeAxes = Axes.Both,
                                OnlineInfo = SmartPicksFormatting.CreateCoverInfo(Pick.BeatmapSetId),
                            },
                            coverFade = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                            },
                        }
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.Y,
                        Width = 4,
                        Colour = SmartPicksFormatting.GetKindColour(kind),
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 22, Right = 18 },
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
                                    Direction = FillDirection.Vertical,
                                    Padding = new MarginPadding { Right = 12 },
                                    Spacing = new Vector2(0, 5),
                                    Children = new Drawable[]
                                    {
                                        new TruncatingSpriteText
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Text = Pick.Title,
                                            Font = OsuFont.GetFont(size: 18, weight: FontWeight.Bold),
                                            Colour = Color4.White,
                                            Shadow = true,
                                        },
                                        new GridContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                                            ColumnDimensions = new[]
                                            {
                                                new Dimension(GridSizeMode.AutoSize),
                                                new Dimension(GridSizeMode.Absolute, 7),
                                                new Dimension(),
                                            },
                                            Content = new[]
                                            {
                                                new Drawable[]
                                                {
                                                    starPill = new StarPill(12),
                                                    Empty(),
                                                    new TruncatingSpriteText
                                                    {
                                                        Anchor = Anchor.CentreLeft,
                                                        Origin = Anchor.CentreLeft,
                                                        RelativeSizeAxes = Axes.X,
                                                        Text = $@"{Pick.Difficulty}  ·  {Pick.Artist}",
                                                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                                        Colour = sub_colour,
                                                        Shadow = true,
                                                    }
                                                }
                                            }
                                        }
                                    }
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 3),
                                    Children = new Drawable[]
                                    {
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.TopRight,
                                            Origin = Anchor.TopRight,
                                            Text = SmartPicksFormatting.FormatGain(Pick.EstimatedGain),
                                            Font = OsuFont.GetFont(size: 21, weight: FontWeight.Bold),
                                            Colour = mint_colour,
                                        },
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.TopRight,
                                            Origin = Anchor.TopRight,
                                            Text = Pick.Reason,
                                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                            Colour = sub_colour,
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            };

            starPill.SetStars(Pick.Stars, colours);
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

        protected override bool OnDoubleClick(DoubleClickEvent e)
        {
            OnDoubleClicked?.Invoke(Pick);
            return true;
        }

        private void updateAppearance(bool animate)
        {
            double duration = animate ? 140 : 0;
            Color4 violet = ScosuMenuStyle.HueColour(accentHue.Value, 1.0f, 0.79f);

            Color4 targetBg = selected
                ? row_selected_bg
                : IsHovered
                    ? row_hover_bg
                    : row_bg;

            backgroundBox.FadeColour(targetBg, duration, Easing.OutQuint);
            // A gradient can't be faded: set it, it follows the row's colour closely enough.
            coverFade.Colour = ColourInfo.GradientHorizontal(targetBg.Opacity(0.7f), targetBg);
            cardContainer.MoveToX(selected ? -8 : 0, duration, Easing.OutQuint);
            cardContainer.BorderColour = selected ? violet : Color4.Transparent;
            cardContainer.EdgeEffect = selected
                ? new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Glow,
                    Colour = violet.Opacity(0.25f),
                    Radius = 16,
                }
                : default;
        }
    }
}
