// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Online.API;
using osu.Game.Overlays;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.RankingV2.Argon;
using osu.Game.Screens.RankingV2.Legacy;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;

namespace osu.Game.Tests.Visual.RankingV2
{
    /// <summary>
    /// scosu: the customisable results screen shows the score plays are ranked by on the server.
    /// </summary>
    public partial class TestSceneResultsStableScore : OsuTestScene
    {
        private const long stable_score = 41_234_560;

        [Cached(typeof(IBindable<IScoreInfo>))]
        private readonly Bindable<IScoreInfo> score = new Bindable<IScoreInfo>();

        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        private DummyAPIAccess dummyAPI => (DummyAPIAccess)API;

        [TestCase(true, stable_score, "41234560")]
        [TestCase(true, null, "0993493")]
        [TestCase(false, stable_score, "0993493")]
        public void TestTotalScore(bool ranksByStableScore, long? stableScore, string expected)
        {
            AddStep("show", () =>
            {
                dummyAPI.Endpoints.RanksByStableScore = ranksByStableScore;
                config.SetValue(OsuSetting.ScoreDisplayMode, ScoringMode.Standardised);

                score.Value = new ScoreInfo
                {
                    BeatmapInfo = CreateBeatmap(new OsuRuleset().RulesetInfo).BeatmapInfo,
                    Ruleset = new OsuRuleset().RulesetInfo,
                    TotalScore = 993_493,
                    LegacyTotalScore = stableScore,
                    Accuracy = 0.9975,
                    MaxCombo = 2306,
                    Statistics = new Dictionary<HitResult, int> { [HitResult.Great] = 1571, [HitResult.Ok] = 7 },
                    MaximumStatistics = new Dictionary<HitResult, int> { [HitResult.Great] = 1578 },
                };

                Child = new SkinProvidingContainer(skins.DefaultClassicSkin)
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        new LegacyRankingPanel(),
                        new ArgonTotalScorePanel { Anchor = Anchor.TopRight, Origin = Anchor.TopRight },
                        new ScoreAttributeText { Anchor = Anchor.BottomRight, Origin = Anchor.BottomRight, Attribute = { Value = ScoreAttribute.TotalScore } },
                    },
                };
            });

            string digits = expected.TrimStart('0');

            AddUntilStep("legacy panel", () => this.ChildrenOfType<LegacyRankingPanel>().Single().ChildrenOfType<LegacySpriteText>().Any(t => t.Text.ToString() == expected));
            AddUntilStep("argon panel", () => this.ChildrenOfType<ArgonTotalScorePanel.TotalScoreCounter>().Single().Current.Value.ToString(), () => Is.EqualTo(digits));
            AddUntilStep("text component", () => this.ChildrenOfType<ScoreAttributeText>().Single().ChildrenOfType<SpriteText>().First().Text.ToString().Replace(",", string.Empty),
                () => Does.EndWith(digits));
            AddStep("other server", () => dummyAPI.Endpoints.RanksByStableScore = false);
        }
    }
}
