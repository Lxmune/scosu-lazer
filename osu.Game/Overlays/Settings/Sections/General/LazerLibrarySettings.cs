// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.General
{
    /// <summary>
    /// Importing from osu!lazer's library, or not sharing it anymore.
    /// </summary>
    public partial class LazerLibrarySettings : SettingsSubsection
    {
        protected override LocalisableString Header => ScosuImportStrings.SettingsHeader;

        [BackgroundDependencyLoader]
        private void load(LazerImportManager importManager, OsuConfigManager config, IDialogOverlay? dialogOverlay)
        {
            if (importManager.IsShared)
            {
                Add(new DangerousSettingsButtonV2
                {
                    Text = ScosuImportStrings.StopSharing,
                    Keywords = new[] { @"lazer", @"library", @"import" },
                    Action = () => dialogOverlay?.Push(new StopSharingDialog(importManager)),
                });

                Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = SettingsPanel.CONTENT_PADDING,
                    Child = new SettingsNote
                    {
                        RelativeSizeAxes = Axes.X,
                        Margin = new MarginPadding { Top = -SettingsSection.ITEM_SPACING_V2 },
                        Current = { Value = new SettingsNote.Data(importManager.HasOwnCopy ? ScosuImportStrings.OwnCopyNote : ScosuImportStrings.SharedNote, SettingsNote.Type.Warning) },
                    },
                });

                return;
            }

            Add(new SettingsButtonV2
            {
                Text = ScosuImportStrings.SettingsButton,
                Keywords = new[] { @"lazer", @"library", @"maps", @"scores", @"skins", @"collections" },
                Action = () => importManager.PresentImport?.Invoke(),
            });

            Add(new SettingsItemV2(new FormEnumDropdown<LazerImportMode>
            {
                Caption = ScosuImportStrings.StartupMode,
                HintText = ScosuImportStrings.StartupModeHint,
                Current = config.GetBindable<LazerImportMode>(OsuSetting.LazerImportMode),
            }));
        }
    }
}
