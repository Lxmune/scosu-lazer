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
using osu.Framework.Screens;
using osu.Framework.Threading;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Containers.Markdown;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.Profile.Header.Components;
using osu.Game.Rulesets;
using osu.Game.Users;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Select;
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.ScosuEvent
{
    /// <summary>
    /// The scosu event's page: its countdown, the local user's standing and objectives, the ranking by ranked score gained
    /// and the profile titles it gives (scosu-rust's services/events/).
    /// </summary>
    public partial class ScosuEventOverlay : OnlineOverlay<ScosuEventHeader>
    {
        private const float horizontal_padding = 40;
        private const float card_padding = 18;
        private const float left_column_width = 0.575f;

        /// <summary>
        /// What fits side by side in the page's width.
        /// </summary>
        private (bool twoColumns, bool wideBanner, bool twoObjectives) layout = (true, true, true);

        /// <summary>
        /// Rows under the podium; the local user's row is added below them when they rank lower.
        /// </summary>
        private const int rows_shown = 5;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private ScosuEventProvider? eventProvider { get; set; }

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        /// <summary>
        /// The mode whose ranking the page shows, when the event ranks each mode apart: the current ruleset's at first.
        /// </summary>
        private string? selectedMode;

        /// <summary>
        /// The player's standing and the ranking, which change with <see cref="selectedMode"/>.
        /// </summary>
        private Container standingSlot = null!;

        private Container rankingSlot = null!;

        private readonly IBindable<APIScosuEvent?> currentEvent = new Bindable<APIScosuEvent?>();
        private readonly IBindable<bool> fetching = new Bindable<bool>();

        private APIScosuEvent? shown;

        /// <summary>
        /// Whether the page shows an event, or that there is none (rather than nothing yet).
        /// </summary>
        private bool displayed;
        private ScheduledDelegate? ticker;

        private readonly Container body;

        private readonly List<OsuSpriteText> countdownValues = new List<OsuSpriteText>();

        public ScosuEventOverlay()
            : base(OverlayColourScheme.Purple)
        {
            Child = body = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
            };
        }

        internal void ShowStandings()
        {
            Show();
            ScheduleAfterChildren(() =>
            {
                if (shown != null && State.Value == Visibility.Visible)
                    ScrollFlow.ScrollIntoView(rankingSlot);
            });
        }

        protected override ScosuEventHeader CreateHeader() => new ScosuEventHeader();

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (eventProvider == null)
                return;

            currentEvent.BindTo(eventProvider.Event);
            fetching.BindTo(eventProvider.Fetching);

            // Built only while the page shows: opening it shows the latest.
            currentEvent.BindValueChanged(e =>
            {
                if (State.Value == Visibility.Visible)
                    display(e.NewValue);
            });
            fetching.BindValueChanged(f =>
            {
                if (f.NewValue)
                    return;

                Loading.Hide();
                if (State.Value == Visibility.Visible && !displayed)
                    display(currentEvent.Value);
            });
        }

        protected override void PopIn()
        {
            base.PopIn();

            // What is known so far, while the ranking is fetched again. Only a first load covers the page.
            if (currentEvent.Value != null || !fetching.Value)
                display(currentEvent.Value);
            else
                Loading.Show();

            eventProvider?.Refresh();
        }

        protected override void Update()
        {
            base.Update();

            float width = body.DrawWidth - horizontal_padding * 2;

            if (width <= 0)
                return;

            bool twoColumns = width >= 950;
            float leftCard = (twoColumns ? width * left_column_width : width) - card_padding * 2;
            var newLayout = (twoColumns, width >= 770, leftCard >= 480);

            if (newLayout == layout)
                return;

            layout = newLayout;

            if (displayed && shown != null)
                display(shown);
        }

        private void display(APIScosuEvent? ev)
        {
            displayed = true;

            ticker?.Cancel();
            ticker = null;
            countdownValues.Clear();
            shown = ev;

            if (ev == null)
            {
                body.Child = new OsuSpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Text = ScosuEventStrings.None,
                    Font = OsuFont.GetFont(size: 18),
                    Margin = new MarginPadding { Vertical = 60 },
                };
                return;
            }

            var accent = EventDisplay.Accent(ev);
            var accentText = EventDisplay.Lifted(accent);

            if (ev.Rankings.All(r => r.Mode == null || r.Mode != selectedMode))
                selectedMode = ev.RankingFor(ruleset.Value.ShortName).Mode;

            standingSlot = new Container { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y };
            rankingSlot = new Container { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y };
            showRanking(ev, accent, accentText);

            body.Child = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Children = new[]
                {
                    createBanner(ev, accent, accentText),
                    new Box
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 3,
                        Colour = accent,
                    },
                    createColumns(ev, accent, accentText),
                },
            };

            updateCountdown();
            ticker = Scheduler.AddDelayed(updateCountdown, 1000, true);
        }

        private Drawable createColumns(APIScosuEvent ev, Color4 accent, Color4 accentText)
        {
            var padding = new MarginPadding { Horizontal = horizontal_padding, Vertical = 16 };

            if (!layout.twoColumns)
            {
                return column(
                    createRecap(ev, accentText),
                    standingSlot,
                    rankingSlot,
                    createObjectives(ev, accent, accentText),
                    createRewards(ev, accentText),
                    createAbout(ev, accentText)).With(d => d.Padding = padding);
            }

            return new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = padding,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.Relative, left_column_width),
                    new Dimension(GridSizeMode.Absolute, 18),
                    new Dimension(),
                },
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    new[]
                    {
                        column(
                            createRecap(ev, accentText),
                            standingSlot,
                            createObjectives(ev, accent, accentText),
                            createAbout(ev, accentText)),
                        Empty(),
                        column(
                            rankingSlot,
                            createRewards(ev, accentText)),
                    },
                },
            };
        }

        #region The banner

        private Drawable createBanner(APIScosuEvent ev, Color4 accent, Color4 accentText)
        {
            var banner = new Container
            {
                RelativeSizeAxes = Axes.X,
                Masking = true,
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = ColourProvider.Background4,
                },
            };

            if (ev.Appearance.BannerUrl is string url)
                banner.Add(EventDisplay.Picture(url, ev.Appearance.BannerDim));

            var chips = new List<LocalisableString> { LocalisableString.Interpolate($@"{EventDisplay.Day(ev.StartsAt)} – {EventDisplay.Day(ev.EndsAt)}") };
            chips.AddRange(ev.Rules.Select(rule => (LocalisableString)rule));

            var title = new FillFlowContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
                Children = new Drawable[]
                {
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(10, 0),
                        Children = new[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = ScosuEventStrings.Label.ToUpper(),
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                                Colour = accentText,
                            },
                            EventDisplay.StatusPill(ev).With(d =>
                            {
                                d.Anchor = Anchor.CentreLeft;
                                d.Origin = Anchor.CentreLeft;
                            }),
                        },
                    },
                    new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 46, weight: FontWeight.SemiBold))
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Text = ev.Title,
                    },
                    ev.Tagline is string tagline
                        ? new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 15))
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Text = tagline,
                            Colour = colours.GrayE,
                        }
                        : Empty(),
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Full,
                        Spacing = new Vector2(8),
                        Margin = new MarginPadding { Top = 6 },
                        // With a ranking per mode, each counts its own players (in the ranking's card).
                        ChildrenEnumerable = chips
                                             .Select(text => (LocalisableString)text)
                                             .Concat(ev.Rankings.Count > 1
                                                 ? Enumerable.Empty<LocalisableString>()
                                                 : new[] { ScosuEventStrings.Players(ev.PlayerCount.ToLocalisableString(@"N0")) })
                                             .Select(text => chip(text, 12, Color4.Black.Opacity(0.45f), 8)),
                    },
                },
            };

            if (!layout.wideBanner)
            {
                // Too narrow for both: the countdown goes below, and the banner is as high as they need.
                banner.AutoSizeAxes = Axes.Y;
                banner.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 16),
                    Padding = new MarginPadding { Horizontal = horizontal_padding, Vertical = 24 },
                    Children = new[]
                    {
                        title.With(d =>
                        {
                            d.Anchor = Anchor.TopLeft;
                            d.Origin = Anchor.TopLeft;
                        }),
                        createCountdown(ev, accent).With(d =>
                        {
                            d.Anchor = Anchor.TopLeft;
                            d.Origin = Anchor.TopLeft;
                        }),
                    },
                });

                return banner;
            }

            banner.Height = 230;
            banner.Add(new GridContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = new MarginPadding { Horizontal = horizontal_padding, Bottom = 24 },
                ColumnDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(GridSizeMode.Absolute, 40),
                    new Dimension(GridSizeMode.Absolute, 330),
                },
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    new[]
                    {
                        title,
                        Empty(),
                        createCountdown(ev, accent),
                    },
                },
            });

            return banner;
        }

        private Drawable createCountdown(APIScosuEvent ev, Color4 accent)
        {
            if (EventDisplay.CountdownTarget(ev) is not DateTimeOffset target)
            {
                return new OsuSpriteText
                {
                    Anchor = Anchor.BottomRight,
                    Origin = Anchor.BottomRight,
                    Text = ScosuEventStrings.EndedOn(EventDisplay.DayAndTime(ev.EndsAt)),
                    Font = OsuFont.GetFont(size: 15),
                };
            }

            var units = new[] { ScosuEventStrings.Days, ScosuEventStrings.Hours, ScosuEventStrings.Minutes, ScosuEventStrings.Seconds };

            var flow = new FillFlowContainer
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Children = new[]
                        {
                            heading(EventDisplay.CountdownLabel(ev).ToUpper(), colours.Yellow, 12),
                            new OsuSpriteText
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                Text = EventDisplay.DayAndTime(target),
                                Font = OsuFont.GetFont(size: 12),
                                Colour = colours.GrayD,
                            },
                        },
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                        Content = new[]
                        {
                            units.Select(unit => (Drawable)new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Padding = new MarginPadding { Horizontal = 4 },
                                Child = new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Masking = true,
                                    CornerRadius = 10,
                                    Children = new Drawable[]
                                    {
                                        new Box
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Colour = Color4.Black,
                                            Alpha = 0.5f,
                                        },
                                        new FillFlowContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Vertical,
                                            Padding = new MarginPadding { Vertical = 8 },
                                            Children = new Drawable[]
                                            {
                                                new OsuSpriteText
                                                {
                                                    Anchor = Anchor.TopCentre,
                                                    Origin = Anchor.TopCentre,
                                                    Font = OsuFont.GetFont(size: 30, weight: FontWeight.Light, fixedWidth: true),
                                                }.With(countdownValues.Add),
                                                new OsuSpriteText
                                                {
                                                    Anchor = Anchor.TopCentre,
                                                    Origin = Anchor.TopCentre,
                                                    Text = unit.ToUpper(),
                                                    Font = OsuFont.GetFont(size: 10, weight: FontWeight.Bold),
                                                    Colour = colours.GrayC,
                                                },
                                            },
                                        },
                                    },
                                },
                            }).ToArray(),
                        },
                    },
                },
            };

            if (ev.Status == ScosuEventStatus.Live)
            {
                double length = (ev.EndsAt - ev.StartsAt).TotalSeconds;
                double elapsed = (DateTimeOffset.Now - ev.StartsAt).TotalSeconds;
                int days = Math.Max(1, (int)Math.Ceiling(length / 86400));
                int day = Math.Clamp((int)(elapsed / 86400) + 1, 1, days);

                flow.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 4),
                    Children = new[]
                    {
                        EventDisplay.ProgressBar(accent, elapsed / length, 6),
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Text = ScosuEventStrings.Started(EventDisplay.Day(ev.StartsAt)),
                                    Font = OsuFont.GetFont(size: 11),
                                    Colour = colours.GrayD,
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.TopCentre,
                                    Origin = Anchor.TopCentre,
                                    Text = ScosuEventStrings.DayOf(day, days),
                                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.TopRight,
                                    Origin = Anchor.TopRight,
                                    Text = ScosuEventStrings.Ends(EventDisplay.Day(ev.EndsAt)),
                                    Font = OsuFont.GetFont(size: 11),
                                    Colour = colours.GrayD,
                                },
                            },
                        },
                    },
                });
            }

            return flow;
        }

        private void updateCountdown()
        {
            if (shown == null || EventDisplay.CountdownTarget(shown) is not DateTimeOffset target || countdownValues.Count != 4)
                return;

            var left = target - DateTimeOffset.Now;

            if (left < TimeSpan.Zero)
                left = TimeSpan.Zero;

            countdownValues[0].Text = ((int)left.TotalDays).ToString(@"00");
            countdownValues[1].Text = left.Hours.ToString(@"00");
            countdownValues[2].Text = left.Minutes.ToString(@"00");
            countdownValues[3].Text = left.Seconds.ToString(@"00");

            // The event just started or ended: the provider fetches what comes next.
            if (left == TimeSpan.Zero)
                ticker?.Cancel();
        }

        #endregion

        #region The left column

        /// <summary>
        /// Shows the player's standing and the ranking of <see cref="selectedMode"/>.
        /// </summary>
        private void showRanking(APIScosuEvent ev, Color4 accent, Color4 accentText)
        {
            var ranking = ev.RankingFor(selectedMode);
            standingSlot.Child = createStanding(ev, ranking, accent);
            rankingSlot.Child = createRanking(ev, ranking, accent, accentText);
        }

        private void selectRanking(string? mode)
        {
            if (shown == null || mode == selectedMode)
                return;

            selectedMode = mode;
            var accent = EventDisplay.Accent(shown);
            showRanking(shown, accent, EventDisplay.Lifted(accent));
        }

        private Drawable createStanding(APIScosuEvent ev, APIScosuEvent.ModeRanking ranking, Color4 accent)
        {
            if (ev.Me == null)
                return Empty();

            var me = ev.Me.In(ranking);

            Drawable rank = me.Rank is int position
                ? new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            Text = LocalisableString.Interpolate($@"#{position.ToLocalisableString(@"N0")}"),
                            Font = OsuFont.GetFont(size: 28, weight: FontWeight.Light),
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            Text = ScosuEventStrings.Of(ranking.PlayerCount.ToLocalisableString(@"N0")),
                            Font = OsuFont.GetFont(size: 14),
                            Colour = colours.GrayC,
                            Margin = new MarginPadding { Bottom = 4 },
                        },
                    },
                }
                : new OsuSpriteText
                {
                    Text = ScosuEventStrings.NotRanked,
                    Font = OsuFont.GetFont(size: 20, weight: FontWeight.Light),
                    Margin = new MarginPadding { Top = 6 },
                };

            Drawable next;
            Drawable? needed = null;

            if (me.Next is APIScoreSummary.NextRank toPass)
            {
                double fraction = (double)me.RankedScore / (me.RankedScore + toPass.RankedScoreNeeded);

                var toPassText = ScosuEventStrings.ToPass(toPass.Username, toPass.Rank.ToLocalisableString(@"N0"));

                next = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 4),
                    Children = new[]
                    {
                        // The tooltip has the name as the player writes it.
                        new FittedText(toPassText.ToUpper(), OsuFont.GetFont(size: 11, weight: FontWeight.Bold), toPassText) { Colour = colours.Yellow },
                        needed = new OsuSpriteText
                        {
                            Text = ScosuEventStrings.More(toPass.RankedScoreNeeded.ToLocalisableString(@"N0")),
                            Font = OsuFont.GetFont(size: 16, fixedWidth: true),
                        },
                        EventDisplay.ProgressBar(accent, fraction),
                    },
                };
            }
            else
            {
                next = new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 14))
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Text = me.Rank == 1 ? ScosuEventStrings.Leading : ScosuEventStrings.NotRankedHint,
                    Colour = me.Rank == 1 ? Color4.White : colours.GrayC,
                };
            }

            return card(new StandingLayout(
                stat(ScosuEventStrings.YourRank.ToUpper(), rank),
                stat(ScosuEventStrings.ScoreGained.ToUpper(), new OsuSpriteText
                {
                    Text = me.RankedScore.ToLocalisableString(@"N0"),
                    Font = OsuFont.GetFont(size: 28, weight: FontWeight.Light, fixedWidth: true),
                }),
                next,
                needed,
                new RoundedButton
                {
                    Text = ScosuEventStrings.PlayNow,
                    BackgroundColour = accent,
                    Action = PlayNow,
                },
                new RoundedButton
                {
                    Text = ScosuEventStrings.OnTheWebsite,
                    BackgroundColour = ColourProvider.Background3,
                    Action = openWebsite,
                }));
        }

        private Drawable createObjectives(APIScosuEvent ev, Color4 accent, Color4 accentText)
        {
            if (ev.Objectives.Count == 0)
                return Empty();

            var progress = ev.Me?.Objectives;

            return card(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new[]
                {
                    titleRow(ScosuEventStrings.Objectives, accentText,
                        ev.Me != null ? ScosuEventStrings.Completed(ev.Me.Completed, ev.Objectives.Count) : default, Color4.White, FontWeight.SemiBold),
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Full,
                        Spacing = new Vector2(0, 10),
                        // Two by two where they fit: each half pads its inner side, so the gap between the cards is 10.
                        ChildrenEnumerable = ev.Objectives.Select((objective, index) => new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Width = layout.twoObjectives ? 0.5f : 1,
                            AutoSizeAxes = Axes.Y,
                            Padding = !layout.twoObjectives ? new MarginPadding() : index % 2 == 0 ? new MarginPadding { Right = 5 } : new MarginPadding { Left = 5 },
                            Child = createObjective(objective, progress?.ElementAtOrDefault(index), accent, accentText),
                        }),
                    },
                },
            });
        }

        private Drawable createObjective(APIScosuEvent.Objective objective, APIScosuEvent.Progress? mine, Color4 accent, Color4 accentText)
        {
            bool done = mine?.Done == true;
            double fraction = mine != null && objective.Target > 0 ? (double)mine.Value / objective.Target : 0;

            // The target goes below when both numbers are long.
            var amount = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(5, 0),
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Text = mine?.Text ?? objective.TargetText,
                        Font = OsuFont.GetFont(size: 18, weight: FontWeight.Light),
                    },
                    new OsuSpriteText
                    {
                        Text = mine != null ? $@"/ {objective.TargetText}" : string.Empty,
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colours.GrayC,
                        Margin = new MarginPadding { Top = 4 },
                    },
                },
            };

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = 12,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White,
                        Alpha = 0.05f,
                    },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 8),
                        Padding = new MarginPadding { Horizontal = 14, Vertical = 12 },
                        Children = new[]
                        {
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                ColumnDimensions = new[]
                                {
                                    new Dimension(GridSizeMode.Absolute, 44),
                                    new Dimension(),
                                    new Dimension(GridSizeMode.AutoSize),
                                },
                                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize, minSize: 34) },
                                Content = new[]
                                {
                                    new Drawable[]
                                    {
                                        new Container
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Size = new Vector2(34),
                                            Masking = true,
                                            CornerRadius = 9,
                                            Children = new Drawable[]
                                            {
                                                new Box
                                                {
                                                    RelativeSizeAxes = Axes.Both,
                                                    Colour = done ? accent.Opacity(0.25f) : Color4.White.Opacity(0.08f),
                                                },
                                                new SpriteIcon
                                                {
                                                    Anchor = Anchor.Centre,
                                                    Origin = Anchor.Centre,
                                                    Size = new Vector2(15),
                                                    Icon = iconOf(objective.Kind),
                                                    Colour = done ? accentText : colours.GrayD,
                                                },
                                            },
                                        },
                                        new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 13, weight: FontWeight.Medium))
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Text = objective.Label,
                                        },
                                        done
                                            ? new CircularContainer
                                            {
                                                Anchor = Anchor.CentreRight,
                                                Origin = Anchor.CentreRight,
                                                Size = new Vector2(20),
                                                Masking = true,
                                                Margin = new MarginPadding { Left = 8 },
                                                Children = new Drawable[]
                                                {
                                                    new Box
                                                    {
                                                        RelativeSizeAxes = Axes.Both,
                                                        Colour = accent,
                                                    },
                                                    new SpriteIcon
                                                    {
                                                        Anchor = Anchor.Centre,
                                                        Origin = Anchor.Centre,
                                                        Size = new Vector2(10),
                                                        Icon = FontAwesome.Solid.Check,
                                                    },
                                                },
                                            }
                                            : Empty(),
                                    },
                                },
                            },
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                ColumnDimensions = new[]
                                {
                                    new Dimension(),
                                    new Dimension(GridSizeMode.AutoSize),
                                },
                                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                                Content = new[]
                                {
                                    new Drawable[]
                                    {
                                        amount,
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.BottomRight,
                                            Origin = Anchor.BottomRight,
                                            Text = mine == null ? string.Empty : done ? ScosuEventStrings.Done : $@"{Math.Floor(Math.Clamp(fraction, 0, 1) * 100)}%",
                                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                            Colour = done ? accentText : colours.GrayD,
                                            Margin = new MarginPadding { Left = 8, Bottom = 2 },
                                        },
                                    },
                                },
                            },
                            mine != null ? EventDisplay.ProgressBar(accent, fraction) : Empty(),
                        },
                    },
                },
            };
        }

        private static IconUsage iconOf(string kind) => kind switch
        {
            @"ranked_score_gained" or @"total_score_gained" => FontAwesome.Solid.ChartLine,
            @"plays" => FontAwesome.Solid.Play,
            @"playtime" => FontAwesome.Regular.Clock,
            @"full_combos" => FontAwesome.Solid.Star,
            @"ss_ranks" or @"s_ranks" => FontAwesome.Solid.Award,
            @"distinct_beatmaps" => FontAwesome.Solid.LayerGroup,
            _ => FontAwesome.Solid.Flag,
        };

        private Drawable createAbout(APIScosuEvent ev, Color4 accentText)
        {
            if (string.IsNullOrWhiteSpace(ev.Description) && ev.Rules.Count == 0)
                return Empty();

            return card(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Children = new[]
                {
                    heading(ScosuEventStrings.About.ToUpper(), accentText, 12),
                    string.IsNullOrWhiteSpace(ev.Description)
                        ? Empty()
                        : new OsuMarkdownContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Text = ev.Description,
                        },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Full,
                        Spacing = new Vector2(6),
                        ChildrenEnumerable = ev.Rules.Select(rule => chip(rule, 11, Color4.White.Opacity(0.07f), 7)),
                    },
                },
            });
        }

        #endregion

        #region The right column

        private Drawable createRanking(APIScosuEvent ev, APIScosuEvent.ModeRanking ranking, Color4 accent, Color4 accentText)
        {
            var content = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Child = titleRow(ScosuEventStrings.Ranking, accentText, ScosuEventStrings.RankingHint, colours.GrayC, FontWeight.Regular),
            };

            // One ranking per mode: a tab for each.
            if (ev.Rankings.Count > 1)
            {
                content.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(6),
                    Margin = new MarginPadding { Top = 8 },
                    ChildrenEnumerable = ev.Rankings.Select(r =>
                    {
                        bool selected = r.Mode == ranking.Mode;

                        return new OsuClickableContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Action = () => selectRanking(r.Mode),
                            Child = chip(modeName(r.Mode), 12, selected ? accent : Color4.White.Opacity(0.07f), 7,
                                selected ? FontWeight.Bold : FontWeight.Medium),
                        };
                    }),
                });
            }

            if (ranking.Ranking.Count == 0)
            {
                content.Add(new OsuSpriteText
                {
                    Text = ScosuEventStrings.NoPlayers,
                    Font = OsuFont.GetFont(size: 14),
                    Colour = colours.GrayC,
                    Margin = new MarginPadding { Vertical = 8 },
                });
                return card(content);
            }

            // Second, first, third: the winner in the middle.
            var podium = new[] { (place: 2, height: 44f, colour: Color4Extensions.FromHex(@"d8dce6")), (place: 1, height: 60f, colour: colours.Yellow), (place: 3, height: 32f, colour: Color4Extensions.FromHex(@"e8b08a")) };

            content.Add(new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Margin = new MarginPadding { Top = 10 },
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    podium.Select(spot => ranking.Ranking.ElementAtOrDefault(spot.place - 1) is APIScosuEvent.Rank row
                        ? createPodiumSpot(row, spot.place, spot.height, spot.colour)
                        : Empty()).ToArray(),
                },
            });

            content.Add(new Box
            {
                RelativeSizeAxes = Axes.X,
                Height = 1,
                Colour = Color4.White,
                Alpha = 0.1f,
                Margin = new MarginPadding { Bottom = 4 },
            });

            int me = API.LocalUser.Value.Id;
            var rows = ranking.Ranking.Skip(3).Take(rows_shown).ToList();

            if (ranking.Ranking.FirstOrDefault(r => r.User.Id == me) is APIScosuEvent.Rank mine && mine.Position > 3 + rows_shown)
                rows.Add(mine);

            content.AddRange(rows.Select(row => createRow(row, row.User.Id == me, accent)));

            if (ranking.PlayerCount > 3 + rows_shown)
            {
                content.Add(new OsuHoverContainer
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    AutoSizeAxes = Axes.Both,
                    Margin = new MarginPadding { Top = 6 },
                    IdleColour = accentText,
                    Action = openWebsite,
                    Child = new OsuSpriteText
                    {
                        Text = ScosuEventStrings.AllPlayers(ranking.PlayerCount.ToLocalisableString(@"N0")),
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                    },
                });
            }

            return card(content);
        }

        private Drawable createPodiumSpot(APIScosuEvent.Rank row, int place, float height, Color4 colour)
        {
            float avatarSize = place == 1 ? 52 : 44;

            return new FillFlowContainer
            {
                Anchor = Anchor.BottomCentre,
                Origin = Anchor.BottomCentre,
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Padding = new MarginPadding { Horizontal = 5 },
                Children = new Drawable[]
                {
                    new UpdateableAvatar(row.User, showUserPanelOnHover: true)
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Size = new Vector2(avatarSize),
                        Masking = true,
                        CornerRadius = 10,
                    },
                    new FittedText(row.User.Username, OsuFont.GetFont(size: place == 1 ? 14 : 13, weight: FontWeight.SemiBold), textAnchor: Anchor.TopCentre)
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                    },
                    new OsuSpriteText
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Text = row.RankedScore.ToLocalisableString(@"N0"),
                        Font = OsuFont.GetFont(size: 12, fixedWidth: true),
                        Colour = colours.GrayD,
                    },
                    // Rounded at the top only: the block's rounded bottom is cut off.
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = height,
                        Masking = true,
                        Children = new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = height + 10,
                                Masking = true,
                                CornerRadius = 10,
                                Child = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = colour.Opacity(0.17f),
                                },
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Text = place.ToString(),
                                Font = OsuFont.GetFont(size: place == 1 ? 24 : 20, weight: FontWeight.Bold),
                                Colour = colour,
                            },
                        },
                    },
                },
            };
        }

        private Drawable createRow(APIScosuEvent.Rank row, bool isMe, Color4 accent) => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = 30,
            Masking = true,
            CornerRadius = 8,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = accent,
                    Alpha = isMe ? 0.28f : 0,
                },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = 10 },
                    ColumnDimensions = new[]
                    {
                        new Dimension(GridSizeMode.AutoSize, minSize: 44),
                        new Dimension(GridSizeMode.Absolute, 28),
                        new Dimension(),
                        new Dimension(GridSizeMode.AutoSize, minSize: 80),
                        new Dimension(GridSizeMode.AutoSize, minSize: 110),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = LocalisableString.Interpolate($@"#{row.Position.ToLocalisableString(@"N0")}"),
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                Margin = new MarginPadding { Right = 8 },
                            },
                            new UpdateableAvatar(row.User, showUserPanelOnHover: true)
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(20),
                                Masking = true,
                                CornerRadius = 5,
                            },
                            new FittedText(row.User.Username, OsuFont.GetFont(size: 13, weight: isMe ? FontWeight.SemiBold : FontWeight.Regular))
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Text = ScosuEventStrings.Plays(row.PlayCount.ToLocalisableString(@"N0")),
                                Font = OsuFont.GetFont(size: 13),
                                Colour = colours.GrayC,
                                Margin = new MarginPadding { Left = 8 },
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Text = row.RankedScore.ToLocalisableString(@"N0"),
                                Font = OsuFont.GetFont(size: 13, fixedWidth: true),
                                Margin = new MarginPadding { Left = 8 },
                            },
                        },
                    },
                },
            },
        };

        private Drawable createRewards(APIScosuEvent ev, Color4 accentText)
        {
            if (ev.Rewards.Count == 0)
                return Empty();

            var user = API.LocalUser.Value;

            return card(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Children = new[]
                {
                    titleRow(ScosuEventStrings.Rewards, accentText, ScosuEventStrings.RewardsHint, colours.GrayC, FontWeight.Regular),
                }.Concat(ev.Rewards.Select((reward, index) =>
                {
                    var status = ev.Me?.Rewards.ElementAtOrDefault(index);
                    bool given = status?.Given == true;
                    var statusText = status == null
                        ? default
                        : given
                            ? ScosuEventStrings.Earned
                            : status.Met && ev.Status == ScosuEventStatus.Live
                                ? LocalisableString.Interpolate($@"{ScosuEventStrings.OnTrack} · {status.StatusText}")
                                : status.StatusText;

                    // How the title would look on the user's profile.
                    return (Drawable)new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 46),
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                        Content = new[]
                        {
                            new[]
                            {
                                new UpdateableAvatar(user, isInteractive: false)
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(34),
                                    Masking = true,
                                    CornerRadius = 8,
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Children = new Drawable[]
                                    {
                                        new FittedText(user.Username, OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold)),
                                        new FittedText(reward.Title, OsuFont.GetFont(size: 12, italics: true))
                                        {
                                            Colour = EventDisplay.Lifted(EventDisplay.RewardColour(ev, reward), 0.3f),
                                        },
                                        new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 12))
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Text = reward.Condition,
                                            Colour = colours.GrayD,
                                        },
                                    },
                                },
                                status == null
                                    ? Empty()
                                    : chip(statusText, 11, Color4.White.Opacity(0.08f), 8, FontWeight.SemiBold).With(d =>
                                    {
                                        d.Anchor = Anchor.CentreRight;
                                        d.Origin = Anchor.CentreRight;
                                        d.Margin = new MarginPadding { Left = 8 };
                                        d.Colour = given ? colours.Lime1 : Color4.White;
                                    }),
                            },
                        },
                    };
                })).ToArray(),
            });
        }

        #endregion

        #region Shared pieces

        private static FillFlowContainer column(params Drawable[] cards) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 14),
            Children = cards,
        };

        /// <summary>
        /// Once the event is over: how it went for the player (what ScosuBot also sent them).
        /// </summary>
        private Drawable createRecap(APIScosuEvent ev, Color4 accentText)
        {
            if (ev.Me?.Recap is not APIScosuEvent.EventRecap recap)
                return Empty();

            LocalisableString mode = recap.Mode != null ? rulesets.GetRuleset(recap.Mode)?.Name ?? recap.Mode : string.Empty;

            Drawable rank = recap.Rank is int position
                ? new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            Text = LocalisableString.Interpolate($@"#{position.ToLocalisableString(@"N0")}"),
                            Font = OsuFont.GetFont(size: 28, weight: FontWeight.Light),
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            Text = recap.Mode != null
                                ? LocalisableString.Interpolate($@"{ScosuEventStrings.Of(recap.PlayerCount.ToLocalisableString(@"N0"))} · {mode}")
                                : ScosuEventStrings.Of(recap.PlayerCount.ToLocalisableString(@"N0")),
                            Font = OsuFont.GetFont(size: 14),
                            Colour = colours.GrayC,
                            Margin = new MarginPadding { Bottom = 4 },
                        },
                    },
                }
                : new OsuSpriteText
                {
                    Text = ScosuEventStrings.TookPart,
                    Font = OsuFont.GetFont(size: 20, weight: FontWeight.Light),
                    Margin = new MarginPadding { Top = 6 },
                };

            OsuSpriteText value(LocalisableString text) => new OsuSpriteText
            {
                Text = text,
                Font = OsuFont.GetFont(size: 20, weight: FontWeight.Light),
                Margin = new MarginPadding { Top = 6 },
            };

            var rows = new List<Drawable>
            {
                titleRow(ScosuEventStrings.YourRecap, accentText, ScosuEventStrings.RecapIntro, colours.GrayC, FontWeight.Regular),
                // Those which don't fit go to a second line.
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(30, 10),
                    ChildrenEnumerable = new[]
                    {
                        stat(ScosuEventStrings.FinalRank.ToUpper(), rank),
                        stat(ScosuEventStrings.Played.ToUpper(), value(ScosuEventStrings.Plays(recap.PlayCount.ToLocalisableString(@"N0")))),
                        stat(ScosuEventStrings.TimePlayed.ToUpper(), value(ScosuTimeStrings.HoursAndMinutes(TimeSpan.FromSeconds(recap.PlayTime)))),
                        stat(ScosuEventStrings.Objectives.ToUpper(), value($@"{recap.ObjectivesCompleted} / {recap.ObjectivesTotal}")),
                    },
                },
            };

            if (recap.Best is APIScosuEvent.BestPlay best)
            {
                string grade = best.Rank switch
                {
                    @"X" or @"XH" => @"SS",
                    @"SH" => @"S",
                    _ => best.Rank,
                };
                var details = new List<string>();
                if (best.PP is double pp)
                    details.Add($@"{Math.Round(pp):N0}pp");
                details.Add($@"{best.Accuracy * 100:0.00}%");
                details.Add(grade);
                if (best.Mods.Count > 0)
                    details.Add($@"+{string.Concat(best.Mods)}");

                rows.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 2),
                    Children = new Drawable[]
                    {
                        heading(ScosuEventStrings.BestPlay.ToUpper(), colours.Yellow),
                        new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold))
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Text = best.Beatmap,
                        },
                        new OsuSpriteText
                        {
                            Text = string.Join(@" · ", details),
                            Font = OsuFont.GetFont(size: 13),
                            Colour = colours.GrayC,
                        },
                    },
                });
            }

            string? title = recap.Titles.LastOrDefault();

            if (recap.Badges.Count > 0 || title != null)
            {
                var reward = ev.Rewards.FirstOrDefault(r => r.Title == title);

                rows.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 2),
                            Children = new Drawable[]
                            {
                                heading(ScosuEventStrings.Earned.ToUpper(), colours.Yellow),
                                new FittedText(title ?? ScosuEventStrings.EventBadge, OsuFont.GetFont(size: 18, weight: FontWeight.SemiBold))
                                {
                                    Colour = reward != null ? EventDisplay.Lifted(EventDisplay.RewardColour(ev, reward), 0.3f) : Color4.White,
                                },
                            },
                        },
                        // A badge per mode played: they wrap when they don't fit.
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Full,
                            Spacing = new Vector2(6),
                            ChildrenEnumerable = recap.Badges.Select(badgeSlot),
                        },
                    },
                });
            }

            return card(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
                Children = rows,
            });
        }

        /// <summary>
        /// The badge, whose picture loads in the background (as on profiles).
        /// </summary>
        private Drawable badgeSlot(Badge badge)
        {
            var slot = new Container { Size = DrawableBadge.DRAWABLE_BADGE_SIZE };
            LoadComponentAsync(new DrawableBadge(badge), slot.Add);
            return slot;
        }

        private static Drawable card(Drawable content) => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Masking = true,
            CornerRadius = 15,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.Black,
                    Alpha = 0.3f,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = card_padding, Vertical = 14 },
                    Child = content,
                },
            },
        };

        private Drawable titleRow(LocalisableString title, Color4 titleColour, LocalisableString aside, Color4 asideColour, FontWeight asideWeight) => new GridContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            ColumnDimensions = new[]
            {
                new Dimension(GridSizeMode.AutoSize),
                new Dimension(GridSizeMode.Absolute, 12),
                new Dimension(),
            },
            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
            Content = new[]
            {
                new[]
                {
                    heading(title.ToUpper(), titleColour, 12),
                    Empty(),
                    // Wraps when the title leaves too little space.
                    new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 12, weight: asideWeight))
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        TextAnchor = Anchor.TopRight,
                        Text = aside,
                        Colour = asideColour,
                    },
                },
            },
        };

        private Drawable stat(LocalisableString title, Drawable value) => new FillFlowContainer
        {
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Vertical,
            Children = new Drawable[] { heading(title, colours.Yellow), value },
        };

        private static OsuSpriteText heading(LocalisableString text, Color4 colour, float size = 11) => new OsuSpriteText
        {
            Text = text,
            Font = OsuFont.GetFont(size: size, weight: FontWeight.Bold),
            Colour = colour,
        };

        private static Drawable chip(LocalisableString text, float size, Color4 background, float radius, FontWeight weight = FontWeight.Medium) => new Container
        {
            AutoSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = radius,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = background,
                },
                new OsuSpriteText
                {
                    Text = text,
                    Font = OsuFont.GetFont(size: size, weight: weight),
                    Margin = new MarginPadding { Horizontal = 10, Vertical = 4 },
                },
            },
        };

        /// <summary>
        /// One line of text as wide as its parent at most: cut with an ellipsis, with all of it in a tooltip.
        /// </summary>
        private partial class FittedText : CompositeDrawable, IHasTooltip
        {
            private readonly TruncatingSpriteText text;
            private readonly LocalisableString fullText;

            public LocalisableString TooltipText => text.IsTruncated ? fullText : default;

            public FittedText(LocalisableString shownText, FontUsage font, LocalisableString? fullText = null, Anchor textAnchor = Anchor.TopLeft)
            {
                this.fullText = fullText ?? shownText;

                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;

                InternalChild = text = new TruncatingSpriteText
                {
                    Anchor = textAnchor,
                    Origin = textAnchor,
                    Text = shownText,
                    Font = font,
                    ShowTooltip = false,
                };
            }

            protected override void Update()
            {
                base.Update();
                text.MaxWidth = DrawWidth;
            }
        }

        /// <summary>
        /// The player's rank, score, who they pass next and the buttons: on one line if all of it fits, otherwise on two or three.
        /// </summary>
        /// <remarks>
        /// The numbers are never cut. A grid can't do this: its last free column gets what the others leave, even less than its number needs.
        /// </remarks>
        private partial class StandingLayout : CompositeDrawable
        {
            private const float stat_spacing = 45;
            private const float button_spacing = 22;
            private const float button_width = 140;
            private const float button_height = 32;
            private const float row_spacing = 12;
            private const float min_next_width = 150;

            private readonly Drawable rank;
            private readonly Drawable score;
            private readonly Drawable? needed;
            private readonly RoundedButton play;
            private readonly RoundedButton website;
            private readonly Container next;
            private readonly Box rankSeparator;
            private readonly Box scoreSeparator;

            public StandingLayout(Drawable rank, Drawable score, Drawable next, Drawable? needed, RoundedButton play, RoundedButton website)
            {
                this.rank = rank;
                this.score = score;
                this.needed = needed;
                this.play = play;
                this.website = website;

                RelativeSizeAxes = Axes.X;

                InternalChildren = new[]
                {
                    rank,
                    rankSeparator = separator(),
                    score,
                    scoreSeparator = separator(),
                    this.next = new Container { AutoSizeAxes = Axes.Y, Child = next },
                    play,
                    website,
                };
            }

            protected override void UpdateAfterChildren()
            {
                base.UpdateAfterChildren();

                float width = DrawWidth;
                float statsWidth = rank.DrawWidth + stat_spacing + score.DrawWidth;
                float statsHeight = Math.Max(rank.DrawHeight, score.DrawHeight);
                float nextWidth = width - statsWidth - stat_spacing - button_spacing - button_width;

                bool statsFit = statsWidth <= width;
                bool buttonsFit = statsWidth + button_spacing + button_width <= width;
                bool allFits = nextWidth >= Math.Max(min_next_width, needed?.DrawWidth ?? 0);

                if (!statsFit)
                    statsHeight = rank.DrawHeight + row_spacing + score.DrawHeight;

                next.Width = allFits ? nextWidth : width;

                const float website_height = 28;
                const float buttons_height = button_height + 6 + website_height;
                float rowHeight = buttonsFit ? Math.Max(statsHeight, buttons_height) : statsHeight;

                if (allFits)
                    rowHeight = Math.Max(rowHeight, next.DrawHeight);

                if (statsFit)
                {
                    rank.Position = new Vector2(0, (rowHeight - rank.DrawHeight) / 2);
                    score.Position = new Vector2(rank.DrawWidth + stat_spacing, (rowHeight - score.DrawHeight) / 2);
                }
                else
                {
                    rank.Position = Vector2.Zero;
                    score.Position = new Vector2(0, rank.DrawHeight + row_spacing);
                }

                rankSeparator.Alpha = statsFit ? 0.1f : 0;
                rankSeparator.Position = new Vector2(rank.DrawWidth + stat_spacing / 2, (rowHeight - rankSeparator.Height) / 2);
                scoreSeparator.Alpha = allFits ? 0.1f : 0;
                scoreSeparator.Position = new Vector2(statsWidth + stat_spacing / 2, (rowHeight - scoreSeparator.Height) / 2);

                float bottom = rowHeight;

                if (allFits)
                    next.Position = new Vector2(statsWidth + stat_spacing, (rowHeight - next.DrawHeight) / 2);
                else
                {
                    next.Position = new Vector2(0, rowHeight + row_spacing);
                    bottom = next.Y + next.DrawHeight;
                }

                if (buttonsFit)
                {
                    play.Size = new Vector2(button_width, button_height);
                    website.Size = new Vector2(button_width, website_height);
                    play.Position = new Vector2(width - button_width, (rowHeight - buttons_height) / 2);
                    website.Position = play.Position + new Vector2(0, button_height + 6);
                }
                else
                {
                    play.Size = website.Size = new Vector2((width - 10) / 2, button_height);
                    play.Position = new Vector2(0, bottom + row_spacing);
                    website.Position = play.Position + new Vector2(play.Width + 10, 0);
                    bottom = play.Y + button_height;
                }

                Height = bottom;
            }

            private static Box separator() => new Box
            {
                Width = 1,
                Height = 48,
                Colour = Color4.White,
                Alpha = 0,
            };
        }

        #endregion

        internal void PlayNow()
        {
            Hide();
            game?.PerformFromScreen(screen => screen.Push(new SoloSongSelect()), new[] { typeof(MainMenu) });
        }

        /// <summary>
        /// "osu!mania" for <c>mania</c>.
        /// </summary>
        private LocalisableString modeName(string? mode) => (mode != null ? rulesets.GetRuleset(mode)?.Name : null) ?? mode ?? string.Empty;

        private void openWebsite() => game?.OpenUrlExternally(@"/event");
    }
}
