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
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Extensions;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Overlays.Rankings;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Dashboard.Now
{
    /// <summary>
    /// scosu: the local user's place on the global (or country) ranking: the two players just above and below them, with the gap to each,
    /// and a nudge when the one just below is playing right now.
    /// Ranked by ranked score on servers that rank plays by osu!stable score, by pp elsewhere.
    /// In the mode selected in the game, with Relax and Autopilot apart like on the rankings (see <see cref="RelaxLeaderboards"/>).
    /// </summary>
    public partial class NowLadder : CompositeDrawable
    {
        private const int page_size = 50;
        private const int around = 2;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private IBindable<IReadOnlyList<Mod>> mods { get; set; } = null!;

        [Resolved]
        private LocalUserStatisticsProvider? statisticsProvider { get; set; }

        [Resolved]
        private MetadataClient? metadataClient { get; set; }

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private readonly Bindable<bool> country = new Bindable<bool>();

        private OsuSpriteText heading = null!;
        private FillFlowContainer rows = null!;
        private TruncatingSpriteText note = null!;
        private NowPill globalPill = null!;
        private NowPill countryPill = null!;

        private readonly List<GetUserRankingsRequest> requests = new List<GetUserRankingsRequest>();

        private readonly IBindableDictionary<int, UserPresence> presences = new BindableDictionary<int, UserPresence>();
        private readonly IBindableDictionary<int, UserPresence> friendPresences = new BindableDictionary<int, UserPresence>();

        private (APIUser user, double lead)? chaser;

        /// <summary>
        /// The leaderboard shown.
        /// </summary>
        private RulesetInfo board = null!;

        public NowLadder()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 10;

            InternalChildren = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background3,
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(14),
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        heading = NowDisplay.Label(ScosuDashboardStrings.LadderGlobal, colourProvider),
                        rows = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 2),
                        },
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Margin = new MarginPadding { Top = 4 },
                            Children = new Drawable[]
                            {
                                globalPill = new NowPill(ScosuDashboardStrings.Global, () => country.Value = false),
                                countryPill = new NowPill(ScosuDashboardStrings.Country, () => country.Value = true),
                            },
                        },
                        note = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                            Colour = colours.Red1,
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            country.BindValueChanged(c =>
            {
                globalPill.Selected = !c.NewValue;
                countryPill.Selected = c.NewValue;
                refresh();
            }, true);

            ruleset.BindValueChanged(_ => refresh());
            mods.BindValueChanged(_ =>
            {
                if (NowDisplay.SelectedLeaderboard(ruleset.Value, mods.Value, api).ShortName != board.ShortName)
                    refresh();
            });

            // They are fetched after logging in, and again after each play.
            if (statisticsProvider != null)
                statisticsProvider.StatisticsUpdated += onStatisticsUpdated;

            if (metadataClient != null)
            {
                presences.BindTo(metadataClient.UserPresences);
                presences.BindCollectionChanged((_, _) => Scheduler.AddOnce(updateNote));
                friendPresences.BindTo(metadataClient.FriendPresences);
                friendPresences.BindCollectionChanged((_, _) => Scheduler.AddOnce(updateNote));
            }
        }

        private void onStatisticsUpdated(UserStatisticsUpdate update) => Schedule(() =>
        {
            if (update.Ruleset.ShortName == board.ShortName)
                refresh();
        });

        private void refresh()
        {
            cancel();
            rows.Clear();
            chaser = null;
            updateNote();

            board = NowDisplay.SelectedLeaderboard(ruleset.Value, mods.Value, api);

            var scope = country.Value ? ScosuDashboardStrings.LadderCountry : ScosuDashboardStrings.LadderGlobal;
            heading.Text = LocalisableString.Interpolate($@"{scope} · {board.Name}").ToUpper();

            // The user's own statistics are those of the mode on their profile, which may be another one.
            var stats = statisticsProvider == null ? api.LocalUser.Value.Statistics : statisticsProvider.GetStatisticsFor(board);

            // On their way (see onStatisticsUpdated()).
            if (stats == null && api.IsLoggedIn && (board.IsLegacyRuleset() || board.GetRelaxLeaderboardMod() != null))
                return;

            int? rank = country.Value ? stats?.CountryRank : stats?.GlobalRank;

            if (rank is not int r || r <= 0)
            {
                showMessage(ScosuDashboardStrings.NotOnLadder);
                return;
            }

            int page = (r - 1) / page_size + 1;
            int index = (r - 1) % page_size;

            var pages = new List<int> { page };
            if (index < around && page > 1)
                pages.Insert(0, page - 1);
            if (index >= page_size - around)
                pages.Add(page + 1);

            var results = new SortedDictionary<int, List<UserStatistics>>();

            foreach (int p in pages)
            {
                var req = new GetUserRankingsRequest(board, api.Endpoints.RanksByStableScore ? UserRankingsType.Score : UserRankingsType.Performance, p,
                    country.Value ? api.LocalUser.Value.CountryCode : CountryCode.Unknown);

                req.Success += response =>
                {
                    if (!requests.Contains(req))
                        return;

                    results[p] = response.Users ?? new List<UserStatistics>();

                    if (results.Count == pages.Count)
                        show(results.SelectMany(kv => kv.Value).ToList());
                };
                req.Failure += _ =>
                {
                    if (requests.Contains(req))
                        showMessage(ScosuDashboardStrings.LadderUnavailable);
                };

                requests.Add(req);
                api.Queue(req);
            }
        }

        private void show(List<UserStatistics> ranking)
        {
            requests.Clear();
            rows.Clear();

            int me = ranking.FindIndex(s => s.User?.Id == api.LocalUser.Value.Id);

            if (me < 0)
            {
                showMessage(ScosuDashboardStrings.NotOnLadder);
                return;
            }

            double mine = value(ranking[me]);
            int first = Math.Max(0, me - around);
            int last = Math.Min(ranking.Count - 1, me + around);

            for (int i = first; i <= last; i++)
            {
                var entry = ranking[i];
                int position = (country.Value ? entry.CountryRank : entry.GlobalRank) ?? i + 1;
                double gap = value(entry) - mine;

                rows.Add(new LadderRow(entry.User!, position, i == me, i == me ? formatValue(mine) : (gap > 0 ? @"+" : @"−") + formatShort(Math.Abs(gap)),
                    i == me - 1 ? colours.Yellow : colourProvider.Content2, !country.Value));

                if (i == me - 1)
                    rows.Add(gapLine(ScosuDashboardStrings.ToPass(formatValue(gap), entry.User!.Username)));
            }

            chaser = me + 1 < ranking.Count && ranking[me + 1].User is APIUser below ? (below, mine - value(ranking[me + 1])) : null;
            updateNote();
        }

        private void updateNote()
        {
            note.Text = chaser is (APIUser user, double lead) && metadataClient?.GetPresence(user.Id)?.Activity is UserActivity.InGame
                ? ScosuDashboardStrings.ChaserPlaying(user.Username, formatShort(lead))
                : default;
        }

        private double value(UserStatistics s) => api.Endpoints.RanksByStableScore ? s.RankedScore : (double)(s.PP ?? 0);

        private string formatValue(double v) => api.Endpoints.RanksByStableScore ? v.ToString(@"N0") : $@"{v:N0}pp";

        private string formatShort(double v)
        {
            if (!api.Endpoints.RanksByStableScore)
                return $@"{v:N0}pp";

            return v switch
            {
                >= 1_000_000 => $@"{v / 1_000_000:0.#}M",
                >= 1_000 => $@"{v / 1_000:0.#}K",
                _ => v.ToString(@"N0"),
            };
        }

        private Drawable gapLine(LocalisableString text) => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Padding = new MarginPadding { Left = 52 },
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Y,
                    Width = 2,
                    Colour = Color4.White.Opacity(0.15f),
                },
                new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Padding = new MarginPadding { Left = 10, Vertical = 3 },
                    Text = text,
                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                    Colour = colourProvider.Content2,
                },
            },
        };

        private void showMessage(LocalisableString text)
        {
            requests.Clear();
            rows.Child = new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 13))
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Text = text,
                Colour = colourProvider.Content2,
            };
        }

        private void cancel()
        {
            foreach (var req in requests)
                req.Cancel();
            requests.Clear();
        }

        protected override void Dispose(bool isDisposing)
        {
            cancel();

            if (statisticsProvider != null)
                statisticsProvider.StatisticsUpdated -= onStatisticsUpdated;

            base.Dispose(isDisposing);
        }

        private partial class LadderRow : OsuClickableContainer
        {
            private readonly APIUser user;

            [Resolved]
            private OsuGame? game { get; set; }

            [Resolved]
            private OverlayColourProvider colourProvider { get; set; } = null!;

            private readonly int position;
            private readonly bool isMe;
            private readonly string gap;
            private readonly Color4 gapColour;
            private readonly bool isGlobal;

            public LadderRow(APIUser user, int position, bool isMe, string gap, Color4 gapColour, bool isGlobal)
            {
                this.user = user;
                this.position = position;
                this.isMe = isMe;
                this.gap = gap;
                this.gapColour = gapColour;
                this.isGlobal = isGlobal;

                RelativeSizeAxes = Axes.X;
                Height = 36;
                Masking = true;
                CornerRadius = 8;
                Action = () => game?.ShowUser(user);
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = isMe ? colourProvider.Highlight1.Opacity(0.2f) : Color4.Transparent,
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.Y,
                        Width = 3,
                        Colour = colourProvider.Highlight1,
                        Alpha = isMe ? 1 : 0,
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 8 },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 48),
                            new Dimension(GridSizeMode.Absolute, 32),
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = $@"#{position:N0}",
                                    Font = OsuFont.GetFont(size: 14, weight: FontWeight.Bold),
                                    Colour = isGlobal ? GlobalRankColours.Flat(position) : isMe ? Color4.White : colourProvider.Content2,
                                },
                                new UpdateableAvatar(user, isInteractive: false)
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(24),
                                    Masking = true,
                                    CornerRadius = 6,
                                },
                                new TruncatingSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    RelativeSizeAxes = Axes.X,
                                    Padding = new MarginPadding { Right = 6 },
                                    Text = isMe ? ScosuDashboardStrings.You : user.Username,
                                    Font = OsuFont.GetFont(size: 14, weight: isMe ? FontWeight.Bold : FontWeight.SemiBold),
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Text = gap,
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = gapColour,
                                },
                            },
                        },
                    },
                };
            }

            protected override bool OnHover(HoverEvent e)
            {
                if (!isMe)
                    this.FadeColour(Color4.White.Opacity(0.85f), 100);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                this.FadeColour(Color4.White, 100);
                base.OnHoverLost(e);
            }
        }
    }

    /// <summary>
    /// scosu: the local user's place among their friends by ranked score gained this week (on servers that rank by osu!stable score).
    /// </summary>
    public partial class NowWeekPanel : CompositeDrawable
    {
        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private IBindable<IReadOnlyList<Mod>> mods { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        private string? shownLeaderboard;

        private OsuSpriteText heading = null!;
        private TruncatingSpriteText place = null!;
        private TruncatingSpriteText behind = null!;
        private Box bar = null!;

        private GetGainedRankingsRequest? request;

        public NowWeekPanel()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 10;

            InternalChildren = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background3,
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(14),
                    Spacing = new Vector2(0, 4),
                    Children = new Drawable[]
                    {
                        heading = NowDisplay.Label(ScosuDashboardStrings.WeekFriends, colourProvider),
                        place = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                        },
                        behind = new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                            Colour = colourProvider.Content2,
                        },
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 5,
                            Masking = true,
                            CornerRadius = 2.5f,
                            Margin = new MarginPadding { Top = 4 },
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = Color4.White.Opacity(0.1f),
                                },
                                bar = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Width = 0,
                                    Colour = colourProvider.Highlight1,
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
            ruleset.BindValueChanged(_ => refresh(), true);
            mods.BindValueChanged(_ =>
            {
                if (NowDisplay.SelectedLeaderboard(ruleset.Value, mods.Value, api).ShortName != shownLeaderboard)
                    refresh();
            });
        }

        private void refresh()
        {
            request?.Cancel();

            var board = NowDisplay.SelectedLeaderboard(ruleset.Value, mods.Value, api);
            shownLeaderboard = board.ShortName;
            heading.Text = LocalisableString.Interpolate($@"{ScosuDashboardStrings.WeekFriends} · {board.Name}").ToUpper();

            var req = request = new GetGainedRankingsRequest(board, GainedRankingsPeriod.Week, RankingsSortCriteria.Friends);
            req.Success += response =>
            {
                if (req != request)
                    return;

                show(response.Ranking);
            };
            api.Queue(req);
        }

        private void show(List<APIGainedRanking> ranking)
        {
            int me = ranking.FindIndex(r => r.User.Id == api.LocalUser.Value.Id);

            if (me < 0 || ranking[me].RankedScore <= 0)
            {
                place.Text = ScosuDashboardStrings.WeekNone;
                behind.Text = default;
                bar.ResizeWidthTo(0, 300, Easing.OutQuint);
                return;
            }

            long mine = ranking[me].RankedScore;
            place.Text = ScosuDashboardStrings.WeekPlace(ordinal(me + 1), ranking.Count, mine.ToString(@"N0"));
            behind.Text = me == 0
                ? ScosuDashboardStrings.WeekLeading
                : ScosuDashboardStrings.WeekBehind((ranking[me - 1].RankedScore - mine).ToString(@"N0"), ranking[me - 1].User.Username);

            long top = Math.Max(1, ranking[0].RankedScore);
            bar.ResizeWidthTo((float)mine / top, 300, Easing.OutQuint);
        }

        private static LocalisableString ordinal(int n) => (n % 100) switch
        {
            11 or 12 or 13 => ScosuDashboardStrings.OrdinalTh(n),
            _ => (n % 10) switch
            {
                1 => n == 1 ? ScosuDashboardStrings.OrdinalFirst(n) : ScosuDashboardStrings.OrdinalSt(n),
                2 => ScosuDashboardStrings.OrdinalNd(n),
                3 => ScosuDashboardStrings.OrdinalRd(n),
                _ => ScosuDashboardStrings.OrdinalTh(n),
            },
        };

        protected override void Dispose(bool isDisposing)
        {
            request?.Cancel();
            base.Dispose(isDisposing);
        }
    }
}
