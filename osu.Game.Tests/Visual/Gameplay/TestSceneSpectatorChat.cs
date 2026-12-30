// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Reflection;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Chat;
using osu.Game.Online.Spectator;
using osu.Game.Overlays.Chat;
using osu.Game.Screens;
using osu.Game.Screens.Play;
using osu.Game.Tests.Beatmaps.IO;
using osu.Game.Tests.Visual.Multiplayer;
using osu.Game.Tests.Visual.Spectator;

namespace osu.Game.Tests.Visual.Gameplay
{
    /// <summary>
    /// scosu: the "#spectator" chat, while watching someone.
    /// </summary>
    public partial class TestSceneSpectatorChat : ScreenTestScene
    {
        private readonly APIUser streamingUser = new APIUser { Id = MultiplayerTestScene.PLAYER_1_ID, Username = "Test user" };

        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        [Resolved]
        private OsuGameBase game { get; set; } = null!;

        private TestSpectatorClient spectatorClient => dependenciesScreen.SpectatorClient;
        private DependenciesScreen dependenciesScreen = null!;
        private SoloSpectatorScreen spectatorScreen = null!;

        private int importedBeatmapId;

        [SetUpSteps]
        public void SetupSteps()
        {
            AddStep("load dependencies", () =>
            {
                LoadScreen(dependenciesScreen = new DependenciesScreen(API));

                // The dependencies screen gets suspended so it stops receiving updates. So its children are manually added to the test scene instead.
                Children = new Drawable[]
                {
                    dependenciesScreen.UserLookupCache,
                    dependenciesScreen.SpectatorClient,
                };
            });

            AddUntilStep("wait for dependencies to load", () => dependenciesScreen.IsLoaded);

            AddStep("import beatmap", () =>
            {
                var importedBeatmap = BeatmapImportHelper.LoadOszIntoOsu(game, virtualTrack: true).GetResultSafely();
                importedBeatmapId = importedBeatmap.Beatmaps.First(b => b.Ruleset.OnlineID == 0).OnlineID;
            });
        }

        /// <summary>
        /// scosu: those watching share a chat with the player, from the spectator screen to each play and back.
        /// </summary>
        [Test]
        public void TestSpectatorChat()
        {
            ChannelManager channelManager = null!;
            SpectatorChat chat = null!;
            var left = new List<long>();

            AddStep("scosu server", () =>
            {
                left.Clear();
                dummyAPI.Endpoints.RanksByStableScore = true;
                dummyAPI.HandleRequest = request =>
                {
                    switch (request)
                    {
                        case OpenSpectatorChannelRequest open:
                            open.TriggerSuccess(new APIChatChannel { ChannelID = open.UserId + 1000, RecentMessages = new List<Message>() });
                            return true;

                        case GetMessagesRequest messages:
                            messages.TriggerSuccess(new List<Message>
                            {
                                new Message(1) { ChannelId = streamingUser.Id + 1000, Sender = streamingUser, Content = "hey spectators", Timestamp = DateTimeOffset.Now },
                            });
                            return true;

                        case LeaveChannelRequest leave:
                            left.Add(leave.Channel.Id);
                            return true;
                    }

                    return false;
                };

                channelManager = dependenciesScreen.ChannelManager;
                Add(channelManager);
            });

            loadSpectatingScreen();
            AddUntilStep("chat on the spectator screen", () => spectatorScreen.ChildrenOfType<SpectatorChatDisplay>().Single().Alpha, () => Is.EqualTo(1).Within(0.01f));
            AddStep("keep the chat", () => chat = spectatorScreen.ChildrenOfType<SpectatorChat>().Single());
            AddAssert("joined", () => channelManager.JoinedChannels.Select(c => (c.Type, c.Name)), () => Is.EqualTo(new[] { (ChannelType.Spectator, "#spectator") }));

            start();
            sendFrames();
            waitForPlayerCurrent();
            AddUntilStep("chat over the play", () => player.ChildrenOfType<SpectatorChatDisplay>().SingleOrDefault()?.Alpha, () => Is.EqualTo(1).Within(0.01f));
            AddUntilStep("messages shown", () => player.ChildrenOfType<ChatLine>().Any(l => l.Message.Content == "hey spectators"));

            finish();
            AddUntilStep("back on the spectator screen", () => Stack.CurrentScreen is SoloSpectatorScreen);
            AddAssert("still in the chat", () => channelManager.JoinedChannels.Contains(chat.Channel.Value!) && left.Count == 0);

            AddStep("stop watching", () => spectatorScreen.Exit());
            AddUntilStep("left the chat", () => left, () => Is.EqualTo(new[] { (long)streamingUser.Id + 1000 }));
            AddAssert("no longer joined", () => channelManager.JoinedChannels, () => Is.Empty);
            AddStep("other server", () =>
            {
                dummyAPI.Endpoints.RanksByStableScore = false;
                dummyAPI.HandleRequest = null;
            });
        }

