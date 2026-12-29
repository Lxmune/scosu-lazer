// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Configuration;
using osu.Game.IO;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Screens;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Play;

namespace osu.Game.Database
{
    /// <summary>
    /// Imports from osu!lazer's library, and looks for new maps in it at startup. Also stops sharing it.
    /// </summary>
    public partial class LazerImportManager : Component
    {
        /// <summary>
        /// Shows the screen to choose what to import.
        /// </summary>
        public Action? PresentImport { get; set; }

        /// <summary>
        /// Shows the settings about sharing osu!lazer's library.
        /// </summary>
        public Action? PresentSharing { get; set; }

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private Storage storage { get; set; } = null!;

        [Resolved]
        private GameHost host { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        [Resolved]
        private ILocalUserPlayInfo? playInfo { get; set; }

        [Resolved]
        private OsuGameBase? game { get; set; }

        [Resolved]
        private IPerformFromScreenRunner? performer { get; set; }

        private readonly CancellationTokenSource disposal = new CancellationTokenSource();

        private LazerImporter importer = null!;

        private Task<bool>? currentTask;

        [BackgroundDependencyLoader]
        private void load()
        {
            importer = new LazerImporter(realm, storage);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (IsShared)
                warnAboutSharing();
            else
                checkForNewMaps();
        }

        /// <summary>
        /// Whether an import or a copy of the library is in progress. Only one can be.
        /// </summary>
        public bool IsBusy => currentTask?.IsCompleted == false;

        /// <summary>
        /// Whether scosu uses osu!lazer's library as its own.
        /// </summary>
        public bool IsShared => realm.IsSharedWithLazer;

        /// <summary>
        /// Whether scosu uses a copy of the library it shares with osu!lazer, which is from an older version. The files are still shared.
        /// </summary>
        public bool HasOwnCopy => realm.HasOwnCopy;

        /// <summary>
        /// Find osu!lazer's library, in the folder chosen by the player or else where osu!lazer keeps it.
        /// </summary>
        public LazerLibrary? FindLibrary() => LazerLibrary.Find(host, config);

        /// <summary>
        /// Whether a library in a folder is osu!lazer's, rather than one of scosu's own.
        /// </summary>
        public bool IsLibraryOfLazer(string folder) => LazerLibrary.IsSameFolder(folder, storage.GetFullPath(@".")) ? IsShared : FindLibrary()?.IsSameAs(folder) == true || LazerLibrary.IsUsedByLazer(folder);

        /// <summary>
        /// Shows the screen to choose what to import from a certain library.
        /// </summary>
        public void PresentImportFrom(string folder)
        {
            config.SetValue(OsuSetting.LazerImportPath, folder);
            PresentImport?.Invoke();
        }

        /// <summary>
        /// Get osu!lazer's library from a folder picked by the player. scosu's own doesn't count.
        /// </summary>
        public LazerLibrary? FindLibrary(string folder) => LazerLibrary.FromFolder(folder) is LazerLibrary library && !library.IsSameAs(storage.GetFullPath(@".")) ? library : null;

        /// <summary>
        /// Whether files of a library can be used without copying them.
        /// </summary>
        public bool CanLinkFiles(LazerLibrary library)
        {
            string test = storage.GetFullPath(@"_hard_link_test", true);

            try
            {
                File.Delete(test);
                return HardLinkHelper.TryCreateHardLink(test, library.DatabasePath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return false;
            }
            finally
            {
                storage.Delete(@"_hard_link_test");
            }
        }

        /// <summary>
        /// Count what an import would bring.
        /// </summary>
        /// <exception cref="LazerImportException">The library can't be used.</exception>
        public Task<LazerImportCounts> GetChanges(LazerLibrary library) => Task.Factory.StartNew(() => importer.GetChanges(library), TaskCreationOptions.LongRunning);

        /// <summary>
        /// Import what is new in osu!lazer in the background.
        /// </summary>
        /// <returns>Whether it finished. Problems are shown to the player.</returns>
        public Task<bool> Import(LazerLibrary library, LazerImportContent content, bool includeDeleted = false) => run(ScosuImportStrings.Importing, ScosuImportStrings.Failed, (notification, cancellation) =>
        {
            var counts = importer.Import(library, content, includeDeleted, p => notification.Progress = p, () => waitForGameplay(notification, cancellation));

            // Maps which are still new weren't chosen or can't be imported, so there's no use in asking about them.
            config.SetValue(OsuSetting.LazerImportSeenMaps, countNewMaps(importer.GetChanges(library)));
            notification.CompletionText = describe(counts);
        });

        /// <summary>
        /// Give scosu its own copy of the library it shares with osu!lazer, then restart.
        /// </summary>
        public Task<bool> StopSharing()
        {
            if (storage is not OsuStorage osuStorage || !IsShared)
                return Task.FromResult(false);

            var copy = new SharedLibraryCopy(realm, storage, host.GetStorage(osuStorage.DefaultStoragePath));

            var task = run(ScosuImportStrings.StopSharingProgress, ScosuImportStrings.StopSharingFailed, (notification, cancellation) =>
            {
                copy.CopyFiles(p => notification.Progress = p, () => waitForGameplay(notification, cancellation));
                waitForGameplay(notification, cancellation);
            });

            task.ContinueWith(t => Schedule(() =>
            {
                if (!t.GetResultSafely())
                    return;

                // By way of the main menu for screens which have something to save. Nothing changes if the player stays there.
                performer?.PerformFromScreen(_ =>
                {
                    try
                    {
                        // The settings are copied from their file.
                        config.Save();
                        copy.Finish();
                    }
                    catch (Exception e)
                    {
                        showError(ScosuImportStrings.StopSharingFailed, e);
                        return;
                    }

                    osuStorage.ChangeDataPath(string.Empty);
                    game?.RestartAppWhenExited();
                    host.UpdateThread.Scheduler.Add(() => game?.Exit());
                }, new[] { typeof(MainMenu) });
            }));

            return task;
        }

        private void warnAboutSharing()
        {
            if (notifications == null || !(HasOwnCopy ? realm.OwnCopyIsNew : (storage as OsuStorage)?.TakeSharedNotice() == true))
                return;

            notifications.Post(new SimpleNotification
            {
                Text = HasOwnCopy ? ScosuNotificationStrings.OwnCopy : ScosuImportStrings.SharedNotice,
                Icon = FontAwesome.Solid.ExclamationTriangle,
                Activated = () =>
                {
                    PresentSharing?.Invoke();
                    return true;
                },
            });
        }

        /// <summary>
        /// Look for new maps in osu!lazer, then do what the player has chosen to.
        /// </summary>
        private void checkForNewMaps()
        {
            var mode = config.Get<LazerImportMode>(OsuSetting.LazerImportMode);

            // The first-run setup has its own step for this.
            if (mode == LazerImportMode.Nothing || config.Get<bool>(OsuSetting.ShowScosuFirstRunSetup) || FindLibrary() is not LazerLibrary library)
                return;

            GetChanges(library).ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully)
                    Schedule(() => handleChanges(library, mode, t.GetResultSafely()));
                else
                    Logger.Log($@"Could not look for new maps in osu!lazer: {t.Exception?.InnerException}", LoggingTarget.Database);
            });
        }

