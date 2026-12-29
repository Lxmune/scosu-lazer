// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Extensions.IEnumerableExtensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.IO;
using osu.Game.Localisation;
using osu.Game.Models;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.FirstRunSetup;
using osu.Game.Overlays.Notifications;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections.General;
using osu.Game.Overlays.Settings.Sections.Maintenance;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Skinning;
using osu.Game.Tests.Database;
using osu.Game.Tests.Resources;

namespace osu.Game.Tests.Visual.Navigation
{
    /// <summary>
    /// Importing from osu!lazer in the whole game: when it asks, and everything from the settings to the imported maps.
    /// </summary>
    [TestFixture]
    public partial class TestSceneLazerImport : OsuGameTestScene
    {
        [Resolved]
        private GameHost host { get; set; } = null!;

        private TestLazerLibrary osu = null!;
        private string settings = string.Empty;
        private bool shared;
        private bool sharedNoticeShown;

        /// <summary>
        /// Whether the game can change its folder and restart, as it can't with the usual test storage.
        /// </summary>
        private bool restartable;

        public override void SetUpSteps()
        {
            AddStep("make osu!lazer library", () =>
            {
                osu = new TestLazerLibrary();
                settings = string.Empty;
                shared = false;
                sharedNoticeShown = false;
                restartable = false;

                var set = osu.AddSet(1, "first");
                osu.AddSet(2, "second");
                osu.AddScore(set, "replay");
                osu.AddSkin("skin");
                osu.AddCollection("favourites", set);
            });
        }

        public override void TearDownSteps()
        {
            base.TearDownSteps();
            AddStep("delete osu!lazer library", () => osu.Dispose());
        }

        protected override TestOsuGame CreateTestGame()
        {
            string osuFolder = Path.GetDirectoryName(osu.DatabasePath)!;
            string folder = shared ? osuFolder : LocalStorage.GetFullPath(@".");

            // Debug builds have their own.
            foreach (string filename in new[] { @"game.ini", @"game.dev.ini" })
                File.WriteAllText(Path.Combine(folder, filename), $"{nameof(OsuSetting.LazerImportPath)} = {osuFolder}\n{settings}");

            if (!shared && !restartable)
                return base.CreateTestGame();

            if (shared)
                File.WriteAllText(LocalStorage.GetFullPath(@"storage.ini"), $"FullPath = {osu.Library.Path}\n");
            if (sharedNoticeShown)
                File.WriteAllText(LocalStorage.GetFullPath(@"shared-notice-shown"), string.Empty);

            return new RestartingGame(new OsuStorage(host, LocalStorage), API);
        }

        private void startGame(string settings = "")
        {
            AddStep("set settings", () => this.settings = settings);
            CreateNewGame();
            ConfirmAtMainMenu();
            AddUntilStep("import available", () => Game.ChildrenOfType<LazerImportManager>().SingleOrDefault()?.IsLoaded == true);
        }

        private LazerImportManager importManager => Game.ChildrenOfType<LazerImportManager>().Single();
        private LazerImportOverlay overlay => Game.ChildrenOfType<LazerImportOverlay>().Single();
        private PopupDialog? dialog => Game.ChildrenOfType<DialogOverlay>().SingleOrDefault()?.CurrentDialog;
        private ScreenImportFromLazer? screen => overlay.CurrentScreen as ScreenImportFromLazer;
        private ProgressRoundedButton importButton => screen.ChildrenOfType<ProgressRoundedButton>().Single();

        private SimpleNotification? question => Game.Notifications.AllNotifications.OfType<SimpleNotification>().SingleOrDefault(n => n.Text.ToString().StartsWith("osu!lazer has", StringComparison.Ordinal));

