// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Audio.Track;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Textures;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Resources.Localisation.Web;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Legacy;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Scoring;
using osu.Game.Screens.Select;
using osu.Game.Skinning;

namespace osu.Game.Tests.Visual.SongSelect
{
    public partial class TestSceneBeatmapTitleWedge : SongSelectComponentsTestScene
    {
        private RulesetStore rulesets = null!;

        private BeatmapTitleWedge titleWedge = null!;
        private BeatmapTitleWedge.DifficultyDisplay difficultyDisplay => titleWedge.ChildrenOfType<BeatmapTitleWedge.DifficultyDisplay>().Single();

        [Cached(typeof(IBindable<Screens.Select.SongSelect.BeatmapSetLookupResult?>))]
        private Bindable<Screens.Select.SongSelect.BeatmapSetLookupResult?> onlineLookupResult = new Bindable<Screens.Select.SongSelect.BeatmapSetLookupResult?>();

        [BackgroundDependencyLoader]
        private void load(RulesetStore rulesets)
        {
            this.rulesets = rulesets;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            AddRange(new Drawable[]
            {
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Shear = OsuGame.SHEAR,
                    Children = new Drawable[]
                    {
                        titleWedge = new BeatmapTitleWedge
                        {
                            State = { Value = Visibility.Visible },
                        },
                    },
                }
            });

            AddSliderStep("change star difficulty", 0, 11.9, 4.18, v =>
            {
                difficultyDisplay.ChildrenOfType<StarRatingDisplay>().Single().Current.Value = new StarDifficulty(v, 0);
            });
        }

        [Test]
        public void TestRulesetChange()
        {
            selectBeatmap(Beatmap.Value.Beatmap);

            AddWaitStep("wait for select", 3);

            foreach (var rulesetInfo in rulesets.AvailableRulesets)
            {
                var testBeatmap = createTestBeatmapFromRuleset(rulesetInfo);

                setRuleset(rulesetInfo);
                selectBeatmap(testBeatmap);
            }
        }

        [Test]
        public void TestNullBeatmap()
        {
            selectBeatmap(null);
            AddAssert("check default title", () => titleWedge.DisplayedTitle == Beatmap.Default.BeatmapInfo.Metadata.Title);
            AddAssert("check default artist", () => titleWedge.DisplayedArtist == Beatmap.Default.BeatmapInfo.Metadata.Artist);
            AddAssert("statistics not visible",
                () => difficultyDisplay.ChildrenOfType<BeatmapTitleWedge.DifficultyStatisticsDisplay>()
                                       .All(d => d.Alpha == 0 || d.ChildrenOfType<BeatmapTitleWedge.StatisticDifficulty>().All(s => s.Alpha == 0)));
        }

