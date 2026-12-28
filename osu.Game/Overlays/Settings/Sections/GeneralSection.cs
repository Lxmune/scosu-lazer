// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings.Sections.General;
using osu.Game.Updater;

namespace osu.Game.Overlays.Settings.Sections
{
    public partial class GeneralSection : SettingsSection
    {
        public override LocalisableString Header => CommonStrings.General;

        public override Drawable CreateIcon() => new SpriteIcon
        {
            Icon = OsuIcon.Settings
        };

        [BackgroundDependencyLoader]
        private void load(UpdateManager? updateManager, LazerImportManager? lazerImportManager)
        {
            Add(new QuickActionSettings());
            Add(new LanguageSettings());
            if (updateManager?.CanCheckForUpdate == true)
                Add(new UpdateSettings());
            if (RuntimeInfo.IsDesktop)
                Add(new InstallationSettings());
            if (RuntimeInfo.IsDesktop && lazerImportManager != null)
                Add(new LazerLibrarySettings());
        }
    }
}
