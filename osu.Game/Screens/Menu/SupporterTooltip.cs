// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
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
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// scosu: the supporter hearts in full, shown over <see cref="SupporterHeartsRow"/> and the toolbar's hearts: the level and the time earned, then how it works
    /// as a timeline (today's tasks make a full day, full days keep the week, Monday brings what the week earned), and the supporter time each level gives.
    /// </summary>
    public partial class SupporterTooltip : VisibilityContainer, ITooltip<APISupporterStatus>
    {
        private const float width = 320;
        private const float padding = 16;

        private static readonly Color4 done_colour = Color4Extensions.FromHex(@"88da20");
        private static readonly Color4 lost_colour = Color4Extensions.FromHex(@"ff6666");
        private static readonly Color4 background = Color4Extensions.FromHex(@"141417");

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
                    Colour = background.Opacity(0.97f),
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
                timeline(status),
            });

            // (Servers older than the rewards in the status leave them out.)
            if (status.Rewards.Count > 0)
            {
                content.Add(divider());
                content.Add(header(ScosuMenuStyle.TEXT_DIM, ScosuSupporterStrings.RewardsTitle, default));
                content.Add(rewardLadder(status));
            }

            // scosu: the player's supporter invites section.
            if (status.Invites is APISupporterStatus.SupporterInvites invites)
            {
                content.Add(divider());
                content.Add(header(SupporterHeartsRow.HEART, ScosuSupporterStrings.InviteTitle.ToUpper(), ScosuSupporterStrings.InviteProgress(invites.Counted, invites.NeededFriends)));
                content.Add(inviteList(invites));
            }
        }

        /// <summary>
        /// Today, this week and Monday, in the order they happen: each step says its rule in a sentence and shows where the player is in it,
        /// joined by a rail that lights up as the steps are done.
        /// </summary>
        private static Drawable timeline(APISupporterStatus status)
        {
            var tasks = status.DailyTasks is APIDailyTasks t && t.Tasks.Count > 0 ? t : null;
            int done = tasks?.Tasks.Count(task => task.Completed) ?? 0;
            bool todayFull = status.TodayFull || tasks?.IsFullDay == true;

            var state = status.WeekState;
            bool decided = state == SupporterWeekState.Secured || state == SupporterWeekState.Lost;

            // Today: what to do now.
            var todayStep = todayFull ? StepState.Done : StepState.Now;
            Color4 todayColour = todayFull ? done_colour : SupporterHeartsRow.HEART;

            var todayRule = todayFull ? ScosuSupporterStrings.RuleTodayDone
                : tasks != null ? ScosuSupporterStrings.RuleToday(tasks.DayGoal, tasks.Tasks.Count)
                : ScosuDailyStrings.TasksUnavailable;

            var todayBody = new List<Drawable>();

            if (tasks != null)
            {
                todayBody.Add(dailyTasks(tasks));
                todayBody.Add(new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(5),
                    Alpha = 0.8f,
                    Children = new Drawable[]
                    {
                        new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Icon = FontAwesome.Regular.Clock,
                            Size = new Vector2(10),
                            Colour = ScosuMenuStyle.TEXT_DIM,
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = ScosuSupporterStrings.NewTasksIn(EventDisplay.ShortCountdown(tasks.ResetsAt - DateTimeOffset.Now)),
                            Font = ScosuMenuStyle.Body(11),
                            Colour = ScosuMenuStyle.TEXT_DIM,
                        },
                    },
                });
            }

            Drawable todayBadge = tasks != null
                ? badge(ScosuSupporterStrings.TasksDone(done, tasks.Tasks.Count), todayFull ? done_colour : Color4.White)
                : todayFull
                    ? badge(ScosuSupporterStrings.FullDay, done_colour)
                    : Empty();

            // This week: the full days so far against those needed.
            StepState weekStep;
            Color4 weekColour;

            switch (state)
            {
                case SupporterWeekState.Secured:
                    weekStep = StepState.Done;
                    weekColour = done_colour;
                    break;

                case SupporterWeekState.Lost:
                    weekStep = StepState.Failed;
                    weekColour = lost_colour;
                    break;

                case SupporterWeekState.AtRisk:
                    weekStep = StepState.Upcoming;
                    weekColour = SupporterHeartsRow.StateColour(state);
                    break;

                default:
                    weekStep = StepState.Upcoming;
                    weekColour = SupporterHeartsRow.HEART;
                    break;
            }

            var weekBody = new List<Drawable> { CreateWeekStrip(status, body_width) };

            // (Once the week is decided, Monday says what it brings.)
            if (!decided)
            {
                weekBody.Add(text(SupporterHeartsRow.StatusSentence(status), ScosuMenuStyle.Body(12, FontWeight.SemiBold),
                    state == SupporterWeekState.AtRisk ? weekColour : Color4.White));
            }

            // Monday: what the week brings.
            Color4 mondayColour = state == SupporterWeekState.Secured ? done_colour : state == SupporterWeekState.Lost ? lost_colour : Color4.White.Opacity(0.35f);
            var mondayBody = new List<Drawable>();

            switch (state)
            {
                case SupporterWeekState.Secured:
                    mondayBody.Add(outcome(ScosuSupporterStrings.WeekSecured, status.IfKept.Hearts, status.MaxHearts, status.IfKept.DaysAdded, done_colour));
                    break;

                case SupporterWeekState.Lost:
                    mondayBody.Add(outcome(ScosuSupporterStrings.WeekLost, status.IfMissed.Hearts, status.MaxHearts, 0, lost_colour));
                    break;

                default:
                    mondayBody.Add(new GridContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.Absolute, 8), new Dimension() },
                        RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                        Content = new[]
                        {
                            new[]
                            {
                                outcome(ScosuSupporterStrings.KeepIt, status.IfKept.Hearts, status.MaxHearts, status.IfKept.DaysAdded, done_colour),
                                Empty(),
                                outcome(ScosuSupporterStrings.MissIt, status.IfMissed.Hearts, status.MaxHearts, 0, lost_colour),
                            },
                        },
                    });
                    break;
            }

            if (state != SupporterWeekState.Lost && status.IfKept.DaysLost > 0)
                mondayBody.Add(text(ScosuSupporterStrings.OverCeiling(status.IfKept.DaysLost, status.CeilingDays), ScosuMenuStyle.Body(11), ScosuMenuStyle.TEXT_DIM));

            LocalisableString untilMonday = EventDisplay.ShortCountdown(status.Week.EndsAt - DateTimeOffset.Now);

            // The rail out of a finished step carries its colour into the next; out of an unfinished one it fades.
            ColourInfo railFrom(StepState step, Color4 from, Color4 to) => step == StepState.Done || step == StepState.Failed
                ? ColourInfo.GradientVertical(from.Opacity(0.7f), to.Opacity(0.7f))
                : ColourInfo.GradientVertical(from.Opacity(0.5f), ScosuMenuStyle.OUTLINE);

            return new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Children = new[]
                {
                    step(todayStep, todayColour, railFrom(todayStep, todayColour, weekColour), ScosuSupporterStrings.TimelineToday, todayBadge,
                        todayRule, todayBody),
                    step(weekStep, weekColour, railFrom(weekStep, weekColour, mondayColour), ScosuSupporterStrings.ThisWeek,
                        badge(ScosuSupporterStrings.FullDays(status.Week.FullDays, status.NeededDays), decided || state == SupporterWeekState.AtRisk ? weekColour : Color4.White),
                        ScosuSupporterStrings.RuleWeek(status.NeededDays), weekBody),
                    step(StepState.Upcoming, mondayColour, null, ScosuSupporterStrings.TimelineMonday,
                        badge(ScosuSupporterStrings.MondayIn(untilMonday), Color4.White.Opacity(0.8f)),
                        ScosuSupporterStrings.RuleMonday, mondayBody),
                },
            };
        }

        private enum StepState
        {
            /// <summary>What the player can act on now: filled, with a soft pulse.</summary>
            Now,

            /// <summary>Done: filled, with a tick.</summary>
            Done,

            /// <summary>Over and missed: filled, with a cross.</summary>
            Failed,

            /// <summary>Still to come: a ring.</summary>
            Upcoming,
        }

        private const float dot_size = 14;
        private const float step_indent = 26;
        private const float step_gap = 18;

        /// <summary>
        /// The width of a step's content, past the rail.
        /// </summary>
        private const float body_width = width - 2 * padding - step_indent;

        /// <summary>
        /// One step of the timeline: its dot on the rail, its title and where the player stands, its rule, and what it shows.
        /// The rail runs down to the next step (the last step has none).
        /// </summary>
        private static Drawable step(StepState state, Color4 colour, ColourInfo? rail, LocalisableString title, Drawable detail, LocalisableString rule,
                                     IEnumerable<Drawable> body)
        {
            var column = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Padding = new MarginPadding { Left = step_indent },
                Spacing = new Vector2(0, 9),
                Children = new Drawable[]
                {
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 3),
                        Children = new[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 18,
                                Children = new[]
                                {
                                    new OsuSpriteText
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Text = title,
                                        Font = ScosuMenuStyle.Body(11, FontWeight.Bold),
                                        Colour = state == StepState.Upcoming && rail == null ? ScosuMenuStyle.TEXT_DIM : Color4.White,
                                    },
                                    detail.With(d =>
                                    {
                                        d.Anchor = Anchor.CentreRight;
                                        d.Origin = Anchor.CentreRight;
                                    }),
                                },
                            },
                            text(rule, ScosuMenuStyle.Body(11.5f), ScosuMenuStyle.TEXT_DIM),
                        },
                    },
                },
            };

            column.AddRange(body);

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Children = new[]
                {
                    // The rail runs from under this dot through the gap to the next.
                    rail is ColourInfo railColour
                        ? new Container
                        {
                            RelativeSizeAxes = Axes.Y,
                            Width = 2,
                            X = dot_size / 2 - 1,
                            Padding = new MarginPadding { Top = 2 + dot_size + 4, Bottom = 4 },
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = railColour,
                            },
                        }
                        : Empty(),
                    dot(state, colour).With(d => d.Y = 2),
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Children = new Drawable[]
                        {
                            column,
                            new Container { Height = rail == null ? 0 : step_gap },
                        },
                    },
                },
            };
        }

        /// <summary>
        /// A step's dot: filled and pulsing for now, filled with a tick or a cross once decided, a ring for what is still to come.
        /// </summary>
        private static Drawable dot(StepState state, Color4 colour)
        {
            bool filled = state != StepState.Upcoming;

            var container = new Container { Size = new Vector2(dot_size) };

            if (state == StepState.Now)
            {
                container.Add(new Circle
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both,
                    Colour = colour,
                    Alpha = 0,
                }.With(pulse => pulse.OnLoadComplete += _ => pulse
                                                            .FadeTo(0.45f).ScaleTo(1)
                                                            .Then().FadeOut(1600, Easing.OutQuint).ScaleTo(2.4f, 1600, Easing.OutQuint)
                                                            .Loop(600)));
            }

            container.Add(new CircularContainer
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                BorderThickness = filled ? 0 : 2,
                BorderColour = colour,
                EdgeEffect = state == StepState.Now
                    ? new EdgeEffectParameters { Type = EdgeEffectType.Glow, Colour = colour.Opacity(0.45f), Radius = 8 }
                    : default,
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = filled ? colour : background,
                },
            });

            if (state == StepState.Done || state == StepState.Failed)
            {
                container.Add(new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Icon = state == StepState.Done ? FontAwesome.Solid.Check : FontAwesome.Solid.Times,
                    Size = new Vector2(7),
                    Colour = background,
                });
            }
            else if (state == StepState.Now)
            {
                container.Add(new Circle
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(4),
                    Colour = background,
                });
            }

            return container;
        }

        /// <summary>
        /// A small rounded label in <paramref name="colour"/>, on a tint of it.
        /// </summary>
        private static Drawable badge(LocalisableString value, Color4 colour) => new CircularContainer
        {
            AutoSizeAxes = Axes.Both,
            Masking = true,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colour,
                    Alpha = 0.13f,
                },
                new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 8, Vertical = 2 },
                    Text = value,
                    Font = ScosuMenuStyle.Body(11, FontWeight.Bold),
                    Colour = colour,
                },
            },
        };

        private const float screen_margin = 5;

        /// <summary>
        /// Keeps the whole tooltip on screen: when it fits neither below nor above the cursor, the tooltip container puts it above anyway,
        /// past the top of the screen, as it's taller than most.
        /// </summary>
        public void Move(Vector2 pos)
        {
            float bottom = (Parent?.DrawHeight ?? float.MaxValue) - DrawHeight - screen_margin;
            Position = new Vector2(pos.X, Math.Max(screen_margin, Math.Min(pos.Y, bottom)));
        }

        protected override void PopIn() => this.FadeIn(150, Easing.OutQuint);

        protected override void PopOut() => this.FadeOut(150, Easing.OutQuint);

        /// <summary>
        /// The top of the tooltip: one heart with the player's count, their level and until when they are a supporter, and the days left
        /// against the ceiling (the hearts themselves are not repeated: the outcomes and the ladder below show them).
        /// </summary>
        private static Drawable summary(APISupporterStatus status)
        {
            bool timed = !status.Tag && status.DaysLeft > 0;

            LocalisableString time = timed && status.RunningUntil is { } until
                ? ScosuSupporterStrings.Until(ScosuTextFormatting.Day(until.LocalDateTime))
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
            if (!status.Tag && !status.InviteEndsLater && status.CeilingDays > 0)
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
            ChildrenEnumerable = tasks.Tasks.OrderBy(t => t.Slot).Select(task =>
            {
                bool counted = !task.Completed && task.Target > 1;

                var lines = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Left = 20 },
                    Spacing = new Vector2(0, 5),
                    Child = new OsuTextFlowContainer(t =>
                    {
                        t.Font = ScosuMenuStyle.Body(12, task.Completed ? FontWeight.Regular : FontWeight.SemiBold);
                        t.Colour = task.Completed ? ScosuMenuStyle.TEXT_DIM : Color4.White;
                    })
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding { Right = counted ? 58 : 0 },
                        Text = DailyTaskFormatting.Describe(task, tasks.Mode),
                    },
                };

                // How far along a task that counts something is.
                if (counted)
                {
                    float progress = Math.Clamp((float)task.Progress / task.Target, 0, 1);

                    lines.Add(new CircularContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 3,
                        Masking = true,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Color4.White,
                                Alpha = 0.08f,
                            },
                            new CircularContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                Width = progress,
                                Masking = true,
                                Alpha = progress > 0 ? 1 : 0,
                                Child = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = ColourInfo.GradientHorizontal(SupporterHeartsRow.HEART.Opacity(0.55f), SupporterHeartsRow.HEART),
                                },
                            },
                        },
                    });
                }

                return new Container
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
                        lines,
                        counted
                            ? new OsuSpriteText
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                Text = $@"{ScosuMenuFormatting.CompactScore(task.Progress)}/{ScosuMenuFormatting.CompactScore(task.Target)}",
                                Font = ScosuMenuStyle.Body(11, FontWeight.SemiBold),
                                Colour = ScosuMenuStyle.TEXT_DIM,
                            }
                            : Empty(),
                    },
                };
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

        /// <summary>
        /// scosu: invited players not yet part of a reward (their avatar, name, qualifying days and state), followed by the rule.
        /// </summary>
        private static Drawable inviteList(APISupporterStatus.SupporterInvites invites)
        {
            var flow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
            };

            if (invites.BankedDays > 0)
                flow.Add(text(ScosuSupporterStrings.InviteBanked(invites.BankedDays), ScosuMenuStyle.Body(12), ScosuMenuStyle.TEXT_DIM));

            if (invites.Friends.Count == 0)
                flow.Add(text(ScosuSupporterStrings.InviteNone, ScosuMenuStyle.Body(12), ScosuMenuStyle.TEXT_DIM));

            foreach (var friend in invites.Friends.Take(4))
            {
                Color4 colour;
                LocalisableString state;

                switch (friend.State)
                {
                    case @"counted":
                        colour = done_colour;
                        state = ScosuSupporterStrings.InviteCounted;
                        break;

                    case @"checking":
                        colour = Color4Extensions.FromHex(@"ffcc66");
                        state = ScosuSupporterStrings.InviteChecking;
                        break;

                    case @"email":
                        colour = ScosuMenuStyle.TEXT_DIM;
                        state = ScosuSupporterStrings.InviteEmail;
                        break;

                    default:
                        colour = ScosuMenuStyle.ICE;
                        state = ScosuSupporterStrings.InviteDays(friend.Days, invites.NeededDays);
                        break;
                }

                flow.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 34,
                    Masking = true,
                    CornerRadius = 8,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = ScosuMenuStyle.FILL },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(8, 0),
                            Margin = new MarginPadding { Left = 6 },
                            Children = new Drawable[]
                            {
                                new UpdateableAvatar(friend.User, isInteractive: false)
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
                                    MaxWidth = 135,
                                    Text = friend.User.Username,
                                    Font = ScosuMenuStyle.Body(13, FontWeight.Bold),
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 3),
                            Margin = new MarginPadding { Right = 10 },
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.TopRight,
                                    Origin = Anchor.TopRight,
                                    Text = state,
                                    Font = ScosuMenuStyle.Body(11, FontWeight.SemiBold),
                                    Colour = colour,
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.TopRight,
                                    Origin = Anchor.TopRight,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(3, 0),
                                    ChildrenEnumerable = Enumerable.Range(0, invites.NeededDays).Select(i => new Circle
                                    {
                                        Size = new Vector2(12, 4),
                                        Colour = i < friend.Days ? colour : Color4.White.Opacity(0.12f),
                                    }),
                                },
                            },
                        },
                    },
                });
            }

            flow.Add(text(ScosuSupporterStrings.InviteRule(invites.NeededFriends, invites.NeededDays, invites.RewardDays), ScosuMenuStyle.Body(11), ScosuMenuStyle.TEXT_DIM));
            return flow;
        }
    }
}
