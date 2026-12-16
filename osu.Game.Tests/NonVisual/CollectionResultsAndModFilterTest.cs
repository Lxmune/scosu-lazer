// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Mania.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class CollectionResultsAndModFilterTest
    {
        [Test]
        public void TestModSelectionQueries()
        {
            var selection = new CollectionModSelection();
            int changes = 0;
            selection.Changed += () => changes++;

            Assert.That(selection.Query, Is.Null);
            Assert.That(selection.Label, Is.EqualTo("Any"));

            selection.Toggle(new OsuModHidden());
            selection.Toggle(new OsuModDoubleTime());
            Assert.That(selection.Query, Is.EqualTo("HD,DT"));
            Assert.That(selection.Label, Is.EqualTo("HDDT"));

            // Half time can't go with double time: it takes its place.
            selection.Toggle(new OsuModHalfTime());
            Assert.That(selection.Query, Is.EqualTo("HD,HT"));

            // Hard rock and easy too.
            selection.Toggle(new OsuModEasy());
            selection.Toggle(new OsuModHardRock());
            Assert.That(selection.Query, Is.EqualTo("HD,HT,HR"));

            selection.SetNoMods();
            Assert.That(selection.Query, Is.EqualTo("NM"));
            Assert.That(selection.Mods, Is.Empty);

            selection.Toggle(new OsuModFlashlight());
            selection.Toggle(new OsuModFlashlight());
            Assert.That(selection.Mode, Is.EqualTo(CollectionModSelection.FilterMode.Any), "removing the last mod goes back to any mods");
            Assert.That(selection.Query, Is.Null);

            Assert.That(changes, Is.EqualTo(8));
        }

        [Test]
        public void TestModSelectionWithoutAny()
        {
            var selection = new CollectionModSelection(allowAny: false);

            Assert.That(selection.Mode, Is.EqualTo(CollectionModSelection.FilterMode.NoMods));
            Assert.That(selection.IsDefault);

            selection.SetAny();
            Assert.That(selection.Mode, Is.EqualTo(CollectionModSelection.FilterMode.NoMods), "no any-mods choice");

            selection.Toggle(new OsuModDoubleTime());
            selection.Toggle(new OsuModHidden());
            Assert.That(selection.SortedAcronyms, Is.EqualTo(new[] { "DT", "HD" }));

            selection.Toggle(new OsuModDoubleTime());
            selection.Toggle(new OsuModHidden());
            Assert.That(selection.Mode, Is.EqualTo(CollectionModSelection.FilterMode.NoMods), "removing the last mod goes back to no mods");
        }

        [Test]
        public void TestModSelectionRestrict()
        {
            var selection = new CollectionModSelection(allowAny: false);
            selection.Toggle(new OsuModHidden());
            selection.Toggle(new OsuModDoubleTime());

            int changes = 0;
            selection.Changed += () => changes++;

            // Same acronyms on another ruleset: kept, no change.
            selection.Restrict(new Mod[] { new ManiaModHidden(), new ManiaModDoubleTime(), new ManiaModEasy() });
            Assert.That(selection.SortedAcronyms, Is.EqualTo(new[] { "DT", "HD" }));
            Assert.That(selection.Mods.All(m => m.GetType().Namespace!.Contains("Mania")), "takes the offered instances");
            Assert.That(changes, Is.Zero);

            selection.Restrict(new Mod[] { new OsuModDoubleTime() });
            Assert.That(selection.SortedAcronyms, Is.EqualTo(new[] { "DT" }));
            Assert.That(changes, Is.EqualTo(1));

            selection.Restrict(Array.Empty<Mod>());
            Assert.That(selection.Mode, Is.EqualTo(CollectionModSelection.FilterMode.NoMods));
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void TestAvailableModsSkipClassicAndDuplicates()
        {
            var groups = CollectionModSelection.AvailableMods(new osu.Game.Rulesets.Ruleset[] { new OsuRuleset(), new ManiaRuleset() });
            var acronyms = groups.SelectMany(g => g.Mods).Select(m => m.Acronym).ToArray();

            Assert.That(acronyms, Does.Contain("HD").And.Contain("DT").And.Contain("EZ").And.Contain("4K"));
            Assert.That(acronyms, Does.Not.Contain("CL"));
            Assert.That(acronyms, Is.Unique);
            Assert.That(acronyms.All(a => a.Length is >= 2 and <= 3));
        }

        [Test]
        public void TestResultsTotalsAndGrade()
        {
            var results = new CollectionPlayResults();

            results.Record(map(1), score(1_000_000, 0.99, ScoreRank.S, combo: 500, maxCombo: 500, misses: 0, objects: 300), previousBest: 900_000);
            results.Record(map(2), score(500_000, 0.90, ScoreRank.A, combo: 200, maxCombo: 400, misses: 3, objects: 100), previousBest: 600_000);
            results.Record(map(3), score(800_000, 0.95, ScoreRank.A, combo: 300, maxCombo: 300, misses: 0, objects: 100));

            Assert.That(results.Total, Is.EqualTo(2_300_000));
            Assert.That(results.Accuracy, Is.EqualTo((0.99 * 300 + 0.90 * 100 + 0.95 * 100) / 500).Within(1e-9), "weighted by objects");
            Assert.That(results.BestCombo, Is.EqualTo(500));
            Assert.That(results.Misses, Is.EqualTo(3));
            Assert.That(results.FullCombos, Is.EqualTo(2));
            Assert.That(results.NewBests, Is.EqualTo(1));
            Assert.That(results.FirstClears, Is.EqualTo(1));
            Assert.That(results.BestsDelta, Is.EqualTo(100_000 - 100_000));
            Assert.That(results.OverallRank, Is.EqualTo(ScoreRank.A), "S, A, A rounds to A");
            Assert.That(results.GradeCounts, Is.EqualTo(new[] { (ScoreRank.S, 1), (ScoreRank.A, 2) }));

            // A retry replaces the map's pass but keeps the best it is measured against.
            results.Record(map(2), score(700_000, 0.97, ScoreRank.S, combo: 400, maxCombo: 400, misses: 0, objects: 100));
            Assert.That(results.Plays.Select(p => p.Map.Id), Is.EqualTo(new long[] { 1, 2, 3 }));
            Assert.That(results.GetPlay(2)!.Delta, Is.EqualTo(100_000));
            Assert.That(results.OverallRank, Is.EqualTo(ScoreRank.S), "S, S, A rounds to S");
        }

        [Test]
        public void TestOverallGradeNeedsEverySsForSs()
        {
            var results = new CollectionPlayResults();
            results.Record(map(1), score(1, 1, ScoreRank.XH, 1, 1, 0, 1));
            results.Record(map(2), score(1, 1, ScoreRank.XH, 1, 1, 0, 1));
            Assert.That(results.OverallRank, Is.EqualTo(ScoreRank.XH));

            results.Record(map(3), score(1, 0.99, ScoreRank.SH, 1, 1, 0, 1));
            Assert.That(results.OverallRank, Is.EqualTo(ScoreRank.SH), "never SS unless every pass is");
        }

        private static APIBeatmapCollectionBeatmap map(long id) => new APIBeatmapCollectionBeatmap { Id = id, Title = $"map {id}", LengthSeconds = 60 };

        private static ScoreInfo score(long total, double accuracy, ScoreRank rank, int combo, int maxCombo, int misses, int objects) => new ScoreInfo
        {
            TotalScore = total,
            Accuracy = accuracy,
            Rank = rank,
            MaxCombo = combo,
            Statistics = new Dictionary<HitResult, int> { [HitResult.Great] = objects - misses, [HitResult.Miss] = misses },
            MaximumStatistics = new Dictionary<HitResult, int> { [HitResult.Great] = objects, [HitResult.LargeTickHit] = maxCombo - objects },
        };
    }
}
