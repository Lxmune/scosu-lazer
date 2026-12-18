// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// scosu: the local user's supporter hearts under their daily tasks (in the hub's tasks tile), on one line: the hearts and the
    /// supporter time earned on the left, the week's state and its 7 days on the right. Hovering it shows the whole picture (<see cref="SupporterTooltip"/>).
    /// </summary>
    public partial class SupporterHeartsRow : Container, IHasCustomTooltip<APISupporterStatus>
    {
        public static readonly Color4 HEART = Color4Extensions.FromHex(@"ff66ab");

        private const float row_height = 14;

        /// <summary>
        /// The least room between the left and right halves.
        /// </summary>
        private const float gap = 16;

        private readonly FillFlowContainer<SpriteIcon> hearts;
        private readonly FillFlowContainer left;
        private readonly FillFlowContainer right;
        private readonly OsuSpriteText time;

        public APISupporterStatus TooltipContent { get; }

        public SupporterHeartsRow(APISupporterStatus status)
        {
            TooltipContent = status;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 1,
                    Colour = ScosuMenuStyle.OUTLINE,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = row_height,
                    Margin = new MarginPadding { Top = 8 },
                    Children = new Drawable[]
                    {
                        left = new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(8),
                            Children = new Drawable[]
                            {
                                hearts = CreateHearts(status, 12, 3).With(h =>
                                {
                                    h.Anchor = Anchor.CentreLeft;
                                    h.Origin = Anchor.CentreLeft;
                                }),
                                time = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = ShortTimeText(status),
                                    Font = ScosuMenuStyle.Body(11),
                                    Colour = ScosuMenuStyle.TEXT_DIM,
                                },
                            },
                        },
                        right = new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(8),
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = StateLabel(status),
                                    Font = ScosuMenuStyle.Body(11, FontWeight.SemiBold),
                                    Colour = StateColour(status.WeekState),
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(3),
                                    ChildrenEnumerable = createPips(status),
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void Update()
        {
            base.Update();

            // In a narrow tile, the supporter time gives way (the tooltip still has it).
            time.Alpha = hearts.DrawWidth + time.DrawWidth + right.DrawWidth + 8 + gap <= DrawWidth ? 1 : 0;
            left.Spacing = new Vector2(time.Alpha > 0 ? 8 : 0);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // The earned hearts pop in one after the other.
            for (int i = 0; i < hearts.Count && i < TooltipContent.Hearts; i++)
            {
                hearts[i].ScaleTo(0.3f).FadeTo(0)
                         .Delay(80 * i)
                         .ScaleTo(1, 600, Easing.OutElasticHalf).FadeIn(150);
            }
        }

        public ITooltip<APISupporterStatus> GetCustomTooltip() => new SupporterTooltip();

        private static IEnumerable<Drawable> createPips(APISupporterStatus status)
        {
            foreach (var day in status.Week.Days)
                yield return CreateDayPip(status, day, 12, 5);
        }

        /// <summary>
        /// The hearts, filled up to the player's, outlined after.
        /// </summary>
        public static FillFlowContainer<SpriteIcon> CreateHearts(APISupporterStatus status, float size, float spacing)
        {
            var flow = new FillFlowContainer<SpriteIcon>
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(spacing),
            };

            for (int i = 0; i < status.MaxHearts; i++)
            {
                bool filled = i < status.Hearts;

                flow.Add(new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Icon = filled ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart,
                    Size = new Vector2(size),
                    Colour = filled ? HEART : Color4.White,
                    Alpha = filled ? 1 : 0.28f,
                });
            }

            return flow;
        }

        /// <summary>
        /// One day of the week: pink once full, outlined when it is today, brighter when it is still ahead.
        /// </summary>
        public static Drawable CreateDayPip(APISupporterStatus status, APISupporterStatus.SupporterDay day, float width, float height)
        {
            bool today = day.Day == status.Week.Today;
            bool ahead = string.CompareOrdinal(day.Day, status.Week.Today) > 0;

            return new Container
            {
                Size = new Vector2(width, height),
                Masking = true,
                CornerRadius = height / 2,
                BorderThickness = today && !day.Complete ? 1.5f : 0,
                BorderColour = Color4.White.Opacity(0.8f),
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = day.Complete ? HEART : Color4.White,
                    Alpha = day.Complete ? 1 : today ? 0.15f : ahead ? 0.16f : 0.06f,
                },
            };
        }

        /// <summary>
        /// The week in a few words: "2/4 full days", "At risk · 1/4 full days", "Kept · +14 days", "Week lost".
        /// </summary>
        public static LocalisableString StateLabel(APISupporterStatus status) => status.WeekState switch
        {
            SupporterWeekState.Secured => status.IfKept.DaysAdded > 0 ? ScosuSupporterStrings.KeptShort(status.IfKept.DaysAdded) : ScosuSupporterStrings.WeekSecured,
            SupporterWeekState.AtRisk => ScosuSupporterStrings.AtRiskShort(status.Week.FullDays, status.NeededDays),
            SupporterWeekState.Lost => ScosuSupporterStrings.WeekLost,
            _ => ScosuSupporterStrings.FullDays(status.Week.FullDays, status.NeededDays),
        };

        /// <summary>
        /// The supporter time, short (for the row): "12 days left", "Supporter tag" or "No supporter time yet".
        /// </summary>
        public static LocalisableString ShortTimeText(APISupporterStatus status) => status.DaysLeft switch
        {
            1 => ScosuSupporterStrings.OneDayLeftShort,
            > 1 => ScosuSupporterStrings.DaysLeftShort(status.DaysLeft),
            _ => TimeText(status),
        };

        /// <summary>
        /// The supporter time: "12 days of supporter", "Supporter tag" or "No supporter time yet".
        /// </summary>
        public static LocalisableString TimeText(APISupporterStatus status)
        {
            int days = status.DaysLeft;

            if (days == 1)
                return ScosuSupporterStrings.OneDayLeft;
            if (days > 1)
                return ScosuSupporterStrings.DaysLeft(days);
            if (status.Tag)
                return ScosuSupporterStrings.Tag;

            return ScosuSupporterStrings.NoTime;
        }

        /// <summary>
        /// The week in a sentence, with what Monday brings.
        /// </summary>
        public static LocalisableString StatusSentence(APISupporterStatus status)
        {
            switch (status.WeekState)
            {
                case SupporterWeekState.Secured:
                    return status.IfKept.DaysAdded > 0
                        ? ScosuSupporterStrings.StatusKept(status.IfKept.Hearts, status.MaxHearts, status.IfKept.DaysAdded)
                        : ScosuSupporterStrings.StatusKeptNoDays(status.IfKept.Hearts, status.MaxHearts);

                case SupporterWeekState.Lost:
                    return ScosuSupporterStrings.StatusLost(status.IfMissed.Hearts, status.MaxHearts);

                case SupporterWeekState.AtRisk:
                    return status.DaysAvailable == 1 && !status.TodayFull
                        ? ScosuSupporterStrings.StatusAtRiskToday
                        : ScosuSupporterStrings.StatusAtRisk(status.MoreDaysNeeded);

                default:
                    return ScosuSupporterStrings.StatusOnTrack(status.MoreDaysNeeded, status.DaysAvailable);
            }
        }

        /// <summary>
        /// The day's short name in the player's language ("Mo", "Tu"…).
        /// </summary>
        public static string DayName(string day)
        {
            if (!DateTime.TryParseExact(day, @"yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return string.Empty;

            return CultureInfo.CurrentUICulture.DateTimeFormat.GetShortestDayName(date.DayOfWeek);
        }

        public static Color4 StateColour(SupporterWeekState state) => state switch
        {
            SupporterWeekState.Secured => Color4Extensions.FromHex(@"88da20"),
            SupporterWeekState.AtRisk => Color4Extensions.FromHex(@"ffcc22"),
            SupporterWeekState.Lost => Color4Extensions.FromHex(@"ff6666"),
            _ => ScosuMenuStyle.TEXT_DIM,
        };
    }
}
