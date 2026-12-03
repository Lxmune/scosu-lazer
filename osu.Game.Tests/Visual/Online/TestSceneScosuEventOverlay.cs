// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.Profile.Header.Components;
using osu.Game.Overlays.ScosuEvent;
using osu.Game.Rulesets.Mania;
using osu.Game.Screens.Menu;
using osu.Game.Users;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// The event page of an event that ranks each mode apart: a tab per mode, opened on the current ruleset's.
    /// </summary>
    public partial class TestSceneScosuEventOverlay : OsuTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private ScosuEventOverlay overlay = null!;

        [Test]
        public void TestRankingPerMode()
        {
            AddStep("rank by stable score", () => dummyAPI.Endpoints.RanksByStableScore = true);
            AddStep("serve the event", () => dummyAPI.HandleRequest = request =>
            {
                if (request is not GetScosuEventRequest eventRequest)
                    return false;

                eventRequest.TriggerSuccess(new GetScosuEventRequest.CurrentEvent { Event = createEvent() });
                return true;
            });
            AddStep("select osu!mania", () => Ruleset.Value = new ManiaRuleset().RulesetInfo);
            AddStep("create the page", () =>
            {
                var provider = new ScosuEventProvider();
                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[] { (typeof(ScosuEventProvider), provider) },
                    Children = new Drawable[] { provider, overlay = new ScosuEventOverlay() },
                };
            });
            AddUntilStep("page loaded", () => overlay.IsLoaded);
            AddStep("show the page", () => overlay.Show());

            AddUntilStep("osu!mania's ranking shown", () => names().Contains("mania player"));
            AddAssert("osu!'s not", () => !names().Contains("osu player"));
            AddAssert("a tab per mode", () => tab("standard") != null && tab("mania") != null);

            AddStep("open osu!'s tab", () => tab("standard")!.TriggerClick());
            AddUntilStep("osu!'s ranking shown", () => names().Contains("osu player"));
            AddAssert("osu!mania's not", () => !names().Contains("mania player"));
        }

        /// <summary>
        /// Once the event is over, the page and the main menu card show the player's recap.
        /// </summary>
        [Test]
        public void TestRecapOnceEnded()
        {
            EventMenuCard card = null!;

            AddStep("rank by stable score", () => dummyAPI.Endpoints.RanksByStableScore = true);
            AddStep("serve the ended event", () => dummyAPI.HandleRequest = request =>
            {
                if (request is not GetScosuEventRequest eventRequest)
                    return false;

                var ev = createEvent();
                ev.Status = ScosuEventStatus.Ended;
                ev.Appearance.MenuCard = true;
                ev.StartsAt = DateTimeOffset.Now.AddDays(-10);
                ev.EndsAt = DateTimeOffset.Now.AddDays(-1);
                ev.Rewards = new List<APIScosuEvent.Reward> { new APIScosuEvent.Reward { Title = @"scosu!advent Champion", Colour = @"#ffcc22", Condition = @"Finish first" } };
                ev.Me = new APIScosuEvent.Standing
                {
                    Recap = new APIScosuEvent.EventRecap
                    {
                        Rank = 1,
                        Mode = @"mania",
                        PlayerCount = 12,
                        RankedScore = 255_402_023,
                        PlayCount = 86,
                        PlayTime = 21_360,
                        PlayTimeText = @"5h 56m",
                        ObjectivesCompleted = 6,
                        ObjectivesTotal = 8,
                        Best = new APIScosuEvent.BestPlay
                        {
                            ScoreId = 1,
                            BeatmapId = 75,
                            Mode = @"mania",
                            Beatmap = @"Artist - Title [Insane]",
                            PP = 312.4,
                            Accuracy = 0.9812,
                            Rank = @"S",
                            Mods = new List<string> { @"HD", @"DT" },
                        },
                        Titles = new List<string> { @"scosu!advent Champion" },
                        Badges = new List<Badge>
                        {
                            new Badge { Description = @"scosu!advent 2026: scosu!advent Champion (#1 in standard)", ImageUrl = string.Empty },
                            new Badge { Description = @"scosu!advent 2026: scosu!advent Champion (#1 in mania)", ImageUrl = string.Empty },
                        },
                    },
                };
                eventRequest.TriggerSuccess(new GetScosuEventRequest.CurrentEvent { Event = ev });
                return true;
            });
            AddStep("create the page and the card", () =>
            {
                var provider = new ScosuEventProvider();
                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[] { (typeof(ScosuEventProvider), provider) },
                    Children = new Drawable[]
                    {
                        provider,
                        overlay = new ScosuEventOverlay(),
                        card = new EventMenuCard { Anchor = Anchor.BottomLeft, Origin = Anchor.BottomLeft, Margin = new MarginPadding(20) },
                    },
                };
            });
            AddUntilStep("page loaded", () => overlay.IsLoaded);
            AddStep("show the page", () => overlay.Show());

            AddUntilStep("the page shows the recap", () => names().Contains(@"312pp · 98.12% · S · +HDDT"));
            AddAssert("with the title earned", () => names().Contains(@"scosu!advent Champion"));
            AddUntilStep("the card shows the final rank", () => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == @"#1"));
            AddAssert("and the title earned", () => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == @"scosu!advent Champion"));
            // The pictures can't load here: count the badges' places.
            AddAssert("with a badge per mode played", () => badgeSlots(card) == 2 && badgeSlots(overlay) == 2);
        }

        [TearDownSteps]
        public void TearDownSteps()
        {
            AddStep("reset server kind", () => dummyAPI.Endpoints.RanksByStableScore = false);
        }

        private static int badgeSlots(Drawable drawable) => drawable.ChildrenOfType<FillFlowContainer>()
                                                                                .Where(f => f.Direction == FillDirection.Full)
                                                                                .Sum(f => f.Count(c => c.Size == DrawableBadge.DRAWABLE_BADGE_SIZE));

        private IEnumerable<string> names() => overlay.ChildrenOfType<OsuSpriteText>().Select(t => t.Text.ToString());

        private OsuClickableContainer? tab(string mode) => overlay.ChildrenOfType<OsuClickableContainer>()
                                                                  .FirstOrDefault(c => c.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == mode));

        private static APIScosuEvent createEvent()
        {
            APIScosuEvent.ModeRanking ranking(string mode, string player) => new APIScosuEvent.ModeRanking
            {
                Mode = mode,
                PlayerCount = 1,
                Ranking = new List<APIScosuEvent.Rank>
                {
                    new APIScosuEvent.Rank { Position = 1, User = new APIUser { Id = 1001, Username = player }, RankedScore = 1_000_000, PlayCount = 5 },
                },
            };

            var rankings = new List<APIScosuEvent.ModeRanking> { ranking(@"osu", @"osu player"), ranking(@"mania", @"mania player") };

            return new APIScosuEvent
            {
                Id = 1,
                Slug = @"test-event",
                Title = @"Test Event",
                Status = ScosuEventStatus.Live,
                StartsAt = DateTimeOffset.Now.AddDays(-1),
                EndsAt = DateTimeOffset.Now.AddDays(6),
                Rankings = rankings,
                Ranking = rankings[0].Ranking,
                PlayerCount = 1,
            };
        }
    }
}
