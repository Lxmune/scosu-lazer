// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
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
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.Notifications;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Toolbar
{
    /// <summary>
    /// scosu: the local user's supporter hearts under their name in <see cref="ToolbarUserButton"/> (their ranked score on the left): a heart with their count, and this week's
    /// full days out of those needed. Hovering shows the whole picture (<see cref="SupporterTooltip"/>); clicking does nothing
    /// (not even open the user menu around it). Asked for again after every submitted play (it may have filled a day) and every few minutes (days roll over).
    /// Hidden (taking no room) while logged out and on servers without supporter hearts.
    /// </summary>
    public partial class ToolbarSupporterHearts : OsuClickableContainer, IHasCustomTooltip<APISupporterStatus>
    {
        private const double refresh_interval = 10 * 60 * 1000;

        private const float segment_width = 6;
        private const float segment_height = 3;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private LocalUserStatisticsProvider? statisticsProvider { get; set; }

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();

        private Container content = null!;
        private Box hoverBackground = null!;
        private SpriteIcon heart = null!;
        private OsuSpriteText count = null!;
        private FillFlowContainer segments = null!;

        private GetSupporterStatusRequest? request;
        private GetDailyTasksRequest? tasksRequest;

        /// <summary>
        /// Today's daily tasks as last fetched, listed in the tooltip.
        /// </summary>
        private APIDailyTasks? tasks;

        /// <summary>
        /// The hearts shown, or <see langword="null"/> while there are none (no tooltip then).
        /// </summary>
        public APISupporterStatus TooltipContent { get; private set; } = null!;

        public ToolbarSupporterHearts()
        {
            AutoSizeAxes = Axes.Both;

            // Always updated (a hidden drawable isn't, and the hearts arrive while it is); only its content is hidden, which then
            // takes no room in the toolbar.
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
                            Spacing = new Vector2(4, 0),
                            Padding = new MarginPadding { Horizontal = 4, Vertical = 1 },
                            Children = new Drawable[]
                            {
                                heart = new SpriteIcon
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Icon = FontAwesome.Solid.Heart,
                                    Size = new Vector2(11),
                                    Colour = SupporterHeartsRow.HEART,
                                },
                                count = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
                                },
                                segments = new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(2, 0),
                                    Margin = new MarginPadding { Left = 2 },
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

            // The API's state changes on its own thread.
            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Scheduler.AddOnce(Refresh), true);

            if (statisticsProvider != null)
                statisticsProvider.StatisticsUpdated += onStatisticsUpdated;

            Scheduler.AddDelayed(Refresh, refresh_interval, true);
        }

        // A play was submitted: it may have finished today's tasks.
        // Coalesce startup per-ruleset stat bursts into a single refresh.
        private void onStatisticsUpdated(UserStatisticsUpdate update) => Scheduler.AddOnce(Refresh);

        /// <summary>
        /// Asks for the hearts again.
        /// </summary>
        public void Refresh()
        {
            request?.Cancel();
            request = null;
            tasksRequest?.Cancel();
            tasksRequest = null;

            // Only scosu servers have supporter hearts.
            if (api.State.Value != APIState.Online || !api.Endpoints.RanksByStableScore)
            {
                clear();
                return;
            }

            var req = request = new GetSupporterStatusRequest();

            req.Success += status => Schedule(() =>
            {
                if (req != request)
                    return;

                request = null;
                status.DailyTasks = tasks;
                Display(status);
            });
            req.Failure += _ => Schedule(() =>
            {
                if (req != request)
                    return;

                request = null;
                clear();
            });

            // The tasks come separately: the hearts are shown without them until they do (and with the last ones if they fail).
            var tasksReq = tasksRequest = new GetDailyTasksRequest();

            tasksReq.Success += dailyTasks => Schedule(() =>
            {
                if (tasksReq != tasksRequest)
                    return;

                tasksRequest = null;
                var before = tasks;
                tasks = dailyTasks;
                announce(before, dailyTasks);

                if ((APISupporterStatus?)TooltipContent is { } shown)
                    shown.DailyTasks = dailyTasks;
            });

            api.Queue(req);
            api.Queue(tasksReq);
        }

        // Toasts for what the last play did to today's tasks.
        private void announce(APIDailyTasks? before, APIDailyTasks after)
        {
            if (notifications == null)
                return;

            // The day becoming full says it all (with the task that made it so).
            if (DailyTaskToasts.BecameFull(before, after))
            {
                notifications.Post(new SimpleNotification
                {
                    Text = DailyTaskToasts.FullDay(after, (APISupporterStatus?)TooltipContent),
                    Icon = FontAwesome.Solid.Heart,
                    Activated = () =>
                    {
                        game?.ShowWebsite($@"{api.Endpoints.WebsiteUrl}/supporter");
                        return true;
                    },
                });
                return;
            }

            foreach (var task in DailyTaskToasts.NewlyCompleted(before, after))
            {
                notifications.Post(new SimpleNotification
                {
                    Text = DailyTaskToasts.TaskDone(task, after),
                    Icon = FontAwesome.Solid.CheckCircle,
                });
            }
        }

        private void clear()
        {
            tasks = null;
            TooltipContent = null!;
            content.FadeOut(200, Easing.OutQuint);
        }

        /// <summary>
        /// Shows <paramref name="status"/> (also for tests and previews).
        /// </summary>
        public void Display(APISupporterStatus status)
        {
            TooltipContent = status;

            bool lost = status.WeekState == SupporterWeekState.Lost;
            Color4 pending = status.WeekState == SupporterWeekState.AtRisk ? SupporterHeartsRow.StateColour(SupporterWeekState.AtRisk) : Color4.White;

            heart.Icon = status.Hearts > 0 ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart;
            count.Text = status.Hearts.ToLocalisableString();

            // This week's full days out of those needed: pink once full, the rest dim (amber while the week is at risk).
            segments.ChildrenEnumerable = Enumerable.Range(0, Math.Max(1, status.NeededDays)).Select(i =>
            {
                bool full = i < status.Week.FullDays;

                return new Container
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Size = new Vector2(segment_width, segment_height),
                    Masking = true,
                    CornerRadius = segment_height / 2,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = full && !lost ? SupporterHeartsRow.HEART : pending,
                        Alpha = full && !lost ? 1 : status.WeekState == SupporterWeekState.AtRisk ? 0.45f : 0.2f,
                    },
                };
            });

            content.FadeIn(200, Easing.OutQuint);
        }

        public ITooltip<APISupporterStatus> GetCustomTooltip() => new SupporterTooltip();

        // Everything is in the tooltip; the click stops here rather than opening the user menu around it.
        protected override bool OnClick(ClickEvent e) => true;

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

        // (Nothing happens on click, so no click sound.)
        protected override HoverSounds CreateHoverSounds(HoverSampleSet sampleSet) => new HoverSounds(sampleSet);

        protected override void Dispose(bool isDisposing)
        {
            request?.Cancel();
            tasksRequest?.Cancel();

            if (statisticsProvider != null)
                statisticsProvider.StatisticsUpdated -= onStatisticsUpdated;

            base.Dispose(isDisposing);
        }
    }
}
