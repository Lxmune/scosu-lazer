// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Select.SmartPicks;

namespace osu.Game.Screens.Select
{
    public partial class FooterButtonSmartPicks : ScreenFooterButton
    {
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        public FooterButtonSmartPicks(SmartPicksOverlay overlay)
            : base(overlay)
        {
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Text = ScosuSmartPicksStrings.SmartPicks;
            Icon = FontAwesome.Solid.Star;
            updateAccentColour();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            accentHue.BindValueChanged(_ => updateAccentColour());
        }

        private void updateAccentColour()
        {
            AccentColour = ScosuMenuStyle.HueColour(accentHue.Value, 1.0f, 0.79f);
        }
    }
}
