// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Localisation;
using osu.Game.Overlays.Settings;
using osu.Game.Screens.Edit.Setup;
using osuTK;

namespace osu.Game.Overlays.FirstRunSetup
{
    /// <summary>
    /// Chooses what to import from osu!lazer. A step of the first-run setup, and on its own from the settings.
    /// </summary>
    [LocalisableDescription(typeof(ScosuImportStrings), nameof(ScosuImportStrings.Header))]
    public partial class ScreenImportFromLazer : WizardScreen
    {
        [Resolved]
        private LazerImportManager importManager { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        private readonly Bindable<DirectoryInfo?> folder = new Bindable<DirectoryInfo?>();

        private FolderTextBox folderTextBox = null!;
        private ContentCheckbox[] checkboxes = null!;
        private SettingsCheckbox deletedCheckbox = null!;
        private OsuTextFlowContainer information = null!;
        private ProgressRoundedButton importButton = null!;

        private LazerLibrary? library;

        /// <summary>
        /// What can be imported. <c>null</c> while that isn't known, or there is nothing.
        /// </summary>
        private LazerImportCounts? available;

        [BackgroundDependencyLoader]
        private void load()
        {
            var content = config.Get<LazerImportContent>(OsuSetting.LazerImportContent);

            Content.Add(createText(ScosuImportStrings.Description));
            Content.Add(folderTextBox = new FolderTextBox(folder)
            {
                Label = ScosuImportStrings.FolderLabel,
                PlaceholderText = ScosuImportStrings.FolderPlaceholder,
                Description = ScosuImportStrings.FolderDescription,
            });
            Content.AddRange(checkboxes = new[]
            {
                new ContentCheckbox(CommonStrings.Beatmaps, LazerImportContent.Beatmaps, c => c.Beatmaps + c.UpdatedBeatmaps),
                new ContentCheckbox(CommonStrings.Scores, LazerImportContent.Scores, c => c.Scores),
                new ContentCheckbox(CommonStrings.Skins, LazerImportContent.Skins, c => c.Skins),
                new ContentCheckbox(CommonStrings.Collections, LazerImportContent.Collections, c => c.Collections),
            });

            foreach (var checkbox in checkboxes)
                checkbox.Current.Value = checkbox.Current.Default = content.HasFlag(checkbox.ImportContent);

            Content.Add(deletedCheckbox = new SettingsCheckbox { Alpha = 0 });
            Content.Add(information = createText(default));
            Content.Add(importButton = new ProgressRoundedButton
            {
                Size = new Vector2(400, 50),
                Anchor = Anchor.TopCentre,
                Origin = Anchor.TopCentre,
                Text = ScosuImportStrings.ImportButton,
                Action = runImport,
            });
        }

        private OsuTextFlowContainer createText(LocalisableString text) => new OsuTextFlowContainer(cp => cp.Font = OsuFont.Default.With(size: CONTENT_FONT_SIZE))
        {
            Colour = OverlayColourProvider.Content1,
            Text = text,
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();

            library = importManager.FindLibrary();
            folder.Value = library == null ? null : new DirectoryInfo(library.Path);
            folder.BindValueChanged(folderChosen);

            foreach (var checkbox in checkboxes.Append(deletedCheckbox))
                checkbox.Current.BindValueChanged(_ => updateButton());

            updateLibrary();
        }

        private void folderChosen(ValueChangedEvent<DirectoryInfo?> chosen)
        {
            // Any folder passed through on the way there ends up here too.
            if (chosen.NewValue == null || importManager.FindLibrary(chosen.NewValue.FullName) is not LazerLibrary found || found.Path == library?.Path)
                return;

            folderTextBox.HidePopover();

            library = found;
            config.SetValue(OsuSetting.LazerImportPath, found.Path);
            updateLibrary();
        }

        private void updateLibrary()
        {
            folderTextBox.Current.Value = library?.Path ?? string.Empty;
            information.Text = default;

            deletedCheckbox.Current.Disabled = false;
            deletedCheckbox.Current.Value = false;
            deletedCheckbox.Hide();
            allowImport(null);

            foreach (var checkbox in checkboxes)
                checkbox.SetCount(null);

            if (library == null)
            {
                information.Text = ScosuImportStrings.NoLibrary;
                return;
            }

            if (importManager.IsBusy)
            {
                information.Text = ScosuImportStrings.InBackground;
                return;
            }

            var current = library;

            foreach (var checkbox in checkboxes)
                checkbox.LabelText = LocalisableString.Interpolate($"{checkbox.Title} ({FirstRunOverlayImportFromStableScreenStrings.Calculating})");

            importManager.GetChanges(current).ContinueWith(t => Schedule(() =>
            {
                // Another one was chosen in the meantime.
                if (library != current)
                    return;

                if (t.IsCompletedSuccessfully)
                    showChanges(t.GetResultSafely());
                else
                {
                    foreach (var checkbox in checkboxes)
                        checkbox.SetCount(null);

                    information.Text = t.Exception?.InnerException is LazerImportException e ? e.LocalisableMessage : ScosuImportStrings.Failed;
                }
            }));
        }

        private void showChanges(LazerImportCounts changes)
        {
            foreach (var checkbox in checkboxes)
                checkbox.SetCount(changes);

            if (changes.DeletedBeatmaps > 0)
            {
                deletedCheckbox.LabelText = LocalisableString.Interpolate($"{ScosuImportStrings.DeletedMaps} ({CommonStrings.ItemsCount(changes.DeletedBeatmaps)})");
                deletedCheckbox.Show();
            }

            if (!changes.HasAny(LazerImportContent.All, includeDeleted: true))
            {
                information.Text = ScosuImportStrings.NothingImported;
                return;
            }

            information.Text = importManager.CanLinkFiles(library!) ? ScosuImportStrings.NoExtraSpace : ScosuImportStrings.Copies;
            allowImport(changes);
        }

        private void runImport()
        {
            var content = getContent();

            config.SetValue(OsuSetting.LazerImportContent, content);

            allowImport(null);
            information.Text = ScosuImportStrings.InBackground;

            importManager.Import(library!, content, deletedCheckbox.Current.Value).ContinueWith(t => Schedule(() =>
            {
                if (t.GetResultSafely())
                {
                    importButton.Complete();
                    information.Text = default;
                }
                else
                {
                    importButton.Abort();
                    updateLibrary();
                }
            }));
        }

        private void allowImport(LazerImportCounts? changes)
        {
            available = changes;

            foreach (var checkbox in checkboxes.Append(deletedCheckbox))
                checkbox.Current.Disabled = changes == null;

            updateButton();
        }

        private void updateButton() => importButton.Enabled.Value = available?.HasAny(getContent(), deletedCheckbox.Current.Value) == true;

        private LazerImportContent getContent() => checkboxes.Where(c => c.Current.Value).Aggregate(default(LazerImportContent), (all, c) => all | c.ImportContent);

        public override void OnSuspending(ScreenTransitionEvent e)
        {
            folderTextBox.HidePopover();
            base.OnSuspending(e);
        }

        public override bool OnExiting(ScreenExitEvent e)
        {
            folderTextBox.HidePopover();
            return base.OnExiting(e);
        }

        private partial class ContentCheckbox : SettingsCheckbox
        {
            public readonly LocalisableString Title;
            public readonly LazerImportContent ImportContent;

            private readonly Func<LazerImportCounts, int> getCount;

            public ContentCheckbox(LocalisableString title, LazerImportContent content, Func<LazerImportCounts, int> getCount)
            {
                this.getCount = getCount;

                Title = title;
                ImportContent = content;
            }

            public void SetCount(LazerImportCounts? changes) => LabelText = changes == null ? Title : LocalisableString.Interpolate($"{Title} ({CommonStrings.ItemsCount(getCount(changes))})");
        }

        private partial class FolderTextBox : LabelledTextBoxWithPopover, ICanAcceptFiles
        {
            private readonly Bindable<DirectoryInfo?> folder;

            [Resolved]
            private OsuGameBase? game { get; set; }

            public IEnumerable<string> HandledExtensions { get; } = new[] { string.Empty };

            public FolderTextBox(Bindable<DirectoryInfo?> folder)
            {
                this.folder = folder;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                game?.RegisterImportHandler(this);
            }

            public override Popover GetPopover() => new ScreenImportFromStable.StableLocatorLabelledTextBox.DirectoryChooserPopover(folder);

            Task ICanAcceptFiles.Import(params string[] paths)
            {
                Schedule(() => folder.Value = new DirectoryInfo(paths.First()));
                return Task.CompletedTask;
            }

            Task ICanAcceptFiles.Import(ImportTask[] tasks, ImportParameters parameters) => throw new NotImplementedException();

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);
                game?.UnregisterImportHandler(this);
            }
        }
    }
}