        private SimpleNotification? ownCopyNotice => Game.Notifications.AllNotifications.OfType<SimpleNotification>().SingleOrDefault(n => n.Text.ToString() == ScosuNotificationStrings.OwnCopy.ToString());
        private SettingsNote.Data? note => Game.Settings.ChildrenOfType<LazerLibrarySettings>().SingleOrDefault()?.ChildrenOfType<SettingsNote>().SingleOrDefault()?.Current.Value;
        private SimpleNotification? sharedNotice => Game.Notifications.AllNotifications.OfType<SimpleNotification>().SingleOrDefault(n => n.Text.ToString() == ScosuImportStrings.SharedNotice.ToString());

        // Without the one of the intro.
        private int countSets() => Game.Realm.Run(r => r.All<BeatmapSetInfo>().Count(s => !s.Protected && !s.DeletePending));

        private int count<T>() where T : Realms.IRealmObject => Game.Realm.Run(r => r.All<T>().Count());

        private void assertImported(int sets)
        {
            AddUntilStep("maps imported", countSets, () => Is.EqualTo(sets));
            AddUntilStep("score imported", count<ScoreInfo>, () => Is.EqualTo(1));
            AddUntilStep("skin imported", () => Game.Realm.Run(r => r.All<SkinInfo>().Any(s => s.Name == "skin")));
            AddUntilStep("collection imported", count<BeatmapCollection>, () => Is.EqualTo(1));
            AddUntilStep("finished", () => importManager.IsBusy, () => Is.False);
        }

        [Test]
        public void TestFirstImportFromQuestionAtStartup()
        {
            startGame();
            AddUntilStep("asks", () => question?.Text.ToEnglish(), () => Does.Contain("2 maps").And.Contain("Click to choose"));
            AddAssert("nothing imported yet", countSets, () => Is.EqualTo(0));

            AddStep("click", () => question!.TriggerClick());
            AddUntilStep("screen shown", () => overlay.State.Value == Visibility.Visible && screen?.IsLoaded == true);
            AddUntilStep("counted", () => screen.ChildrenOfType<SettingsCheckbox>().Where(c => c.Alpha > 0).Select(c => c.LabelText.ToEnglish()).ToArray(),
                () => Is.EqualTo(new[] { "Beatmaps (2 items)", "Scores (1 item)", "Skins (1 item)", "Collections (1 item)" }));
            AddUntilStep("can import", () => importButton.Enabled.Value);

            AddStep("choose nothing", () => screen.ChildrenOfType<SettingsCheckbox>().ForEach(c => c.Current.Value = false));
            AddAssert("nothing to import", () => importButton.Enabled.Value, () => Is.False);
            AddStep("choose everything", () => screen.ChildrenOfType<SettingsCheckbox>().Where(c => c.Alpha > 0).ForEach(c => c.Current.Value = true));
            AddAssert("can import", () => importButton.Enabled.Value);
            AddStep("import", () => importButton.TriggerClick());

            assertImported(2);
            AddUntilStep("told", () => Game.Notifications.AllNotifications.OfType<ProgressCompletionNotification>().SingleOrDefault()?.Text.ToEnglish(),
                () => Is.EqualTo("Imported 2 maps, 1 score, 1 skin & 1 collection from osu!lazer."));

            AddStep("close", () => overlay.Hide());
            AddStep("open again", () => overlay.Show());
            AddUntilStep("starts over", () => screen?.IsLoaded == true && screen.ChildrenOfType<SettingsCheckbox>().Count(c => c.LabelText.ToEnglish().Contains("0 item")) == 4);
            AddAssert("nothing to import", () => importButton.Enabled.Value, () => Is.False);
        }

