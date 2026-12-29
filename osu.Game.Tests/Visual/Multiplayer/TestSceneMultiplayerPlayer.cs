// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Bindings;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Input.Bindings;
using osu.Game.Online.Multiplayer;
using osu.Game.Online.Rooms;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Screens.OnlinePlay.Multiplayer;
using osu.Game.Screens.Play;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Multiplayer
{
    public partial class TestSceneMultiplayerPlayer : MultiplayerTestScene
    {
        private MultiplayerPlayer player = null!;

        [Cached(typeof(ILocalUserPlayInfo))]
        private readonly PlayInfo playInfo = new PlayInfo();

        /// <summary>
        /// The key bindings are changed here: never in a real library, nor in a folder which is emptied between tests.
        /// </summary>
        private RealmAccess bindingsRealm = null!;

        private TemporaryNativeStorage bindingsStorage = null!;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = base.CreateChildDependencies(parent);

            // Before the test's own global bindings load.
            bindingsStorage = new TemporaryNativeStorage($"{nameof(TestSceneMultiplayerPlayer)}-{Guid.NewGuid()}");
            Dependencies.Cache(bindingsRealm = new RealmAccess(bindingsStorage, OsuGameBase.CLIENT_DATABASE_FILENAME, parent.Get<GameHost>().UpdateThread));

            return dependencies;
        }

        private TextBox chat => player.ChildrenOfType<GameplayChatDisplay>().Single().ChildrenOfType<TextBox>().Single();
        private OsuInputManager input => player.ChildrenOfType<OsuInputManager>().First();

        private void bindKeys(Key chatKey, Key gameplayKey, bool mania = false)
        {
            AddStep("bind chat and left button", () => bindingsRealm.Write(r =>
            {
                r.RemoveAll<RealmKeyBinding>();
                r.Add(new RealmKeyBinding(GlobalAction.ToggleChatFocus, KeyCombination.FromKey(chatKey)));
                if (mania)
                    r.Add(new RealmKeyBinding(ManiaAction.Key1, KeyCombination.FromKey(gameplayKey), "mania", 4));
                else
                    r.Add(new RealmKeyBinding(OsuAction.LeftButton, KeyCombination.FromKey(gameplayKey), "osu", 0));
            }));
            AddUntilStep("bindings in use", () =>
            {
                var bindings = ((IActiveKeyBindings)this.ChildrenOfType<GlobalActionContainer>().Single()).ActiveBindings.ToArray();
                return bindings.Length == 1 && bindings[0].KeyCombination.Equals(KeyCombination.FromKey(chatKey));
            });
            setup(mania: mania);
            AddUntilStep("playing with chat loaded", () => player.LocalUserPlaying.Value && player.ChildrenOfType<GameplayChatDisplay>().Any());
        }

        [TestCase(Key.Enter)]
        [TestCase(Key.F4)]
        public void TestGameplayKeyTakesPriority(Key key)
        {
            bindKeys(key, key, mania: true);
            ManiaInputManager mania() => player.ChildrenOfType<ManiaInputManager>().First();
            AddStep("hold shared key", () => InputManager.PressKey(key));
            AddUntilStep("gameplay receives key", () => mania().KeyBindingContainer.PressedActions.Contains(ManiaAction.Key1));
            AddWaitStep("wait for chat to open", 3);
            AddAssert("chat stays closed", () => !chat.HasFocus);
            AddStep("release shared key", () => InputManager.ReleaseKey(key));
            AddUntilStep("gameplay receives release", () => !mania().KeyBindingContainer.PressedActions.Any());
        }

        [Test]
        public void TestReboundChatKeyWhileHoldingGameplayKey()
        {
            bindKeys(Key.F4, Key.Z);
            AddStep("hold left button", () => InputManager.PressKey(Key.Z));
            AddUntilStep("left pressed", () => input.PressedActions.Contains(OsuAction.LeftButton));
            AddStep("open chat", () => InputManager.Key(Key.F4));
            AddUntilStep("chat focused", () => chat.HasFocus);
            AddStep("release left button", () => InputManager.ReleaseKey(Key.Z));
            AddUntilStep("key released while chatting", () => !input.PressedActions.Any());
            AddStep("close chat and press left button", () =>
            {
                InputManager.Key(Key.F4);
                InputManager.PressKey(Key.Z);
            });
            AddUntilStep("chat closed", () => !chat.HasFocus);
            AddUntilStep("left pressed again", () => input.PressedActions.Contains(OsuAction.LeftButton));
            AddStep("release left button", () => InputManager.ReleaseKey(Key.Z));
        }

        public override void SetUpSteps()
        {
            base.SetUpSteps();
            AddStep("join room", () => JoinRoom(CreateDefaultRoom()));
            WaitForJoined();
        }

        [Test]
        public void TestGameplay()
        {
            setup();

            AddUntilStep("wait for gameplay start", () => player.LocalUserPlaying.Value);
        }

        [Test]
        public void TestFail()
        {
            setup(() => new[] { new OsuModAutopilot() });

            AddUntilStep("wait for gameplay start", () => player.LocalUserPlaying.Value);
            AddStep("set health zero", () => player.ChildrenOfType<HealthProcessor>().Single().Health.Value = 0);
            AddUntilStep("wait for fail", () => player.ChildrenOfType<HealthProcessor>().Single().HasFailed);
            AddAssert("fail animation not shown", () => !player.GameplayState.HasFailed);

            // ensure that even after reaching a failed state, score processor keeps accounting for new hit results.
            // the testing method used here (autopilot + hold key) is sort-of dodgy, but works enough.
            AddAssert("score is zero", () => player.GameplayState.ScoreProcessor.TotalScore.Value == 0);
            AddStep("hold key", () => player.ChildrenOfType<OsuInputManager.RulesetKeyBindingContainer>().First().TriggerPressed(OsuAction.LeftButton));
            AddUntilStep("score changed", () => player.GameplayState.ScoreProcessor.TotalScore.Value > 0);
        }

        private void setup(Func<IReadOnlyList<Mod>>? mods = null, bool mania = false)
        {
            AddStep("set beatmap", () =>
            {
                Ruleset.Value = mania ? new ManiaRuleset().RulesetInfo : new OsuRuleset().RulesetInfo;
                Beatmap.Value = CreateWorkingBeatmap(Ruleset.Value);
                SelectedMods.Value = mods?.Invoke() ?? Array.Empty<Mod>();
            });

            AddStep("Start track playing", () =>
            {
                Beatmap.Value.Track.Start();
            });

            AddStep("initialise gameplay", () =>
            {
                Stack.Push(player = new MultiplayerPlayer(MultiplayerClient.ServerAPIRoom!, new PlaylistItem(Beatmap.Value.BeatmapInfo)
                {
                    RulesetID = Beatmap.Value.BeatmapInfo.Ruleset.OnlineID,
                }, MultiplayerClient.ServerRoom!.Users.ToArray()));

                playInfo.PlayingState.UnbindBindings();
                playInfo.PlayingState.BindTo(player.PlayingState);
            });

            AddUntilStep("wait for player to be current", () => player.IsCurrentScreen() && player.IsLoaded);

            AddAssert("gameplay clock is paused", () => player.ChildrenOfType<GameplayClockContainer>().Single().IsPaused.Value);
            AddAssert("gameplay clock is not running", () => !player.ChildrenOfType<GameplayClockContainer>().Single().IsRunning);

            AddStep("start gameplay", () => ((IMultiplayerClient)MultiplayerClient).GameplayStarted());

            AddUntilStep("gameplay clock is not paused", () => !player.ChildrenOfType<GameplayClockContainer>().Single().IsPaused.Value);
            AddAssert("gameplay clock is running", () => player.ChildrenOfType<GameplayClockContainer>().Single().IsRunning);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            bindingsRealm.Dispose();
            bindingsStorage.Dispose();
        }

        private class PlayInfo : ILocalUserPlayInfo
        {
            public IBindable<LocalUserPlayingState> PlayingState { get; } = new Bindable<LocalUserPlayingState>();
        }
    }
}
