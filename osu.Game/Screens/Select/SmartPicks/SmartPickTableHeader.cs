// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// Fixed column labels above the <see cref="SmartPickRow"/> list, which sort it when clicked. The columns line up with
    /// the rows' at every width, dropping the less important ones as the table narrows.
    /// </summary>
    public partial class SmartPickTableHeader : CompositeDrawable
    {
        public const float HEADER_HEIGHT = 26;

        private static readonly Color4 label_colour = Color4Extensions.FromHex(@"b7b2cb");

        private GridContainer grid = null!;
        private Drawable[] cells = null!;
        private ColumnTier? appliedTier;

        private readonly List<ColumnLabel> labels = new List<ColumnLabel>();

        /// <summary>
        /// Called with the order a click on a column asks for.
        /// </summary>
        public Action<SmartPickSortMode>? SortRequested { get; set; }

        private SmartPickSortMode sort;

        /// <summary>
        /// The order in effect, marked on its column.
        /// </summary>
        public SmartPickSortMode Sort
        {
            get => sort;
            set
            {
                sort = value;

                foreach (var label in labels)
                    label.SetSort(value);
            }
        }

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
                        createSortLabel(ScosuSmartPicksStrings.HeaderStars, ScosuSmartPicksStrings.ColumnTooltip, SmartPickSortMode.Hardest, SmartPickSortMode.Easiest),
                        createSortLabel(ScosuSmartPicksStrings.HeaderLength, ScosuSmartPicksStrings.ColumnTooltip, SmartPickSortMode.Shortest, SmartPickSortMode.Longest),
                        createLabel(ScosuSmartPicksStrings.HeaderBest, Anchor.CentreRight),
                        createSortLabel(ScosuSmartPicksStrings.HeaderLikely, ScosuSmartPicksStrings.LikelyTooltip, SmartPickSortMode.LikelyGain),
                        createSortLabel(ScosuSmartPicksStrings.HeaderFullCombo, ScosuSmartPicksStrings.FullComboTooltip, SmartPickSortMode.Gain),
                        createSortLabel(ScosuSmartPicksStrings.HeaderPerMinute, ScosuSmartPicksStrings.PerMinuteTooltip, SmartPickSortMode.GainPerMinute),
                        Empty(),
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

        private ColumnLabel createSortLabel(LocalisableString text, LocalisableString tooltip, SmartPickSortMode first, SmartPickSortMode? second = null)
        {
            var label = new ColumnLabel(text, first, second)
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                TooltipText = tooltip,
            };
            label.Action = () => SortRequested?.Invoke(label.NextSort(sort));
            labels.Add(label);
            return label;
        }

        private static OsuSpriteText createLabel(LocalisableString text, Anchor anchor) => new OsuSpriteText
        {
            Anchor = anchor,
            Origin = anchor,
            Text = text,
            Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
            Spacing = new Vector2(1, 0),
            Colour = label_colour,
        };

        // Rows and header share these so their columns always line up.

        internal const float ROW_PADDING_LEFT = 10;
        internal const float ROW_PADDING_RIGHT = 14;

        internal const int COLUMN_LENGTH = 2;
        internal const int COLUMN_BEST = 3;
        internal const int COLUMN_FULL_COMBO = 5;

        internal enum ColumnTier
        {
            /// <summary>Every column (wide screens).</summary>
            Full,

            /// <summary>Tighter columns, without "Best".</summary>
            Compact,

            /// <summary>Song, stars, likely gain and gain per minute only.</summary>
            Narrow,
        }

        internal static ColumnTier GetTier(float width)
        {
            if (width <= 0 || width >= 780)
                return ColumnTier.Full;

            return width >= 640 ? ColumnTier.Compact : ColumnTier.Narrow;
        }

        /// <summary>
        /// Widths include the gap before each value column. A width of 0 hides the column.
        /// </summary>
        internal static Dimension[] CreateColumnDimensions(ColumnTier tier)
        {
            float[] widths = tier switch
            {
                // Stars, length, best, likely, full combo, per minute, button.
                ColumnTier.Compact => new[] { 72f, 56, 0, 80, 74, 76, 44 },
                ColumnTier.Narrow => new[] { 70f, 0, 0, 78, 0, 74, 42 },
                _ => new[] { 78f, 64, 80, 86, 80, 82, 48 },
            };

            return widths.Select(width => new Dimension(GridSizeMode.Absolute, width)).Prepend(new Dimension()).ToArray();
        }

        internal static bool IsColumnVisible(int column, ColumnTier tier) => column switch
        {
            COLUMN_BEST => tier == ColumnTier.Full,
            COLUMN_LENGTH or COLUMN_FULL_COMBO => tier != ColumnTier.Narrow,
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

        private partial class ColumnLabel : OsuClickableContainer
        {
            private readonly LocalisableString title;
            private readonly SmartPickSortMode first;
            private readonly SmartPickSortMode? second;
            private readonly OsuSpriteText label;
            private bool active;

            public ColumnLabel(LocalisableString title, SmartPickSortMode first, SmartPickSortMode? second)
            {
                this.title = title;
                this.first = first;
                this.second = second;
                AutoSizeAxes = Axes.X;
                RelativeSizeAxes = Axes.Y;
                Child = label = createLabel(title, Anchor.CentreRight);
            }

            /// <summary>
            /// The other direction if there is one, otherwise back to the recommended order.
            /// </summary>
            public SmartPickSortMode NextSort(SmartPickSortMode current)
            {
                if (current != first)
                    return first;

                return second ?? SmartPickSortMode.Recommended;
            }

            public void SetSort(SmartPickSortMode current)
            {
                active = current == first || current == second;
                bool ascending = current is SmartPickSortMode.Shortest or SmartPickSortMode.Easiest;
                label.Text = active ? LocalisableString.Interpolate($@"{(ascending ? @"↑" : @"↓")}{title}") : title;
                updateColour();
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateColour();
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateColour();
                base.OnHoverLost(e);
            }

            private void updateColour() => label.Colour = active || IsHovered ? Color4.White : label_colour;
        }
    }
}