        [Test]
        public void TestBPMUpdates()
        {
            const double bpm = 120;
            IBeatmap beatmap = createTestBeatmapFromRuleset(new OsuRuleset().RulesetInfo);
            beatmap.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 60 * 1000 / bpm });

            OsuModDoubleTime doubleTime = null!;

            selectBeatmap(beatmap);
            checkDisplayedBPM($"{bpm}");

            AddStep("select DT", () => SelectedMods.Value = new[] { doubleTime = new OsuModDoubleTime() });
            checkDisplayedBPM($"{bpm * 1.5f}");

            AddStep("change DT rate", () => doubleTime.SpeedChange.Value = 2);
            checkDisplayedBPM($"{bpm * 2}");

            AddStep("select HT", () => SelectedMods.Value = new[] { new OsuModHalfTime() });
            checkDisplayedBPM($"{bpm * 0.75f}");
        }

        [Test]
        public void TestWedgeVisibility()
        {
            AddStep("hide", () => { titleWedge.Hide(); });
            AddWaitStep("wait for hide", 3);
            AddAssert("check visibility", () => titleWedge.Alpha == 0);
            AddStep("show", () => { titleWedge.Show(); });
            AddWaitStep("wait for show", 1);
            AddAssert("check visibility", () => titleWedge.Alpha > 0);
        }

        [Test]
        public void TestOnlineAvailability()
        {
            AddStep("online beatmapset", () => (Beatmap.Value, onlineLookupResult.Value) = createTestBeatmap());

            AddUntilStep("play count is 10000", () => this.ChildrenOfType<BeatmapTitleWedge.Statistic>().ElementAt(0).Text.ToString(), () => Is.EqualTo("10,000"));
            AddUntilStep("favourites count is 2345", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().Text.ToString(), () => Is.EqualTo("2,345"));
            AddStep("online beatmapset with local diff", () =>
            {
                var (working, lookupResult) = createTestBeatmap();

                working.BeatmapInfo.ResetOnlineInfo();

                Beatmap.Value = working;
                onlineLookupResult.Value = lookupResult;
            });
            AddUntilStep("play count is -", () => this.ChildrenOfType<BeatmapTitleWedge.Statistic>().ElementAt(0).Text.ToString(), () => Is.EqualTo("-"));
            AddUntilStep("favourites count is 2345", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().Text.ToString(), () => Is.EqualTo("2,345"));
            AddStep("local beatmapset", () =>
            {
                var (working, _) = createTestBeatmap();

                Beatmap.Value = working;
                onlineLookupResult.Value = Screens.Select.SongSelect.BeatmapSetLookupResult.Completed(null);
            });
            AddUntilStep("play count is -", () => this.ChildrenOfType<BeatmapTitleWedge.Statistic>().ElementAt(0).Text.ToString(), () => Is.EqualTo("-"));
            AddUntilStep("favourites count is -", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().Text.ToString(), () => Is.EqualTo("-"));
        }

        [Test]
        public void TestFavouriting()
        {
            var resetEvent = new ManualResetEventSlim(false);

            AddStep("set up request handler", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = request =>
                {
                    switch (request)
                    {
                        case PostBeatmapFavouriteRequest favourite:
                            Task.Run(() =>
                            {
                                resetEvent.Wait(10000);
                                favourite.TriggerSuccess();
                            });
                            return true;

                        default:
                            return false;
                    }
                };
            });

            AddStep("online beatmapset", () => (Beatmap.Value, onlineLookupResult.Value) = createTestBeatmap());

            AddUntilStep("play count is 10000", () => this.ChildrenOfType<BeatmapTitleWedge.Statistic>().ElementAt(0).Text.ToString(), () => Is.EqualTo("10,000"));
            AddUntilStep("favourites count is 2345", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().Text.ToString(), () => Is.EqualTo("2,345"));

            AddStep("click favourite button", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().TriggerClick());
            AddStep("allow request to complete", resetEvent.Set);
            AddUntilStep("favourites count is 2346", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().Text.ToString(), () => Is.EqualTo("2,346"));

            AddStep("reset event", resetEvent.Reset);
            AddStep("click favourite button", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().TriggerClick());
            AddStep("allow request to complete", resetEvent.Set);
            AddUntilStep("favourites count is 2345", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().Text.ToString(), () => Is.EqualTo("2,345"));

            AddStep("reset event", resetEvent.Reset);
            AddStep("click favourite button", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().TriggerClick());
            AddStep("change to another beatmap", () =>
            {
                var (working, online) = createTestBeatmap();
                online.Result!.FavouriteCount = 9999;
                online.Result!.HasFavourited = true;
                working.BeatmapSetInfo.OnlineID = online.Result!.OnlineID = 99999;

                Beatmap.Value = working;
                onlineLookupResult.Value = online;
            });
            AddStep("allow request to complete", resetEvent.Set);
            AddUntilStep("favourites count is 9999", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().Text.ToString(), () => Is.EqualTo("9,999"));

            AddStep("set up request handler to fail", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = request =>
                {
                    switch (request)
                    {
                        case PostBeatmapFavouriteRequest favourite:
                            Task.Run(() =>
                            {
                                resetEvent.Wait(10000);
                                favourite.TriggerFailure(new APIException("You have too many favourited beatmaps! Please unfavourite some before trying again.", null));
                            });
                            return true;

                        default:
                            return false;
                    }
                };
            });
            AddStep("reset event", resetEvent.Reset);
            AddStep("click favourite button", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single().TriggerClick());
            AddUntilStep("spinner visible", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single()
                                                      .ChildrenOfType<LoadingSpinner>().Single().State.Value, () => Is.EqualTo(Visibility.Visible));
            AddStep("allow request to complete", resetEvent.Set);
            AddUntilStep("spinner hidden", () => this.ChildrenOfType<BeatmapTitleWedge.FavouriteButton>().Single()
                                                     .ChildrenOfType<LoadingSpinner>().Single().State.Value, () => Is.EqualTo(Visibility.Hidden));
        }

        [TestCase(120, 125, null, "120-125 (mostly 120)")]
        [TestCase(120, 120.6, null, "120-121 (mostly 120)")]
        [TestCase(120, 120.4, null, "120")]
        [TestCase(120, 120.6, "DT", "180-181 (mostly 180)")]
        [TestCase(120, 120.4, "DT", "180-181 (mostly 180)")]
        public void TestVaryingBPM(double commonBpm, double otherBpm, string? mod, string expectedDisplay)
        {
            IBeatmap beatmap = createTestBeatmapFromRuleset(new OsuRuleset().RulesetInfo);
            beatmap.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 60 * 1000 / commonBpm });
            beatmap.ControlPointInfo.Add(100, new TimingControlPoint { BeatLength = 60 * 1000 / otherBpm });
            beatmap.ControlPointInfo.Add(200, new TimingControlPoint { BeatLength = 60 * 1000 / commonBpm });

            if (mod != null)
                AddStep($"select {mod}", () => SelectedMods.Value = new[] { Ruleset.Value.CreateInstance().CreateModFromAcronym(mod) });

            selectBeatmap(beatmap);
            checkDisplayedBPM(expectedDisplay);
        }

        [Test]
        [Explicit]
        public void TestPerformanceWithLongBeatmap()
        {
            AddStep("select heavy beatmap", () => Beatmap.Value = new HeavyWorkingBeatmap(Audio));

            foreach (var rulesetInfo in rulesets.AvailableRulesets)
                setRuleset(rulesetInfo);
        }

        private void setRuleset(RulesetInfo rulesetInfo)
        {
            AddStep("set ruleset", () => Ruleset.Value = rulesetInfo);
        }

        [Test]
        public void TestMaximumScoreOnStableScoreServers()
        {
            var attributes = new StableScoreAttributes { AccuracyScore = 61_350, ComboScore = 2_345_678, BonusScore = 4_000, MaxCombo = 650 };
            long? best = 2_000_000;
            string? bestLeaderboard = null;

            AddStep("rank by stable score", () => ((DummyAPIAccess)API).Endpoints.RanksByStableScore = true);
            AddStep("set up requests", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = request =>
                {
                    switch (request)
                    {
                        case GetStableScoreAttributesRequest attributesRequest:
                            attributesRequest.TriggerSuccess(attributes);
                            return true;

                        case GetUserBestStableScoreRequest bestRequest:
                            bestLeaderboard = bestRequest.LeaderboardRuleset.ShortName;
                            bestRequest.TriggerSuccess(new APIScoresCollection
                            {
                                UserScore = best == null ? null : new APIScoreWithPosition { Position = 3, Score = new SoloScoreInfo { LegacyTotalScore = best } },
                            });
                            return true;

                        default:
                            return false;
                    }
                };
            });

            AddStep("select ranked beatmap", () =>
            {
                var (working, lookupResult) = createTestBeatmap();
                working.BeatmapInfo.Status = BeatmapOnlineStatus.Ranked;
                (Beatmap.Value, onlineLookupResult.Value) = (working, lookupResult);
            });
            checkMaximumScore("Best 2,000,000 / Max 2,411,028 (No Mods) (−411,028)");

            AddStep("select Hidden", () => SelectedMods.Value = new[] { new OsuModHidden() });
            checkMaximumScore("Best 2,000,000 / Max 2,504,855 (+HD) (−504,855)");

            AddStep("select Relax", () => SelectedMods.Value = new[] { new OsuModRelax() });
            AddUntilStep("best looked up on the Relax leaderboard", () => bestLeaderboard, () => Is.EqualTo("osurx"));

            AddStep("no best", () => best = null);
            AddStep("select nothing", () => SelectedMods.Value = Array.Empty<Mod>());
            checkMaximumScore("Max 2,411,028 (No Mods)");

            AddStep("best above the maximum", () => best = 2_500_000);
            AddStep("refresh", () => titleWedge.Refresh());
            checkMaximumScore("Best 2,500,000 / Max 2,411,028 (No Mods)");

            // The server knows no notes for an osu! beatmap converted to osu!mania: they come from converting it, after the attributes.
            AddStep("no best", () => best = null);
            AddStep("select osu!mania", () => Ruleset.Value = new ManiaRuleset().RulesetInfo);
            AddUntilStep("converted maximum shown", () => maximumScore.Alpha == 1 && maximumScore.Text?.ToString() is string text
                                                         && text.StartsWith("Max ", StringComparison.Ordinal) && text.EndsWith(" (No Mods)", StringComparison.Ordinal));
            AddStep("select osu!", () => Ruleset.Value = new OsuRuleset().RulesetInfo);

            AddStep("select qualified beatmap", () =>
            {
                var (working, lookupResult) = createTestBeatmap();
                working.BeatmapInfo.Status = BeatmapOnlineStatus.Qualified;
                (Beatmap.Value, onlineLookupResult.Value) = (working, lookupResult);
            });
            AddUntilStep("maximum score hidden", () => maximumScore.Alpha, () => Is.Zero);

            AddStep("reset server kind", () => ((DummyAPIAccess)API).Endpoints.RanksByStableScore = false);
        }

        /// <summary>
        /// The server's attributes have osu!stable's spinner bonus, which is more than lazer's spinners can give.
        /// </summary>
        [Test]
        public void TestMaximumScoreHasLazersSpinnerBonus()
        {
            var attributes = new StableScoreAttributes { AccuracyScore = 61_350, ComboScore = 2_345_678, BonusScore = 33_900, MaxCombo = 650 };
            var difficultyAdjust = new OsuModDifficultyAdjust();

            AddStep("rank by stable score", () => ((DummyAPIAccess)API).Endpoints.RanksByStableScore = true);
            AddStep("set up requests", () => ((DummyAPIAccess)API).HandleRequest = request =>
            {
                switch (request)
                {
                    case GetStableScoreAttributesRequest attributesRequest:
                        attributesRequest.TriggerSuccess(attributes);
                        return true;

                    case GetUserBestStableScoreRequest bestRequest:
                        bestRequest.TriggerSuccess(new APIScoresCollection());
                        return true;

                    default:
                        return false;
                }
            });

            AddStep("select ranked beatmap with a spinner of 5 s at OD 5", () =>
            {
                Ruleset.Value = new OsuRuleset().RulesetInfo;
                SelectedMods.Value = Array.Empty<Mod>();

                var beatmap = createTestBeatmapFromRuleset(Ruleset.Value);
                beatmap.BeatmapInfo.Difficulty.OverallDifficulty = 5;
                beatmap.BeatmapInfo.OnlineID = 1234;
                beatmap.BeatmapInfo.Status = BeatmapOnlineStatus.Ranked;
                ((Beatmap<HitObject>)beatmap).HitObjects = new List<HitObject> { new Spinner { StartTime = 1000, Duration = 5000 } };
                Beatmap.Value = CreateWorkingBeatmap(beatmap);
            });
            // 14 spins of 100 and 17 of 1100 (the server's stable_score tests have the same spinner).
            checkMaximumScore("Max 2,427,128 (No Mods)");

            // Up to 430 rpm: 20 spins of 100 and 15 of 1100. Changing a setting works it out again.
            AddStep("select Difficulty Adjust", () => SelectedMods.Value = new[] { difficultyAdjust });
            checkMaximumScore("Max 2,427,128 (+DA)");
            AddStep("adjust to OD 10", () => difficultyAdjust.OverallDifficulty.Value = 10);
            AddUntilStep("maximum has its spinner bonus", () => maximumScore.Text?.ToString(), () => Is.EqualTo(expectedMaximum(difficultyAdjust, 18_500)));

            AddStep("reset server kind", () => ((DummyAPIAccess)API).Endpoints.RanksByStableScore = false);

            string expectedMaximum(Mod mod, long bonus)
            {
                double multiplier = StableScoreCalculator.ScoreMultiplier(new OsuRuleset(), Beatmap.Value.BeatmapInfo.Difficulty, new[] { mod });
                return FormattableString.Invariant($"Max {61_350 + Math.Round(2_345_678 * multiplier, MidpointRounding.AwayFromZero) + bonus:N0} (+{mod.Acronym})");
            }
        }

        [Test]
        public void TestMaximumScoreSkipsIncompatibleRuleset()
        {
            var attributes = new StableScoreAttributes { AccuracyScore = 61_350, ComboScore = 2_345_678, BonusScore = 4_000, MaxCombo = 650 };
            int attributesRequests = 0;
            int bestRequests = 0;

            AddStep("select default beatmap and osu!catch", () =>
            {
                Beatmap.Value = Beatmap.Default;
                Ruleset.Value = new CatchRuleset().RulesetInfo;
            });

            AddStep("rank by stable score", () => ((DummyAPIAccess)API).Endpoints.RanksByStableScore = true);
            AddStep("set up requests", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = request =>
                {
                    switch (request)
                    {
                        case GetStableScoreAttributesRequest attributesRequest:
                            attributesRequests++;
                            attributesRequest.TriggerSuccess(attributes);
                            return true;

                        case GetUserBestStableScoreRequest bestRequest:
                            bestRequests++;
                            bestRequest.TriggerSuccess(new APIScoresCollection());
                            return true;

                        default:
                            return false;
                    }
                };
            });

            AddStep("select ranked catch beatmap", () =>
            {
                var (working, lookupResult) = createTestBeatmap();
                working.BeatmapInfo.Status = BeatmapOnlineStatus.Ranked;
                (Beatmap.Value, onlineLookupResult.Value) = (working, lookupResult);
            });
            checkMaximumScore("Max 2,411,028 (No Mods)");
            AddAssert("one attributes request sent", () => attributesRequests, () => Is.EqualTo(1));
            AddAssert("one best request sent", () => bestRequests, () => Is.EqualTo(1));

            // Switching rulesets while a non-osu! beatmap is still selected must not ask the server for incompatible attributes.
            AddStep("switch to osu! without changing beatmap", () => Ruleset.Value = new OsuRuleset().RulesetInfo);
            AddUntilStep("maximum score hidden", () => maximumScore.Alpha, () => Is.Zero);
            AddAssert("no extra attributes request sent", () => attributesRequests, () => Is.EqualTo(1));
            AddAssert("no extra best request sent", () => bestRequests, () => Is.EqualTo(1));

            AddStep("reset server kind", () => ((DummyAPIAccess)API).Endpoints.RanksByStableScore = false);
        }

        private BeatmapTitleWedge.StatisticMaximumScore maximumScore => titleWedge.ChildrenOfType<BeatmapTitleWedge.StatisticMaximumScore>().Single();

        private void checkMaximumScore(string expected)
        {
            AddUntilStep($"maximum score is \"{expected}\"", () => maximumScore.Alpha == 1 ? maximumScore.Text?.ToString() : null, () => Is.EqualTo(expected));
        }

        private void selectBeatmap(IBeatmap? b)
        {
            AddStep($"select {b?.Metadata.Title ?? "null"} beatmap", () =>
            {
                Beatmap.Value = b == null ? Beatmap.Default : CreateWorkingBeatmap(b);
            });
        }

        private void checkDisplayedBPM(string target)
        {
            AddUntilStep($"displayed bpm is {target}", () =>
            {
                var label = titleWedge.ChildrenOfType<BeatmapTitleWedge.Statistic>().Single(l => l.TooltipText == BeatmapsetsStrings.ShowStatsBpm);
                return label.Text.ToString() == target;
            });
        }

        private (WorkingBeatmap, Screens.Select.SongSelect.BeatmapSetLookupResult) createTestBeatmap()
        {
            var working = CreateWorkingBeatmap(Ruleset.Value);
            var onlineSet = new APIBeatmapSet
            {
                OnlineID = working.BeatmapSetInfo.OnlineID,
                FavouriteCount = 2345,
                Beatmaps = new[]
                {
                    new APIBeatmap
                    {
                        OnlineID = working.BeatmapInfo.OnlineID,
                        PlayCount = 10000,
                        PassCount = 4567,
                        UserPlayCount = 123,
                    },
                }
            };

            working.BeatmapSetInfo.DateSubmitted = DateTimeOffset.Now;
            working.BeatmapSetInfo.DateRanked = DateTimeOffset.Now;
            return (working, Screens.Select.SongSelect.BeatmapSetLookupResult.Completed(onlineSet));
        }

        private static IBeatmap createTestBeatmapFromRuleset(RulesetInfo ruleset)
        {
            List<HitObject> objects = new List<HitObject>();
            for (double i = 0; i < 50000; i += 1000)
                objects.Add(new TestHitObject { StartTime = i });

            return new Beatmap
            {
                BeatmapInfo = new BeatmapInfo
                {
                    Metadata = new BeatmapMetadata
                    {
                        Author = { Username = $"{ruleset.ShortName}Author" },
                        Artist = $"{ruleset.ShortName}Artist",
                        Source = $"{ruleset.ShortName}Source",
                        Title = $"{ruleset.ShortName}Title"
                    },
                    Ruleset = ruleset,
                    StarRating = 6,
                    DifficultyName = $"{ruleset.ShortName}Version",
                    Difficulty = new BeatmapDifficulty()
                },
                HitObjects = objects
            };
        }

        private class TestHitObject : ConvertHitObject;

        private class HeavyWorkingBeatmap : WorkingBeatmap
        {
            private static readonly BeatmapInfo beatmap_info = new BeatmapInfo
            {
                Metadata = new BeatmapMetadata
                {
                    Author = { Username = "osuAuthor" },
                    Artist = "osuArtist",
                    Source = "osuSource",
                    Title = "osuTitle"
                },
                Ruleset = new OsuRuleset().RulesetInfo,
                StarRating = 6,
                DifficultyName = "osuVersion",
                Difficulty = new BeatmapDifficulty()
            };

            public HeavyWorkingBeatmap(AudioManager audioManager)
                : base(beatmap_info, audioManager)
            {
            }

            protected override IBeatmap GetBeatmap()
            {
                List<HitObject> objects = new List<HitObject>();

                for (int i = 0; i < 200_000; i++)
                    objects.Add(new TestHitObject { StartTime = i * 1000 });

                return new Beatmap
                {
                    BeatmapInfo = beatmap_info,
                    HitObjects = objects
                };
            }

            public override Texture? GetBackground() => null;
            public override Stream? GetStream(string storagePath) => null;
            protected override Track? GetBeatmapTrack() => null;
            protected internal override ISkin? GetSkin() => null;
        }
    }
}
