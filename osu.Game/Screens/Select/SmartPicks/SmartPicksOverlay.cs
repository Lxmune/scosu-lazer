// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Development;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Framework.Threading;
using osu.Framework.Utils;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Database;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Overlays.Mods;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Screens.Footer;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;
using Realms;

namespace osu.Game.Screens.Select.SmartPicks
{
    public partial class SmartPicksOverlay : ShearedOverlayContainer, IKeyBindingHandler<GlobalAction>
    {
        /// <summary>
        /// How many picks one request asks for.
        /// </summary>
        public const int PICKS_PER_REQUEST = 15;

        private static readonly Color4 ink_bg = Color4Extensions.FromHex(@"151222");
        private static readonly Color4 header_bg = Color4Extensions.FromHex(@"161420").Opacity(0.84f);
        private static readonly Color4 fade_colour = Color4Extensions.FromHex(@"c3bdd5");
        private static readonly Color4 label_colour = Color4Extensions.FromHex(@"e2d9fd");
        private static readonly Color4 filter_inactive_bg = Color4.White.Opacity(0.08f);
        private static readonly Color4 filter_hover_bg = Color4.White.Opacity(0.16f);

        private static readonly SmartPicksCategory[] all_categories =
        {
            SmartPicksCategory.ForYou,
            SmartPicksCategory.BestGains,
            SmartPicksCategory.AlmostFc,
            SmartPicksCategory.Unplayed,
        };

        public readonly Bindable<RulesetInfo?> Ruleset = new Bindable<RulesetInfo?>();
        public readonly Bindable<IReadOnlyList<Mod>> Mods = new Bindable<IReadOnlyList<Mod>>(Array.Empty<Mod>());

        private readonly BindableBool hasSelection = new BindableBool();
        public IBindable<bool> HasSelection => hasSelection;

        public Action<APISmartPick>? PickSelected { get; set; }

        public SmartPicksCategory CurrentCategory { get; private set; } = SmartPicksCategory.ForYou;

        private IReadOnlyList<APISmartPick> currentPicks = Array.Empty<APISmartPick>();
        public IReadOnlyList<APISmartPick> CurrentPicks => currentPicks;

        public APISmartPick? SelectedPick => selectedIndex >= 0 && selectedIndex < currentPicks.Count ? currentPicks[selectedIndex] : null;

        public int SelectedIndex => selectedIndex;

        public string StatusTitle => statusTitleText.Text.ToEnglish();

        public string StatusSubtitle => statusSubtitleText.Text.ToEnglish();

        public bool RetryAvailable => retryButton.Alpha > 0;

        /// <summary>
        /// Whether saved picks are shown instead of recommendations.
        /// </summary>
        public bool ShowingSaved => showingSaved;

        internal SmartPickFilterBar Filters => filters;

        internal SmartPickLibrary Library => library;

        /// <summary>
        /// Which set of picks is shown since the filter last changed: 1 at first, one more after each <see cref="Refresh"/>.
        /// </summary>
        public int RefreshRound { get; private set; } = 1;

        /// <summary>
        /// Whether the last refresh ran out of new picks and started again from the best ones.
        /// </summary>
        public bool StartedOver { get; private set; }

        private readonly BindableBool canRefresh = new BindableBool();

        /// <summary>
        /// Whether <see cref="Refresh"/> can ask for other picks now (picks are shown and nothing is loading).
        /// </summary>
        public IBindable<bool> CanRefresh => canRefresh;

        /// <summary>
        /// Beatmap IDs shown for the current filter since it last changed, left out of the next refresh.
        /// </summary>
        private readonly List<int> shownIds = new List<int>();

        private int selectedIndex = -1;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        private UpdateableOnlineBeatmapSetCover ambientCover = null!;
        private Container rulesetIconContainer = null!;
        private OsuSpriteText rulesetAndModsText = null!;
        private readonly Dictionary<SmartPicksCategory, CategoryTabButton> categoryButtons = new Dictionary<SmartPicksCategory, CategoryTabButton>();

