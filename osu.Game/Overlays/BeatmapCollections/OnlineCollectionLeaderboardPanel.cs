// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Framework.Threading;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Drill-down Leaderboard panel (Feature K): ranked score, completions, FC, avg acc, friends, ruleset, mods, weekly challenges.
    /// Uses small square avatars consistent with scosu design.
    /// </summary>
    public partial class OnlineCollectionLeaderboardPanel : CompositeDrawable
    {
        private readonly APIBeatmapCollectionDetail detail;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        private int page = 1;
        private int generation;
        private ScheduledDelegate? pendingFetch;
        private bool hasFetched;
        private bool disposed;

        /// <summary>
        /// Weeks back from the current one (0 or negative). Only used by the weekly period.
        /// </summary>
        private int weekOffset;

        private ToolbarDropdown<LeaderboardMetric> metricDropdown = null!;
        private ToolbarDropdown<LeaderboardPeriod> periodDropdown = null!;
        /// <summary>
        /// The mods the leaderboard counts: any, none, or an exact combination picked mod by mod.
        /// </summary>
        public readonly CollectionModSelection ModSelection = new CollectionModSelection();

        private CollectionModButton modsButton = null!;
        private CollectionModPicker modsPicker = null!;
        private OnlineCollectionSegmentedToggle scopeToggle = null!;
        private FillFlowContainer weekNavigation = null!;
        private OsuSpriteText weekText = null!;
        private IconButton nextWeekButton = null!;

        private OsuSpriteText statusText = null!;
        private Container meContainer = null!;
        private FillFlowContainer rowsFlow = null!;
        private RoundedButton loadMoreButton = null!;
        private LoadingSpinner spinner = null!;

        public OnlineCollectionLeaderboardPanel(APIBeatmapCollectionDetail detail)
        {
            this.detail = detail;
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            metricDropdown = new ToolbarDropdown<LeaderboardMetric>(ScosuCollectionsStrings.RankByPrefix) { Width = 140 };
            periodDropdown = new ToolbarDropdown<LeaderboardPeriod> { Width = 94 };
            modsButton = new CollectionModButton(ModSelection, toolbar_height) { Action = ToggleModPicker };
            modsPicker = new CollectionModPicker(ModSelection, CollectionModSelection.AvailableMods(collectionRulesets())) { Target = modsButton };
            scopeToggle = new OnlineCollectionSegmentedToggle(ScosuCollectionsStrings.Global, ScosuCollectionsStrings.Friends);

            weekNavigation = new FillFlowContainer
            {
                Height = toolbar_height,
                AutoSizeAxes = Axes.X,
                Direction = FillDirection.Horizontal,
                Alpha = 0,
                Children = new Drawable[]
                {
                    createWeekButton(FontAwesome.Solid.ChevronLeft, ScosuCollectionsStrings.PreviousWeek, -1),
                    new Container
                    {
                        Width = 66,
                        Height = toolbar_height,
                        Child = weekText = new OsuSpriteText
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                            Colour = colourProvider.Content1,
                        },
                    },
                    nextWeekButton = createWeekButton(FontAwesome.Solid.ChevronRight, ScosuCollectionsStrings.NextWeek, 1),
                },
            };

            InternalChildren = new Drawable[]
            {
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Top = toolbar_height + 10 },
                    Children = new Drawable[]
                    {
                        new OsuScrollContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Horizontal = 16, Vertical = 4 },
                            Child = new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 5),
                                Children = new Drawable[]
                                {
                                    statusText = new OsuSpriteText
                                    {
                                        Font = OsuFont.GetFont(size: 11),
                                        Colour = colourProvider.Content2,
                                    },
                                    meContainer = new Container
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                    },
                                    rowsFlow = new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FillDirection.Vertical,
                                        Spacing = new Vector2(0, 4),
                                    },
                                    loadMoreButton = new RoundedButton
                                    {
                                        Anchor = Anchor.TopCentre,
                                        Origin = Anchor.TopCentre,
                                        Width = 120,
                                        Height = 28,
                                        Text = ScosuCollectionsStrings.MoreEntries,
                                        Alpha = 0,
                                        Action = () => Fetch(reset: false),
                                    },
                                },
                            },
                        },
                        spinner = new LoadingSpinner
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Size = new Vector2(32),
                        },
                    },
                },
                // Added after the list and left unmasked, so an open dropdown menu draws (and takes clicks) over the list.
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = toolbar_height,
                    Margin = new MarginPadding { Top = 8 },
                    Padding = new MarginPadding { Horizontal = 16 },
                    Child = new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(6, 0),
                        Children = new Drawable[] { metricDropdown, scopeToggle, periodDropdown, weekNavigation, modsButton },
                    },
                },
                // Over everything, closing when clicking anywhere else.
                modsPicker,
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            metricDropdown.Current.BindValueChanged(_ => queueFetch());
            ModSelection.Changed += queueFetch;

            modsPicker.State.BindValueChanged(e => modsButton.Open = e.NewValue == Visibility.Visible, true);
            scopeToggle.Current.BindValueChanged(_ => queueFetch());
            periodDropdown.Current.BindValueChanged(e =>
            {
                weekOffset = 0;
                updateWeekNavigation();
                queueFetch();
            });

            updateWeekNavigation();
        }

        private IconButton createWeekButton(IconUsage icon, LocalisableString tooltip, int step) => new IconButton
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Size = new Vector2(22),
            Icon = icon,
            IconScale = new Vector2(0.55f),
            TooltipText = tooltip,
            Action = () =>
            {
                weekOffset = Math.Min(0, weekOffset + step);
                updateWeekNavigation();
                queueFetch();
            },
        };

        private void updateWeekNavigation()
        {
            weekNavigation.Alpha = periodDropdown.Current.Value == LeaderboardPeriod.Week ? 1 : 0;
            nextWeekButton.Enabled.Value = weekOffset < 0;

            // The dates themselves are shown with the results below.
            weekText.Text = weekOffset switch
            {
                0 => ScosuCollectionsStrings.ThisWeek,
                -1 => ScosuCollectionsStrings.LastWeek,
                _ => ScosuCollectionsStrings.WeeksAgo(-weekOffset),
            };
        }

        /// <summary>
        /// The picked week as the server writes it (<c>2026-W50</c>), or <c>null</c> for the current one.
        /// </summary>
        private string? requestedWeek()
        {
            if (periodDropdown.Current.Value != LeaderboardPeriod.Week || weekOffset == 0)
                return null;

            var day = DateTime.UtcNow.AddDays(7 * weekOffset);
            return string.Format(CultureInfo.InvariantCulture, @"{0}-W{1:00}", ISOWeek.GetYear(day), ISOWeek.GetWeekOfYear(day));
        }

        private string metric => metricDropdown.Current.Value switch
        {
            LeaderboardMetric.Completions => @"completions",
            LeaderboardMetric.FullCombos => @"fc",
            LeaderboardMetric.Accuracy => @"accuracy",
            _ => @"ranked_score",
        };

        private string scope => scopeToggle.Current.Value ? @"friends" : @"global";

        private string? mods => ModSelection.Query;

        public void ToggleModPicker() => modsPicker.ToggleVisibility();

        public bool ModPickerOpen => modsPicker.State.Value == Visibility.Visible;

        /// <summary>
        /// The rulesets of the collection's maps, most common first.
        /// </summary>
        private IEnumerable<Ruleset> collectionRulesets()
        {
            var names = detail.Beatmaps.GroupBy(b => string.IsNullOrEmpty(b.Ruleset) ? @"osu" : b.Ruleset)
                              .OrderByDescending(g => g.Count())
                              .Select(g => g.Key)
                              .DefaultIfEmpty(@"osu");

            foreach (string name in names)
            {
                var ruleset = rulesets.GetRuleset(name);

                if (ruleset?.Available == true)
                    yield return ruleset.CreateInstance();
            }
        }

        public void EnsureFetched()
        {
            if (!hasFetched)
                Fetch(reset: true);
        }

        /// <summary>
        /// Fetches once the clicks settle: flicking through pills costs one request, not one per click.
        /// </summary>
        private void queueFetch()
        {
            generation++;
            pendingFetch?.Cancel();

            meContainer.Clear();
            rowsFlow.Clear();
            loadMoreButton.Alpha = 0;
            statusText.Text = ScosuCollectionsStrings.LoadingLeaderboard;
            spinner.Show();

            pendingFetch = Scheduler.AddDelayed(() => Fetch(reset: true), 400);
        }

        public void Fetch(bool reset)
        {
            pendingFetch?.Cancel();
            pendingFetch = null;

            if (scope == @"friends" && !api.IsLoggedIn)
            {
                statusText.Text = ScosuCollectionsStrings.FriendsSignIn;
                meContainer.Clear();
                rowsFlow.Clear();
                loadMoreButton.Alpha = 0;
                spinner.Hide();
                return;
            }

            hasFetched = true;
            int gen = ++generation;

            // Only counted once it arrives, so a double click or a failure can't skip a page.
            int requestedPage = reset ? 1 : page + 1;

            if (reset)
            {
                meContainer.Clear();
                rowsFlow.Clear();
                loadMoreButton.Alpha = 0;
            }

            statusText.Text = ScosuCollectionsStrings.LoadingLeaderboard;
            loadMoreButton.Enabled.Value = false;
            spinner.Show();

            var req = new GetBeatmapCollectionLeaderboardRequest(
                detail.Id,
                metric: metric,
                scope: scope,
                mods: mods,
                period: periodDropdown.Current.Value == LeaderboardPeriod.Week ? @"week" : @"all",
                week: requestedWeek(),
                page: requestedPage);

            req.Success += res => Schedule(() =>
            {
                if (disposed || gen != generation) return;
                spinner.Hide();
                page = requestedPage;

                // The server's week_end is exclusive (the next Monday, 00:00 UTC), so the last day of the week is the one before it.
                LocalisableString? week = res.Period == @"week" && res.WeekStart.HasValue && res.WeekEnd.HasValue
                    ? ScosuCollectionsStrings.WeeklyRange(res.WeekStart.Value.UtcDateTime.ToLocalisableString(@"MMM d"), res.WeekEnd.Value.UtcDateTime.AddDays(-1).ToLocalisableString(@"MMM d"))
                    : (LocalisableString?)null;

                if (res.Entries.Count > 0)
                {
                    var maps = ScosuCollectionsStrings.EligibleMaps(res.MapCount);
                    statusText.Text = week == null ? maps : LocalisableString.Interpolate($@"{maps} · {week.Value}");
                }
                else
                    statusText.Text = week == null ? ScosuCollectionsStrings.NoEntries : ScosuCollectionsStrings.NoEntriesInWeek(week.Value);

                // The viewer is listed once: in place when their row is loaded, pinned on top while it isn't.
                long viewerId = res.Me?.UserId ?? (api.IsLoggedIn ? api.LocalUser.Value.OnlineID : 0);

                foreach (var entry in res.Entries)
                {
                    bool isViewer = viewerId > 0 && entry.UserId == viewerId;

                    if (isViewer)
                        meContainer.Clear();

                    rowsFlow.Add(createEntryRow(entry, highlight: isViewer));
                }

                if (reset && res.Me != null && res.Entries.All(e => e.UserId != res.Me.UserId))
                    meContainer.Child = createEntryRow(res.Me, highlight: true);

                loadMoreButton.Text = ScosuCollectionsStrings.MoreEntries;
                loadMoreButton.Action = () => Fetch(reset: false);
                loadMoreButton.Enabled.Value = true;
                loadMoreButton.Alpha = res.HasMore ? 1 : 0;
            });

            req.Failure += ex => Schedule(() =>
            {
                if (disposed || gen != generation) return;
                spinner.Hide();
                statusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuCollectionsStrings.LeaderboardFailed);
                loadMoreButton.Text = OnlineBeatmapCollectionStrings.Retry;
                loadMoreButton.Action = () => Fetch(reset);
                loadMoreButton.Enabled.Value = true;
                loadMoreButton.Alpha = 1;
            });

            api.Queue(req);
        }

        private Drawable createEntryRow(APIBeatmapCollectionLeaderboardEntry entry, bool highlight)
        {
            LocalisableString primaryValue = metric switch
            {
                @"completions" => ScosuCollectionsStrings.ClearsCount(entry.Completions),
                @"fc" => ScosuCollectionsStrings.FullCombosCount(entry.FullCombos),
                @"accuracy" => OnlineCollectionFilterEngine.FormatAccuracy(entry.AverageAccuracy),
                _ => OnlineCollectionFilterEngine.FormatCompactScore(entry.RankedScore),
            };

            var breakdown = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
            };
            var indicator = new SpriteIcon
            {
                Icon = FontAwesome.Solid.ChevronDown,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Size = new Vector2(10),
                Alpha = entry.BeatmapScores.Count > 0 ? 1 : 0,
            };

            var row = new LeaderboardRow(entry.UserId, highlight)
            {
                RelativeSizeAxes = Axes.X,
                Height = 36,
                Masking = true,
                CornerRadius = 6,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = highlight ? colourProvider.Colour3.Opacity(0.28f) : colourProvider.Background4,
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Horizontal = 10 },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 36),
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
                                    Text = $@"#{entry.Rank}",
                                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                                    Colour = entry.Rank <= 3 ? OnlineCollectionFilterEngine.MINT_GAIN_COLOUR : colourProvider.Content2,
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(8, 0),
                                    Children = new Drawable[]
                                    {
                                        indicator,
                                        new UpdateableAvatar(new APIUser { Id = (int)entry.UserId, Username = entry.Username }, isInteractive: false)
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Size = new Vector2(22),
                                            Masking = true,
                                            CornerRadius = 4, // Small square avatar
                                        },
                                        new TruncatingSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            MaxWidth = 220,
                                            Text = highlight ? ScosuCollectionsStrings.You(entry.Username) : entry.Username,
                                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                            Colour = Color4.White,
                                        },
                                    },
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(12, 0),
                                    Children = new Drawable[]
                                    {
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Text = LocalisableString.Interpolate($@"{ScosuCollectionsStrings.ClearsCount(entry.Completions)} · {entry.FullCombos} FC · {OnlineCollectionFilterEngine.FormatAccuracy(entry.AverageAccuracy)}"),
                                            Font = OsuFont.GetFont(size: 11),
                                            Colour = colourProvider.Content2,
                                        },
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Text = primaryValue,
                                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                                            Colour = OnlineCollectionFilterEngine.MINT_GAIN_COLOUR,
                                        },
                                    },
                                },
                            },
                        },
                    },
                },
            };

            if (entry.BeatmapScores.Count == 0)
                return row;

            row.Action = () =>
            {
                if (breakdown.Count > 0)
                {
                    indicator.Icon = FontAwesome.Solid.ChevronDown;
                    breakdown.Clear();
                    return;
                }

                indicator.Icon = FontAwesome.Solid.ChevronUp;
                var scores = entry.BeatmapScores.ToDictionary(s => s.BeatmapId);
                foreach (var map in detail.Beatmaps)
                {
                    if (!scores.TryGetValue(map.Id, out var score))
                        continue;

                    breakdown.Add(new CollectionScoreLine(map, score));
                }
            };
            return new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Children = new Drawable[] { row, breakdown },
            };
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            base.Dispose(isDisposing);
        }

        private const float toolbar_height = 28;

        /// <summary>
        /// One player's line in the list.
        /// </summary>
        public partial class LeaderboardRow : OsuClickableContainer
        {
            public readonly long UserId;
            public readonly bool IsViewer;

            public LeaderboardRow(long userId, bool isViewer)
            {
                UserId = userId;
                IsViewer = isViewer;
            }
        }

        public enum LeaderboardMetric
        {
            [LocalisableDescription(typeof(ScosuCollectionsStrings), nameof(ScosuCollectionsStrings.Score))]
            RankedScore,

            [LocalisableDescription(typeof(ScosuCollectionsStrings), nameof(ScosuCollectionsStrings.Clears))]
            Completions,

            [LocalisableDescription(typeof(ScosuCollectionsStrings), nameof(ScosuCollectionsStrings.Fcs))]
            FullCombos,

            [LocalisableDescription(typeof(ScosuCollectionsStrings), nameof(ScosuCollectionsStrings.AvgAcc))]
            Accuracy,
        }

        public enum LeaderboardPeriod
        {
            [LocalisableDescription(typeof(ScosuCollectionsStrings), nameof(ScosuCollectionsStrings.AllTime))]
            All,

            [LocalisableDescription(typeof(ScosuCollectionsStrings), nameof(ScosuCollectionsStrings.Weekly))]
            Week,
        }

        /// <summary>
        /// A compact <see cref="OsuDropdown{T}"/> for the toolbar, optionally naming what it picks in its header.
        /// </summary>
        public partial class ToolbarDropdown<T> : OsuDropdown<T>
            where T : struct, Enum
        {
            public ToolbarDropdown(LocalisableString prefix = default)
            {
                ((ToolbarDropdownHeader)Header).Prefix = prefix;
                Items = Enum.GetValues<T>();
            }

            protected override DropdownHeader CreateHeader() => new ToolbarDropdownHeader();

            protected override DropdownMenu CreateMenu() => base.CreateMenu().With(menu => menu.MaxHeight = 170);

            private partial class ToolbarDropdownHeader : OsuDropdownHeader
            {
                public LocalisableString Prefix = string.Empty;

                protected override LocalisableString Label
                {
                    get => base.Label;
                    set => base.Label = LocalisableString.Interpolate($@"{Prefix}{value}");
                }

                public ToolbarDropdownHeader()
                {
                    Height = toolbar_height;
                    Margin = new MarginPadding();
                    Foreground.Padding = new MarginPadding { Horizontal = 8, Vertical = 6 };
                    Text.Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold);
                }

                [BackgroundDependencyLoader]
                private void load(OverlayColourProvider colourProvider)
                {
                    // The header's fill matches the panel behind it, so outline it to read as something to press.
                    Masking = true;
                    BorderThickness = 1.5f;
                    BorderColour = colourProvider.Background2;
                }
            }
        }
    }
}
