// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu.Hub
{
    internal partial class HubTileButton : OsuClickableContainer
    {
        internal static readonly Color4 Mint = Color4Extensions.FromHex(@"8af2cf");

        private readonly Box hover;

        public HubTileButton(LocalisableString text, Action action, bool highlighted = false)
        {
            AutoSizeAxes = Axes.X;
            Height = 23;
            Masking = true;
            CornerRadius = 5;
            Action = action;

            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = highlighted ? Mint.Opacity(0.18f) : Color4.White.Opacity(0.09f),
                },
                hover = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.White.Opacity(0.16f),
                    Alpha = 0,
                },
                new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Margin = new MarginPadding { Horizontal = 7 },
                    Font = ScosuMenuStyle.Body(11, FontWeight.SemiBold),
                    Text = text,
                    Colour = highlighted ? Mint : Color4.White,
                },
            };
        }

        protected override bool OnHover(HoverEvent e)
        {
            hover.FadeIn(100);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hover.FadeOut(100);
            base.OnHoverLost(e);
        }
    }
}