        private void handleChanges(LazerLibrary library, LazerImportMode mode, LazerImportCounts changes)
        {
            var content = config.Get<LazerImportContent>(OsuSetting.LazerImportContent);

            if (mode == LazerImportMode.Automatic)
            {
                if (changes.HasAny(content))
                    Import(library, content);
                return;
            }

            int maps = content.HasFlag(LazerImportContent.Beatmaps) ? countNewMaps(changes) : 0;
            int seenMaps = config.Get<int>(OsuSetting.LazerImportSeenMaps);
            config.SetValue(OsuSetting.LazerImportSeenMaps, maps);

            if (maps <= seenMaps)
                return;

            bool firstImport = !LazerImportRecord.Exists(storage);

            notifications?.Post(new SimpleNotification
            {
                Text = firstImport ? ScosuImportStrings.FirstImport(ScosuImportStrings.MapsCount(maps)) : ScosuImportStrings.NewMaps(ScosuImportStrings.NewMapsCount(maps)),
                Icon = FontAwesome.Solid.FileImport,
                Activated = () =>
                {
                    if (firstImport)
                        PresentImport?.Invoke();
                    else
                        Import(library, content);

                    return true;
                }
            });
        }

        private Task<bool> run(LocalisableString text, LocalisableString failureText, Action<ProgressNotification, CancellationTokenSource> action)
        {
            if (IsBusy)
                return Task.FromResult(false);

            var notification = new ProgressNotification
            {
                Text = text,
                State = ProgressNotificationState.Active,
            };

            notifications?.Post(notification);

            return currentTask = Task.Factory.StartNew(() =>
            {
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(notification.CancellationToken, disposal.Token);

                try
                {
                    action(notification, cancellation);
                    notification.State = ProgressNotificationState.Completed;
                    return true;
                }
                catch (Exception e)
                {
                    notification.State = ProgressNotificationState.Cancelled;

                    // Cancelled by the player, or the game was closed.
                    if (!cancellation.IsCancellationRequested)
                        showError(failureText, e);

                    return false;
                }
            }, TaskCreationOptions.LongRunning);
        }

