// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using System.Linq;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.ScosuEvent;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// scosu: the supporter hearts in full, shown over <see cref="SupporterHeartsRow"/> and the toolbar's hearts: the level and the time earned, this week's days
    /// and what Monday brings, the supporter time each level gives, and the rules in a line.
    /// </summary>
    public partial class SupporterTooltip : VisibilityContainer, ITooltip<APISupporterStatus>
    {
        private const float width = 300;
        private const float padding = 16;

        private static readonly Color4 done_colour = Color4Extensions.FromHex(@"88da20");

        private readonly FillFlowContainer content;

        private APISupporterStatus? shown;
        private APIDailyTasks? shownTasks;

        public SupporterTooltip()
        {
            Width = width;
            AutoSizeAxes = Axes.Y;
            Masking = true;
            CornerRadius = 12;
            BorderThickness = 1;
            BorderColour = ScosuMenuStyle.OUTLINE;
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Colour = Color4.Black.Opacity(0.5f),
                Radius = 16,
                Offset = new Vector2(0, 4),
            };

            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4Extensions.FromHex(@"141417").Opacity(0.97f),
                },
                // A faint pink glow along the top, under the hearts.
                new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 90,
                    Colour = ColourInfo.GradientVertical(SupporterHeartsRow.HEART.Opacity(0.12f), SupporterHeartsRow.HEART.Opacity(0)),
                },
                content = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(padding),
                    Spacing = new Vector2(0, 12),
                },
            };
        }

        public void SetContent(APISupporterStatus status)
        {
            // (A card with nothing to show yet has no status.)
            // (The daily tasks may arrive after the hearts.)
            if ((APISupporterStatus?)status == null || (ReferenceEquals(status, shown) && ReferenceEquals(status.DailyTasks, shownTasks)))
                return;

            shown = status;
            shownTasks = status.DailyTasks;
            content.Clear();

            content.AddRange(new[]
            {
                summary(status),
                divider(),
                header(ScosuMenuStyle.TEXT_DIM, ScosuSupporterStrings.ThisWeek, ScosuSupporterStrings.FullDays(status.Week.FullDays, status.NeededDays)),
                CreateWeekStrip(status, width - 2 * padding),
                text(SupporterHeartsRow.StatusSentence(status), ScosuMenuStyle.Body(12, FontWeight.SemiBold), SupporterHeartsRow.StateColour(status.WeekState)),
            });

            if (status.WeekState == SupporterWeekState.OnTrack || status.WeekState == SupporterWeekState.AtRisk)
            {
                content.Add(new GridContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.Absolute, 8), new Dimension() },
                    RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                    Content = new[]
                    {
                        new[]
                        {
                            outcome(ScosuSupporterStrings.KeepIt, status.IfKept.Hearts, status.MaxHearts, status.IfKept.DaysAdded, Color4Extensions.FromHex(@"88da20")),
                            Empty(),
                            outcome(ScosuSupporterStrings.MissIt, status.IfMissed.Hearts, status.MaxHearts, 0, Color4Extensions.FromHex(@"ff6666")),
                        },
                    },
                });
            }

            if (status.WeekState != SupporterWeekState.Lost && status.IfKept.DaysLost > 0)
                content.Add(text(ScosuSupporterStrings.OverCeiling(status.IfKept.DaysLost, status.CeilingDays), ScosuMenuStyle.Body(11), ScosuMenuStyle.TEXT_DIM));

            // What makes today a full day.
            if (status.DailyTasks is APIDailyTasks tasks && tasks.Tasks.Count > 0)
            {
                int done = tasks.Tasks.Count(t => t.Completed);
                bool allDone = done == tasks.Tasks.Count;

                content.Add(divider());
                content.Add(header(ScosuMenuStyle.TEXT_DIM, ScosuSupporterStrings.TodaysTasks, ScosuSupporterStrings.TasksDone(done, tasks.Tasks.Count)));
                content.Add(dailyTasks(tasks));

                string left = EventDisplay.ShortCountdown(tasks.ResetsAt - DateTimeOffset.Now);
                content.Add(text(allDone ? ScosuSupporterStrings.TasksFullDay(left) : ScosuSupporterStrings.TasksResetIn(left), ScosuMenuStyle.Body(11),
                    allDone ? done_colour : ScosuMenuStyle.TEXT_DIM));
            }

            content.Add(divider());

            // (Servers older than the rewards in the status leave them out.)
            if (status.Rewards.Count > 0)
            {
                content.Add(header(ScosuMenuStyle.TEXT_DIM, ScosuSupporterStrings.RewardsTitle, default));
                content.Add(rewardLadder(status));
            }

            content.AddRange(new[]
            {
                text(ScosuSupporterStrings.Rules(status.NeededDays, status.CeilingDays), ScosuMenuStyle.Body(11), ScosuMenuStyle.TEXT_DIM),
            });
        }

        public void Move(Vector2 pos) => Position = pos;

        protected override void PopIn() => this.FadeIn(150, Easing.OutQuint);

        protected override void PopOut() => this.FadeOut(150, Easing.OutQuint);

        /// <summary>
        /// The top of the tooltip: one heart with the player's count, their level and until when they are a supporter, and the days left
        /// against the ceiling (the hearts themselves are not repeated: the outcomes and the ladder below show them).
        /// </summary>
        private static Drawable summary(APISupporterStatus status)
        {
            bool timed = !status.Tag && status.DaysLeft > 0;

            // (Supporter time never runs past the ceiling, so the day and month are enough.)
            LocalisableString time = timed && status.SupporterUntil is { } until
                ? ScosuSupporterStrings.Until(until.ToLocalTime().ToString(@"d MMM", CultureInfo.CurrentUICulture))
                : SupporterHeartsRow.TimeText(status);
            LocalisableString subtitle = LocalisableString.Interpolate($@"{ScosuSupporterStrings.Level(status.Hearts, status.MaxHearts)} · {time}");

            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 10),
                Child = new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(12, 0),
                            Children = new Drawable[]
                            {
                                new Container
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(40),
                                    Children = new Drawable[]
                                    {
                                        new SpriteIcon
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Icon = status.Hearts > 0 ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart,
                                            Colour = SupporterHeartsRow.HEART,
                                        },
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.Centre,
                                            Origin = Anchor.Centre,
                                            // The heart's middle sits a little above its box's.
                                            Y = -2,
                                            Text = status.Hearts.ToLocalisableString(),
                                            Font = ScosuMenuStyle.Body(17, FontWeight.Bold),
                                            Colour = status.Hearts > 0 ? Color4.White : SupporterHeartsRow.HEART,
                                        },
                                    },
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 2),
                                    Children = new Drawable[]
                                    {
                                        new OsuSpriteText
                                        {
                                            Text = ScosuSupporterStrings.Title,
                                            Font = ScosuMenuStyle.Body(15, FontWeight.Bold),
                                        },
                                        new OsuSpriteText
                                        {
                                            Text = subtitle,
                                            Font = ScosuMenuStyle.Body(12),
                                            Colour = ScosuMenuStyle.TEXT_DIM,
                                        },
                                    },
                                },
                            },
                        },
                        timed
                            ? new FillFlowContainer
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Vertical,
                                Children = new Drawable[]
                                {
                                    new OsuSpriteText
                                    {
                                        Anchor = Anchor.TopRight,
                                        Origin = Anchor.TopRight,
                                        Text = status.DaysLeft.ToLocalisableString(),
                                        Font = ScosuMenuStyle.Body(24, FontWeight.Bold),
                                    },
                                    new OsuSpriteText
                                    {
                                        Anchor = Anchor.TopRight,
                                        Origin = Anchor.TopRight,
                                        Text = status.DaysLeft == 1 ? ScosuSupporterStrings.DayLeftUnit : ScosuSupporterStrings.DaysLeftUnit,
                                        Font = ScosuMenuStyle.Body(11),
                                        Colour = ScosuMenuStyle.TEXT_DIM,
                                    },
                                },
                            }
                            : Empty(),
                    },
                },
            };

            // The supporter time against the ceiling (a tag has no end).
            if (!status.Tag && status.CeilingDays > 0)
            {
                float filled = Math.Clamp((float)status.DaysLeft / status.CeilingDays, 0, 1);

                flow.Add(new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 4),
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 4,
                            Masking = true,
                            CornerRadius = 2,
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = Color4.White,
                                    Alpha = 0.08f,
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Width = filled,
                                    Masking = true,
                                    CornerRadius = 2,
                                    Alpha = filled > 0 ? 1 : 0,
                                    Child = new Box
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Colour = ColourInfo.GradientHorizontal(SupporterHeartsRow.HEART.Opacity(0.6f), SupporterHeartsRow.HEART),
                                    },
                                },
                            },
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Text = ScosuSupporterStrings.CeilingShort(status.CeilingDays),
                            Font = ScosuMenuStyle.Body(10),
                            Colour = ScosuMenuStyle.TEXT_DIM,
                        },
                    },
                });
            }

            return flow;
        }

        private static Drawable header(Color4 colour, LocalisableString title, LocalisableString detail) => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Children = new Drawable[]
            {
                new OsuSpriteText
                {
                    Text = title,
                    Font = ScosuMenuStyle.Eyebrow,
                    Colour = colour,
                },
                new OsuSpriteText
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Text = detail,
                    Font = ScosuMenuStyle.Body(12, FontWeight.Bold),
                },
            },
        };

        private static Drawable divider() => new Box
        {
            RelativeSizeAxes = Axes.X,
            Height = 1,
            Colour = ScosuMenuStyle.OUTLINE,
        };

        private static Drawable text(LocalisableString value, FontUsage font, Color4 colour)
        {
            var flow = new OsuTextFlowContainer(t =>
            {
                t.Font = font;
                t.Colour = colour;
            })
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
            };

            flow.AddText(value);
            return flow;
        }

        /// <summary>
        /// The 7 days with their names, today's brighter, filling <paramref name="stripWidth"/>.
        /// </summary>
        public static Drawable CreateWeekStrip(APISupporterStatus status, float stripWidth)
        {
            const float gap = 4;
            float pip = (stripWidth - gap * 6) / 7;

            return new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(gap),
                ChildrenEnumerable = status.Week.Days.Select(day =>
                {
                    bool today = day.Day == status.Week.Today;

                    return new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(5),
                        Children = new[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Text = SupporterHeartsRow.DayName(day.Day),
                                Font = ScosuMenuStyle.Body(11, today ? FontWeight.Bold : FontWeight.Regular),
                                Colour = today ? Color4.White : ScosuMenuStyle.TEXT_DIM,
                            },
                            SupporterHeartsRow.CreateDayPip(status, day, pip, 7).With(d =>
                            {
                                d.Anchor = Anchor.TopCentre;
                                d.Origin = Anchor.TopCentre;
                            }),
                        },
                    };
                }),
            };
        }

        /// <summary>
        /// Today's daily tasks, one a line: ticked once done, with how far along the others are when they count something.
        /// </summary>
        private static Drawable dailyTasks(APIDailyTasks tasks) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 6),
            ChildrenEnumerable = tasks.Tasks.OrderBy(t => t.Slot).Select(task => new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Children = new Drawable[]
                {
                    new SpriteIcon
                    {
                        Icon = task.Completed ? FontAwesome.Solid.CheckCircle : FontAwesome.Regular.Circle,
                        Size = new Vector2(12),
                        Y = 1,
                        Colour = task.Completed ? done_colour : Color4.White,
                        Alpha = task.Completed ? 1 : 0.4f,
                    },
                    new OsuTextFlowContainer(t =>
                    {
                        t.Font = ScosuMenuStyle.Body(12, task.Completed ? FontWeight.Regular : FontWeight.SemiBold);
                        t.Colour = task.Completed ? ScosuMenuStyle.TEXT_DIM : Color4.White;
                    })
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding { Left = 20, Right = task.Completed || task.Target <= 1 ? 0 : 64 },
                        Text = DailyTaskFormatting.Describe(task),
                    },
                    task.Completed || task.Target <= 1
                        ? Empty()
                        : new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Text = $@"{ScosuMenuFormatting.CompactScore(task.Progress)}/{ScosuMenuFormatting.CompactScore(task.Target)}",
                            Font = ScosuMenuStyle.Body(11, FontWeight.SemiBold),
                            Colour = ScosuMenuStyle.TEXT_DIM,
                        },
                },
            }),
        };

        /// <summary>
        /// What keeping or missing the week does: the hearts on Monday, and the days added.
        /// </summary>
        private static Drawable outcome(LocalisableString label, int hearts, int max, int days, Color4 colour) => new Container
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Masking = true,
            CornerRadius = 8,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = ScosuMenuStyle.FILL,
                },
                new Box
                {
                    RelativeSizeAxes = Axes.Y,
                    Width = 3,
                    Colour = colour,
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = 11, Vertical = 8 },
                    Spacing = new Vector2(3),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Text = label,
                            Font = ScosuMenuStyle.Body(11),
                            Colour = ScosuMenuStyle.TEXT_DIM,
                        },
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(5),
                            Children = new Drawable[]
                            {
                                new SpriteIcon
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Icon = FontAwesome.Solid.Heart,
                                    Size = new Vector2(11),
                                    Colour = SupporterHeartsRow.HEART,
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = days > 0 ? LocalisableString.Interpolate($@"{hearts}/{max} · {ScosuSupporterStrings.PlusDays(days)}") : $@"{hearts}/{max}",
                                    Font = ScosuMenuStyle.Body(13, FontWeight.Bold),
                                },
                            },
                        },
                    },
                },
            },
        };

        /// <summary>
        /// The supporter time each level of hearts gives for a kept week, the player's level highlighted.
        /// </summary>
        private static Drawable rewardLadder(APISupporterStatus status)
        {
            const float gap = 4;
            float cell = (width - 2 * padding - gap * (status.Rewards.Count - 1)) / status.Rewards.Count;

            return new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(gap),
                ChildrenEnumerable = status.Rewards.Select((days, i) =>
                {
                    int level = i + 1;
                    bool reached = level <= status.Hearts;
                    bool current = level == status.Hearts;

                    return new Container
                    {
                        Size = new Vector2(cell, 44),
                        Masking = true,
                        CornerRadius = 8,
                        BorderThickness = current ? 1.5f : 0,
                        BorderColour = SupporterHeartsRow.HEART,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = current ? SupporterHeartsRow.HEART.Opacity(0.16f) : ScosuMenuStyle.FILL,
                            },
                            new FillFlowContainer
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(3),
                                Children = new Drawable[]
                                {
                                    new FillFlowContainer
                                    {
                                        Anchor = Anchor.TopCentre,
                                        Origin = Anchor.TopCentre,
                                        AutoSizeAxes = Axes.Both,
                                        Direction = FillDirection.Horizontal,
                                        Spacing = new Vector2(3),
                                        Children = new Drawable[]
                                        {
                                            new SpriteIcon
                                            {
                                                Anchor = Anchor.CentreLeft,
                                                Origin = Anchor.CentreLeft,
                                                Icon = reached ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart,
                                                Size = new Vector2(9),
                                                Colour = reached ? SupporterHeartsRow.HEART : Color4.White,
                                                Alpha = reached ? 1 : 0.4f,
                                            },
                                            new OsuSpriteText
                                            {
                                                Anchor = Anchor.CentreLeft,
                                                Origin = Anchor.CentreLeft,
                                                Text = level.ToLocalisableString(),
                                                Font = ScosuMenuStyle.Body(11, FontWeight.SemiBold),
                                                Colour = reached ? Color4.White : ScosuMenuStyle.TEXT_DIM,
                                            },
                                        },
                                    },
                                    new OsuSpriteText
                                    {
                                        Anchor = Anchor.TopCentre,
                                        Origin = Anchor.TopCentre,
                                        Text = days > 0 ? ScosuSupporterStrings.DaysShort(days) : @"–",
                                        Font = ScosuMenuStyle.Body(13, FontWeight.Bold),
                                        Colour = current ? SupporterHeartsRow.HEART : reached ? Color4.White : ScosuMenuStyle.TEXT_DIM,
                                    },
                                },
                            },
                        },
                    };
                }),
            };
        }
    }
}
