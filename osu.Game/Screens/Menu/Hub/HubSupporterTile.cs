// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.OSD;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// scosu: the player's supporter hearts in their own tile, outlined in pink: their level and hearts, the supporter time left, this
    /// week's days and how the week stands. Hovering it shows the whole picture (<see cref="SupporterTooltip"/>), today's tasks included
    /// once the tasks tile has them (see <see cref="SetTasks"/>). It asks again whenever the hub opens.
    /// </summary>
    public partial class HubSupporterTile : HubTile
    {
        /// <summary>
        /// Opening the hub again within this doesn't ask again.
        /// </summary>
        private static readonly TimeSpan refresh_interval = TimeSpan.FromSeconds(30);

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private Clipboard? clipboard { get; set; }

        [Resolved]
        private OnScreenDisplay? onScreenDisplay { get; set; }

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly TooltipArea tooltipArea;

        private GetSupporterStatusRequest? request;
        private DateTimeOffset? lastFetch;
        private APISupporterStatus? status;
        private Drawable? weekSection;
        private APIDailyTasks? tasks;

        public HubSupporterTile()
        {
            Eyebrow.Text = ScosuSupporterStrings.Title.ToUpper();
            Eyebrow.Colour = SupporterHeartsRow.HEART;

            // Set apart from the other tiles, softly.
            BorderColour = SupporterHeartsRow.HEART.Opacity(0.42f);

            // Over the whole tile, for the tooltip (the tile itself already has a plain one).
            Add(tooltipArea = new TooltipArea { RelativeSizeAxes = Axes.Both, Alpha = 0 });

            showPlaceholder(MenuHubStrings.LogInForSupporter);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // The API's state changes on its own thread.
            apiState.BindTo(api.State);
            apiState.BindValueChanged(state => Schedule(() =>
            {
                lastFetch = null;

                if (state.NewValue == APIState.Online)
                    RefreshIfStale();
                else
                {
                    request?.Cancel();
                    request = null;
                    showPlaceholder(api.IsLoggedIn ? MenuHubStrings.SupporterUnavailable : MenuHubStrings.LogInForSupporter);
                }
            }), true);
        }

        /// <summary>
        /// Fetches the hearts, unless that was done a moment ago.
        /// </summary>
        public void RefreshIfStale()
        {
            // Only scosu servers have supporter hearts.
            if (request != null || api.State.Value != APIState.Online || !api.Endpoints.RanksByStableScore)
                return;

            if (lastFetch != null && DateTimeOffset.Now - lastFetch < refresh_interval)
                return;

            var req = request = new GetSupporterStatusRequest();

            req.Success += result => Schedule(() =>
            {
                if (req != request)
                    return;

                request = null;
                lastFetch = DateTimeOffset.Now;
                status = result;
                display();
            });
            req.Failure += _ => Schedule(() =>
            {
                if (req != request)
                    return;

                request = null;

                if (status == null)
                    showPlaceholder(MenuHubStrings.SupporterUnavailable, empty: true);
            });

            api.Queue(req);
        }

        /// <summary>
        /// Today's tasks, for the tooltip's first step (the tasks tile fetches them).
        /// </summary>
        public void SetTasks(APIDailyTasks? value)
        {
            tasks = value;

            if (status != null)
                status.DailyTasks = tasks;
        }

        private void showPlaceholder(LocalisableString text, bool empty = false)
        {
            status = null;
            weekSection = null;
            tooltipArea.Status = null;
            tooltipArea.Alpha = 0;
            ShowPlaceholder(FontAwesome.Solid.Heart, text, empty);
        }

        private void display()
        {
            if (status == null)
                return;

            status.DailyTasks = tasks;

            ShowContent();
            SetBackground(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = ColourInfo.GradientVertical(SupporterHeartsRow.HEART.Opacity(0.13f), SupporterHeartsRow.HEART.Opacity(0.02f)),
            }, 0);
            // "No supporter time yet" is too long beside the heading. The tooltip says it.
            SetEyebrowDetail(status.DaysLeft > 0 || status.Tag ? SupporterHeartsRow.ShortTimeText(status) : default);

            Body.Add(summary(status));
            Body.Add(weekSection = week(status));

            // scosu: show invite progress at the foot; clicking the tile copies the invite link.
            if (status.Invites is APISupporterStatus.SupporterInvites invites)
            {
                SetFoot(FontAwesome.Solid.UserPlus, ScosuSupporterStrings.InviteFoot(invites.Counted, invites.NeededFriends), SupporterHeartsRow.HEART);
                SetAction(!string.IsNullOrEmpty(invites.Link)
                    ? () =>
                    {
                        clipboard?.SetText(invites.Link);
                        onScreenDisplay?.Display(new InviteCopiedToast());
                    }
                    : null);
            }
            else
            {
                SetFoot(null, default);
                SetAction(null);
            }

            tooltipArea.Status = status;
            tooltipArea.Alpha = 1;
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (weekSection != null)
            {
                // scosu: leave room for the invites foot at the bottom of the tile.
                float foot = status?.Invites != null ? 22 : 0;
                float spare = AvailableBodyHeight - Body.DrawHeight + weekSection.Margin.Top - foot;
                weekSection.Margin = new MarginPadding { Top = Math.Clamp(spare - 5, 6, 24) };
            }
        }

        /// <summary>
        /// The player's level: one big heart with their count, and the hearts in a row under "Level n of 5".
        /// </summary>
        private static Drawable summary(APISupporterStatus status) => new FillFlowContainer
        {
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(12, 0),
            Children = new Drawable[]
            {
                new Container
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Size = new Vector2(36),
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
                            Font = ScosuMenuStyle.Body(15, FontWeight.Bold),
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
                    Spacing = new Vector2(0, 4),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Text = ScosuSupporterStrings.Level(status.Hearts, status.MaxHearts),
                            Font = ScosuMenuStyle.Body(15, FontWeight.Bold),
                        },
                        SupporterHeartsRow.CreateHearts(status, 11, 3),
                    },
                },
            },
        };

        /// <summary>
        /// The week: its days with their initials, then how it stands, in its colour.
        /// </summary>
        private static Drawable week(APISupporterStatus status) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 6),
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.X, Height = 1, Colour = ScosuMenuStyle.OUTLINE },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    ColumnDimensions = status.Week.Days.Select(_ => new Dimension()).ToArray(),
                    RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                    Content = new[]
                    {
                        status.Week.Days.Select(day =>
                        {
                            bool today = day.Day == status.Week.Today;

                            return (Drawable)new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Padding = new MarginPadding { Horizontal = 2 },
                                Spacing = new Vector2(0, 4),
                                Children = new[]
                                {
                                    new OsuSpriteText
                                    {
                                        Anchor = Anchor.TopCentre,
                                        Origin = Anchor.TopCentre,
                                        Text = SupporterHeartsRow.DayName(day.Day),
                                        Font = ScosuMenuStyle.Body(10, today ? FontWeight.Bold : FontWeight.Regular),
                                        Colour = today ? Color4.White : ScosuMenuStyle.TEXT_DIM,
                                    },
                                    SupporterHeartsRow.CreateDayPip(status, day, 1, 5).With(pip =>
                                    {
                                        pip.RelativeSizeAxes = Axes.X;
                                        pip.Width = 1;
                                    }),
                                },
                            };
                        }).ToArray(),
                    },
                },
                new OsuSpriteText
                {
                    Text = SupporterHeartsRow.StateLabel(status),
                    Font = ScosuMenuStyle.Body(12, FontWeight.SemiBold),
                    Colour = status.WeekState == SupporterWeekState.OnTrack ? Color4.White : SupporterHeartsRow.StateColour(status.WeekState),
                },
            },
        };

        protected override void Dispose(bool isDisposing)
        {
            request?.Cancel();
            base.Dispose(isDisposing);
        }

        /// <summary>
        /// The whole tile's tooltip: the supporter hearts in full.
        /// </summary>
        private partial class TooltipArea : Drawable, IHasCustomTooltip<APISupporterStatus>
        {
            public APISupporterStatus? Status { get; set; }

            public APISupporterStatus TooltipContent => Status!;

            public ITooltip<APISupporterStatus> GetCustomTooltip() => new SupporterTooltip();
        }

        private partial class InviteCopiedToast : Toast
        {
            public InviteCopiedToast()
                : base(ScosuSupporterStrings.InviteTitle, ScosuSupporterStrings.InviteCopied)
            {
            }
        }
    }
}
