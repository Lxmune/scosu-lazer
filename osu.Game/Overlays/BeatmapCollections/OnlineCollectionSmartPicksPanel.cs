// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Threading;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;
using Realms;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// The order Smart Picks are listed in.
    /// </summary>
    public enum SmartPickSort
    {
        [System.ComponentModel.Description("Efficiency")]
        GainPerMinute,

        [System.ComponentModel.Description("Total gain")]
        Gain,

        [System.ComponentModel.Description("Easiest first")]
        Stars,
    }

    /// <summary>
    /// One kind of pick the server suggests, with its look. <see cref="Key"/> is null for "All".
    /// </summary>
    public sealed record SmartPickKind(string? Key, string Label, IconUsage Icon, Color4 Colour)
    {
        public static readonly SmartPickKind ALL = new SmartPickKind(null, @"All", FontAwesome.Solid.LayerGroup, Color4.White);
        public static readonly SmartPickKind NEAR_FC = new SmartPickKind(@"near_fc", @"Near FC", FontAwesome.Solid.Bullseye, Color4Extensions.FromHex(@"ffcc22"));
        public static readonly SmartPickKind IMPROVE = new SmartPickKind(@"improve", @"Improve", FontAwesome.Solid.ChartLine, Color4Extensions.FromHex(@"66ccff"));
        public static readonly SmartPickKind UNPLAYED = new SmartPickKind(@"unplayed", @"New", FontAwesome.Solid.PlusCircle, Color4Extensions.FromHex(@"a58cff"));
        public static readonly SmartPickKind OTHER = new SmartPickKind(@"", @"Other", FontAwesome.Solid.Lightbulb, Color4Extensions.FromHex(@"b4b4c4"));

        public static SmartPickKind For(string? key) => key switch
        {
            @"near_fc" => NEAR_FC,
            @"improve" => IMPROVE,
            @"unplayed" => UNPLAYED,
            _ => OTHER,
        };
    }

    /// <summary>
    /// Where a player can gain the most score in a collection: a summary, filters by kind of pick, mods, and one row per map.
    /// </summary>
    public partial class OnlineCollectionSmartPicksPanel : CompositeDrawable
    {
        private readonly APIBeatmapCollectionDetail detail;
        private readonly Action<APIBeatmapCollectionBeatmap>? navigate;
        private readonly Action<APIBeatmapCollectionPotential>? onPotentialLoaded;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private RulesetStore? rulesets { get; set; }

        [Resolved]
        private RealmAccess? realm { get; set; }

        /// <summary>
        /// The mods the server can estimate. Which of them the selected ruleset has, their grouping and what they
        /// can be played with all come from the ruleset itself.
        /// </summary>
        private static readonly string[] estimable_mods = { @"EZ", @"HT", @"HD", @"HR", @"DT", @"FL" };

        private const double fetch_debounce_ms = 400;
        private const double rate_limit_retry_delay_ms = 5000;
        private const float sort_width = 160;
        private const float summary_height = 25;

        private string selectedRuleset;
        private SmartPickKind selectedKind = SmartPickKind.ALL;
        private readonly HashSet<string> selectedMods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Bindable<SmartPickSort> sort = new Bindable<SmartPickSort>();

        private readonly List<KindSegment> kindSegments = new List<KindSegment>();
        private readonly List<(string mod, CollectionPillButton btn)> modPills = new List<(string, CollectionPillButton)>();
        private readonly List<(string ruleset, CollectionPillButton btn)> rulesetPills = new List<(string, CollectionPillButton)>();
        private List<Mod> availableMods = new List<Mod>();
        private CollectionPillButton noModPill = null!;
        private FillFlowContainer modsRow = null!;
        private ScheduledDelegate? pendingFetch;
        private ScheduledDelegate? retryCooldown;

        private FillFlowContainer summaryFlow = null!;
        private SummaryStat potentialStat = null!;
        private SummaryStat accuracyStat = null!;
        private SummaryStat rangeStat = null!;
        private SummaryStat modsStat = null!;
        private OsuTextFlowContainer coldStartNote = null!;
        private OsuTextFlowContainer messageText = null!;
        private FillFlowContainer rowsFlow = null!;
        private OsuSpriteText footerText = null!;
        private RoundedButton actionButton = null!;
        private LoadingSpinner spinner = null!;

        private readonly List<APIBeatmapCollectionPotentialItem> items = new List<APIBeatmapCollectionPotentialItem>();
        private APIBeatmapCollectionPotential? latest;
        private int totalEvaluated;
        private int? nextOffset;
        private int generation;
        private bool hasFetched;
        private bool disposed;

        public string SelectedRuleset => selectedRuleset;

        /// <summary>
        /// The selected mods' acronyms, sorted as they are sent.
        /// </summary>
        public IEnumerable<string> SelectedMods => selectedMods.OrderBy(m => m, StringComparer.Ordinal);

        /// <summary>
        /// The order the rows are listed in. Changing it only reorders what is already loaded.
        /// </summary>
        public Bindable<SmartPickSort> Sort => sort;

        public OnlineCollectionSmartPicksPanel(
            APIBeatmapCollectionDetail detail,
            Action<APIBeatmapCollectionBeatmap>? navigate,
            Action<APIBeatmapCollectionPotential>? onPotentialLoaded = null)
        {
            this.detail = detail;
            this.navigate = navigate;
            this.onPotentialLoaded = onPotentialLoaded;

            // Default ruleset to collection's most common ruleset
            selectedRuleset = detail.Beatmaps
                                    .Where(b => !string.IsNullOrWhiteSpace(b.Ruleset))
                                    .GroupBy(b => b.Ruleset.Trim().ToLowerInvariant())
                                    .OrderByDescending(g => g.Count())
                                    .Select(g => g.Key)
                                    .FirstOrDefault() ?? @"osu";

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var kindFlow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Padding = new MarginPadding(2),
                Spacing = new Vector2(2, 0),
            };

            foreach (var kind in new[] { SmartPickKind.ALL, SmartPickKind.NEAR_FC, SmartPickKind.IMPROVE, SmartPickKind.UNPLAYED })
            {
                var segment = new KindSegment(kind) { Action = () => selectKind(kind) };
                kindSegments.Add(segment);
                kindFlow.Add(segment);
            }

            var filterRow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(16, 4),
                Child = new Container
                {
                    AutoSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 7,
                    Children = new Drawable[]
                    {
                        new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                        kindFlow,
                    },
                },
            };

            // Only a mixed collection needs to choose which ruleset to estimate.
            var presentRulesets = new[] { (@"osu", @"osu!"), (@"taiko", @"taiko"), (@"fruits", @"catch"), (@"mania", @"mania") }
                                  .Where(r => detail.Beatmaps.Any(b => string.Equals(b.Ruleset?.Trim(), r.Item1, StringComparison.OrdinalIgnoreCase)))
                                  .ToList();

            if (presentRulesets.Count > 1)
            {
                var rulesetRow = new FillFlowContainer { AutoSizeAxes = Axes.Both, Direction = FillDirection.Horizontal, Spacing = new Vector2(4, 0), Margin = new MarginPadding { Top = 3 } };

                foreach (var (shortName, lbl) in presentRulesets)
                {
                    string captured = shortName;
                    var btn = new CollectionPillButton(lbl) { Action = () => SetRuleset(captured) };
                    rulesetPills.Add((shortName, btn));
                    rulesetRow.Add(btn);
                }

                filterRow.Add(rulesetRow);
            }

            filterRow.Add(modsRow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(10, 0),
                Margin = new MarginPadding { Top = 3 },
            });

            rebuildModRow();

            InternalChildren = new Drawable[]
            {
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
                            new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Padding = new MarginPadding { Horizontal = 16, Top = 6, Bottom = 2 },
                                Spacing = new Vector2(0, 6),
                                Children = new Drawable[]
                                {
                                    // One line, level with the sort dropdown.
                                    new Container
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Height = summary_height,
                                        Child = summaryFlow = new FillFlowContainer
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            AutoSizeAxes = Axes.Both,
                                            Direction = FillDirection.Horizontal,
                                            Spacing = new Vector2(20, 0),
                                            Alpha = 0,
                                            Children = new Drawable[]
                                            {
                                                potentialStat = new SummaryStat(OnlineCollectionFilterEngine.MINT_GAIN_COLOUR, 17),
                                                accuracyStat = new SummaryStat(Color4.White),
                                                rangeStat = new SummaryStat(Color4.White),
                                                modsStat = new SummaryStat(Color4.White),
                                            },
                                        },
                                    },
                                    filterRow,
                                    coldStartNote = new OsuTextFlowContainer(t =>
                                    {
                                        t.Font = OsuFont.GetFont(size: 12);
                                        t.Colour = colours.Yellow;
                                    })
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Alpha = 0,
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
                                        Padding = new MarginPadding { Horizontal = 16, Vertical = 6 },
                                        Child = new FillFlowContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            AutoSizeAxes = Axes.Y,
                                            Direction = FillDirection.Vertical,
                                            Spacing = new Vector2(0, 6),
                                            Children = new Drawable[]
                                            {
                                                messageText = new OsuTextFlowContainer(t =>
                                                {
                                                    t.Font = OsuFont.GetFont(size: 13);
                                                    t.Colour = colourProvider.Content2;
                                                })
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    TextAnchor = Anchor.TopCentre,
                                                },
                                                rowsFlow = new FillFlowContainer
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Direction = FillDirection.Vertical,
                                                    Spacing = new Vector2(0, 4),
                                                },
                                                footerText = new OsuSpriteText
                                                {
                                                    Anchor = Anchor.TopCentre,
                                                    Origin = Anchor.TopCentre,
                                                    Font = OsuFont.GetFont(size: 11),
                                                    Colour = colourProvider.Content2,
                                                },
                                                actionButton = new RoundedButton
                                                {
                                                    Anchor = Anchor.TopCentre,
                                                    Origin = Anchor.TopCentre,
                                                    Width = 140,
                                                    Height = 28,
                                                    Alpha = 0,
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
                // Above the list, so that its open menu covers it.
                new SortDropdown
                {
                    Anchor = Anchor.TopRight,
                    Origin = Anchor.TopRight,
                    Margin = new MarginPadding { Top = 6, Right = 16 },
                    Width = sort_width,
                    Current = sort,
                },
            };

            sort.BindValueChanged(_ => renderItems());
            updatePillVisuals();
        }

        public void EnsureFetched()
        {
            if (!hasFetched)
                Fetch(reset: true);
        }

        /// <summary>
        /// Estimates for another ruleset, dropping selected mods it lacks or can no longer combine.
        /// </summary>
        public void SetRuleset(string ruleset)
        {
            if (selectedRuleset == ruleset)
                return;

            selectedRuleset = ruleset;
            rebuildModRow();
            updatePillVisuals();
            queueFetch();
        }

        private void selectKind(SmartPickKind kind)
        {
            selectedKind = kind;
            updatePillVisuals();
            renderItems();
        }

        private void toggleMod(string acronym)
        {
            if (!selectedMods.Remove(acronym))
            {
                var added = findMod(acronym);

                if (added == null)
                    return;

                selectedMods.RemoveWhere(other => findMod(other) is not Mod existing || !ModUtils.CheckCompatibleSet(new[] { added, existing }));
                selectedMods.Add(acronym);
            }

            updatePillVisuals();
            queueFetch();
        }

        private void clearMods()
        {
            if (selectedMods.Count == 0)
                return;

            selectedMods.Clear();
            updatePillVisuals();
            queueFetch();
        }

        private Mod? findMod(string acronym) => availableMods.FirstOrDefault(m => string.Equals(m.Acronym, acronym, StringComparison.OrdinalIgnoreCase));

        private void rebuildModRow()
        {
            var all = rulesets?.GetRuleset(selectedRuleset)?.CreateInstance().CreateAllMods().ToList() ?? new List<Mod>();

            availableMods = estimable_mods.Select(acronym => all.FirstOrDefault(m => m.Acronym == acronym))
                                          .OfType<Mod>()
                                          .ToList();

            var kept = new List<Mod>();

            foreach (string acronym in SelectedMods.ToList())
            {
                var mod = findMod(acronym);

                if (mod == null || !ModUtils.CheckCompatibleSet(kept.Append(mod)))
                    selectedMods.Remove(acronym);
                else
                    kept.Add(mod);
            }

            modsRow.Clear();
            modPills.Clear();

            modsRow.Add(noModPill = new CollectionPillButton(@"No mod") { Action = clearMods });

            addModGroup(ModType.DifficultyReduction);
            addModGroup(ModType.DifficultyIncrease);
        }

        private void addModGroup(ModType type)
        {
            var group = availableMods.Where(m => m.Type == type).ToList();

            if (group.Count == 0)
                return;

            Color4 accent = colours.ForModType(type);
            var flow = new FillFlowContainer
            {
                Name = $@"{type} mods",
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(4, 0),
            };

            foreach (var mod in group)
            {
                string acronym = mod.Acronym;
                // The category fills are light (lazer's mod select colours), so selected text is dark.
                var btn = new CollectionPillButton(acronym, accent, Color4.Black.Opacity(0.8f), accent)
                {
                    TooltipText = mod.Name,
                    Action = () => toggleMod(acronym),
                };

                modPills.Add((acronym, btn));
                flow.Add(btn);
            }

            modsRow.Add(flow);
        }

        /// <summary>
        /// Fetches once the clicks settle: flicking through pills costs one estimate, not one per click.
        /// </summary>
        private void queueFetch()
        {
            // Anything in flight is for the old choice.
            generation++;
            pendingFetch?.Cancel();

            clearResults();
            showMessage(@"Working out your picks...");
            spinner.Show();

            pendingFetch = Scheduler.AddDelayed(() => Fetch(reset: true), fetch_debounce_ms);
        }

        private void clearResults()
        {
            retryCooldown?.Cancel();
            items.Clear();
            latest = null;
            totalEvaluated = 0;
            nextOffset = null;
            rowsFlow.Clear();
            summaryFlow.Alpha = 0;
            coldStartNote.Alpha = 0;
            footerText.Text = string.Empty;
            actionButton.Alpha = 0;
            foreach (var segment in kindSegments)
                segment.Picks = null;
        }

        private void showMessage(LocalisableString message)
        {
            messageText.Text = message;
            messageText.Alpha = 1;
        }

        private void hideMessage()
        {
            messageText.Text = string.Empty;
            messageText.Alpha = 0;
        }

        private void showAction(LocalisableString label, Action action)
        {
            actionButton.Text = label;
            actionButton.Action = action;
            actionButton.Enabled.Value = true;
            actionButton.Alpha = 1;
        }

        public void Fetch(bool reset)
        {
            pendingFetch?.Cancel();
            pendingFetch = null;
            retryCooldown?.Cancel();

            if (!api.IsLoggedIn)
            {
                generation++;
                clearResults();
                showMessage(@"Sign in to see personalised Smart Picks for this collection.");
                spinner.Hide();
                return;
            }

            hasFetched = true;
            int gen = ++generation;
            int offset = reset ? 0 : (nextOffset ?? 0);

            if (reset)
            {
                clearResults();
                showMessage(@"Working out your picks...");
            }

            actionButton.Enabled.Value = false;
            spinner.Show();

            string? modsParam = selectedMods.Count > 0 ? string.Join(',', SelectedMods) : null;
            string serverSort = sort.Value == SmartPickSort.Gain ? @"gain" : @"gain_per_minute";
            var req = new GetBeatmapCollectionPotentialRequest(detail.Id, selectedRuleset, modsParam, serverSort, offset);
            req.Success += res => Schedule(() =>
            {
                if (disposed || gen != generation) return;

                spinner.Hide();

                foreach (var item in res.Items)
                {
                    if (items.All(existing => existing.BeatmapId != item.BeatmapId))
                        items.Add(item);
                }

                latest = res;
                totalEvaluated = reset ? res.Evaluated : totalEvaluated + res.Evaluated;
                nextOffset = res.NextOffset;

                onPotentialLoaded?.Invoke(res);
                renderItems();
                updateFooter();
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed || gen != generation) return;

                spinner.Hide();

                bool rateLimited = APIRequestBackoff.ExtractStatusCode(req.ResponseStatusCode, ex) == HttpStatusCode.TooManyRequests;
                var message = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, @"Couldn't load Smart Picks for this collection.");

                // A failed page keeps what is shown; a failed first load has nothing else to say.
                if (items.Count == 0)
                    showMessage(message);
                else
                    footerText.Text = message;

                // A failed page is asked for again; a failed first load starts over.
                showAction(OnlineBeatmapCollectionStrings.Retry, () => Fetch(reset));

                // Asking again at once would only be refused again.
                if (rateLimited)
                {
                    actionButton.Enabled.Value = false;
                    retryCooldown = Scheduler.AddDelayed(() => actionButton.Enabled.Value = true, rate_limit_retry_delay_ms);
                }
            });

            api.Queue(req);
        }

        private void updateFooter()
        {
            if (latest == null)
                return;

            var parts = new List<string>();

            if (nextOffset.HasValue)
                parts.Add($@"Checked {totalEvaluated} of {latest.TotalCandidates} maps");
            if (latest.Unavailable > 0)
                parts.Add($@"{OnlineBeatmapCollectionStrings.Plural(latest.Unavailable, @"map")} couldn't be estimated");

            footerText.Text = string.Join(@" · ", parts);

            if (nextOffset.HasValue)
                showAction(@"Evaluate more", () => Fetch(reset: false));
            else
                actionButton.Alpha = 0;
        }

        private IReadOnlyList<APIBeatmapCollectionPotentialItem> sortedItems() => sort.Value switch
        {
            SmartPickSort.Stars => items.OrderBy(i => isAboveRange(i) ? 1 : 0)
                                        .ThenBy(i => i.Stars)
                                        .ThenByDescending(i => i.Gain)
                                        .ThenBy(i => i.BeatmapId)
                                        .ToList(),
            SmartPickSort.Gain => OnlineCollectionFilterEngine.SortPotentialItems(items, @"gain"),
            _ => OnlineCollectionFilterEngine.SortPotentialItems(items, @"gain_per_minute"),
        };

        private static bool isAboveRange(APIBeatmapCollectionPotentialItem item)
            => string.Equals(item.Achievability, @"above_range", StringComparison.OrdinalIgnoreCase);

        private void renderItems()
        {
            rowsFlow.Clear();

            // Nothing answered yet: the message says what is going on.
            if (latest == null)
                return;

            var shown = sortedItems().Where(i => selectedKind.Key == null || string.Equals(i.Kind, selectedKind.Key, StringComparison.OrdinalIgnoreCase))
                                     .ToList();

            foreach (var segment in kindSegments)
                segment.Picks = segment.Kind.Key == null ? items.Count : items.Count(i => string.Equals(i.Kind, segment.Kind.Key, StringComparison.OrdinalIgnoreCase));

            updateSummary(shown);

            if (items.Count == 0)
            {
                showMessage(nextOffset.HasValue
                    ? $@"Nothing to gain in the first {totalEvaluated} maps checked. Evaluate more to keep looking."
                    : @"Nothing left to gain here with these mods. Try other mods, or come back after adding maps.");
                return;
            }

            if (shown.Count == 0)
                showMessage($@"No {selectedKind.Label} picks here. Choose All to see the rest.");
            else
                hideMessage();

            var byId = detail.Beatmaps.GroupBy(b => b.Id).ToDictionary(g => g.Key, g => g.First());
            var installed = findInstalled(shown);

            foreach (var item in shown)
            {
                byId.TryGetValue(item.BeatmapId, out var map);

                rowsFlow.Add(new SmartPickRow(item, map, installed.Contains(item.BeatmapId))
                {
                    Play = map != null ? () => navigate?.Invoke(map) : null,
                });
            }
        }

        private void updateSummary(IReadOnlyList<APIBeatmapCollectionPotentialItem> shown)
        {
            var res = latest!;

            summaryFlow.Alpha = 1;

            potentialStat.Set(OnlineCollectionFilterEngine.FormatScoreGain(shown.Sum(i => i.Gain)),
                $@"potential from {OnlineBeatmapCollectionStrings.Plural(shown.Count, @"pick")}");

            double accuracy = res.MedianAccuracy ?? res.AssumedAccuracy;
            accuracyStat.Set(accuracy > 0 ? formatPercent(accuracy) : string.Empty, res.ColdStart ? @"assumed accuracy" : @"usual accuracy");

            var range = res.StarRange;
            bool hasRange = !res.ColdStart && range is { Length: 2 } && range[1] > 0;
            rangeStat.Set(hasRange ? string.Format(CultureInfo.InvariantCulture, @"{0:0.0}–{1:0.0}★", range![0], range[1]) : string.Empty, @"usual stars");

            bool modded = res.Mods is { Count: > 0 };
            modsStat.Set(modded ? string.Join(@" ", res.Mods!) : @"No mod", modded ? @"mods" : string.Empty);

            coldStartNote.Alpha = res.ColdStart ? 1 : 0;

            if (res.ColdStart)
            {
                string known = res.Passes > 0
                    ? $@"Only {OnlineBeatmapCollectionStrings.Plural(res.Passes, @"recent pass", @"recent passes")} to go on"
                    : @"No recent passes yet";
                string assumed = accuracy > 0 ? $@"these assume {formatPercent(accuracy)} accuracy" : @"these are rough estimates";

                coldStartNote.Text = $@"{known}, so {assumed}. Set a few more scores for sharper picks.";
            }
        }

        private static string formatPercent(double value) => value.ToString(@"0.#", CultureInfo.InvariantCulture) + @"%";

        private HashSet<long> findInstalled(IEnumerable<APIBeatmapCollectionPotentialItem> shown)
        {
            var ids = shown.Select(i => i.BeatmapId).ToList();

            return realm?.Run(r => ids.Where(id => r.All<BeatmapInfo>()
                                                    .Filter($@"{nameof(BeatmapInfo.OnlineID)} == $0 AND {nameof(BeatmapInfo.Hidden)} == false AND {nameof(BeatmapInfo.BeatmapSet)}.{nameof(BeatmapSetInfo.DeletePending)} == false", id)
                                                    .Any())
                                      .ToHashSet())
                   ?? new HashSet<long>();
        }

        private void updatePillVisuals()
        {
            foreach (var segment in kindSegments) segment.SetActive(segment.Kind == selectedKind);
            foreach (var (m, b) in modPills) b.SetActive(selectedMods.Contains(m));
            foreach (var (r, b) in rulesetPills) b.SetActive(r == selectedRuleset);
            noModPill.SetActive(selectedMods.Count == 0);
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            base.Dispose(isDisposing);
        }

        /// <summary>
        /// Why a map is worth playing, in plain words.
        /// </summary>
        public static string DescribeReason(APIBeatmapCollectionPotentialItem item)
        {
            string? accuracy = item.TargetAccuracy > 0 ? formatPercent(item.TargetAccuracy) : null;

            switch (item.Kind)
            {
                case @"near_fc":
                    string distance = item.Breaks is > 0
                        ? $@"{OnlineBeatmapCollectionStrings.Plural(item.Breaks.Value, @"miss", @"misses")} away from an FC"
                        : @"Close to an FC";

                    return accuracy == null ? distance : $@"{distance} at {accuracy}";

                case @"unplayed":
                    return accuracy == null ? @"Not played yet" : $@"Not played yet: aim for a {accuracy} FC";

                case @"improve":
                    if (accuracy == null)
                        return @"A full combo would beat your score";

                    string whose = item.AccuracySource switch
                    {
                        @"own_best" => $@"your best {accuracy}",
                        @"assumed" => $@"an assumed {accuracy}",
                        _ => $@"your usual {accuracy}",
                    };

                    return $@"An FC at {whose} beats your score";

                default:
                    return accuracy == null ? @"Worth another play" : $@"Worth a {accuracy} FC";
            }
        }

        private partial class SortDropdown : SlimEnumDropdown<SmartPickSort>
        {
        }

        /// <summary>
        /// A value of the summary followed by what it is; hidden without one.
        /// </summary>
        private partial class SummaryStat : FillFlowContainer
        {
            private readonly OsuSpriteText value;
            private readonly OsuSpriteText caption;

            public SummaryStat(Color4 valueColour, float size = 14)
            {
                AutoSizeAxes = Axes.Both;
                Direction = FillDirection.Horizontal;
                Spacing = new Vector2(5, 0);
                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;

                Children = new Drawable[]
                {
                    value = new OsuSpriteText
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        Font = OsuFont.GetFont(size: size, weight: FontWeight.Bold),
                        Colour = valueColour,
                    },
                    caption = new OsuSpriteText
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        Margin = new MarginPadding { Bottom = 1 },
                        Font = OsuFont.GetFont(size: 11),
                        Alpha = 0.6f,
                    },
                };
            }

            public void Set(string newValue, string newCaption)
            {
                value.Text = newValue;
                caption.Text = newCaption;
                Alpha = newValue.Length > 0 ? 1 : 0;
            }
        }

        /// <summary>
        /// One choice of the segmented kind filter, with how many picks it holds.
        /// </summary>
        public partial class KindSegment : OsuClickableContainer
        {
            public readonly SmartPickKind Kind;

            private Box background = null!;
            private SpriteIcon icon = null!;
            private OsuSpriteText label = null!;
            private OsuSpriteText countText = null!;
            private int? count;

            [Resolved]
            private OverlayColourProvider colourProvider { get; set; } = null!;

            public bool Active { get; private set; }

            public int? Picks
            {
                get => count;
                set
                {
                    count = value;
                    if (countText != null)
                        countText.Text = value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                }
            }

            public KindSegment(SmartPickKind kind)
            {
                Kind = kind;
                AutoSizeAxes = Axes.X;
                Height = 24;
                Masking = true;
                CornerRadius = 5;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Direction = FillDirection.Horizontal,
                        Padding = new MarginPadding { Horizontal = 9 },
                        Spacing = new Vector2(5, 0),
                        Children = new Drawable[]
                        {
                            icon = new SpriteIcon
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(10),
                                Icon = Kind.Icon,
                                Colour = Kind.Colour,
                            },
                            label = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = Kind.Label,
                                Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                            },
                            countText = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = count?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                                Font = OsuFont.GetFont(size: 11),
                                Alpha = 0.6f,
                            },
                        },
                    },
                };

                updateColours();
            }

            public void SetActive(bool active)
            {
                Active = active;
                updateColours();
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateColours();
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateColours();
                base.OnHoverLost(e);
            }

            private void updateColours()
            {
                if (background == null)
                    return;

                background.Colour = Active
                    ? Kind.Colour.Opacity(0.2f)
                    : IsHovered ? colourProvider.Background3 : Color4.Transparent;
                label.Colour = Active || IsHovered ? Color4.White : colourProvider.Content2;
                icon.Alpha = Active ? 1 : 0.7f;
            }
        }

        /// <summary>
        /// One map worth playing: what it is and why, the score now and reachable, the gain, and a way to play it.
        /// </summary>
        public partial class SmartPickRow : OsuClickableContainer
        {
            public readonly APIBeatmapCollectionPotentialItem Item;
            public readonly bool IsInstalled;

            public Action? Play { get; init; }

            public string Title { get; }

            public string Reason { get; }

            /// <summary>
            /// How far the current score is towards the target, from 0 to 1.
            /// </summary>
            public float Progress { get; }

            private readonly string artist;

            public override LocalisableString TooltipText => artist;

            [Resolved]
            private OverlayColourProvider colourProvider { get; set; } = null!;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public SmartPickRow(APIBeatmapCollectionPotentialItem item, APIBeatmapCollectionBeatmap? map, bool isInstalled)
            {
                Item = item;
                IsInstalled = isInstalled;

                string title = map?.Title ?? item.Title;
                string difficulty = map?.Difficulty ?? item.Difficulty;

                Title = string.IsNullOrWhiteSpace(title) ? $@"Beatmap #{item.BeatmapId}" : $@"{title} [{difficulty}]";
                artist = map?.Artist ?? item.Artist;
                Reason = DescribeReason(item);
                Progress = item.TargetScore > 0 ? Math.Clamp((float)item.CurrentScore / item.TargetScore, 0f, 1f) : 0f;

                RelativeSizeAxes = Axes.X;
                Height = 46;
                Masking = true;
                CornerRadius = 6;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Action = Play;

                var kind = SmartPickKind.For(Item.Kind);

                string meta = string.Format(CultureInfo.InvariantCulture, @"{0:0.00}★", Item.Stars);
                if (Item.LengthSeconds is > 0)
                    meta += $@" · {OnlineCollectionDetailStrings.FormatDuration(Item.LengthSeconds.Value)}";

                var metaFlow = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(8, 0),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText { Text = Reason, Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold), Colour = kind.Colour },
                        new OsuSpriteText { Text = meta, Font = OsuFont.GetFont(size: 12), Colour = colourProvider.Content2 },
                    },
                };

                if (isAboveRange(Item))
                    metaFlow.Add(new OsuSpriteText { Text = @"above your usual stars", Font = OsuFont.GetFont(size: 12), Colour = colours.Orange1 });

                string current = Item.CurrentScore > 0 ? OnlineCollectionFilterEngine.FormatCompactScore(Item.CurrentScore) : @"New";

                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                    new Box { RelativeSizeAxes = Axes.Y, Width = 3, Colour = kind.Colour },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 3, Right = 8 },
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 30),
                            new Dimension(),
                            new Dimension(GridSizeMode.Absolute, 130),
                            new Dimension(GridSizeMode.Absolute, 86),
                            new Dimension(GridSizeMode.Absolute, 40),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new SpriteIcon
                                {
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Size = new Vector2(12),
                                    Icon = kind.Icon,
                                    Colour = kind.Colour,
                                },
                                // Masked so that a long line never runs into the scores.
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Masking = true,
                                    Child = new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Direction = FillDirection.Vertical,
                                        Spacing = new Vector2(0, 3),
                                        Children = new Drawable[]
                                        {
                                            new TruncatingSpriteText
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                Text = Title,
                                                Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                                Colour = Color4.White,
                                            },
                                            metaFlow,
                                        },
                                    },
                                },
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Padding = new MarginPadding { Left = 12 },
                                    Spacing = new Vector2(0, 5),
                                    Children = new Drawable[]
                                    {
                                        new OsuSpriteText
                                        {
                                            Text = $@"{current} → {OnlineCollectionFilterEngine.FormatCompactScore(Item.TargetScore)}",
                                            Font = OsuFont.GetFont(size: 12),
                                            Colour = colourProvider.Content2,
                                        },
                                        new CircularContainer
                                        {
                                            RelativeSizeAxes = Axes.X,
                                            Height = 4,
                                            Masking = true,
                                            Children = new Drawable[]
                                            {
                                                new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.White.Opacity(0.1f) },
                                                new Box { RelativeSizeAxes = Axes.Both, Width = Progress, Colour = kind.Colour },
                                            },
                                        },
                                    },
                                },
                                new FillFlowContainer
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
                                            Text = OnlineCollectionFilterEngine.FormatScoreGain(Item.Gain),
                                            Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                                            Colour = OnlineCollectionFilterEngine.MINT_GAIN_COLOUR,
                                        },
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.TopRight,
                                            Origin = Anchor.TopRight,
                                            Text = Item.GainPerMinute is > 0
                                                ? $@"{OnlineCollectionFilterEngine.FormatCompactScore((long)Math.Round(Item.GainPerMinute.Value))}/min"
                                                : string.Empty,
                                            Font = OsuFont.GetFont(size: 11),
                                            Colour = colourProvider.Content2,
                                        },
                                    },
                                },
                                new SmartPickPlayButton(IsInstalled)
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Action = Play,
                                },
                            },
                        },
                    },
                };
            }
        }

        /// <summary>
        /// Opens the map in song select, or its beatmap page when it isn't installed.
        /// </summary>
        public partial class SmartPickPlayButton : OsuClickableContainer, IHasTooltip
        {
            private readonly bool isInstalled;
            private Box background = null!;

            [Resolved]
            private OverlayColourProvider colourProvider { get; set; } = null!;

            public override LocalisableString TooltipText => isInstalled ? @"Play in song select" : @"Not installed: open its beatmap page";

            public SmartPickPlayButton(bool isInstalled)
            {
                this.isInstalled = isInstalled;

                Size = new Vector2(30, 28);
                Masking = true;
                CornerRadius = 6;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Children = new Drawable[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background2 },
                    new SpriteIcon
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Size = new Vector2(11),
                        Icon = isInstalled ? FontAwesome.Solid.Play : FontAwesome.Solid.Download,
                    },
                };

                Alpha = Action == null ? 0 : 1;
            }

            protected override bool OnHover(HoverEvent e)
            {
                background.FadeColour(colourProvider.Colour3, 100);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                background.FadeColour(colourProvider.Background2, 100);
                base.OnHoverLost(e);
            }
        }
    }
}
