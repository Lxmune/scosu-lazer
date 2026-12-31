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
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Utils;
using osu.Game.Configuration;
using osu.Game.Extensions;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.Notifications;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Users;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// scosu: the main menu's card of the day, there for as long as the user is logged in (see <see cref="OsuSetting.ScosuMenuShowBriefing"/>):
    /// their ranks and ranked score with what changed since the previous session, the first places lost since then, and today's daily tasks.
    /// The ranks, the score and the tasks follow each play, and the tasks the new day.
    /// While the user is restricted or silenced it says so, with the reason, until when, and a link to the website (also as a
    /// notification, which stays in the notification overlay).
    /// It opens with a greeting for the time of day (see <see cref="MenuGreeting"/>).
    /// Each line leads to what it is about: the ranks and score to the profile, a lost first place to its beatmap; the daily tasks line
    /// opens and closes today's tasks under it. Clicking the rest of the card shows the profile.
    /// </summary>
    public partial class BriefingMenuCard : CornerInfoCard
    {
        private const float transition_duration = 500;

        /// <summary>
        /// How long to wait before asking for the new day's tasks again, while the server still gives the old ones.
        /// </summary>
        private const double new_day_retry_interval = 60000;

        /// <summary>
        /// How old the tasks can get while the menu is open, as with the hearts in the toolbar: they may be done elsewhere, e.g. on another computer.
        /// </summary>
        private const double tasks_refresh_interval = 10 * 60 * 1000;

        private static readonly Color4 warning_colour = Color4Extensions.FromHex(@"ff6b7e");

        /// <summary>
        /// The briefings of this game run, by user and leaderboard. The server starts a new session whenever it is asked
        /// (see <see cref="GetBriefingRequest"/>), so each is only asked for once.
        /// </summary>
        private static readonly Dictionary<(int UserId, string Leaderboard), APIBriefing> briefings = new Dictionary<(int, string), APIBriefing>();

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private IBindable<IReadOnlyList<Mod>> mods { get; set; } = null!;

        [Resolved]
        private LocalUserStatisticsProvider? statisticsProvider { get; set; }

        [Resolved]
        private INotificationOverlay? notifications { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        /// <summary>
        /// Whether the tasks are listed under their line: as long as there is room (see <see cref="AvailableHeight"/>), unless the
        /// user opened or closed the list, which holds until the game closes.
        /// </summary>
        private readonly BindableBool tasksExpanded = new BindableBool(true);

        private bool tasksToggled;

        private TaskList? taskList;

        /// <summary>
        /// How tall the card can be before it covers the menu's buttons.
        /// </summary>
        public Func<float>? AvailableHeight { get; set; }

        private GetBriefingRequest? briefingRequest;
        private GetDailyTasksRequest? tasksRequest;

        /// <summary>
        /// Whose card this is, and on which leaderboard (null on a ruleset the server doesn't rank: then there are only the tasks).
        /// </summary>
        private int userId;

        private RulesetInfo? leaderboard;

        private APIBriefing? briefing;
        private APIDailyTasks? tasks;

        /// <summary>
        /// Whether the server has answered, one way or the other: the card waits for both answers, so that it doesn't grow in steps.
        /// </summary>
        private bool briefingAnswered;

        private bool tasksAnswered;

        private double lastTasksRequest;

        /// <summary>
        /// Whether the user has played since the game started: "last played" is then out of date.
        /// </summary>
        private bool played;

        private string greeting = string.Empty;

        /// <summary>
        /// Where clicking the card goes while the account is restricted or silenced (the appeal or standing page); otherwise the profile.
        /// </summary>
        private string? standingUrl;

        private bool shown;

        private Container content = null!;

        [BackgroundDependencyLoader]
        private void load()
        {
            AutoSizeAxes = Axes.Both;

            InternalChild = Margined = content = new Container
            {
                Width = CARD_WIDTH,
                AutoSizeAxes = Axes.Y,
                Alpha = 0,
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // The API's state changes on its own thread. What is scheduled waits for the menu to be on screen.
            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Refresh());
            localUser.BindTo(api.LocalUser);
            localUser.BindValueChanged(_ => Refresh());
            ruleset.BindValueChanged(_ => Scheduler.AddOnce(updateLeaderboard));
            mods.BindValueChanged(_ => Scheduler.AddOnce(updateLeaderboard));
            accentHue.BindValueChanged(_ => Scheduler.AddOnce(redraw));

            if (statisticsProvider != null)
                statisticsProvider.StatisticsUpdated += onStatisticsUpdated;

            Refresh();
        }

        /// <summary>
        /// Fetches the tasks again, e.g. after a play.
        /// </summary>
        public void Refresh() => Scheduler.AddOnce(fetch);

        private void onStatisticsUpdated(UserStatisticsUpdate update) => Schedule(() =>
        {
            // The first statistics of a session arrive one leaderboard after the other: only those after them come from a play.
            // Not every play is in the play count (quick retries aren't), so the tasks don't wait for it to change.
            if (update.OldStatistics is UserStatistics old)
            {
                played |= update.NewStatistics.PlayCount != old.PlayCount;
                Refresh();
            }

            Scheduler.AddOnce(redraw);
        });

        private void fetch()
        {
            // Only scosu servers have the briefing and the tasks.
            if (!api.IsLoggedIn || !api.Endpoints.RanksByStableScore)
            {
                clear();
                return;
            }

            // While reconnecting, the card stays as it is.
            if (api.State.Value != APIState.Online)
                return;

            if (userId != api.LocalUser.Value.Id)
            {
                clear();
                userId = api.LocalUser.Value.Id;
                greeting = MenuGreeting.Pick(DateTimeOffset.Now, api.LocalUser.Value.Username, new Random());
            }

            updateLeaderboard();
            fetchTasks();
        }

        private void clear()
        {
            briefingRequest?.Cancel();
            briefingRequest = null;
            tasksRequest?.Cancel();
            tasksRequest = null;

            userId = 0;
            leaderboard = null;
            briefing = null;
            tasks = null;
            briefingAnswered = tasksAnswered = played = false;

            shown = false;
            content.FadeOut(transition_duration, Easing.OutQuint);
        }

        /// <summary>
        /// Follows the leaderboard that the selected ruleset and mods play on: Relax and Autopilot have their own (see <see cref="RelaxLeaderboards"/>).
        /// </summary>
        private void updateLeaderboard()
        {
            if (userId == 0 || api.State.Value != APIState.Online)
                return;

            var board = ruleset.Value.IsLegacyRuleset() ? ruleset.Value.GetLeaderboardRuleset(mods.Value.Select(m => m.Acronym)) : null;

            // Asked already, and it went well.
            if (briefingAnswered && board?.ShortName == leaderboard?.ShortName && (board == null || briefing != null))
                return;

            if (briefingRequest != null && board?.ShortName == leaderboard?.ShortName)
                return;

            briefingRequest?.Cancel();
            briefingRequest = null;

            leaderboard = board;
            briefing = null;
            briefingAnswered = false;

            if (board == null || briefings.TryGetValue((userId, board.ShortName), out briefing))
            {
                briefingAnswered = true;
                Scheduler.AddOnce(redraw);
                return;
            }

            int user = userId;
            var req = briefingRequest = new GetBriefingRequest(board);

            req.Success += answer => Schedule(() =>
            {
                // The server has started the session: the answer counts even if it is for a leaderboard left in the meantime.
                bool first = briefings.Keys.All(key => key.UserId != user);
                briefings[(user, board.ShortName)] = answer;

                if (first)
                    notifyStanding(answer.Standing);

                if (req != briefingRequest)
                    return;

                briefingRequest = null;
                briefing = answer;
                briefingAnswered = true;
                redraw();
            });
            req.Failure += _ => Schedule(() =>
            {
                if (req != briefingRequest)
                    return;

                // Asked again on the next refresh; until then the card does without what changed.
                briefingRequest = null;
                briefingAnswered = true;
                redraw();
            });

            api.Queue(req);
        }

        private void fetchTasks()
        {
            tasksRequest?.Cancel();
            lastTasksRequest = Time.Current;

            var req = tasksRequest = new GetDailyTasksRequest();

            req.Success += answer => Schedule(() =>
            {
                if (req != tasksRequest)
                    return;

                tasksRequest = null;
                tasks = answer;
                tasksAnswered = true;
                redraw();
            });
            req.Failure += _ => Schedule(() =>
            {
                if (req != tasksRequest)
                    return;

                tasksRequest = null;

                // Those of today are still good, those of another day aren't.
                if (tasks?.ResetsAt <= DateTimeOffset.Now)
                    tasks = null;

                tasksAnswered = true;
                redraw();
            });

            api.Queue(req);
        }

        private void redraw()
        {
            if (userId == 0 || !briefingAnswered || !tasksAnswered)
                return;

            var statistics = leaderboard == null ? null : statisticsProvider?.GetStatisticsFor(leaderboard);
            var standing = standingText(briefing?.Standing);

            standingUrl = standing != null ? standingPage(briefing!.Standing!) : null;

            var rows = new List<BriefingRow>();

            if (standing != null)
            {
                rows.Add(new BriefingRow(FontAwesome.Solid.Ban, standing.Value, warning_colour, ScosuDailyStrings.OpenOnWebsite,
                    () => game?.OpenUrlExternally(standingUrl!), warning_colour));
            }

            foreach (var line in DailyTaskFormatting.BriefingLines(briefing, statistics))
            {
                var (icon, tooltip, action) = target(line);
                Color4 iconColour = line.Improved switch
                {
                    true => colours.Lime1,
                    false => warning_colour,
                    null => ScosuMenuStyle.VIOLET,
                };

                // The line about the global rank is in the rank's colour.
                Color4? textColour = line.Kind == DailyTaskFormatting.BriefingChangeKind.GlobalRank && (statistics?.GlobalRank ?? briefing?.GlobalRank?.Now) is long rank
                    ? GlobalRankColours.Flat(rank)
                    : null;

                rows.Add(new BriefingRow(icon, line.Text, iconColour, tooltip, action, textColour));
            }

            var bodyChildren = new List<Drawable>(rows);
            taskList = null;

            if (tasks?.Tasks.Count > 0)
            {
                int done = tasks.Tasks.Count(t => t.Completed);
                var tasksRow = new BriefingRow(FontAwesome.Solid.Tasks, ScosuDailyStrings.TasksSummary(done, tasks.Tasks.Count, tasks.Streaks.Daily),
                    tasks.IsFullDay ? colours.Lime1 : ScosuMenuStyle.VIOLET, default, toggleTasks, ScosuMenuStyle.TEXT_DIM, tasksExpanded);

                rows.Add(tasksRow);
                bodyChildren.Add(tasksRow);
                bodyChildren.Add(taskList = new TaskList(tasks, tasksExpanded));
            }
            else
            {
                var tasksRow = new BriefingRow(FontAwesome.Solid.Tasks, ScosuDailyStrings.TasksUnavailable, ScosuMenuStyle.TEXT_DIM, default, Refresh, ScosuMenuStyle.TEXT_DIM);
                rows.Add(tasksRow);
                bodyChildren.Add(tasksRow);
            }

            var body = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 1),
                // The rows' hover highlight reaches past the text, which stays aligned with the title.
                Margin = new MarginPadding { Horizontal = -BriefingRow.INSET },
                Children = bodyChildren,
            };

            var header = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                // Nothing to compare with the first time.
                                Text = (briefing?.Since != null ? ScosuDailyStrings.SinceLastTime : ScosuDailyStrings.DailyTasks).ToUpper(),
                                Font = ScosuMenuStyle.Eyebrow,
                                Spacing = new Vector2(1.5f, 0),
                                Colour = ScosuMenuStyle.VIOLET,
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Text = briefing?.Since is DateTimeOffset since && !played ? ScosuDailyStrings.LastPlayed(DrawableDate.Relative(since)) : string.Empty,
                                Font = ScosuMenuStyle.Body(11),
                                Colour = ScosuMenuStyle.TEXT_DIM,
                            },
                        },
                    },
                    new OsuTextFlowContainer(t => t.Font = ScosuMenuStyle.Display(22))
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Text = greeting,
                    },
                }
            };

            content.Children = new Drawable[]
            {
                CreateSurface(),
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 8),
                    Padding = new MarginPadding(ScosuMenuStyle.CARD_PADDING),
                    Children = new Drawable[]
                    {
                        header,
                        body,
                    },
                },
            };

            // Redrawn in place, except the first time: the lines then come in one after the other, once the card has slid in.
            for (int i = 0; i < rows.Count; i++)
            {
                if (shown)
                    rows[i].Alpha = 1;
                else
                    rows[i].Delay(150 + i * 60).FadeIn(400, Easing.OutQuint);
            }

            shown = true;
            content.FadeIn(transition_duration, Easing.OutQuint);
        }

        private void toggleTasks()
        {
            tasksToggled = true;
            tasksExpanded.Toggle();
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (shown && !tasksToggled && taskList?.IsLoaded == true && AvailableHeight != null)
                tasksExpanded.Value = DrawHeight - taskList.Height + taskList.OpenHeight <= AvailableHeight();
        }

        protected override void Update()
        {
            base.Update();

            if (!shown || tasksRequest != null || api.State.Value != APIState.Online)
                return;

            // A new day has new tasks.
            bool newDay = tasks != null && DateTimeOffset.Now >= tasks.ResetsAt;

            if (Time.Current - lastTasksRequest > (newDay ? new_day_retry_interval : tasks_refresh_interval))
                fetchTasks();
        }

        /// <summary>
        /// Where a change leads: its icon, what clicking it does, and that in a tooltip.
        /// </summary>
        private (IconUsage Icon, LocalisableString Tooltip, Action Action) target(DailyTaskFormatting.BriefingChange change)
        {
            switch (change.Kind)
            {
                case DailyTaskFormatting.BriefingChangeKind.GlobalRank:
                    return (FontAwesome.Solid.GlobeAmericas, ScosuDailyStrings.ShowYourProfile, showProfile);

                case DailyTaskFormatting.BriefingChangeKind.CountryRank:
                    return (FontAwesome.Solid.Flag, ScosuDailyStrings.ShowYourProfile, showProfile);

                case DailyTaskFormatting.BriefingChangeKind.RankedScore:
                    return (FontAwesome.Solid.ChartLine, ScosuDailyStrings.ShowYourProfile, showProfile);

                case DailyTaskFormatting.BriefingChangeKind.LostFirst when change.BeatmapId > 0:
                    return (FontAwesome.Solid.Crown, Hub.MenuHubStrings.OpenBeatmap, () => game?.ShowBeatmap((int)change.BeatmapId));

                default:
                    // The other first places lost are on the profile.
                    return (FontAwesome.Solid.Crown, ScosuDailyStrings.ShowYourProfile, showProfile);
            }
        }

        private void showProfile() => game?.ShowUser(api.LocalUser.Value);

        /// <summary>
        /// What the card says about the account's standing, or null in good standing.
        /// </summary>
        private static LocalisableString? standingText(APIBriefing.StandingNotice? standing)
        {
            if (standing == null)
                return null;

            if (standing.Restricted)
            {
                return string.IsNullOrWhiteSpace(standing.RestrictionReason)
                    ? ScosuDailyStrings.RestrictedNoReason
                    : ScosuDailyStrings.Restricted(standing.RestrictionReason);
            }

            if (standing.SilencedUntil is DateTimeOffset until)
            {
                LocalisableString when = ScosuTextFormatting.ShortDateTime(until.LocalDateTime);

                return string.IsNullOrWhiteSpace(standing.SilenceReason)
                    ? ScosuDailyStrings.SilencedNoReason(when)
                    : ScosuDailyStrings.Silenced(when, standing.SilenceReason);
            }

            return null;
        }

        /// <summary>
        /// A restriction is appealed on the website's appeal page; a silence's details are in the account settings.
        /// </summary>
        private string standingPage(APIBriefing.StandingNotice standing)
            => standing.Restricted && !string.IsNullOrEmpty(standing.AppealUrl) ? standing.AppealUrl : $@"{api.Endpoints.WebsiteUrl}/home/account/edit";

        /// <summary>
        /// Also posts the standing as a notification, so it can be read again after the card is gone.
        /// </summary>
        private void notifyStanding(APIBriefing.StandingNotice? standing)
        {
            if (notifications == null || standing == null || standingText(standing) is not LocalisableString text)
                return;

            string url = standingPage(standing);

            notifications.Post(new SimpleNotification
            {
                Icon = FontAwesome.Solid.Ban,
                Text = text,
                Activated = () =>
                {
                    game?.OpenUrlExternally(url);
                    return true;
                },
            });
        }

        protected override bool OnClick(ClickEvent e)
        {
            if (!shown)
                return false;

            if (standingUrl != null)
                game?.OpenUrlExternally(standingUrl);
            else
                showProfile();

            return true;
        }

        protected override void Dispose(bool isDisposing)
        {
            if (statisticsProvider != null)
                statisticsProvider.StatisticsUpdated -= onStatisticsUpdated;

            briefingRequest?.Cancel();
            tasksRequest?.Cancel();
            base.Dispose(isDisposing);
        }

        /// <summary>
        /// One line of the briefing: an icon for what it is about (coloured by whether it got better or worse), the line, and an arrow
        /// on hover. Clicking it goes to what it is about, or, when expandable, opens something under it (then its arrow points down and stays).
        /// </summary>
        private partial class BriefingRow : OsuClickableContainer
        {
            /// <summary>
            /// How far the row's highlight reaches past its text on either side.
            /// </summary>
            public const float INSET = 6;

            private const float icon_column = 20;

            /// <summary>
            /// The arrow's alpha when it shows without hovering: a row that opens something under it always shows it.
            /// </summary>
            private const float expandable_arrow_alpha = 0.45f;

            private readonly Box highlight;
            private readonly SpriteIcon arrow;
            private readonly bool expandable;
            private readonly IBindable<bool> expanded = new Bindable<bool>();

            public BriefingRow(IconUsage icon, LocalisableString text, Color4 iconColour, LocalisableString tooltip, Action action, Color4? textColour = null,
                               IBindable<bool>? expands = null)
            {
                expandable = expands != null;
                if (expands != null)
                    expanded.BindTo(expands);

                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;
                Masking = true;
                CornerRadius = 6;
                Alpha = 0;
                Action = action;
                TooltipText = tooltip;

                Children = new Drawable[]
                {
                    highlight = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White,
                        Alpha = 0,
                    },
                    new SpriteIcon
                    {
                        // On the first line of the text, which may wrap.
                        Position = new Vector2(INSET + 1, 7),
                        Icon = icon,
                        Size = new Vector2(11),
                        Colour = iconColour,
                    },
                    new OsuTextFlowContainer(t =>
                    {
                        t.Font = ScosuMenuStyle.Body(13, FontWeight.SemiBold);
                        if (textColour is Color4 colour)
                            t.Colour = colour;
                    })
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding { Left = INSET + icon_column, Right = INSET + 14, Vertical = 4 },
                        Text = text,
                    },
                    arrow = new SpriteIcon
                    {
                        // On the first line of the text, like the icon.
                        Anchor = expandable ? Anchor.TopRight : Anchor.CentreRight,
                        // Turns over about its centre when what the row opens opens.
                        Origin = expandable ? Anchor.Centre : Anchor.CentreRight,
                        Position = expandable ? new Vector2(-INSET - 4, 11) : new Vector2(-INSET + 4, 0),
                        Icon = expandable ? FontAwesome.Solid.ChevronDown : FontAwesome.Solid.ChevronRight,
                        Size = new Vector2(8),
                        Alpha = expandable ? expandable_arrow_alpha : 0,
                    },
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                if (!expandable)
                    return;

                // The arrow turns over, and the tooltip says what clicking does now.
                expanded.BindValueChanged(e =>
                {
                    arrow.RotateTo(e.NewValue ? 180 : 0, 300, Easing.OutQuint);
                    TooltipText = e.NewValue ? ScosuDailyStrings.HideTasks : ScosuDailyStrings.ShowTasks;
                }, true);
                arrow.FinishTransforms();
            }

            protected override bool OnHover(HoverEvent e)
            {
                highlight.FadeTo(0.07f, 150, Easing.OutQuint);

                if (expandable)
                    arrow.FadeTo(0.9f, 150, Easing.OutQuint);
                else
                    arrow.FadeTo(0.7f, 150, Easing.OutQuint).MoveToX(-INSET, 200, Easing.OutQuint);

                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                highlight.FadeOut(250, Easing.OutQuint);

                if (expandable)
                    arrow.FadeTo(expandable_arrow_alpha, 250, Easing.OutQuint);
                else
                    arrow.FadeOut(250, Easing.OutQuint).MoveToX(-INSET + 4, 250, Easing.OutQuint);

                base.OnHoverLost(e);
            }
        }

        /// <summary>
        /// Today's daily tasks, under the briefing's daily tasks line, which opens and closes the list.
        /// </summary>
        private partial class TaskList : Container
        {
            private const float transition_duration = 300;

            private readonly APIDailyTasks tasks;
            private readonly IBindable<bool> expanded;
            private readonly FillFlowContainer flow;
            private readonly OsuSpriteText untilReset;

            /// <summary>
            /// How tall the list is when open.
            /// </summary>
            public float OpenHeight => flow.DrawHeight;

            private int shownMinutes = -1;
            private bool opened;

            public TaskList(APIDailyTasks tasks, IBindable<bool> expanded)
            {
                this.tasks = tasks;
                this.expanded = expanded.GetBoundCopy();

                RelativeSizeAxes = Axes.X;
                // Not auto-sized: its height follows what it holds in Update, so opening and closing can't fight a transform.
                Height = 0;
                Masking = true;

                Child = flow = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 5),
                    // Under the line's text, as far in as it.
                    Padding = new MarginPadding { Left = BriefingRow.INSET + 20, Right = BriefingRow.INSET, Top = 4 },
                    ChildrenEnumerable = tasks.Tasks.Select(task => new DailyTaskRow(task, tasks.Mode)),
                };

                flow.Add(untilReset = new OsuSpriteText
                {
                    Font = ScosuMenuStyle.Body(11),
                    Colour = ScosuMenuStyle.TEXT_DIM,
                });
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                expanded.BindValueChanged(e => flow.FadeTo(e.NewValue ? 1 : 0, e.NewValue ? transition_duration : transition_duration / 2, Easing.OutQuint), true);
                flow.FinishTransforms();
            }

            protected override void Update()
            {
                base.Update();

                int minutes = Math.Max(1, (int)Math.Ceiling((tasks.ResetsAt - DateTimeOffset.Now).TotalMinutes));

                if (minutes == shownMinutes)
                    return;

                shownMinutes = minutes;
                untilReset.Text = ScosuDailyStrings.NewTasksIn(minutes >= 60 ? ScosuTimeStrings.HoursMinutes(minutes / 60, minutes % 60) : ScosuTimeStrings.Minutes(minutes));
            }

            protected override void UpdateAfterChildren()
            {
                base.UpdateAfterChildren();

                float target = expanded.Value ? flow.DrawHeight : 0;

                // Already open (or closed) when drawn: only the user's clicks move it.
                Height = opened ? (float)Interpolation.DampContinuously(Height, target, transition_duration / 4, Time.Elapsed) : target;
                opened = true;
            }
        }
    }
}
