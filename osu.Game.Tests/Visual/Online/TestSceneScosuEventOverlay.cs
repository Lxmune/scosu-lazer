// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Configuration;
using osu.Framework.Extensions.PolygonExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Localisation;
using osu.Framework.Testing;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.Profile.Header.Components;
using osu.Game.Overlays.ScosuEvent;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Screens.Menu;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osuTK;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// The event page of an event that ranks each mode apart: a tab per mode, opened on the current ruleset's.
    /// </summary>
    public partial class TestSceneScosuEventOverlay : OsuTestScene
    {
        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        private ScosuEventOverlay overlay = null!;

        [Resolved]
        private FrameworkConfigManager config { get; set; } = null!;

        [Resolved]
        private LocalisationManager localisation { get; set; } = null!;

        [TestCase(1366, 1f, "en", 98_508_777, 15_958_565)]
        [TestCase(1366, 1f, "de", 998_508_777, 915_958_565)]
        [TestCase(1366, 1.3f, "ru", 998_508_777, 915_958_565)]
        [TestCase(1500, 1f, "de", 998_508_777, 915_958_565)]
        [TestCase(1792, 1f, "ru", 998_508_777, 915_958_565)]
        [TestCase(1024, 1f, "de", 998_508_777, 915_958_565)]
        [TestCase(1024, 1.6f, "de", 998_508_777, 915_958_565)]
        [TestCase(1024, 1.6f, "ru", 998_508_777, 915_958_565)]
        public void TestStandingFits(int width, float scale, string locale, int score, int needed)
        {
            const string username = "WWWWWWWWWWWWWWWW";
            AddStep("set language", () => config.SetValue(FrameworkSetting.Locale, locale));
            AddStep("serve long standing", () =>
            {
                dummyAPI.Endpoints.RanksByStableScore = true;
                var ev = createEvent();
                foreach (var ranking in ev.Rankings)
                {
                    ranking.PlayerCount = 1234;
                    ranking.Ranking = Enumerable.Range(1, 12).Select(i => new APIScosuEvent.Rank
                    {
                        Position = i == 12 ? 1234 : i,
                        User = new APIUser { Id = i == 12 ? dummyAPI.LocalUser.Value.Id : 5000 + i, Username = "MMMMMMMMMMMMMMMM" },
                        RankedScore = score,
                        PlayCount = 12_345,
                    }).ToList();
                }

                ev.Appearance.BannerUrl = null;
                ev.Tagline = "A long line about the event which has to wrap on a narrow page, whatever the language is";
                ev.Rules = new List<string> { "Ranked beatmaps", "Every mode", "No Relax" };
                ev.Description = "What the event is about.";
                ev.Objectives = Enumerable.Range(0, 4).Select(i => new APIScosuEvent.Objective
                {
                    Kind = "ranked_score_gained",
                    Label = "Gain 1,000,000,000 ranked score during the event",
                    Target = 1_000_000_000,
                    TargetText = "1,000,000,000",
                }).ToList();
                ev.Rewards = new List<APIScosuEvent.Reward>
                {
                    new APIScosuEvent.Reward { Title = "scosu!advent Grand Champion", Condition = "Finish first in the ranking of your mode" },
                    new APIScosuEvent.Reward { Title = "scosu!advent Finisher", Condition = "Complete every objective" },
                };

                ev.Me = new APIScosuEvent.Standing
                {
                    Rank = 8,
                    RankedScore = score,
                    Next = new APIScoreSummary.NextRank { Rank = 7, Username = username, RankedScoreNeeded = needed },
                    Objectives = Enumerable.Range(0, 4).Select(i => new APIScosuEvent.Progress { Value = 998_508_777, Text = "998,508,777", Done = i == 0 }).ToList(),
                    Rewards = new List<APIScosuEvent.RewardStatus>
                    {
                        new APIScosuEvent.RewardStatus { Met = true, StatusText = "998,508,777" },
                        new APIScosuEvent.RewardStatus { Given = true },
                    },
                    Recap = new APIScosuEvent.EventRecap
                    {
                        Rank = 1234,
                        Mode = "mania",
                        PlayerCount = 12_345,
                        PlayCount = 12_345,
                        PlayTime = 123 * 3600 + 56 * 60,
                        ObjectivesCompleted = 6,
                        ObjectivesTotal = 8,
                        Titles = new List<string> { "scosu!advent Grand Champion" },
                    },
                };
                dummyAPI.HandleRequest = request =>
                {
                    if (request is not GetScosuEventRequest eventRequest)
                        return false;

                    eventRequest.TriggerSuccess(new GetScosuEventRequest.CurrentEvent { Event = ev });
                    return true;
                };
            });
            AddStep("create scaled page", () =>
            {
                var provider = new ScosuEventProvider();
                Child = new DependencyProvidingContainer
                {
                    Size = new Vector2(width, 768) / scale,
                    Scale = new Vector2(scale),
                    CachedDependencies = new (Type, object)[] { (typeof(ScosuEventProvider), provider) },
                    Children = new Drawable[] { provider, overlay = new ScosuEventOverlay() },
                };
            });
            AddUntilStep("page loaded", () => overlay.IsLoaded);
            AddStep("show page", () => overlay.Show());
            OsuSpriteText heading() => overlay.ChildrenOfType<OsuSpriteText>().Single(t => t.Text.ToString().Contains(username, StringComparison.Ordinal));
            AddUntilStep("standing loaded", () => names().Any(t => t.Contains(username, StringComparison.Ordinal)));
            AddAssert("standing and buttons do not overlap", () =>
            {
                var buttons = overlay.ChildrenOfType<RoundedButton>().ToArray();
                var column = heading().FindClosestParent<FillFlowContainer>()!;
                return buttons.Length == 2 && buttons.All(b => !column.ScreenSpaceDrawQuad.Intersects(b.ScreenSpaceDrawQuad)
                    && column.All(d => !d.ScreenSpaceDrawQuad.Intersects(b.ScreenSpaceDrawQuad)));
            });
            AddAssert("numbers fit column", () =>
            {
                var column = heading().FindClosestParent<FillFlowContainer>()!;
                return column.All(d => d.DrawWidth <= column.DrawWidth + 0.1f);
            });
            AddAssert("full name shown or in the tooltip", () => !heading().IsTruncated
                || overlay.ChildrenOfType<IHasTooltip>().Any(t => t.TooltipText.ToString().Contains(username, StringComparison.Ordinal)));
            if (locale != "en")
                AddAssert("texts are translated", () => localisation.GetLocalisedString(ScosuEventStrings.YourRank) != ScosuEventStrings.YourRank.ToString());
            AddUntilStep("nothing overlaps or leaves the page", () => string.Join('\n', layoutProblems()), () => Is.Empty);
        }

        /// <summary>
        /// Every pair of texts, pictures and buttons which cross each other, and every one wider than the page's content.
        /// </summary>
        private IEnumerable<string> layoutProblems()
        {
            var scroll = overlay.ChildrenOfType<OverlayScrollContainer>().Single();
            var page = scroll.ScreenSpaceDrawQuad.AABBFloat;
            var pieces = overlay.ChildrenOfType<Drawable>()
                                .Where(d => d is OsuSpriteText { Text: var text } && !string.IsNullOrEmpty(text.ToString()) || d is RoundedButton || d is UpdateableAvatar)
                                .Where(d => d.IsPresent && d.IsRootedAt(scroll) && d.FindClosestParent<RoundedButton>() == null && d.FindClosestParent<ScosuEventHeader>() == null)
                                .Select(d => (name: d is OsuSpriteText t ? t.Text.ToString() : d.GetType().Name, area: d.ScreenSpaceDrawQuad.AABBFloat.Inflate(-1)))
                                .ToArray();

            if (pieces.Length < 50)
                yield return $"only {pieces.Length} pieces shown";

            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i].area.Left < page.Left || pieces[i].area.Right > page.Right)
                    yield return $"\"{pieces[i].name}\" leaves the page";

                for (int j = i + 1; j < pieces.Length; j++)
                {
                    if (pieces[i].area.IntersectsWith(pieces[j].area))
                        yield return $"\"{pieces[i].name}\" crosses \"{pieces[j].name}\"";
                }
            }
        }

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
            // As the main menu does: a hidden card doesn't update, so what it loads in the background never arrives (or fails).
            AddStep("show the card", () => card.Show());

            AddUntilStep("the page shows the recap", () => names().Contains(@"312pp · 98.12% · S · +HDDT"));
            AddAssert("with the title earned", () => names().Contains(@"scosu!advent Champion"));
            AddUntilStep("the card shows the final rank", () => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == @"#1"));
            AddAssert("and the title earned", () => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == @"scosu!advent Champion"));
            // The pictures can't load here: count the badges' places.
            AddAssert("with a badge per mode played", () => badgeSlots(card) == 2 && badgeSlots(overlay) == 2);
            // The badges load in the background: a dependency missing outside of the profile only fails then.
            AddUntilStep("the badges load", () => loadedBadges(card) == 2 && loadedBadges(overlay) == 2);

            // A play or a ruleset change rebuilds the card, whether its badges are loaded or not.
            AddRepeatStep("rebuild the card", () =>
            {
                card.Refresh();
                Ruleset.Value = Ruleset.Value.OnlineID == 3 ? new OsuRuleset().RulesetInfo : new ManiaRuleset().RulesetInfo;
            }, 5);
            AddUntilStep("the badges load again", () => loadedBadges(card) == 2);
        }

        [TearDownSteps]
        public void TearDownSteps()
        {
            AddStep("reset language", () => config.SetValue(FrameworkSetting.Locale, string.Empty));
            AddStep("reset server kind", () => dummyAPI.Endpoints.RanksByStableScore = false);
        }

        private static int badgeSlots(Drawable drawable) => drawable.ChildrenOfType<FillFlowContainer>()
                                                                                .Where(f => f.Direction == FillDirection.Full)
                                                                                .Sum(f => f.Count(c => c.Size == DrawableBadge.DRAWABLE_BADGE_SIZE));

        private static int loadedBadges(Drawable drawable) => drawable.ChildrenOfType<DrawableBadge>().Count(b => b.IsLoaded);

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