        [TestCase(1, 1, false)]
        [TestCase(2, 2, false)]
        [TestCase(5, 2, false)]
        [TestCase(1, 2, true)]
        public void TestOnlyAsksAboutMoreMaps(int seen, int sets, bool asks)
        {
            AddStep("set number of maps", () =>
            {
                if (sets == 1)
                    osu.Write(r => r.All<BeatmapSetInfo>().Single(s => s.OnlineID == 2).DeletePending = true);
            });
            startGame($"{nameof(OsuSetting.LazerImportSeenMaps)} = {seen}");
            AddUntilStep("checked", () => Game.LocalConfig.Get<int>(OsuSetting.LazerImportSeenMaps), () => Is.EqualTo(sets));
            AddWaitStep("wait", 5);
            AddUntilStep("asks", () => question != null, () => Is.EqualTo(asks));
        }

        [Test]
        public void TestLaterImportIsOneClick()
        {
            startGame();
            AddUntilStep("asks", () => question != null);
            AddStep("import", () => importManager.Import(osu.Library, LazerImportContent.All));
            assertImported(2);

            AddStep("add map in osu!lazer", () => osu.AddSet(3, "third"));
            AddStep("exit game", () => Game.Exit());
            AddUntilStep("wait for exit", () => Game.Parent == null);
            AddStep("start again", () => AddGame(Game = base.CreateTestGame()));
            ConfirmAtMainMenu();
            AddUntilStep("asks", () => question?.Text.ToEnglish(), () => Is.EqualTo("osu!lazer has 1 new map. Click to import."));
            AddStep("click", () => question!.TriggerClick());
            assertImported(3);
            AddAssert("without the screen", () => overlay.State.Value, () => Is.EqualTo(Visibility.Hidden));
        }

        /// <summary>
        /// Maps which weren't chosen or can't be imported stay new, which must neither be asked about again nor hide later ones.
        /// </summary>
        [Test]
        public void TestMapsLeftOutAreNotAskedAbout()
        {
            startGame();
            AddUntilStep("asks", () => question != null);
            AddStep("damage a map", () => File.Delete(osu.FilePath("first Easy".ComputeSHA2Hash())));
            AddStep("import only the maps", () => importManager.Import(osu.Library, LazerImportContent.Beatmaps));
            AddUntilStep("finished", () => importManager.IsBusy, () => Is.False);
            AddAssert("one imported", countSets, () => Is.EqualTo(1));
            AddAssert("one left", () => Game.LocalConfig.Get<int>(OsuSetting.LazerImportSeenMaps), () => Is.EqualTo(1));
            AddStep("import only the skin", () => importManager.Import(osu.Library, LazerImportContent.Skins));
            AddUntilStep("finished", () => importManager.IsBusy, () => Is.False);
            AddAssert("still one left", () => Game.LocalConfig.Get<int>(OsuSetting.LazerImportSeenMaps), () => Is.EqualTo(1));
        }

