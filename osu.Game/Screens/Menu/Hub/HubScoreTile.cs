// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu.Hub
{
    public partial class HubScoreTile : HubTile
    {
        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private ScoreSummaryProvider? provider { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        private readonly HubProfileProvider profile;
        private readonly IBindable<APIScoreSummary?> summary = new Bindable<APIScoreSummary?>();
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();

        private int days = 7;

        private OsuSpriteText? totalText;
        private OsuSpriteText? gainText;
        private Drawable? rangeControls;
        private Container? historyChart;
        private FillFlowContainer? rankedSummary;

        public HubScoreTile(HubProfileProvider profile)
        {
            this.profile = profile;
            Eyebrow.Text = MenuHubStrings.TotalScore.ToUpper();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (provider != null)
                summary.BindTo(provider.Summary);

            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Schedule(refresh));
            summary.BindValueChanged(_ => refresh(), true);
            profile.User.BindValueChanged(_ => refresh());
        }

        protected override void OnAccentHueChanged()
        {
            if (IsLoaded)
                refresh();
        }

        private void refresh()
        {
            totalText = null;
            gainText = null;
            rangeControls = null;
            historyChart = null;
            rankedSummary = null;

            var history = summary.Value?.History;
            long? total = history?.TotalScore ?? profile.User.Value?.Statistics.TotalScore;

            if (!api.IsLoggedIn || apiState.Value != APIState.Online || total == null)
            {
                ShowPlaceholder(FontAwesome.Solid.ChartLine, api.IsLoggedIn ? MenuHubStrings.ScoreUnavailable : MenuHubStrings.LogInForScore);
                return;
            }

            ShowContent();
            SetBackground(new Box { RelativeSizeAxes = Axes.Both, Colour = ScosuMenuStyle.VIOLET.Opacity(0.07f) }, 0);
            SetAction(() => game?.ShowUser(api.LocalUser.Value));

            Body.Add(totalText = new OsuSpriteText
            {
                Text = total.Value.ToString(@"N0"),
                Font = ScosuMenuStyle.Display(history?.Daily is { Count: > 0 } ? 34 : 40),
            });

            if (history?.Daily is not { Count: > 0 } daily)
            {
                showRankedScore();
                return;
            }

            var window = daily.TakeLast(days).ToArray();
            long gain = window.Sum(day => day.Score);

            Body.Add(new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 23,
                Children = new Drawable[]
                {
                    gainText = new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = $@"+{gain:N0}",
                        Font = ScosuMenuStyle.Body(14),
                        Colour = HubTileButton.Mint,
                    },
                    rangeControls = new FillFlowContainer
                    {
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(4, 0),
                        Children = new Drawable[]
                        {
                            rangeButton(7),
                            rangeButton(30),
                        },
                    },
                },
            });

            var chart = new Container { RelativeSizeAxes = Axes.X, Height = 34, Margin = new MarginPadding { Top = 3 } };
            long max = Math.Max(1, window.Max(day => day.Score));

            for (int i = 0; i < window.Length; i++)
            {
                chart.Add(new ScoreBar(window[i], i == window.Length - 1 ? HubTileButton.Mint : ScosuMenuStyle.VIOLET)
                {
                    RelativeSizeAxes = Axes.Both,
                    RelativePositionAxes = Axes.X,
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    X = (i + 0.12f) / window.Length,
                    Width = 0.76f / window.Length,
                    Height = Math.Max(0.055f, (float)window[i].Score / max),
                });
            }

            Body.Add(historyChart = chart);
            Body.Add(new Box { RelativeSizeAxes = Axes.X, Height = 1, Colour = ScosuMenuStyle.OUTLINE });
            Body.Add(new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 14,
                Children = new[] { dateLabel(window[0].Day, Anchor.TopLeft), dateLabel(window[^1].Day, Anchor.TopRight) },
            });
        }

        // Older servers can supply ranked totals without the daily total-score series.
        private void showRankedScore()
        {
            var stats = profile.User.Value?.Statistics;
            var week = summary.Value?.Week;

            if (stats == null && week == null)
                return;

            var metrics = new List<Drawable>(2);

            if (stats != null)
                metrics.Add(rankedStat(MenuHubStrings.RankedScore, stats.RankedScore.ToString(@"N0")));
            if (week != null)
                metrics.Add(rankedStat(MenuHubStrings.RankedScoreThisWeek, $@"+{week.RankedScore:N0}"));

            Body.Add(rankedSummary = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 9),
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.X, Height = 1, Colour = ScosuMenuStyle.OUTLINE },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 39,
                        Content = new[] { metrics.ToArray() },
                    },
                },
            });
        }

        private static Drawable rankedStat(LocalisableString label, string value) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Children = new Drawable[]
            {
                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = label, Font = ScosuMenuStyle.Body(10), Colour = ScosuMenuStyle.TEXT_DIM },
                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = value, Font = ScosuMenuStyle.Body(18, FontWeight.SemiBold) },
            },
        };

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            fitText(totalText, Body.DrawWidth);
            if (rangeControls != null)
                fitText(gainText, Body.DrawWidth - rangeControls.DrawWidth - 8);

            float spare = AvailableBodyHeight - Body.DrawHeight;
            if (historyChart != null)
                historyChart.Height = Math.Clamp(spare + historyChart.Height, 28, 72);

            if (rankedSummary != null)
                rankedSummary.Margin = new MarginPadding { Top = Math.Clamp(spare + rankedSummary.Margin.Top - 12, 6, 32) };
        }

        private static void fitText(OsuSpriteText? text, float width)
        {
            if (text == null || text.DrawWidth <= 0)
                return;

            var scale = new Vector2(Math.Clamp(width / text.DrawWidth, 0.1f, 1));
            if (text.Scale != scale)
                text.Scale = scale;
        }

        private Drawable rangeButton(int range) => new HubTileButton(MenuHubStrings.ScoreHistoryDays(range), () =>
        {
            days = range;
            refresh();
        }, highlighted: days == range);

        private static OsuSpriteText dateLabel(DateTime date, Anchor anchor) => new OsuSpriteText
        {
            Anchor = anchor,
            Origin = anchor,
            Text = ScosuTextFormatting.Day(date),
            Font = ScosuMenuStyle.Body(10),
            Colour = ScosuMenuStyle.TEXT_DIM,
        };

        private partial class ScoreBar : CompositeDrawable, IHasTooltip
        {
            public LocalisableString TooltipText { get; }

            public ScoreBar(APIScoreSummary.DailyTotal day, Color4 colour)
            {
                TooltipText = MenuHubStrings.ScoreHistoryPoint(ScosuTextFormatting.Day(day.Day), day.Score.ToLocalisableString(@"N0"));
                InternalChild = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colour.Opacity(0.76f),
                };
            }
        }
    }
}
