// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Overlays.Notifications;
using Realms;

namespace osu.Game.Tests.Visual.Navigation
{
    /// <summary>
    /// The library shared with osu!lazer is from a version scosu doesn't know.
    /// </summary>
    [TestFixture]
    public partial class TestSceneStartupNewerLibrary : OsuGameTestScene
    {
        private bool usable;

        public override void SetUpSteps()
        {
        }

        protected override TestOsuGame CreateTestGame()
        {
            var configuration = new RealmConfiguration(LocalStorage.GetFullPath(OsuGameBase.CLIENT_DATABASE_FILENAME)) { SchemaVersion = 1000 };

            if (!usable)
            {
                var schema = configuration.Schema.GetBuilder();
                var collection = schema[nameof(BeatmapCollection)].GetBuilder();
                collection.Remove(nameof(BeatmapCollection.LastModified));
                schema[nameof(BeatmapCollection)] = collection.Build();
                configuration.Schema = schema.Build();
            }

            Realms.Realm.GetInstance(configuration).Dispose();
            return base.CreateTestGame();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestPlayerIsToldAboutSeparateLibrary(bool usable)
        {
            AddStep("set library", () => this.usable = usable);
            CreateNewGame();
            ConfirmAtMainMenu();

            AddAssert("library state", () => Game.Realm.LibraryState, () => Is.EqualTo(usable ? RealmLibraryState.Newer : RealmLibraryState.Separate));
            AddUntilStep("told once, if separate", () => Game.Notifications.AllNotifications.OfType<SimpleNotification>().Count(n => n.Text == ScosuNotificationStrings.SeparateLibrary),
                () => Is.EqualTo(usable ? 0 : 1));
        }
    }
}
