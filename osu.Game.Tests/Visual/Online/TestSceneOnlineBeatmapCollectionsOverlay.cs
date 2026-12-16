// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using osu.Framework.Platform;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Overlays.Dialog;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// Visual and interaction tests for <see cref="OnlineBeatmapCollectionsOverlay"/>.
    /// </summary>
    public partial class TestSceneOnlineBeatmapCollectionsOverlay : OsuManualInputManagerTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private OnlineBeatmapCollectionsOverlay overlay = null!;
        private DialogOverlay dialogOverlay = null!;
        private UserProfileOverlay userProfileOverlay = null!;

        private readonly List<APIRequest> receivedRequests = new List<APIRequest>();
        private Func<APIRequest, bool>? customHandler;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.CacheAs<IDialogOverlay>(dialogOverlay = new DialogOverlay());
            dependencies.CacheAs(userProfileOverlay = new UserProfileOverlay());
            dependencies.Cache(new LargeTextureStore(dependencies.Get<IRenderer>()));
            dependencies.Cache(new OnlineAssetCachingStore(dependencies.Get<GameHost>(), dependencies.Get<RealmAccess>(), new TestSceneOnlineCollectionDetail.OfflineStore()));
            return dependencies;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Add(overlay = new OnlineBeatmapCollectionsOverlay());
            Add(userProfileOverlay);
            Add(dialogOverlay);
        }

        [SetUp]
        public void SetUp() => Schedule(() =>
        {
            receivedRequests.Clear();
            customHandler = null;

            dummyAPI.Endpoints.WebsiteUrl = "https://scosu.net";
            dummyAPI.Login("player", "password");
            dummyAPI.HandleRequest = request =>
            {
                receivedRequests.Add(request);
                return customHandler?.Invoke(request) ?? false;
            };

            overlay.SetSearchQuery(string.Empty, immediate: false);
            overlay.ClearFilters(immediate: false);
            overlay.Sort.Value = BeatmapCollectionSort.Updated;
            overlay.Hide();
            userProfileOverlay.Hide();
            dialogOverlay.CurrentDialog?.PerformAction<PopupDialogCancelButton>();
        });

        [Test]
        public void TestVisualOverview()
        {
            AddStep("open browse with sample collections", () =>
            {
                long myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req =>
                {
                    switch (req)
                    {
                        case SearchBeatmapCollectionsRequest search:
                            search.TriggerSuccess(new APIBeatmapCollectionList
                            {
                                Collections = new List<APIBeatmapCollection>
                                {
                                    makeSummary(101, myId, "player", "Tech & Slider Classics", "Favorite rhythmically complex tech maps for warmups and multis.", true, 42, 0),
                                    makeSummary(102, 7, "mapper", "180-200 BPM Stream Practice", "Consistent long streams and finger control maps across 5–7 stars.", true, 28, 0),
                                    makeSummary(103, 12, "curator", "Tournament NM2 Showcase", "Clean aim control and burst patterns from recent community pools.", true, 16, 0),
                                },
                                HasMore = true,
                            });
                            return true;

                        case GetBeatmapCollectionRequest get:
                            get.TriggerSuccess(new APIBeatmapCollectionDetail
                            {
                                Id = get.CollectionId,
                                OwnerId = myId,
                                OwnerName = "player",
                                Name = "Tech & Slider Classics",
                                Description = "Favorite rhythmically complex tech maps for warmups and multis.",
                                IsPublic = true,
                                BeatmapCount = 2,
                                CoverBeatmapSetId = 0,
                                Beatmaps = new List<APIBeatmapCollectionBeatmap>
                                {
                                    makeBeatmap(1001, 0, "Camellia - Exit This Earth's Atomosphere", "Camellia", "Evolution", 6.42, "osu"),
                                    makeBeatmap(1002, 0, "xi - FREEDOM DiVE", "xi", "Four Dimensions", 7.65, "osu"),
                                },
                            });
                            return true;
                    }

                    return false;
                };

                overlay.ShowBrowse(makeBeatmapInfo(1001, 0, "Exit This Earth's Atomosphere", "Camellia", "Evolution", 6.42));
            });

            AddUntilStep("sample collections loaded", () => overlay.Collections.Count, () => Is.EqualTo(3));
            AddAssert("has more button available", () => overlay.HasMore, () => Is.True);
        }

        [Test]
        public void TestBrowseSearchPaginationAndRetry()
        {
            bool failFirst = true;

            AddStep("configure browse handler", () => customHandler = req =>
            {
                if (req is SearchBeatmapCollectionsRequest search)
                {
                    if (failFirst)
                    {
                        failFirst = false;
                        search.TriggerFailure(new WebException("offline"));
                        return true;
                    }

                    if (search.Query == "tech")
                    {
                        search.TriggerSuccess(new APIBeatmapCollectionList
                        {
                            Collections = new List<APIBeatmapCollection>
                            {
                                makeSummary(10, 7, "mapper", "Tech Pack", "Slider tech", true, 12, 1001),
                            },
                            HasMore = false,
                        });
                        return true;
                    }

                    if (search.Page == 1)
                    {
                        search.TriggerSuccess(new APIBeatmapCollectionList
                        {
                            Collections = new List<APIBeatmapCollection>
                            {
                                makeSummary(1, 2, "alice", "Warmup Streams", "180-200 BPM", true, 24, 2001),
                                makeSummary(2, 3, "bob", "Jump Practice", "Aim drills", true, 15, 2002),
                            },
                            HasMore = true,
                        });
                        return true;
                    }

                    search.TriggerSuccess(new APIBeatmapCollectionList
                    {
                        Collections = new List<APIBeatmapCollection>
                        {
                            makeSummary(3, 4, "carol", "Finger Control", "Bursts", true, 9, 2003),
                        },
                        HasMore = false,
                    });
                    return true;
                }

                return false;
            });

            AddStep("open browse", () => overlay.ShowBrowse());
            AddUntilStep("failed state shown", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.Failed));

            AddStep("retry", () => overlay.Refresh());
            AddUntilStep("page 1 loaded", () => overlay.Collections.Count, () => Is.EqualTo(2));
            AddAssert("has more is true", () => overlay.HasMore, () => Is.True);

            AddStep("load more", () => overlay.LoadMore());
            AddUntilStep("page 2 appended", () => overlay.Collections.Count, () => Is.EqualTo(3));
            AddAssert("has more is false", () => overlay.HasMore, () => Is.False);

            AddStep("search for tech", () => overlay.SetSearchQuery("tech"));
            AddUntilStep("filtered result loaded", () => overlay.Collections.Select(c => c.Name).ToArray(), () => Is.EqualTo(new[] { "Tech Pack" }));
        }

        [Test]
        public void TestSearchMyCollections()
        {
            string query = string.Empty;
            AddStep("configure search", () => customHandler = request =>
            {
                if (request is not GetMyBeatmapCollectionsRequest mine)
                    return false;

                query = mine.Query;
                mine.TriggerSuccess(new APIBeatmapCollectionList());
                return true;
            });
            AddStep("open mine", () => overlay.ShowMine());
            AddStep("search", () => overlay.SetSearchQuery("secret"));
            AddUntilStep("owner query sent", () => query, () => Is.EqualTo("secret"));
        }

        [Test]
        public void TestCreatePrivateByDefaultEditShareAndDelete()
        {
            long myId = 0;

            AddStep("capture user id & configure handler", () =>
            {
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req =>
                {
                    switch (req)
                    {
                        case GetMyBeatmapCollectionsRequest mine:
                            mine.TriggerSuccess(new APIBeatmapCollectionList());
                            return true;

                        case CreateBeatmapCollectionRequest create:
                            create.TriggerSuccess(new APIBeatmapCollectionDetail
                            {
                                Id = 55,
                                OwnerId = myId,
                                OwnerName = "player",
                                Name = create.Name,
                                Description = create.Description,
                                IsPublic = create.IsPublic,
                                BeatmapCount = create.BeatmapIds.Count,
                                CoverBeatmapSetId = 0,
                                Beatmaps = new List<APIBeatmapCollectionBeatmap>(),
                            });
                            return true;

                        case UpdateBeatmapCollectionRequest update:
                            update.TriggerSuccess(new APIBeatmapCollectionDetail
                            {
                                Id = update.CollectionId,
                                OwnerId = myId,
                                OwnerName = "player",
                                Name = update.Name,
                                Description = update.Description,
                                IsPublic = update.IsPublic,
                                BeatmapCount = 0,
                                CoverBeatmapSetId = 0,
                                Beatmaps = new List<APIBeatmapCollectionBeatmap>(),
                            });
                            return true;

                        case DeleteBeatmapCollectionRequest del:
                            del.TriggerSuccess();
                            return true;
                    }

                    return false;
                };
            });

            AddStep("open my collections", () => overlay.ShowMine());
            AddUntilStep("empty mine", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.Empty));

            AddStep("open create editor", () => overlay.OpenCreateEditor());
            AddUntilStep("editor open", () => overlay.ActiveSubView is OnlineCollectionEditor);
            AddAssert("private by default", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).PublicCheckbox.Current.Value, () => Is.False);
            AddAssert("submit disabled while empty", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).SubmitButton.Enabled.Value, () => Is.False);

            AddStep("enter name and submit", () =>
            {
                var editor = (OnlineCollectionEditor)overlay.ActiveSubView!;
                editor.NameTextBox.Text = "My Secret Pack";
                editor.DescriptionTextBox.Text = "Private practice list";
                editor.Submit();
            });

            AddUntilStep("detail opened for created collection", () => overlay.ActiveDetailView?.Detail?.Id, () => Is.EqualTo(55));
            AddAssert("created as private", () => overlay.ActiveDetailView!.Detail!.IsPublic, () => Is.False);
            AddAssert("private cannot copy share link", () => overlay.CopyShareLink(overlay.ActiveDetailView!.Detail!), () => Is.False);

            AddStep("open edit editor and make public", () =>
            {
                overlay.OpenEditEditor(overlay.ActiveDetailView!.Detail!);
                var editor = (OnlineCollectionEditor)overlay.ActiveSubView!;
                editor.NameTextBox.Text = "My Public Pack";
                editor.PublicCheckbox.Current.Value = true;
                editor.Submit();
            });

            AddUntilStep("detail updated to public", () => overlay.ActiveDetailView?.Detail?.IsPublic, () => Is.True);
            AddAssert("renamed", () => overlay.ActiveDetailView!.Detail!.Name, () => Is.EqualTo("My Public Pack"));
            AddAssert("public share link copied", () => overlay.CopyShareLink(overlay.ActiveDetailView!.Detail!), () => Is.True);
            AddAssert("share link uses website URL", () => overlay.LastCopiedShareUrl, () => Is.EqualTo("https://scosu.net/beatmap-collections/55"));

            AddStep("request delete", () => overlay.RequestDelete(overlay.ActiveDetailView!.Detail!));
            AddUntilStep("delete confirmation dialog open", () => dialogOverlay.CurrentDialog is OnlineCollectionDeleteDialog);
            AddStep("confirm delete", () => dialogOverlay.CurrentDialog!.PerformAction<PopupDialogDangerousButton>());

            AddUntilStep("delete request sent", () => receivedRequests.OfType<DeleteBeatmapCollectionRequest>().Any(r => r.CollectionId == 55));
            AddUntilStep("detail closed after delete", () => overlay.ActiveDetailView, () => Is.Null);
            AddAssert("removed from list", () => overlay.Collections, () => Is.Empty);
        }

        [Test]
        public void TestDetailInsertionOrderAndAddRemoveMaps()
        {
            long myId = 0;

            AddStep("configure detail handler", () =>
            {
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req =>
                {
                    switch (req)
                    {
                        case GetMyBeatmapCollectionsRequest mine:
                            mine.TriggerSuccess(new APIBeatmapCollectionList
                            {
                                Collections = new List<APIBeatmapCollection>
                                {
                                    makeSummary(77, myId, "player", "Tournament Pool", "NM + HD", true, 2, 3001),
                                },
                                HasMore = false,
                            });
                            return true;

                        case GetBeatmapCollectionRequest get when get.CollectionId == 77:
                            get.TriggerSuccess(new APIBeatmapCollectionDetail
                            {
                                Id = 77,
                                OwnerId = myId,
                                OwnerName = "player",
                                Name = "Tournament Pool",
                                Description = "NM + HD",
                                IsPublic = true,
                                BeatmapCount = 2,
                                CoverBeatmapSetId = 3001,
                                Beatmaps = new List<APIBeatmapCollectionBeatmap>
                                {
                                    makeBeatmap(101, 3001, "First Song", "Artist 1", "Expert", 6.1, "osu"),
                                    makeBeatmap(102, 3002, "Second Song", "Artist 2", "Oni", 5.4, "taiko"),
                                },
                            });
                            return true;

                        case AddBeatmapToCollectionRequest add:
                            add.TriggerSuccess();
                            return true;

                        case RemoveBeatmapFromCollectionRequest rem:
                            rem.TriggerSuccess();
                            return true;
                    }

                    return false;
                };
            });

            AddStep("open mine with selected difficulty", () => overlay.ShowMine(makeBeatmapInfo(103, 3003, "Third Song", "Artist 3", "Insane", 5.8)));
            AddUntilStep("collection loaded", () => overlay.Collections.Count, () => Is.EqualTo(1));

            AddStep("open detail", () => overlay.OpenCollection(77));
            AddUntilStep("detail loaded with 2 maps in insertion order", () => overlay.ActiveDetailView?.Detail?.Beatmaps.Select(b => b.Id).ToArray(),
                () => Is.EqualTo(new long[] { 101, 102 }));

            AddStep("click add current difficulty", () =>
            {
                var btn = overlay.ActiveDetailView!.ChildrenOfType<osu.Game.Graphics.UserInterfaceV2.RoundedButton>()
                                 .First(b => b.Text == OnlineBeatmapCollectionStrings.AddCurrentDifficulty);
                btn.TriggerClick();
            });
            AddUntilStep("current difficulty added", () => overlay.ActiveDetailView!.Detail!.Beatmaps.Select(b => b.Id).ToArray(),
                () => Is.EqualTo(new long[] { 101, 102, 103 }));

            AddStep("remove first beatmap", () =>
            {
                var firstRow = overlay.ActiveDetailView!.ChildrenOfType<OnlineCollectionDetailView.DrawableCollectionBeatmapRow>().First();
                firstRow.ChildrenOfType<osu.Game.Graphics.UserInterface.IconButton>().Single().TriggerClick();
            });
            AddUntilStep("first beatmap removed", () => overlay.ActiveDetailView!.Detail!.Beatmaps.Select(b => b.Id).ToArray(),
                () => Is.EqualTo(new long[] { 102, 103 }));
            AddAssert("cover updated to new first map", () => overlay.ActiveDetailView!.Detail!.CoverBeatmapSetId, () => Is.EqualTo(3002));
        }

        [Test]
        public void TestThisDifficulty404AndKeyboardNavigation()
        {
            AddStep("configure handlers", () => customHandler = req =>
            {
                switch (req)
                {
                    case GetBeatmapCollectionsForBeatmapRequest forMap:
                        forMap.TriggerFailure(new APIException("Not found", null, HttpStatusCode.NotFound));
                        return true;

                    case SearchBeatmapCollectionsRequest search:
                        search.TriggerSuccess(new APIBeatmapCollectionList
                        {
                            Collections = new List<APIBeatmapCollection>
                            {
                                makeSummary(1, 2, "alice", "First", "", true, 1, 1001),
                                makeSummary(2, 3, "bob", "Second", "", true, 1, 1002),
                            },
                            HasMore = false,
                        });
                        return true;

                    case GetBeatmapCollectionRequest get:
                        get.TriggerSuccess(new APIBeatmapCollectionDetail
                        {
                            Id = get.CollectionId,
                            OwnerId = 3,
                            OwnerName = "bob",
                            Name = "Second",
                            Description = "Desc",
                            IsPublic = true,
                            BeatmapCount = 1,
                            CoverBeatmapSetId = 1002,
                            Beatmaps = new List<APIBeatmapCollectionBeatmap>
                            {
                                makeBeatmap(201, 1002, "Track", "Artist", "Hard", 4.2, "osu"),
                            },
                        });
                        return true;
                }

                return false;
            });

            AddStep("open for difficulty returning 404", () => overlay.ShowFor(makeBeatmapInfo(999, 99, "Unknown", "Artist", "Normal", 2.5)));
            AddUntilStep("404 treated as empty", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.Empty));

            AddStep("switch to browse", () => overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Browse);
            AddUntilStep("2 cards loaded", () => overlay.Collections.Count, () => Is.EqualTo(2));
            AddAssert("first card selected", () => overlay.SelectedCard?.Collection.Id, () => Is.EqualTo(1));

            AddStep("press Down", () => InputManager.Key(Key.Down));
            AddAssert("second card selected", () => overlay.SelectedCard?.Collection.Id, () => Is.EqualTo(2));

            AddStep("press Enter to open detail", () => InputManager.Key(Key.Enter));
            AddUntilStep("second collection detail opened", () => overlay.ActiveDetailView?.Detail?.Id, () => Is.EqualTo(2));

            AddStep("press Escape to return to list", () => InputManager.Key(Key.Escape));
            AddUntilStep("back at list", () => overlay.ActiveDetailView, () => Is.Null);
            AddAssert("overlay still visible", () => overlay.State.Value, () => Is.EqualTo(Visibility.Visible));

            AddStep("press Escape again to hide overlay", () => InputManager.Key(Key.Escape));
            AddUntilStep("overlay hidden", () => overlay.State.Value, () => Is.EqualTo(Visibility.Hidden));
        }

        [Test]
        public void TestStaleRequestIgnoredAndAccountPrivacyCleared()
        {
            SearchBeatmapCollectionsRequest? delayedBrowse = null;
            long myId = 0;

            AddStep("configure delayed & private handlers", () =>
            {
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req =>
                {
                    switch (req)
                    {
                        case SearchBeatmapCollectionsRequest search when string.IsNullOrEmpty(search.Query):
                            delayedBrowse = search; // hold it without completing yet
                            return true;

                        case GetMyBeatmapCollectionsRequest mine:
                            mine.TriggerSuccess(new APIBeatmapCollectionList
                            {
                                Collections = new List<APIBeatmapCollection>
                                {
                                    makeSummary(88, myId, "player", "Private Vault", "Secret", false, 1, 0),
                                },
                                HasMore = false,
                            });
                            return true;

                        case GetBeatmapCollectionRequest get when get.CollectionId == 88:
                            get.TriggerSuccess(new APIBeatmapCollectionDetail
                            {
                                Id = 88,
                                OwnerId = myId,
                                OwnerName = "player",
                                Name = "Private Vault",
                                Description = "Secret",
                                IsPublic = false,
                                BeatmapCount = 1,
                                CoverBeatmapSetId = 0,
                                Beatmaps = new List<APIBeatmapCollectionBeatmap>
                                {
                                    makeBeatmap(500, 50, "Secret Map", "Artist", "Extra", 7.0, "osu"),
                                },
                            });
                            return true;
                    }

                    return false;
                };
            });

            AddStep("open browse (slow request in flight)", () => overlay.ShowBrowse());
            AddUntilStep("browse request captured", () => delayedBrowse != null);

            AddStep("switch to My collections before browse finishes", () => overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Mine);
            AddUntilStep("private collection loaded", () => overlay.Collections.Select(c => c.Name).ToArray(), () => Is.EqualTo(new[] { "Private Vault" }));

            AddStep("complete stale browse request", () => delayedBrowse!.TriggerSuccess(new APIBeatmapCollectionList
            {
                Collections = new List<APIBeatmapCollection>
                {
                    makeSummary(1, 2, "other", "Stale Public", "", true, 1, 0),
                },
            }));
            AddAssert("stale response ignored", () => overlay.Collections.Select(c => c.Name).ToArray(), () => Is.EqualTo(new[] { "Private Vault" }));

            AddStep("open private detail", () => overlay.OpenCollection(88));
            AddUntilStep("private detail open", () => overlay.ActiveDetailView?.Detail?.Id, () => Is.EqualTo(88));

            AddStep("log out", () => dummyAPI.Logout());
            AddUntilStep("private detail cleared on logout", () => overlay.ActiveDetailView, () => Is.Null);
            AddAssert("private list cleared on logout", () => overlay.Collections, () => Is.Empty);
            AddUntilStep("logged out status shown", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.LoggedOut));
        }

        [Test]
        public void TestLoggedOutBrowseAndDifficultyAndRefreshOnSignIn()
        {
            AddStep("configure handlers and log out", () =>
            {
                customHandler = req =>
                {
                    switch (req)
                    {
                        case SearchBeatmapCollectionsRequest search:
                            search.TriggerSuccess(new APIBeatmapCollectionList
                            {
                                Collections = new List<APIBeatmapCollection>
                                {
                                    makeSummary(11, 2, "alice", "Public Browse Pack", "", true, 3, 1001),
                                },
                                HasMore = false,
                            });
                            return true;

                        case GetBeatmapCollectionsForBeatmapRequest forMap:
                            forMap.TriggerSuccess(new APIBeatmapCollectionList
                            {
                                Collections = new List<APIBeatmapCollection>
                                {
                                    makeSummary(12, 3, "bob", "Difficulty Pack", "", true, 5, 1002),
                                },
                                HasMore = false,
                            });
                            return true;
                    }

                    return false;
                };

                dummyAPI.Logout();
                receivedRequests.Clear();
            });

            AddStep("open browse while logged out", () => overlay.ShowBrowse());
            AddUntilStep("logged out status shown in browse", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.LoggedOut));
            AddAssert("no browse request queued while logged out", () => receivedRequests, () => Is.Empty);
            AddAssert("retry button hidden in browse logged-out state", () => overlay.ChildrenOfType<osu.Game.Graphics.UserInterfaceV2.RoundedButton>()
                                                                                     .Where(b => b.Text == OnlineBeatmapCollectionStrings.Retry)
                                                                                     .All(b => b.Alpha == 0));

            AddStep("open this difficulty while logged out", () => overlay.ShowFor(makeBeatmapInfo(100, 10, "Song", "Artist", "Insane", 5.2)));
            AddAssert("in difficulty mode", () => overlay.Mode.Value, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListMode.Difficulty));
            AddUntilStep("logged out status shown in difficulty mode", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.LoggedOut));
            AddAssert("no difficulty request queued while logged out", () => receivedRequests, () => Is.Empty);
            AddAssert("retry button hidden in difficulty logged-out state", () => overlay.ChildrenOfType<osu.Game.Graphics.UserInterfaceV2.RoundedButton>()
                                                                                         .Where(b => b.Text == OnlineBeatmapCollectionStrings.Retry)
                                                                                         .All(b => b.Alpha == 0));

            AddStep("sign in while overlay is open", () => dummyAPI.Login("player", "password"));
            AddUntilStep("difficulty collections loaded after sign-in", () => overlay.Collections.Select(c => c.Name).ToArray(),
                () => Is.EqualTo(new[] { "Difficulty Pack" }));
            AddAssert("loaded status", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.Loaded));

            AddStep("switch to browse after sign-in", () => overlay.Mode.Value = OnlineBeatmapCollectionsOverlay.ListMode.Browse);
            AddUntilStep("browse collections loaded", () => overlay.Collections.Select(c => c.Name).ToArray(),
                () => Is.EqualTo(new[] { "Public Browse Pack" }));

            AddStep("log out again", () =>
            {
                receivedRequests.Clear();
                dummyAPI.Logout();
            });
            AddUntilStep("returned to logged out state", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.LoggedOut));
            AddAssert("collections cleared on logout", () => overlay.Collections, () => Is.Empty);
            AddAssert("no request queued after logout", () => receivedRequests, () => Is.Empty);

            // The real API signs in and out from its own thread (as when the game starts).
            AddStep("sign in from the API thread", () => Task.Run(() => dummyAPI.Login("player", "password")).WaitSafely());
            AddUntilStep("collections loaded after background sign-in", () => overlay.Collections.Select(c => c.Name).ToArray(),
                () => Is.EqualTo(new[] { "Public Browse Pack" }));
            AddStep("hide overlay", () => overlay.Hide());
            AddStep("sign out from the API thread", () => Task.Run(() => dummyAPI.Logout()).WaitSafely());
            AddStep("show overlay", () => overlay.ShowBrowse());
            AddUntilStep("logged out after background sign-out", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.LoggedOut));
            AddAssert("collections cleared after background sign-out", () => overlay.Collections, () => Is.Empty);
        }

        [Test]
        public void TestEditorUnicodeScalarValidationAndEditPreservation()
        {
            string maxEmojiName = string.Concat(Enumerable.Repeat("\U0001F3B5", APIBeatmapCollection.MAX_NAME_LENGTH));
            string maxEmojiDesc = string.Concat(Enumerable.Repeat("\U0001F3B5", APIBeatmapCollection.MAX_DESCRIPTION_LENGTH));
            UpdateBeatmapCollectionRequest? capturedUpdate = null;
            long myId = 0;

            AddStep("configure update handler", () =>
            {
                myId = dummyAPI.LocalUser.Value.OnlineID;
                customHandler = req =>
                {
                    switch (req)
                    {
                        case GetMyBeatmapCollectionsRequest mine:
                            mine.TriggerSuccess(new APIBeatmapCollectionList());
                            return true;

                        case UpdateBeatmapCollectionRequest update:
                            capturedUpdate = update;
                            update.TriggerSuccess(new APIBeatmapCollectionDetail
                            {
                                Id = update.CollectionId,
                                OwnerId = myId,
                                OwnerName = "player",
                                Name = update.Name,
                                Description = update.Description,
                                IsPublic = update.IsPublic,
                                BeatmapCount = 0,
                                CoverBeatmapSetId = 0,
                                Beatmaps = new List<APIBeatmapCollectionBeatmap>(),
                            });
                            return true;
                    }

                    return false;
                };
            });

            AddStep("open edit editor with max-length emoji name and description", () =>
            {
                overlay.ShowMine();
                overlay.OpenEditEditor(new APIBeatmapCollectionDetail
                {
                    Id = 91,
                    OwnerId = myId,
                    OwnerName = "player",
                    Name = maxEmojiName,
                    Description = maxEmojiDesc,
                    IsPublic = false,
                });
            });

            AddUntilStep("editor open", () => overlay.ActiveSubView is OnlineCollectionEditor);
            AddAssert("emoji name preserved without truncation", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).NameTextBox.Text, () => Is.EqualTo(maxEmojiName));
            AddAssert("emoji description preserved without truncation", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).DescriptionTextBox.Text, () => Is.EqualTo(maxEmojiDesc));
            AddAssert("name counter shows 80 / 80", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).NameCounter.Text.ToString(), () => Is.EqualTo("80 / 80"));
            AddAssert("description counter shows 500 / 500", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).DescriptionCounter.Text.ToString(), () => Is.EqualTo("500 / 500"));
            AddAssert("submit enabled for valid max-length emoji content", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).SubmitButton.Enabled.Value, () => Is.True);

            AddStep("exceed name by 1 emoji", () =>
            {
                var editor = (OnlineCollectionEditor)overlay.ActiveSubView!;
                editor.NameTextBox.Text = maxEmojiName + "\U0001F3B5";
            });
            AddAssert("name counter shows 81 / 80", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).NameCounter.Text.ToString(), () => Is.EqualTo("81 / 80"));
            AddAssert("submit disabled when name exceeds 80 scalars", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).SubmitButton.Enabled.Value, () => Is.False);

            AddStep("restore name and exceed description by 1 emoji", () =>
            {
                var editor = (OnlineCollectionEditor)overlay.ActiveSubView!;
                editor.NameTextBox.Text = maxEmojiName;
                editor.DescriptionTextBox.Text = maxEmojiDesc + "\U0001F3B5";
            });
            AddAssert("description counter shows 501 / 500", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).DescriptionCounter.Text.ToString(), () => Is.EqualTo("501 / 500"));
            AddAssert("submit disabled when description exceeds 500 scalars", () => ((OnlineCollectionEditor)overlay.ActiveSubView!).SubmitButton.Enabled.Value, () => Is.False);

            AddStep("restore description, toggle public, and save", () =>
            {
                var editor = (OnlineCollectionEditor)overlay.ActiveSubView!;
                editor.DescriptionTextBox.Text = maxEmojiDesc;
                editor.PublicCheckbox.Current.Value = true;
                editor.Submit();
            });
            AddUntilStep("update request sent", () => capturedUpdate != null);
            AddAssert("updated name preserves all 80 emoji", () => capturedUpdate!.Name, () => Is.EqualTo(maxEmojiName));
            AddAssert("updated description preserves all 500 emoji", () => capturedUpdate!.Description, () => Is.EqualTo(maxEmojiDesc));
            AddAssert("updated visibility applied", () => capturedUpdate!.IsPublic, () => Is.True);
        }

        [Test]
        public void TestFavouritesSortFiltersOwnerProfileAndRefreshOnReturn()
        {
            SearchBeatmapCollectionsRequest? lastSearch = null;
            GetFavouriteBeatmapCollectionsRequest? lastFavourites = null;
            bool failNextFavourite = false;
            int browseRefreshCount = 0;

            AddStep("configure handlers", () => customHandler = req =>
            {
                switch (req)
                {
                    case SearchBeatmapCollectionsRequest search:
                        lastSearch = search;
                        browseRefreshCount++;
                        search.TriggerSuccess(new APIBeatmapCollectionList
                        {
                            Collections = new List<APIBeatmapCollection>
                            {
                                new APIBeatmapCollection
                                {
                                    Id = 10,
                                    OwnerId = 777,
                                    OwnerName = "curator",
                                    Name = "Stream Pack",
                                    Description = "High BPM streams",
                                    IsPublic = true,
                                    BeatmapCount = 12,
                                    CoverBeatmapSetId = 1001,
                                    IsFavourite = false,
                                    FavouriteCount = 5,
                                    AverageStars = 6.2,
                                    MinBpm = 180,
                                    MaxBpm = 220,
                                    DurationSeconds = 1820,
                                },
                            },
                            HasMore = false,
                        });
                        return true;

                    case GetFavouriteBeatmapCollectionsRequest favList:
                        lastFavourites = favList;
                        favList.TriggerSuccess(new APIBeatmapCollectionList
                        {
                            Collections = new List<APIBeatmapCollection>
                            {
                                new APIBeatmapCollection
                                {
                                    Id = 10,
                                    OwnerId = 777,
                                    OwnerName = "curator",
                                    Name = "Stream Pack",
                                    IsPublic = true,
                                    BeatmapCount = 12,
                                    IsFavourite = true,
                                    FavouriteCount = 6,
                                    AverageStars = 6.2,
                                },
                            },
                            HasMore = false,
                        });
                        return true;

                    case SetBeatmapCollectionFavouriteRequest favReq:
                        if (failNextFavourite)
                        {
                            failNextFavourite = false;
                            favReq.TriggerFailure(new WebException("failed"));
                        }
                        else
                        {
                            favReq.TriggerSuccess();
                        }

                        return true;

                    case GetBeatmapCollectionRequest get:
                        get.TriggerSuccess(new APIBeatmapCollectionDetail
                        {
                            Id = get.CollectionId,
                            OwnerId = dummyAPI.LocalUser.Value.OnlineID,
                            OwnerName = "player",
                            Name = "Stream Pack",
                            IsPublic = true,
                            BeatmapCount = 1,
                            CoverBeatmapSetId = 1001,
                            Beatmaps = new List<APIBeatmapCollectionBeatmap>
                            {
                                makeBeatmap(101, 1001, "Song", "Artist", "Expert", 6.2, "osu"),
                            },
                        });
                        return true;

                    case AddBeatmapToCollectionRequest add:
                        add.TriggerSuccess();
                        return true;
                }

                return false;
            });

            AddStep("open browse", () => overlay.ShowBrowse(makeBeatmapInfo(102, 1002, "Added", "Artist", "Extra", 6.5)));
            AddUntilStep("browse loaded", () => overlay.Collections.Count, () => Is.EqualTo(1));

            AddStep("change sort to popular and filter osu 5-7 stars", () =>
            {
                overlay.Sort.Value = BeatmapCollectionSort.Popular;
                overlay.RulesetFilter.Value = "osu";
                overlay.SetStarRange(5, 7);
            });
            AddUntilStep("filtered request sent", () =>
                lastSearch?.Sort == BeatmapCollectionSort.Popular
                && lastSearch.Ruleset == "osu"
                && lastSearch.MinStars == 5
                && lastSearch.MaxStars == 7);

            AddStep("favourite collection", () => overlay.ToggleFavourite(overlay.Collections[0]));
            AddUntilStep("favourite state updated", () => overlay.Collections[0].IsFavourite && overlay.Collections[0].FavouriteCount == 6);

            AddStep("fail next unfavourite and verify rollback", () =>
            {
                failNextFavourite = true;
                overlay.ToggleFavourite(overlay.Collections[0]);
            });
            AddUntilStep("favourite rolled back after failure", () => overlay.Collections[0].IsFavourite && overlay.Collections[0].FavouriteCount == 6);

            AddStep("click owner to open profile", () =>
            {
                var card = overlay.ChildrenOfType<DrawableOnlineCollectionCard>().Single();
                var ownerClickable = card.ChildrenOfType<osu.Game.Graphics.Containers.OsuClickableContainer>()
                                         .First(c => c.TooltipText == OnlineBeatmapCollectionStrings.ViewProfile);
                ownerClickable.TriggerClick();
            });
            AddUntilStep("profile overlay opened without opening detail", () =>
                userProfileOverlay.State.Value == Visibility.Visible && overlay.ActiveDetailView == null);
            AddStep("hide profile overlay", () => userProfileOverlay.Hide());

            AddStep("open favourites tab", () => overlay.ShowFavourites());
            AddUntilStep("favourites loaded", () => lastFavourites != null && overlay.Collections.Count == 1);

            AddStep("unfavourite inside favourites tab", () => overlay.ToggleFavourite(overlay.Collections[0]));
            AddUntilStep("removed from favourites list", () => overlay.Collections.Count == 0 && overlay.Status == OnlineBeatmapCollectionsOverlay.ListStatus.Empty);

            AddStep("switch back to browse and open detail", () =>
            {
                overlay.ClearFilters(immediate: false);
                overlay.ShowBrowse(makeBeatmapInfo(102, 1002, "Added", "Artist", "Extra", 6.5));
            });
            AddUntilStep("browse reloaded", () => overlay.Collections.Count == 1);

            int countBeforeDetail = 0;
            AddStep("open detail and mutate", () =>
            {
                countBeforeDetail = browseRefreshCount;
                overlay.OpenCollection(10);
            });
            AddUntilStep("detail loaded", () => overlay.ActiveDetailView?.Detail != null);
            AddStep("add current difficulty in detail", () =>
            {
                var btn = overlay.ActiveDetailView!.ChildrenOfType<osu.Game.Graphics.UserInterfaceV2.RoundedButton>()
                                 .First(b => b.Text == OnlineBeatmapCollectionStrings.AddCurrentDifficulty);
                btn.TriggerClick();
            });
            AddUntilStep("difficulty added", () => overlay.ActiveDetailView!.Detail!.Beatmaps.Count == 2);

            AddStep("return from detail via Escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("browse refreshed on return after mutation", () => overlay.ActiveDetailView == null && browseRefreshCount > countBeforeDetail);
        }

        private static APIBeatmapCollection makeSummary(long id, long ownerId, string ownerName, string name, string description, bool isPublic, int count, long coverSetId)
            => new APIBeatmapCollection
            {
                Id = id,
                OwnerId = ownerId,
                OwnerName = ownerName,
                Name = name,
                Description = description,
                IsPublic = isPublic,
                BeatmapCount = count,
                CoverBeatmapSetId = coverSetId,
            };

        private static APIBeatmapCollectionBeatmap makeBeatmap(long id, long setId, string title, string artist, string diff, double stars, string ruleset)
            => new APIBeatmapCollectionBeatmap
            {
                Id = id,
                BeatmapSetId = setId,
                Title = title,
                Artist = artist,
                Difficulty = diff,
                Stars = stars,
                Ruleset = ruleset,
            };

        private static BeatmapInfo makeBeatmapInfo(int id, int setId, string title, string artist, string diff, double stars) => new BeatmapInfo
        {
            OnlineID = id,
            DifficultyName = diff,
            StarRating = stars,
            BeatmapSet = new BeatmapSetInfo { OnlineID = setId },
            Metadata = new BeatmapMetadata { Title = title, Artist = artist },
        };
    }
}
