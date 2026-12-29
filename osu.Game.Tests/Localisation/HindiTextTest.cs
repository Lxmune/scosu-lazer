// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Rendering.Dummy;
using osu.Framework.Graphics.Sprites;
using osu.Framework.IO.Stores;
using osu.Framework.Localisation;
using osu.Framework.Text;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;

namespace osu.Game.Tests.Localisation
{
    [TestFixture]
    public class HindiTextTest
    {
        private static ResourceStore<byte[]> gameResources() =>
            new ResourceStore<byte[]>(new NamespacedResourceStore<byte[]>(new DllResourceStore(typeof(OsuGameBase).Assembly), @"Resources"));

        [Test]
        public void TestAllTranslations()
        {
            using var store = new ScosuLocalisationStore(@"hi");
            var syllables = new HashSet<string>();

            // Detect stale maps even when the single-letter fallback can cover the text.
            const string consonant = @"[\u0915-\u0939\u0958-\u095F\u0978-\u097F]\u093C?";
            const string syllable = $@"(?:{consonant}\u094D\u200D?)*[\u0900-\u097F]\p{{M}}*";

            foreach (string file in new[] { @"hi", @"hi-osu" })
            {
                var texts = ScosuLocalisationStore.ReadTranslations(file);
                Assert.That(texts, Is.Not.Empty);

                foreach (var (key, text) in texts)
                {
                    string? actual = store.Get(ScosuLocalisationStore.KEY_PREFIX + key);
                    Assert.That(actual, Is.EqualTo(HindiText.Encode(text)), key);
                    Assert.That(actual, Does.Not.Match(@"[\u0900-\u097F]"), key);

                    foreach (Match match in Regex.Matches(text, syllable))
                        syllables.Add(match.Value);
                }
            }

            foreach (string cluster in syllables)
                Assert.That(HindiText.Encode(cluster), Has.Length.EqualTo(1), $"Run tools/hindi-font/build.py for {cluster}");
        }

        /// <summary>
        /// The names .NET has for months and days would show as dots.
        /// </summary>
        [Test]
        public void TestDates()
        {
            using var store = new ScosuLocalisationStore(@"hi");
            Assert.That(store.EffectiveCulture.Name, Is.EqualTo(@"hi"));

            for (int month = 1; month <= 12; month++)
            {
                var date = new DateTime(2026, month, month, 18, 5, 0);

                foreach (string format in new[] { @"d MMMM yyyy h:mm tt", @"MMM ddd dddd", @"D", @"g" })
                    assertDrawable(date.ToString(format, store.EffectiveCulture));

                assertDrawable(localise(ScosuTextFormatting.Day(date, true, true), store));
                assertDrawable(localise(ScosuTextFormatting.ShortestWeekday(date.DayOfWeek), store));
            }

            foreach (double seconds in new[] { 0, 5, 90, 7200, 90_000, 3_000_000, 60_000_000 })
            {
                assertDrawable(HindiDates.Relative(TimeSpan.FromSeconds(seconds)));
                assertDrawable(HindiDates.Relative(TimeSpan.FromSeconds(-seconds)));
            }

            Assert.That(HindiDates.Relative(TimeSpan.FromHours(3.5)), Is.EqualTo(HindiText.Encode(@"3 घंटे पहले")));
            Assert.That(HindiDates.Relative(TimeSpan.FromHours(-3.5)), Is.EqualTo(HindiText.Encode(@"3 घंटे में")));

            static void assertDrawable(string text) => Assert.That(text, Does.Not.Match(@"[\u0900-\u097F]"));
        }

        [TestCase(@"en", @"28 Dec, 18:05")]
        [TestCase(@"fr", @"28 déc., 18:05")]
        [TestCase(@"ru", @"28 дек., 18:05")]
        [TestCase(@"ja", @"12月28日 18:05")]
        [TestCase(@"ko", @"12월 28일 18:05")]
        [TestCase(@"zh", @"12月28日 18:05")]
        public void TestDayFollowsLanguage(string culture, string expected)
        {
            using var store = new ScosuLocalisationStore(culture);
            var day = ScosuTextFormatting.Day(new DateTime(2026, 12, 28, 18, 5, 0), withTime: true);
            Assert.That(localise(day, store), Is.EqualTo(expected));
        }

        private static string localise(LocalisableString text, ILocalisationStore store)
            => new CaseTransformableString(text, Casing.Default).GetLocalised(new LocalisationParameters(store, false));

