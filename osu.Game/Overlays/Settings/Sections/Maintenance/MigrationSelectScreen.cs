// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.IO;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Game.Database;
using osu.Game.IO;
using osu.Game.Localisation;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Settings.Sections.General;

namespace osu.Game.Overlays.Settings.Sections.Maintenance
{
    public partial class MigrationSelectScreen : DirectorySelectScreen
    {
        [Resolved]
        private Storage storage { get; set; }

        [Resolved]
        private OsuGameBase game { get; set; }

        [Resolved]
        private GameHost host { get; set; }

        [Resolved(canBeNull: true)]
        private IDialogOverlay dialogOverlay { get; set; }

        [Resolved(canBeNull: true)]
        private LazerImportManager lazerImportManager { get; set; }

        protected override DirectoryInfo InitialPath => new DirectoryInfo(storage.GetFullPath(string.Empty)).Parent;

        public override bool AllowExternalScreenChange => false;

        public override bool DisallowExternalBeatmapRulesetChanges => true;

        public override bool HideOverlaysOnEnter => true;

        public override LocalisableString HeaderText => MaintenanceSettingsStrings.SelectNewLocation;

        protected override void OnSelection(DirectoryInfo directory)
        {
            var target = directory;

            try
            {
                // Its files are in folders next to the library, where nothing else belongs.
                if (target.Parent is DirectoryInfo parent && lazerImportManager?.IsLibraryOfLazer(parent.FullName) == true
                                                          && File.Exists(Path.Combine(parent.FullName, OsuGameBase.CLIENT_DATABASE_FILENAME)))
                {
                    offerImport(parent.FullName);
                    return;
                }

                var directoryInfos = target.GetDirectories();
                var fileInfos = target.GetFiles();

                if (directoryInfos.Length > 0 || fileInfos.Length > 0 || target.Parent == null)
                {
                    // Quick test for whether there's already an osu! install at the target path.
                    if (fileInfos.Any(f => f.Name == OsuGameBase.CLIENT_DATABASE_FILENAME))
                    {
                        if (lazerImportManager?.IsLibraryOfLazer(target.FullName) == true)
                        {
                            offerImport(target.FullName);
                            return;
                        }

                        dialogOverlay.Push(new ConfirmDialog(MaintenanceSettingsStrings.TargetDirectoryAlreadyInstalledOsu, () =>
                            {
                                (storage as OsuStorage)?.ChangeDataPath(target.FullName);
                                game.RestartAppWhenExited();
                                game.Exit();
                            },
                            () => { }));

                        return;
                    }

                    target = new DirectoryInfo(Path.Combine(target.FullName, @"scosu"));
                }
            }
            catch (Exception e)
            {
                Logger.Log($"Error during migration: {e.Message}", level: LogLevel.Error);
                return;
            }

            // osu!lazer would be left without its library.
            if (dialogOverlay != null && lazerImportManager?.IsShared == true)
            {
                dialogOverlay.Push(new StopSharingDialog(lazerImportManager, ScosuImportStrings.MoveSharedHeader));
                return;
            }

            // Also where one ends up after choosing the wrong folder for an existing library: never move everything without asking.
            if (dialogOverlay == null)
                migrate(target);
            else
            {
                dialogOverlay.Push(new ConfirmDialog(MaintenanceSettingsStrings.ConfirmMigration(target.FullName), () => migrate(target))
                {
                    BodyText = MaintenanceSettingsStrings.ConfirmMigrationDescription,
                });
            }
        }

        /// <summary>
        /// Both games using one library can lose data, so the import comes first, and sharing needs holding a red button.
        /// </summary>
        private void offerImport(string folder)
        {
            if (lazerImportManager.IsShared)
            {
                dialogOverlay.Push(new StopSharingDialog(lazerImportManager, ScosuImportStrings.MoveSharedHeader));
                return;
            }

            dialogOverlay.Push(new ImportInsteadDialog(() =>
            {
                this.Exit();
                lazerImportManager.PresentImportFrom(folder);
            }, () =>
            {
                (storage as OsuStorage)?.ChangeDataPath(folder);
                game.RestartAppWhenExited();

                // Not while the dialog is being updated.
                host.UpdateThread.Scheduler.Add(() => game.Exit());
            }));
        }

        private void migrate(DirectoryInfo target)
        {
            try
            {
                // Not using CreateSubDirectory as it throws unexpectedly when attempting to create a directory when already at the root of a disk.
                // See https://cs.github.com/dotnet/runtime/blob/f1bdd5a6182f43f3928b389b03f7bc26f826c8bc/src/libraries/System.Private.CoreLib/src/System/IO/DirectoryInfo.cs#L88-L94
                Directory.CreateDirectory(target.FullName);
            }
            catch (Exception e)
            {
                Logger.Log($"Error during migration: {e.Message}", level: LogLevel.Error);
                return;
            }

            ValidForResume = false;
            BeginMigration(target);
        }

        protected virtual void BeginMigration(DirectoryInfo target) => this.Push(new MigrationRunScreen(target));
    }
}
