// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Screens.Select;

namespace osu.Game.Tests.Visual.SongSelect
{
    /// <summary>
    /// scosu: song select's footer button and context menu actions for online beatmap collections (scosu-only, distinct from local collections).
    /// </summary>
    public partial class TestSceneSongSelectOnlineCollections : SongSelectTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private OnlineBeatmapCollectionsOverlay overlay = null!;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.Cache(overlay = new OnlineBeatmapCollectionsOverlay());
            return dependencies;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Add(overlay);
        }

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("log in", () => dummyAPI.Login("player", "password"));
            AddStep("answer collection requests", () => dummyAPI.HandleRequest = request =>
            {
                switch (request)
                {
                    case GetBeatmapCollectionListRequest list:
                        list.TriggerSuccess(new APIBeatmapCollectionList());
                        return true;
                }

                return false;
            });
            AddStep("hide overlay", () => overlay.Hide());
        }

        [TearDownSteps]
        public void ResetServerKind()
        {
            AddStep("reset server kind", () => dummyAPI.Endpoints.RanksByStableScore = false);
        }

        [Test]
        public void TestOnScosuServer()
        {
            AddStep("scosu server", () => dummyAPI.Endpoints.RanksByStableScore = true);
            LoadSongSelect();
            ImportBeatmapForRuleset(0);
            AddUntilStep("beatmap selected", () => !Beatmap.IsDefault);

            AddUntilStep("online collections footer button shown", () => this.ChildrenOfType<FooterButtonOnlineCollections>().Count(), () => Is.EqualTo(1));

            AddAssert("online collections in context actions", () => SongSelect.GetForwardActions(Beatmap.Value.BeatmapInfo)
                                                                               .Any(i => i.Text.Value == OnlineBeatmapCollectionStrings.MenuViewForDifficulty));
            AddAssert("add to online collection in context actions", () => SongSelect.GetForwardActions(Beatmap.Value.BeatmapInfo)
                                                                                     .Any(i => i.Text.Value == OnlineBeatmapCollectionStrings.MenuAddToCollection));
            AddAssert("local collections menu still distinct", () => SongSelect.GetForwardActions(Beatmap.Value.BeatmapInfo)
                                                                               .Any(i => i.Text.Value == CommonStrings.Collections));

            AddStep("click footer button", () => this.ChildrenOfType<FooterButtonOnlineCollections>().Single().TriggerClick());
            AddUntilStep("overlay shown", () => overlay.State.Value, () => Is.EqualTo(Visibility.Visible));
            AddAssert("for the selected difficulty", () => overlay.CurrentDifficulty?.Id, () => Is.EqualTo(Beatmap.Value.BeatmapInfo.OnlineID));
            AddUntilStep("empty list", () => overlay.Status, () => Is.EqualTo(OnlineBeatmapCollectionsOverlay.ListStatus.Empty));

            AddStep("trigger quick add from context menu", () => SongSelect.GetForwardActions(Beatmap.Value.BeatmapInfo)
                                                                           .First(i => i.Text.Value == OnlineBeatmapCollectionStrings.MenuAddToCollection)
                                                                           .Action.Value?.Invoke());
            AddUntilStep("quick add view open", () => overlay.ActiveSubView is OnlineCollectionQuickAddView);

            AddStep("log out", () => dummyAPI.Logout());
            AddAssert("add to online collection hidden when logged out", () => SongSelect.GetForwardActions(Beatmap.Value.BeatmapInfo)
                                                                                         .All(i => i.Text.Value != OnlineBeatmapCollectionStrings.MenuAddToCollection));
            AddAssert("view online collections still present when logged out", () => SongSelect.GetForwardActions(Beatmap.Value.BeatmapInfo)
                                                                                               .Any(i => i.Text.Value == OnlineBeatmapCollectionStrings.MenuViewForDifficulty));
        }

        [Test]
        public void TestHiddenOnOfficialServer()
        {
            AddStep("official server", () => dummyAPI.Endpoints.RanksByStableScore = false);
            LoadSongSelect();
            ImportBeatmapForRuleset(0);
            AddUntilStep("beatmap selected", () => !Beatmap.IsDefault);

            AddAssert("no online collections footer button", () => this.ChildrenOfType<FooterButtonOnlineCollections>(), () => Is.Empty);
            AddAssert("no online collections context actions", () => SongSelect.GetForwardActions(Beatmap.Value.BeatmapInfo)
                                                                               .All(i => i.Text.Value != OnlineBeatmapCollectionStrings.MenuViewForDifficulty
                                                                                         && i.Text.Value != OnlineBeatmapCollectionStrings.MenuAddToCollection));
            AddAssert("local collections still present", () => SongSelect.GetForwardActions(Beatmap.Value.BeatmapInfo)
                                                                         .Any(i => i.Text.Value == CommonStrings.Collections));
        }
    }
}
