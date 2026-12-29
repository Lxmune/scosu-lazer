// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapCollections;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class OnlineCollectionNextLogicTest
    {
        private static APIBeatmapCollectionBeatmap makeMap(
            long id,
            long setId = 0,
            string title = "Song",
            string artist = "Artist",
            string mapper = "Mapper",
            string difficulty = "Insane",
            double stars = 5.5,
            double bpm = 180,
            int length = 150,
            string ruleset = "osu",
            string status = "ranked") => new APIBeatmapCollectionBeatmap
        {
            Id = id,
            BeatmapSetId = setId == 0 ? id * 10 : setId,
            Title = title,
            Artist = artist,
            Mapper = mapper,
            Difficulty = difficulty,
            Stars = stars,
            Bpm = bpm,
            LengthSeconds = length,
            Ruleset = ruleset,
            Status = status,
        };

        [Test]
        public void TestAdditiveSummaryAndBeatmapDeserialisation()
        {
            const string json = @"{
                ""id"": 77,
                ""owner_id"": 4,
                ""owner_name"": ""curator"",
                ""name"": ""Stream Essentials"",
                ""description"": ""180-210 BPM stamina"",
                ""is_public"": true,
                ""beatmap_count"": 2,
                ""cover_beatmapset_id"": 101,
                ""revision"": 12,
                ""tags"": [{ ""category"": ""skill"", ""value"": ""stream"" }, { ""category"": ""purpose"", ""value"": ""warmup"" }],
                ""cover_mode"": ""custom"",
                ""custom_cover_url"": ""https://scosu.test/covers/abc.jpg"",
                ""accent_colour"": ""#a58cff"",
                ""art_beatmapset_ids"": [101, 202],
                ""is_subscribed"": true,
                ""unseen_changes"": 3,
                ""subscriber_count"": 19,
                ""beatmaps"": [
                    { ""id"": 1, ""beatmapset_id"": 101, ""title"": ""T1"", ""artist"": ""A1"", ""difficulty"": ""D1"", ""stars"": 5.4, ""ruleset"": ""osu"", ""bpm"": 190, ""length_seconds"": 210, ""checksum"": ""0123456789abcdef0123456789abcdef"", ""mapper"": ""M1"", ""status"": ""ranked"" }
                ]
            }";

            var detail = JsonConvert.DeserializeObject<APIBeatmapCollectionDetail>(json)!;
            Assert.That(detail.Revision, Is.EqualTo(12));
            Assert.That(detail.Tags, Has.Count.EqualTo(2));
            Assert.That(detail.Tags[0].Key, Is.EqualTo("skill:stream"));
            Assert.That(detail.CoverMode, Is.EqualTo("custom"));
            Assert.That(detail.AccentColour, Is.EqualTo("#a58cff"));
            Assert.That(detail.ArtBeatmapSetIds, Is.EqualTo(new long[] { 101, 202 }));
            Assert.That(detail.IsSubscribed, Is.True);
            Assert.That(detail.UnseenChanges, Is.EqualTo(3));
            Assert.That(detail.SubscriberCount, Is.EqualTo(19));

            var map = detail.Beatmaps.Single();
            Assert.That(map.Checksum, Is.EqualTo("0123456789abcdef0123456789abcdef"));
            Assert.That(map.Mapper, Is.EqualTo("M1"));
            Assert.That(map.Status, Is.EqualTo("ranked"));

            var summary = detail.CopySummary();
            Assert.That(summary.Revision, Is.EqualTo(12));
            Assert.That(summary.Tags, Has.Count.EqualTo(2));
            Assert.That(summary.AccentColour, Is.EqualTo("#a58cff"));
            Assert.That(summary.IsSubscribed, Is.True);
            Assert.That(summary.UnseenChanges, Is.EqualTo(3));
            Assert.That(summary.SubscriberCount, Is.EqualTo(19));
        }

        [Test]
        public void TestTagAndAccentValidation()
        {
            Assert.That(APIBeatmapCollection.IsValidAccentColour("#a58cff"), Is.True);
            Assert.That(APIBeatmapCollection.IsValidAccentColour("#81F5D0"), Is.True);
            Assert.That(APIBeatmapCollection.IsValidAccentColour("a58cff"), Is.False);
            Assert.That(APIBeatmapCollection.IsValidAccentColour("#12345"), Is.False);
            Assert.That(APIBeatmapCollection.IsValidAccentColour("#zzzzzz"), Is.False);

            var validTag = new APIBeatmapCollectionTag("SKILL", "Long Stream!");
            Assert.That(validTag.Category, Is.EqualTo("skill"));
            Assert.That(validTag.Value, Is.EqualTo("long stream"));
            Assert.That(APIBeatmapCollection.IsValidTag(validTag), Is.True);

            string formatted = APIBeatmapCollection.FormatTagQuery(new[]
            {
                new APIBeatmapCollectionTag("skill", "stream"),
                new APIBeatmapCollectionTag("skill", "stream"),
                new APIBeatmapCollectionTag("purpose", "warmup"),
            });
            Assert.That(formatted, Is.EqualTo("skill:stream,purpose:warmup"));
        }

        [Test]
        public void TestNextRequestQueryParamsAndBodies()
        {
            var search = new SearchBeatmapCollectionsRequest(
                "tech",
                page: 2,
                sort: BeatmapCollectionSort.Popular,
                ruleset: "osu",
                minStars: 5,
                maxStars: 7,
                tags: new[] { new APIBeatmapCollectionTag("skill", "tech") });

            Assert.That(search.QueryParameters["q"], Is.EqualTo("tech"));
            Assert.That(search.QueryParameters["tags"], Is.EqualTo("skill:tech"));

            var beatmapsReq = new GetBeatmapCollectionBeatmapsRequest(42, new APIBeatmapCollectionFilterValues
            {
                Query = "camellia",
                Ruleset = "osu",
                Status = "ranked,loved",
                MinStars = 5.5,
                MaxStars = 7.5,
                MinBpm = 180,
                MaxBpm = 220,
                MinLength = 90,
                MaxLength = 300,
                State = "not_fc",
                Variant = "vanilla",
            });
            Assert.That(beatmapsReq.QueryParameters["q"], Is.EqualTo("camellia"));
            Assert.That(beatmapsReq.QueryParameters["status"], Is.EqualTo("ranked,loved"));
            Assert.That(beatmapsReq.QueryParameters["state"], Is.EqualTo("not_fc"));

            var updateReq = new UpdateBeatmapCollectionRequest(
                42,
                "Updated",
                "Desc",
                true,
                coverBeatmapSetId: 100,
                accentColour: "#81f5d0",
                expectedRevision: 5);
            var updateJson = JObject.Parse(updateReq.Body);
            Assert.That(updateJson["cover_beatmapset_id"]?.Value<long>(), Is.EqualTo(100));
            Assert.That(updateJson["accent_colour"]?.Value<string>(), Is.EqualTo("#81f5d0"));
            Assert.That(updateJson["expected_revision"]?.Value<int>(), Is.EqualTo(5));
            Assert.That(updateJson.ContainsKey("tags"), Is.False, "the server picks the tags");

            var potentialReq = new GetBeatmapCollectionPotentialRequest(42, "osu", "HD,HR", "gain_per_minute", 30);
            Assert.That(potentialReq.QueryParameters["mods"], Is.EqualTo("HD,HR"));
            Assert.That(potentialReq.QueryParameters["offset"], Is.EqualTo("30"));

            var lbReq = new GetBeatmapCollectionLeaderboardRequest(42, "fc", "osu", "vanilla", "friends", "HD,DT", "week", "2026-W50", 2);
            Assert.That(lbReq.QueryParameters["metric"], Is.EqualTo("fc"));
            Assert.That(lbReq.QueryParameters["scope"], Is.EqualTo("friends"));
            Assert.That(lbReq.QueryParameters["period"], Is.EqualTo("week"));
            Assert.That(lbReq.QueryParameters["week"], Is.EqualTo("2026-W50"));
        }

        [Test]
        public void TestFilterEngineMatchesAllDimensions()
        {
            var mapA = makeMap(1, title: "Freedom Dive", artist: "xi", mapper: "Nakagawa-Kanon", stars: 7.65, bpm: 222, length: 250, ruleset: "osu", status: "ranked");
            var mapB = makeMap(2, title: "Harumachi Clover", artist: "Hanasaka", mapper: "Sotarks", stars: 4.2, bpm: 175, length: 35, ruleset: "osu", status: "loved");

            var progressA = new APIBeatmapCollectionBeatmapProgress { BeatmapId = 1, Played = true, Passed = true, FullCombo = false };
            var progressB = new APIBeatmapCollectionBeatmapProgress { BeatmapId = 2, Played = true, Passed = true, FullCombo = true };

            var filter = new OnlineCollectionFilterState
            {
                Query = "nakagawa",
                MinStars = 7,
                MaxStars = 8,
                MinBpm = 200,
                MinLength = 120,
                Status = "ranked",
                Ruleset = "osu",
                InstalledFilter = CollectionInstalledFilter.InstalledOnly,
                State = "not_fc",
            };

            Assert.That(OnlineCollectionFilterEngine.Matches(mapA, filter, isInstalled: true, progressA), Is.True);
            Assert.That(OnlineCollectionFilterEngine.Matches(mapA, filter, isInstalled: false, progressA), Is.False);
            Assert.That(OnlineCollectionFilterEngine.Matches(mapB, filter, isInstalled: true, progressB), Is.False);
        }

        [Test]
        public void TestRecommendNextMapPriority()
        {
            var maps = new[] { makeMap(1, title: "Map 1"), makeMap(2, title: "Map 2"), makeMap(3, title: "Map 3") };
            var installed = new HashSet<long> { 2, 3 };

            var progress = new APIBeatmapCollectionProgress
            {
                Total = 3,
                Passed = 1,
                Continue = new List<long> { 1, 2 },
            };

            var potential = new APIBeatmapCollectionPotential
            {
                Items = new List<APIBeatmapCollectionPotentialItem>
                {
                    new APIBeatmapCollectionPotentialItem { BeatmapId = 3, Kind = "near_fc", Gain = 850_000, GainPerMinute = 320_000 },
                },
            };

            // 1. Smart Pick wins when installed and gain > 0.
            var pick1 = OnlineCollectionFilterEngine.RecommendNextMap(maps, installed, progress, potential);
            Assert.That(pick1, Is.Not.Null);
            Assert.That(pick1!.Value.Beatmap.Id, Is.EqualTo(3));
            Assert.That(pick1.Value.Reason, Is.EqualTo("Near FC"));
            Assert.That(pick1.Value.ExpectedGain, Is.EqualTo(850_000));
            Assert.That(pick1.Value.IsSmartPick, Is.True);

            // 2. Without Smart Picks, Continue picks first installed unfinished map (id 2, skipping missing id 1).
            var pick2 = OnlineCollectionFilterEngine.RecommendNextMap(maps, installed, progress, potential: null);
            Assert.That(pick2, Is.Not.Null);
            Assert.That(pick2!.Value.Beatmap.Id, Is.EqualTo(2));
            Assert.That(pick2.Value.Reason, Is.EqualTo("Next unfinished map"));
            Assert.That(pick2.Value.IsInstalled, Is.True);

            // 3. With nothing installed, recommends installing first map.
            var pick3 = OnlineCollectionFilterEngine.RecommendNextMap(maps, new HashSet<long>(), progress: null, potential: null);
            Assert.That(pick3, Is.Not.Null);
            Assert.That(pick3!.Value.Beatmap.Id, Is.EqualTo(1));
            Assert.That(pick3.Value.IsInstalled, Is.False);
            Assert.That(pick3.Value.Reason, Is.EqualTo("Install to start playing"));
        }

        [Test]
        public void TestLocalDistributionAnd500MapStatsNeverFabricatesDownloadSize()
        {
            var detail = new APIBeatmapCollectionDetail
            {
                Id = 99,
                Name = "500 Map Stress Test",
                BeatmapCount = 500,
                Beatmaps = Enumerable.Range(1, 500)
                                     .Select(i => makeMap(
                                         i,
                                         setId: (i - 1) / 2 + 1,
                                         stars: 2.0 + (i % 80) * 0.1,
                                         bpm: 120 + (i % 10) * 15,
                                         length: 60 + (i % 200)))
                                     .ToList(),
            };

            var stats = OnlineCollectionStats.BuildLocalDistribution(detail);

            Assert.That(stats.BeatmapCount, Is.EqualTo(500));
            Assert.That(stats.BeatmapSetCount, Is.EqualTo(250));
            Assert.That(stats.Stars, Is.Not.Null);
            Assert.That(stats.Stars!.Min, Is.EqualTo(2.0).Within(0.01));
            Assert.That(stats.Stars.Max, Is.EqualTo(9.9).Within(0.01));
            Assert.That(stats.Stars.Buckets.Sum(b => b.Count), Is.EqualTo(500));
            Assert.That(stats.Bpm, Is.Not.Null);
            Assert.That(stats.Bpm!.Buckets.Sum(b => b.Count), Is.EqualTo(500));
            Assert.That(stats.Download?.Available, Is.False);
            Assert.That(OnlineCollectionFilterEngine.FormatDownloadEstimate(stats.Download), Is.EqualTo("Unknown"));
        }

        [Test]
        public void TestAccentPaletteKeepsUnknownColours()
        {
            Assert.That(OnlineCollectionAccentPalette.For(null), Is.EqualTo(OnlineCollectionAccentPalette.NONE));
            Assert.That(OnlineCollectionAccentPalette.For("").Name.ToString(), Is.EqualTo("None"));
            Assert.That(OnlineCollectionAccentPalette.For("#FF66AA").Name.ToString(), Is.EqualTo("Rose"));
            Assert.That(OnlineCollectionAccentPalette.For("#010203").Name.ToString(), Is.EqualTo("Custom (#010203)"));
            Assert.That(OnlineCollectionAccentPalette.For("#010203").Hex, Is.EqualTo("#010203"));
            Assert.That(OnlineCollectionAccentPalette.For("#010203"), Is.EqualTo(OnlineCollectionAccentPalette.For("#010203")));

            Assert.That(OnlineCollectionAccentPalette.OptionsFor("#6699ff"), Has.Count.EqualTo(10));
            Assert.That(OnlineCollectionAccentPalette.OptionsFor("#010203"), Has.Count.EqualTo(11));
            Assert.That(OnlineCollectionAccentPalette.COLOURS.All(c => APIBeatmapCollection.IsValidAccentColour(c.Hex)), Is.True);
        }

        [TestCase("near_fc", 1, null, "1 miss away from an FC at 98.5%")]
        [TestCase("near_fc", 3, null, "3 misses away from an FC at 98.5%")]
        [TestCase("near_fc", null, null, "Close to an FC at 98.5%")]
        [TestCase("unplayed", null, "assumed", "Not played yet: aim for a 98.5% FC")]
        [TestCase("improve", null, "own_best", "An FC at your best 98.5% beats your score")]
        [TestCase("improve", null, "recent_median", "An FC at your usual 98.5% beats your score")]
        [TestCase("improve", null, "assumed", "An FC at an assumed 98.5% beats your score")]
        [TestCase("something_new", null, null, "Worth a 98.5% FC")]
        public void TestSmartPickReasonIsPlain(string kind, int? breaks, string? source, string expected)
        {
            var item = new APIBeatmapCollectionPotentialItem { Kind = kind, Breaks = breaks, AccuracySource = source, TargetAccuracy = 98.5 };

            Assert.That(OnlineCollectionSmartPicksPanel.DescribeReason(item), Is.EqualTo(expected));
        }

        [Test]
        public void TestPotentialWireDeserialisationNullableFieldsAndMultiPageOrdering()
        {
            // Exact Rust server wire JSON shape (contract.md STABLE v1): mods is array ["HD","DT"], nullable length_seconds & gain_per_minute.
            const string page1Json = @"{
                ""revision"": 7,
                ""ruleset"": ""osu"",
                ""mods"": [""HD"", ""DT""],
                ""total_candidates"": 45,
                ""evaluated"": 30,
                ""next_offset"": 30,
                ""unavailable"": 3,
                ""cold_start"": false,
                ""passes"": 120,
                ""assumed_accuracy"": 98.4,
                ""star_range"": [5.0, 6.8],
                ""items"": [
                    { ""beatmap_id"": 101, ""beatmapset_id"": 10, ""title"": ""Unknown Len"", ""artist"": ""A"", ""difficulty"": ""D"", ""kind"": ""unplayed"", ""current_score"": 0, ""target_score"": 18000000, ""gain"": 18000000, ""value"": 18000000, ""gain_per_minute"": null, ""target_accuracy"": 98.4, ""accuracy_source"": ""recent_median"", ""stars"": 6.1, ""length_seconds"": null, ""achievability"": ""within_range"", ""breaks"": null },
                    { ""beatmap_id"": 102, ""beatmapset_id"": 11, ""title"": ""Above Range High"", ""artist"": ""B"", ""difficulty"": ""D"", ""kind"": ""improve"", ""current_score"": 5000000, ""target_score"": 25000000, ""gain"": 20000000, ""value"": 25000000, ""gain_per_minute"": 9000000, ""target_accuracy"": 98.4, ""accuracy_source"": ""recent_median"", ""stars"": 8.2, ""length_seconds"": 133, ""achievability"": ""above_range"", ""breaks"": 2 }
                ]
            }";

            const string page2Json = @"{
                ""revision"": 7,
                ""ruleset"": ""osu"",
                ""mods"": [""HD"", ""DT""],
                ""total_candidates"": 45,
                ""evaluated"": 15,
                ""next_offset"": null,
                ""unavailable"": 3,
                ""cold_start"": false,
                ""passes"": 120,
                ""assumed_accuracy"": 98.4,
                ""star_range"": [5.0, 6.8],
                ""items"": [
                    { ""beatmap_id"": 103, ""beatmapset_id"": 12, ""title"": ""Within Range Fast"", ""artist"": ""C"", ""difficulty"": ""D"", ""kind"": ""near_fc"", ""current_score"": 10000000, ""target_score"": 16000000, ""gain"": 6000000, ""value"": 16000000, ""gain_per_minute"": 3200000, ""target_accuracy"": 99.1, ""accuracy_source"": ""own_best"", ""stars"": 6.3, ""length_seconds"": 112, ""achievability"": ""within_range"", ""breaks"": 1 }
                ]
            }";

            var p1 = JsonConvert.DeserializeObject<APIBeatmapCollectionPotential>(page1Json)!;
            var p2 = JsonConvert.DeserializeObject<APIBeatmapCollectionPotential>(page2Json)!;

            Assert.That(p1.Mods, Is.EqualTo(new[] { "HD", "DT" }));
            Assert.That(OnlineCollectionFilterEngine.FormatPotentialMods(p1.Mods), Is.EqualTo("HD,DT"));
            Assert.That(OnlineCollectionFilterEngine.FormatPotentialMods(new List<string>()), Is.EqualTo("NM"));

            Assert.That(p1.Items[0].LengthSeconds, Is.Null);
            Assert.That(p1.Items[0].GainPerMinute, Is.Null);
            Assert.That(p1.Items[0].Value, Is.EqualTo(18_000_000));

            // Merged cross-page sorting: within_range with known gain_per_minute (103) -> within_range with null gain_per_minute (101) -> above_range (102).
            var merged = p1.Items.Concat(p2.Items).ToList();
            var sortedByRate = OnlineCollectionFilterEngine.SortPotentialItems(merged, "gain_per_minute");
            Assert.That(sortedByRate.Select(i => i.BeatmapId), Is.EqualTo(new long[] { 103, 101, 102 }));

            // By total gain: within_range highest gain (101) -> within_range (103) -> above_range (102).
            var sortedByGain = OnlineCollectionFilterEngine.SortPotentialItems(merged, "gain");
            Assert.That(sortedByGain.Select(i => i.BeatmapId), Is.EqualTo(new long[] { 101, 103, 102 }));
        }
    }
}
