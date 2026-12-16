// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Collections;
using osu.Game.Collections.Sync;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Overlays.BeatmapCollections.Library;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// The library as reached through the collections overlay, with requests going through the game's API
    /// (<see cref="DummyAPIAccess"/>; nothing leaves the process).
    /// </summary>
    public partial class TestSceneOnlineCollectionLibraryIntegration : OsuManualInputManagerTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private OnlineBeatmapCollectionsOverlay overlay = null!;

        private static readonly string checksum = new string('a', 32);

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.CacheAs<IDialogOverlay>(new DialogOverlay());
            dependencies.CacheAs(new UserProfileOverlay());
            dependencies.Cache(new LargeTextureStore(dependencies.Get<IRenderer>()));
            dependencies.Cache(new OnlineAssetCachingStore(dependencies.Get<GameHost>(), dependencies.Get<RealmAccess>(), new TestSceneOnlineCollectionDetail.OfflineStore()));
            return dependencies;
        }

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("set up", () =>
            {
                Realm.Write(r => r.RemoveAll<BeatmapCollection>());
                LocalStorage.Delete(CollectionLinkStore.FILENAME);

                dummyAPI.Login("player", "password");
                dummyAPI.HandleRequest = request =>
                {
                    switch (request)
                    {
                        case GetBeatmapCollectionListRequest list:
                            list.TriggerSuccess(new APIBeatmapCollectionList
                            {
                                Collections = new List<APIBeatmapCollection> { new APIBeatmapCollection { Id = 5, OwnerId = 1, OwnerName = "curator", Name = "Shared", BeatmapCount = 1, IsPublic = true } },
                            });
                            return true;

                        case GetBeatmapCollectionRequest detail:
                            detail.TriggerSuccess(new APIBeatmapCollectionDetail
                            {
                                Id = 5, OwnerId = 1, OwnerName = "curator", Name = "Shared", BeatmapCount = 1, IsPublic = true,
                                Beatmaps = { new APIBeatmapCollectionBeatmap { Id = 77, BeatmapSetId = 7, Artist = "A", Title = "T", Difficulty = "D", Ruleset = "osu" } },
                            });
                            return true;

                        case GetLibraryCollectionRequest library:
                            library.TriggerSuccess(new APILibraryCollection
                            {
                                Id = 5, OwnerId = 1, OwnerName = "curator", Name = "Shared", IsPublic = true, Revision = 3,
                                Beatmaps = { new APILibraryBeatmap { Id = 77, BeatmapSetId = 7, Checksum = checksum, Artist = "A", Title = "T", Difficulty = "D" } },
                            });
                            return true;

                        default:
                            return false;
                    }
                };

                Child = overlay = new OnlineBeatmapCollectionsOverlay();
            });
            AddUntilStep("loaded", () => overlay.IsLoaded);
            AddStep("show", () => overlay.ShowBrowse());
        }

        private OnlineCollectionLibraryView? view => overlay.ChildrenOfType<OnlineCollectionLibraryView>().SingleOrDefault(v => v.IsAlive);

        private LibraryButton button(string label) => view!.ChildrenOfType<LibraryButton>().Where(b => b.Label.StartsWith(label, StringComparison.Ordinal))
                                                           .OrderBy(b => b.Label == label ? 0 : 1).First();

        private void clickText(string text)
        {
            AddUntilStep($"\"{text}\" shown", () => overlay.ChildrenOfType<SpriteText>().Any(t => t.Text.ToString() == text && t.IsPresent));
            AddStep($"click \"{text}\"", () =>
            {
                InputManager.MoveMouseTo(overlay.ChildrenOfType<SpriteText>().First(t => t.Text.ToString() == text && t.IsPresent));
                InputManager.Click(MouseButton.Left);
            });
        }

        [Test]
        public void TestOpenFromListAndBackOut()
        {
            clickText("Library");
            AddUntilStep("library open", () => view?.IsLoaded == true);
            AddWaitStep("settle", 3);
            AddAssert("inside the fixed panel", () => view!.DrawWidth <= 840 && view.DrawHeight <= 540 && view.DrawHeight >= 400);

            AddStep("escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("library closed", () => view == null);
            AddAssert("overlay still open", () => overlay.State.Value == Framework.Graphics.Containers.Visibility.Visible);

            AddStep("escape again", () => InputManager.Key(Key.Escape));
            AddUntilStep("overlay closed", () => overlay.State.Value == Framework.Graphics.Containers.Visibility.Hidden);
        }

        [Test]
        public void TestSaveFromDetailPage()
        {
            AddStep("open a collection", () => overlay.OpenCollection(5));
            clickText("Save / sync");
            AddUntilStep("library open", () => view?.IsLoaded == true);
            AddStep("save to this device", () => button("Save to this device").Activate());
            AddUntilStep("previewed", () => view!.Page == OnlineCollectionLibraryView.LibraryPage.SyncPreview && !view.Busy);
            AddStep("save", () => button("Save").Activate());
            AddUntilStep("saved", () => view!.Page == OnlineCollectionLibraryView.LibraryPage.Home && !view.Busy);
            AddAssert("on this device", () => Realm.Run(r =>
            {
                r.Refresh();
                return r.All<BeatmapCollection>().AsEnumerable().Single().BeatmapMD5Hashes.Single() == checksum;
            }));
        }
    }
}
