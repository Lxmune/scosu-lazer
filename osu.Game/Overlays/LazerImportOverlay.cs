// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Game.Localisation;
using osu.Game.Overlays.FirstRunSetup;

namespace osu.Game.Overlays
{
    /// <summary>
    /// The import from osu!lazer on its own, for after the first-run setup.
    /// </summary>
    public partial class LazerImportOverlay : WizardOverlay
    {
        public LazerImportOverlay()
            : base(OverlayColourScheme.Purple)
        {
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            AddStep<ScreenImportFromLazer>();

            Header.Title = ScosuImportStrings.Header;
            Header.Description = ScosuImportStrings.HeaderDescription;
        }

        protected override void PopOut()
        {
            // Start over next time, as osu!lazer's library may have changed by then.
            if (CurrentStepIndex != null)
                ShowNextStep();

            base.PopOut();
        }
    }
}