        private SmartPickLibrary library = null!;
        private SmartPickFilterBar filters = null!;
        private CategoryTabButton savedTab = null!;
        private CategoryTabButton saveButton = null!;
        private CategoryTabButton hideButton = null!;
        private CategoryTabButton restoreButton = null!;
        private bool showingSaved;
        private IReadOnlyList<APISmartPick>? recommendations;
        private OsuScrollContainer detailScroll = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        private GridContainer contentGrid = null!;
        private SmartPickDetailCard detailCard = null!;
        private OsuSpriteText picksCountLabel = null!;
        private FillFlowContainer<SmartPickRow> rowsFlow = null!;
        private OsuScrollContainer rowsScroll = null!;

        private Container statusContainer = null!;
        private LoadingSpinner loadingSpinner = null!;
        private SpriteIcon statusIcon = null!;
        private OsuSpriteText statusTitleText = null!;
        private OsuSpriteText statusSubtitleText = null!;
        private RetryButton retryButton = null!;

        private GetSmartPicksRequest? currentRequest;
        private int requestGeneration;
        private RequestKey? lastCompletedKey;
        private RequestKey? inFlightKey;

        private Func<DateTimeOffset> clock = () => DateTimeOffset.UtcNow;
        private readonly ScopedCooldownTracker<string> cooldownTracker;

        private ModSettingChangeTracker? modSettingChangeTracker;
        private ScheduledDelegate? pendingSettingsRefresh;

        /// <summary>
        /// How long mod settings must stay unchanged (e.g. while dragging a speed slider) before picks are refetched.
        /// </summary>
        public const double SETTINGS_REFRESH_DELAY = 300;

        public SmartPicksOverlay()
            : base(OverlayColourScheme.Purple)
        {
            cooldownTracker = new ScopedCooldownTracker<string>(() => clock());
        }

        internal Func<DateTimeOffset> TimeProvider
        {
            get => clock;
            set => clock = value ?? (() => DateTimeOffset.UtcNow);
        }

