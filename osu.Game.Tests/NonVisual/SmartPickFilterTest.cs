// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Screens.Select.SmartPicks;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class SmartPickFilterTest
    {
        private static readonly Func<int, bool> none_installed = _ => false;

        private static APISmartPick pick(int id, long gain = 0, int length = 120, double stars = 4, double bpm = 170, long best = 0,
                                         string title = "", string artist = "", string creator = "", string difficulty = "", params string[] tags)
            => new APISmartPick
            {
                BeatmapId = id,
                BeatmapSetId = id * 10,
                EstimatedGain = gain,
                LengthSeconds = length,
                Stars = stars,
                BPM = bpm,
                BestScore = best,
                Title = title,
                Artist = artist,
                Creator = creator,
                Difficulty = difficulty,
                Tags = tags.ToList(),
            };

        private static int[] ids(IEnumerable<APISmartPick> picks) => picks.Select(p => p.BeatmapId).ToArray();

        [Test]
        public void TestDefaultKeepsServerOrder()
        {
            var criteria = new SmartPickFilterCriteria();
            var source = new[] { pick(3), pick(1), pick(2) };

            Assert.That(criteria.HasFilters, Is.False);
            Assert.That(criteria.IsDefault, Is.True);
            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 3, 1, 2 }));
        }

        [Test]
        public void TestNullSourceAndEntries()
        {
            var criteria = new SmartPickFilterCriteria();

            Assert.That(criteria.Apply(null, none_installed), Is.Empty);
            Assert.That(ids(criteria.Apply(new[] { pick(1), null, pick(2) }, none_installed)), Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void TestSortByGain()
        {
            var criteria = new SmartPickFilterCriteria { Sort = SmartPickSortMode.Gain };
            var source = new[] { pick(1, gain: 100), pick(2, gain: 300), pick(3, gain: 100), pick(4, gain: -50) };

            // Ties keep the server's order; negative gains count as none.
            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 2, 1, 3, 4 }));
            Assert.That(criteria.HasFilters, Is.False);
            Assert.That(criteria.IsDefault, Is.False);
        }

        [Test]
        public void TestSortByGainPerMinute()
        {
            var criteria = new SmartPickFilterCriteria { Sort = SmartPickSortMode.GainPerMinute };
            var source = new[]
            {
                pick(1, gain: 600, length: 600), // 60 / min
                pick(2, gain: 300, length: 60), // 300 / min
                pick(3, gain: 1000, length: 0), // unknown length: last
                pick(4, gain: 200, length: 120), // 100 / min
            };

            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 2, 4, 1, 3 }));
            Assert.That(SmartPickFilterCriteria.GainPerMinute(source[0]), Is.EqualTo(60).Within(0.0001));
            Assert.That(SmartPickFilterCriteria.GainPerMinute(source[2]), Is.EqualTo(-1));
        }

        [Test]
        public void TestSortByLikelyGain()
        {
            var source = new[] { pick(1, gain: 900, length: 60), pick(2, gain: 500, length: 60), pick(3, gain: 700, length: 60) };
            source[0].LikelyGain = 100;
            source[1].LikelyGain = 400;
            // The third is from a server that doesn't send it: a full combo's gain stands in.

            var likely = new SmartPickFilterCriteria { Sort = SmartPickSortMode.LikelyGain };
            Assert.That(ids(likely.Apply(source, none_installed)), Is.EqualTo(new[] { 3, 2, 1 }));

            var perMinute = new SmartPickFilterCriteria { Sort = SmartPickSortMode.GainPerMinute };
            Assert.That(ids(perMinute.Apply(source, none_installed)), Is.EqualTo(new[] { 3, 2, 1 }));
        }

        [Test]
        public void TestServerOptions()
        {
            static string options(SmartPickFilterCriteria criteria, SmartPicksCategory category = SmartPicksCategory.ForYou)
                => string.Join('&', criteria.CreateServerOptions(category).Select(o => $@"{o.Key}={o.Value}"));

            Assert.That(options(new SmartPickFilterCriteria()), Is.Empty);
            Assert.That(options(new SmartPickFilterCriteria { InstalledOnly = true }), Is.Empty, "only this computer knows what is installed");
            Assert.That(options(new SmartPickFilterCriteria(), SmartPicksCategory.BestGains), Is.EqualTo("basis=likely&sort=gain"), "the score farm ranks by likely gain");
            Assert.That(options(new SmartPickFilterCriteria { Sort = SmartPickSortMode.Gain }), Is.EqualTo("basis=full_combo&sort=gain"));
            Assert.That(options(new SmartPickFilterCriteria
            {
                Sort = SmartPickSortMode.Hardest,
                Length = SmartPickLengthFilter.UpTo2Minutes,
                Stars = SmartPickStarsFilter.From5To6,
                Bpm = SmartPickBpmFilter.From220,
                Played = SmartPickPlayedFilter.Unplayed,
                SearchText = "  blue   zenith ",
            }), Is.EqualTo("max_length=120&max_stars=6&min_bpm=220&min_length=1&min_stars=5&played=unplayed&q=blue zenith&sort=hardest"));

            foreach (var mode in Enum.GetValues<SmartPickSortMode>().Where(m => m != SmartPickSortMode.Recommended))
                Assert.That(options(new SmartPickFilterCriteria { Sort = mode }), Does.Contain("sort="), mode.ToString());
        }

        [Test]
        public void TestSortByLength()
        {
            var source = new[] { pick(1, length: 200), pick(2, length: 0), pick(3, length: 90), pick(4, length: 200) };

            var shortest = new SmartPickFilterCriteria { Sort = SmartPickSortMode.Shortest };
            Assert.That(ids(shortest.Apply(source, none_installed)), Is.EqualTo(new[] { 3, 1, 4, 2 }));

            var longest = new SmartPickFilterCriteria { Sort = SmartPickSortMode.Longest };
            Assert.That(ids(longest.Apply(source, none_installed)), Is.EqualTo(new[] { 1, 4, 3, 2 }));
        }

        [Test]
        public void TestSortByStars()
        {
            var source = new[] { pick(1, stars: 5.5), pick(2, stars: 2.1), pick(3, stars: 5.5), pick(4, stars: 3.9) };

            var easiest = new SmartPickFilterCriteria { Sort = SmartPickSortMode.Easiest };
            Assert.That(ids(easiest.Apply(source, none_installed)), Is.EqualTo(new[] { 2, 4, 1, 3 }));

            var hardest = new SmartPickFilterCriteria { Sort = SmartPickSortMode.Hardest };
            Assert.That(ids(hardest.Apply(source, none_installed)), Is.EqualTo(new[] { 1, 3, 4, 2 }));
        }

        [TestCase(SmartPickLengthFilter.Any, 0, true)]
        [TestCase(SmartPickLengthFilter.UpTo2Minutes, 120, true)]
        [TestCase(SmartPickLengthFilter.UpTo2Minutes, 121, false)]
        [TestCase(SmartPickLengthFilter.UpTo2Minutes, 0, false)]
        [TestCase(SmartPickLengthFilter.UpTo3Minutes, 180, true)]
        [TestCase(SmartPickLengthFilter.UpTo5Minutes, 300, true)]
        [TestCase(SmartPickLengthFilter.UpTo5Minutes, 301, false)]
        [TestCase(SmartPickLengthFilter.Over5Minutes, 300, false)]
        [TestCase(SmartPickLengthFilter.Over5Minutes, 301, true)]
        public void TestLengthFilter(SmartPickLengthFilter filter, int length, bool expected)
            => Assert.That(SmartPickFilterCriteria.MatchesLength(filter, length), Is.EqualTo(expected));

        [TestCase(SmartPickStarsFilter.Any, 0.0, true)]
        [TestCase(SmartPickStarsFilter.Below3, 2.99, true)]
        [TestCase(SmartPickStarsFilter.Below3, 3.0, false)]
        [TestCase(SmartPickStarsFilter.From3To4, 3.0, true)]
        [TestCase(SmartPickStarsFilter.From3To4, 4.0, false)]
        [TestCase(SmartPickStarsFilter.From4To5, 4.5, true)]
        [TestCase(SmartPickStarsFilter.From5To6, 5.99, true)]
        [TestCase(SmartPickStarsFilter.From6To7, 6.0, true)]
        [TestCase(SmartPickStarsFilter.From6To7, 7.0, false)]
        [TestCase(SmartPickStarsFilter.From7, 7.0, true)]
        [TestCase(SmartPickStarsFilter.From7, 6.99, false)]
        [TestCase(SmartPickStarsFilter.From7, double.NaN, false)]
        public void TestStarsFilter(SmartPickStarsFilter filter, double stars, bool expected)
            => Assert.That(SmartPickFilterCriteria.MatchesStars(filter, stars), Is.EqualTo(expected));

        [TestCase(SmartPickBpmFilter.Any, 0.0, true)]
        [TestCase(SmartPickBpmFilter.Below150, 149.9, true)]
        [TestCase(SmartPickBpmFilter.Below150, 0.0, false)]
        [TestCase(SmartPickBpmFilter.From150To180, 150.0, true)]
        [TestCase(SmartPickBpmFilter.From150To180, 180.0, false)]
        [TestCase(SmartPickBpmFilter.From180To220, 180.0, true)]
        [TestCase(SmartPickBpmFilter.From220, 220.0, true)]
        [TestCase(SmartPickBpmFilter.From220, 219.0, false)]
        public void TestBpmFilter(SmartPickBpmFilter filter, double bpm, bool expected)
            => Assert.That(SmartPickFilterCriteria.MatchesBpm(filter, bpm), Is.EqualTo(expected));

        [Test]
        public void TestPlayedFilter()
        {
            var source = new[] { pick(1, best: 500_000), pick(2), pick(3, best: 1) };

            var played = new SmartPickFilterCriteria { Played = SmartPickPlayedFilter.Played };
            Assert.That(ids(played.Apply(source, none_installed)), Is.EqualTo(new[] { 1, 3 }));
            Assert.That(played.HasFilters, Is.True);

            var unplayed = new SmartPickFilterCriteria { Played = SmartPickPlayedFilter.Unplayed };
            Assert.That(ids(unplayed.Apply(source, none_installed)), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void TestInstalledOnly()
        {
            var source = new[] { pick(1), pick(2), pick(3) };
            var looked = new List<int>();
            Func<int, bool> isInstalled = id =>
            {
                looked.Add(id);
                return id != 2;
            };

            var off = new SmartPickFilterCriteria();
            Assert.That(ids(off.Apply(source, isInstalled)), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(looked, Is.Empty, "the lookup should only run while the toggle is on");

            var on = new SmartPickFilterCriteria { InstalledOnly = true };
            Assert.That(ids(on.Apply(source, isInstalled)), Is.EqualTo(new[] { 1, 3 }));
            Assert.That(looked, Is.EqualTo(new[] { 1, 2, 3 }), "the lookup takes beatmap IDs");
            Assert.That(on.HasFilters, Is.True);

            Assert.That(on.Apply(source, null!), Is.Empty);
        }

        [Test]
        public void TestInstalledLookupSkippedForFilteredOutPicks()
        {
            var looked = new List<int>();
            var criteria = new SmartPickFilterCriteria { InstalledOnly = true, Stars = SmartPickStarsFilter.From7 };

            criteria.Apply(new[] { pick(1, stars: 2), pick(2, stars: 7) }, id =>
            {
                looked.Add(id);
                return true;
            });

            Assert.That(looked, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void TestSearch()
        {
            var source = new[]
            {
                pick(1, title: "Blue Zenith", artist: "xi", creator: "Asphyxia", difficulty: "FOUR DIMENSIONS"),
                pick(2, title: "Renatus", artist: "Soleily", creator: "Gamu", difficulty: "Insane", tags: new[] { "stream", "Almost FC" }),
                pick(3, title: "Snow Drive", artist: "Omoi", creator: "someone", difficulty: "Hard"),
            };

            var criteria = new SmartPickFilterCriteria { SearchText = "  zenith  " };
            Assert.That(criteria.HasFilters, Is.True);
            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 1 }));

            // Every word must match somewhere, ignoring case.
            criteria.SearchText = "soleily INSANE";
            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 2 }));

            criteria.SearchText = "soleily hard";
            Assert.That(criteria.Apply(source, none_installed), Is.Empty);

            // Tags and beatmap IDs.
            criteria.SearchText = "almost";
            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 2 }));

            criteria.SearchText = "3";
            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 3 }));

            criteria.SearchText = "   ";
            Assert.That(criteria.HasFilters, Is.False);
            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 1, 2, 3 }));

            criteria.SearchText = null!;
            Assert.That(criteria.SearchText, Is.EqualTo(string.Empty));
        }

        [Test]
        public void TestSearchToleratesNullFields()
        {
            var p = pick(5);
            p.Title = null!;
            p.Artist = null!;
            p.Tags = null!;

            Assert.That(SmartPickFilterCriteria.MatchesSearch(p, "anything"), Is.False);
            Assert.That(SmartPickFilterCriteria.MatchesSearch(p, "5"), Is.True);
            Assert.That(SmartPickFilterCriteria.MatchesSearch(p, ""), Is.True);
        }

        [Test]
        public void TestFiltersCombineAndSort()
        {
            var source = new[]
            {
                pick(1, gain: 100, length: 100, stars: 4.2, bpm: 190),
                pick(2, gain: 900, length: 100, stars: 4.8, bpm: 200),
                pick(3, gain: 500, length: 400, stars: 4.5, bpm: 190), // too long
                pick(4, gain: 700, length: 150, stars: 3.5, bpm: 190), // too easy
                pick(5, gain: 800, length: 170, stars: 4.1, bpm: 160), // too slow
                pick(6, gain: 300, length: 160, stars: 4.0, bpm: 180),
            };

            var criteria = new SmartPickFilterCriteria
            {
                Sort = SmartPickSortMode.Gain,
                Length = SmartPickLengthFilter.UpTo3Minutes,
                Stars = SmartPickStarsFilter.From4To5,
                Bpm = SmartPickBpmFilter.From180To220,
            };

            Assert.That(ids(criteria.Apply(source, none_installed)), Is.EqualTo(new[] { 2, 6, 1 }));
        }

        [Test]
        public void TestResetAndClone()
        {
            var criteria = new SmartPickFilterCriteria
            {
                Sort = SmartPickSortMode.Hardest,
                Length = SmartPickLengthFilter.Over5Minutes,
                Stars = SmartPickStarsFilter.Below3,
                Bpm = SmartPickBpmFilter.From220,
                Played = SmartPickPlayedFilter.Unplayed,
                InstalledOnly = true,
                SearchText = "abc",
            };

            var copy = criteria.Clone();
            criteria.Reset();

            Assert.That(criteria.IsDefault, Is.True);
            Assert.That(criteria.HasFilters, Is.False);
            Assert.That(criteria.SearchText, Is.Empty);

            Assert.That(copy.Sort, Is.EqualTo(SmartPickSortMode.Hardest));
            Assert.That(copy.InstalledOnly, Is.True);
            Assert.That(copy.SearchText, Is.EqualTo("abc"));
        }

        [Test]
        public void TestCycle()
        {
            Assert.That(SmartPickFilterLabels.Cycle(SmartPickSortMode.Recommended, 1), Is.EqualTo(SmartPickSortMode.LikelyGain));
            Assert.That(SmartPickFilterLabels.Cycle(SmartPickSortMode.Hardest, 1), Is.EqualTo(SmartPickSortMode.Recommended));
            Assert.That(SmartPickFilterLabels.Cycle(SmartPickSortMode.Recommended, -1), Is.EqualTo(SmartPickSortMode.Hardest));
            Assert.That(SmartPickFilterLabels.Cycle(SmartPickPlayedFilter.Unplayed, 1), Is.EqualTo(SmartPickPlayedFilter.Any));
            Assert.That(SmartPickFilterLabels.Cycle((SmartPickPlayedFilter)42, 1), Is.EqualTo(SmartPickPlayedFilter.Any));
        }

        [Test]
        public void TestLabels()
        {
            Assert.That(SmartPickFilterLabels.FormatSort(SmartPickSortMode.Recommended), Is.EqualTo("Recommended"));
            Assert.That(SmartPickFilterLabels.FormatSort(SmartPickSortMode.GainPerMinute), Is.EqualTo("Gain / min"));
            Assert.That(SmartPickFilterLabels.FormatLength(SmartPickLengthFilter.Any), Is.EqualTo("Any length"));
            Assert.That(SmartPickFilterLabels.FormatLength(SmartPickLengthFilter.UpTo3Minutes), Is.EqualTo("≤ 3 min"));
            Assert.That(SmartPickFilterLabels.FormatStars(SmartPickStarsFilter.From4To5), Is.EqualTo("4–5"));
            Assert.That(SmartPickFilterLabels.FormatBpm(SmartPickBpmFilter.From220), Is.EqualTo("220+ BPM"));
            Assert.That(SmartPickFilterLabels.FormatPlayed(SmartPickPlayedFilter.Any), Is.EqualTo("All plays"));

            foreach (var mode in Enum.GetValues<SmartPickSortMode>())
                Assert.That(SmartPickFilterLabels.FormatSort(mode), Is.Not.Empty);
        }

        [Test]
        public void TestBarWithoutLoading()
        {
            var bar = new SmartPickFilterBar();
            int changes = 0;
            bar.Changed = () => changes++;

            var source = new[] { pick(1, gain: 10, best: 5), pick(2, gain: 30), pick(3, gain: 20) };

            Assert.That(bar.HasFilters, Is.False);
            Assert.That(ids(bar.Apply(source, none_installed)), Is.EqualTo(new[] { 1, 2, 3 }));

            bar.Set(c => c.Sort = SmartPickSortMode.Gain);
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(bar.HasFilters, Is.False, "the sort order alone isn't a filter");
            Assert.That(ids(bar.Apply(source, none_installed)), Is.EqualTo(new[] { 2, 3, 1 }));

            // Setting the same value doesn't notify.
            bar.Set(c => c.Sort = SmartPickSortMode.Gain);
            Assert.That(changes, Is.EqualTo(1));

            bar.Set(c => c.Played = SmartPickPlayedFilter.Unplayed);
            Assert.That(changes, Is.EqualTo(2));
            Assert.That(bar.HasFilters, Is.True);
            Assert.That(ids(bar.Apply(source, none_installed)), Is.EqualTo(new[] { 2, 3 }));

            bar.Reset();
            Assert.That(changes, Is.EqualTo(3));
            Assert.That(bar.Criteria.IsDefault, Is.True);
            Assert.That(bar.HasFilters, Is.False);

            // Nothing to reset: no notification.
            bar.Reset();
            Assert.That(changes, Is.EqualTo(3));
        }
    }
}
