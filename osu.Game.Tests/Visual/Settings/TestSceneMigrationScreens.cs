// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Settings.Sections.Maintenance;

namespace osu.Game.Tests.Visual.Settings
{
    public partial class TestSceneMigrationScreens : ScreenTestScene
    {
        [Cached(typeof(INotificationOverlay))]
        private readonly NotificationOverlay notifications;

        public TestSceneMigrationScreens()
        {
            Children = new Drawable[]
            {
                notifications = new NotificationOverlay
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                }
            };
        }

        [Test]
        public void TestDeleteSuccess()
        {
            AddStep("Push screen", () => Stack.Push(new TestMigrationSelectScreen(true)));
        }

        [Test]
        public void TestDeleteFails()
        {
            AddStep("Push screen", () => Stack.Push(new TestMigrationSelectScreen(false)));
        }

        /// <summary>
        /// Someone looking for their osu!lazer library can choose the wrong folder: nothing moves without asking.
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public void TestAsksBeforeMoving(bool empty)
        {
            string path = Path.Combine(Path.GetTempPath(), $"scosu-migration-{Guid.NewGuid():N}");
            string target = empty ? path : Path.Combine(path, @"scosu");
            TestMigrationSelectScreen screen = null!;

            AddStep("create folder", () =>
            {
                Directory.CreateDirectory(path);
                if (!empty)
                    File.WriteAllText(Path.Combine(path, "other.txt"), string.Empty);
            });
            AddStep("push screen", () => Stack.Push(screen = new TestMigrationSelectScreen(true)));
            AddUntilStep("loaded", () => screen.IsLoaded);

            AddStep("choose folder", () => screen.Select(path));
            AddUntilStep("asked", () => DialogOverlay.CurrentDialog is ConfirmDialog d && d.HeaderText.ToString().Contains(target));
            AddAssert("not moving", () => screen.Target, () => Is.Null);
            AddAssert("nothing created", () => Directory.Exists(Path.Combine(path, @"scosu")), () => Is.False);

            AddStep("cancel", () => DialogOverlay.CurrentDialog!.PerformAction<PopupDialogCancelButton>());
            AddWaitStep("wait", 3);
            AddAssert("not moving", () => screen.Target, () => Is.Null);

            AddStep("choose folder", () => screen.Select(path));
            AddUntilStep("asked", () => DialogOverlay.CurrentDialog is ConfirmDialog);
            AddStep("confirm", () => DialogOverlay.CurrentDialog!.PerformOkAction());
            AddUntilStep("moving", () => screen.Target, () => Is.EqualTo(target));
            AddStep("delete folder", () => Directory.Delete(path, true));
        }

        private partial class TestMigrationSelectScreen : MigrationSelectScreen
        {
            public string? Target { get; private set; }

            public void Select(string path)
            {
                this.ChildrenOfType<OsuDirectorySelector>().Single().CurrentPath.Value = new DirectoryInfo(path);
                this.ChildrenOfType<RoundedButton>().Single().TriggerClick();
            }

            private readonly bool deleteSuccess;

            public TestMigrationSelectScreen(bool deleteSuccess)
            {
                this.deleteSuccess = deleteSuccess;
            }

            protected override void BeginMigration(DirectoryInfo target)
            {
                Target = target.FullName;
                this.Push(new TestMigrationRunScreen(deleteSuccess));
            }

            private partial class TestMigrationRunScreen : MigrationRunScreen
            {
                private readonly bool success;

                public TestMigrationRunScreen(bool success)
                    : base(null)
                {
                    this.success = success;
                }

                protected override bool PerformMigration()
                {
                    Thread.Sleep(3000);
                    return success;
                }
            }
        }
    }
}
