// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings.Sections.Gameplay
{
    /// <summary>
    /// scosu: how a collection play session moves from one map to the next.
    /// </summary>
    public partial class CollectionPlaySettings : SettingsSubsection
    {
        protected override LocalisableString Header => @"Collection play";

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Children = new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = @"Skip results between maps",
                    HintText = @"After passing a map in a collection, go straight to the next one. Scores are still saved and submitted, and the collection's total results are shown at the end.",
                    Current = config.GetBindable<bool>(OsuSetting.CollectionSkipResults),
                })
                {
                    Keywords = new[] { "collection", "auto", "next", "results", "skip" },
                },
                new SettingsItemV2(new FormSliderBar<int>
                {
                    Caption = @"Delay before the next map",
                    HintText = @"How long the ""Up next"" screen waits after a pass before starting the next map. 0 starts it immediately.",
                    Current = config.GetBindable<int>(OsuSetting.CollectionNextDelay),
                    KeyboardStep = 1,
                    LabelFormat = v => v == 0 ? @"Immediately" : $@"{v}s",
                })
                {
                    Keywords = new[] { "collection", "auto", "next", "delay", "countdown" },
                },
            };
        }
    }
}