        private void showError(LocalisableString text, Exception error)
        {
            Logger.Log($@"{text} {error}", LoggingTarget.Database);
            notifications?.Post(new SimpleErrorNotification { Text = error is LazerImportException importError ? importError.LocalisableMessage : text });
        }

        private static int countNewMaps(LazerImportCounts changes) => changes.Beatmaps + changes.UpdatedBeatmaps;

        /// <exception cref="OperationCanceledException">The player cancelled it, or the game is closing.</exception>
        private void waitForGameplay(ProgressNotification notification, CancellationTokenSource cancellation)
        {
            while (playInfo?.PlayingState.Value is LocalUserPlayingState.Playing or LocalUserPlayingState.Break && !cancellation.IsCancellationRequested)
            {
                // The notification only cancels its token once it's shown again, which may be after the play.
                if (notification.State == ProgressNotificationState.Cancelled)
                    cancellation.Cancel();
                else
                    Thread.Sleep(500);
            }

            cancellation.Token.ThrowIfCancellationRequested();
        }

        private static LocalisableString describe(LazerImportCounts counts)
        {
            var items = new List<LocalisableString>();

            if (counts.Beatmaps + counts.DeletedBeatmaps > 0)
                items.Add(ScosuImportStrings.MapsCount(counts.Beatmaps + counts.DeletedBeatmaps));
            if (counts.UpdatedBeatmaps > 0)
                items.Add(ScosuImportStrings.UpdatedMapsCount(counts.UpdatedBeatmaps));
            if (counts.Scores > 0)
                items.Add(ScosuImportStrings.ScoresCount(counts.Scores));
            if (counts.Skins > 0)
                items.Add(ScosuImportStrings.SkinsCount(counts.Skins));
            if (counts.Collections > 0)
                items.Add(ScosuImportStrings.CollectionsCount(counts.Collections));

            LocalisableString text = items.Count > 0 ? ScosuImportStrings.Imported(joinList(items)) : ScosuImportStrings.NothingImported;
            return counts.Skipped > 0 ? LocalisableString.Interpolate($@"{text} {ScosuImportStrings.SkippedItems(counts.Skipped)}") : text;
        }

        private static LocalisableString joinList(IReadOnlyList<LocalisableString> items)
        {
            if (items.Count == 1)
                return items[0];

            LocalisableString head = items[0];

            for (int i = 1; i < items.Count - 1; i++)
                head = ScosuImportStrings.ListJoin(head, items[i]);

            return ScosuImportStrings.ListJoinLast(head, items[^1]);
        }

        protected override void Dispose(bool isDisposing)
        {
            disposal.Cancel();
            base.Dispose(isDisposing);
        }
    }
}
