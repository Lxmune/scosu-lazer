// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Collections.Sync;
using osu.Game.Database;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Leaderboards;
using osu.Game.Online.Solo;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Scoring;
using osu.Game.Screens.Play.Leaderboards;
using osu.Game.Screens.Select;
using osu.Game.Tests.Visual;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public partial class ClientAntiSpamTest
    {
        [Test]
        public void TestBackoffClassificationAndRetryAfterParsing()
        {
            var now = new DateTimeOffset(2026, 12, 16, 13, 0, 0, TimeSpan.Zero);

            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(HttpStatusCode.TooManyRequests), Is.True);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(HttpStatusCode.BadGateway), Is.True);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(HttpStatusCode.ServiceUnavailable), Is.True);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(HttpStatusCode.GatewayTimeout), Is.True);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure((HttpStatusCode)530), Is.True);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(null, new WebException(@"530")), Is.True);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(null, new WebException(@"TooManyRequests")), Is.True);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(null, new APIException(@"upstream", null, HttpStatusCode.BadGateway)), Is.True);

            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(HttpStatusCode.OK), Is.False);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(HttpStatusCode.BadRequest), Is.False);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(HttpStatusCode.Unauthorized), Is.False);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(HttpStatusCode.NotFound), Is.False);
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(null, new OperationCanceledException()), Is.False);

            Assert.That(APIRequestBackoff.TryParseRetryAfter(@"17", now), Is.EqualTo(TimeSpan.FromSeconds(17)));
            Assert.That(APIRequestBackoff.TryParseRetryAfter(@"999", now), Is.EqualTo(APIRequestBackoff.MaxRetryAfter));
            Assert.That(APIRequestBackoff.TryParseRetryAfter(@"Wed, 16 Dec 2026 13:00:25 GMT", now), Is.EqualTo(TimeSpan.FromSeconds(25)));
            Assert.That(APIRequestBackoff.TryParseRetryAfter(@"invalid", now), Is.Null);

            Assert.That(APIRequestBackoff.ComputeDelay(1), Is.EqualTo(TimeSpan.FromSeconds(5)));
            Assert.That(APIRequestBackoff.ComputeDelay(2), Is.EqualTo(TimeSpan.FromSeconds(10)));
            Assert.That(APIRequestBackoff.ComputeDelay(3), Is.EqualTo(TimeSpan.FromSeconds(20)));
            Assert.That(APIRequestBackoff.ComputeDelay(4), Is.EqualTo(TimeSpan.FromSeconds(40)));
            Assert.That(APIRequestBackoff.ComputeDelay(5), Is.EqualTo(TimeSpan.FromSeconds(60)));
            Assert.That(APIRequestBackoff.ComputeDelay(1, TimeSpan.FromSeconds(25)), Is.EqualTo(TimeSpan.FromSeconds(25)));
            Assert.That(APIRequestBackoff.ComputeDelay(1, TimeSpan.FromSeconds(500)), Is.EqualTo(APIRequestBackoff.MaxRetryAfter));
        }

        [Test]
        public void TestScopedCooldownTrackerBoundsAndFakeClock()
        {
            var now = new DateTimeOffset(2026, 12, 16, 13, 0, 0, TimeSpan.Zero);
            var tracker = new ScopedCooldownTracker<string>(() => now, maxEntries: 2);

            var delay1 = tracker.RecordFailure(@"k1", HttpStatusCode.BadGateway);
            Assert.That(delay1, Is.EqualTo(TimeSpan.FromSeconds(5)));
            Assert.That(tracker.IsInCooldown(@"k1", out var remaining), Is.True);
            Assert.That(remaining, Is.EqualTo(TimeSpan.FromSeconds(5)));
            Assert.That(tracker.IsInCooldown(@"k2", out _), Is.False);

            // 429 with Retry-After applies across keys in the same scope.
            var delay2 = tracker.RecordFailure(@"k2", HttpStatusCode.TooManyRequests, TimeSpan.FromSeconds(15));
            Assert.That(delay2, Is.EqualTo(TimeSpan.FromSeconds(15)));
            Assert.That(tracker.IsInCooldown(@"k3", out var globalRem), Is.True);
            Assert.That(globalRem, Is.EqualTo(TimeSpan.FromSeconds(15)));

            // Bounded eviction does not throw when exceeding maxEntries.
            now = now.AddSeconds(1);
            tracker.RecordFailure(@"k3", HttpStatusCode.BadGateway);
            Assert.That(tracker.IsInCooldown(@"k3", out _), Is.True);

            // Advancing fake clock clears cooldowns cleanly.
            now = now.AddSeconds(20);
            Assert.That(tracker.IsInCooldown(@"k1", out _), Is.False);
            Assert.That(tracker.IsInCooldown(@"k2", out _), Is.False);
            Assert.That(tracker.IsInCooldown(@"k3", out _), Is.False);
        }

        [Test]
        public void TestAnotherRequestSucceedingDoesNotLiftARateLimit()
        {
            var now = new DateTimeOffset(2026, 12, 16, 13, 0, 0, TimeSpan.Zero);
            var tracker = new ScopedCooldownTracker<string>(() => now);

            tracker.RecordFailure(@"limited", HttpStatusCode.TooManyRequests, TimeSpan.FromSeconds(30));

            // Answered late: sent before the limit was hit.
            tracker.RecordSuccess(@"other");
            Assert.That(tracker.IsInCooldown(@"other", out var remaining), Is.True);
            Assert.That(remaining, Is.EqualTo(TimeSpan.FromSeconds(30)));

            tracker.RecordSuccess(@"limited");
            Assert.That(tracker.IsInCooldown(@"other", out _), Is.False);
            Assert.That(tracker.IsInCooldown(@"limited", out _), Is.False);
        }

        [TestCase("Unable to connect to 10.0.0.1:50429", false)]
        [TestCase("Connection refused (127.0.0.1:530)", false)]
        [TestCase("No route to 192.168.0.503", false)]
        [TestCase("The remote server returned an error: (429) Too Many Requests.", true)]
        [TestCase("HTTP 503.", true)]
        public void TestOnlyStandaloneStatusCodesAreRecognised(string message, bool expected)
            => Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(null, new WebException(message)), Is.EqualTo(expected));

        [Test]
        public void TestEmptyCoverImageFailsInsteadOfSayingNothing()
        {
            using var server = new LoopbackHttpServer(_ => (200, @"OK", new Dictionary<string, string>(), string.Empty));
            var api = new LoopbackAPIProvider(server.BaseUrl);

            var request = new LoopbackCoverRequest(1);
            api.Perform(request);

            Assert.That(request.CompletionState, Is.EqualTo(APIRequestCompletionState.Failed));
        }

        private sealed class LoopbackCoverRequest : GetBeatmapCollectionCoverRequest
        {
            public LoopbackCoverRequest(long collectionId)
                : base(collectionId)
            {
            }

            protected override osu.Framework.IO.Network.WebRequest CreateWebRequest()
            {
                var req = base.CreateWebRequest();
                req.AllowInsecureRequests = true;
                return req;
            }
        }

        [Test]
        public void TestLoopbackHttp429RetryAfter502AndRecovery()
        {
            int requestCount = 0;

            using var server = new LoopbackHttpServer(_ =>
            {
                int n = Interlocked.Increment(ref requestCount);

                if (n == 1)
                {
                    return (429, @"Too Many Requests",
                        new Dictionary<string, string> { [@"Retry-After"] = @"17" },
                        @"{" + "\"error\":\"rate limited\"}");
                }

                if (n == 2)
                {
                    return (502, @"Bad Gateway",
                        new Dictionary<string, string>(),
                        @"{" + "\"error\":\"upstream 429\"}");
                }

                return (200, @"OK",
                    new Dictionary<string, string>(),
                    @"{" + "\"object_count\":100,\"max_combo\":150,\"spinner_count\":1,\"drain_seconds\":60}");
            });

            var api = new LoopbackAPIProvider(server.BaseUrl);

            // 1. Real WebRequest receives 429 with Retry-After: 17.
            var req429 = new LoopbackStableScoreAttributesRequest(12345, 0);
            Exception? err429 = null;
            req429.Failure += ex => err429 = ex;
            api.Perform(req429);

            Assert.That(req429.CompletionState, Is.EqualTo(APIRequestCompletionState.Failed));
            Assert.That(req429.ResponseStatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
            Assert.That(req429.RetryAfter, Is.EqualTo(TimeSpan.FromSeconds(17)));
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(req429.ResponseStatusCode, err429), Is.True);

            // 2. Real WebRequest receives 502 Bad Gateway.
            var req502 = new LoopbackStableScoreAttributesRequest(12345, 0);
            Exception? err502 = null;
            req502.Failure += ex => err502 = ex;
            api.Perform(req502);

            Assert.That(req502.CompletionState, Is.EqualTo(APIRequestCompletionState.Failed));
            Assert.That(req502.ResponseStatusCode, Is.EqualTo(HttpStatusCode.BadGateway));
            Assert.That(APIRequestBackoff.IsRateLimitOrUpstreamFailure(req502.ResponseStatusCode, err502), Is.True);

            // 3. Recovery: 200 OK deserialises cleanly.
            var reqOk = new LoopbackStableScoreAttributesRequest(12345, 0);
            api.Perform(reqOk);

            Assert.That(reqOk.CompletionState, Is.EqualTo(APIRequestCompletionState.Completed));
            Assert.That(reqOk.ResponseStatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(reqOk.Response, Is.Not.Null);
            Assert.That(reqOk.Response!.ObjectCount, Is.EqualTo(100));
            Assert.That(requestCount, Is.EqualTo(3));
        }

        private sealed class LoopbackStableScoreAttributesRequest : GetStableScoreAttributesRequest
        {
            public LoopbackStableScoreAttributesRequest(int beatmapId, int rulesetId)
                : base(beatmapId, rulesetId)
            {
            }

            protected override osu.Framework.IO.Network.WebRequest CreateWebRequest()
            {
                var req = base.CreateWebRequest();
                req.AllowInsecureRequests = true;
                return req;
            }
        }

        private sealed partial class LoopbackAPIProvider : DummyAPIAccess
        {
            public LoopbackAPIProvider(string baseUrl)
            {
                Endpoints.APIUrl = baseUrl;
                Endpoints.WebsiteUrl = baseUrl;
                Endpoints.RanksByStableScore = true;
            }

            public new void Perform(APIRequest request)
            {
                try
                {
                    request.AttachAPI(this);
                    request.Perform();
                }
                catch (Exception ex)
                {
                    request.Fail(ex);
                }
            }
        }

        private sealed class LoopbackHttpServer : IDisposable
        {
            private readonly TcpListener listener;
            private readonly CancellationTokenSource cts = new CancellationTokenSource();
            private readonly Task acceptTask;

            public string BaseUrl { get; }

            public LoopbackHttpServer(Func<string, (int StatusCode, string Reason, Dictionary<string, string> Headers, string Body)> handler)
            {
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                BaseUrl = $@"http://127.0.0.1:{port}";

                acceptTask = Task.Run(async () =>
                {
                    while (!cts.IsCancellationRequested)
                    {
                        TcpClient client;

                        try
                        {
                            client = await listener.AcceptTcpClientAsync(cts.Token).ConfigureAwait(false);
                        }
                        catch
                        {
                            break;
                        }

                        _ = Task.Run(async () =>
                        {
                            using (client)
                            using (var stream = client.GetStream())
                            using (var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true))
                            {
                                string? requestLine = await reader.ReadLineAsync().ConfigureAwait(false);
                                if (string.IsNullOrEmpty(requestLine))
                                    return;

                                // Drain request headers.
                                while (!string.IsNullOrEmpty(await reader.ReadLineAsync().ConfigureAwait(false)))
                                {
                                }

                                var (statusCode, reason, headers, body) = handler(requestLine);
                                byte[] bodyBytes = Encoding.UTF8.GetBytes(body);

                                var sb = new StringBuilder();
                                sb.Append($"HTTP/1.1 {statusCode} {reason}\r\n");
                                sb.Append("Content-Type: application/json\r\n");
                                sb.Append($"Content-Length: {bodyBytes.Length}\r\n");
                                sb.Append("Connection: close\r\n");

                                foreach (var kvp in headers)
                                    sb.Append($"{kvp.Key}: {kvp.Value}\r\n");

                                sb.Append("\r\n");

                                byte[] headerBytes = Encoding.ASCII.GetBytes(sb.ToString());
                                await stream.WriteAsync(headerBytes).ConfigureAwait(false);
                                await stream.WriteAsync(bodyBytes).ConfigureAwait(false);
                                await stream.FlushAsync().ConfigureAwait(false);
                            }
                        });
                    }
                });
            }

            public void Dispose()
            {
                cts.Cancel();
                listener.Stop();
                try { acceptTask.Wait(TimeSpan.FromSeconds(1)); } catch { }
                cts.Dispose();
            }
        }
    }

    [HeadlessTest]
    public partial class TestSceneClientAntiSpam : OsuTestScene
    {
        private DateTimeOffset fakeNow;

        [SetUp]
        public void SetUp() => Schedule(() =>
        {
            fakeNow = new DateTimeOffset(2026, 12, 16, 13, 0, 0, TimeSpan.Zero);
        });

        [Test]
        public void TestCollectionRemoteNeverQueuesWhileDisconnectedAndExplainsFailures()
        {
            APICollectionRemote remote = null!;
            int requestCount = 0;
            Exception? failure = null;
            Task<APILibraryCollection>? task = null;
            Func<APIRequest, Exception> answer = null!;

            AddStep("setup", () =>
            {
                requestCount = 0;
                var dummyApi = (DummyAPIAccess)API;
                dummyApi.SetState(APIState.Failing);
                dummyApi.HandleRequest = req =>
                {
                    if (req is not GetLibraryCollectionRequest)
                        return false;

                    requestCount++;
                    req.Fail(answer(req));
                    return true;
                };
                remote = new APICollectionRemote(API);
            });

            void send()
            {
                task = remote.RequestAsync(new GetLibraryCollectionRequest(1));
            }

            void expectMessage(string message)
            {
                AddUntilStep("request finished", () => task!.IsCompleted);
                AddAssert($"says \"{message}\"", () =>
                {
                    failure = task!.Exception?.GetBaseException();
                    return failure is CollectionRemoteException && failure.Message == message;
                });
            }

            AddStep("send while failing", send);
            expectMessage("Can't reach the server right now. Try again in a moment.");
            AddAssert("nothing queued", () => requestCount == 0);

            AddStep("server explains", () =>
            {
                ((DummyAPIAccess)API).SetState(APIState.Online);
                answer = _ => new APIException("you can have at most 100 collections", null, HttpStatusCode.BadRequest);
                send();
            });
            expectMessage("You can have at most 100 collections.");

            AddStep("no answer at all", () =>
            {
                answer = _ => new WebException("Name or service not known");
                send();
            });
            expectMessage("Couldn't reach the server. Check your connection and try again.");

            AddStep("an error without an explanation", () =>
            {
                answer = _ => new WebException("InternalServerError");
                send();
            });
            expectMessage("The server had a problem. Try again in a moment.");

            AddStep("rate limited", () =>
            {
                answer = req =>
                {
                    req.SetFailureMetadata(HttpStatusCode.TooManyRequests, TimeSpan.FromSeconds(40));
                    return new WebException("TooManyRequests");
                };
                send();
            });
            expectMessage("The server is busy. Try again in a moment.");

            AddStep("ask again at once", send);
            AddUntilStep("request finished", () => task!.IsCompleted);
            AddAssert("held back without a request", () => requestCount == 4 && task!.Exception!.GetBaseException().Message.StartsWith("The server is busy. Try again in ", StringComparison.Ordinal));
        }

        [Test]
        public void TestFailingAutomaticUpdateIsNotRepeated()
        {
            var server = new FakeCollectionServer();
            CollectionSyncService service = null!;
            Guid localId = default;
            Task? check = null;

            AddStep("setup", () =>
            {
                Realm.Write(r => r.RemoveAll<BeatmapCollection>());
                LocalStorage.Delete(CollectionLinkStore.FILENAME);

                server = new FakeCollectionServer();
                var remote = server.Add(7, "Shared", 1);
                localId = Realm.Write(r => r.Add(new BeatmapCollection("Shared")).ID);
                new CollectionLinkStore(LocalStorage).Save(new CollectionLink
                {
                    Server = server.Account!.Server,
                    UserId = server.Account.UserId,
                    LocalId = localId,
                    OnlineId = remote.Id,
                    AutoUpdate = true,
                });

                // Not an ordinary refusal: nothing gets to record that this collection was checked.
                server.Before = _ => throw new InvalidOperationException("unexpected");

                // The background schedule stays quiet; the check is driven by hand.
                Child = service = new CollectionSyncService(server) { Spacing = TimeSpan.FromHours(1) };
            });

            AddStep("check", () => check = Task.Run(() => service.CheckOneAsync(server.Account!, default)));
            AddUntilStep("done", () => check!.IsCompleted);
            AddStep("check again", () => check = Task.Run(() => service.CheckOneAsync(server.Account!, default)));
            AddUntilStep("done", () => check!.IsCompleted);
            AddAssert("asked once", () => server.Requests.Count == 1);
        }

        [Test]
        public void TestStableScoreAttributesCooldownAndRecovery()
        {
            StableScoreAttributesCache cache = null!;
            int requestCount = 0;
            bool return429 = true;
            StableScoreAttributes? fetched = null;

            AddStep("setup cache and mock API", () =>
            {
                requestCount = 0;
                return429 = true;
                fetched = null;

                var dummyApi = (DummyAPIAccess)API;
                dummyApi.Endpoints.RanksByStableScore = true;
                dummyApi.HandleRequest = req =>
                {
                    if (req is GetStableScoreAttributesRequest)
                    {
                        Interlocked.Increment(ref requestCount);

                        if (return429)
                        {
                            req.SetFailureMetadata(HttpStatusCode.TooManyRequests, TimeSpan.FromSeconds(15));
                            req.Fail(new APIException(@"rate limited", null, HttpStatusCode.TooManyRequests));
                            return true;
                        }

                        ((GetStableScoreAttributesRequest)req).TriggerSuccess(new StableScoreAttributes
                        {
                            ObjectCount = 200,
                            MaxCombo = 250,
                        });
                        return true;
                    }

                    return false;
                };

                Child = cache = new StableScoreAttributesCache
                {
                    TimeProvider = () => fakeNow
                };
            });

            AddStep("first lookup hits 429 with Retry-After 15s", () =>
            {
                fetched = cache.GetAttributesAsync(57416, 0).GetAwaiter().GetResult();
            });

            AddAssert("1 request sent and returned null", () => requestCount == 1 && fetched == null);

            AddStep("repeat lookups during cooldown are suppressed", () =>
            {
                fakeNow = fakeNow.AddSeconds(5);
                _ = cache.GetAttributesAsync(57416, 0).GetAwaiter().GetResult();
                _ = cache.GetAttributesAsync(57416, 0).GetAwaiter().GetResult();
            });

            AddAssert("still only 1 request sent", () => requestCount == 1);

            AddStep("advance fake clock past Retry-After and recover", () =>
            {
                return429 = false;
                fakeNow = fakeNow.AddSeconds(11);
                fetched = cache.GetAttributesAsync(57416, 0).GetAwaiter().GetResult();
            });

            AddAssert("recovered with 2nd request", () => requestCount == 2 && fetched?.ObjectCount == 200);
        }

        [Test]
        public void TestRealmBeatmapSetLookupDedupeSessionIsolationAnd502Backoff()
        {
            RealmPopulatingOnlineLookupSource lookupSource = null!;
            int requestCount = 0;
            bool failWith502 = false;
            Task<APIBeatmapSet?>? task1 = null;
            Task<APIBeatmapSet?>? task2 = null;

            AddStep("setup lookup source", () =>
            {
                requestCount = 0;
                failWith502 = false;

                var dummyApi = (DummyAPIAccess)API;
                dummyApi.HandleRequest = req =>
                {
                    if (req is GetBeatmapSetRequest setReq)
                    {
                        Interlocked.Increment(ref requestCount);

                        if (failWith502)
                        {
                            setReq.SetFailureMetadata(HttpStatusCode.BadGateway);
                            setReq.Fail(new APIException(@"bad gateway", null, HttpStatusCode.BadGateway));
                            return true;
                        }

                        setReq.TriggerSuccess(new APIBeatmapSet
                        {
                            OnlineID = 15942,
                            Beatmaps = Array.Empty<APIBeatmap>(),
                        });
                        return true;
                    }

                    return false;
                };

                Child = lookupSource = new RealmPopulatingOnlineLookupSource
                {
                    TimeProvider = () => fakeNow
                };
            });

            AddStep("burst of lookups for same set coalesces and caches within TTL", () =>
            {
                task1 = lookupSource.GetBeatmapSetAsync(15942);
                task2 = lookupSource.GetBeatmapSetAsync(15942);
            });

            AddUntilStep("both tasks complete", () => task1!.IsCompleted && task2!.IsCompleted);
            AddAssert("only 1 request sent", () => requestCount == 1 && task1!.GetResultSafely()?.OnlineID == 15942 && task2!.GetResultSafely()?.OnlineID == 15942);

            AddStep("user change clears session-scoped cache", () =>
            {
                ((DummyAPIAccess)API).LocalUser.Value = new APIUser { Id = 9999, Username = @"other" };
                task1 = lookupSource.GetBeatmapSetAsync(15942);
            });

            AddUntilStep("new user fetch completes", () => task1!.IsCompleted);
            AddAssert("2nd request sent for new user", () => requestCount == 2);

            AddStep("502 on another set triggers bounded cooldown", () =>
            {
                failWith502 = true;
                task1 = lookupSource.GetBeatmapSetAsync(710848);
            });

            AddUntilStep("502 lookup fails", () => task1!.IsFaulted);
            AddAssert("request count is 3 and exception observed", () => requestCount == 3 && task1!.Exception != null);

            AddStep("immediate repeat during cooldown is suppressed", () =>
            {
                task2 = lookupSource.GetBeatmapSetAsync(710848);
            });

            AddUntilStep("suppressed lookup returns null", () => task2!.IsCompleted);
            AddAssert("still 3 requests and null result", () => requestCount == 3 && task2!.GetResultSafely() == null);

            AddStep("advance clock past 5s backoff and recover", () =>
            {
                failWith502 = false;
                fakeNow = fakeNow.AddSeconds(6);
                task2 = lookupSource.GetBeatmapSetAsync(710848);
            });

            AddUntilStep("recovery succeeds", () => task2!.IsCompleted);
            AddAssert("4th request succeeded", () => requestCount == 4 && task2!.GetResultSafely() != null);
        }

        [Test]
        public void TestLeaderboardManagerDedupe429ManualRecoveryStaleSafetyAndScoreTokenNotSuppressed()
        {
            LeaderboardManager manager = null!;
            int scoresRequestCount = 0;
            int soloTokenCount = 0;
            bool return429 = false;
            bool holdRequest = false;
            GetScoresRequest? heldRequest = null;

            var beatmap = new BeatmapInfo
            {
                OnlineID = 57416,
                Status = BeatmapOnlineStatus.Ranked,
                Ruleset = new OsuRuleset().RulesetInfo,
            };
            var ruleset = new OsuRuleset().RulesetInfo;

            AddStep("setup leaderboard manager", () =>
            {
                scoresRequestCount = 0;
                soloTokenCount = 0;
                return429 = false;
                holdRequest = false;
                heldRequest = null;

                var dummyApi = (DummyAPIAccess)API;
                dummyApi.HandleRequest = req =>
                {
                    if (req is GetScoresRequest scoresReq)
                    {
                        Interlocked.Increment(ref scoresRequestCount);

                        if (holdRequest)
                        {
                            heldRequest = scoresReq;
                            return true;
                        }

                        if (return429)
                        {
                            scoresReq.SetFailureMetadata(HttpStatusCode.TooManyRequests, TimeSpan.FromSeconds(20));
                            scoresReq.Fail(new APIException(@"rate limited", null, HttpStatusCode.TooManyRequests));
                            return true;
                        }

                        scoresReq.TriggerSuccess(new APIScoresCollection
                        {
                            Scores = new List<SoloScoreInfo>(),
                            ScoresCount = 0,
                        });
                        return true;
                    }

                    if (req is CreateSoloScoreRequest)
                    {
                        Interlocked.Increment(ref soloTokenCount);
                        return true;
                    }

                    return false;
                };

                Child = manager = new LeaderboardManager
                {
                    TimeProvider = () => fakeNow
                };
            });

            AddStep("identical in-flight requests deduplicate", () =>
            {
                holdRequest = true;
                var criteria = new LeaderboardCriteria(beatmap, ruleset, BeatmapLeaderboardScope.Global, null);
                manager.FetchWithCriteria(criteria, forceRefresh: true);
                manager.FetchWithCriteria(criteria, forceRefresh: true);
            });

            AddAssert("only 1 in-flight request queued", () => scoresRequestCount == 1);

            AddStep("stale-response safety when newer request replaces older", () =>
            {
                var firstReq = heldRequest!;
                holdRequest = false;

                var modCriteria = new LeaderboardCriteria(beatmap, ruleset, BeatmapLeaderboardScope.Global, new Mod[] { new OsuModHidden() });
                ((DummyAPIAccess)API).LocalUser.Value = new APIUser { Id = 1002, Username = @"supporter", IsSupporter = true };
                manager.FetchWithCriteria(modCriteria, forceRefresh: true);

                // Completing/failing the superseded first request must not clobber the newer result.
                firstReq.Fail(new APIException(@"late failure", null, HttpStatusCode.BadGateway));
            });

            AddUntilStep("newer mod leaderboard succeeded without clobber", () => manager.Scores.Value != null && manager.Scores.Value.FailState == null);

            AddStep("429 triggers cooldown on automatic refetch", () =>
            {
                return429 = true;
                var criteria = new LeaderboardCriteria(beatmap, ruleset, BeatmapLeaderboardScope.Global, null);
                manager.FetchWithCriteria(criteria, forceRefresh: true);
            });

            AddUntilStep("leaderboard enters NetworkFailure", () => manager.Scores.Value?.FailState == LeaderboardFailState.NetworkFailure);

            AddStep("automatic refetch during cooldown is suppressed", () =>
            {
                int before = scoresRequestCount;
                var criteria = new LeaderboardCriteria(beatmap, ruleset, BeatmapLeaderboardScope.Global, null);
                manager.FetchWithCriteria(criteria, forceRefresh: true, bypassCooldown: false);
                Assert.That(scoresRequestCount, Is.EqualTo(before));
            });

            AddStep("essential CreateSoloScoreRequest is never suppressed by lookup cooldown", () =>
            {
                API.Queue(new CreateSoloScoreRequest(beatmap, ruleset.OnlineID, @"version"));
            });

            AddAssert("solo score token request was queued", () => soloTokenCount == 1);

            AddStep("manual retry bypasses cooldown and recovers", () =>
            {
                return429 = false;
                var criteria = new LeaderboardCriteria(beatmap, ruleset, BeatmapLeaderboardScope.Global, null);
                manager.FetchWithCriteria(criteria, forceRefresh: true, bypassCooldown: true);
            });

            AddUntilStep("manual recovery succeeds", () => manager.Scores.Value != null && manager.Scores.Value.FailState == null);
        }
    }
}
