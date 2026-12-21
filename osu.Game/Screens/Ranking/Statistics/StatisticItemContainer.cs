// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Game.Screens.Menu;
using osuTK.Graphics;

namespace osu.Game.Screens.Ranking.Statistics
{
    /// <summary>
    /// Wraps a <see cref="StatisticItem"/> to add a header and suitable layout for use in <see cref="ResultsScreen"/>.
    /// </summary>
    internal partial class StatisticItemContainer : CompositeDrawable
    {
        /// <summary>
        /// scosu: the height of the card's own content, its header and padding included.
        /// </summary>
        public float ContentHeight => content.DrawHeight;

        /// <summary>
        /// scosu: the least height of the card, so it lines up with the cards next to it.
        /// </summary>
        public float MinimumHeight
        {
            set => minimumHeight.Height = value;
        }

        /// <summary>
        /// scosu: whether the card takes the panel's whole width, rather than one of its two columns.
        /// </summary>
        public readonly bool FullWidth;

        private readonly Container card;
        private readonly Box cardBackground;
        private readonly Box topFade;
        private readonly Box bottomFade;
        private readonly Container content;
        private readonly Container minimumHeight;

        /// <summary>
        /// Creates a new <see cref="StatisticItemContainer"/>.
        /// </summary>
        /// <param name="item">The <see cref="StatisticItem"/> to display.</param>
        public StatisticItemContainer(StatisticItem item)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            Padding = new MarginPadding(5);
            Width = item.FullWidth ? 1 : 0.5f;
            FullWidth = item.FullWidth;

            InternalChild = card = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = 16,
                CornerExponent = 2.5f,
                BorderThickness = 1f,
                BorderColour = Color4.White.Opacity(0.06f),
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Colour = Color4.Black.Opacity(0.32f),
                    Radius = 10,
                },
                Children = new[]
                {
                    cardBackground = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    // scosu: an empty space as tall as the card must be (the content takes the rest).
                    minimumHeight = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                    },
                    content = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding(2),
                        Children = new[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Padding = new MarginPadding(15) { Top = 40 },
                                Child = item.CreateContent()
                            },
                        }
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Children = new Drawable[]
                        {
                            topFade = new Box
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 30,
                            },
                            bottomFade = new Box
                            {
                                Anchor = Anchor.BottomLeft,
                                Origin = Anchor.BottomLeft,
                                RelativeSizeAxes = Axes.X,
                                Height = 20,
                            },
                        }
                    },
                    LocalisableString.IsNullOrEmpty(item.Name)
                        ? Empty()
                        : new StatisticItemHeader
                        {
                            Text = item.Name,
                            Margin = new MarginPadding
                            {
                                Horizontal = 12,
                                Top = 8,
                            }
                        },
                }
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // scosu: neutral dark charcoal cards with gentle depth and a quiet hairline border.
            Color4 top = Color4Extensions.FromHex("#1c1c20").Opacity(0.95f);
            Color4 bottom = Color4Extensions.FromHex("#17171b").Opacity(0.98f);

            cardBackground.Colour = ColourInfo.GradientVertical(top, bottom);
            topFade.Colour = ColourInfo.GradientVertical(top, top.Opacity(0));
            bottomFade.Colour = ColourInfo.GradientVertical(bottom.Opacity(0), bottom);
            card.BorderColour = Color4.White.Opacity(0.06f);
        }
    }
}
