// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.SmartPicks;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneSongSelectSmartPicks : SongSelectTestScene
    {
        [Cached]
        private readonly BeatmapSetOverlay beatmapSetOverlay = new BeatmapSetOverlay();

        private int? requestedBeatmapOverlayId;

        [BackgroundDependencyLoader]
        private void load()
        {
            Add(beatmapSetOverlay);
        }

        [Test]
        public void TestGatedOffForNonScosuServer()
        {
            AddStep("disable scosu endpoint", () => ((DummyAPIAccess)API).Endpoints.RanksByStableScore = false);
            ImportBeatmapForRuleset(0);
            LoadSongSelect();

            AddAssert("smart picks footer button not shown", () => !this.ChildrenOfType<FooterButtonSmartPicks>().Any());
        }

        [Test]
        public void TestSelectLocalDifficultyAndFallbackToOverlayForMissingMap()
        {
            int targetLocalBeatmapId = 0;
            const int missing_beatmap_id = 999999;

            AddStep("enable scosu endpoint and login", () =>
            {
                ((DummyAPIAccess)API).Endpoints.RanksByStableScore = true;
                ((DummyAPIAccess)API).Login(@"test", @"test");
                requestedBeatmapOverlayId = null;
            });

            ImportBeatmapForRuleset(set =>
            {
                set.OnlineID = 5000;
                for (int i = 0; i < set.Beatmaps.Count; i++)
                    set.Beatmaps[i].OnlineID = 50000 + i;

                // Pick a non-first difficulty to verify the exact difficulty is selected.
                targetLocalBeatmapId = set.Beatmaps[1].OnlineID;
            }, 3, 0);

            AddStep("configure API handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = req =>
                {
                    switch (req)
                    {
                        case GetSmartPicksRequest smartReq:
                            smartReq.TriggerSuccess(new APISmartPicksResponse
                            {
                                Picks = new List<APISmartPick>
                                {
                                    new APISmartPick
                                    {
                                        BeatmapId = targetLocalBeatmapId,
                                        BeatmapSetId = 5000,
                                        Title = @"Local Pick",
                                        Artist = @"Artist",
                                        Creator = @"Mapper",
                                        Difficulty = @"Hard",
                                        Status = @"ranked",
                                        Stars = 4.50,
                                        LengthSeconds = 120,
                                        BPM = 175,
                                        AR = 9.0,
                                        OD = 8.0,
                                        Reason = @"One miss",
                                        Explanation = @"Local beatmap explanation.",
                                        BestScore = 1_000_000,
                                        TargetScore = 2_000_000,
                                        EstimatedGain = 1_000_000,
                                        Accuracy = 98.0,
                                    },
                                    new APISmartPick
                                    {
                                        BeatmapId = missing_beatmap_id,
                                        BeatmapSetId = 9999,
                                        Title = @"Missing Pick",
                                        Artist = @"Artist",
                                        Creator = @"Mapper",
                                        Difficulty = @"Insane",
                                        Status = @"ranked",
                                        Stars = 5.50,
                                        LengthSeconds = 150,
                                        BPM = 190,
                                        AR = 9.3,
                                        OD = 8.5,
                                        Reason = @"Unplayed",
                                        Explanation = @"Missing beatmap explanation.",
                                        BestScore = 0,
                                        TargetScore = 4_000_000,
                                        EstimatedGain = 4_000_000,
                                        Accuracy = 97.5,
                                    }
                                }
                            });
                            return true;

                        case GetBeatmapSetRequest setReq:
                            requestedBeatmapOverlayId = setReq.ID;
                            return true;
                    }

                    return false;
                };
            });

            LoadSongSelect();

            AddAssert("smart picks footer button shown", () => this.ChildrenOfType<FooterButtonSmartPicks>().Count() == 1);

            AddStep("open smart picks via footer button", () => this.ChildrenOfType<FooterButtonSmartPicks>().Single().TriggerClick());
            AddUntilStep("smart picks overlay visible and loaded", () =>
            {
                var overlay = this.ChildrenOfType<SmartPicksOverlay>().SingleOrDefault();
                return overlay != null && overlay.State.Value == Visibility.Visible && overlay.CurrentPicks.Count == 2;
            });

            AddStep("confirm first pick (local map)", () => this.ChildrenOfType<SmartPicksOverlay>().Single().ConfirmSelected());
            AddUntilStep("overlay closed and exact local difficulty selected", () =>
                this.ChildrenOfType<SmartPicksOverlay>().Single().State.Value == Visibility.Hidden
                && Beatmap.Value.BeatmapInfo.OnlineID == targetLocalBeatmapId);

            AddStep("reopen smart picks", () => this.ChildrenOfType<FooterButtonSmartPicks>().Single().TriggerClick());
            AddUntilStep("overlay visible", () => this.ChildrenOfType<SmartPicksOverlay>().Single().State.Value == Visibility.Visible);

            AddStep("select second pick (missing local map) and confirm", () =>
            {
                var overlay = this.ChildrenOfType<SmartPicksOverlay>().Single();
                overlay.SelectIndex(1);
                overlay.ConfirmSelected();
            });

            AddUntilStep("overlay closed and beatmap set overlay opened for missing map", () =>
                this.ChildrenOfType<SmartPicksOverlay>().Single().State.Value == Visibility.Hidden
                && beatmapSetOverlay.State.Value == Visibility.Visible
                && requestedBeatmapOverlayId == missing_beatmap_id);
        }
    }
}
