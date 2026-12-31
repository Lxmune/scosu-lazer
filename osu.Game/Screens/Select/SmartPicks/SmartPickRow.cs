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
    /// One pick as a compact table row: the cover thumbnail and song, then its numbers in columns that line up with
    /// <see cref="SmartPickTableHeader"/>, and a button that downloads the map or, once it is there, plays it.
    /// </summary>
    public partial class SmartPickRow : OsuClickableContainer
    {
        public const float ROW_HEIGHT = 48;

        private const float thumb_width = 66;
        private const float narrow_thumb_width = 48;
        private const float thumb_gap = 10;

        private static readonly Color4 row_bg = Color4Extensions.FromHex(@"221e31");
        private static readonly Color4 row_selected_bg = Color4Extensions.FromHex(@"3a2f5c");
        private static readonly Color4 row_hover_bg = Color4Extensions.FromHex(@"2e2842");
        private static readonly Color4 mint_colour = Color4Extensions.FromHex(@"81f5d0");
        private static readonly Color4 sub_colour = Color4Extensions.FromHex(@"b9b1d0");

        public APISmartPick Pick { get; }

        /// <summary>
        /// Called on a double click and by the button at the end: play the map, or get it first.
        /// </summary>
        public Action? Confirmed { get; set; }

        private SmartPickMapState mapState;

        /// <summary>
        /// Whether the map is installed or on its way.
        /// </summary>
        public SmartPickMapState MapState
        {
            get => mapState;
            set
            {
                if (mapState == value)
                    return;

                mapState = value;

                if (actionButton != null)
                    actionButton.MapState = value;
            }
        }

        private SmartPickActionButton? actionButton;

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
        private Container selectionBorder = null!;
        private Box backgroundBox = null!;
        private Container thumbnail = null!;
        private Container songText = null!;
        private OsuSpriteText gainPerMinuteText = null!;
        private GridContainer columns = null!;
        private Drawable[] cells = null!;
        private SmartPickTableHeader.ColumnTier? appliedTier;
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        public SmartPickRow(APISmartPick pick)
        {
            Pick = pick;
            RelativeSizeAxes = Axes.X;
            Height = ROW_HEIGHT;
            TooltipText = pick.Reason;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            string kind = SmartPicksFormatting.GetKind(Pick);
            Color4 kindColour = SmartPicksFormatting.GetKindColour(kind);
            StarPill starPill;

            Child = cardContainer = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 9,
                Children = new Drawable[]
                {
                    backgroundBox = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = row_bg,
                    },
                    // The pick's kind, as a thin strip on the left edge.
                    new Circle
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        X = 3,
                        Width = 3,
                        Height = ROW_HEIGHT - 22,
                        Colour = kindColour,
                    },
                    columns = new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding
                        {
                            Left = SmartPickTableHeader.ROW_PADDING_LEFT,
                            Right = SmartPickTableHeader.ROW_PADDING_RIGHT,
                        },
                        RowDimensions = new[] { new Dimension() },
                        ColumnDimensions = SmartPickTableHeader.CreateColumnDimensions(SmartPickTableHeader.ColumnTier.Full),
                        Content = new[]
                        {
                            cells = new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Children = new Drawable[]
                                    {
                                        thumbnail = new Container
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Width = thumb_width,
                                            Height = ROW_HEIGHT - 10,
                                            Masking = true,
                                            CornerRadius = 6,
                                            Children = new Drawable[]
                                            {
                                                // Seen while the cover loads, and for sets without one.
                                                new Box
                                                {
                                                    RelativeSizeAxes = Axes.Both,
                                                    Colour = ColourInfo.GradientHorizontal(kindColour.Opacity(0.35f), kindColour.Opacity(0.08f)),
                                                },
                                                new UpdateableOnlineBeatmapSetCover(BeatmapSetCoverType.Card, timeBeforeLoad: 0, timeBeforeUnload: 60_000)
                                                {
                                                    Anchor = Anchor.Centre,
                                                    Origin = Anchor.Centre,
                                                    RelativeSizeAxes = Axes.Both,
                                                    Size = new Vector2(1.02f),
                                                    OnlineInfo = SmartPicksFormatting.CreateCoverInfo(Pick.BeatmapSetId),
                                                },
                                            }
                                        },
                                        songText = new Container
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Padding = new MarginPadding { Left = thumb_width + thumb_gap, Right = 10 },
                                            Child = new FillFlowContainer
                                            {
                                                Anchor = Anchor.CentreLeft,
                                                Origin = Anchor.CentreLeft,
                                                RelativeSizeAxes = Axes.X,
                                                AutoSizeAxes = Axes.Y,
                                                Direction = FillDirection.Vertical,
                                                Spacing = new Vector2(0, 1),
                                                Children = new Drawable[]
                                                {
                                                    new TruncatingSpriteText
                                                    {
                                                        RelativeSizeAxes = Axes.X,
                                                        Text = Pick.Title,
                                                        Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
                                                        Colour = Color4.White,
                                                    },
                                                    new TruncatingSpriteText
                                                    {
                                                        RelativeSizeAxes = Axes.X,
                                                        Text = $@"{Pick.Difficulty}  ·  {Pick.Artist}",
                                                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                                        Colour = sub_colour,
                                                    },
                                                }
                                            }
                                        },
                                    }
                                },
                                starPill = new StarPill(12)
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                },
                                createValueText(SmartPicksFormatting.FormatLength(Pick.LengthSeconds), sub_colour),
                                createValueText(Pick.BestScore > 0 ? SmartPicksFormatting.FormatGain(Pick.BestScore).TrimStart('+') : @"—", sub_colour),
                                createValueText(formatGain(SmartPicksFormatting.GetLikelyGain(Pick)), mint_colour, size: 17),
                                createValueText(formatGain(Pick.EstimatedGain), sub_colour),
                                gainPerMinuteText = createValueText(formatGainPerMinute(Pick), sub_colour),
                                actionButton = new SmartPickActionButton
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    MapState = mapState,
                                    Action = () => Confirmed?.Invoke(),
                                },
                            }
                        }
                    },
                    // Drawn on top so the cover's masking cannot break or seam the selection border.
                    selectionBorder = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 9,
                        BorderThickness = 2,
                        BorderColour = Color4.Transparent,
                        Alpha = 0,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Alpha = 0,
                            AlwaysPresent = true,
                        },
                    },
                }
            };

            starPill.SetStars(Pick.Stars, colours);
        }

        protected override void Update()
        {
            base.Update();

            var tier = SmartPickTableHeader.GetTier(DrawWidth);

            if (tier == appliedTier)
                return;

            appliedTier = tier;
            columns.ColumnDimensions = SmartPickTableHeader.CreateColumnDimensions(tier);
            SmartPickTableHeader.ApplyColumnVisibility(cells, tier);

            float thumbWidth = tier == SmartPickTableHeader.ColumnTier.Narrow ? narrow_thumb_width : thumb_width;
            thumbnail.Width = thumbWidth;
            songText.Padding = new MarginPadding { Left = thumbWidth + thumb_gap, Right = 10 };
        }

        private static OsuSpriteText createValueText(string text, Color4 colour, float size = 15) => new OsuSpriteText
        {
            Anchor = Anchor.CentreRight,
            Origin = Anchor.CentreRight,
            Text = text,
            Font = OsuFont.GetFont(size: size, weight: FontWeight.Bold),
            Colour = colour,
        };

        private static string formatGain(long gain) => gain > 0 ? SmartPicksFormatting.FormatGain(gain) : @"—";

        /// <summary>
        /// The likely gain per minute of play without the "/ min" suffix the column header already gives, or a dash when unknown.
        /// </summary>
        private static string formatGainPerMinute(APISmartPick pick)
        {
            double rate = SmartPickFilterCriteria.GainPerMinute(pick);
            return rate > 0 ? SmartPicksFormatting.FormatGain((long)Math.Round(rate)) : @"—";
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
            Confirmed?.Invoke();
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
            // Gain per minute follows the accent, as the design's purple column.
            gainPerMinuteText.Colour = SmartPickFilterCriteria.GainPerMinute(Pick) > 0 ? violet : sub_colour;
            selectionBorder.BorderColour = violet;
            selectionBorder.FadeTo(selected ? 1 : 0, duration, Easing.OutQuint);
            cardContainer.EdgeEffect = selected
                ? new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Glow,
                    Colour = violet.Opacity(0.2f),
                    Radius = 10,
                }
                : default;
        }
    }
}