        /// <summary>
        /// A request that fails is sent again, and so is one for a chat the server closed while still watching.
        /// </summary>
        [Test]
        public void TestChatComesBack()
        {
            int opened = 0;
            bool failing = false;
            HttpStatusCode? failure = null;
            ChannelManager channelManager = null!;

            AddStep("scosu server", () =>
            {
                opened = 0;
                failing = true;
                failure = null;
                dummyAPI.Endpoints.RanksByStableScore = true;
                dummyAPI.HandleRequest = request =>
                {
                    switch (request)
                    {
                        case OpenSpectatorChannelRequest open:
                            opened++;

                            if (failing)
                            {
                                open.SetFailureMetadata(failure);
                                open.TriggerFailure(new WebException("no answer"));
                            }
                            else
                                open.TriggerSuccess(new APIChatChannel { ChannelID = open.UserId + 1000, RecentMessages = new List<Message>() });

                            return true;

                        case GetMessagesRequest messages:
                            messages.TriggerSuccess(new List<Message>());
                            return true;

                        case LeaveChannelRequest:
                            return true;
                    }

                    return false;
                };

                Add(channelManager = dependenciesScreen.ChannelManager);
            });

            loadSpectatingScreen();
            AddUntilStep("asked again", () => opened, () => Is.GreaterThan(1));
            AddAssert("no chat yet", () => display.Alpha, () => Is.Zero);
            AddStep("server answers", () => failing = false);
            AddUntilStep("chat shown", () => display.Alpha, () => Is.EqualTo(1).Within(0.01f));

            AddStep("server closes the chat", () =>
            {
                failing = true;
                // What ChannelManager does when the server says so.
                var channel = channelManager.JoinedChannels.Single();
                typeof(ChannelManager).GetMethod("leaveChannel", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(channelManager, new object[] { channel, false });
            });
            AddUntilStep("chat hidden", () => display.Alpha, () => Is.Zero.Within(0.01f));
            AddStep("server answers", () => failing = false);
            AddUntilStep("chat back", () => display.Alpha == 1 && channelManager.JoinedChannels.Count == 1);

            AddStep("stop watching", () => spectatorScreen.Exit());
            AddUntilStep("chat closed", () => channelManager.JoinedChannels.Count, () => Is.Zero);

            AddStep("blocked by the next player", () =>
            {
                opened = 0;
                failing = true;
                failure = HttpStatusCode.Forbidden;
            });
            loadSpectatingScreen();
            AddUntilStep("asked", () => opened, () => Is.EqualTo(1));
            AddStep("remember when", () => askedAt = Time.Current);
            AddUntilStep("wait", () => Time.Current - askedAt > 2000);
            AddAssert("not asked again", () => opened, () => Is.EqualTo(1));
            AddStep("exit", () => spectatorScreen.Exit());
            AddStep("other server", () =>
            {
                dummyAPI.Endpoints.RanksByStableScore = false;
                dummyAPI.HandleRequest = null;
            });
        }

        private double askedAt;

        private SpectatorChatDisplay display => spectatorScreen.ChildrenOfType<SpectatorChatDisplay>().Single();

        private Player player => this.ChildrenOfType<Player>().Single();

        private void waitForPlayerCurrent() => AddUntilStep("wait for player current", () => this.ChildrenOfType<Player>().SingleOrDefault()?.IsCurrentScreen() == true);

        private void start() => AddStep("start play", () => spectatorClient.SendStartPlay(streamingUser.Id, importedBeatmapId));

        private void finish() => AddStep("end play", () => spectatorClient.SendEndPlay(streamingUser.Id, SpectatedUserState.Quit));

        private void sendFrames() => AddStep("send frames", () => spectatorClient.SendFramesFromUser(streamingUser.Id, 10));

        private void loadSpectatingScreen()
        {
            AddStep("load spectator", () => LoadScreen(spectatorScreen = new SoloSpectatorScreen(streamingUser)));
            AddUntilStep("wait for screen load", () => spectatorScreen.LoadState == LoadState.Loaded);
        }

        /// <summary>
        /// Used for the sole purpose of adding dependencies.
        /// </summary>
        private partial class DependenciesScreen : OsuScreen
        {
            [Cached(typeof(SpectatorClient))]
            public readonly TestSpectatorClient SpectatorClient = new TestSpectatorClient();

            [Cached(typeof(UserLookupCache))]
            public readonly TestUserLookupCache UserLookupCache = new TestUserLookupCache();

            [Cached]
            public readonly ChannelManager ChannelManager;

            public DependenciesScreen(IAPIProvider api)
            {
                ChannelManager = new ChannelManager(api);
            }
        }
    }
}