        [Test]
        public void TestAutomaticImport()
        {
            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Automatic)}");
            assertImported(2);
            AddAssert("without asking", () => question, () => Is.Null);
        }

        [Test]
        public void TestAutomaticImportKeepsToChosenContent()
        {
            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Automatic)}\n{nameof(OsuSetting.LazerImportContent)} = Beatmaps, Collections");
            AddUntilStep("maps imported", countSets, () => Is.EqualTo(2));
            AddUntilStep("collection imported", count<BeatmapCollection>, () => Is.EqualTo(1));
            AddUntilStep("finished", () => importManager.IsBusy, () => Is.False);
            AddAssert("no score", count<ScoreInfo>, () => Is.EqualTo(0));
        }

        [Test]
        public void TestDoNothing()
        {
            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Nothing)}");
            AddWaitStep("wait", 20);
            AddAssert("not asked", () => question, () => Is.Null);
            AddAssert("nothing imported", countSets, () => Is.EqualTo(0));
        }

        [Test]
        public void TestDamagedLibraryIsLeftAloneAtStartup()
        {
            AddStep("damage library", () => File.WriteAllText(osu.DatabasePath, "damaged"));
            startGame();
            AddWaitStep("wait", 20);
            AddAssert("no question or error", () => Game.Notifications.AllNotifications.Count(n => n is SimpleErrorNotification || n == question), () => Is.EqualTo(0));

            AddStep("open screen", () => overlay.Show());
            AddUntilStep("says why", () => screen?.ChildrenOfType<osu.Framework.Graphics.Sprites.SpriteText>().Any(t => t.Text.ToString().Contains("damaged")), () => Is.True);
        }

        [Test]
        public void TestFromSettings()
        {
            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Nothing)}");
            AddStep("open settings", () => Game.Settings.Show());
            AddUntilStep("section loaded", () => Game.Settings.ChildrenOfType<LazerLibrarySettings>().SingleOrDefault()?.IsLoaded == true);
            AddAssert("nothing to stop sharing", () => Game.Settings.ChildrenOfType<LazerLibrarySettings>().Single().ChildrenOfType<DangerousSettingsButtonV2>().Any(), () => Is.False);
            AddStep("click import", () => Game.Settings.ChildrenOfType<LazerLibrarySettings>().Single().ChildrenOfType<SettingsButtonV2>().First().TriggerClick());
            AddUntilStep("screen shown", () => overlay.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddUntilStep("settings closed", () => Game.Settings.State.Value, () => Is.EqualTo(Visibility.Hidden));
        }

        [Test]
        public void TestDeletedMapsAreOffered()
        {
            startGame();
            AddUntilStep("asks", () => question != null);
            AddStep("import", () => importManager.Import(osu.Library, LazerImportContent.All));
            assertImported(2);
            AddStep("delete map", () => Game.BeatmapManager.Delete(s => s.OnlineID == 1));

            AddStep("open screen", () => overlay.Show());
            AddUntilStep("offered", () => screen?.IsLoaded == true && deletedMaps?.Alpha == 1);
            AddAssert("not chosen", () => deletedMaps!.Current.Value, () => Is.False);
            AddAssert("nothing else to import", () => importButton.Enabled.Value, () => Is.False);
            AddStep("choose", () => deletedMaps!.Current.Value = true);
            AddStep("import", () => importButton.TriggerClick());
            AddUntilStep("map is back", countSets, () => Is.EqualTo(2));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestFirstRunSetup(bool hasLibrary)
        {
            if (!hasLibrary)
                AddStep("remove library", () => File.Delete(osu.DatabasePath));

            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Nothing)}");
            AddStep("open setup", () => Game.FirstRunOverlay.Show());
            AddUntilStep("setup loaded", () => Game.FirstRunOverlay.CurrentScreen?.IsLoaded == true);

            bool found = false;
            AddUntilStep("go through setup", () =>
            {
                found |= Game.FirstRunOverlay.CurrentScreen is ScreenImportFromLazer;

                if (Game.FirstRunOverlay.CurrentScreen?.IsLoaded != false)
                    Game.FirstRunOverlay.NextButton!.TriggerClick();
                return Game.FirstRunOverlay.State.Value == Visibility.Hidden;
            });
            AddAssert("has step", () => found, () => Is.EqualTo(hasLibrary));
        }

        [Test]
        public void TestChooseFolder()
        {
            TestLazerLibrary other = null!;

            AddStep("make another library", () =>
            {
                other = new TestLazerLibrary();
                for (int i = 1; i <= 5; i++)
                    other.AddSet(i, $"other {i}");
            });
            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Nothing)}");
            AddStep("open screen", () => overlay.Show());
            AddUntilStep("counted", () => beatmapsLabel, () => Is.EqualTo("Beatmaps (2 items)"));

            AddStep("choose folder without library", () => chooseFolder(LocalStorage.GetFullPath(@"osulazer", true)));
            AddWaitStep("wait", 5);
            AddAssert("still the first one", () => beatmapsLabel, () => Is.EqualTo("Beatmaps (2 items)"));

            AddStep("choose the other library", () => chooseFolder(other.Library.Path));
            AddUntilStep("counted", () => beatmapsLabel, () => Is.EqualTo("Beatmaps (5 items)"));
            AddAssert("remembered", () => Game.LocalConfig.Get<string>(OsuSetting.LazerImportPath), () => Is.EqualTo(other.Library.Path));
            AddUntilStep("can import", () => importButton.Enabled.Value);
            AddStep("import", () => importButton.TriggerClick());
            AddUntilStep("maps imported", countSets, () => Is.EqualTo(5));
            AddUntilStep("finished", () => importManager.IsBusy, () => Is.False);
            AddStep("delete the other library", () => other.Dispose());
        }

        [Test]
        public void TestNoLibrary()
        {
            AddStep("remove library", () => File.Delete(osu.DatabasePath));
            startGame();
            AddStep("open screen", () => overlay.Show());
            AddUntilStep("says so", () => screen?.IsLoaded == true && !importButton.Enabled.Value
                                                                   && screen.ChildrenOfType<osu.Framework.Graphics.Sprites.SpriteText>().Any(t => t.Text.ToString().Contains("found")));
            AddStep("import nothing", () => importButton.TriggerClick());
            AddAssert("nothing happens", () => importManager.IsBusy, () => Is.False);
        }

        private string? beatmapsLabel => screen.ChildrenOfType<SettingsCheckbox>().FirstOrDefault()?.LabelText.ToEnglish();

        private void chooseFolder(string path) => ((ICanAcceptFiles)screen.ChildrenOfType<LabelledTextBox>().Single()).Import(path);

        [Test]
        public void TestCancelAndContinue()
        {
            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Nothing)}");

            AddStep("start play", () => playingState.Value = LocalUserPlayingState.Playing);
            AddStep("import", () => importManager.Import(osu.Library, LazerImportContent.All));
            AddWaitStep("wait", 20);
            AddAssert("waits for the play to end", countSets, () => Is.EqualTo(0));
            AddAssert("only one at a time", () => importManager.Import(osu.Library, LazerImportContent.All).IsCompleted);

            AddStep("cancel", () => Game.Notifications.AllNotifications.OfType<ProgressNotification>().Single().State = ProgressNotificationState.Cancelled);
            AddUntilStep("stopped", () => importManager.IsBusy, () => Is.False);
            AddAssert("no error", () => Game.Notifications.AllNotifications.OfType<SimpleErrorNotification>(), () => Is.Empty);
            AddAssert("nothing imported", countSets, () => Is.EqualTo(0));

            AddStep("finish play", () => playingState.Value = LocalUserPlayingState.NotPlaying);
            AddStep("import", () => importManager.Import(osu.Library, LazerImportContent.All));
            assertImported(2);
        }

        private Bindable<LocalUserPlayingState> playingState => (Bindable<LocalUserPlayingState>)((ILocalUserPlayInfo)Game).PlayingState;

        private SettingsCheckbox? deletedMaps => screen.ChildrenOfType<SettingsCheckbox>().SingleOrDefault(c => c.LabelText.ToEnglish().StartsWith(ScosuImportStrings.DeletedMaps.ToString(), StringComparison.Ordinal));

        [Test]
        public void TestSharedLibrary()
        {
            AddStep("share library", () => shared = true);
            startGame();
            AddAssert("shared", () => importManager.IsShared);
            AddAssert("has maps", countSets, () => Is.EqualTo(2));
            AddAssert("not asked", () => question, () => Is.Null);

            AddUntilStep("warned about sharing", () => sharedNotice, () => Is.Not.Null);
            AddAssert("only once", () => LocalStorage.Exists(@"shared-notice-shown"));
            AddStep("click warning", () => sharedNotice!.TriggerClick());
            AddUntilStep("settings shown", () => Game.Settings.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddUntilStep("with a warning", () => note?.Type, () => Is.EqualTo(SettingsNote.Type.Warning));
            AddStep("close settings", () => Game.Settings.Hide());

            AddStep("choose folder to move to", () => Game.PerformFromScreen(menu => menu.Push(new SelectScreen())));
            AddUntilStep("loaded", () => Game.ScreenStack.CurrentScreen is SelectScreen s && s.IsLoaded);
            AddStep("select", () => ((SelectScreen)Game.ScreenStack.CurrentScreen).Select(LocalStorage.GetFullPath(@"elsewhere", true)));
            AddUntilStep("offers to stop sharing instead", () => dialog is StopSharingDialog);
            AddStep("cancel", () => dialog!.PerformAction<PopupDialogCancelButton>());
            AddUntilStep("closed", () => dialog, () => Is.Null);
            AddStep("select osu!lazer's", () => ((SelectScreen)Game.ScreenStack.CurrentScreen).Select(osu.Library.Path));
            AddUntilStep("same", () => dialog is StopSharingDialog);
            AddStep("cancel", () => dialog!.PerformAction<PopupDialogCancelButton>());
            AddUntilStep("closed", () => dialog, () => Is.Null);
            AddStep("select its files", () => ((SelectScreen)Game.ScreenStack.CurrentScreen).Select(Path.Combine(osu.Library.Path, @"files")));
            AddUntilStep("same", () => dialog is StopSharingDialog);
            AddStep("cancel", () => dialog!.PerformAction<PopupDialogCancelButton>());

            AddStep("open settings", () => Game.Settings.Show());
            AddUntilStep("section loaded", () => Game.Settings.ChildrenOfType<LazerLibrarySettings>().SingleOrDefault()?.IsLoaded == true);
            AddStep("click stop sharing", () => Game.Settings.ChildrenOfType<LazerLibrarySettings>().Single().ChildrenOfType<DangerousSettingsButtonV2>().Single().TriggerClick());
            AddUntilStep("asked", () => dialog is StopSharingDialog);
            AddStep("confirm", () => dialog!.PerformOkAction());

            AddUntilStep("game exits", () => Game.Parent == null);
            AddAssert("to restart", () => ((RestartingGame)Game).WillRestart);
            AddAssert("folder changed", () => File.ReadAllText(LocalStorage.GetFullPath(@"storage.ini")), () => Does.Not.Contain(osu.Library.Path));

            AddStep("start again", () => AddGame(Game = new TestOsuGame(new OsuStorage(host, LocalStorage), API)));
            ConfirmAtMainMenu();
            AddAssert("not shared", () => importManager.IsShared, () => Is.False);
            AddAssert("has own maps", countSets, () => Is.EqualTo(2));
            AddAssert("has own files", () => Game.Realm.Run(r => r.All<BeatmapSetInfo>().AsEnumerable().SelectMany(s => s.Files).Select(f => f.File.Hash).ToArray())
                                                 .All(hash => LocalStorage.Exists(Path.Combine(@"files", new RealmFile { Hash = hash }.GetStoragePath()))));
            AddWaitStep("wait", 20);
            AddAssert("nothing new", () => question, () => Is.Null);
            AddAssert("no warning", () => sharedNotice, () => Is.Null);

            AddStep("delete all maps", () => Game.BeatmapManager.Delete((System.Linq.Expressions.Expression<Func<BeatmapSetInfo, bool>>?)null, true));
            AddUntilStep("deleted", countSets, () => Is.EqualTo(0));
            AddAssert("osu!lazer has its maps", () => osu.Run(r => r.All<BeatmapSetInfo>().Count(s => !s.DeletePending)), () => Is.EqualTo(2));
        }

        /// <summary>
        /// The library stays as an older osu!lazer needs it, and scosu goes on with an upgraded copy.
        /// </summary>
        [Test]
        public void TestOutdatedSharedLibrary()
        {
            AddStep("share outdated library", () =>
            {
                shared = true;
                Realms.Realm.DeleteRealm(new Realms.RealmConfiguration(osu.DatabasePath));
                using var library = TestResources.OpenResource("official-library-52.realm");
                using var output = File.Create(osu.DatabasePath);
                library.CopyTo(output);
            });
            startGame();
            AddAssert("has own copy", () => Game.Realm.HasOwnCopy);
            AddAssert("has maps", countSets, () => Is.EqualTo(1));
            AddAssert("osu!lazer's is unchanged", () => RealmLibraryFile.GetVersion(osu.DatabasePath), () => Is.EqualTo(52));
            AddUntilStep("told about it", () => ownCopyNotice, () => Is.Not.Null);
            AddAssert("not about sharing", () => sharedNotice, () => Is.Null);

            AddStep("click message", () => ownCopyNotice!.TriggerClick());
            AddUntilStep("settings shown", () => Game.Settings.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddUntilStep("explained", () => note?.Text.ToString(), () => Is.EqualTo(ScosuImportStrings.OwnCopyNote.ToString()));
            AddStep("click stop sharing", () => Game.Settings.ChildrenOfType<LazerLibrarySettings>().Single().ChildrenOfType<DangerousSettingsButtonV2>().Single().TriggerClick());
            AddUntilStep("asked", () => dialog is StopSharingDialog);
            AddStep("confirm", () => dialog!.PerformOkAction());
            AddUntilStep("game exits", () => Game.Parent == null);

            AddStep("start again", () => AddGame(Game = new TestOsuGame(new OsuStorage(host, LocalStorage), API)));
            ConfirmAtMainMenu();
            AddAssert("not shared", () => importManager.IsShared, () => Is.False);
            AddAssert("no copy needed", () => Game.Realm.HasOwnCopy, () => Is.False);
            AddAssert("has own maps", countSets, () => Is.EqualTo(1));
            AddAssert("no message", () => ownCopyNotice, () => Is.Null);
        }

        [Test]
        public void TestChoosingFolderOfLazerOffersImport()
        {
            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Nothing)}");
            AddStep("not known yet", () => Game.LocalConfig.SetValue(OsuSetting.LazerImportPath, string.Empty));
            AddStep("settings of osu!lazer", () => File.WriteAllText(Path.Combine(osu.Library.Path, @"game.ini"), "Skin = argon"));

            AddStep("choose folder to move to", () => Game.PerformFromScreen(menu => menu.Push(new SelectScreen())));
            AddUntilStep("loaded", () => Game.ScreenStack.CurrentScreen is SelectScreen s && s.IsLoaded);
            AddStep("select osu!lazer's", () => ((SelectScreen)Game.ScreenStack.CurrentScreen).Select(osu.Library.Path));
            AddUntilStep("offers import", () => dialog?.HeaderText.ToString(), () => Is.EqualTo(ScosuImportStrings.ImportInsteadHeader.ToString()));
            AddStep("confirm", () => dialog!.PerformOkAction());

            AddUntilStep("import shown", () => overlay.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddAssert("from that folder", () => importManager.FindLibrary()?.Path, () => Is.EqualTo(osu.Library.Path));
            AddAssert("back in menu", () => Game.ScreenStack.CurrentScreen is not SelectScreen);
            AddAssert("folder not changed", () => LocalStorage.Exists(@"storage.ini") ? File.ReadAllText(LocalStorage.GetFullPath(@"storage.ini")) : string.Empty, () => Does.Not.Contain(osu.Library.Path));
            AddUntilStep("can import", () => importButton.Enabled.Value);
        }

        [Test]
        public void TestChoosingFolderOfLazerCanShareAnyway()
        {
            AddStep("can restart", () => restartable = true);
            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Nothing)}");
            AddStep("not known yet", () => Game.LocalConfig.SetValue(OsuSetting.LazerImportPath, string.Empty));
            AddStep("settings of osu!lazer", () => File.WriteAllText(Path.Combine(osu.Library.Path, @"game.ini"), "Skin = argon"));

            AddStep("choose folder to move to", () => Game.PerformFromScreen(menu => menu.Push(new SelectScreen())));
            AddUntilStep("loaded", () => Game.ScreenStack.CurrentScreen is SelectScreen s && s.IsLoaded);
            AddStep("select osu!lazer's", () => ((SelectScreen)Game.ScreenStack.CurrentScreen).Select(osu.Library.Path));
            AddUntilStep("offers import", () => dialog?.HeaderText.ToString(), () => Is.EqualTo(ScosuImportStrings.ImportInsteadHeader.ToString()));
            AddAssert("sharing is the dangerous choice", () => dialog!.Buttons.OfType<PopupDialogDangerousButton>().Single().Text.ToString(),
                () => Is.EqualTo(ScosuImportStrings.ShareAnyway.ToString()));
            AddStep("share anyway", () => dialog!.PerformAction<PopupDialogDangerousButton>());

            AddUntilStep("game exits", () => Game.Parent == null);
            AddAssert("restarts", () => ((RestartingGame)Game).WillRestart);
            AddAssert("folder changed", () => File.ReadAllText(LocalStorage.GetFullPath(@"storage.ini")), () => Does.Contain(osu.Library.Path));

            AddStep("start again", () => AddGame(Game = new TestOsuGame(new OsuStorage(host, LocalStorage), API)));
            ConfirmAtMainMenu();
            AddUntilStep("import available", () => Game.ChildrenOfType<LazerImportManager>().SingleOrDefault()?.IsLoaded == true);
            AddAssert("shared", () => importManager.IsShared);
            AddUntilStep("warned", () => sharedNotice, () => Is.Not.Null);
        }

        [Test]
        public void TestChoosingFolderOfScosuUsesIt()
        {
            string folder = string.Empty;

            startGame($"{nameof(OsuSetting.LazerImportMode)} = {nameof(LazerImportMode.Nothing)}");
            AddStep("make scosu library", () =>
            {
                folder = LocalStorage.GetFullPath(@"earlier", true);
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, @"client.realm"), string.Empty);
                File.WriteAllText(Path.Combine(folder, @"game.ini"), $"Skin = argon\n{nameof(OsuSetting.ScosuToken)} = ");
            });
            AddStep("choose folder to move to", () => Game.PerformFromScreen(menu => menu.Push(new SelectScreen())));
            AddUntilStep("loaded", () => Game.ScreenStack.CurrentScreen is SelectScreen s && s.IsLoaded);
            AddStep("select", () => ((SelectScreen)Game.ScreenStack.CurrentScreen).Select(folder));
            AddUntilStep("asks to use it", () => dialog?.HeaderText.ToString(), () => Is.EqualTo(MaintenanceSettingsStrings.TargetDirectoryAlreadyInstalledOsu.ToString()));
        }

        [Test]
        public void TestSharedLibraryWarnsOnce()
        {
            AddStep("share library", () =>
            {
                shared = true;
                sharedNoticeShown = true;
            });
            startGame();
            AddAssert("shared", () => importManager.IsShared);
            AddWaitStep("wait", 20);
            AddAssert("not warned again", () => sharedNotice, () => Is.Null);
        }

        private partial class RestartingGame : TestOsuGame
        {
            public bool WillRestart { get; private set; }

            public RestartingGame(Storage storage, IAPIProvider api)
                : base(storage, api)
            {
            }

            public override bool RestartAppWhenExited() => WillRestart = true;
        }

        private partial class SelectScreen : MigrationSelectScreen
        {
            public void Select(string path)
            {
                Directory.CreateDirectory(path);
                this.ChildrenOfType<OsuDirectorySelector>().Single().CurrentPath.Value = new DirectoryInfo(path);
                this.ChildrenOfType<RoundedButton>().Single().TriggerClick();
            }
        }
    }
}