        [BackgroundDependencyLoader]
        private void load(TextureStore textures, Storage storage)
        {
            library = new SmartPickLibrary(storage);
            Header.Hide();
            Header.BypassAutoSizeAxes = Axes.Both;

            MainAreaContent.Padding = new MarginPadding { Bottom = ScreenFooter.HEIGHT };

            MainAreaContent.Add(new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ink_bg,
                    },
                    new BufferedContainer(cachedFrameBuffer: true)
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0.23f,
                        BlurSigma = new Vector2(18),
                        Child = ambientCover = new UpdateableOnlineBeatmapSetCover(BeatmapSetCoverType.Cover, timeBeforeLoad: 0, timeBeforeUnload: 60_000)
                        {
                            RelativeSizeAxes = Axes.Both,
                        }
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ink_bg.Opacity(0.45f),
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 58),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.Distributed),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                createHeaderBar(textures)
                            },
                            new Drawable[]
                            {
                                createFilterBar()
                            },
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Horizontal = 28, Bottom = 10 },
                                    Children = new Drawable[]
                                    {
                                        contentGrid = new GridContainer
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Alpha = 0,
                                            ColumnDimensions = new[]
                                            {
                                                new Dimension(GridSizeMode.Relative, 0.66f),
                                                new Dimension(GridSizeMode.Absolute, 14),
                                                new Dimension(),
                                            },
                                            Content = new[]
                                            {
                                                new[] { createTable(), Empty(), createDetail() },
                                            },
                                        },
                                        statusContainer = createStatusContainer(),
                                    }
                                }
                            }
                        }
                    }
                }
            });
        }

        private Drawable createHeaderBar(TextureStore textures) => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = header_bg,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = 34 },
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
                                new Sprite
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(36),
                                    Texture = textures.Get(@"Menu/scosu-logo"),
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = ScosuSmartPicksStrings.SongSelect,
                                    Font = OsuFont.GetFont(size: 20, weight: FontWeight.Bold, italics: true),
                                    Colour = Color4.White,
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = @"/",
                                    Font = OsuFont.GetFont(size: 17, weight: FontWeight.Regular),
                                    Colour = fade_colour,
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = ScosuSmartPicksStrings.SmartPicks,
                                    Font = OsuFont.GetFont(size: 17, weight: FontWeight.Bold),
                                    Colour = fade_colour,
                                },
                            }
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(10, 0),
                            Children = new Drawable[]
                            {
                                rulesetIconContainer = new Container
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(18),
                                    Colour = fade_colour,
                                },
                                rulesetAndModsText = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 16, weight: FontWeight.Medium),
                                    Colour = fade_colour,
                                },
                                new IconButton
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Margin = new MarginPadding { Left = 8 },
                                    Icon = FontAwesome.Solid.Times,
                                    Action = Hide,
                                }
                            }
                        }
                    }
                }
            }
        };

        private Drawable createTable() => new GridContainer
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
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding { Left = 6, Right = 12 },
                        Child = new SmartPickTableHeader(),
                    },
                },
                new Drawable[]
                {
                    rowsScroll = new OsuScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = rowsFlow = new FillFlowContainer<SmartPickRow>
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Padding = new MarginPadding { Left = 6, Right = 12, Top = 4, Bottom = 8 },
                            Spacing = new Vector2(0, 5),
                        },
                    },
                },
            },
        };

        private Drawable createDetail() => new GridContainer
        {
            RelativeSizeAxes = Axes.Both,
            RowDimensions = new[] { new Dimension(GridSizeMode.Absolute, 34), new Dimension() },
            Content = new[]
            {
                new Drawable[]
                {
                    picksCountLabel = new TruncatingSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        RelativeSizeAxes = Axes.X,
                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                        Colour = label_colour,
                        Spacing = new Vector2(1, 0),
                    },
                },
                new Drawable[]
                {
                    detailScroll = new OsuScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding { Right = 8, Bottom = 12 },
                            Child = detailCard = new SmartPickDetailCard(),
                        },
                    },
                },
            },
        };

        private Drawable createFilterBar()
        {
            var tabs = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
            };

            foreach (var category in all_categories)
            {
                var button = new CategoryTabButton(category.ToDisplayLabel())
                {
                    Action = () => SelectCategory(category),
                };
                categoryButtons[category] = button;
                tabs.Add(button);
            }

            tabs.Add(savedTab = new CategoryTabButton(ScosuSmartPicksStrings.Saved) { Action = ShowSaved });
            return new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Padding = new MarginPadding { Horizontal = 34, Top = 10, Bottom = 4 },
                Spacing = new Vector2(0, 8),
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 36,
                        Children = new Drawable[]
                        {
                            tabs,
                            new FillFlowContainer
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(8, 0),
                                Children = new Drawable[]
                                {
                                    restoreButton = new CategoryTabButton(ScosuSmartPicksStrings.RestoreHidden) { Action = RestoreHidden, Alpha = 0 },
                                    hideButton = new CategoryTabButton(ScosuSmartPicksStrings.HideMap) { Action = HideSelected, Alpha = 0 },
                                    saveButton = new CategoryTabButton(ScosuSmartPicksStrings.SaveMap) { Action = ToggleSavedSelected, Alpha = 0 },
                                },
                            },
                        },
                    },
                    filters = new SmartPickFilterBar { Changed = () => applyFilters() },
                },
            };
        }

        private Container createStatusContainer() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Child = new FillFlowContainer
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 12),
                Children = new Drawable[]
                {
                    loadingSpinner = new LoadingSpinner
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Size = new Vector2(42),
                    },
                    statusIcon = new SpriteIcon
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Size = new Vector2(36),
                        Colour = fade_colour,
                        Alpha = 0,
                    },
                    statusTitleText = new OsuSpriteText
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Font = OsuFont.GetFont(size: 20, weight: FontWeight.Bold),
                        Colour = Color4.White,
                    },
                    statusSubtitleText = new OsuSpriteText
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Font = OsuFont.GetFont(size: 15, weight: FontWeight.Regular),
                        Colour = fade_colour,
                    },
                    retryButton = new RetryButton
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        Margin = new MarginPadding { Top = 6 },
                        Action = Retry,
                        Alpha = 0,
                    }
                }
            }
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState.BindTo(api.State);
            // The API changes its state from its own thread (as when the game starts): the list can only change
            // on the update thread, so a change from elsewhere is handled there, once per frame.
            apiState.BindValueChanged(_ =>
            {
                if (ThreadSafety.IsUpdateThread)
                    onApiStateChanged();
                else
                    Scheduler.AddOnce(onApiStateChanged);
            });

            Ruleset.BindValueChanged(_ =>
            {
                updateHeaderContext();

                if (State.Value == Visibility.Visible)
                    fetchIfNeeded(force: false);
            }, true);

            Mods.BindValueChanged(m =>
            {
                // A mod's settings (Double Time's speed, Difficulty Adjust's values, ...) change the estimates as much
                // as the mods themselves, but don't replace the selection: follow them as well.
                modSettingChangeTracker?.Dispose();
                modSettingChangeTracker = new ModSettingChangeTracker(m.NewValue);
                modSettingChangeTracker.SettingChanged += _ => onModSettingChanged();

                updateHeaderContext();

                if (State.Value == Visibility.Visible)
                    fetchIfNeeded(force: false);
            }, true);

            updateCategoryButtons();
        }

        private void onModSettingChanged()
        {
            updateHeaderContext();

            pendingSettingsRefresh?.Cancel();
            pendingSettingsRefresh = Scheduler.AddDelayed(() =>
            {
                if (State.Value == Visibility.Visible)
                    fetchIfNeeded(force: false);
            }, SETTINGS_REFRESH_DELAY);
        }

        public override VisibilityContainer CreateFooterContent() => new SmartPicksFooterContent(this);

        protected override void PopIn()
        {
            base.PopIn();
            updateHeaderContext();
            fetchIfNeeded(force: false);
        }

        protected override void PopOut()
        {
            cancelActiveRequest();
            base.PopOut();
        }

        protected override bool OnClick(ClickEvent e) => true;

        public void SelectCategory(SmartPicksCategory category)
        {
            if (!showingSaved && CurrentCategory == category)
                return;

            showingSaved = false;
            CurrentCategory = category;
            updateCategoryButtons();

            if (State.Value == Visibility.Visible)
                fetchIfNeeded(force: false);
        }

        public void SelectIndex(int index)
        {
            if (currentPicks.Count == 0)
            {
                selectedIndex = -1;
                hasSelection.Value = false;
                detailCard.SetPick(null);
                ambientCover.OnlineInfo = null;
                return;
            }

            int clamped = ((index % currentPicks.Count) + currentPicks.Count) % currentPicks.Count;
            selectedIndex = clamped;
            hasSelection.Value = true;

            var pick = currentPicks[selectedIndex];
            detailScroll.ScrollToStart(false);
            detailCard.SetPick(pick);
            updateActions();
            ambientCover.OnlineInfo = SmartPicksFormatting.CreateCoverInfo(pick.BeatmapSetId);

            for (int i = 0; i < rowsFlow.Count; i++)
                rowsFlow[i].Selected = i == selectedIndex;

            // With more picks than fit, keep the selected one in view (browsing with the arrow keys).
            if (selectedIndex < rowsFlow.Count)
                rowsScroll.ScrollIntoView(rowsFlow[selectedIndex]);
        }

        public void SelectNext()
        {
            if (currentPicks.Count == 0)
                return;

            SelectIndex(selectedIndex + 1);
        }

        public void SelectPrevious()
        {
            if (currentPicks.Count == 0)
                return;

            SelectIndex(selectedIndex - 1);
        }

        public void SelectRandom()
        {
            if (currentPicks.Count <= 1)
                return;

            int offset = RNG.Next(1, currentPicks.Count);
            SelectIndex(selectedIndex + offset);
        }

        public void ConfirmSelected()
        {
            if (SelectedPick is APISmartPick pick)
                PickSelected?.Invoke(pick);
        }

        public void Retry()
        {
            if (State.Value == Visibility.Visible)
                fetchIfNeeded(force: true);
        }

        /// <summary>
        /// Replaces the picks with others for the same filter, leaving out every pick shown since the filter changed.
        /// Once the server has nothing new, starts again from the best picks.
        /// </summary>
        public void Refresh()
        {
            if (State.Value == Visibility.Visible && canRefresh.Value)
                fetchIfNeeded(force: true, refresh: true);
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (State.Value != Visibility.Visible)
                return base.OnKeyDown(e);

            switch (e.Key)
            {
                case Key.Down:
                    SelectNext();
                    return true;

                case Key.Up:
                    SelectPrevious();
                    return true;

                case Key.Enter:
                case Key.KeypadEnter:
                    if (!e.Repeat)
                        ConfirmSelected();
                    return true;

                case Key.Escape:
                    if (!e.Repeat)
                        Hide();
                    return true;

                case Key.F5:
                    if (!e.Repeat)
                        Refresh();
                    return true;
            }

            return base.OnKeyDown(e);
        }

        public override bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            if (State.Value != Visibility.Visible)
                return false;

            switch (e.Action)
            {
                case GlobalAction.Select:
                    if (!e.Repeat)
                        ConfirmSelected();
                    return true;

                case GlobalAction.Back:
                    if (!e.Repeat)
                        Hide();
                    return true;
            }

            return base.OnPressed(e);
        }

        private void updateHeaderContext()
        {
            rulesetIconContainer.Clear();

            string rulesetName = Ruleset.Value?.Name ?? @"osu!";
            if (Ruleset.Value != null)
            {
                try
                {
                    var icon = Ruleset.Value.CreateInstance().CreateIcon();
                    icon.RelativeSizeAxes = Axes.Both;
                    rulesetIconContainer.Add(icon);
                }
                catch
                {
                    // Non-instantiable ruleset info in minimal test setups.
                }
            }

            LocalisableString modsSummary = SmartPicksFormatting.FormatModsSummaryText(Mods.Value);
            rulesetAndModsText.Text = LocalisableString.Interpolate($@"{rulesetName}  ·  {modsSummary}");
        }

        private void updateCategoryButtons()
        {
            foreach (var (category, button) in categoryButtons)
                button.Active = !showingSaved && category == CurrentCategory;

            savedTab.Active = showingSaved;
        }

        private void onApiStateChanged()
        {
            cooldownTracker.Clear();

            if (api.State.Value != APIState.Online)
                lastCompletedKey = null;

            if (State.Value == Visibility.Visible)
                fetchIfNeeded(force: false);
        }

        private void fetchIfNeeded(bool force, bool refresh = false)
        {
            if (!api.Endpoints.RanksByStableScore)
            {
                cancelActiveRequest();
                clearPicks();
                showStatus(FontAwesome.Solid.InfoCircle, ScosuSmartPicksStrings.ScosuOnly, ScosuSmartPicksStrings.SwitchServer, showRetry: false);
                return;
            }

            if (!api.IsLoggedIn)
            {
                cancelActiveRequest();
                clearPicks();
                showStatus(FontAwesome.Solid.UserLock, ScosuSmartPicksStrings.LoginRequired, ScosuSmartPicksStrings.SignIn, showRetry: false);
                return;
            }

            string? rulesetShortName = SmartPicksFormatting.GetBaseRulesetShortName(Ruleset.Value);
            if (rulesetShortName == null)
            {
                cancelActiveRequest();
                clearPicks();
                showStatus(FontAwesome.Solid.Gamepad, ScosuSmartPicksStrings.UnsupportedRuleset, ScosuSmartPicksStrings.SupportedRulesets, showRetry: false);
                return;
            }

            // Settings that differ from their defaults are sent too, so a custom speed or Difficulty Adjust is estimated
            // as set (and a different setting is a different request).
            var request = new GetSmartPicksRequest(rulesetShortName, CurrentCategory, SmartPicksFormatting.ExtractApiMods(Mods.Value));
            var key = new RequestKey(api.SessionIdentifier, api.LocalUser.Value.Id, rulesetShortName, CurrentCategory, request.ModsQueryParameter ?? string.Empty);
            library.SetScope(key.UserId, key.Ruleset, key.Mods);

            if (showingSaved)
            {
                applyFilters();
                return;
            }

            string cooldownKey = $@"{api.SessionIdentifier}:{api.LocalUser.Value.Id}:{rulesetShortName}:{CurrentCategory}:{request.ModsQueryParameter ?? string.Empty}";

            if (!force && (lastCompletedKey == key || inFlightKey == key))
            {
                if (recommendations != null)
                    applyFilters();
                return;
            }

            if (!force && (api.State.Value == APIState.Failing || cooldownTracker.IsInCooldown(cooldownKey, out _)))
            {
                cancelActiveRequest();
                clearPicks();
                showStatus(FontAwesome.Solid.ExclamationTriangle, ScosuSmartPicksStrings.LoadFailed, ScosuSmartPicksStrings.CheckConnection, showRetry: true);
                return;
            }

            // A refresh only makes sense for the picks on screen; anything else starts the filter over.
            refresh &= lastCompletedKey == key && shownIds.Count > 0;

            if (!refresh)
            {
                shownIds.Clear();
                RefreshRound = 1;
                StartedOver = false;
            }

            request.Limit = PICKS_PER_REQUEST;
            request.Exclude = refresh ? shownIds.ToArray() : Array.Empty<int>();

            cancelActiveRequest();

            int generation = ++requestGeneration;
            inFlightKey = key;

            clearPicks();
            showLoading();

            currentRequest = request;

            request.Success += response => Schedule(() =>
            {
                cooldownTracker.RecordSuccess(cooldownKey);

                if (generation != requestGeneration)
                    return;

                currentRequest = null;
                inFlightKey = null;
                lastCompletedKey = key;

                var picks = (response?.Picks ?? Enumerable.Empty<APISmartPick>())
                            .Take(PICKS_PER_REQUEST)
                            .ToArray();

                if (picks.Length == 0 && refresh)
                {
                    // Everything there is has been shown: start again from the best picks.
                    fetchIfNeeded(force: true);
                    StartedOver = true;
                    return;
                }

                if (refresh)
                {
                    RefreshRound++;
                    StartedOver = false;
                }

                shownIds.AddRange(picks.Select(p => p.BeatmapId));

                if (picks.Length == 0)
                {
                    clearPicks();
                    showStatus(FontAwesome.Solid.Search, ScosuSmartPicksStrings.FilterEmpty, ScosuSmartPicksStrings.TryOtherMods, showRetry: false);
                    return;
                }

                recommendations = picks;
                library.Update(picks);
                applyFilters();
            });

            request.Failure += e => Schedule(() =>
            {
                if (e is not OperationCanceledException && APIRequestBackoff.IsRateLimitOrUpstreamFailure(request.ResponseStatusCode, e))
                {
                    var statusCode = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, e);
                    cooldownTracker.RecordFailure(cooldownKey, statusCode, request.RetryAfter);
                }

                if (generation != requestGeneration)
                    return;

                currentRequest = null;
                inFlightKey = null;
                lastCompletedKey = null;

                clearPicks();

                // The server refuses selections it can't pick for (unranked or incompatible mods) with a reason.
                // Retrying can't help, so say why instead of blaming the connection.
                if (e is APIException { StatusCode: HttpStatusCode.BadRequest } && !string.IsNullOrWhiteSpace(e.Message))
                {
                    lastCompletedKey = key;
                    showStatus(FontAwesome.Solid.Ban, ScosuSmartPicksStrings.NoSmartPicksForTheseMods, e.Message, showRetry: false);
                    return;
                }

                showStatus(FontAwesome.Solid.ExclamationTriangle, ScosuSmartPicksStrings.LoadFailed, ScosuSmartPicksStrings.CheckConnection, showRetry: true);
            });

            api.Queue(request);
        }

        private void cancelActiveRequest()
        {
            requestGeneration++;
            currentRequest?.Cancel();
            currentRequest = null;
            inFlightKey = null;
        }

        private void clearPicks()
        {
            recommendations = null;
            lastCompletedKey = null;
            resetRows();
            updateActions();
        }

        private void resetRows()
        {
            currentPicks = Array.Empty<APISmartPick>();
            selectedIndex = -1;
            hasSelection.Value = false;
            canRefresh.Value = false;
            rowsFlow.Clear();
            detailCard.SetPick(null);
            ambientCover.OnlineInfo = null;
            contentGrid.FadeOut(120, Easing.OutQuint);
        }

        /// <summary>
        /// Shows the picks saved for the current account, ruleset and mods instead of recommendations.
        /// </summary>
        public void ShowSaved()
        {
            if (showingSaved)
                return;

            cancelActiveRequest();
            showingSaved = true;
            updateCategoryButtons();
            fetchIfNeeded(force: false);
        }

        /// <summary>
        /// Saves the selected pick, or removes it from the saved picks.
        /// </summary>
        public void ToggleSavedSelected()
        {
            if (SelectedPick == null)
                return;

            library.ToggleSaved(SelectedPick);
            if (showingSaved)
                applyFilters();
            else
                updateActions();
        }

        /// <summary>
        /// Leaves the selected pick out of recommendations until hidden picks are restored.
        /// </summary>
        public void HideSelected()
        {
            if (SelectedPick == null || showingSaved)
                return;

            library.Hide(SelectedPick.BeatmapId);
            applyFilters();
        }

        public void RestoreHidden()
        {
            library.ClearHidden();
            applyFilters();
        }

        private void updateActions()
        {
            bool available = api.IsLoggedIn && api.Endpoints.RanksByStableScore && (recommendations != null || showingSaved);
            int hidden = available ? library.HiddenCount : 0;
            restoreButton.Alpha = !showingSaved && hidden > 0 ? 1 : 0;
            restoreButton.Title = ScosuSmartPicksStrings.RestoreCount(hidden);
            hideButton.Alpha = !showingSaved && SelectedPick != null ? 1 : 0;
            saveButton.Alpha = SelectedPick != null ? 1 : 0;
            saveButton.Active = SelectedPick != null && library.IsSaved(SelectedPick.BeatmapId);
            saveButton.Title = saveButton.Active ? ScosuSmartPicksStrings.Unsave : ScosuSmartPicksStrings.SaveMap;
            savedTab.Title = available ? ScosuSmartPicksStrings.SavedCount(library.Saved.Count) : ScosuSmartPicksStrings.Saved;
        }

        private void applyFilters()
        {
            if ((!showingSaved && recommendations == null) || !api.IsLoggedIn || !api.Endpoints.RanksByStableScore)
                return;

            var source = showingSaved ? library.Saved : recommendations!.Where(p => !library.IsHidden(p.BeatmapId)).ToArray();
            HashSet<int>? installed = null;
            bool isInstalled(int id)
            {
                installed ??= realm.Run(r => r.All<BeatmapInfo>()
                    .Filter(string.Join(@" OR ", source.Select(p => $@"(OnlineID == {p.BeatmapId})")))
                    .AsEnumerable()
                    .Where(b => !b.Hidden && b.BeatmapSet?.DeletePending == false)
                    .Select(b => b.OnlineID)
                    .ToHashSet());
                return installed.Contains(id);
            }

            var picks = filters.Apply(source, isInstalled);
            int previousId = SelectedPick?.BeatmapId ?? -1;
            int previousIndex = selectedIndex;
            if (picks.Count == 0)
            {
                resetRows();
                canRefresh.Value = !showingSaved;
                updateActions();
                if (showingSaved && source.Count == 0)
                    showStatus(FontAwesome.Solid.Star, ScosuSmartPicksStrings.NoSavedPicks, ScosuSmartPicksStrings.SaveHint, false);
                else if (source.Count == 0)
                    showStatus(FontAwesome.Solid.Search, ScosuSmartPicksStrings.AllHidden, ScosuSmartPicksStrings.RestoreHint, false);
                else
                    showStatus(FontAwesome.Solid.Search, ScosuSmartPicksStrings.NoMatches, showingSaved ? ScosuSmartPicksStrings.ResetSaved : ScosuSmartPicksStrings.ResetFilters, false);
                return;
            }

            currentPicks = picks;
            canRefresh.Value = !showingSaved;
            picksCountLabel.Text = showingSaved
                ? ScosuSmartPicksStrings.SavedEstimates(source.Count > picks.Count ? ScosuSmartPicksStrings.ShownPicks(picks.Count, source.Count) : SmartPicksFormatting.FormatPicksCountText(source.Count))
                : SmartPicksFormatting.FormatPicksHeaderText(picks, RefreshRound, StartedOver, source.Count);

            rowsFlow.Clear();

            for (int i = 0; i < picks.Count; i++)
            {
                int index = i;
                var pick = picks[i];

                rowsFlow.Add(new SmartPickRow(pick)
                {
                    Action = () => SelectIndex(index),
                    OnDoubleClicked = p =>
                    {
                        SelectIndex(index);
                        PickSelected?.Invoke(p);
                    }
                });
            }

            loadingSpinner.Hide();
            statusContainer.FadeOut(120, Easing.OutQuint);
            contentGrid.FadeIn(180, Easing.OutQuint);
            rowsScroll.ScrollToStart(false);

            int retained = rowsFlow.ToList().FindIndex(row => row.Pick.BeatmapId == previousId);
            SelectIndex(retained >= 0 ? retained : Math.Clamp(previousIndex, 0, picks.Count - 1));
        }

        private void showLoading()
        {
            statusContainer.FadeIn(120, Easing.OutQuint);
            loadingSpinner.Show();
            statusIcon.Alpha = 0;
            retryButton.Alpha = 0;
            statusTitleText.Text = ScosuSmartPicksStrings.Loading;
            statusSubtitleText.Text = string.Empty;
        }

        private void showStatus(IconUsage icon, LocalisableString title, LocalisableString subtitle, bool showRetry)
        {
            statusContainer.FadeIn(120, Easing.OutQuint);
            loadingSpinner.Hide();
            statusIcon.Icon = icon;
            statusIcon.Alpha = 1;
            statusTitleText.Text = title;
            statusSubtitleText.Text = subtitle;
            retryButton.Alpha = showRetry ? 1 : 0;
        }

        protected override void Dispose(bool isDisposing)
        {
            cancelActiveRequest();
            pendingSettingsRefresh?.Cancel();
            modSettingChangeTracker?.Dispose();
            base.Dispose(isDisposing);
        }

        private readonly record struct RequestKey(Guid Session, int UserId, string Ruleset, SmartPicksCategory Category, string Mods);

        private partial class CategoryTabButton : OsuClickableContainer
        {
            private LocalisableString title;

            public LocalisableString Title
            {
                set
                {
                    title = value;
                    if (label != null)
                        label.Text = value;
                }
            }

            private bool active;

            public bool Active
            {
                get => active;
                set
                {
                    if (active == value)
                        return;

                    active = value;

                    if (IsLoaded)
                        updateAppearance(animate: true);
                }
            }

            private Box background = null!;
            private OsuSpriteText label = null!;
            private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

            public CategoryTabButton(LocalisableString title)
            {
                this.title = title;
                AutoSizeAxes = Axes.X;
                Height = 36;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Child = new Container
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Shear = OsuGame.SHEAR,
                    Masking = true,
                    CornerRadius = 9,
                    Children = new Drawable[]
                    {
                        background = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = filter_inactive_bg,
                        },
                        new Container
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Shear = -OsuGame.SHEAR,
                            Padding = new MarginPadding { Horizontal = 15 },
                            Child = label = new OsuSpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Text = title,
                                Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                            }
                        }
                    }
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                accentHue.BindValueChanged(_ => updateAppearance(animate: false), true);
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateAppearance(animate: true);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateAppearance(animate: true);
                base.OnHoverLost(e);
            }

            private void updateAppearance(bool animate)
            {
                double duration = animate ? 130 : 0;
                Color4 violet = ScosuMenuStyle.HueColour(accentHue.Value, 1.0f, 0.79f);

                background.FadeColour(active ? violet : IsHovered ? filter_hover_bg : filter_inactive_bg, duration, Easing.OutQuint);
                label.FadeColour(active ? ink_bg : Color4.White, duration, Easing.OutQuint);
            }
        }

        private partial class RetryButton : OsuClickableContainer
        {
            private Box background = null!;
            private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

            public RetryButton()
            {
                AutoSizeAxes = Axes.X;
                Height = 38;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Child = new Container
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Shear = OsuGame.SHEAR,
                    Masking = true,
                    CornerRadius = 9,
                    Children = new Drawable[]
                    {
                        background = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                        },
                        new Container
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Shear = -OsuGame.SHEAR,
                            Padding = new MarginPadding { Horizontal = 22 },
                            Child = new OsuSpriteText
                            {
                                Anchor = Anchor.Centre,
                                Origin = Anchor.Centre,
                                Text = ScosuSmartPicksStrings.Retry,
                                Font = OsuFont.GetFont(size: 15, weight: FontWeight.Bold),
                                Colour = ink_bg,
                            }
                        }
                    }
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                accentHue.BindValueChanged(_ => updateColour(false), true);
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateColour(true);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateColour(true);
                base.OnHoverLost(e);
            }

            private void updateColour(bool animate)
            {
                Color4 violet = ScosuMenuStyle.HueColour(accentHue.Value, 1.0f, 0.79f);
                background.FadeColour(IsHovered ? Color4.White : violet, animate ? 120 : 0, Easing.OutQuint);
            }
        }
    }
}
