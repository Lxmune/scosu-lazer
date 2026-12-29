// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Leaderboards;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;
using osu.Game.Screens.Play.HUD;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// The end of a collection play session: the session's total, grade and stats, and every map of the collection with its pass
    /// (or why it has none). A pass opens its normal results screen.
    /// </summary>
    public partial class CollectionResultsView : CompositeDrawable
    {
        public record Entry(APIBeatmapCollectionBeatmap Map, CollectionMapOutcome Outcome, CollectionPlayResults.Play? Play);

        public const float MAX_WIDTH = 1240;

        public Action? Done { get; init; }
        public Action? PlayAgain { get; init; }

        /// <summary>
        /// Plays the maps that were started but not passed again. Offered only when there are some.
        /// </summary>
        public Action<IReadOnlyList<APIBeatmapCollectionBeatmap>>? ReplayUncleared { get; init; }

        public Action<ScoreInfo>? ViewScore { get; init; }

        public readonly CollectionPlayResults Results;
        public readonly IReadOnlyList<Entry> Entries;

        private readonly string collectionName;
        private readonly OnlineCollectionPlayOrder order;
        private readonly bool endedEarly;

        private Container panel = null!;
        private TotalScoreCounter totalCounter = null!;
        private Container gradeContainer = null!;
        private FillFlowContainer<Drawable> rowsFlow = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public CollectionResultsView(string collectionName, OnlineCollectionPlayOrder order, bool endedEarly, CollectionPlayResults results, IReadOnlyList<Entry> entries)
        {
            this.collectionName = collectionName;
            this.order = order;
            this.endedEarly = endedEarly;
            Results = results;
            Entries = entries;

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var uncleared = Entries.Where(e => e.Outcome == CollectionMapOutcome.NotCleared).Select(e => e.Map).ToArray();

            InternalChild = panel = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 14,
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Colour = Color4.Black.Opacity(0.5f),
                    Radius = 30,
                },
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background6.Opacity(0.96f),
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 128),
                            new Dimension(),
                            new Dimension(GridSizeMode.Absolute, 64),
                        },
                        Content = new[]
                        {
                            new[] { createHeader() },
                            new[]
                            {
                                new GridContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Horizontal = 28, Top = 20, Bottom = 8 },
                                    ColumnDimensions = new[]
                                    {
                                        new Dimension(GridSizeMode.Absolute, 320),
                                        new Dimension(GridSizeMode.Absolute, 24),
                                        new Dimension(),
                                    },
                                    Content = new[] { new[] { createSummary(), Empty(), createMapList() } },
                                },
                            },
                            new[] { createFooter(uncleared) },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            panel.FadeInFromZero(300, Easing.OutQuint).ScaleTo(0.97f).ScaleTo(1, 500, Easing.OutQuint);

            Scheduler.AddDelayed(() => totalCounter.Current.Value = Results.Total, 250);

            gradeContainer.Hide();
            Scheduler.AddDelayed(() =>
            {
                gradeContainer.FadeIn(200).ScaleTo(1.6f).ScaleTo(1, 700, Easing.OutElasticHalf);
            }, 900);

            int i = 0;

            foreach (var row in rowsFlow)
            {
                double delay = 200 + Math.Min(i++, 14) * 45;
                row.Alpha = 0;
                row.MoveToX(24).Delay(delay).MoveToX(0, 400, Easing.OutQuint);
                row.Delay(delay).FadeTo(row is ResultRow r && !r.IsCleared ? 0.6f : 1, 300, Easing.OutQuint);
            }
        }

        protected override void Update()
        {
            base.Update();
            panel.Width = Math.Min(1, MAX_WIDTH / Math.Max(1, DrawWidth));
        }

        private Drawable createHeader()
        {
            var best = Results.Plays.OrderByDescending(p => p.TotalScore).FirstOrDefault();

            LocalisableString orderText = order == OnlineCollectionPlayOrder.Shuffle ? ScosuCollectionResultsStrings.Shuffled : ScosuCollectionResultsStrings.InOrder;
            int cleared = Entries.Count(e => e.Outcome == CollectionMapOutcome.Cleared);
            var subtitle = new List<LocalisableString>
            {
                orderText,
                ScosuCollectionResultsStrings.Cleared(cleared, Entries.Count),
                ScosuCollectionResultsStrings.Played(OnlineCollectionDetailStrings.FormatDuration((int)Math.Round(Results.PlaySeconds))),
            };

            if (endedEarly)
                subtitle.Add(ScosuCollectionResultsStrings.EndedEarly);

            var background = new UpdateableBeatmapBackgroundSprite
            {
                RelativeSizeAxes = Axes.Both,
                Alpha = 0.4f,
            };

            if (best != null)
                background.Beatmap.Value = best.Score.BeatmapInfo;

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    background,
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ColourInfo.GradientHorizontal(colourProvider.Background6, colourProvider.Background6.Opacity(0.55f)),
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 1,
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        Colour = Color4.White.Opacity(0.08f),
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding { Left = 30, Right = 220 },
                        Spacing = new Vector2(0, 4),
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Text = ScosuCollectionResultsStrings.Title,
                                Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
                                Spacing = new Vector2(2, 0),
                                Colour = colourProvider.Highlight1,
                            },
                            new TruncatingSpriteText
                            {
                                RelativeSizeAxes = Axes.X,
                                Text = collectionName,
                                Font = OsuFont.GetFont(size: 34, weight: FontWeight.Bold),
                            },
                            new OsuSpriteText
                            {
                                Text = ScosuTextFormatting.Join(subtitle, @"  ·  "),
                                Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Content2,
                            },
                        },
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Margin = new MarginPadding { Right = 34 },
                        Spacing = new Vector2(0, 4),
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Text = ScosuCollectionResultsStrings.Overall,
                                Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
                                Spacing = new Vector2(2, 0),
                                Colour = colourProvider.Content2,
                            },
                            gradeContainer = new Container
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Size = new Vector2(132, 66),
                                Child = new DrawableRank(Results.OverallRank),
                            },
                        },
                    },
                },
            };
        }

        private Drawable createSummary()
        {
            long delta = Results.BestsDelta;
            bool hadBests = Results.Plays.Any(p => p.PreviousBest != null);

            LocalisableString deltaText = hadBests
                ? ScosuCollectionResultsStrings.AgainstBests(delta >= 0 ? @"▲ +" : @"▼ −", Math.Abs(delta))
                : Results.FirstClears > 0 ? ScosuCollectionResultsStrings.FirstClears(Results.FirstClears) : string.Empty;

            Color4 deltaColour = !hadBests ? colours.Blue1 : delta >= 0 ? OnlineCollectionFilterEngine.MINT_GAIN_COLOUR : colours.Red1;

            var grades = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(12, 6),
            };

            foreach (var (rank, count) in Results.GradeCounts)
            {
                grades.Add(new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4, 0),
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(42, 21),
                            Child = new DrawableRank(rank),
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = $@"×{count}",
                            Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
                        },
                    },
                });
            }

            return new OsuScrollContainer
            {
                RelativeSizeAxes = Axes.Both,
                ScrollbarVisible = false,
                Child = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 14),
                    Children = new Drawable[]
                    {
                        new Container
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
                                    Colour = ColourInfo.GradientVertical(colourProvider.Background3, colourProvider.Background4),
                                },
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Padding = new MarginPadding { Horizontal = 18, Vertical = 14 },
                                    Spacing = new Vector2(0, 2),
                                    Children = new Drawable[]
                                    {
                                        sectionLabel(ScosuCollectionResultsStrings.TotalScore),
                                        totalCounter = new TotalScoreCounter(),
                                        new OsuSpriteText
                                        {
                                            Text = deltaText,
                                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                            Colour = deltaColour,
                                        },
                                    },
                                },
                            },
                        },
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            RowDimensions = new[]
                            {
                                new Dimension(GridSizeMode.AutoSize),
                                new Dimension(GridSizeMode.AutoSize),
                                new Dimension(GridSizeMode.AutoSize),
                            },
                            Content = new[]
                            {
                                new[]
                                {
                                    statTile(ScosuCollectionResultsStrings.Accuracy, $@"{Results.Accuracy * 100:0.00}%", ScosuCollectionResultsStrings.WeightedByObjects),
                                    statTile(ScosuCollectionResultsStrings.BestCombo, $@"{Results.BestCombo:N0}x"),
                                },
                                new[]
                                {
                                    statTile(ScosuCollectionResultsStrings.FullCombos, $@"{Results.FullCombos} / {Results.Plays.Count}"),
                                    statTile(ScosuCollectionResultsStrings.Misses, $@"{Results.Misses:N0}", Results.Plays.Count > 0 ? ScosuCollectionResultsStrings.PerMap((double)Results.Misses / Results.Plays.Count) : (LocalisableString?)null),
                                },
                                new[]
                                {
                                    statTile(ScosuCollectionResultsStrings.NewBests, $@"{Results.NewBests}", Results.FirstClears > 0 ? ScosuCollectionResultsStrings.AddedFirstClears(Results.FirstClears) : (LocalisableString?)null),
                                    statTile(ScosuCollectionResultsStrings.PlayTime, OnlineCollectionDetailStrings.FormatDuration((int)Math.Round(Results.PlaySeconds))),
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 8),
                            Children = new Drawable[]
                            {
                                sectionLabel(ScosuCollectionResultsStrings.Grades),
                                grades,
                            },
                        },
                    },
                },
            };
        }

        private Drawable createMapList()
        {
            int cleared = Entries.Count(e => e.Outcome == CollectionMapOutcome.Cleared);
            var notReached = Entries.Where(e => e.Outcome == CollectionMapOutcome.NotReached).ToArray();

            rowsFlow = new FillFlowContainer<Drawable>
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
                Padding = new MarginPadding { Right = 10, Bottom = 6 },
            };

            int position = 0;

            foreach (var entry in Entries)
            {
                position++;

                // A session stopped early can leave hundreds of maps behind: they're summed up in one line instead.
                if (entry.Outcome == CollectionMapOutcome.NotReached)
                    continue;

                rowsFlow.Add(new ResultRow(entry, position)
                {
                    Action = entry.Play != null && ViewScore != null ? () => ViewScore(entry.Play.Score) : null,
                });
            }

            if (notReached.Length > 0)
            {
                rowsFlow.Add(new OsuSpriteText
                {
                    Margin = new MarginPadding { Left = 12, Top = 4 },
                    Text = ScosuCollectionResultsStrings.Unreached(notReached.Length),
                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                    Colour = colourProvider.Content2,
                });
            }

            return new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize), new Dimension() },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 28,
                            Padding = new MarginPadding { Right = 10 },
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = ScosuCollectionResultsStrings.MapsCleared(cleared, Entries.Count),
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
                                    Spacing = new Vector2(1.5f, 0),
                                    Colour = colourProvider.Content2,
                                },
                                new ResultRow.ColumnHeader(),
                            },
                        },
                    },
                    new Drawable[]
                    {
                        new OsuScrollContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Child = rowsFlow,
                        },
                    },
                },
            };
        }

        private Drawable createFooter(IReadOnlyList<APIBeatmapCollectionBeatmap> uncleared)
        {
            var buttons = new FillFlowContainer
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(10, 0),
            };

            if (uncleared.Count > 0 && ReplayUncleared != null)
            {
                buttons.Add(new RoundedButton
                {
                    Width = 190,
                    Height = 38,
                    BackgroundColour = colourProvider.Background3,
                    Text = ScosuCollectionResultsStrings.RetryUncleared(uncleared.Count),
                    Action = () => ReplayUncleared(uncleared),
                });
            }

            if (PlayAgain != null)
            {
                buttons.Add(new RoundedButton
                {
                    Width = 140,
                    Height = 38,
                    BackgroundColour = colourProvider.Background3,
                    Text = ScosuCollectionResultsStrings.PlayAgain,
                    Action = PlayAgain,
                });
            }

            buttons.Add(new RoundedButton
            {
                Width = 120,
                Height = 38,
                BackgroundColour = colourProvider.Colour3,
                Text = ScosuCollectionResultsStrings.Done,
                Action = () => Done?.Invoke(),
            });

            return new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Horizontal = 28 },
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 1,
                        Colour = Color4.White.Opacity(0.08f),
                    },
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = ViewScore != null && Results.Plays.Count > 0 ? ScosuCollectionResultsStrings.OpenResultsHint : string.Empty,
                        Font = OsuFont.GetFont(size: 13),
                        Colour = colourProvider.Content2,
                    },
                    buttons,
                },
            };
        }

        private OsuSpriteText sectionLabel(LocalisableString text) => new OsuSpriteText
        {
            Text = text,
            Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
            Spacing = new Vector2(1.5f, 0),
            Colour = colourProvider.Content2,
        };

        private Drawable statTile(LocalisableString label, string value, LocalisableString? note = null) => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = 66,
            Padding = new MarginPadding(3),
            Child = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 8,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background4,
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding { Horizontal = 12 },
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Text = label,
                                Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Content2,
                            },
                            new OsuSpriteText
                            {
                                Text = value,
                                Font = OsuFont.GetFont(size: 22, weight: FontWeight.Bold),
                            },
                            new OsuSpriteText
                            {
                                Text = note ?? string.Empty,
                                Font = OsuFont.GetFont(size: 11),
                                Colour = colourProvider.Foreground1,
                                Alpha = note == null ? 0 : 1,
                            },
                        },
                    },
                },
            },
        };

        private partial class TotalScoreCounter : RollingCounter<long>
        {
            protected override double RollingDuration => 1600;

            protected override Easing RollingEasing => Easing.OutPow10;

            protected override LocalisableString FormatCount(long count) => count.ToString(@"N0");

            protected override OsuSpriteText CreateSpriteText() => new OsuSpriteText
            {
                Font = OsuFont.GetFont(size: 46, weight: FontWeight.Bold, fixedWidth: true),
                Spacing = new Vector2(-2, 0),
            };
        }

        /// <summary>
        /// One map of the collection: its pass (grade, mods, accuracy, combo, score and change against the previous best),
        /// or why it has none.
        /// </summary>
        public partial class ResultRow : OsuClickableContainer
        {
            public const float HEIGHT = 66;

            public readonly Entry Entry;

            public bool IsCleared => Entry.Play != null;

            private readonly int position;
            private Box background = null!;
            private GridContainer grid = null!;
            private Drawable[] cells = null!;
            private bool? compact;

            [Resolved]
            private OverlayColourProvider colourProvider { get; set; } = null!;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public ResultRow(Entry entry, int position)
            {
                Entry = entry;
                this.position = position;

                RelativeSizeAxes = Axes.X;
                Height = HEIGHT;
                Masking = true;
                CornerRadius = 8;
            }

            [BackgroundDependencyLoader]
            private void load(RealmAccess? realm)
            {
                var play = Entry.Play;
                var map = Entry.Map;

                Color4 accent = play != null ? OsuColour.ForRank(play.Rank) : statusColour();

                cells = new[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = accent,
                    },
                    Empty(),
                    new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = position.ToString(),
                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                        Colour = colourProvider.Content2,
                    },
                    CollectionScoreLine.CreateCover(map, cover_width, HEIGHT - 14, play?.Score.BeatmapInfo ?? CollectionScoreLine.FindLocal(realm, map.Id)),
                    Empty(),
                    createGradeCell(play),
                    Empty(),
                    createTitleCell(map, play),
                    // Masked: the mod display fades itself in, so a narrow row hides it by its zero width.
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        Child = createModsCell(play),
                    },
                    createValueCell(play != null ? $@"{play.Accuracy * 100:0.00}%" : @"—",
                        play == null ? (LocalisableString?)null : play.Misses == 0 ? ScosuCollectionResultsStrings.NoMisses : ScosuCollectionResultsStrings.MissCount(play.Misses),
                        play != null && play.Misses > 0 ? colours.Red1 : colourProvider.Content2),
                    createValueCell(play != null ? $@"{play.Combo:N0}x" : @"—",
                        play == null ? (LocalisableString?)null : play.IsFullCombo ? ScosuCollectionResultsStrings.FullCombo : play.MaxCombo > 0 ? ScosuCollectionResultsStrings.OfCombo(play.MaxCombo) : (LocalisableString?)null,
                        play != null && play.IsFullCombo ? colours.Lime1 : colourProvider.Content2),
                    createScoreCell(play),
                    new SpriteIcon
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(12),
                        Icon = FontAwesome.Solid.ChevronRight,
                        Colour = colourProvider.Content2,
                        Alpha = play != null ? 1 : 0,
                    },
                };

                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background4,
                    },
                    grid = new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ColumnDimensions = columns(false),
                        Content = new[] { cells },
                    },
                };
            }

            protected override void Update()
            {
                base.Update();

                bool narrow = DrawWidth < COMPACT_WIDTH;

                if (narrow == compact)
                    return;

                compact = narrow;
                grid.ColumnDimensions = columns(narrow);
                cells[COLUMN_MODS].Alpha = cells[COLUMN_COMBO].Alpha = narrow ? 0 : 1;
            }

            protected override bool OnHover(HoverEvent e)
            {
                if (Action != null)
                    background.FadeColour(colourProvider.Background3, 150, Easing.OutQuint);

                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                background.FadeColour(colourProvider.Background4, 300, Easing.OutQuint);
                base.OnHoverLost(e);
            }

            internal const float COMPACT_WIDTH = 760;
            internal const int COLUMN_MODS = 8;
            internal const int COLUMN_COMBO = 10;

            /// <summary>
            /// Rows and the header share these so their columns line up. Narrow rows drop mods and combo.
            /// </summary>
            internal static Dimension[] columns(bool narrow) => new[]
            {
                new Dimension(GridSizeMode.Absolute, 4),
                new Dimension(GridSizeMode.Absolute, 4),
                new Dimension(GridSizeMode.Absolute, 28),
                new Dimension(GridSizeMode.Absolute, cover_width),
                new Dimension(GridSizeMode.Absolute, 12),
                new Dimension(GridSizeMode.Absolute, 52),
                new Dimension(GridSizeMode.Absolute, 10),
                new Dimension(),
                new Dimension(GridSizeMode.Absolute, narrow ? 0 : 80),
                new Dimension(GridSizeMode.Absolute, 84),
                new Dimension(GridSizeMode.Absolute, narrow ? 0 : 84),
                new Dimension(GridSizeMode.Absolute, 118),
                new Dimension(GridSizeMode.Absolute, 22),
            };

            private const float cover_width = 84;

            private Color4 statusColour() => Entry.Outcome switch
            {
                CollectionMapOutcome.NotCleared => colours.Red1,
                CollectionMapOutcome.Skipped => colours.Yellow,
                _ => colourProvider.Background2,
            };

            private Drawable createGradeCell(CollectionPlayResults.Play? play)
            {
                if (play != null)
                {
                    return new Container
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(54, 27),
                        Child = new DrawableRank(play.Rank),
                    };
                }

                LocalisableString status = Entry.Outcome switch
                {
                    CollectionMapOutcome.NotCleared => ScosuCollectionResultsStrings.Failed,
                    CollectionMapOutcome.Skipped => ScosuCollectionResultsStrings.Skipped,
                    _ => @"—",
                };

                return new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Text = status,
                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                    Colour = statusColour(),
                };
            }

            private Drawable createTitleCell(APIBeatmapCollectionBeatmap map, CollectionPlayResults.Play? play)
            {
                LocalisableString? note = Entry.Outcome switch
                {
                    CollectionMapOutcome.NotCleared => (LocalisableString?)ScosuCollectionResultsStrings.FailedHint,
                    CollectionMapOutcome.Skipped => ScosuCollectionResultsStrings.SkippedHint,
                    _ => null,
                };

                return new FillFlowContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 2),
                    Padding = new MarginPadding { Right = 8 },
                    Children = new Drawable[]
                    {
                        new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Text = map.Title,
                            Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                        },
                        new TruncatingSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Text = $@"{map.Artist}  ·  [{map.Difficulty}]",
                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                            Colour = colourProvider.Content2,
                        },
                        note != null
                            ? new OsuSpriteText
                            {
                                Text = note.Value,
                                Font = OsuFont.GetFont(size: 11),
                                Colour = statusColour(),
                            }
                            : new StarRatingDisplay(new StarDifficulty(play?.Score.BeatmapInfo?.StarRating is > 0 and var stars ? stars : map.Stars, 0), StarRatingDisplaySize.Small)
                            {
                                Scale = new Vector2(0.85f),
                            },
                    },
                };
            }

            private Drawable createModsCell(CollectionPlayResults.Play? play)
            {
                if (play == null || play.Score.Mods.Length == 0)
                {
                    return new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = play == null ? string.Empty : ScosuCollectionResultsStrings.NoMods,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Content2,
                    };
                }

                return new ModFlowDisplay
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    IconScale = 0.4f,
                    Spacing = new Vector2(-4, 0),
                    Current = new Bindable<IReadOnlyList<Mod>>(play.Score.Mods),
                };
            }

            private Drawable createValueCell(string value, LocalisableString? note, Color4 noteColour) => new FillFlowContainer
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        Text = value,
                        Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold),
                    },
                    new OsuSpriteText
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        Text = note ?? string.Empty,
                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                        Colour = noteColour,
                    },
                },
            };

            private Drawable createScoreCell(CollectionPlayResults.Play? play)
            {
                if (play == null)
                    return createValueCell(@"—", null, colourProvider.Content2);

                LocalisableString note;
                Color4 colour;

                if (play.Delta is not long delta)
                {
                    note = ScosuCollectionResultsStrings.FirstClear;
                    colour = colours.Blue1;
                }
                else if (delta > 0)
                {
                    note = ScosuCollectionResultsStrings.NewBest(delta);
                    colour = OnlineCollectionFilterEngine.MINT_GAIN_COLOUR;
                }
                else
                {
                    note = ScosuCollectionResultsStrings.VsBest(delta == 0 ? @"±0" : $@"−{-delta:N0}");
                    colour = colourProvider.Content2;
                }

                return new FillFlowContainer
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 2),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Text = $@"{play.TotalScore:N0}",
                            Font = OsuFont.GetFont(size: 19, weight: FontWeight.Bold),
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.TopRight,
                            Origin = Anchor.TopRight,
                            Text = note,
                            Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                            Colour = colour,
                        },
                    },
                };
            }

            /// <summary>
            /// Column labels over the rows, aligned with them.
            /// </summary>
            public partial class ColumnHeader : CompositeDrawable
            {
                private GridContainer grid = null!;
                private Drawable[] labels = null!;
                private bool? compact;

                [BackgroundDependencyLoader]
                private void load(OverlayColourProvider colourProvider)
                {
                    RelativeSizeAxes = Axes.Both;

                    labels = new Drawable[13];

                    for (int i = 0; i < labels.Length; i++)
                        labels[i] = Empty();

                    labels[COLUMN_MODS] = label(ScosuCollectionResultsStrings.Mods, Anchor.CentreLeft);
                    labels[9] = label(ScosuCollectionResultsStrings.HeaderAccuracy, Anchor.CentreRight);
                    labels[COLUMN_COMBO] = label(ScosuCollectionResultsStrings.HeaderCombo, Anchor.CentreRight);
                    labels[11] = label(ScosuCollectionResultsStrings.HeaderScore, Anchor.CentreRight);

                    InternalChild = grid = new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ColumnDimensions = columns(false),
                        Content = new[] { labels },
                    };

                    OsuSpriteText label(LocalisableString text, Anchor anchor) => new OsuSpriteText
                    {
                        Anchor = anchor,
                        Origin = anchor,
                        Text = text,
                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                        Spacing = new Vector2(1.2f, 0),
                        Colour = colourProvider.Content2,
                    };
                }

                protected override void Update()
                {
                    base.Update();

                    bool narrow = DrawWidth < COMPACT_WIDTH;

                    if (narrow == compact)
                        return;

                    compact = narrow;
                    grid.ColumnDimensions = columns(narrow);
                    labels[COLUMN_MODS].Alpha = labels[COLUMN_COMBO].Alpha = narrow ? 0 : 1;
                }
            }
        }
    }
}
