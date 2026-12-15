// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using System.Net.Http;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using osu.Framework.IO.Network;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Users;

namespace osu.Game.Tests.Online
{
    /// <summary>
    /// The scosu server's online beatmap collection API (<c>/api/v2</c>) and medal art.
    /// </summary>
    [TestFixture]
    public class TestBeatmapCollectionContract
    {
        private const string summary_json = @"{
            ""id"": 42,
            ""owner_id"": 7,
            ""owner_name"": ""mapper"",
            ""name"": ""Tech Classics"",
            ""description"": ""Slider tech favorites"",
            ""is_public"": true,
            ""beatmap_count"": 2,
            ""cover_beatmapset_id"": 10
        }";

        private const string detail_json = @"{
            ""id"": 42,
            ""owner_id"": 7,
            ""owner_name"": ""mapper"",
            ""name"": ""Tech Classics"",
            ""description"": ""Slider tech favorites"",
            ""is_public"": true,
            ""beatmap_count"": 2,
            ""cover_beatmapset_id"": 10,
            ""beatmaps"": [
                { ""id"": 100, ""beatmapset_id"": 10, ""title"": ""Song A"", ""artist"": ""Artist A"", ""difficulty"": ""Hard"", ""stars"": 4.5, ""ruleset"": ""osu"" },
                { ""id"": 200, ""beatmapset_id"": 20, ""title"": ""Song B"", ""artist"": ""Artist B"", ""difficulty"": ""Insane"", ""stars"": 6.25, ""ruleset"": ""mania"" }
            ]
        }";

        [Test]
        public void TestListDeserialises()
        {
            var list = JsonConvert.DeserializeObject<APIBeatmapCollectionList>($@"{{ ""collections"": [ {summary_json} ], ""has_more"": true }}")!;
            Assert.That(list.HasMore, Is.True);

            var c = list.Collections.Single();
            Assert.That(c.Id, Is.EqualTo(42));
            Assert.That(c.OwnerId, Is.EqualTo(7));
            Assert.That(c.OwnerName, Is.EqualTo("mapper"));
            Assert.That(c.Name, Is.EqualTo("Tech Classics"));
            Assert.That(c.Description, Is.EqualTo("Slider tech favorites"));
            Assert.That(c.IsPublic, Is.True);
            Assert.That(c.BeatmapCount, Is.EqualTo(2));
            Assert.That(c.CoverBeatmapSetId, Is.EqualTo(10));
            Assert.That(c.IsFull, Is.False);
        }

        [Test]
        public void TestEmptyCollectionSummaryAndList()
        {
            var list = JsonConvert.DeserializeObject<APIBeatmapCollectionList>(@"{
                ""collections"": [{
                    ""id"": 9, ""owner_id"": 1, ""owner_name"": ""me"", ""name"": ""Empty"",
                    ""description"": """", ""is_public"": false, ""beatmap_count"": 0, ""cover_beatmapset_id"": 0
                }],
                ""has_more"": false
            }")!;

            Assert.That(list.HasMore, Is.False);
            var c = list.Collections.Single();
            Assert.That(c.IsPublic, Is.False);
            Assert.That(c.BeatmapCount, Is.EqualTo(0));
            Assert.That(c.CoverBeatmapSetId, Is.EqualTo(0));
        }

        [Test]
        public void TestDetailDeserialisesInInsertionOrder()
        {
            var detail = JsonConvert.DeserializeObject<APIBeatmapCollectionDetail>(detail_json)!;

            Assert.That(detail.Id, Is.EqualTo(42));
            Assert.That(detail.Name, Is.EqualTo("Tech Classics"));
            Assert.That(detail.Beatmaps, Has.Count.EqualTo(2));
            Assert.That(detail.Beatmaps[0].Id, Is.EqualTo(100));
            Assert.That(detail.Beatmaps[0].BeatmapSetId, Is.EqualTo(10));
            Assert.That(detail.Beatmaps[0].Title, Is.EqualTo("Song A"));
            Assert.That(detail.Beatmaps[0].Artist, Is.EqualTo("Artist A"));
            Assert.That(detail.Beatmaps[0].Difficulty, Is.EqualTo("Hard"));
            Assert.That(detail.Beatmaps[0].Stars, Is.EqualTo(4.5));
            Assert.That(detail.Beatmaps[0].Ruleset, Is.EqualTo("osu"));
            Assert.That(detail.Beatmaps[1].Id, Is.EqualTo(200));
            Assert.That(detail.Beatmaps[1].Stars, Is.EqualTo(6.25));
            Assert.That(detail.Beatmaps[1].Ruleset, Is.EqualTo("mania"));
        }

        [Test]
        public void TestNameDescriptionValidationAndSurrogateTruncation()
        {
            Assert.That(APIBeatmapCollection.IsValidName(""), Is.False);
            Assert.That(APIBeatmapCollection.IsValidName("   "), Is.False);
            Assert.That(APIBeatmapCollection.IsValidName("\uD83C"), Is.False);
            Assert.That(APIBeatmapCollection.IsValidName("  Valid  "), Is.True);
            Assert.That(APIBeatmapCollection.IsValidName(new string('a', APIBeatmapCollection.MAX_NAME_LENGTH)), Is.True);
            Assert.That(APIBeatmapCollection.IsValidName(new string('a', APIBeatmapCollection.MAX_NAME_LENGTH + 1)), Is.False);

            // Emoji count as 1 Unicode scalar each (matching Rust str::chars().count() and web), not 2 UTF-16 code units.
            string maxEmojiName = string.Concat(Enumerable.Repeat("\U0001F3B5", APIBeatmapCollection.MAX_NAME_LENGTH));
            Assert.That(maxEmojiName.Length, Is.EqualTo(APIBeatmapCollection.MAX_NAME_LENGTH * 2));
            Assert.That(APIBeatmapCollection.CountUnicodeScalars(maxEmojiName), Is.EqualTo(APIBeatmapCollection.MAX_NAME_LENGTH));
            Assert.That(APIBeatmapCollection.IsValidName(maxEmojiName), Is.True);
            Assert.That(APIBeatmapCollection.NormaliseName(maxEmojiName), Is.EqualTo(maxEmojiName));
            Assert.That(APIBeatmapCollection.IsValidName(maxEmojiName + "\U0001F3B5"), Is.False);
            Assert.That(APIBeatmapCollection.NormaliseName(maxEmojiName + "\U0001F3B5"), Is.EqualTo(maxEmojiName));

            const int max = APIBeatmapCollection.MAX_DESCRIPTION_LENGTH;
            string maxEmojiDesc = string.Concat(Enumerable.Repeat("\U0001F3B5", max));
            Assert.That(APIBeatmapCollection.IsValidDescription(""), Is.True);
            Assert.That(APIBeatmapCollection.IsValidDescription(maxEmojiDesc), Is.True);
            Assert.That(APIBeatmapCollection.IsValidDescription(maxEmojiDesc + "\U0001F3B5"), Is.False);
            Assert.That(APIBeatmapCollection.NormaliseDescription(maxEmojiDesc), Is.EqualTo(maxEmojiDesc));
            Assert.That(APIBeatmapCollection.NormaliseDescription(maxEmojiDesc + "\U0001F3B5"), Is.EqualTo(maxEmojiDesc));

            Assert.That(APIBeatmapCollection.Truncate("short", max), Is.EqualTo("short"));
            Assert.That(APIBeatmapCollection.Truncate(new string('a', max + 5), max), Has.Length.EqualTo(max));

            // An emoji at the exact scalar boundary is preserved whole.
            string fittingEmoji = new string('a', max - 1) + "\U0001F3B5" + "b";
            string truncatedFitting = APIBeatmapCollection.Truncate(fittingEmoji, max);
            Assert.That(truncatedFitting, Is.EqualTo(new string('a', max - 1) + "\U0001F3B5"));
            Assert.That(APIBeatmapCollection.CountUnicodeScalars(truncatedFitting), Is.EqualTo(max));

            // An emoji past the scalar limit is dropped whole without leaving an unpaired surrogate.
            string pastLimitEmoji = new string('a', max) + "\U0001F3B5";
            string truncatedPast = APIBeatmapCollection.Truncate(pastLimitEmoji, max);
            Assert.That(truncatedPast, Is.EqualTo(new string('a', max)));
            Assert.That(char.IsHighSurrogate(truncatedPast[^1]), Is.False);

            // Unpaired surrogates in malformed input are stripped cleanly.
            Assert.That(APIBeatmapCollection.Truncate("a\uD83Cb", 10), Is.EqualTo("ab"));
            Assert.That(APIBeatmapCollection.Truncate("abc\uD83C", 10), Is.EqualTo("abc"));
            Assert.That(APIBeatmapCollection.NormaliseName("  \uD83CValid\uDFB5  "), Is.EqualTo("Valid"));

            Assert.That(new APIBeatmapCollection { BeatmapCount = APIBeatmapCollection.MAX_BEATMAPS }.IsFull, Is.True);
        }

        [Test]
        public void TestRequestTargetsMethodsAndQueryParameters()
        {
            var searchEmpty = new SearchBeatmapCollectionsRequest("   ", 0);
            Assert.That(target(searchEmpty), Is.EqualTo("beatmap-collections"));
            Assert.That(method(searchEmpty), Is.EqualTo(HttpMethod.Get));
            Assert.That(searchEmpty.QueryParameters.ContainsKey("q"), Is.False);
            Assert.That(searchEmpty.QueryParameters["page"], Is.EqualTo("1"));

            var searchQuery = new SearchBeatmapCollectionsRequest("  stream maps  ", 3);
            Assert.That(searchQuery.QueryParameters["q"], Is.EqualTo("stream maps"));
            Assert.That(searchQuery.QueryParameters["page"], Is.EqualTo("3"));

            var mine = new GetMyBeatmapCollectionsRequest(2);
            Assert.That(target(mine), Is.EqualTo("me/beatmap-collections"));
            Assert.That(method(mine), Is.EqualTo(HttpMethod.Get));
            Assert.That(mine.QueryParameters["page"], Is.EqualTo("2"));

            var forBeatmap = new GetBeatmapCollectionsForBeatmapRequest(100, 1);
            Assert.That(target(forBeatmap), Is.EqualTo("beatmaps/100/collections"));
            Assert.That(method(forBeatmap), Is.EqualTo(HttpMethod.Get));
            Assert.That(forBeatmap.QueryParameters["page"], Is.EqualTo("1"));

            var getDetail = new GetBeatmapCollectionRequest(42);
            Assert.That(target(getDetail), Is.EqualTo("beatmap-collections/42"));
            Assert.That(method(getDetail), Is.EqualTo(HttpMethod.Get));

            var create = new CreateBeatmapCollectionRequest("My Pack", "desc", false);
            Assert.That(target(create), Is.EqualTo("beatmap-collections"));
            Assert.That(method(create), Is.EqualTo(HttpMethod.Post));

            var update = new UpdateBeatmapCollectionRequest(42, "Renamed", "new desc", true);
            Assert.That(target(update), Is.EqualTo("beatmap-collections/42"));
            Assert.That(method(update), Is.EqualTo(HttpMethod.Patch));

            var delete = new DeleteBeatmapCollectionRequest(42);
            Assert.That(target(delete), Is.EqualTo("beatmap-collections/42"));
            Assert.That(method(delete), Is.EqualTo(HttpMethod.Delete));

            var addMap = new AddBeatmapToCollectionRequest(42, 100);
            Assert.That(target(addMap), Is.EqualTo("beatmap-collections/42/beatmaps"));
            Assert.That(method(addMap), Is.EqualTo(HttpMethod.Post));

            var removeMap = new RemoveBeatmapFromCollectionRequest(42, 100);
            Assert.That(target(removeMap), Is.EqualTo("beatmap-collections/42/beatmaps/100"));
            Assert.That(method(removeMap), Is.EqualTo(HttpMethod.Delete));
        }

        [Test]
        public void TestRequestBodies()
        {
            var createWithoutMaps = JObject.Parse(new CreateBeatmapCollectionRequest("  Pack  ", "  notes  ", false).Body);
            Assert.That(createWithoutMaps.Properties().Select(p => p.Name), Is.EquivalentTo(new[] { "name", "description", "is_public" }));
            Assert.That(createWithoutMaps.Value<string>("name"), Is.EqualTo("Pack"));
            Assert.That(createWithoutMaps.Value<string>("description"), Is.EqualTo("notes"));
            Assert.That(createWithoutMaps.Value<bool>("is_public"), Is.False);

            var createWithMaps = JObject.Parse(new CreateBeatmapCollectionRequest("Pack", "", true, new long[] { 100, 100, -5, 0, 200 }).Body);
            Assert.That(createWithMaps.Properties().Select(p => p.Name), Is.EquivalentTo(new[] { "name", "description", "is_public", "beatmap_ids" }));
            Assert.That(createWithMaps["beatmap_ids"]!.Values<long>().ToArray(), Is.EqualTo(new long[] { 100, 200 }));

            var update = JObject.Parse(new UpdateBeatmapCollectionRequest(42, "New Name", string.Empty, true).Body);
            Assert.That(update.Properties().Select(p => p.Name), Is.EquivalentTo(new[] { "name", "description", "is_public" }));
            Assert.That(update.Value<string>("name"), Is.EqualTo("New Name"));
            Assert.That(update.Value<string>("description"), Is.Empty);
            Assert.That(update.Value<bool>("is_public"), Is.True);

            var addMap = JObject.Parse(new AddBeatmapToCollectionRequest(42, 300).Body);
            Assert.That(addMap.Properties().Select(p => p.Name), Is.EquivalentTo(new[] { "beatmap_id" }));
            Assert.That(addMap.Value<long>("beatmap_id"), Is.EqualTo(300));
        }

        [Test]
        public void TestShareUrlUsesCurrentWebsite()
        {
            var api = new DummyAPIAccess();
            api.Endpoints.WebsiteUrl = "https://scosu.net/";
            Assert.That(OnlineBeatmapCollectionsOverlay.GetShareUrl(api, 42), Is.EqualTo("https://scosu.net/beatmap-collections/42"));

            api.Endpoints.WebsiteUrl = "https://dev.scosu.net";
            Assert.That(OnlineBeatmapCollectionsOverlay.GetShareUrl(api, 99), Is.EqualTo("https://dev.scosu.net/beatmap-collections/99"));
        }

        [TestCase("scosu-ranked-score-1b")]
        [TestCase("scosu-ranked-score-10b")]
        [TestCase("scosu-ranked-score-100b")]
        [TestCase("scosu-ranked-score-1t")]
        [TestCase("scosu-ranked-score-10t")]
        [TestCase("scosu-ranked-score-100t")]
        public void TestScosuMedalArtFromServer(string slug)
        {
            Assert.That(ScosuMedals.RANKED_SCORE_SLUGS, Does.Contain(slug));
            Assert.That(ScosuMedals.IsScosuMedal(slug), Is.True);
            Assert.That(ScosuMedals.GetImageUrl(slug, "https://dev.scosu.net/"), Is.EqualTo($"https://dev.scosu.net/api/v2/medal-art/{slug}"));
            Assert.That(new Medal { InternalName = slug }.GetImageUrl("https://scosu.net"), Is.EqualTo($"https://scosu.net/api/v2/medal-art/{slug}"));
        }

        [TestCase("all-secret-jackpot")]
        [TestCase("osu-skill-pass-1")]
        [TestCase("scosu-ranked-score-")]
        public void TestOfficialMedalArtUnchanged(string slug)
        {
            Assert.That(ScosuMedals.IsScosuMedal(slug), Is.False);
            Assert.That(ScosuMedals.GetImageUrl(slug, "https://scosu.net"), Is.EqualTo($"https://s.ppy.sh/images/medals-client/{slug}@2x.png"));
            Assert.That(new Medal { InternalName = slug }.ImageUrl, Is.EqualTo($"https://s.ppy.sh/images/medals-client/{slug}@2x.png"));
        }

        [Test]
        public void TestSixScosuMedals()
        {
            Assert.That(ScosuMedals.RANKED_SCORE_SLUGS, Has.Count.EqualTo(6));
            Assert.That(ScosuMedals.RANKED_SCORE_SLUGS, Is.Unique);
        }

        private static string target(APIRequest request)
            => (string)typeof(APIRequest).GetProperty("Target", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(request)!;

        private static HttpMethod method(APIRequest request)
        {
            request.AttachAPI(new DummyAPIAccess());
            var webRequest = (WebRequest)typeof(APIRequest).GetMethod("CreateWebRequest", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(request, null)!;
            return webRequest.Method;
        }
    }
}
