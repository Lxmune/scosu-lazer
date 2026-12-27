// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using osu.Framework.Screens;
using osu.Game.Beatmaps;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Catch.Mods;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Taiko;
using osu.Game.Rulesets.Taiko.Mods;
using osu.Game.Screens;
using osu.Game.Users;

namespace osu.Game.Tests.Visual.Gameplay
{
    /// <summary>
    /// The status other players see during a play.
    /// </summary>
    public partial class TestScenePlayerActivity : PlayerTestScene
    {
        protected override bool HasCustomSteps => true;

        private Ruleset ruleset = new OsuRuleset();

        protected override Ruleset CreatePlayerRuleset() => ruleset;

        [Test]
        public void TestVanilla() => assertStatus(new OsuRuleset(), Array.Empty<Mod>(), "Clicking circles");

        [Test]
        public void TestOtherMods() => assertStatus(new OsuRuleset(), new Mod[] { new OsuModHidden() }, "Clicking circles");

        [Test]
        public void TestRelax() => assertStatus(new OsuRuleset(), new Mod[] { new OsuModHidden(), new OsuModRelax() }, "Hovering circles");

        [Test]
        public void TestAutopilot() => assertStatus(new OsuRuleset(), new Mod[] { new OsuModAutopilot() }, "Tapping circles");

        // These have no circles to hover: the ruleset's own words still fit.
        [Test]
        public void TestTaikoRelax() => assertStatus(new TaikoRuleset(), new Mod[] { new TaikoModRelax() }, "Bashing drums");

        [Test]
        public void TestCatchRelax() => assertStatus(new CatchRuleset(), new Mod[] { new CatchModRelax() }, "Catching fruit");

        [Test]
        public void TestRelaxOnline()
        {
            var mods = new Mod[] { new OsuModRelax() };
            var info = new BeatmapInfo();
            var osu = new OsuRuleset().RulesetInfo;

            AddAssert("multiplayer", () => new UserActivity.InMultiplayerGame(info, osu, mods).GetStatus(), () => Is.EqualTo("Hovering circles with others"));
            AddAssert("playlist", () => new UserActivity.InPlaylistGame(info, osu, mods).GetStatus(), () => Is.EqualTo("Hovering circles"));
            AddAssert("daily challenge", () => new UserActivity.PlayingDailyChallenge(info, osu, mods).GetStatus(), () => Is.EqualTo("Hovering circles in daily challenge"));
        }

        private void assertStatus(Ruleset playedRuleset, Mod[] mods, string status)
        {
            AddStep("load player", () =>
            {
                ruleset = playedRuleset;
                LoadPlayer(mods);
            });
            AddUntilStep("player loaded", () => Player.IsLoaded && Player.IsCurrentScreen());
            AddAssert($"status is \"{status}\"", () => ((IOsuScreen)Player).Activity.Value?.GetStatus(), () => Is.EqualTo(status));
        }
    }
}
