// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Taiko;
using osu.Game.Scoring;
using osu.Game.Screens.Select.SmartPicks;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class SmartPicksTest
    {
        [Test]
        public void TestRequestCategoryParameters()
        {
            Assert.That(SmartPicksCategory.ForYou.ToApiParameter(), Is.EqualTo(@"for_you"));
            Assert.That(SmartPicksCategory.BestGains.ToApiParameter(), Is.EqualTo(@"best_gains"));
            Assert.That(SmartPicksCategory.AlmostFc.ToApiParameter(), Is.EqualTo(@"almost_fc"));
            Assert.That(SmartPicksCategory.Unplayed.ToApiParameter(), Is.EqualTo(@"unplayed"));
        }

        [Test]
        public void TestRequestOmitsModsForNoMod()
        {
            var req = new GetSmartPicksRequest(@"osu", SmartPicksCategory.ForYou);
            Assert.That(req.Ruleset, Is.EqualTo(@"osu"));
            Assert.That(req.Category, Is.EqualTo(SmartPicksCategory.ForYou));
            Assert.That(req.Mods, Is.Empty);
            Assert.That(req.ModsQueryParameter, Is.Null);

            var nmReq = new GetSmartPicksRequest(@"osu", SmartPicksCategory.ForYou, new[] { @"NM", @"" });
            Assert.That(nmReq.Mods, Is.Empty);
            Assert.That(nmReq.ModsQueryParameter, Is.Null);
        }

        [Test]
        public void TestRequestLimitAndExclude()
        {
            var req = new GetSmartPicksRequest(@"osu", SmartPicksCategory.ForYou);
            Assert.That(req.Limit, Is.Null);
            Assert.That(req.ExcludeQueryParameter, Is.Null);

            req.Limit = 15;
            req.Exclude = new[] { 3, 1, 3, 2 };
            Assert.That(req.Exclude, Is.EqualTo(new[] { 3, 1, 2 }));
            Assert.That(req.ExcludeQueryParameter, Is.EqualTo(@"3,1,2"));

            // Only the latest picks shown are sent, as many as the server takes.
            req.Exclude = Enumerable.Range(1, GetSmartPicksRequest.MAX_EXCLUDED + 50).ToArray();
            Assert.That(req.Exclude.Count, Is.EqualTo(GetSmartPicksRequest.MAX_EXCLUDED));
            Assert.That(req.Exclude[0], Is.EqualTo(51));
        }

        [Test]
        public void TestPicksHeader()
        {
            var picks = new[]
            {
                new APISmartPick { EstimatedGain = 100_000 },
                new APISmartPick { EstimatedGain = 33_000 },
            };

            Assert.That(SmartPicksFormatting.FormatPicksHeader(picks), Is.EqualTo(@"2 PICKS  ·  UP TO +0.13M"));
            Assert.That(SmartPicksFormatting.FormatPicksHeader(picks, 15), Is.EqualTo(@"2 OF 15 PICKS  ·  UP TO +0.13M"));
            Assert.That(SmartPicksFormatting.FormatPicksHeader(picks, 2), Is.EqualTo(@"2 PICKS  ·  UP TO +0.13M"));
        }

        [Test]
        public void TestRequestNormalizesModsIncludingRelaxAndAutopilot()
        {
            var req = new GetSmartPicksRequest(@"OSU", SmartPicksCategory.BestGains, new[] { @"hr", @"HD", @"rx", @"HD", @"ap" });
            Assert.That(req.Ruleset, Is.EqualTo(@"osu"));
            Assert.That(req.Mods, Is.EqualTo(new[] { @"AP", @"HD", @"HR", @"RX" }));
            Assert.That(req.ModsQueryParameter, Is.EqualTo(@"AP,HD,HR,RX"));
        }

        [Test]
        public void TestRequestSendsCustomSettingsAsApiMods()
        {
            var doubleTime = new OsuModDoubleTime();
            doubleTime.SpeedChange.Value = 1.2;
            var difficultyAdjust = new OsuModDifficultyAdjust();
            difficultyAdjust.OverallDifficulty.Value = 8;
            difficultyAdjust.ApproachRate.Value = 9.5f;

            var req = new GetSmartPicksRequest(@"osu", SmartPicksCategory.ForYou,
                SmartPicksFormatting.ExtractApiMods(new Mod[] { new OsuModHidden(), difficultyAdjust, doubleTime }));

            Assert.That(req.Mods, Is.EqualTo(new[] { @"DA", @"DT", @"HD" }));
            Assert.That(req.ModsQueryParameter, Is.EqualTo(
                @"[{""acronym"":""DA"",""settings"":{""approach_rate"":9.5,""overall_difficulty"":8.0}},{""acronym"":""DT"",""settings"":{""speed_change"":1.2}},{""acronym"":""HD""}]"));

            // The server reads the list back as lazer's own mods.
            var parsed = JsonConvert.DeserializeObject<APIMod[]>(req.ModsQueryParameter!)!;
            var roundTripped = (OsuModDoubleTime)parsed[1].ToMod(new OsuRuleset());
            Assert.That(roundTripped.SpeedChange.Value, Is.EqualTo(1.2));
        }

        [Test]
        public void TestRequestKeepsAcronymsForDefaultSettings()
        {
            var halfTime = new OsuModHalfTime();
            var req = new GetSmartPicksRequest(@"osu", SmartPicksCategory.ForYou,
                SmartPicksFormatting.ExtractApiMods(new Mod[] { new OsuModHardRock(), halfTime, new OsuModHidden() }));
            Assert.That(req.ModsQueryParameter, Is.EqualTo(@"HD,HR,HT"));

            // A speed changed back to its default is the default request again.
            halfTime.SpeedChange.Value = 0.6;
            Assert.That(new GetSmartPicksRequest(@"osu", SmartPicksCategory.ForYou, SmartPicksFormatting.ExtractApiMods(new Mod[] { halfTime })).ModsQueryParameter,
                Is.EqualTo(@"[{""acronym"":""HT"",""settings"":{""speed_change"":0.6}}]"));
            halfTime.SpeedChange.SetDefault();
            Assert.That(new GetSmartPicksRequest(@"osu", SmartPicksCategory.ForYou, SmartPicksFormatting.ExtractApiMods(new Mod[] { halfTime })).ModsQueryParameter,
                Is.EqualTo(@"HT"));
        }

        [Test]
        public void TestResponseDeserialization()
        {
            const string json = @"{
                ""picks"": [
                    {
                        ""beatmap_id"": 123,
                        ""beatmapset_id"": 456,
                        ""title"": ""Black Rover"",
                        ""artist"": ""Vickeblanka"",
                        ""creator"": ""Sotarks"",
                        ""difficulty"": ""Extra"",
                        ""status"": ""ranked"",
                        ""stars"": 5.64,
                        ""length_seconds"": 89,
                        ""bpm"": 180.0,
                        ""ar"": 9.3,
                        ""od"": 8.5,
                        ""reason"": ""One miss"",
                        ""explanation"": ""You missed once at 1:12. Holding combo through the last jumps could double your best."",
                        ""best_score"": 1240000,
                        ""target_score"": 2480000,
                        ""estimated_gain"": 1240000,
                        ""accuracy"": 98.2
                    },
                    {
                        ""beatmap_id"": 124,
                        ""beatmapset_id"": 457,
                        ""title"": ""Snow Drive"",
                        ""artist"": ""Omoi"",
                        ""creator"": ""Seni"",
                        ""difficulty"": ""Insane"",
                        ""status"": ""ranked"",
                        ""stars"": 5.32,
                        ""length_seconds"": 221,
                        ""bpm"": 170.0,
                        ""ar"": 9.0,
                        ""od"": 8.0,
                        ""reason"": ""Unplayed"",
                        ""explanation"": ""First ranked pass adds full score."",
                        ""best_score"": 0,
                        ""target_score"": 5240000,
                        ""estimated_gain"": 5240000,
                        ""accuracy"": 97.6
                    }
                ]
            }";

            var response = JsonConvert.DeserializeObject<APISmartPicksResponse>(json);

            Assert.That(response, Is.Not.Null);
            Assert.That(response!.Picks, Has.Count.EqualTo(2));

            var first = response.Picks[0];
            Assert.That(first.BeatmapId, Is.EqualTo(123));
            Assert.That(first.BeatmapSetId, Is.EqualTo(456));
            Assert.That(first.Title, Is.EqualTo(@"Black Rover"));
            Assert.That(first.Artist, Is.EqualTo(@"Vickeblanka"));
            Assert.That(first.Creator, Is.EqualTo(@"Sotarks"));
            Assert.That(first.Difficulty, Is.EqualTo(@"Extra"));
            Assert.That(first.Status, Is.EqualTo(@"ranked"));
            Assert.That(first.Stars, Is.EqualTo(5.64).Within(0.001));
            Assert.That(first.LengthSeconds, Is.EqualTo(89));
            Assert.That(first.BPM, Is.EqualTo(180.0).Within(0.001));
            Assert.That(first.AR, Is.EqualTo(9.3).Within(0.001));
            Assert.That(first.OD, Is.EqualTo(8.5).Within(0.001));
            Assert.That(first.Reason, Is.EqualTo(@"One miss"));
            Assert.That(first.Explanation, Does.StartWith(@"You missed once at 1:12."));
            Assert.That(first.BestScore, Is.EqualTo(1_240_000));
            Assert.That(first.TargetScore, Is.EqualTo(2_480_000));
            Assert.That(first.EstimatedGain, Is.EqualTo(1_240_000));
            Assert.That(first.Accuracy, Is.EqualTo(98.2).Within(0.001));

            var second = response.Picks[1];
            Assert.That(second.BestScore, Is.EqualTo(0));
            Assert.That(second.EstimatedGain, Is.EqualTo(5_240_000));

            // Older servers send no kind, tags or combo: the kind follows from the best score.
            Assert.That(first.Kind, Is.Empty);
            Assert.That(first.Tags, Is.Empty);
            Assert.That(SmartPicksFormatting.GetKind(first), Is.EqualTo(SmartPicksFormatting.KIND_IMPROVE));
            Assert.That(SmartPicksFormatting.GetKind(second), Is.EqualTo(SmartPicksFormatting.KIND_DISCOVER));

            // Nor a likely gain, or whether there is more.
            Assert.That(response.HasMore, Is.Null);
            Assert.That(first.LikelyGain, Is.Null);
            Assert.That(SmartPicksFormatting.GetLikelyGain(first), Is.EqualTo(first.EstimatedGain));

            var current = JsonConvert.DeserializeObject<APISmartPicksResponse>(@"{""picks"":[{""beatmap_id"":1,""estimated_gain"":900,""likely_gain"":0}],""has_more"":true}")!;
            Assert.That(current.HasMore, Is.True);
            Assert.That(SmartPicksFormatting.GetLikelyGain(current.Picks.Single()), Is.Zero);
        }

        /// <summary>
        /// A response captured verbatim from scosu-rust's <c>GET /api/v2/smart-picks?ruleset=osu&amp;category=almost_fc&amp;mods=HD,HR</c>
        /// (its integration-test fixtures): whole-number doubles arrive as <c>120.0</c>, scores as plain integers.
        /// </summary>
        [Test]
        public void TestServerResponseDeserialization()
        {
            const string json =
                @"{""picks"":[{""beatmap_id"":75,""beatmapset_id"":1,""title"":""Song"",""artist"":""Test"",""creator"":""mapper"",""difficulty"":""Insane"",""status"":""ranked"",""stars"":1.8,""length_seconds"":40,""bpm"":120.0,""ar"":10.0,""od"":10.0,""reason"":""One miss"",""explanation"":""Your best here broke combo once (60x of 100x combo) at 92.33%. A full combo at the same accuracy with +HDHR scores 271,420."",""best_score"":137863,""target_score"":271420,""estimated_gain"":133557,""accuracy"":92.33,""kind"":""almost_fc"",""tags"":[""Almost FC""],""combo"":60,""max_combo"":100}]}";

            var pick = JsonConvert.DeserializeObject<APISmartPicksResponse>(json)!.Picks.Single();

            Assert.That(pick.BeatmapId, Is.EqualTo(75));
            Assert.That(pick.BeatmapSetId, Is.EqualTo(1));
            Assert.That(pick.Difficulty, Is.EqualTo(@"Insane"));
            Assert.That(pick.Status, Is.EqualTo(@"ranked"));
            Assert.That(pick.Stars, Is.EqualTo(1.8).Within(0.001));
            Assert.That(pick.LengthSeconds, Is.EqualTo(40));
            Assert.That(pick.BPM, Is.EqualTo(120).Within(0.001));
            Assert.That(pick.AR, Is.EqualTo(10).Within(0.001));
            Assert.That(pick.OD, Is.EqualTo(10).Within(0.001));
            Assert.That(pick.Reason, Is.EqualTo(@"One miss"));
            Assert.That(pick.Explanation, Does.Contain(@"with +HDHR"));
            Assert.That(pick.BestScore, Is.EqualTo(137_863));
            Assert.That(pick.TargetScore, Is.EqualTo(271_420));
            Assert.That(pick.EstimatedGain, Is.EqualTo(pick.TargetScore - pick.BestScore));
            Assert.That(pick.Accuracy, Is.EqualTo(92.33).Within(0.001));
            Assert.That(pick.Kind, Is.EqualTo(@"almost_fc"));
            Assert.That(pick.Tags, Is.EqualTo(new[] { @"Almost FC" }));
            Assert.That((pick.Combo, pick.MaxCombo), Is.EqualTo((60, 100)));

            Assert.That(JsonConvert.DeserializeObject<APISmartPicksResponse>(@"{""picks"":[]}")!.Picks, Is.Empty);
        }

        [Test]
        public void TestGoalsDeserialization()
        {
            var goals = JsonConvert.DeserializeObject<APISmartPickGoals>(@"{""rank"":12,""ranked_score"":5000,""goals"":[{""rank"":11,""username"":""Someone"",""needed"":120}]}")!;
            Assert.That((goals.Rank, goals.RankedScore), Is.EqualTo(((int?)12, 5000L)));
            Assert.That((goals.Goals.Single().Rank, goals.Goals.Single().Username, goals.Goals.Single().Needed), Is.EqualTo((11, "Someone", 120L)));

            var unranked = JsonConvert.DeserializeObject<APISmartPickGoals>(@"{""rank"":null,""ranked_score"":0,""goals"":[]}")!;
            Assert.That(unranked.Rank, Is.Null);
        }

        [Test]
        public void TestFormatting()
        {
            Assert.That(SmartPicksFormatting.FormatGain(1_240_000), Is.EqualTo(@"+1.24M"));
            Assert.That(SmartPicksFormatting.FormatGain(800_000), Is.EqualTo(@"+0.80M"));
            Assert.That(SmartPicksFormatting.FormatGain(45_200), Is.EqualTo(@"+45.2K"));
            Assert.That(SmartPicksFormatting.FormatGain(500), Is.EqualTo(@"+500"));

            Assert.That(SmartPicksFormatting.FormatLength(89), Is.EqualTo(@"1:29"));
            Assert.That(SmartPicksFormatting.FormatLength(221), Is.EqualTo(@"3:41"));
            Assert.That(SmartPicksFormatting.FormatLength(3665), Is.EqualTo(@"1:01:05"));

            Assert.That(SmartPicksFormatting.FormatBPM(180.0), Is.EqualTo(@"180 BPM"));
            Assert.That(SmartPicksFormatting.FormatBPM(180.5), Is.EqualTo(@"180.5 BPM"));
            Assert.That(SmartPicksFormatting.FormatDifficultyStat(9.3), Is.EqualTo(@"9.3"));
            Assert.That(SmartPicksFormatting.FormatDifficultyStat(9.0), Is.EqualTo(@"9"));
            Assert.That(SmartPicksFormatting.FormatStatus(@"ranked"), Is.EqualTo(@"Ranked"));

            Assert.That(
                SmartPicksFormatting.FormatScoreSummary(1_240_000, 2_480_000, 98.2),
                Is.EqualTo(@"Best 1,240,000 → 2,480,000 at 98.2% FC"));

            Assert.That(
                SmartPicksFormatting.FormatScoreSummary(0, 5_240_000, 97.6),
                Is.EqualTo(@"No best → 5,240,000 at 97.6% FC"));

            Assert.That(SmartPicksFormatting.FormatPicksCount(1), Is.EqualTo(@"1 PICK"));
            Assert.That(SmartPicksFormatting.FormatPicksCount(5), Is.EqualTo(@"5 PICKS"));

            Assert.That(SmartPicksFormatting.FormatGainPerMinute(36_000, 15), Is.EqualTo(@"+0.14M / min"));
            Assert.That(SmartPicksFormatting.FormatGainPerMinute(12_000, 120), Is.EqualTo(@"+6K / min"));
            Assert.That(SmartPicksFormatting.FormatGainPerMinute(12_000, 0), Is.Empty);
            Assert.That(SmartPicksFormatting.FormatTotalGain(new[]
            {
                new APISmartPick { EstimatedGain = 83_000 },
                new APISmartPick { EstimatedGain = 36_000 },
                new APISmartPick { EstimatedGain = 14_900 },
            }), Is.EqualTo(@"up to +0.13M"));
            Assert.That(SmartPicksFormatting.FormatCombo(64, 71), Is.EqualTo(@"64x / 71x"));
            Assert.That(SmartPicksFormatting.FormatCombo(1200, 0), Is.EqualTo(@"1,200x"));
            Assert.That(SmartPicksFormatting.FormatKind(SmartPicksFormatting.KIND_DISCOVER), Is.EqualTo(@"DISCOVER"));
            Assert.That(SmartPicksCategory.Unplayed.ToDisplayLabel().ToString(), Is.EqualTo(@"Discover"));
        }

        [Test]
        public void TestRulesetAndModsHelpers()
        {
            Assert.That(SmartPicksFormatting.GetBaseRulesetShortName(new OsuRuleset().RulesetInfo), Is.EqualTo(@"osu"));
            Assert.That(SmartPicksFormatting.GetBaseRulesetShortName(new TaikoRuleset().RulesetInfo), Is.EqualTo(@"taiko"));
            Assert.That(SmartPicksFormatting.GetBaseRulesetShortName(new CatchRuleset().RulesetInfo), Is.EqualTo(@"fruits"));
            Assert.That(SmartPicksFormatting.GetBaseRulesetShortName(new ManiaRuleset().RulesetInfo), Is.EqualTo(@"mania"));

            Assert.That(SmartPicksFormatting.FormatModsSummary(Enumerable.Empty<Mod>()), Is.EqualTo(@"No Mod"));
            Assert.That(
                SmartPicksFormatting.FormatModsSummary(new Mod[] { new OsuModHardRock(), new OsuModHidden(), new OsuModRelax() }),
                Is.EqualTo(@"HD, HR, RX"));

            var doubleTime = new OsuModDoubleTime();
            doubleTime.SpeedChange.Value = 1.2;
            var difficultyAdjust = new OsuModDifficultyAdjust();
            difficultyAdjust.ApproachRate.Value = 9.5f;
            difficultyAdjust.CircleSize.Value = 3;
            Assert.That(
                SmartPicksFormatting.FormatModsSummary(new Mod[] { doubleTime, new OsuModHidden(), difficultyAdjust }),
                Is.EqualTo(@"DA (custom), DT 1.20x, HD"));
        }
    }
}
