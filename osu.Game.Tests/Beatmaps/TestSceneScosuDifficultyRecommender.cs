// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Online;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Osu;
using osu.Game.Tests.Visual;
using osu.Game.Users;

namespace osu.Game.Tests.Beatmaps
{
    /// <summary>
    /// scosu: the recommended difficulty on servers which tell it rather than the player's pp.
    /// </summary>
    [HeadlessTest]
    public partial class TestSceneScosuDifficultyRecommender : OsuTestScene
    {
        private TestStatisticsProvider statistics = null!;
        private DifficultyRecommender recommender = null!;

        private readonly RulesetInfo osu = new OsuRuleset().RulesetInfo;

        [SetUpSteps]
        public void SetUpSteps() => AddStep("create", () =>
        {
            Child = statistics = new TestStatisticsProvider();
            Add(recommender = new DifficultyRecommender(statistics));
        });

        [Test]
        public void TestFromServer()
        {
            AddStep("no pp nor recommendation", () => statistics.Update(osu, new UserStatistics()));
            AddAssert("nothing recommended", () => recommender.GetRecommendedStarRatingFor(osu), () => Is.Null);
            AddAssert("easiest difficulty picked", () => pick(2, 4, 6), () => Is.EqualTo(2));

            AddStep("told by the server", () => statistics.Update(osu, new UserStatistics { RecommendedDifficulty = 4.2 }));
            AddAssert("recommended", () => recommender.GetRecommendedStarRatingFor(osu), () => Is.EqualTo(4.2));
            AddAssert("closest difficulty picked", () => pick(2, 4, 6), () => Is.EqualTo(4));
        }

        [Test]
        public void TestOnlyRelax()
        {
            AddStep("no normal plays", () => statistics.Update(osu, new UserStatistics()));
            AddStep("Relax plays", () => statistics.Update(osu.WithRelaxLeaderboards().Single(r => r.ShortName == @"osurx"), new UserStatistics { RecommendedDifficulty = 6.1 }));
            AddAssert("Relax recommendation", () => recommender.GetRecommendedStarRatingFor(osu), () => Is.EqualTo(6.1));
            AddAssert("closest difficulty picked", () => pick(2, 4, 6), () => Is.EqualTo(6));
        }

        private double? pick(params double[] stars) => recommender.GetRecommendedBeatmap(stars.Select(s => new BeatmapInfo(osu) { StarRating = s }).ToArray())?.StarRating;

        private partial class TestStatisticsProvider : LocalUserStatisticsProvider
        {
            public void Update(RulesetInfo ruleset, UserStatistics statistics) => UpdateStatistics(statistics, ruleset);
        }
    }
}
