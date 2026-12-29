// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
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
using osu.Game.Rulesets.Mods;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    public enum OnlineCollectionDetailTab
    {
        Maps,
        SmartPicks,
        Stats,
        Leaderboard,
        Updates,
    }

    /// <summary>
    /// Compact pill toggle button used across collection drill-down panels.
    /// </summary>
    public partial class CollectionPillButton : OsuClickableContainer
    {
        private const float max_label_width = 200;

        private readonly LocalisableString label;
        private readonly Color4? customActiveColour;
        private readonly Color4? activeTextColour;
        private readonly Color4? idleTextColour;
        private Container body = null!;
        private Box bg = null!;
        private OsuSpriteText text = null!;
        private bool active;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        /// <param name="label">The pill's text.</param>
        /// <param name="customActiveColour">Fill while selected.</param>
        /// <param name="activeTextColour">Text while selected, for fills too light for white.</param>
        /// <param name="idleTextColour">Text while not selected, to hint at a category.</param>
        public CollectionPillButton(LocalisableString label, Color4? customActiveColour = null, Color4? activeTextColour = null, Color4? idleTextColour = null)
        {
            this.label = label;
            this.customActiveColour = customActiveColour;
            this.activeTextColour = activeTextColour;
            this.idleTextColour = idleTextColour;

            AutoSizeAxes = Axes.X;
            Height = 22;
            Masking = true;
            CornerRadius = 11;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Child = body = new Container
            {
                AutoSizeAxes = Axes.X,
                RelativeSizeAxes = Axes.Y,
                Children = new Drawable[]
                {
                    bg = new Box { RelativeSizeAxes = Axes.Both },
                    text = new TruncatingSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Margin = new MarginPadding { Horizontal = 9 },
                        MaxWidth = max_label_width,
                        Text = label,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                    },
                },
            };

            SetActive(active);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // Dim the content rather than the pill, whose own alpha callers use to hide it.
            Enabled.BindValueChanged(e =>
            {
                body.FadeTo(e.NewValue ? 1 : 0.5f, 100);
                updateColours(100);
            }, true);
        }

        public void SetText(LocalisableString newLabel)
        {
            if (text != null)
                text.Text = newLabel;
        }

        public bool Active => active;

        public void SetActive(bool isActive)
        {
            active = isActive;
            if (bg == null)
                return;

            updateColours(IsLoaded ? 150 : 0);
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateColours(100);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateColours(100);
            base.OnHoverLost(e);
        }

        private void updateColours(double duration)
        {
            Color4 activeColour = customActiveColour ?? colourProvider.Colour3;
            bool hovered = IsHovered && Enabled.Value;
            Color4 target = active
                ? (hovered ? activeColour.Lighten(0.15f) : activeColour)
                : (hovered ? colourProvider.Background2 : colourProvider.Background3);

            bg.FadeColour(target, duration, Easing.OutQuint);
            Color4 textColour = active
                ? activeTextColour ?? Color4.White
                : idleTextColour ?? (hovered ? Color4.White : colourProvider.Content2);

            text.FadeColour(textColour, duration, Easing.OutQuint);
        }
    }

    /// <summary>
    /// Collapsible advanced filter and saved presets drawer for searching inside a collection (Feature B).
    /// </summary>
    public partial class OnlineCollectionFilterDrawer : CompositeDrawable
    {
        private readonly OnlineCollectionFilterState state;
        private readonly Action onFilterChanged;
        private readonly Func<bool> isLoggedIn;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private OsuTextBox queryBox = null!;
        private StarRatingRangeControl starRange = null!;
        private ScheduledDelegate? pendingStarFilter;
        private OsuTextBox minBpmBox = null!;
        private OsuTextBox maxBpmBox = null!;
        private OsuTextBox minLenBox = null!;
        private OsuTextBox maxLenBox = null!;
        private OsuTextBox presetNameBox = null!;
        private FillFlowContainer presetRow = null!;
        private RoundedButton savePresetButton = null!;
        private OsuSpriteText presetStatusText = null!;

        private readonly List<(string? value, CollectionPillButton btn)> rulesetPills = new List<(string?, CollectionPillButton)>();
        private readonly List<(string? value, CollectionPillButton btn)> statusPills = new List<(string?, CollectionPillButton)>();
        private readonly List<(CollectionInstalledFilter value, CollectionPillButton btn)> installedPills = new List<(CollectionInstalledFilter, CollectionPillButton)>();
        private readonly List<(string? value, CollectionPillButton btn)> statePills = new List<(string?, CollectionPillButton)>();
        private readonly List<APIBeatmapCollectionFilterPreset> presets = new List<APIBeatmapCollectionFilterPreset>();

        private readonly List<Drawable> presetCells = new List<Drawable>();
        private readonly HashSet<long> deletingPresetIds = new HashSet<long>();

        private bool suppressEvents;
        private bool presetsLoaded;
        private bool savingPreset;
        private bool disposed;

        private readonly bool supportsPlayState;

        public OnlineCollectionFilterDrawer(OnlineCollectionFilterState state, Action onFilterChanged, Func<bool> isLoggedIn, bool supportsPlayState = true)
        {
            this.state = state;
            this.onFilterChanged = onFilterChanged;
            this.isLoggedIn = isLoggedIn;
            this.supportsPlayState = supportsPlayState;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 8;

            var rulesetFlow = makeRow();
            foreach (var (val, lbl) in new (string?, LocalisableString)[]
            {
                (null, ScosuCollectionDetailStrings.All),
                (@"osu", @"osu!"),
                (@"taiko", @"taiko"),
                (@"fruits", @"catch"),
                (@"mania", @"mania"),
            })
            {
                var btn = new CollectionPillButton(lbl)
                {
                    Action = () =>
                    {
                        state.Ruleset = val;
                        syncVisuals();
                        onFilterChanged();
                    },
                };
                rulesetPills.Add((val, btn));
                rulesetFlow.Add(btn);
            }

            var statusFlow = makeRow();
            foreach (var (val, lbl) in new (string?, LocalisableString)[]
            {
                (null, ScosuCollectionDetailStrings.AnyStatus),
                (@"ranked", ScosuCollectionDetailStrings.Ranked),
                (@"loved", ScosuCollectionDetailStrings.Loved),
                (@"qualified", ScosuCollectionDetailStrings.Qualified),
                (@"pending", ScosuCollectionDetailStrings.Pending),
            })
            {
                var btn = new CollectionPillButton(lbl)
                {
                    Action = () =>
                    {
                        state.Status = val;
                        syncVisuals();
                        onFilterChanged();
                    },
                };
                statusPills.Add((val, btn));
                statusFlow.Add(btn);
            }

            var installedFlow = makeRow();
            foreach (var (val, lbl) in new[]
            {
                (CollectionInstalledFilter.All, ScosuCollectionDetailStrings.AllMaps),
                (CollectionInstalledFilter.InstalledOnly, ScosuCollectionDetailStrings.InstalledFilter),
                (CollectionInstalledFilter.MissingOnly, ScosuCollectionDetailStrings.Missing),
            })
            {
                var btn = new CollectionPillButton(lbl)
                {
                    Action = () =>
                    {
                        state.InstalledFilter = val;
                        syncVisuals();
                        onFilterChanged();
                    },
                };
                installedPills.Add((val, btn));
                installedFlow.Add(btn);
            }

            var stateFlow = makeRow();
            foreach (var (val, lbl) in new (string?, LocalisableString)[]
            {
                (null, ScosuCollectionDetailStrings.AnyPlay),
                (@"unplayed", ScosuCollectionDetailStrings.Unplayed),
                (@"played", ScosuCollectionDetailStrings.Played),
                (@"passed", ScosuCollectionDetailStrings.Passed),
                (@"not_passed", ScosuCollectionDetailStrings.Unpassed),
                (@"fc", @"FC"),
                (@"not_fc", ScosuCollectionDetailStrings.NotFc),
            })
            {
                var btn = new CollectionPillButton(lbl)
                {
                    Action = () =>
                    {
                        state.State = val;
                        syncVisuals();
                        onFilterChanged();
                    },
                };
                statePills.Add((val, btn));
                stateFlow.Add(btn);
            }

            InternalChildren = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background4,
                },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = 10, Vertical = 8 },
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 26,
                            ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                            Content = new[]
                            {
                                new Drawable[]
                                {
                                    queryBox = makeInput(ScosuCollectionDetailStrings.SearchPlaceholder, 0),
                                    new RoundedButton
                                    {
                                        Width = 68,
                                        Height = 26,
                                        Margin = new MarginPadding { Left = 6 },
                                        BackgroundColour = colourProvider.Background3,
                                        Text = ScosuCollectionDetailStrings.Clear,
                                        Action = ClearAll,
                                    },
                                },
                            },
                        },
                        starRange = new StarRatingRangeControl(),
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Full,
                            Spacing = new Vector2(8, 4),
                            Children = new Drawable[]
                            {
                                makeRangeGroup(@"BPM", out minBpmBox, out maxBpmBox, ScosuCollectionDetailStrings.Min, ScosuCollectionDetailStrings.Max),
                                makeRangeGroup(ScosuCollectionDetailStrings.Seconds, out minLenBox, out maxLenBox, ScosuCollectionDetailStrings.Min, ScosuCollectionDetailStrings.Max),
                            },
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Full,
                            Spacing = new Vector2(8, 4),
                            Children = new Drawable[]
                            {
                                rulesetFlow,
                                statusFlow,
                            },
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Full,
                            Spacing = new Vector2(8, 4),
                            Children = new Drawable[]
                            {
                                installedFlow,
                                supportsPlayState ? stateFlow : Empty(),
                            },
                        },
                        presetRow = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            // Wraps, so any number of saved presets stays inside the panel.
                            Direction = FillDirection.Full,
                            Spacing = new Vector2(6, 4),
                            Children = new[]
                            {
                                flowCell(new OsuSpriteText
                                {
                                    Text = ScosuCollectionDetailStrings.Presets,
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content2,
                                }),
                                flowCell(presetNameBox = makeInput(ScosuCollectionDetailStrings.NewPresetName, 120)),
                                flowCell(savePresetButton = new RoundedButton
                                {
                                    Width = 54,
                                    Height = 24,
                                    BackgroundColour = colourProvider.Colour3,
                                    Text = ScosuCollectionDetailStrings.Save,
                                    Action = savePreset,
                                }),
                                flowCell(presetStatusText = new OsuSpriteText
                                {
                                    Font = OsuFont.GetFont(size: 11),
                                    Colour = colourProvider.Content2,
                                }),
                            },
                        },
                    },
                },
            };

            // Saved presets sit between the label and the name box.
            for (int i = 0; i < presetRow.Count; i++)
                presetRow.SetLayoutPosition(presetRow[i], i == 0 ? 0 : i + 1);

            presetNameBox.OnCommit += (_, _) => savePreset();

            queryBox.Current.BindValueChanged(e =>
            {
                if (suppressEvents) return;
                state.Query = e.NewValue;
                onFilterChanged();
            });

            starRange.Min.BindValueChanged(e =>
            {
                if (suppressEvents) return;
                state.MinStars = e.NewValue;
                queueStarFilter();
            });
            starRange.Max.BindValueChanged(e =>
            {
                if (suppressEvents) return;
                state.MaxStars = e.NewValue;
                queueStarFilter();
            });
            bindDoubleBox(minBpmBox, v => state.MinBpm = v);
            bindDoubleBox(maxBpmBox, v => state.MaxBpm = v);
            bindIntBox(minLenBox, v => state.MinLength = v);
            bindIntBox(maxLenBox, v => state.MaxLength = v);

            syncVisuals();
        }

        public void EnsurePresetsLoaded()
        {
            if (presetsLoaded || !isLoggedIn())
                return;

            presetsLoaded = true;
            var req = new GetCollectionFilterPresetsRequest();
            req.Success += res => Schedule(() =>
            {
                if (disposed) return;
                presets.Clear();
                presets.AddRange(res.Presets);
                rebuildPresetPills();
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed) return;
                presetsLoaded = false;
                presetStatusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuCollectionDetailStrings.LoadPresetsFailed);
            });
            api.Queue(req);
        }

        public void ClearAll()
        {
            state.Clear();
            syncVisuals();
            onFilterChanged();
        }

        public void SyncFromState() => syncVisuals();

        /// <summary>
        /// One item of a wrapping row: fixed height, with its content centred in it.
        /// </summary>
        private static Drawable flowCell(Drawable content)
        {
            content.Anchor = Anchor.CentreLeft;
            content.Origin = Anchor.CentreLeft;

            return new Container
            {
                AutoSizeAxes = Axes.X,
                Height = 24,
                Child = content,
            };
        }

        private void savePreset()
        {
            if (savingPreset)
                return;

            if (!isLoggedIn())
            {
                presetStatusText.Text = ScosuCollectionDetailStrings.SignInToSavePresets;
                return;
            }

            string name = presetNameBox.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                presetStatusText.Text = ScosuCollectionDetailStrings.EnterAPresetName;
                return;
            }

            savingPreset = true;
            savePresetButton.Enabled.Value = false;
            presetStatusText.Text = ScosuCollectionDetailStrings.Saving;
            var req = new CreateCollectionFilterPresetRequest(name, state.ToApiValues());
            req.Success += created => Schedule(() =>
            {
                if (disposed) return;
                savingPreset = false;
                savePresetButton.Enabled.Value = true;
                presets.RemoveAll(p => p.Id == created.Id);
                presets.Add(created);
                presetNameBox.Text = string.Empty;
                presetStatusText.Text = ScosuCollectionDetailStrings.Saved;
                rebuildPresetPills();
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed) return;
                savingPreset = false;
                savePresetButton.Enabled.Value = true;
                presetStatusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuCollectionDetailStrings.SavePresetFailed);
            });
            api.Queue(req);
        }

        private void deletePreset(long presetId)
        {
            if (!deletingPresetIds.Add(presetId))
                return;

            var req = new DeleteCollectionFilterPresetRequest(presetId);
            req.Success += () => Schedule(() =>
            {
                if (disposed) return;
                deletingPresetIds.Remove(presetId);
                presets.RemoveAll(p => p.Id == presetId);
                presetStatusText.Text = string.Empty;
                rebuildPresetPills();
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed) return;
                deletingPresetIds.Remove(presetId);
                presetStatusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuCollectionDetailStrings.DeletePresetFailed);
            });
            api.Queue(req);
        }

        private void rebuildPresetPills()
        {
            foreach (var cell in presetCells)
                presetRow.Remove(cell, true);
            presetCells.Clear();

            foreach (var preset in presets)
            {
                var captured = preset;
                var cell = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(2, 0),
                    Children = new Drawable[]
                    {
                        new CollectionPillButton(captured.Name)
                        {
                            Action = () =>
                            {
                                state.ApplyFromApi(captured.Filters);
                                if (!supportsPlayState)
                                    state.State = null;
                                syncVisuals();
                                onFilterChanged();
                            },
                        },
                        new IconButton
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(18),
                            Icon = FontAwesome.Solid.Times,
                            IconScale = new Vector2(0.6f),
                            TooltipText = ScosuCollectionDetailStrings.DeletePreset,
                            Action = () => deletePreset(captured.Id),
                        },
                    },
                };

                presetCells.Add(cell);
                presetRow.Insert(1, cell);
            }
        }

        private void syncVisuals()
        {
            suppressEvents = true;
            queryBox.Text = state.Query;
            pendingStarFilter?.Cancel();
            starRange.SetRange(state.MinStars, state.MaxStars);
            minBpmBox.Text = state.MinBpm?.ToString(@"0.##", CultureInfo.InvariantCulture) ?? string.Empty;
            maxBpmBox.Text = state.MaxBpm?.ToString(@"0.##", CultureInfo.InvariantCulture) ?? string.Empty;
            minLenBox.Text = state.MinLength?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            maxLenBox.Text = state.MaxLength?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            suppressEvents = false;

            foreach (var (v, b) in rulesetPills)
                b.SetActive(string.Equals(v, state.Ruleset, StringComparison.OrdinalIgnoreCase));
            foreach (var (v, b) in statusPills)
                b.SetActive(string.Equals(v, state.Status, StringComparison.OrdinalIgnoreCase));
            foreach (var (v, b) in installedPills)
                b.SetActive(v == state.InstalledFilter);
            foreach (var (v, b) in statePills)
                b.SetActive(string.Equals(v, state.State, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Dragging the slider changes the value constantly; the list is refiltered once it rests.
        /// </summary>
        private void queueStarFilter()
        {
            pendingStarFilter?.Cancel();
            pendingStarFilter = Scheduler.AddDelayed(onFilterChanged, 150);
        }

        private FillFlowContainer makeRow() => new FillFlowContainer
        {
            AutoSizeAxes = Axes.Both,
            Direction = FillDirection.Horizontal,
            Spacing = new Vector2(4, 4),
        };

        private OsuTextBox makeInput(LocalisableString placeholder, float width) => new OsuTextBox
        {
            RelativeSizeAxes = width <= 0 ? Axes.X : Axes.None,
            Width = width <= 0 ? 1 : width,
            Height = 24,
            FontSize = 12,
            PlaceholderText = placeholder,
        };

        private Drawable makeRangeGroup(LocalisableString label, out OsuTextBox minBox, out OsuTextBox maxBox, LocalisableString minPh, LocalisableString maxPh)
        {
            minBox = makeInput(minPh, 48);
            maxBox = makeInput(maxPh, 48);

            return new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(3, 0),
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = label,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Content2,
                    },
                    minBox,
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = @"–",
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colourProvider.Content2,
                    },
                    maxBox,
                },
            };
        }

        private void bindDoubleBox(OsuTextBox box, Action<double?> setter)
        {
            box.Current.BindValueChanged(e =>
            {
                if (suppressEvents) return;
                setter(double.TryParse(e.NewValue.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= 0 ? v : null);
                onFilterChanged();
            });
        }

        private void bindIntBox(OsuTextBox box, Action<int?> setter)
        {
            box.Current.BindValueChanged(e =>
            {
                if (suppressEvents) return;
                setter(int.TryParse(e.NewValue.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= 0 ? v : null);
                onFilterChanged();
            });
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            base.Dispose(isDisposing);
        }
    }

    /// <summary>
    /// Drill-down Stats panel (Feature E): star min/max/median, compact difficulty and BPM histograms, unique sets, download estimate.
    /// Never fabricates download size when unknown.
    /// </summary>
    public partial class OnlineCollectionStatsPanel : CompositeDrawable
    {
        private readonly APIBeatmapCollectionDetail detail;
        private readonly bool localOnly;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        private FillFlowContainer contentFlow = null!;
        private bool fetched;
        private bool disposed;

        public APIBeatmapCollectionStats? LoadedStats { get; private set; }

        public OnlineCollectionStatsPanel(APIBeatmapCollectionDetail detail, bool localOnly = false)
        {
            this.detail = detail;
            this.localOnly = localOnly;
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new OsuScrollContainer
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Horizontal = 16, Vertical = 8 },
                Child = contentFlow = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(0, 10),
                },
            };

            // Instant local breakdown (no fake metrics) while server stats fetch.
            LoadedStats = OnlineCollectionStats.BuildLocalDistribution(detail);
            render(LoadedStats);
        }

        public void EnsureFetched()
        {
            if (localOnly || fetched)
                return;

            fetched = true;
            var req = new GetBeatmapCollectionStatsRequest(detail.Id);
            req.Success += stats => Schedule(() =>
            {
                if (disposed) return;
                LoadedStats = stats;
                render(stats);
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed) return;

                // The local estimate stays up; say why it isn't the server's. Reopening the tab asks again.
                fetched = false;
                render(LoadedStats!);
                contentFlow.Add(new OsuSpriteText
                {
                    Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuCollectionDetailStrings.ServerStatsFailed),
                    Font = OsuFont.GetFont(size: 12),
                    Colour = colourProvider.Content2,
                });
            });
            api.Queue(req);
        }

        private void render(APIBeatmapCollectionStats stats)
        {
            contentFlow.Clear();

            if (stats.BeatmapCount == 0)
            {
                contentFlow.Add(new OsuSpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Margin = new MarginPadding { Top = 36 },
                    Text = ScosuCollectionDetailStrings.NoMapsInThisCollectionYet,
                    Font = OsuFont.GetFont(size: 14),
                    Colour = colourProvider.Content2,
                });
                return;
            }

            // Summary strip
            var summaryFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(8, 6),
                Children = new Drawable[]
                {
                    makeStatCard(ScosuCollectionDetailStrings.Maps, stats.BeatmapCount.ToString(@"N0", CultureInfo.InvariantCulture)),
                    makeStatCard(ScosuCollectionDetailStrings.UniqueSets, stats.BeatmapSetCount.ToString(@"N0", CultureInfo.InvariantCulture)),
                    makeStatCard(ScosuCollectionDetailStrings.TotalLength, OnlineCollectionDetailStrings.FormatDuration(stats.TotalLengthSeconds)),
                    makeStatCard(ScosuCollectionDetailStrings.DownloadSize, OnlineCollectionFilterEngine.FormatDownloadEstimateText(stats.Download)),
                },
            };
            contentFlow.Add(summaryFlow);

            if (stats.Stars != null)
            {
                contentFlow.Add(makeDistributionSection(
                    ScosuCollectionDetailStrings.DifficultyDistribution(stats.Stars.Min, stats.Stars.Median, stats.Stars.Max),
                    stats.Stars.Buckets,
                    b => b.To.HasValue ? $@"{b.From:0}★" : $@"{b.From:0}+★",
                    OnlineCollectionFilterEngine.VIOLET_ACCENT_COLOUR));
            }

            if (stats.Bpm != null)
            {
                contentFlow.Add(makeDistributionSection(
                    ScosuCollectionDetailStrings.BpmDistribution(stats.Bpm.Min, stats.Bpm.Median, stats.Bpm.Max),
                    stats.Bpm.Buckets,
                    b => $@"{b.From:0}",
                    OnlineCollectionFilterEngine.MINT_GAIN_COLOUR));
            }

            if (stats.Rulesets.Count > 0 || stats.Statuses.Count > 0)
            {
                var breakdownFlow = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Full,
                    Spacing = new Vector2(6, 4),
                };

                foreach (var r in stats.Rulesets)
                    breakdownFlow.Add(makeTagChip($@"{r.Ruleset}: {r.Count}", colourProvider.Colour3));
                foreach (var s in stats.Statuses)
                    breakdownFlow.Add(makeTagChip($@"{s.Status}: {s.Count}", colourProvider.Background3));

                contentFlow.Add(breakdownFlow);
            }
        }

        private Drawable makeStatCard(LocalisableString title, LocalisableString value) => new Container
        {
            AutoSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 6,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = 10, Vertical = 6 },
                    Spacing = new Vector2(0, 2),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Text = title,
                            Font = OsuFont.GetFont(size: 11),
                            Colour = colourProvider.Content2,
                        },
                        new OsuSpriteText
                        {
                            Text = value,
                            Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                            Colour = Color4.White,
                        },
                    },
                },
            },
        };

        private Drawable makeDistributionSection(
            LocalisableString title,
            List<APIBeatmapCollectionStatBucket> buckets,
            Func<APIBeatmapCollectionStatBucket, string> labelFn,
            Color4 barColour)
        {
            int maxCount = Math.Max(1, buckets.Count > 0 ? buckets.Max(b => b.Count) : 1);
            var barsFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 68,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(4, 0),
            };

            foreach (var bucket in buckets.Take(12))
            {
                float ratio = Math.Clamp((float)bucket.Count / maxCount, 0.08f, 1f);
                barsFlow.Add(new Container
                {
                    Width = 42,
                    RelativeSizeAxes = Axes.Y,
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Anchor = Anchor.TopCentre,
                            Origin = Anchor.TopCentre,
                            Text = bucket.Count.ToString(CultureInfo.InvariantCulture),
                            Font = OsuFont.GetFont(size: 10),
                            Colour = colourProvider.Content2,
                        },
                        new Container
                        {
                            Anchor = Anchor.BottomCentre,
                            Origin = Anchor.BottomCentre,
                            Margin = new MarginPadding { Bottom = 16 },
                            Width = 22,
                            Height = 36 * ratio,
                            Masking = true,
                            CornerRadius = 3,
                            Child = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = barColour,
                            },
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.BottomCentre,
                            Origin = Anchor.BottomCentre,
                            Text = labelFn(bucket),
                            Font = OsuFont.GetFont(size: 10, weight: FontWeight.SemiBold),
                            Colour = colourProvider.Content1,
                        },
                    },
                });
            }

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = 8,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Padding = new MarginPadding { Horizontal = 10, Vertical = 8 },
                        Spacing = new Vector2(0, 6),
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Text = title,
                                Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Content1,
                            },
                            barsFlow,
                        },
                    },
                },
            };
        }

        private Drawable makeTagChip(string text, Color4 bg) => new Container
        {
            AutoSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 4,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = bg },
                new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 7, Vertical = 3 },
                    Text = text,
                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                    Colour = Color4.White,
                },
            },
        };

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            base.Dispose(isDisposing);
        }
    }
}
