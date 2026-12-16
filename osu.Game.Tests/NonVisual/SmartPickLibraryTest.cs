// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Screens.Select.SmartPicks;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class SmartPickLibraryTest
    {
        private TemporaryNativeStorage storage = null!;

        [SetUp]
        public void SetUp() => storage = new TemporaryNativeStorage($"{nameof(SmartPickLibraryTest)}-{TestContext.CurrentContext.Test.Name}");

        [TearDown]
        public void TearDown() => storage.Dispose();

        private static APISmartPick pick(int beatmapId, string title = @"map", double stars = 5)
            => new APISmartPick { BeatmapId = beatmapId, BeatmapSetId = beatmapId * 10, Title = title, Stars = stars, Tags = new List<string> { @"Almost FC" } };

        private SmartPickLibrary create(int userId = 1, string ruleset = @"osu", string mods = @"")
        {
            var library = new SmartPickLibrary(storage);
            library.SetScope(userId, ruleset, mods);
            return library;
        }

        private void writeFile(string content)
        {
            using var stream = storage.GetStream(SmartPickLibrary.FILENAME, FileAccess.Write, FileMode.Create);
            using var writer = new StreamWriter(stream);
            writer.Write(content);
        }

        private string readFile()
        {
            using var stream = storage.GetStream(SmartPickLibrary.FILENAME, FileAccess.Read, FileMode.Open);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        [Test]
        public void TestToggleSavedPersists()
        {
            var library = create();

            library.ToggleSaved(pick(1, @"first"));
            library.ToggleSaved(pick(2, @"second"));

            Assert.That(library.IsSaved(1), Is.True);
            Assert.That(library.IsSaved(3), Is.False);
            Assert.That(library.Saved.Select(p => p.BeatmapId), Is.EqualTo(new[] { 2, 1 }));

            var reopened = create();
            Assert.That(reopened.Saved.Select(p => p.BeatmapId), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(reopened.Saved[1].Title, Is.EqualTo(@"first"));
            Assert.That(reopened.Saved[1].Tags, Is.EqualTo(new[] { @"Almost FC" }));

            reopened.ToggleSaved(pick(1));
            Assert.That(reopened.IsSaved(1), Is.False);
            Assert.That(create().Saved.Select(p => p.BeatmapId), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void TestSavedReturnsCopies()
        {
            var library = create();
            var original = pick(1, @"original");

            library.ToggleSaved(original);
            original.Title = @"changed by caller";
            library.Saved[0].Title = @"changed through Saved";

            Assert.That(library.Saved[0].Title, Is.EqualTo(@"original"));
        }

        [Test]
        public void TestScopesAreIsolated()
        {
            var library = create(1, @"osu", @"HD");
            library.ToggleSaved(pick(1));
            library.Hide(2);

            library.SetScope(1, @"osu", @"");
            Assert.That(library.IsSaved(1), Is.False);
            Assert.That(library.HiddenCount, Is.Zero);

            library.SetScope(2, @"osu", @"HD");
            Assert.That(library.IsSaved(1), Is.False);
            Assert.That(library.IsHidden(2), Is.False);

            library.SetScope(1, @"taiko", @"HD");
            Assert.That(library.IsSaved(1), Is.False);

            library.ToggleSaved(pick(5));

            library.SetScope(1, @" OSU ", @"hd");
            Assert.That(library.IsSaved(1), Is.True);
            Assert.That(library.IsHidden(2), Is.True);
            Assert.That(library.IsSaved(5), Is.False);

            var reopened = create(1, @"taiko", @"HD");
            Assert.That(reopened.Saved.Select(p => p.BeatmapId), Is.EqualTo(new[] { 5 }));
        }

        [Test]
        public void TestHideAndClear()
        {
            var library = create();

            library.Hide(1);
            library.Hide(1);
            library.Hide(2);
            library.Hide(0);

            Assert.That(library.IsHidden(1), Is.True);
            Assert.That(library.IsHidden(3), Is.False);
            Assert.That(library.HiddenCount, Is.EqualTo(2));
            Assert.That(create().HiddenCount, Is.EqualTo(2));

            library.ClearHidden();
            Assert.That(library.HiddenCount, Is.Zero);
            Assert.That(library.IsHidden(1), Is.False);
            Assert.That(create().HiddenCount, Is.Zero);
        }

        [Test]
        public void TestHideKeepsSaved()
        {
            var library = create();

            library.ToggleSaved(pick(1));
            library.Hide(1);

            Assert.That(library.IsSaved(1), Is.True);
            Assert.That(library.IsHidden(1), Is.True);
        }

        [Test]
        public void TestUpdateRefreshesSavedSnapshots()
        {
            var library = create();

            library.ToggleSaved(pick(1, @"one", 4));
            library.ToggleSaved(pick(2, @"two", 5));

            library.Update(new[]
            {
                pick(1, @"one refreshed", 4.5),
                pick(3, @"not saved"),
                pick(2, @"two stale", 5.1),
                pick(2, @"two refreshed", 5.2),
                null!,
            });

            Assert.That(library.Saved.Select(p => p.BeatmapId), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(library.Saved[0].Title, Is.EqualTo(@"two refreshed"));
            Assert.That(library.Saved[0].Stars, Is.EqualTo(5.2));
            Assert.That(library.Saved[1].Title, Is.EqualTo(@"one refreshed"));
            Assert.That(library.IsSaved(3), Is.False);

            Assert.That(create().Saved[1].Title, Is.EqualTo(@"one refreshed"));
        }

        [Test]
        public void TestUpdateKeepsSavedMissingFromCurrentPicks()
        {
            var library = create();

            library.ToggleSaved(pick(1, @"one"));
            library.Update(new[] { pick(2) });

            Assert.That(library.Saved.Single().Title, Is.EqualTo(@"one"));
        }

        [Test]
        public void TestWithoutScopeNothingHappens()
        {
            var library = new SmartPickLibrary(storage);

            library.ToggleSaved(pick(1));
            library.Hide(2);
            library.Update(new[] { pick(1) });
            library.ClearHidden();

            Assert.That(library.Saved, Is.Empty);
            Assert.That(library.IsSaved(1), Is.False);
            Assert.That(library.IsHidden(2), Is.False);
            Assert.That(library.HiddenCount, Is.Zero);
            Assert.That(storage.Exists(SmartPickLibrary.FILENAME), Is.False);
        }

        [Test]
        public void TestInvalidJsonIsSetAside()
        {
            writeFile(@"{ not json");

            var library = create();
            Assert.That(library.Saved, Is.Empty);
            Assert.That(library.HiddenCount, Is.Zero);

            library.ToggleSaved(pick(1));

            Assert.That(storage.GetFiles(string.Empty, $"{SmartPickLibrary.FILENAME}.*.corrupt").Count(), Is.EqualTo(1));
            Assert.That(create().IsSaved(1), Is.True);
        }

        [Test]
        public void TestEmptyOrNullFile()
        {
            writeFile(string.Empty);
            Assert.That(create().Saved, Is.Empty);

            writeFile(@"null");
            Assert.That(create().Saved, Is.Empty);

            writeFile(@"{""scopes"":null}");
            var library = create();
            library.Hide(4);
            Assert.That(create().IsHidden(4), Is.True);
        }

        [Test]
        public void TestStoredEntriesAreDeduplicated()
        {
            writeFile(@"{""version"":1,""scopes"":{""1|osu|"":{""saved"":["
                      + @"{""beatmap_id"":1,""title"":""a""},{""beatmap_id"":1,""title"":""b""},null,{""beatmap_id"":0},{""beatmap_id"":2,""tags"":null}],"
                      + @"""hidden"":[3,3,0,4]},""1|osu|HD"":null}}");

            var library = create();

            Assert.That(library.Saved.Select(p => p.BeatmapId), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(library.Saved[0].Title, Is.EqualTo(@"a"));
            Assert.That(library.Saved[1].Tags, Is.Empty);
            Assert.That(library.HiddenCount, Is.EqualTo(2));

            library.SetScope(1, @"osu", @"HD");
            Assert.That(library.Saved, Is.Empty);
        }

        [Test]
        public void TestUnknownScopesArePreserved()
        {
            create(7, @"mania", @"").ToggleSaved(pick(9));

            var library = create();
            library.Hide(1);

            Assert.That(readFile(), Does.Contain(@"7|mania|"));
            Assert.That(create(7, @"mania", @"").IsSaved(9), Is.True);
        }

        [Test]
        public void TestOnlyItsOwnFileIsWritten()
        {
            var library = create();
            library.ToggleSaved(pick(1));
            library.Hide(2);

            Assert.That(storage.GetFiles(string.Empty).Select(Path.GetFileName), Is.EquivalentTo(new[] { SmartPickLibrary.FILENAME }));
        }
    }
}
