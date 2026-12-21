// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Screens.Menu;

namespace osu.Game.Overlays.Settings.Sections.UserInterface
{
    /// <summary>
    /// scosu: customization settings for the main menu bottom-right chat card.
    /// </summary>
    public partial class MenuChatSettings : SettingsSubsection
    {
        protected override LocalisableString Header => ScosuMenuStrings.MenuChatHeader;

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            Children = new Drawable[]
            {
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = ScosuMenuStrings.MenuChatVisible,
                    Current = config.GetBindable<bool>(OsuSetting.ScosuMenuChatVisible),
                })
                {
                    Keywords = [@"chat", @"menu", @"general"],
                },
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = ScosuMenuStrings.MenuChatChannelBar,
                    Current = config.GetBindable<bool>(OsuSetting.ScosuMenuChatShowChannelBar),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = ScosuMenuStrings.MenuChatCompactLayout,
                    Current = config.GetBindable<bool>(OsuSetting.ScosuMenuChatCompactLayout),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = ScosuMenuStrings.MenuChatTimestamps,
                    Current = config.GetBindable<bool>(OsuSetting.ScosuMenuChatShowTimestamps),
                }),
                new SettingsItemV2(new FormCheckBox
                {
                    Caption = ScosuMenuStrings.MenuChatQuickCommands,
                    Current = config.GetBindable<bool>(OsuSetting.ScosuMenuChatShowQuickCommands),
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = ScosuMenuStrings.MenuChatOpacity,
                    Current = config.GetBindable<float>(OsuSetting.ScosuMenuChatOpacity),
                    DisplayAsPercentage = true,
                    KeyboardStep = 0.05f,
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = ScosuMenuStrings.MenuChatWidth,
                    Current = config.GetBindable<float>(OsuSetting.ScosuMenuChatWidth),
                    KeyboardStep = 10f,
                    LabelFormat = v => $"{v:0}px",
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = ScosuMenuStrings.MenuChatHeight,
                    Current = config.GetBindable<float>(OsuSetting.ScosuMenuChatHeight),
                    KeyboardStep = 10f,
                    LabelFormat = v => $"{v:0}px",
                }),
                new SettingsItemV2(new FormSliderBar<float>
                {
                    Caption = ScosuMenuStrings.MenuChatFontSize,
                    Current = config.GetBindable<float>(OsuSetting.ScosuMenuChatFontSize),
                    KeyboardStep = 0.5f,
                    LabelFormat = v => $"{v:0.#}px",
                }),
            };
        }
    }
}
