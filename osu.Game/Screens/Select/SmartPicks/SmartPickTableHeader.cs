// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// Fixed column labels above the <see cref="SmartPickRow"/> list. The columns line up with the rows' at every width,
    /// dropping the less important ones as the table narrows.
    /// </summary>
    public partial class SmartPickTableHeader : CompositeDrawable
    {
        public const float HEADER_HEIGHT = 30;

        private static readonly Color4 label_colour = Color4Extensions.FromHex(@"b7b2cb");

        private GridContainer grid = null!;
        private Drawable[] cells = null!;
        private ColumnTier? appliedTier;

        public SmartPickTableHeader()
        {
            RelativeSizeAxes = Axes.X;
            Height = HEADER_HEIGHT;

            InternalChild = grid = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Left = ROW_PADDING_LEFT, Right = ROW_PADDING_RIGHT },
                RowDimensions = new[] { new Dimension() },
                ColumnDimensions = CreateColumnDimensions(ColumnTier.Full),
                Content = new[]
                {
                    cells = new Drawable[]
                    {
                        createLabel(ScosuSmartPicksStrings.HeaderBeatmap, Anchor.CentreLeft),
                        createLabel(ScosuSmartPicksStrings.HeaderStars, Anchor.CentreRight),
                        createLabel(ScosuSmartPicksStrings.HeaderLength, Anchor.CentreRight),
                        createLabel(ScosuSmartPicksStrings.HeaderBest, Anchor.CentreRight),
                        createLabel(ScosuSmartPicksStrings.HeaderEstGain, Anchor.CentreRight),
                        createLabel(ScosuSmartPicksStrings.HeaderPerMinute, Anchor.CentreRight),
                    }
                }
            };
        }

        protected override void Update()
        {
            base.Update();

            ColumnTier tier = GetTier(DrawWidth);

            if (tier == appliedTier)
                return;

            appliedTier = tier;
            grid.ColumnDimensions = CreateColumnDimensions(tier);
            ApplyColumnVisibility(cells, tier);
        }

        private static OsuSpriteText createLabel(LocalisableString text, Anchor anchor) => new OsuSpriteText
        {
            Anchor = anchor,
            Origin = anchor,
            Text = text,
            Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
            Spacing = new Vector2(1.4f, 0),
            Colour = label_colour,
        };

        // Rows and header share these so their columns always line up.

        internal const float ROW_PADDING_LEFT = 10;
        internal const float ROW_PADDING_RIGHT = 14;

        internal const int COLUMN_SONG = 0;
        internal const int COLUMN_STARS = 1;
        internal const int COLUMN_LENGTH = 2;
        internal const int COLUMN_BEST = 3;
        internal const int COLUMN_GAIN = 4;
        internal const int COLUMN_PER_MIN = 5;

        internal enum ColumnTier
        {
            /// <summary>Every column (the table's usual ~790px).</summary>
            Full,

            /// <summary>Tighter columns, without "Best".</summary>
            Compact,

            /// <summary>Song, stars, gain and gain per minute only.</summary>
            Narrow,
        }

        internal static ColumnTier GetTier(float width)
        {
            if (width <= 0 || width >= 660)
                return ColumnTier.Full;

            return width >= 520 ? ColumnTier.Compact : ColumnTier.Narrow;
        }

        /// <summary>
        /// Widths include the gap before each value column. A width of 0 hides the column.
        /// </summary>
        internal static Dimension[] CreateColumnDimensions(ColumnTier tier)
        {
            (float stars, float length, float best, float gain, float perMin) = tier switch
            {
                ColumnTier.Compact => (74f, 58f, 0f, 96f, 80f),
                ColumnTier.Narrow => (70f, 0f, 0f, 90f, 72f),
                _ => (82f, 68f, 92f, 106f, 92f),
            };

            return new[]
            {
                new Dimension(),
                new Dimension(GridSizeMode.Absolute, stars),
                new Dimension(GridSizeMode.Absolute, length),
                new Dimension(GridSizeMode.Absolute, best),
                new Dimension(GridSizeMode.Absolute, gain),
                new Dimension(GridSizeMode.Absolute, perMin),
            };
        }

        internal static bool IsColumnVisible(int column, ColumnTier tier) => column switch
        {
            COLUMN_BEST => tier == ColumnTier.Full,
            COLUMN_LENGTH => tier != ColumnTier.Narrow,
            _ => true,
        };

        /// <summary>
        /// Hides the cells of dropped columns, which would otherwise spill out of their zero-width cell.
        /// </summary>
        internal static void ApplyColumnVisibility(Drawable[] cells, ColumnTier tier)
        {
            for (int i = 0; i < cells.Length; i++)
                cells[i].Alpha = IsColumnVisible(i, tier) ? 1 : 0;
        }
    }
}
