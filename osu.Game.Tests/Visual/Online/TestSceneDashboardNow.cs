// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Online.Rooms;
using osu.Game.Online.Spectator;
using osu.Game.Overlays;
using osu.Game.Overlays.Dashboard.Now;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Tests.Visual.Metadata;
using osu.Game.Tests.Visual.Spectator;
using osu.Game.Users;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// scosu: the dashboard's "now" tab: rooms, live plays, the daily challenge, the ladder and the week among friends.
    /// </summary>
    public partial class TestSceneDashboardNow : OsuTestScene
    {
        private const int player_id = 3001;

        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private TestSpectatorClient spectatorClient = null!;
        private TestMetadataClient metadataClient = null!;
        private NowDisplay display = null!;
        private BasicScrollContainer scroll = null!;
        private IDisposable? presenceToken;

        private static APIBeatmap beatmap(int id, string title, double stars) => new APIBeatmap
        {
            OnlineID = id,
            DifficultyName = "Insane",
            StarRating = stars,
            Length = 180_000,
            BeatmapSet = new APIBeatmapSet { OnlineID = id, Title = title, Artist = "Someone" },
        };

        private static APIUser user(int id, string name) => new APIUser { Id = id, Username = name };

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("set up", () =>
            {
                spectatorClient = new TestSpectatorClient();
                metadataClient = new TestMetadataClient();

                dummyAPI.Endpoints.RanksByStableScore = true;

                var me = dummyAPI.LocalUser.Value;
                me.Statistics = new UserStatistics { GlobalRank = 17, RankedScore = 956_386 };

                dummyAPI.LocalUserState.Friends.Clear();
                dummyAPI.LocalUserState.Friends.Add(new APIRelation { TargetID = player_id, RelationType = RelationType.Friend, TargetUser = user(player_id, "a_kay676") });

                dummyAPI.HandleRequest = request =>
                {
                    switch (request)
                    {
                        case GetRoomsRequest rooms:
                            rooms.TriggerSuccess(new List<Room>
                            {
                                new Room
                                {
                                    RoomID = 42,
                                    Name = "chill 4-6 scoreV2",
                                    Host = user(3002, "yuzu_k"),
                                    MaxParticipants = 8,
                                    ParticipantCount = 3,
                                    RecentParticipants = new[] { user(3002, "yuzu_k"), user(3003, "rinrin") },
                                    Playlist = new[] { new PlaylistItem(beatmap(77, "Stella-rium", 5.02)) },
                                },
                                new Room
                                {
                                    RoomID = 43,
                                    Name = "secret room",
                                    Password = "hunter2",
                                    ParticipantCount = 1,
                                },
                            }.Concat(Enumerable.Range(100, manyRooms ? 30 : 0).Select(id => new Room
                            {
                                RoomID = id,
                                Name = $"room {id}",
                                Host = user(5000 + id, $"host{id}"),
                                ParticipantCount = 1,
                                Playlist = new[] { new PlaylistItem(beatmap(77, "Stella-rium", 5.02)) },
                            })).ToList());
                            return true;

                        case LookupUsersRequest lookup:
                            lookup.TriggerSuccess(new GetUsersResponse
                            {
                                Users = lookup.UserIds.Select(id => user(id, id == player_id ? "a_kay676" : $"player{id}")).ToList(),
                            });
                            return true;

                        case GetBeatmapsRequest beatmaps:
                            beatmaps.TriggerSuccess(new GetBeatmapsResponse
                            {
                                Beatmaps = beatmaps.BeatmapIds.Select(id => beatmap(id, id == 88 ? "Blu" : $"Map {id}", 5.84)).ToList(),
                            });
                            return true;

                        case GetUserRankingsRequest rankings:
                            rankings.TriggerSuccess(new GetTopUsersResponse
                            {
                                Users = new List<UserStatistics>
                                {
                                    new UserStatistics { GlobalRank = 15, RankedScore = 1_144_000, User = user(3010, "zeta_") },
                                    new UserStatistics { GlobalRank = 16, RankedScore = 997_606, User = user(3011, "nekotaro") },
                                    new UserStatistics { GlobalRank = 17, RankedScore = 956_386, User = me },
                                    new UserStatistics { GlobalRank = 18, RankedScore = 947_000, User = user(player_id, "a_kay676") },
                                    new UserStatistics { GlobalRank = 19, RankedScore = 886_000, User = user(3012, "quill") },
                                }.Concat(Enumerable.Range(20, 45).Select(r => new UserStatistics { GlobalRank = r, RankedScore = 800_000 - r, User = user(4000 + r, $"p{r}") }))
                                 .Prepend(new UserStatistics { GlobalRank = 14, RankedScore = 1_300_000, User = user(3013, "rinrin") })
                                 .ToList(),
                            });
                            return true;

                        case GetGainedRankingsRequest gained:
                            gained.TriggerSuccess(new GetGainedRankingsResponse
                            {
                                Ranking = new List<APIGainedRanking>
                                {
                                    new APIGainedRanking { User = user(3002, "yuzu_k"), RankedScore = 3_920_000 },
                                    new APIGainedRanking { User = user(3014, "Mireille"), RankedScore = 1_840_000 },
                                    new APIGainedRanking { User = me, RankedScore = 1_620_000 },
                                },
                                Total = 3,
                            });
                            return true;
                    }

                    return false;
                };

                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[]
                    {
                        (typeof(SpectatorClient), spectatorClient),
                        (typeof(MetadataClient), metadataClient),
                        (typeof(OverlayColourProvider), new OverlayColourProvider(OverlayColourScheme.Purple)),
                    },
                    Children = new Drawable[]
                    {
                        spectatorClient,
                        metadataClient,
                        scroll = new BasicScrollContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Child = display = new NowDisplay(),
                        },
                    },
                };
            });
        }

        [TearDownSteps]
        public void TearDownSteps()
        {
            AddStep("stop watching presence", () => presenceToken?.Dispose());
        }

        [Test]
        public void TestRoomsAndLadder()
        {
            AddUntilStep("open room shown", () => shows("chill 4-6 scoreV2"));
            AddAssert("passworded room left out", () => !shows("secret room"));
            AddUntilStep("room shows its map", () => shows("Stella-rium"));
            AddUntilStep("no longer loading", () => display.Loading.Value, () => Is.False);

            AddUntilStep("ladder around the player", () => shows("#15") && shows("#16") && shows("#18") && shows("#19") && !shows("#14") && !shows("#20"));
            AddUntilStep("gap to the one above", () => shows("41,220 to pass nekotaro"));
            AddUntilStep("week among friends", () => shows("You're 3rd of 3 · +1,620,000") && shows("220,000 behind Mireille"));
        }

        /// <summary>
        /// The ladder is the one of the mode selected in the game, Relax and Autopilot included.
        /// </summary>
        [Test]
        public void TestLadderFollowsMode()
        {
            var asked = new List<string>();

            AddStep("remember the ladders asked for", () =>
            {
                asked.Clear();
                var previous = dummyAPI.HandleRequest;
                dummyAPI.HandleRequest = request =>
                {
                    if (request is GetUserRankingsRequest rankings)
                        asked.Add(rankings.Ruleset.ShortName);
                    return previous!(request);
                };
            });

            AddUntilStep("osu! ladder", () => shows("GLOBAL · STANDARD") && shows("FRIENDS · STANDARD"));
            AddStep("select Relax", () => SelectedMods.Value = new Mod[] { new OsuModRelax() });
            AddUntilStep("Relax ladder", () => shows("GLOBAL · STANDARD (RX)") && shows("FRIENDS · STANDARD (RX)") && asked.LastOrDefault() == "osurx");
            AddStep("add Hidden", () => SelectedMods.Value = new Mod[] { new OsuModRelax(), new OsuModHidden() });
            AddAssert("not fetched again", () => asked, () => Has.Count.EqualTo(1));
            AddStep("select mania", () =>
            {
                SelectedMods.Value = Array.Empty<Mod>();
                Ruleset.Value = new ManiaRuleset().RulesetInfo;
            });
            AddUntilStep("mania ladder", () => shows("GLOBAL · MANIA") && asked.LastOrDefault() == "mania");
            AddStep("back to osu!", () => Ruleset.Value = new OsuRuleset().RulesetInfo);
        }

        /// <summary>
        /// Pictures are cropped to the card's cover: a square one used to cover the text under it.
        /// </summary>
        [Test]
        public void TestCoverStaysInItsPlace()
        {
            AddUntilStep("rooms in", () => shows("chill 4-6 scoreV2"));
            AddAssert("covers masked", () => display.ChildrenOfType<UpdateableOnlineBeatmapSetCover>().Where(c => c.FindClosestParent<NowCard>() != null)
                                                    .All(c => c.Parent!.Parent is Container { Masking: true } cover && cover.DrawHeight < c.FindClosestParent<NowCard>()!.DrawHeight));
        }

        [Test]
        public void TestFitsWithoutScrolling()
        {
            AddUntilStep("rooms in", () => shows("chill 4-6 scoreV2"));
            AddUntilStep("fills the view", () => display.Height, () => Is.EqualTo(scroll.DrawHeight).Within(1));
            AddAssert("nothing to scroll", () => scroll.ScrollableExtent, () => Is.LessThan(1));
            AddAssert("no pages", () => display.ChildrenOfType<NowPager>().Single().Alpha, () => Is.Zero);
        }

        [Test]
        public void TestPages()
        {
            AddUntilStep("rooms in", () => shows("room 100"));
            AddUntilStep("fills the view", () => display.Height, () => Is.EqualTo(scroll.DrawHeight).Within(1));
            AddAssert("nothing to scroll", () => scroll.ScrollableExtent, () => Is.LessThan(1));
            AddUntilStep("on the first page", () => shows("1 / ") && !shows("room 129"));
            AddUntilStep("cards fit the view", () => display.ChildrenOfType<NowCard>().Where(c => c.Alpha > 0).All(c => c.ScreenSpaceDrawQuad.BottomLeft.Y <= scroll.ScreenSpaceDrawQuad.BottomLeft.Y + 1));

            AddRepeatStep("next page", () => display.ChildrenOfType<NowPager>().Single().ChildrenOfType<IconButton>().Last().TriggerClick(), 10);
            AddUntilStep("on the last page", () => shows("room 129") && !shows("chill 4-6 scoreV2"));

            AddStep("search", () => display.ChildrenOfType<BasicSearchTextBox>().Single().Current.Value = "chill");
            AddUntilStep("back to one page", () => shows("chill 4-6 scoreV2") && display.ChildrenOfType<NowPager>().Single().Alpha == 0);
        }

        [Test]
        public void TestLivePlay()
        {
            AddUntilStep("rooms in", () => shows("chill 4-6 scoreV2"));
            AddStep("friend starts playing", () =>
            {
                presenceToken = metadataClient.BeginWatchingUserPresence();
                spectatorClient.SendStartPlay(player_id, 88);
                metadataClient.UserPresenceUpdated(player_id, new UserPresence
                {
                    Status = UserStatus.Online,
                    Activity = new UserActivity.InSoloGame { BeatmapID = 88, BeatmapDisplayTitle = "Someone - Blu [Insane]", RulesetID = 0, RulesetPlayingVerb = "Clicking circles" },
                });
            });

            AddUntilStep("live card shown", () => display.ChildrenOfType<NowLivePlayCard>().SingleOrDefault()?.User.Id == player_id);
            AddUntilStep("map looked up", () => shows("Blu") && shows("5.84★"));
            AddUntilStep("ladder warns about the chaser", () => shows("a_kay676 is 9.4K behind and playing right now"));
            AddAssert("friend playing is right after the joinable rooms", () =>
                cardOrder().SequenceEqual(new[] { typeof(NowLivePlayCard), typeof(NowRoomCard) }));

            AddStep("frames arrive", () => spectatorClient.SendFramesFromUser(player_id, 40, initialResultCount: 1));
            AddUntilStep("live numbers shown", () => shows("1 miss") && shows("x ·"));

            AddStep("filter to rooms", () => display.ChildrenOfType<NowPill>().Single(p => p.ChildrenOfType<OsuSpriteText>().Single().Text.ToString() == "Rooms").TriggerClick());
            AddUntilStep("live card hidden", () => display.ChildrenOfType<NowLivePlayCard>().Single().Alpha, () => Is.Zero);
            AddStep("back to all", () => display.ChildrenOfType<NowPill>().Single(p => p.ChildrenOfType<OsuSpriteText>().Single().Text.ToString() == "All").TriggerClick());

            AddStep("search for the friend", () => display.ChildrenOfType<BasicSearchTextBox>().Single().Current.Value = "kay");
            AddUntilStep("only the friend", () => display.ChildrenOfType<NowRoomCard>().Single().Alpha == 0 && display.ChildrenOfType<NowLivePlayCard>().Single().Alpha == 1);
            AddStep("clear search", () => display.ChildrenOfType<BasicSearchTextBox>().Single().Current.Value = string.Empty);

            AddStep("friend stops playing", () => metadataClient.UserPresenceUpdated(player_id, new UserPresence { Status = UserStatus.Online, Activity = new UserActivity.ChoosingBeatmap() }));
            AddUntilStep("live card gone", () => !display.ChildrenOfType<NowLivePlayCard>().Any());
            AddUntilStep("chaser note gone", () => !shows("playing right now"));
        }

        [Test]
        public void TestDailyChallenge()
        {
            AddStep("respond with the challenge room", () =>
            {
                var previous = dummyAPI.HandleRequest;
                dummyAPI.HandleRequest = request =>
                {
                    if (request is GetRoomRequest room)
                    {
                        room.TriggerSuccess(new Room
                        {
                            RoomID = 1234,
                            Name = "Daily challenge",
                            Category = RoomCategory.DailyChallenge,
                            ParticipantCount = 57,
                            EndDate = DateTimeOffset.Now.AddHours(3),
                            Playlist = new[] { new PlaylistItem(beatmap(99, "Starlite", 6.21)) },
                        });
                        return true;
                    }

                    return previous!(request);
                };
            });
            AddStep("challenge starts", () => metadataClient.DailyChallengeUpdated(new DailyChallengeInfo { RoomID = 1234 }));
            AddUntilStep("challenge card", () => shows("Starlite") && shows("57 players so far"));
        }

        private IEnumerable<Type> cardOrder() => display.ChildrenOfType<FillFlowContainer<NowCard>>().Single().FlowingChildren.Select(c => c.GetType());

        private static bool manyRooms => TestContext.CurrentContext.Test.Name == nameof(TestPages);

        private bool shows(string text) => string.Join("\n", display.ChildrenOfType<OsuSpriteText>().Where(visible).Select(t => t.Text.ToString())).Contains(text);

        private bool visible(Drawable d)
        {
            for (Drawable? p = d; p != null && p != display; p = p.Parent)
            {
                if (!p.IsPresent)
                    return false;
            }

            return true;
        }
    }
}
