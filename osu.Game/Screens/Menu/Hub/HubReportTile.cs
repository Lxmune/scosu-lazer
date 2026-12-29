// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// A preview of the newest unread report, or the latest report once it has been read.
    /// </summary>
    public partial class HubReportTile : HubTile
    {
        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [Resolved]
        private WeeklyReportProvider? provider { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        private readonly IBindable<IReadOnlyList<APIWeeklyReport>?> reports = new Bindable<IReadOnlyList<APIWeeklyReport>?>();
        private readonly Bindable<string> seenWeek = new Bindable<string>();
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();

        public HubReportTile()
        {
            Eyebrow.Text = MenuHubStrings.WeeklyReport.ToUpper();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (provider != null)
                reports.BindTo(provider.Reports);

            config.BindWith(OsuSetting.ScosuSeenWeeklyReport, seenWeek);

            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Schedule(refresh));
            seenWeek.BindValueChanged(_ => refresh());
            reports.BindValueChanged(_ => refresh(), true);
        }

        protected override void OnAccentHueChanged()
        {
            if (IsLoaded)
                refresh();
        }

        private void refresh()
        {
            if (reports.Value is not IReadOnlyList<APIWeeklyReport> list)
            {
                ShowPlaceholder(FontAwesome.Solid.FileAlt, api.IsLoggedIn ? MenuHubStrings.NoReport : MenuHubStrings.LogInForReport);
                return;
            }

            var unseen = ScosuMenuFormatting.FindUnseenReport(list, seenWeek.Value, DateTimeOffset.Now);

            // Only a report the user has already seen falls back to the latest one.
            var report = unseen ?? list.OrderByDescending(r => r.WeekStart, StringComparer.Ordinal).FirstOrDefault();

            if (report == null)
            {
                ShowPlaceholder(FontAwesome.Solid.FileAlt, MenuHubStrings.NoReport, empty: true);
                return;
            }

            ShowContent();

            if (DateTime.TryParseExact(report.WeekStart, @"yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start))
                SetEyebrowDetail(LocalisableString.Interpolate($@"{ScosuTextFormatting.Day(start)} – {ScosuTextFormatting.Day(start.AddDays(6))}"));

            var highlights = ScosuMenuFormatting.PickHighlights(report);
            var highlight = highlights.FirstOrDefault();

            Body.Add(new TruncatingSpriteText
            {
                RelativeSizeAxes = Axes.X,
                Text = highlight == null ? MenuHubStrings.WeekIsReady : ScosuMenuFormatting.HighlightText(highlight),
                Font = ScosuMenuStyle.Display(22),
                Colour = ScosuMenuStyle.VIOLET_INK,
            });

            foreach (var h in highlights.Skip(1).Take(report.HubMetrics == null ? 2 : 1))
            {
                Body.Add(new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = ScosuMenuFormatting.HighlightText(h),
                    Font = ScosuMenuStyle.Body(13),
                    Colour = ScosuMenuStyle.TEXT_DIM,
                });
            }

            if (report.HubMetrics is APIWeeklyReport.Metrics metrics)
            {
                var stats = new List<Drawable>
                {
                    stat(MenuHubStrings.PlayCount, metrics.Plays.ToString(@"N0")),
                    stat(MenuHubStrings.PersonalBests, metrics.PersonalBests.ToString(@"N0")),
                };

                if (metrics.RankChange is long change && !string.IsNullOrEmpty(metrics.MainMode))
                    stats.Add(stat(MenuHubStrings.ReportRankPlaces(metrics.MainMode), change.ToString(@"+#,0;-#,0;0")));

                Body.Add(new GridContainer
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 32,
                    Margin = new MarginPadding { Top = 3 },
                    Content = new[] { stats.ToArray() },
                });
            }

            SetFoot(FontAwesome.Solid.FileAlt, MenuHubStrings.ReadWeeklyReport, ScosuMenuStyle.VIOLET);
            SetAction(() => open(report, unseen != null));
        }

        private static Drawable stat(LocalisableString caption, string value) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Children = new Drawable[]
            {
                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = value, Font = ScosuMenuStyle.Body(15, FontWeight.SemiBold) },
                new TruncatingSpriteText { RelativeSizeAxes = Axes.X, Text = caption, Font = ScosuMenuStyle.Body(10), Colour = ScosuMenuStyle.TEXT_DIM },
            },
        };

        private void open(APIWeeklyReport report, bool wasUnseen)
        {
            game?.OpenUrlExternally($@"{api.Endpoints.WebsiteUrl}/weekly-reports/{report.WeekStart}");

            // Same as the corner card: opening the report counts as seeing it.
            if (wasUnseen && string.CompareOrdinal(report.WeekStart, seenWeek.Value) > 0)
                seenWeek.Value = report.WeekStart;
        }
    }
}
