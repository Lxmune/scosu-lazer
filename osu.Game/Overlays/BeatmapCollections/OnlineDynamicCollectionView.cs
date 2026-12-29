// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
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
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Drill-down view for creating, editing, live-evaluating, and freezing saved Dynamic Collections (Feature J).
    /// Stays strictly inside the 840x540 overlay panel.
    /// </summary>
    public partial class OnlineDynamicCollectionView : CompositeDrawable
    {
        internal const string AccentColour = "#a58cff";

        private readonly APIDynamicCollection? existing;
        private readonly APIDynamicCollectionEvaluation? initialEvaluation;

        public Action? Back { get; init; }
        public Action<APIDynamicCollection>? Saved { get; init; }
        public Action<long>? Deleted { get; init; }
        public Action<APIBeatmapCollectionDetail>? FrozenToStatic { get; init; }
        public Action<APIBeatmapCollectionBeatmap>? Navigate { get; init; }

        [Resolved]
        private LocalisationManager localisation { get; set; } = null!;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private IDialogOverlay? dialogOverlay { get; set; }

        private readonly APIDynamicCollectionRules rules;

        private OsuTextBox nameBox = null!;
        private StarRatingRangeControl starRange = null!;
        private OsuTextBox newDaysBox = null!;
        private OsuTextBox minLenBox = null!;
        private OsuTextBox maxLenBox = null!;
        private OsuTextBox minMissBox = null!;
        private OsuTextBox maxMissBox = null!;
        private OsuTextBox maxAccBox = null!;
        private OsuTextBox minValueBox = null!;
        private OsuSpriteText statusText = null!;
        private RoundedButton previewButton = null!;
        private IconButton deleteButton = null!;
        private FillFlowContainer previewFlow = null!;
        private RoundedButton saveButton = null!;
        private RoundedButton freezeButton = null!;
        private LoadingSpinner spinner = null!;

        private readonly List<(string ruleset, CollectionPillButton btn)> rulesetPills = new List<(string, CollectionPillButton)>();
        private readonly List<(string sort, CollectionPillButton btn)> sortPills = new List<(string, CollectionPillButton)>();
        private readonly List<(Action<APIDynamicCollectionRules> apply, CollectionPillButton btn)> templatePills = new List<(Action<APIDynamicCollectionRules>, CollectionPillButton)>();
        private readonly List<APIDynamicCollectionBeatmap> currentBeatmaps = new List<APIDynamicCollectionBeatmap>();

        private bool suppressSync;
        private bool busy;
        private bool disposed;
        private int previewGeneration;
        private ScheduledDelegate? pendingPreview;

        public OnlineDynamicCollectionView(APIDynamicCollection? existing = null, APIDynamicCollectionEvaluation? initialEvaluation = null)
        {
            this.existing = existing;
            this.initialEvaluation = initialEvaluation;
            rules = existing?.Rules.Clone() ?? new APIDynamicCollectionRules
            {
                Ruleset = @"osu",
                Sort = @"headroom",
                Limit = 100,
            };

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var templatesFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(5, 4),
                Children = new Drawable[]
                {
                    makeTemplatePill(ScosuDynamicCollectionsStrings.Chokes, ScosuDynamicCollectionsStrings.ChokesName, r =>
                    {
                        r.State = @"passed";
                        r.MinMisses = 1;
                        r.MaxMisses = 1;
                        r.Sort = @"headroom";
                    }),
                    makeTemplatePill(ScosuDynamicCollectionsStrings.StarRangeTemplate, ScosuDynamicCollectionsStrings.StarRangeName, r =>
                    {
                        r.MinStars = 5;
                        r.MaxStars = 6;
                        r.Sort = @"stars";
                    }),
                    makeTemplatePill(ScosuDynamicCollectionsStrings.Recent, ScosuDynamicCollectionsStrings.RecentName, r =>
                    {
                        r.NewDays = 14;
                        r.Sort = @"newest";
                    }),
                    makeTemplatePill(ScosuDynamicCollectionsStrings.Short, ScosuDynamicCollectionsStrings.ShortName, r =>
                    {
                        r.MaxLength = 120;
                        r.Sort = @"length";
                    }),
                    makeTemplatePill(ScosuDynamicCollectionsStrings.LowAccuracy, ScosuDynamicCollectionsStrings.LowAccuracyName, r =>
                    {
                        r.State = @"passed";
                        r.MaxAccuracy = 95;
                        r.Sort = @"accuracy";
                    }),
                    makeTemplatePill(ScosuDynamicCollectionsStrings.HighValue, ScosuDynamicCollectionsStrings.HighValueName, r =>
                    {
                        r.MinValue = 20_000_000;
                        r.Sort = @"headroom";
                    }),
                },
            };

            var rulesetFlow = new FillFlowContainer { AutoSizeAxes = Axes.Both, Direction = FillDirection.Horizontal, Spacing = new Vector2(4, 0) };
            foreach (string rs in new[] { @"osu", @"taiko", @"fruits", @"mania" })
            {
                string captured = rs;
                var btn = new CollectionPillButton(rs)
                {
                    Action = () => { rules.Ruleset = captured; updatePills(); queuePreview(); },
                };
                rulesetPills.Add((rs, btn));
                rulesetFlow.Add(btn);
            }

            var sortFlow = new FillFlowContainer { AutoSizeAxes = Axes.Both, Direction = FillDirection.Horizontal, Spacing = new Vector2(4, 0) };
            foreach (var (s, lbl) in new[]
            {
                (@"headroom", ScosuDynamicCollectionsStrings.Headroom),
                (@"newest", ScosuDynamicCollectionsStrings.Newest),
                (@"stars", ScosuDynamicCollectionsStrings.Stars),
                (@"accuracy", ScosuDynamicCollectionsStrings.Accuracy),
                (@"length", ScosuDynamicCollectionsStrings.Length),
            })
            {
                var btn = new CollectionPillButton(lbl)
                {
                    TooltipText = s == @"headroom" ? ScosuDynamicCollectionsStrings.HeadroomHint : default(LocalisableString),
                    Action = () => { rules.Sort = s; updatePills(); queuePreview(); },
                };
                sortPills.Add((s, btn));
                sortFlow.Add(btn);
            }

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background5 },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Children = new Drawable[]
                                {
                                    new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                                    new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FillDirection.Vertical,
                                        Padding = new MarginPadding { Horizontal = 16, Vertical = 8 },
                                        Spacing = new Vector2(0, 6),
                                        Children = new Drawable[]
                                        {
                                            new GridContainer
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                Height = 28,
                                                ColumnDimensions = new[]
                                                {
                                                    new Dimension(GridSizeMode.AutoSize),
                                                    new Dimension(),
                                                    new Dimension(GridSizeMode.AutoSize),
                                                },
                                                Content = new[]
                                                {
                                                    new Drawable[]
                                                    {
                                                        new RoundedButton
                                                        {
                                                            Width = 70,
                                                            Height = 26,
                                                            BackgroundColour = colourProvider.Background3,
                                                            Text = ScosuDynamicCollectionsStrings.Back,
                                                            Action = () => Back?.Invoke(),
                                                        },
                                                        nameBox = new OsuTextBox
                                                        {
                                                            RelativeSizeAxes = Axes.X,
                                                            Height = 26,
                                                            Margin = new MarginPadding { Horizontal = 8 },
                                                            FontSize = 13,
                                                            PlaceholderText = ScosuDynamicCollectionsStrings.NamePlaceholder,
                                                            Text = existing?.Name ?? string.Empty,
                                                        },
                                                        new FillFlowContainer
                                                        {
                                                            AutoSizeAxes = Axes.Both,
                                                            Direction = FillDirection.Horizontal,
                                                            Spacing = new Vector2(6, 0),
                                                            Children = new Drawable[]
                                                            {
                                                                previewButton = new RoundedButton
                                                                {
                                                                    Width = 76,
                                                                    Height = 26,
                                                                    BackgroundColour = colourProvider.Background3,
                                                                    Text = ScosuDynamicCollectionsStrings.Preview,
                                                                    Action = EvaluatePreview,
                                                                },
                                                                saveButton = new RoundedButton
                                                                {
                                                                    Width = 70,
                                                                    Height = 26,
                                                                    BackgroundColour = colourProvider.Colour3,
                                                                    Text = ScosuDynamicCollectionsStrings.Save,
                                                                    Action = Save,
                                                                },
                                                                freezeButton = new RoundedButton
                                                                {
                                                                    Width = 76,
                                                                    Height = 26,
                                                                    BackgroundColour = colourProvider.Background3,
                                                                    Text = ScosuDynamicCollectionsStrings.Freeze,
                                                                    Enabled = { Value = false },
                                                                    Action = FreezeToStaticCollection,
                                                                },
                                                                deleteButton = new IconButton
                                                                {
                                                                    Icon = FontAwesome.Solid.Trash,
                                                                    IconScale = new Vector2(0.8f),
                                                                    TooltipText = ScosuDynamicCollectionsStrings.DeleteDynamicCollection,
                                                                    Alpha = existing != null ? 1 : 0,
                                                                    Action = ConfirmDelete,
                                                                },
                                                            },
                                                        },
                                                    },
                                                },
                                            },
                                            templatesFlow,
                                            new FillFlowContainer
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                AutoSizeAxes = Axes.Y,
                                                Direction = FillDirection.Full,
                                                Spacing = new Vector2(8, 4),
                                                Children = new Drawable[]
                                                {
                                                    rulesetFlow,
                                                    sortFlow,
                                                },
                                            },
                                            starRange = new StarRatingRangeControl(),
                                            new FillFlowContainer
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                AutoSizeAxes = Axes.Y,
                                                Direction = FillDirection.Full,
                                                Spacing = new Vector2(6, 4),
                                                Children = new Drawable[]
                                                {
                                                    makeField(ScosuDynamicCollectionsStrings.NewDays, out newDaysBox, ScosuDynamicCollectionsStrings.Days, 46, new_tooltip),
                                                    makeField(ScosuDynamicCollectionsStrings.LengthSeconds, out minLenBox, ScosuDynamicCollectionsStrings.Min, 44, length_tooltip),
                                                    makeField(@"–", out maxLenBox, ScosuDynamicCollectionsStrings.Max, 44, length_tooltip),
                                                    makeField(ScosuDynamicCollectionsStrings.Miss, out minMissBox, ScosuDynamicCollectionsStrings.Min, 40, miss_tooltip),
                                                    makeField(@"–", out maxMissBox, ScosuDynamicCollectionsStrings.Max, 40, miss_tooltip),
                                                    makeField(ScosuDynamicCollectionsStrings.MaxAccuracyLabel, out maxAccBox, @"95", 44, accuracy_tooltip),
                                                    makeField(ScosuDynamicCollectionsStrings.MinValueLabel, out minValueBox, ScosuDynamicCollectionsStrings.Score, 68, value_tooltip),
                                                },
                                            },
                                        },
                                    },
                                },
                            },
                        },
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.Both,
                                Children = new Drawable[]
                                {
                                    new OsuScrollContainer
                                    {
                                        RelativeSizeAxes = Axes.Both,
                                        Padding = new MarginPadding { Horizontal = 16, Vertical = 8 },
                                        Child = new FillFlowContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Vertical,
                                            Spacing = new Vector2(0, 6),
                                            Children = new Drawable[]
                                            {
                                                statusText = new TruncatingSpriteText
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    Font = OsuFont.GetFont(size: 12),
                                                    Colour = colourProvider.Content2,
                                                    Text = ScosuDynamicCollectionsStrings.TemplateHint,
                                                },
                                                previewFlow = new FillFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Direction = FillDirection.Vertical,
                                                    Spacing = new Vector2(0, 4),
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
                        },
                    },
                },
            };

            syncFieldsFromRules();
            updatePills();

            starRange.Min.BindValueChanged(_ => onStarRangeChanged());
            starRange.Max.BindValueChanged(_ => onStarRangeChanged());

            foreach (var box in new[] { newDaysBox, minLenBox, maxLenBox, minMissBox, maxMissBox, maxAccBox, minValueBox })
            {
                box.Current.BindValueChanged(_ =>
                {
                    if (suppressSync) return;
                    readFieldsIntoRules();
                    updatePills();
                });
                box.OnCommit += (_, _) => EvaluatePreview();
            }

            nameBox.OnCommit += (_, _) => Save();

            if (initialEvaluation != null)
                renderEvaluation(initialEvaluation);
            else if (existing != null)
                evaluateSaved(existing.Id);
        }

        private CollectionPillButton makeTemplatePill(LocalisableString label, LocalisableString defaultName, Action<APIDynamicCollectionRules> apply)
        {
            var btn = new CollectionPillButton(label)
            {
                Action = () =>
                {
                    resetNumericRules(rules);
                    apply(rules);
                    if (string.IsNullOrWhiteSpace(nameBox.Text)) nameBox.Text = localisation.GetLocalisedString(defaultName);
                    syncFieldsFromRules();
                    updatePills();
                    queuePreview();
                },
            };

            templatePills.Add((apply, btn));
            return btn;
        }

        /// <summary>
        /// A template counts as selected while the current rules are exactly what that template produces
        /// (ruleset aside). Editing any field away from it clears the highlight.
        /// </summary>
        private bool templateMatches(Action<APIDynamicCollectionRules> apply)
        {
            var probe = rules.Clone();
            resetNumericRules(probe);
            apply(probe);

            return probe.State == rules.State
                   && probe.Sort == rules.Sort
                   && probe.MinStars == rules.MinStars
                   && probe.MaxStars == rules.MaxStars
                   && probe.NewDays == rules.NewDays
                   && probe.MinLength == rules.MinLength
                   && probe.MaxLength == rules.MaxLength
                   && probe.MinMisses == rules.MinMisses
                   && probe.MaxMisses == rules.MaxMisses
                   && probe.MaxAccuracy == rules.MaxAccuracy
                   && probe.MinValue == rules.MinValue;
        }

        private static void resetNumericRules(APIDynamicCollectionRules r)
        {
            r.MinStars = null;
            r.MaxStars = null;
            r.NewDays = null;
            r.MinLength = null;
            r.MaxLength = null;
            r.MinMisses = null;
            r.MaxMisses = null;
            r.MaxAccuracy = null;
            r.MinValue = null;
            r.State = null;
        }

        private static readonly LocalisableString new_tooltip = ScosuDynamicCollectionsStrings.NewTooltip;
        private static readonly LocalisableString length_tooltip = ScosuDynamicCollectionsStrings.LengthTooltip;
        private static readonly LocalisableString miss_tooltip = ScosuDynamicCollectionsStrings.MissTooltip;
        private static readonly LocalisableString accuracy_tooltip = ScosuDynamicCollectionsStrings.AccuracyTooltip;
        private static readonly LocalisableString value_tooltip = ScosuDynamicCollectionsStrings.ValueTooltip;

        /// <summary>
        /// A labelled rule field which explains what it filters on hover.
        /// </summary>
        private partial class RuleField : FillFlowContainer, IHasTooltip
        {
            public LocalisableString TooltipText { get; init; }
        }

        private Drawable makeField(LocalisableString label, out OsuTextBox box, LocalisableString placeholder, float width, LocalisableString tooltip)
        {
            box = new OsuTextBox
            {
                Width = width,
                Height = 22,
                FontSize = 11,
                PlaceholderText = placeholder,
            };

            return new RuleField
            {
                TooltipText = tooltip,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(2, 0),
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = label,
                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Content2,
                    },
                    box,
                },
            };
        }

        private void syncFieldsFromRules()
        {
            suppressSync = true;
            starRange.SetRange(rules.MinStars, rules.MaxStars);
            newDaysBox.Text = rules.NewDays?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            minLenBox.Text = rules.MinLength?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            maxLenBox.Text = rules.MaxLength?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            minMissBox.Text = rules.MinMisses?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            maxMissBox.Text = rules.MaxMisses?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            maxAccBox.Text = rules.MaxAccuracy?.ToString(@"0.##", CultureInfo.InvariantCulture) ?? string.Empty;
            minValueBox.Text = rules.MinValue?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            suppressSync = false;
        }

        private void readFieldsIntoRules()
        {
            if (suppressSync) return;
            rules.MinStars = starRange.Min.Value;
            rules.MaxStars = starRange.Max.Value;
            rules.NewDays = parseInt(newDaysBox.Text);
            rules.MinLength = parseInt(minLenBox.Text);
            rules.MaxLength = parseInt(maxLenBox.Text);
            rules.MinMisses = parseInt(minMissBox.Text);
            rules.MaxMisses = parseInt(maxMissBox.Text);
            rules.MaxAccuracy = parseDouble(maxAccBox.Text);
            rules.MinValue = parseLong(minValueBox.Text);
        }

        private void updatePills()
        {
            foreach (var (r, b) in rulesetPills) b.SetActive(r == rules.Ruleset);
            foreach (var (s, b) in sortPills) b.SetActive(s == rules.Sort);
            foreach (var (apply, b) in templatePills) b.SetActive(templateMatches(apply));
        }

        private void evaluateSaved(long id)
        {
            spinner.Show();
            statusText.Text = ScosuDynamicCollectionsStrings.Evaluating;

            var req = new GetDynamicCollectionRequest(id);
            req.Success += res => Schedule(() =>
            {
                // A preview started meanwhile replaces this.
                if (disposed || previewGeneration != 0) return;
                spinner.Hide();
                renderEvaluation(res);
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed || previewGeneration != 0) return;
                spinner.Hide();
                statusText.Text = DescribeEvaluationFailure(req, ex, ScosuDynamicCollectionsStrings.EvaluationFailed);
            });
            api.Queue(req);
        }

        private void onStarRangeChanged()
        {
            if (suppressSync) return;

            readFieldsIntoRules();
            updatePills();
            queuePreview();
        }

        /// <summary>
        /// Previews after clicks settle, so flicking through pills costs one evaluation
        /// (the server allows a few dozen a minute) instead of one per click.
        /// </summary>
        private void queuePreview()
        {
            pendingPreview?.Cancel();
            pendingPreview = Scheduler.AddDelayed(EvaluatePreview, 400);
        }

        public void EvaluatePreview()
        {
            pendingPreview?.Cancel();
            pendingPreview = null;
            readFieldsIntoRules();
            spinner.Show();
            previewFlow.Clear();
            statusText.Text = ScosuDynamicCollectionsStrings.Previewing;
            previewButton.Enabled.Value = false;

            // The old results no longer match the rules, so they can't be frozen.
            currentBeatmaps.Clear();
            freezeButton.Enabled.Value = false;

            int generation = ++previewGeneration;
            var req = new PreviewDynamicCollectionRequest(rules.Clone());
            req.Success += res => Schedule(() =>
            {
                if (disposed || generation != previewGeneration) return;
                spinner.Hide();
                previewButton.Enabled.Value = true;
                renderEvaluation(res);
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed || generation != previewGeneration) return;
                spinner.Hide();
                previewButton.Enabled.Value = true;
                statusText.Text = DescribeEvaluationFailure(req, ex, ScosuDynamicCollectionsStrings.PreviewFailed);
            });
            api.Queue(req);
        }

        internal static LocalisableString DescribeEvaluationFailure(APIRequest request, Exception error, LocalisableString fallback)
            => APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, error) == HttpStatusCode.ServiceUnavailable
                ? ScosuDynamicCollectionsStrings.TooBroad
                : OnlineBeatmapCollectionStrings.DescribeFailure(request, error, fallback);

        public void Save()
        {
            if (busy || !api.IsLoggedIn) return;
            readFieldsIntoRules();

            string name = APIBeatmapCollection.NormaliseName(nameBox.Text);
            if (!APIBeatmapCollection.IsValidName(name))
            {
                statusText.Text = ScosuDynamicCollectionsStrings.NameError;
                return;
            }

            busy = true;
            saveButton.Enabled.Value = false;
            statusText.Text = ScosuDynamicCollectionsStrings.Saving;

            if (existing != null)
            {
                var req = new UpdateDynamicCollectionRequest(existing.Id, name, rules);
                req.Success += updated => Schedule(() =>
                {
                    if (disposed) return;
                    busy = false;
                    saveButton.Enabled.Value = true;
                    statusText.Text = ScosuDynamicCollectionsStrings.Saved;
                    Saved?.Invoke(updated);
                });
                req.Failure += ex => Schedule(() =>
                {
                    if (disposed) return;
                    busy = false;
                    saveButton.Enabled.Value = true;
                    statusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuDynamicCollectionsStrings.SaveFailed);
                });
                api.Queue(req);
            }
            else
            {
                var req = new CreateDynamicCollectionRequest(name, rules);
                req.Success += created => Schedule(() =>
                {
                    if (disposed) return;
                    busy = false;
                    saveButton.Enabled.Value = true;
                    statusText.Text = ScosuDynamicCollectionsStrings.Created;
                    Saved?.Invoke(created);
                });
                req.Failure += ex => Schedule(() =>
                {
                    if (disposed) return;
                    busy = false;
                    saveButton.Enabled.Value = true;
                    statusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuDynamicCollectionsStrings.CreateFailed);
                });
                api.Queue(req);
            }
        }

        /// <summary>
        /// Deletes once the player confirms (as for other collections).
        /// </summary>
        public void ConfirmDelete()
        {
            if (existing == null || busy) return;

            if (dialogOverlay != null)
                dialogOverlay.Push(new OnlineCollectionDeleteDialog(existing.Name, Delete));
            else
                Delete();
        }

        public void Delete()
        {
            if (existing == null || busy) return;
            busy = true;
            deleteButton.Enabled.Value = false;
            var req = new DeleteDynamicCollectionRequest(existing.Id);
            req.Success += () => Schedule(() =>
            {
                if (disposed) return;
                busy = false;
                Deleted?.Invoke(existing.Id);
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed) return;
                busy = false;
                deleteButton.Enabled.Value = true;
                statusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuDynamicCollectionsStrings.DeleteFailed);
            });
            api.Queue(req);
        }

        public void FreezeToStaticCollection()
        {
            if (busy || currentBeatmaps.Count == 0 || !api.IsLoggedIn)
                return;

            busy = true;
            freezeButton.Enabled.Value = false;
            statusText.Text = ScosuDynamicCollectionsStrings.Freezing;

            var req = CreateFreezeRequest(nameBox.Text, currentBeatmaps);
            req.Success += created => Schedule(() =>
            {
                if (disposed) return;
                busy = false;
                freezeButton.Enabled.Value = true;
                FrozenToStatic?.Invoke(created);
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed) return;
                busy = false;
                freezeButton.Enabled.Value = true;
                statusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuDynamicCollectionsStrings.FreezeFailed);
            });
            api.Queue(req);
        }

        internal static CreateBeatmapCollectionRequest CreateFreezeRequest(string name, IEnumerable<APIDynamicCollectionBeatmap> maps)
            => new CreateBeatmapCollectionRequest(string.IsNullOrWhiteSpace(name) ? @"Dynamic Snapshot" : name,
                @"Frozen from dynamic collection", false, maps.Select(b => b.Id));

        internal static string FormatRulesSummary(APIDynamicCollectionRules rules)
        {
            string stars = (rules.MinStars, rules.MaxStars) switch
            {
                (double min, double max) => $@"{min:0.#}–{max:0.#}★",
                (double min, null) => $@"{min:0.#}★ and up",
                (null, double max) => $@"Up to {max:0.#}★",
                _ => @"Any stars",
            };
            string ruleset = rules.Ruleset == @"fruits" ? @"catch" : rules.Ruleset;
            return $@"{ruleset} · {stars} · Sort by {rules.Sort ?? @"headroom"}";
        }

        internal static IEnumerable<LocalisableString> FormatEvaluationMetrics(APIDynamicCollectionBeatmap map)
        {
            if (map.Misses.HasValue)
                yield return ScosuDynamicCollectionsStrings.Misses(map.Misses.Value);
            if (map.Accuracy.HasValue)
                yield return OnlineCollectionFilterEngine.FormatAccuracy(map.Accuracy.Value);
            if (map.Value is > 0)
                yield return ScosuDynamicCollectionsStrings.MapValue(OnlineCollectionFilterEngine.FormatCompactScore(map.Value.Value));
        }

        private void renderEvaluation(APIDynamicCollectionEvaluation eval)
        {
            currentBeatmaps.Clear();
            currentBeatmaps.AddRange(eval.Beatmaps);
            previewFlow.Clear();

            freezeButton.Enabled.Value = currentBeatmaps.Count > 0;
            statusText.Text = eval.Truncated ? ScosuDynamicCollectionsStrings.Truncated(eval.Total) : ScosuDynamicCollectionsStrings.Matches(eval.Total);

            if (eval.Beatmaps.Count == 0)
                previewFlow.Add(createEmptyHint());

            foreach (var map in eval.Beatmaps)
            {
                var captured = map;
                var metaParts = new LocalisableString[] { $@"{map.Stars:0.00}★" }.Concat(FormatEvaluationMetrics(map));

                previewFlow.Add(new PreviewRow
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 36,
                    Masking = true,
                    CornerRadius = 6,
                    Action = () => Navigate?.Invoke(captured),
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                        new GridContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            // Above the row's hover highlight.
                            Depth = -1,
                            Padding = new MarginPadding { Horizontal = 10 },
                            ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                            Content = new[]
                            {
                                new Drawable[]
                                {
                                    new TruncatingSpriteText
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        RelativeSizeAxes = Axes.X,
                                        Text = $@"{map.Artist} - {map.Title} [{map.Difficulty}]",
                                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                        Colour = Color4.White,
                                    },
                                    new OsuSpriteText
                                    {
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Margin = new MarginPadding { Left = 8 },
                                        Text = ScosuTextFormatting.Join(metaParts),
                                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                                        Colour = OnlineCollectionFilterEngine.MINT_GAIN_COLOUR,
                                    },
                                },
                            },
                        },
                    },
                });
            }
        }

        /// <summary>
        /// Says why nothing matched: rules about your plays only ever match maps you have a score on here.
        /// </summary>
        private Drawable createEmptyHint()
        {
            bool needsScore = rules.MinMisses != null || rules.MaxMisses != null || rules.MaxAccuracy != null || rules.State == @"passed";

            return new OsuTextFlowContainer(s =>
            {
                s.Font = OsuFont.GetFont(size: 13);
                s.Colour = colourProvider.Content2;
            })
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Margin = new MarginPadding { Top = 12 },
                Text = needsScore
                    ? ScosuDynamicCollectionsStrings.NoMapsWithScore
                    : ScosuDynamicCollectionsStrings.NoMaps,
            };
        }

        private partial class PreviewRow : OsuClickableContainer
        {
            private readonly Box hover = new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.White, Alpha = 0 };

            [BackgroundDependencyLoader]
            private void load() => Add(hover);

            protected override bool OnHover(HoverEvent e)
            {
                hover.FadeTo(0.08f, 100);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                hover.FadeOut(100);
                base.OnHoverLost(e);
            }
        }

        private static double? parseDouble(string s) => double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= 0 ? v : null;
        private static int? parseInt(string s) => int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= 0 ? v : null;
        private static long? parseLong(string s) => long.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) && v >= 0 ? v : null;

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            base.Dispose(isDisposing);
        }
    }
}
