// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Overlays;
using osu.Game.Screens.Menu;

namespace osu.Game.Screens.Ranking.Statistics
{
    public partial class StatisticItemHeader : CompositeDrawable, IHasText
    {
        public LocalisableString Text
        {
            get => text;
            set
            {
                if (text == value) return;

                text = value;
                if (IsLoaded)
                    spriteText.Text = value;
            }
        }

        private LocalisableString text;
        private OsuSpriteText spriteText = null!;
        private Box underline = null!;
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider? colourProvider)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            InternalChildren = new Drawable[]
            {
                new Container
                {
                    AutoSizeAxes = Axes.Both,
                    Margin = new MarginPadding
                    {
                        Bottom = 20,
                    },
                    Children = new Drawable[]
                    {
                        spriteText = new OsuSpriteText
                        {
                            Text = text,
                            Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                        },
                        underline = new Box
                        {
                            Anchor = Anchor.BottomCentre,
                            Origin = Anchor.TopCentre,
                            Margin = new MarginPadding { Top = 4 },
                            RelativeSizeAxes = Axes.X,
                            Height = 2,
                            Colour = colourProvider?.Highlight1 ?? ScosuMenuStyle.VIOLET,
                        }
                    }
                }
            };

            if (colourProvider == null)
                accentHue.BindValueChanged(_ => underline.Colour = ScosuMenuStyle.VIOLET, true);
        }
    }
}
