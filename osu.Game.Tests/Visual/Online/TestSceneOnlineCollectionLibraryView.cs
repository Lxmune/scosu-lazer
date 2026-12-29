// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Collections;
using osu.Game.Collections.Sync;
using osu.Game.Collections.Transfer;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapCollections.Library;
using osu.Game.Tests.NonVisual;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// Interaction tests for <see cref="OnlineCollectionLibraryView"/>, inside the collections panel's fixed footprint.
    /// The server is in memory and owners use the guest ID, so nothing is fetched from anywhere.
    /// </summary>
    public partial class TestSceneOnlineCollectionLibraryView : OsuManualInputManagerTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private static readonly Vector2 panel_size = new Vector2(840, 540);

        private FakeCollectionServer server = null!;
        private CollectionSyncService service = null!;
        private DependencyProvidingContainer host = null!;
        private Container panel = null!;
        private OnlineCollectionLibraryView view = null!;

        private int closed;
        private int refreshed;

        private static string hash(long id) => FakeCollectionServer.Hash(id);

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("set up", () =>
            {
                dummyAPI.Login("player", "password");
                dummyAPI.HandleRequest = _ => false;

                Realm.Write(r => r.RemoveAll<BeatmapCollection>());
                LocalStorage.Delete(CollectionLinkStore.FILENAME);

                server = new FakeCollectionServer { Account = new CollectionAccount("https://fake.invalid", dummyAPI.LocalUser.Value.OnlineID) };
                service = new CollectionSyncService(server) { Spacing = TimeSpan.FromHours(1) };
                closed = refreshed = 0;

                Child = host = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[] { (typeof(CollectionSyncService), service) },
                    Children = new Drawable[]
                    {
                        service,
                        panel = new Container { Anchor = Anchor.Centre, Origin = Anchor.Centre, Size = panel_size },
                    }
                };
            });
            AddUntilStep("service loaded", () => service.IsLoaded);
        }

        private void open(APIBeatmapCollectionDetail? detail = null)
        {
            AddStep("open library", () => panel.Child = view = new OnlineCollectionLibraryView(detail, () => closed++, () => refreshed++));
            AddUntilStep("loaded", () => view.IsLoaded);
        }

        private void addLocal(string name, params long[] maps)
            => AddStep($"add local \"{name}\"", () => Realm.Write(r => r.Add(new BeatmapCollection(name, maps.Select(hash).ToList()))));

        private string[] localMaps(string name) => Realm.Run(r =>
        {
            r.Refresh();
            return r.All<BeatmapCollection>().AsEnumerable().Single(c => c.Name == name).BeatmapMD5Hashes.ToArray();
        });

        // An exact label wins over one that merely starts with it.
        private LibraryButton button(string label) => view.ChildrenOfType<LibraryButton>().Where(b => b.Label.StartsWith(label, StringComparison.Ordinal))
                                                          .OrderBy(b => b.Label == label ? 0 : 1).First();

        private void click(string label)
        {
            AddUntilStep($"\"{label}\" available", () => view.ChildrenOfType<LibraryButton>().Any(b => b.Label.StartsWith(label, StringComparison.Ordinal) && b.Enabled.Value));
            AddStep($"click \"{label}\"", () =>
            {
                var target = button(label);
                target.FindClosestParent<osu.Game.Graphics.Containers.OsuScrollContainer>()?.ScrollIntoView(target, false);
                Schedule(() =>
                {
                    InputManager.MoveMouseTo(target);
                    InputManager.Click(MouseButton.Left);
                });
            });
            AddWaitStep("let it happen", 2);
        }

        private int tile(string caption) => view.ChildrenOfType<LibraryStatTile>().Single(t => t.Caption.ToEnglish() == caption).Value;

        private void waitFor(OnlineCollectionLibraryView.LibraryPage page)
            => AddUntilStep($"on {page}", () => view.Page == page && !view.Busy);

        private void assertFootprint()
        {
            AddAssert("panel footprint unchanged", () => panel.DrawSize == panel_size && view.DrawSize == panel_size);
            AddWaitStep("settle", 2);
            // Every control outside a scrolling area must be wholly inside the panel, at a normal height.
            AddAssert("fixed controls fit", () => view.ChildrenOfType<LibraryButton>()
                                                      .Where(b => b.FindClosestParent<osu.Game.Graphics.Containers.OsuScrollContainer>() == null)
                                                      .All(b => b.DrawHeight <= 40 && panel.ScreenSpaceDrawQuad.AABBFloat.Inflate(1).Contains(b.ScreenSpaceDrawQuad.AABBFloat)));
        }

        [Test]
        public void TestPublishPrivately()
        {
            addLocal("Warmups", 1, 2);
            open();
            assertFootprint();

            click("Publish privately");
            waitFor(OnlineCollectionLibraryView.LibraryPage.SyncPreview);
            AddAssert("previewed without changing anything", () => server.Collections.Count == 0 && tile("to upload") == 2);
            assertFootprint();

            click("Publish privately");
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);
            AddAssert("private on the server", () => server.Collections.Values.Single().IsPublic == false);
            AddAssert("says so", () => view.StatusText.Contains("Published privately"));
            AddAssert("caller told to refresh", () => refreshed == 1);
            AddAssert("back works again", () => button("Back").Enabled.Value);
            AddAssert("now linked", () => view.ChildrenOfType<LibraryButton>().Any(b => b.Label == "Review sync"));
        }

        [Test]
        public void TestSaveOnlineAndKeepUpdated()
        {
            APIBeatmapCollectionDetail detail = null!;

            AddStep("someone's collection", () =>
            {
                var remote = server.Add(1, "Tournament pool", 3, 1, 2);
                detail = new APIBeatmapCollectionDetail { Id = remote.Id, OwnerId = 1, OwnerName = "curator", Name = remote.Name, BeatmapCount = 3 };
            });
            AddStep("open from its detail page", () => panel.Child = view = new OnlineCollectionLibraryView(detail, () => closed++, () => refreshed++));
            AddUntilStep("loaded", () => view.IsLoaded);

            click("Save to this device");
            waitFor(OnlineCollectionLibraryView.LibraryPage.SyncPreview);
            AddAssert("three new, nothing saved yet", () => tile("new here") == 3 && Realm.Run(r => !r.All<BeatmapCollection>().Any()));

            click("Save");
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);
            AddAssert("saved in order", () => localMaps("Tournament pool").SequenceEqual(new[] { hash(3), hash(1), hash(2) }));
            AddAssert("automatic updates are opt-in", () => button("Keep this device updated").Label.EndsWith("Off", StringComparison.Ordinal));

            click("Keep this device updated");
            AddAssert("switched on", () => button("Keep this device updated").Label.EndsWith("On", StringComparison.Ordinal));
            assertFootprint();
        }

        [Test]
        public void TestSavingOverANamesakeIsAChoice()
        {
            APIBeatmapCollectionDetail detail = null!;

            addLocal("Pool", 9);
            AddStep("someone's collection with the same name", () =>
            {
                var remote = server.Add(1, "Pool", 1, 9);
                detail = new APIBeatmapCollectionDetail { Id = remote.Id, OwnerId = 1, OwnerName = "curator", Name = remote.Name, BeatmapCount = 2 };
            });
            AddStep("open from its detail page", () => panel.Child = view = new OnlineCollectionLibraryView(detail, () => closed++));
            AddUntilStep("loaded", () => view.IsLoaded);

            click("Save to this device");
            waitFor(OnlineCollectionLibraryView.LibraryPage.SyncPreview);
            click("Merge into the existing one");
            waitFor(OnlineCollectionLibraryView.LibraryPage.SyncPreview);
            AddUntilStep("previewing a merge", () => (tile("new here"), tile("already present"), tile("conflicts")) == (1, 1, 0));
            click("Apply changes");
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);
            AddAssert("merged after existing maps", () => localMaps("Pool").SequenceEqual(new[] { hash(9), hash(1) }));
        }

        [Test]
        public void TestKeyboardFocusSurvivesToggles()
        {
            addLocal("Aim", 5);
            open();

            string path = null!;
            AddStep("write a conflicting file", () =>
            {
                path = LocalStorage.GetFullPath($"{Guid.NewGuid()}.db");

                using var stream = File.Create(path);
                CollectionFile.Write(stream, new[] { new TransferCollection("Aim", new[] { hash(6) }) }, CollectionFileFormat.Stable);
            });
            AddStep("import it", () => view.ImportFile(path));
            waitFor(OnlineCollectionLibraryView.LibraryPage.ImportPreview);

            AddStep("tab twice", () =>
            {
                InputManager.Key(Key.Tab);
                InputManager.Key(Key.Tab);
            });
            AddAssert("on the conflict choice", () => view.KeyboardTarget!.Label.StartsWith("The conflict", StringComparison.Ordinal));
            AddStep("press space", () => InputManager.Key(Key.Space));
            AddUntilStep("still there, now showing keep both", () => view.KeyboardTarget?.Label == "The conflict: Keep both");
        }

        [Test]
        public void TestImportShowsNewPresentUnresolvedAndConflicts()
        {
            addLocal("Streams", 1, 2);
            addLocal("Aim", 5);
            open();

            string path = null!;

            AddStep("write a file", () =>
            {
                path = LocalStorage.GetFullPath($"{Guid.NewGuid()}.osdb");

                using var stream = File.Create(path);
                CollectionFile.Write(stream, new[]
                {
                    new TransferCollection("Streams", new[] { hash(1), hash(3), hash(3) }),
                    new TransferCollection("Aim", new[] { hash(5) }),
                    new TransferCollection("Fresh", new[] { hash(7), hash(8) }),
                }, CollectionFileFormat.Osdb);
            });

            click("Import file");
            AddUntilStep("choosing a file", () => view.Page == OnlineCollectionLibraryView.LibraryPage.ChooseFile);
            AddStep("choose it", () => view.ImportFile(path));
            waitFor(OnlineCollectionLibraryView.LibraryPage.ImportPreview);
            assertFootprint();

            AddAssert("counts", () => (tile("new maps"), tile("already here"), tile("not installed"), tile("conflicts")) == (3, 2, 5, 1));
            AddAssert("nothing changed yet", () => localMaps("Streams").Length == 2);

            click("The conflict");
            AddAssert("kept as a copy", () => view.ImportPlan!.Items.Single(i => i.Status == ImportStatus.Conflict).Action == ImportAction.Create);
            click("The conflict");
            click("The conflict");
            AddAssert("back to merge", () => view.ImportPlan!.Items.Single(i => i.Status == ImportStatus.Conflict).Action == ImportAction.Merge);

            AddStep("press import", () => button("Import changes").Activate());
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);
            AddAssert("merged without reordering", () => localMaps("Streams").SequenceEqual(new[] { hash(1), hash(2), hash(3) }));
            AddAssert("new one created", () => localMaps("Fresh").Length == 2);

            click("Undo");
            AddUntilStep("undone", () => !view.Busy && localMaps("Streams").Length == 2);
            AddAssert("created collection gone", () => Realm.Run(r => r.All<BeatmapCollection>().Count()) == 2);
        }

        [Test]
        public void TestDamagedFileIsExplained()
        {
            addLocal("Keep", 1);
            open();

            string path = null!;
            AddStep("write junk", () => File.WriteAllText(path = LocalStorage.GetFullPath($"{Guid.NewGuid()}.db"), "definitely not a collection"));
            AddStep("import it", () => view.ImportFile(path));
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);
            AddAssert("explained", () => view.StatusText.Contains("not a collection.db"));
            AddAssert("nothing changed", () => localMaps("Keep").Length == 1);
        }

        [Test]
        public void TestSyncConflictAndVersionConflict()
        {
            FakeCollectionServer.Collection remote = null!;

            addLocal("Mine", 1, 2);
            open();
            click("Publish privately");
            waitFor(OnlineCollectionLibraryView.LibraryPage.SyncPreview);
            click("Publish privately");
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);

            AddStep("remove one online, add another", () =>
            {
                remote = server.Collections.Values.Single();
                remote.Beatmaps.Remove(2);
                remote.Beatmaps.Add(4);
                remote.Revision++;
            });

            click("Review sync");
            waitFor(OnlineCollectionLibraryView.LibraryPage.SyncPreview);
            AddAssert("one new, one conflict", () => (tile("new here"), tile("already present"), tile("conflicts")) == (1, 1, 1));
            AddAssert("removals off", () => button("Apply removals").Label.EndsWith("Off", StringComparison.Ordinal));
            assertFootprint();

            AddStep("changes online meanwhile", () =>
            {
                remote.Beatmaps.Add(9);
                remote.Revision++;
            });
            click("Apply removals");
            AddStep("apply", () => button("Apply changes").Activate());
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);
            AddAssert("refused safely", () => view.StatusText.Contains("changed since this preview"));
            AddAssert("nothing changed here", () => localMaps("Mine").SequenceEqual(new[] { hash(1), hash(2) }));

            click("Review sync");
            waitFor(OnlineCollectionLibraryView.LibraryPage.SyncPreview);
            click("Apply removals");
            click("Apply changes");
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);
            AddAssert("removal applied, additions merged", () => localMaps("Mine").SequenceEqual(new[] { hash(1), hash(4), hash(9) }));
        }

        [Test]
        public void TestKeyboardOnly()
        {
            addLocal("Keys", 1);
            open();

            AddStep("tab to back", () => InputManager.Key(Key.Tab));
            AddAssert("focus ring on first control", () => view.KeyboardTarget?.Label == "Back" && view.KeyboardTarget.HasKeyboardFocus);
            AddStep("shift-tab wraps to the last", () =>
            {
                InputManager.PressKey(Key.ShiftLeft);
                InputManager.Key(Key.Tab);
                InputManager.ReleaseKey(Key.ShiftLeft);
            });
            AddAssert("on the last control", () => view.KeyboardTarget?.Label.StartsWith("Export collection.db", StringComparison.Ordinal) == true);

            AddUntilStep("tab to publish", () =>
            {
                if (view.KeyboardTarget?.Label == "Publish privately")
                    return true;

                InputManager.Key(Key.Tab);
                return false;
            });
            AddStep("press enter", () => InputManager.Key(Key.Enter));
            waitFor(OnlineCollectionLibraryView.LibraryPage.SyncPreview);

            AddStep("escape", () => InputManager.Key(Key.Escape));
            waitFor(OnlineCollectionLibraryView.LibraryPage.Home);
            AddAssert("not closed yet", () => closed == 0 && server.Collections.Count == 0);
            AddStep("escape again", () => InputManager.Key(Key.Escape));
            AddAssert("closed", () => closed == 1);
        }

        [Test]
        public void TestLargeLibraryIsPaged()
        {
            AddStep("many collections", () => Realm.Write(r =>
            {
                for (int i = 0; i < 500; i++)
                    r.Add(new BeatmapCollection($"Pack {i:000}", Enumerable.Range(1, 200).Select(j => hash(i * 200 + j)).ToList()));
            }));
            open();

            AddAssert("only a page of rows", () => view.ChildrenOfType<OnlineCollectionLibraryView.LibraryRow>().Count() == 40);
            click("Show more");
            AddAssert("another page", () => view.ChildrenOfType<OnlineCollectionLibraryView.LibraryRow>().Count() == 80);
            assertFootprint();
        }

        [Test]
        public void TestSignedOut()
        {
            addLocal("Offline", 1);
            AddStep("sign out", () =>
            {
                server.Account = null;
                dummyAPI.Logout();
            });
            open();

            AddAssert("cannot publish", () => !button("Publish privately").Enabled.Value);
            AddAssert("can still export", () => button("Export .osdb").Enabled.Value);
        }
    }
}
