// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.EnumExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics.Backgrounds;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Graphics.UserInterfaceV2
{
    public partial class RoundedButton : OsuButton, IFilterable, IHasTooltip
    {
        protected TrianglesV2? Triangles { get; private set; }

        protected override float HoverLayerFinalAlpha => 0;

        private Color4? triangleGradientSecondColour;
        private bool hasCustomBackgroundColour;
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        [Resolved]
        private OverlayColourProvider? overlayColourProvider { get; set; }

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public override Color4 BackgroundColour
        {
            get => base.BackgroundColour;
            set
            {
                hasCustomBackgroundColour = true;
                base.BackgroundColour = value;
                triangleGradientSecondColour = BackgroundColour.Lighten(0.2f);
                updateColours();
            }
        }

        [BackgroundDependencyLoader(true)]
        private void load()
        {
            // Many buttons have local colours, but this provides a sane default for all other cases.
            DefaultBackgroundColour = overlayColourProvider?.Colour3 ?? colours.Blue3;
            triangleGradientSecondColour ??= DefaultBackgroundColour.Lighten(0.2f);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Content.CornerRadius = 5;
            Content.CornerExponent = 2.5f;

            Add(Triangles = new TrianglesV2
            {
                Thickness = 0.02f,
                SpawnRatio = 0.6f,
                RelativeSizeAxes = Axes.Both,
                Depth = float.MaxValue,
            });

            accentHue.BindValueChanged(_ =>
            {
                DefaultBackgroundColour = overlayColourProvider?.Colour3 ?? colours.Blue3;

                if (!hasCustomBackgroundColour)
                {
                    triangleGradientSecondColour = DefaultBackgroundColour.Lighten(0.2f);
                    Background.FadeColour(IsHovered ? triangleGradientSecondColour.Value : BackgroundColour, 200, Easing.OutQuint);
                }

                updateColours();
            }, true);
        }

        /// <summary>The space kept free on each side of a text too long for the button.</summary>
        private const float min_text_margin = 5;

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            // The widths are made for English. A longer translation gets smaller rather than being cut.
            if (!AutoSizeAxes.HasFlagFast(Axes.X) && SpriteText.DrawWidth > 0)
                SpriteText.Scale = new Vector2(Math.Clamp((DrawWidth - 2 * min_text_margin) / SpriteText.DrawWidth, 0.6f, 1));
        }

        private void updateColours()
        {
            if (Triangles == null)
                return;

            Debug.Assert(triangleGradientSecondColour != null);

            Triangles.Colour = ColourInfo.GradientVertical(triangleGradientSecondColour.Value, BackgroundColour);
        }

        protected override bool OnHover(HoverEvent e)
        {
            Debug.Assert(triangleGradientSecondColour != null);

            Background.FadeColour(triangleGradientSecondColour.Value, 300, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            Background.FadeColour(BackgroundColour, 300, Easing.OutQuint);
            base.OnHoverLost(e);
        }

        public virtual IEnumerable<LocalisableString> FilterTerms => new[] { Text };

        public bool MatchingFilter
        {
            set => this.FadeTo(value ? 1 : 0);
        }

        public bool FilteringActive { get; set; }

        public virtual LocalisableString TooltipText { get; set; }
    }
}
