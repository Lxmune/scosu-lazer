// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Tests.NonVisual
{
    /// <summary>
    /// The collection DTOs against replies which are valid JSON but not quite what was agreed.
    /// </summary>
    [TestFixture]
    public class CollectionContractRobustnessTest
    {
        [Test]
        public void TestExplicitNullsKeepDefaultsAndUnknownFieldsAreIgnored()
        {
            var detail = JsonConvert.DeserializeObject<APIBeatmapCollectionDetail>(
                "{\"id\":5,\"name\":null,\"description\":null,\"owner_name\":null,\"is_public\":null,\"beatmap_count\":null,\"tags\":null,"
                + "\"cover_mode\":null,\"beatmaps\":[{\"id\":1,\"title\":null,\"stars\":null,\"checksum\":null}],\"added_later\":{\"x\":[1]}}")!;

            Assert.That((detail.Id, detail.Name, detail.Description, detail.OwnerName, detail.CoverMode), Is.EqualTo((5L, "", "", "", "auto")));
            Assert.That(detail.Tags, Is.Empty);
            Assert.That((detail.Beatmaps.Single().Title, detail.Beatmaps.Single().Stars, detail.Beatmaps.Single().Checksum), Is.EqualTo(("", 0d, (string?)null)));

            var list = JsonConvert.DeserializeObject<APIBeatmapCollectionList>("{\"collections\":null,\"has_more\":null}")!;
            Assert.That(list.Collections, Is.Empty);

            var sync = JsonConvert.DeserializeObject<APILibraryCollection>("{\"id\":2,\"name\":null,\"beatmaps\":null,\"revision\":null}")!;
            Assert.That((sync.Name, sync.Beatmaps.Count, sync.Revision), Is.EqualTo(("", 0, (long?)null)));

            var progress = JsonConvert.DeserializeObject<APIBeatmapCollectionProgress>("{\"total\":null,\"continue\":null,\"beatmaps\":null,\"variant\":null}")!;
            Assert.That((progress.Total, progress.Continue.Count, progress.Beatmaps.Count, progress.Variant), Is.EqualTo((0, 0, 0, "vanilla")));

            var preset = JsonConvert.DeserializeObject<APIBeatmapCollectionFilterPreset>("{\"name\":\"x\",\"filters\":null}")!;
            Assert.That(preset.Filters, Is.Not.Null);
        }

        [Test]
        public void TestTagValuesTheServerAcceptsAreLeftAlone()
        {
            Assert.That(APIBeatmapCollection.NormaliseTagValue("Tech/Aim"), Is.EqualTo("tech/aim"));
            Assert.That(APIBeatmapCollection.NormaliseTagValue("𠮷野 家"), Is.EqualTo("𠮷野 家"));

            // Cut by characters, not UTF-16 units, so a surrogate pair is never split.
            string cut = APIBeatmapCollection.NormaliseTagValue(string.Concat(Enumerable.Repeat("𠮷", 40)));
            Assert.That(APIBeatmapCollection.CountUnicodeScalars(cut), Is.EqualTo(APIBeatmapCollection.MAX_TAG_VALUE_LENGTH));
            Assert.That(APIBeatmapCollection.IsValidTag(new APIBeatmapCollectionTag("skill", cut)), Is.True);
        }
    }
}
