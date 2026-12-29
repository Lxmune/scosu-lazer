// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.Gameplay
{
    /// <summary>
    /// scosu: how a collection play session moves from one map to the next.
    /// </summary>
    public partial class CollectionPlaySettings : SettingsSubsection
    {
        protected override LocalisableString Header => ScosuCollectionsStrings.CollectionPlay;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Children = new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = ScosuCollectionsStrings.SkipResultsBetweenMaps,
                    HintText = ScosuCollectionsStrings.SkipResultsHint,
                    Current = config.GetBindable<bool>(OsuSetting.CollectionSkipResults),
                })
                {
                    Keywords = new[] { "collection", "auto", "next", "results", "skip" },
                },
                new SettingsItemV2(new FormSliderBar<int>
                {
                    Caption = ScosuCollectionsStrings.DelayBeforeTheNextMap,
                    HintText = ScosuCollectionsStrings.DelayHint,
                    Current = config.GetBindable<int>(OsuSetting.CollectionNextDelay),
                    KeyboardStep = 1,
                    LabelFormat = v => v == 0 ? ScosuCollectionsStrings.Immediately : ScosuTimeStrings.Seconds(v),
                })
                {
                    Keywords = new[] { "collection", "auto", "next", "delay", "countdown" },
                },
            };
        }
    }
}
