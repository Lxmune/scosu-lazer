// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Toolbar
{
    /// <summary>
    /// scosu: the local user's total ranked score on the leaderboard the selected ruleset and mods play on (Relax and Autopilot have their
    /// own, see <see cref="RelaxLeaderboards"/>), shortened ("48.1B") on the left of their name in <see cref="ToolbarUserButton"/>; the tooltip has
    /// the whole number and their rank. Updated after every submitted play; opens their profile on click.
    /// Hidden (taking no room) while logged out or before the server has answered.
    /// </summary>
    public partial class ToolbarRankedScore : OsuClickableContainer
    {
        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private IBindable<IReadOnlyList<Mod>> mods { get; set; } = null!;

        [Resolved]
        private LocalUserStatisticsProvider? statisticsProvider { get; set; }

        [Resolved]
        private UserProfileOverlay? profile { get; set; }

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();

        private Container content = null!;
        private Box hoverBackground = null!;
        private Container iconHolder = null!;
        private OsuSpriteText value = null!;

        private RulesetInfo? leaderboard;
        private string? iconFor;

        public ToolbarRankedScore()
        {
            AutoSizeAxes = Axes.Both;

            // Always updated (a hidden drawable isn't, and the statistics arrive while it is); only its content is hidden, which
            // then takes no room in the toolbar.
            AlwaysPresent = true;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                content = new Container
                {
                    AutoSizeAxes = Axes.Both,
                    Alpha = 0,
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 4,
                            Child = hoverBackground = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = OsuColour.Gray(80).Opacity(180),
                                Blending = BlendingParameters.Additive,
                                Alpha = 0,
                            },
                        },
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Padding = new MarginPadding { Horizontal = 6, Vertical = 4 },
                            Children = new Drawable[]
                            {
                                iconHolder = new Container
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(16),
                                },
                                value = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 18, weight: FontWeight.Bold),
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Schedule(updateDisplay));
            ruleset.BindValueChanged(_ => updateDisplay());
            mods.BindValueChanged(_ => updateDisplay());

            if (statisticsProvider != null)
                statisticsProvider.StatisticsUpdated += onStatisticsUpdated;

            updateDisplay();
        }

        private void onStatisticsUpdated(UserStatisticsUpdate update) => Schedule(updateDisplay);

        private void updateDisplay()
        {
            leaderboard = ruleset.Value?.GetLeaderboardRuleset(mods.Value.Select(m => m.Acronym));
            var statistics = leaderboard == null || api.State.Value != APIState.Online ? null : statisticsProvider?.GetStatisticsFor(leaderboard);

            if (leaderboard == null || statistics == null || !api.Endpoints.RanksByStableScore)
            {
                content.FadeOut(200, Easing.OutQuint);
                return;
            }

            if (iconFor != ruleset.Value!.ShortName)
            {
                iconFor = ruleset.Value.ShortName;
                var instance = ruleset.Value.CreateInstance();
                iconHolder.Child = instance.CreateIcon().With(icon =>
                {
                    icon.RelativeSizeAxes = Axes.Both;
                    icon.Size = Vector2.One;
                    icon.Colour = Color4.White.Opacity(0.8f);
                });
            }

            string score = statistics.RankedScore.ToString(@"N0");
            value.Text = score;
            TooltipText = statistics.GlobalRank is int rank
                ? ScosuMenuStrings.RankedScoreTooltipRank(leaderboard.Name, score, rank.ToString(@"N0"))
                : ScosuMenuStrings.RankedScoreTooltip(leaderboard.Name, score);

            content.FadeIn(200, Easing.OutQuint);
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (api.IsLoggedIn && content.Alpha > 0)
                profile?.ShowUser(api.LocalUser.Value, leaderboard);

            return base.OnClick(e);
        }

        protected override bool OnHover(HoverEvent e)
        {
            hoverBackground.FadeIn(200);
            base.OnHover(e);

            // The user button around it isn't lit up (nor its tooltip shown) as well.
            return true;
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hoverBackground.FadeOut(200);
            base.OnHoverLost(e);
        }

        protected override HoverSounds CreateHoverSounds(HoverSampleSet sampleSet) => new HoverClickSounds(sampleSet);

        protected override void Dispose(bool isDisposing)
        {
            if (statisticsProvider != null)
                statisticsProvider.StatisticsUpdated -= onStatisticsUpdated;

            base.Dispose(isDisposing);
        }
    }
}
