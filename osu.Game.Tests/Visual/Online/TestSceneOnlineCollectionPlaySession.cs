// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Extensions;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Taiko;
using osu.Game.Rulesets.Taiko.Mods;
using osu.Game.Scoring;
using osu.Game.Screens;
using osu.Game.Screens.Play;
using osu.Game.Tests.Resources;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// Plays an online collection through <see cref="OnlineCollectionPlaySessionScreen"/> against real imported beatmaps:
    /// advancing, skipping missing maps, auto-continue, stopping, restoring the user's ruleset/mods, and real gameplay screens.
    /// </summary>
    public partial class TestSceneOnlineCollectionPlaySession : ScreenTestScene
    {
        private BeatmapManager beatmaps = null!;
        private RulesetStore rulesets = null!;

        /// <summary>
        /// Online IDs of the imported osu! difficulties, in import order.
        /// </summary>
        private long[] localIds = null!;

        // Assigned in order of star rating at import (see SetUpSteps), so tests can name them up front.
        private const long L0 = 7001;
        private const long L1 = 7002;
        private const long L2 = 7003;

        private BaseScreen baseScreen = null!;
        private TestSession session = null!;

        [BackgroundDependencyLoader]
        private void load(GameHost host, AudioManager audio)
        {
            Dependencies.Cache(rulesets = new RealmRulesetStore(Realm));
            Dependencies.Cache(beatmaps = new BeatmapManager(LocalStorage, Realm, null, audio, Resources, host, Beatmap.Default));
            Dependencies.Cache(Realm);
        }

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("import beatmaps with online ids", () =>
            {
                Realm.Write(r =>
                {
                    r.RemoveAll<BeatmapSetInfo>();
                    r.RemoveAll<BeatmapInfo>();
                });
                beatmaps.Import(TestResources.GetQuickTestBeatmapForImport()).WaitSafely();

                var ids = new List<long>();

                Realm.Write(r =>
                {
                    int next = 7001;

                    foreach (var b in r.All<BeatmapInfo>().AsEnumerable().Where(b => b.Ruleset.OnlineID == 0).OrderBy(b => b.StarRating))
                    {
                        b.OnlineID = next;
                        ids.Add(next++);
                    }
                });

                localIds = ids.ToArray();
            });

            AddAssert("at least three osu! difficulties", () => localIds.Length, () => Is.GreaterThanOrEqualTo(3));

            AddStep("load base screen", () => LoadScreen(baseScreen = new BaseScreen()));
            AddUntilStep("base current", () => baseScreen.IsCurrentScreen());
        }

        private static APIBeatmapCollectionBeatmap map(long id) => new APIBeatmapCollectionBeatmap
        {
            Id = id,
            BeatmapSetId = 241526,
            Artist = "Soleily",
            Title = "Renatus",
            Difficulty = $"diff {id}",
            Stars = 4.2,
            Ruleset = "osu",
        };

        private void startSession(IEnumerable<long> ids, OnlineCollectionPlayOrder order = OnlineCollectionPlayOrder.Sequential, bool realGameplay = false, double delay = 300)
        {
            AddStep("start session", () =>
            {
                session = new TestSession(new OnlineCollectionPlayQueue("Warmups", ids.Select(map), order), realGameplay) { AutoContinueDelay = delay };
                baseScreen.Push(session);
            });
        }

        private FakeGameplay? currentFake => Stack.CurrentScreen as FakeGameplay;

        private void waitForFake(long expectedId)
        {
            AddUntilStep($"playing {expectedId}", () => currentFake?.PlayedOnlineId, () => Is.EqualTo(expectedId));
            AddAssert("global beatmap is that map", () => Beatmap.Value.BeatmapInfo.OnlineID, () => Is.EqualTo(expectedId));
        }

        [Test]
        public void TestPlaysInstalledMapsInOrderSkippingMissing()
        {
            startSession(new[] { L0, 99999, L1, L2 });

            waitForFake(L0);
            AddAssert("one played", () => session.Queue.PlayedCount, () => Is.EqualTo(1));

            AddStep("finish map (results reached)", () => currentFake!.Finish(completed: true));
            AddUntilStep("interstitial with countdown", () => session.IsCurrentScreen() && session.AwaitingNext && session.AutoContinueAt != null);

            // The missing map is skipped automatically.
            waitForFake(L1);
            AddAssert("missing one skipped", () => session.Queue.Skipped.Select(s => s.Id), () => Is.EqualTo(new long[] { 99999 }));

            AddStep("quit mid-map", () => currentFake!.Finish(completed: false));
            AddUntilStep("waiting for user", () => session.IsCurrentScreen() && session.AwaitingNext);
            AddWaitStep("longer than auto-continue", 5);
            AddAssert("no auto-continue after a quit", () => session.IsCurrentScreen() && session.AutoContinueAt == null);

            AddStep("press enter", () => InputManager.Key(Key.Enter));
            waitForFake(L2);

            AddStep("finish last", () => currentFake!.Finish(completed: true));
            AddUntilStep("finished", () => session.IsCurrentScreen() && session.Queue.IsFinished && !session.AwaitingNext);
            AddAssert("three played, one skipped", () => (session.Queue.PlayedCount, session.Queue.Skipped.Count), () => Is.EqualTo((3, 1)));

            AddStep("press enter (done)", () => InputManager.Key(Key.Enter));
            AddUntilStep("back where it started", () => baseScreen.IsCurrentScreen());
        }

        [Test]
        public void TestImmediateAdvanceAndCollectionResults()
        {
            startSession(new[] { L0, L1 }, delay: 0);
            waitForFake(L0);
            AddStep("clear first", () => currentFake!.Finish(true));
            waitForFake(L1);
            AddStep("clear second", () => currentFake!.Finish(true));
            AddUntilStep("collection results", () => session.IsCurrentScreen() && session.Queue.IsFinished);
            AddAssert("both scores included", () => session.Results.Total, () => Is.EqualTo(2000));
            AddUntilStep("results shown", () => session.ShowingResults && session.ResultsView?.IsLoaded == true);
            AddAssert("both maps cleared in the list", () => session.ResultsView!.Entries.Select(e => e.Outcome),
                () => Is.EqualTo(new[] { CollectionMapOutcome.Cleared, CollectionMapOutcome.Cleared }));
            AddAssert("a row per map", () => session.ResultsView!.ChildrenOfType<CollectionResultsView.ResultRow>().Count(), () => Is.EqualTo(2));
            AddStep("done", () => session.Stop());
            AddUntilStep("returned", () => baseScreen.IsCurrentScreen());
        }

        [Test]
        public void TestStoppingEarlyShowsResultsThenRetriesUncleared()
        {
            startSession(new[] { L0, 99999, L1, L2 });
            waitForFake(L0);
            AddStep("clear first", () => currentFake!.Finish(true));
            waitForFake(L1);
            AddStep("fail second", () => currentFake!.Finish(false));
            AddUntilStep("interstitial", () => session.IsCurrentScreen() && session.AwaitingNext);

            AddStep("press escape (stop)", () => InputManager.Key(Key.Escape));
            AddUntilStep("results instead of leaving", () => session.IsCurrentScreen() && session.ShowingResults);
            AddAssert("every map has its outcome", () => session.ResultsView!.Entries.Select(e => e.Outcome), () => Is.EqualTo(new[]
            {
                CollectionMapOutcome.Cleared, CollectionMapOutcome.Skipped, CollectionMapOutcome.NotCleared, CollectionMapOutcome.NotReached,
            }));
            AddAssert("nothing more plays", () =>
            {
                session.PlayNext();
                return session.IsCurrentScreen();
            });

            AddStep("retry uncleared", () => session.Restart(new[] { session.Queue.Items[2] }, OnlineCollectionPlayOrder.Sequential));
            AddUntilStep("new session plays the failed map", () => currentFake?.PlayedOnlineId == L1 && currentFake.Session != session);
            AddStep("clear it", () => currentFake!.Finish(true));
            AddUntilStep("new session's results", () => Stack.CurrentScreen is TestSession s && s != session && s.ShowingResults);
            AddStep("done", () => InputManager.Key(Key.Escape));
            AddUntilStep("back where it started", () => baseScreen.IsCurrentScreen());
        }

        [Test]
        public void TestShufflePlaysEveryInstalledMapOnce()
        {
            var played = new List<long>();

            startSession(new[] { L0, L1, 88888, L2 }, OnlineCollectionPlayOrder.Shuffle);

            for (int i = 0; i < 3; i++)
            {
                AddUntilStep("in gameplay", () => currentFake != null);
                AddStep("record & finish", () =>
                {
                    played.Add(currentFake!.PlayedOnlineId);
                    currentFake.Finish(completed: true);
                });
            }

            AddUntilStep("finished", () => session.IsCurrentScreen() && session.Queue.IsFinished);
            AddAssert("each installed map exactly once", () => played, () => Is.EquivalentTo(new[] { L0, L1, L2 }));
        }

        [Test]
        public void TestStopRestoresRulesetAndMods()
        {
            AddStep("user on taiko with hidden", () =>
            {
                Ruleset.Value = new TaikoRuleset().RulesetInfo;
                SelectedMods.Value = new Mod[] { new TaikoModHidden() };
            });

            startSession(new[] { L0, L1 });
            waitForFake(L0);
            AddAssert("ruleset switched to the map's", () => Ruleset.Value.ShortName, () => Is.EqualTo("osu"));
            AddAssert("mods carried over", () => SelectedMods.Value.Select(m => m.Acronym), () => Is.EqualTo(new[] { "HD" }));

            AddStep("quit map", () => currentFake!.Finish(completed: false));
            AddUntilStep("interstitial", () => session.IsCurrentScreen() && session.AwaitingNext);
            AddStep("press escape (stop)", () => InputManager.Key(Key.Escape));

            AddUntilStep("exited", () => baseScreen.IsCurrentScreen());
            AddAssert("ruleset restored", () => Ruleset.Value.ShortName, () => Is.EqualTo("taiko"));
            AddAssert("mods restored", () => SelectedMods.Value.Single(), () => Is.InstanceOf<TaikoModHidden>());
        }

        [Test]
        public void TestNothingInstalledEndsImmediately()
        {
            startSession(new long[] { 99991, 99992 });

            AddUntilStep("finished without gameplay", () => session.IsCurrentScreen() && session.Queue.IsFinished);
            AddAssert("no gameplay pushed", () => session.GameplayStarts, () => Is.Zero);
            AddAssert("both skipped", () => session.Queue.Skipped.Count, () => Is.EqualTo(2));

            AddStep("press escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("exited", () => baseScreen.IsCurrentScreen());
        }

        [Test]
        public void TestDeletedMidSessionIsSkipped()
        {
            startSession(new[] { L0, L1, L2 });
            waitForFake(L0);

            AddStep("hide second map locally", () => Realm.Write(r => r.All<BeatmapInfo>().Single(b => b.OnlineID == L1).Hidden = true));
            AddStep("finish", () => currentFake!.Finish(completed: true));

            waitForFake(L2);
            AddAssert("hidden one skipped", () => session.Queue.Skipped.Select(s => s.Id), () => Is.EqualTo(new[] { L1 }));
        }

        [Test]
        public void TestRealGameplayAdvances()
        {
            startSession(new[] { L0, L1 }, realGameplay: true);

            AddUntilStep("player loader shown", () => Stack.CurrentScreen is PlayerLoader);
            AddStep("hover loader", () => InputManager.MoveMouseTo(Stack.CurrentScreen is PlayerLoader l ? l.ScreenSpaceDrawQuad.Centre : default));
            AddUntilStep("player loaded first map", () => Stack.CurrentScreen is Player p && p.IsLoaded && p.Beatmap.Value.BeatmapInfo.OnlineID == L0);
            AddAssert("ruleset is osu", () => Ruleset.Value.ShortName, () => Is.EqualTo("osu"));

            AddStep("exit gameplay", () => Stack.CurrentScreen.Exit());
            AddUntilStep("back at interstitial", () => session.IsCurrentScreen() && session.AwaitingNext);

            AddStep("play next", () => session.PlayNext());
            AddUntilStep("player loader shown", () => Stack.CurrentScreen is PlayerLoader);
            AddStep("hover loader", () => InputManager.MoveMouseTo(Stack.CurrentScreen is PlayerLoader l ? l.ScreenSpaceDrawQuad.Centre : default));
            AddUntilStep("player loaded second map", () => Stack.CurrentScreen is Player p && p.IsLoaded && p.Beatmap.Value.BeatmapInfo.OnlineID == L1);

            AddStep("exit gameplay", () => Stack.CurrentScreen.Exit());
            AddUntilStep("session finished", () => session.IsCurrentScreen() && session.Queue.IsFinished);
            AddStep("stop", () => session.Stop());
            AddUntilStep("exited cleanly", () => baseScreen.IsCurrentScreen());
        }

        private partial class BaseScreen : OsuScreen
        {
        }

        private partial class TestSession : OnlineCollectionPlaySessionScreen
        {
            private readonly bool realGameplay;

            public int GameplayStarts { get; private set; }

            public TestSession(OnlineCollectionPlayQueue queue, bool realGameplay)
                : base(queue)
            {
                this.realGameplay = realGameplay;
            }

            protected override Player CreatePlayer() => new TestPlayer(allowPause: false, showResults: false);

            protected override OnlineCollectionPlaySessionScreen CreateSession(OnlineCollectionPlayQueue queue)
                => new TestSession(queue, realGameplay) { AutoContinueDelay = AutoContinueDelay };

            protected override void StartGameplay(BeatmapInfo beatmapInfo)
            {
                GameplayStarts++;

                if (realGameplay)
                {
                    base.StartGameplay(beatmapInfo);
                    return;
                }

                this.Push(new FakeGameplay(this));
            }

            public void Completed()
            {
                Results.Record(Queue.Current!, new ScoreInfo { TotalScore = 1000, Accuracy = 0.95 });
                MarkLastPlayCompleted();
            }
        }

        /// <summary>
        /// Stands in for the player loader + player + results: records what was selected for gameplay.
        /// </summary>
        private partial class FakeGameplay : OsuScreen
        {
            private readonly TestSession session;

            public TestSession Session => session;

            public long PlayedOnlineId { get; private set; }

            public FakeGameplay(TestSession session)
            {
                this.session = session;
            }

            public override void OnEntering(ScreenTransitionEvent e)
            {
                base.OnEntering(e);
                PlayedOnlineId = Beatmap.Value.BeatmapInfo.OnlineID;
            }

            public void Finish(bool completed)
            {
                if (completed)
                    session.Completed();

                this.Exit();
            }
        }
    }
}
