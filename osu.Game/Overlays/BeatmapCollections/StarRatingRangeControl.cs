// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Screens.Select;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// The song select star rating range slider (with its difficulty colour spectrum), for every
    /// collection screen that asks for a star range. An open end is <c>null</c>: the left end at 0
    /// means "no minimum", and the right end at ∞ means "no maximum".
    /// </summary>
    public partial class StarRatingRangeControl : CompositeDrawable
    {
        /// <summary>The right end of the slider, shown as ∞ (no maximum).</summary>
        public const double UNBOUNDED = 10.1;

        public const double STEP = 0.1;

        /// <summary>The lowest star rating asked for, or <c>null</c> for no minimum.</summary>
        public readonly Bindable<double?> Min = new Bindable<double?>();

        /// <summary>The highest star rating asked for, or <c>null</c> for no maximum.</summary>
        public readonly Bindable<double?> Max = new Bindable<double?>();

        private readonly BindableDouble lower = new BindableDouble
        {
            MinValue = 0,
            MaxValue = UNBOUNDED - STEP,
            Precision = STEP,
        };

        private readonly BindableDouble upper = new BindableDouble(UNBOUNDED)
        {
            MinValue = STEP,
            MaxValue = UNBOUNDED,
            Precision = STEP,
        };

        private bool syncing;

        public FilterControl.DifficultyRangeSlider Slider { get; }

        public StarRatingRangeControl()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            InternalChild = Slider = new FilterControl.DifficultyRangeSlider
            {
                RelativeSizeAxes = Axes.X,
                MinRange = (float)STEP,
                LowerBound = lower,
                UpperBound = upper,
            };

            // Slider -> nullable values.
            lower.BindValueChanged(_ => fromSlider());
            upper.BindValueChanged(_ => fromSlider());

            // Nullable values (set by code, presets or templates) -> slider.
            Min.BindValueChanged(_ => toSlider());
            Max.BindValueChanged(_ => toSlider());
        }

        /// <summary>Sets both ends at once without an intermediate value being reported.</summary>
        public void SetRange(double? min, double? max)
        {
            syncing = true;

            try
            {
                Min.Value = min;
                Max.Value = max;
            }
            finally
            {
                syncing = false;
            }

            toSlider();
        }

        private void fromSlider()
        {
            if (syncing) return;

            syncing = true;

            try
            {
                Min.Value = lower.Value <= 0 ? null : Math.Round(lower.Value, 1);
                Max.Value = upper.Value >= UNBOUNDED ? null : Math.Round(upper.Value, 1);
            }
            finally
            {
                syncing = false;
            }
        }

        private void toSlider()
        {
            if (syncing) return;

            syncing = true;

            try
            {
                double low = Math.Clamp(Min.Value ?? 0, 0, UNBOUNDED - STEP);
                double high = Math.Clamp(Max.Value ?? UNBOUNDED, STEP, UNBOUNDED);

                if (high < low + STEP)
                    high = Math.Min(UNBOUNDED, low + STEP);

                // Upper first when moving up, so the slider's own min-range rule never pushes the other end.
                if (low > upper.Value)
                {
                    upper.Value = high;
                    lower.Value = low;
                }
                else
                {
                    lower.Value = low;
                    upper.Value = high;
                }
            }
            finally
            {
                syncing = false;
            }
        }
    }
}