        [TestCase(@"Regular")]
        [TestCase(@"SemiBold")]
        [TestCase(@"Bold")]
        public void TestEveryCodeExists(string weight)
        {
            using var resources = gameResources();
            using var glyphs = new GlyphStore(resources, $@"Fonts/NotoDevanagari/NotoDevanagari-{weight}");
            glyphs.LoadFontAsync().WaitSafely();
            Assert.That(glyphs.Baseline, Is.EqualTo(79));

            using var reader = new StreamReader(resources.GetStream(@"Fonts/NotoDevanagari/NotoDevanagari-Map.tsv")!);
            var codes = new HashSet<char>();

            while (reader.ReadLine() is string line)
            {
                string syllable = line.Substring(5);
                string encoded = HindiText.Encode(syllable);
                Assert.That(encoded, Has.Length.EqualTo(1), syllable);
                Assert.That(codes.Add(encoded[0]), Is.True, syllable);
                Assert.That(encoded[0], Is.InRange('\uE000', '\uEFFF'));
                Assert.That(glyphs.HasGlyph(encoded[0]), Is.True, syllable);
                Assert.That(glyphs.Get(encoded[0])!.XAdvance, Is.GreaterThan(0), syllable);
            }

            foreach (char c in Enumerable.Range(0x0900, 128).Select(i => (char)i))
                Assert.That(codes, Does.Contain(HindiText.Encode(c.ToString())[0]));
        }

        [TestCase(@"क्ष", @"क्ष")]
        [TestCase(@"त्र", @"त्र")]
        [TestCase(@"हिन्दी", @"हि न्दी")]
        [TestCase(@"रैंक", @"रैं क")]
        [TestCase(@"कॉम्बो", @"कॉ म्बो")]
        [TestCase(@"स्क्रीन", @"स्क्री न")]
        [TestCase(@"प्रोफ़ाइल", @"प्रो फ़ा इ ल")]
        [TestCase(@"वर्ष", @"व र्ष")]
        [TestCase(@"टूर्नामेंट", @"टू र्ना में ट")]
        public void TestSyllables(string text, string expected)
        {
            var codes = expected.Split(' ').Select(HindiText.Encode).ToArray();
            Assert.That(codes, Has.All.Length.EqualTo(1));
            Assert.That(HindiText.Encode(text), Is.EqualTo(string.Concat(codes)));
        }

        [Test]
        public void TestFormattingAndWordBreaks()
        {
            string word = HindiText.Encode(@"हिन्दी");
            Assert.That(HindiText.Encode("osu! हिन्दी {0} | 42 हिन्दी {1:N0}\n"), Is.EqualTo($"osu! {word} {{0}} | 42 {word} {{1:N0}}\n"));
            // The framework starts with an empty word for any language.
            Assert.That(new HindiChunk().Words($"{word} {word}"), Is.EqualTo(new[] { string.Empty, word + " ", word }));
            Assert.That(word.ToUpperInvariant(), Is.EqualTo(word));
            Assert.That(HindiText.Encode(@"ॿॿ"), Is.EqualTo(new string('\uE07F', 2)));
        }

        private class HindiChunk : TextChunk<SpriteText>
        {
            public HindiChunk()
                : base(string.Empty, false, () => new OsuSpriteText())
            {
            }

            public string[] Words(string text) => SplitWords(text);
        }

        [Test]
        public void TestFontFallback()
        {
            using var resources = gameResources();
            var renderer = new DummyRenderer();
            using var fonts = new FontStore(renderer, null, 100);
            int loads = 0;
            fonts.AddStore(new HindiFontStore(renderer, store =>
            {
                loads++;
                foreach (string weight in new[] { @"Regular", @"SemiBold", @"Bold" })
                    store.AddTextureSource(new TimedExpiryGlyphStore(resources, $@"Fonts/NotoDevanagari/NotoDevanagari-{weight}"));
            }));

            Assert.That(fonts.Get(string.Empty, 'A'), Is.Null);
            Assert.That(loads, Is.Zero);

            char code = HindiText.Encode(@"क्ष").Single();

            foreach (var weight in new[] { FontWeight.Regular, FontWeight.SemiBold, FontWeight.Bold })
            {
                var builder = new TextBuilder(fonts, OsuFont.GetFont(weight: weight));
                Assert.That(builder.AddCharacter(code), Is.True);
                Assert.That(builder.Characters.Single().Texture, Is.SameAs(fonts.Get($@"NotoDevanagari-{weight}", code)!.Texture));
            }

            Assert.That(loads, Is.EqualTo(1));
        }
    }
}
