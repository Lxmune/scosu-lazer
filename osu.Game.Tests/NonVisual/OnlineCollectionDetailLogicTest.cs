// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using NUnit.Framework;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Scoring;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapCollections;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>
    /// The non-visual parts of an online collection's detail view: play order, missing-set grouping, stats and their formatting.
    /// </summary>
    [TestFixture]
    public class OnlineCollectionDetailLogicTest
    {
        [Test]
        public void TestSearchOwnCollections()
        {
            Assert.That(new GetMyBeatmapCollectionsRequest(query: "  my maps  ").QueryParameters["q"], Is.EqualTo("my maps"));
            Assert.That(new GetMyBeatmapCollectionsRequest(query: "  ").QueryParameters.ContainsKey("q"), Is.False);
        }

        [Test]
        public void TestCollectionResults()
        {
            var results = new CollectionPlayResults();
            results.Record(map(1), new ScoreInfo { TotalScore = 10, MaxCombo = 900 });
            results.Record(map(1), new ScoreInfo { LegacyTotalScore = 2000000000, Accuracy = 0.9, MaxCombo = 300 });
            results.Record(map(2), new ScoreInfo { TotalScore = 1000000000, Accuracy = 1, MaxCombo = 400 });
            Assert.That(results.Plays.Count, Is.EqualTo(2));
            Assert.That(results.Total, Is.EqualTo(3000000000L));
            Assert.That(results.Accuracy, Is.EqualTo(0.95).Within(0.000001));
            Assert.That(results.BestCombo, Is.EqualTo(400));
        }

        private static APIBeatmapCollectionBeatmap map(long id, long set = 0, double stars = 5, double bpm = 0, int length = 0) => new APIBeatmapCollectionBeatmap
        {
            Id = id,
            BeatmapSetId = set == 0 ? id * 10 : set,
            Title = $"Title {id}",
            Artist = "Artist",
            Difficulty = "Hard",
            Stars = stars,
            Bpm = bpm,
            LengthSeconds = length,
            Ruleset = "osu",
        };

        [Test]
        public void TestSequentialQueueSkipsMissingAndFinishes()
        {
            var installed = new HashSet<long> { 1, 3, 4 };
            var queue = new OnlineCollectionPlayQueue("c", new[] { map(1), map(2), map(3), map(5), map(4) }, OnlineCollectionPlayOrder.Sequential);

            Assert.That(queue.Advance(installed.Contains)?.Id, Is.EqualTo(1));
            Assert.That(queue.Position, Is.EqualTo(1));
            Assert.That(queue.PeekNext(installed.Contains)?.Id, Is.EqualTo(3), "peek skips missing without consuming");
            Assert.That(queue.Skipped, Is.Empty, "peeking doesn't count skips");

            Assert.That(queue.Advance(installed.Contains)?.Id, Is.EqualTo(3));
            Assert.That(queue.Skipped.Select(b => b.Id), Is.EqualTo(new long[] { 2 }));

            Assert.That(queue.Advance(installed.Contains)?.Id, Is.EqualTo(4));
            Assert.That(queue.Skipped.Select(b => b.Id), Is.EqualTo(new long[] { 2, 5 }));

            Assert.That(queue.Advance(installed.Contains), Is.Null);
            Assert.That(queue.IsFinished, Is.True);
            Assert.That(queue.PlayedCount, Is.EqualTo(3));
            Assert.That(queue.Advance(installed.Contains), Is.Null, "stays finished");
        }

        [Test]
        public void TestMapInstalledMidSessionStillPlays()
        {
            var installed = new HashSet<long> { 1 };
            var queue = new OnlineCollectionPlayQueue("c", new[] { map(1), map(2) }, OnlineCollectionPlayOrder.Sequential);

            Assert.That(queue.Advance(installed.Contains)?.Id, Is.EqualTo(1));

            // map 2 finished downloading while map 1 was being played.
            installed.Add(2);
            Assert.That(queue.Advance(installed.Contains)?.Id, Is.EqualTo(2));
            Assert.That(queue.Skipped, Is.Empty);
        }

        [Test]
        public void TestShuffleIsPermutationAndDeterministicPerSeed()
        {
            var maps = Enumerable.Range(1, 20).Select(i => map(i)).ToArray();

            var a = new OnlineCollectionPlayQueue("c", maps, OnlineCollectionPlayOrder.Shuffle, new Random(42));
            var b = new OnlineCollectionPlayQueue("c", maps, OnlineCollectionPlayOrder.Shuffle, new Random(42));

            Assert.That(a.Items.Select(m => m.Id), Is.EquivalentTo(maps.Select(m => m.Id)));
            Assert.That(a.Items.Select(m => m.Id), Is.EqualTo(b.Items.Select(m => m.Id)));
            Assert.That(a.Items.Select(m => m.Id), Is.Not.EqualTo(maps.Select(m => m.Id)), "20 maps should not come out in the original order");

            var played = new List<long>();
            while (a.Advance(_ => true) is APIBeatmapCollectionBeatmap next)
                played.Add(next.Id);

            Assert.That(played, Is.EquivalentTo(maps.Select(m => m.Id)), "every map exactly once");
        }

        [Test]
        public void TestDuplicateAndInvalidIdsIgnored()
        {
            var queue = new OnlineCollectionPlayQueue("c", new[] { map(1), map(1), map(0), map(2) }, OnlineCollectionPlayOrder.Sequential);
            Assert.That(queue.Items.Select(m => m.Id), Is.EqualTo(new long[] { 1, 2 }));
        }

        [Test]
        public void TestUnplayableCountsAsSkipped()
        {
            var queue = new OnlineCollectionPlayQueue("c", new[] { map(1), map(2) }, OnlineCollectionPlayOrder.Sequential);

            queue.Advance(_ => true);
            queue.MarkCurrentUnplayable();

            Assert.That(queue.PlayedCount, Is.Zero);
            Assert.That(queue.Skipped.Select(m => m.Id), Is.EqualTo(new long[] { 1 }));
            Assert.That(queue.Advance(_ => true)?.Id, Is.EqualTo(2));
        }

        [Test]
        public void TestMissingSetsAreDeduplicated()
        {
            var maps = new[]
            {
                map(1, set: 100),
                map(2, set: 100),
                map(3, set: 200),
                map(4, set: 300),
                map(5, set: 100),
            };

            var installed = new HashSet<long> { 4, 5 };
            var missing = OnlineCollectionDownloadQueue.FindMissingSets(maps, installed.Contains);

            Assert.That(missing.Select(m => m.SetId), Is.EqualTo(new long[] { 100, 200 }));
            Assert.That(missing[0].Beatmaps.Select(b => b.Id), Is.EqualTo(new long[] { 1, 2 }));
        }

        [Test]
        public void TestStatsFromBeatmaps()
        {
            var detail = new APIBeatmapCollectionDetail
            {
                // Server aggregates are stale on purpose: local beatmaps win.
                AverageStars = 1,
                MinBpm = 1,
                MaxBpm = 1,
                DurationSeconds = 1,
                Beatmaps = new List<APIBeatmapCollectionBeatmap>
                {
                    map(1, stars: 4, bpm: 170, length: 120),
                    map(2, stars: 6, bpm: 222.5, length: 200),
                    map(3, stars: 5, bpm: 0, length: 0),
                },
            };

            var stats = OnlineCollectionStats.From(detail);

            Assert.That(stats.AverageStars, Is.EqualTo(5).Within(0.0001));
            Assert.That(stats.MinBpm, Is.EqualTo(170));
            Assert.That(stats.MaxBpm, Is.EqualTo(222.5));
            Assert.That(stats.DurationSeconds, Is.EqualTo(320));
        }

        [Test]
        public void TestStatsFallBackToServerAggregates()
        {
            var empty = new APIBeatmapCollectionDetail { AverageStars = 0, MinBpm = 0, MaxBpm = 0, DurationSeconds = 0 };
            Assert.That(OnlineCollectionStats.From(empty), Is.EqualTo(new OnlineCollectionStats(0, 0, 0, 0)));

            // Older server: beatmaps without bpm/length; collection-level aggregates are used for those.
            var old = new APIBeatmapCollectionDetail
            {
                MinBpm = 150,
                MaxBpm = 180,
                DurationSeconds = 400,
                Beatmaps = new List<APIBeatmapCollectionBeatmap> { map(1, stars: 3) },
            };

            var stats = OnlineCollectionStats.From(old);
            Assert.That(stats.MinBpm, Is.EqualTo(150));
            Assert.That(stats.MaxBpm, Is.EqualTo(180));
            Assert.That(stats.DurationSeconds, Is.EqualTo(400));
            Assert.That(stats.AverageStars, Is.EqualTo(3));
        }

        [TestCase(0, 0, "–")]
        [TestCase(180, 180, "180")]
        [TestCase(170.4, 222.6, "170–223")]
        [TestCase(0, 190, "190")]
        public void TestFormatBpm(double min, double max, string expected)
            => Assert.That(OnlineCollectionDetailStrings.FormatBpmRange(min, max), Is.EqualTo(expected));

        [TestCase(0, "–")]
        [TestCase(59, "0:59")]
        [TestCase(187, "3:07")]
        [TestCase(3735, "1:02:15")]
        public void TestFormatDuration(int seconds, string expected)
            => Assert.That(OnlineCollectionDetailStrings.FormatDuration(seconds), Is.EqualTo(expected));

        [TestCase(0, "–")]
        [TestCase(6.416, "6.42")]
        public void TestFormatStars(double stars, string expected)
            => Assert.That(OnlineCollectionDetailStrings.FormatStars(stars), Is.EqualTo(expected));

        [Test]
        public void TestStatsApplyToUpdatesSummaryAndResetsWhenEmpty()
        {
            var detail = new APIBeatmapCollectionDetail
            {
                AverageStars = 5.95,
                MinBpm = 176,
                MaxBpm = 176,
                DurationSeconds = 350,
                Beatmaps = new List<APIBeatmapCollectionBeatmap>
                {
                    map(1, stars: 5.95, bpm: 176, length: 350),
                },
            };

            // Add a second difficulty -> summary fields update to match both maps.
            detail.Beatmaps.Add(map(2, stars: 1.50, bpm: 176, length: 85));
            OnlineCollectionStats.ApplyTo(detail);

            Assert.That(detail.AverageStars, Is.EqualTo(3.725).Within(0.0001));
            Assert.That(detail.MinBpm, Is.EqualTo(176));
            Assert.That(detail.MaxBpm, Is.EqualTo(176));
            Assert.That(detail.DurationSeconds, Is.EqualTo(435));

            // Remove all difficulties -> summary fields reset to zero rather than staying stale.
            detail.Beatmaps.Clear();
            OnlineCollectionStats.ApplyTo(detail);

            Assert.That(detail.AverageStars, Is.Zero);
            Assert.That(detail.MinBpm, Is.Zero);
            Assert.That(detail.MaxBpm, Is.Zero);
            Assert.That(detail.DurationSeconds, Is.Zero);
        }

        [Test]
        public void TestDescribeActionErrorDistinguishesTemporaryFromPermanentAndStaysSafe()
        {
            var inner = new InvalidOperationException("internal");

            // Temporary upstream unavailability (502 / 503 / 504) must NOT claim beatmap not found.
            foreach (var status in new[] { HttpStatusCode.BadGateway, HttpStatusCode.ServiceUnavailable, HttpStatusCode.GatewayTimeout })
            {
                var msg = OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("could not reach the osu! API", inner, status));
                Assert.That(msg, Is.EqualTo(OnlineBeatmapCollectionStrings.ActionUpstreamUnavailable));
            }

            // Confirmed missing beatmap (404) vs missing collection (404).
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("beatmap not found", inner, HttpStatusCode.NotFound)),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionBeatmapNotFound));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("collection not found", inner, HttpStatusCode.NotFound)),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionCollectionNotFound));

            // Rate limits, forbidden, bad request pass clean safe server messages or fallbacks.
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("you are creating collections too fast; wait a moment", inner, HttpStatusCode.TooManyRequests)).ToString(),
                Is.EqualTo("you are creating collections too fast; wait a moment"));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException(string.Empty, inner, HttpStatusCode.TooManyRequests)),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionRateLimited));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("your account is restricted", inner, HttpStatusCode.Forbidden)).ToString(),
                Is.EqualTo("your account is restricted"));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("a collection can hold at most 500 difficulties", inner, HttpStatusCode.BadRequest)).ToString(),
                Is.EqualTo("a collection can hold at most 500 difficulties"));

            // Internal server errors and unsafe/HTML/URL payloads never leak.
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("sqlx error: relation missing", inner, HttpStatusCode.InternalServerError)),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionServerError));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("<html>502</html>", inner, HttpStatusCode.BadRequest)),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionFailed));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("see https://internal.local/debug", inner, HttpStatusCode.Forbidden)),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionForbidden));

            // Auth, conflict, network, and generic failures.
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("unauthorized", inner, HttpStatusCode.Unauthorized)),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionUnauthorized));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new APIException("stale", inner, HttpStatusCode.Conflict)),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionConflict));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new HttpRequestException("connection refused")),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionNetworkError));
            Assert.That(
                OnlineBeatmapCollectionStrings.DescribeActionError(new InvalidOperationException("secret details")),
                Is.EqualTo(OnlineBeatmapCollectionStrings.ActionFailed));
        }
    }
}
