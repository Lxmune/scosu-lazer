// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// A compact sheared control for the Smart Picks filter bar: a toggle, or a value that cycles on click
    /// (left click for the next value, right click for the previous one). It never opens a popup, so nothing can be clipped.
    /// </summary>
    public partial class SmartPickFilterButton : OsuClickableContainer
    {
        public const float HEIGHT = 40;

        private static readonly Color4 inactive_bg = Color4.White.Opacity(0.08f);
        private static readonly Color4 hover_bg = Color4.White.Opacity(0.16f);
        private static readonly Color4 inactive_text = Color4Extensions.FromHex(@"d7d2e8");

        /// <summary>
        /// Called on a right click, to step back through a cycle.
        /// </summary>
        public Action? SecondaryAction { get; set; }

        private bool active;

        /// <summary>
        /// Whether the control is away from its default (highlighted like a selected option).
        /// </summary>
        public bool Active
        {
            get => active;
            set
            {
                if (active == value)
                    return;

                active = value;

                if (IsLoaded)
                    updateAppearance(animate: true);
            }
        }

        private LocalisableString text = string.Empty;

        public LocalisableString Text
        {
            get => text;
            set
            {
                text = value;

                if (label != null)
                    updateLabel();
            }
        }

        private IconUsage? icon;

        public IconUsage? Icon
        {
            get => icon;
            set
            {
                icon = value;

                if (iconSprite != null)
                    updateIcon();
            }
        }

        private Container shearedBox = null!;
        private Box background = null!;
        private SpriteIcon? iconSprite;
        private OsuSpriteText? label;

        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        public SmartPickFilterButton(float width)
        {
            Width = width;
            Height = HEIGHT;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Child = shearedBox = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Shear = OsuGame.SHEAR,
                Masking = true,
                CornerRadius = 9,
                BorderColour = Color4.Transparent,
                BorderThickness = 1.5f,
                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = inactive_bg,
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Shear = -OsuGame.SHEAR,
                        Spacing = new Vector2(6, 0),
                        Children = new Drawable[]
                        {
                            iconSprite = new SpriteIcon
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(12),
                            },
                            label = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = text,
                                Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
                            },
                        }
                    }
                }
            };

            updateIcon();
            updateLabel();
        }

        private void updateLabel()
        {
            if (label == null)
                return;

            label.Text = text;
            // An empty label would still add the flow's spacing beside the icon.
            label.BypassAutoSizeAxes = LocalisableString.IsNullOrEmpty(text) ? Axes.Both : Axes.None;
            label.Alpha = LocalisableString.IsNullOrEmpty(text) ? 0 : 1;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            accentHue.BindValueChanged(_ => updateAppearance(animate: false), true);
            Enabled.BindValueChanged(_ => updateAppearance(animate: true));
        }

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (e.Button == MouseButton.Right && Enabled.Value && SecondaryAction != null)
            {
                SecondaryAction();
                return true;
            }

            return base.OnMouseDown(e);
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

        private void updateIcon()
        {
            if (iconSprite == null)
                return;

            if (icon is IconUsage usage)
            {
                iconSprite.Icon = usage;
                iconSprite.Show();
            }
            else
                iconSprite.Hide();

            // A hidden icon still takes its size in the flow, so drop it entirely when unused.
            iconSprite.BypassAutoSizeAxes = icon == null ? Axes.Both : Axes.None;
        }

        private void updateAppearance(bool animate)
        {
            double duration = animate ? 130 : 0;
            Color4 violet = ScosuMenuStyle.HueColour(accentHue.Value, 1.0f, 0.79f);
            Color4 violetText = ScosuMenuStyle.HueColour(accentHue.Value, 1.0f, 0.88f);

            Color4 bg = active
                ? violet.Opacity(IsHovered && Enabled.Value ? 0.32f : 0.22f)
                : IsHovered && Enabled.Value ? hover_bg : inactive_bg;

            background.FadeColour(bg, duration, Easing.OutQuint);
            shearedBox.BorderColour = active ? violet.Opacity(0.75f) : Color4.Transparent;

            Color4 fg = active ? violetText : IsHovered && Enabled.Value ? Color4.White : inactive_text;
            label?.FadeColour(fg, duration, Easing.OutQuint);
            iconSprite?.FadeColour(fg, duration, Easing.OutQuint);

            this.FadeTo(Enabled.Value ? 1f : 0.45f, duration, Easing.OutQuint);
        }
    }
}
