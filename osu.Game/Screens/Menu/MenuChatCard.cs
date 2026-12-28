// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.Chat;
using osu.Game.Overlays;
using osu.Game.Overlays.Chat;
using osu.Game.Screens.Menu.Hub;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// scosu: customizable live chat card on the bottom-right of the main menu.
    /// Supports switching between joined channels (with unread counts), compact inline or column layout,
    /// live timestamps, optional ScosuBot quick commands, inline customization, collapse/expand, and resizing by its corner and its top and left edges.
    /// Typing needs a click in the box first, and Esc or sending a message gives the keyboard back to the menu.
    /// </summary>
    public partial class MenuChatCard : CornerCard
    {
        /// <summary>
        /// The default channel shown, as the server names it.
        /// </summary>
        public const string CHANNEL_NAME = @"#general";

        public const float MIN_WIDTH = 280;
        public const float MAX_WIDTH = 900;
        public const float MIN_HEIGHT = 140;
        public const float MAX_HEIGHT = 800;

        /// <summary>
        /// The room to leave for the cards at the top of the menu (such as the weekly report).
        /// </summary>
        private const float top_cards_height = 110;

        private const float header_height = 30;
        private const float channel_bar_height = 26;
        private const float quick_bar_height = 26;
        private const float input_height = 32;
        private const float transition_duration = 320;
        private const float pop_duration = 500;

        private static readonly (string Label, string Command)[] quick_commands =
        {
            (@"!last", @"!last"),
            (@"!stats", @"!stats"),
            (@"!roll", @"!roll"),
            (@"!help", @"!help"),
        };

        private static readonly (string Label, float Width, float Height)[] size_presets =
        {
            (@"Compact", 300, 180),
            (@"Default", 360, 240),
            (@"Tall", 380, 360),
            (@"Wide", 480, 280),
            (@"Large", 640, 480),
        };

        [Resolved]
        private ChannelManager? channelManager { get; set; }

        [Resolved]
        private ChatOverlay? chatOverlay { get; set; }

        [Resolved]
        private IAPIProvider? api { get; set; }

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly IBindableList<Channel> joinedChannels = new BindableList<Channel>();
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        private readonly Bindable<bool> cardVisible = new Bindable<bool>(true);
        private readonly Bindable<bool> collapsed = new Bindable<bool>(false);
        private readonly BindableFloat cardWidth = new BindableFloat(360) { MinValue = MIN_WIDTH, MaxValue = MAX_WIDTH, Precision = 1f };
        private readonly BindableFloat cardHeight = new BindableFloat(240) { MinValue = MIN_HEIGHT, MaxValue = MAX_HEIGHT, Precision = 1f };
        private readonly BindableFloat backgroundOpacity = new BindableFloat(0.82f) { MinValue = 0.35f, MaxValue = 1f, Precision = 0.01f };
        private readonly BindableFloat fontSize = new BindableFloat(12.5f) { MinValue = 10.5f, MaxValue = 16f, Precision = 0.5f };
        private readonly BindableBool showTimestamps = new BindableBool();
        private readonly Bindable<bool> compactLayout = new Bindable<bool>(true);
        private readonly Bindable<bool> showChannelBar = new Bindable<bool>(true);
        private readonly Bindable<bool> showQuickCommands = new Bindable<bool>(false);
        private readonly Bindable<string> hiddenChannels = new Bindable<string>();
        private readonly Bindable<string> pinnedChannelName = new Bindable<string>(CHANNEL_NAME);
        private readonly Bindable<bool> prefer24HourTime = new Bindable<bool>(true);

        private readonly Dictionary<Channel, int> unreadCounts = new Dictionary<Channel, int>();
        private readonly Dictionary<Channel, Action<IEnumerable<Message>>> messageHandlers = new Dictionary<Channel, Action<IEnumerable<Message>>>();
        private readonly Dictionary<Channel, ChannelTab> channelTabs = new Dictionary<Channel, ChannelTab>();

        private Channel? activeChannel;
        private bool customizeOpen;

        private Container content = null!;
        private Box background = null!;
        private Box headerDivider = null!;
        private OsuSpriteText headerText = null!;
        private Container userCountPill = null!;
        private OsuSpriteText userCountText = null!;
        private Container collapsedUnreadPill = null!;
        private OsuSpriteText collapsedUnreadText = null!;
        private IconButton timestampsButton = null!;
        private IconButton customizeButton = null!;
        private IconButton collapseButton = null!;
        private IconButton openChatButton = null!;
        private Container bodyContainer = null!;
        private Container channelBarContainer = null!;
        private OsuScrollContainer tabScroll = null!;
        private FillFlowContainer<ChannelTab> channelTabFlow = null!;
        private MenuMessageFeed messageFeed = null!;
        private Container quickBarContainer = null!;
        private FillFlowContainer<QuickCommandChip> quickCommandFlow = null!;
        private Container inputContainer = null!;
        private MenuChatTextBox textBox = null!;
        private Container customizeOverlay = null!;
        private OsuSpriteText opacityValueText = null!;
        private OsuSpriteText fontSizeValueText = null!;
        private RoundedSliderBar<float> opacitySlider = null!;
        private RoundedSliderBar<float> fontSizeSlider = null!;
        private readonly List<ToggleChip> toggleChips = new List<ToggleChip>();
        private readonly List<PresetChip> presetChips = new List<PresetChip>();
        private Container<ResizeHandle> resizeHandles = null!;
        private PopoverContainer? menuArea;

        /// <summary>
        /// The most room the menu has for the card right now.
        /// </summary>
        private Vector2 availableSize = new Vector2(MAX_WIDTH, MAX_HEIGHT);

        [BackgroundDependencyLoader]
        private void load()
        {
            AutoSizeAxes = Axes.Both;

            config.BindWith(OsuSetting.ScosuMenuChatVisible, cardVisible);
            config.BindWith(OsuSetting.ScosuMenuChatCollapsed, collapsed);
            config.BindWith(OsuSetting.ScosuMenuChatWidth, cardWidth);
            config.BindWith(OsuSetting.ScosuMenuChatHeight, cardHeight);
            config.BindWith(OsuSetting.ScosuMenuChatOpacity, backgroundOpacity);
            config.BindWith(OsuSetting.ScosuMenuChatFontSize, fontSize);
            config.BindWith(OsuSetting.ScosuMenuChatShowTimestamps, showTimestamps);
            config.BindWith(OsuSetting.ScosuMenuChatCompactLayout, compactLayout);
            config.BindWith(OsuSetting.ScosuMenuChatShowChannelBar, showChannelBar);
            config.BindWith(OsuSetting.ScosuMenuChatShowQuickCommands, showQuickCommands);
            config.BindWith(OsuSetting.ScosuMenuChatHiddenChannels, hiddenChannels);
            config.BindWith(OsuSetting.ScosuMenuChatPinnedChannel, pinnedChannelName);
            config.BindWith(OsuSetting.Prefer24HourTime, prefer24HourTime);

            InternalChild = Margined = content = new Container
            {
                Width = cardWidth.Value,
                Height = cardHeight.Value,
                Alpha = 0,
                Masking = true,
                CornerRadius = ScosuMenuStyle.CORNER_RADIUS,
                CornerExponent = 2.5f,
                BorderThickness = 1.5f,
                BorderColour = ScosuMenuStyle.OUTLINE,
                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = getBackgroundColour(),
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        RowDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, header_height),
                            new Dimension(),
                        },
                        Content = new[]
                        {
                            new Drawable[] { buildHeader() },
                            new Drawable[] { bodyContainer = buildBody() },
                        },
                    },
                    customizeOverlay = buildCustomizeOverlay(),
                    resizeHandles = new Container<ResizeHandle>
                    {
                        RelativeSizeAxes = Axes.Both,
                        // The corner last, so that it is in front where it meets the edges.
                        Children = new[]
                        {
                            new ResizeHandle(this, Axes.X),
                            new ResizeHandle(this, Axes.Y),
                            new ResizeHandle(this, Axes.Both),
                        },
                    },
                },
            };
        }

        private Container buildHeader() => new Container
        {
            RelativeSizeAxes = Axes.X,
            Height = header_height,
            Children = new Drawable[]
            {
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Left = 14, Right = 6 },
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Children = new Drawable[]
                            {
                                headerText = new TruncatingSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = CHANNEL_NAME.ToUpperInvariant(),
                                    Font = ScosuMenuStyle.Eyebrow,
                                    Spacing = new Vector2(1.4f, 0),
                                    Colour = ScosuMenuStyle.VIOLET,
                                },
                                userCountPill = new Container
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Masking = true,
                                    CornerRadius = 6,
                                    Alpha = 0,
                                    Children = new Drawable[]
                                    {
                                        new Box
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Colour = ScosuMenuStyle.FILL,
                                        },
                                        userCountText = new OsuSpriteText
                                        {
                                            Margin = new MarginPadding { Horizontal = 5, Vertical = 1 },
                                            Font = OsuFont.GetFont(size: 10, weight: FontWeight.SemiBold),
                                            Colour = ScosuMenuStyle.TEXT_DIM,
                                        },
                                    },
                                },
                                collapsedUnreadPill = new Container
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Masking = true,
                                    CornerRadius = 6,
                                    Alpha = 0,
                                    Children = new Drawable[]
                                    {
                                        new Box
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Colour = ScosuMenuStyle.VIOLET_DEEP,
                                        },
                                        collapsedUnreadText = new OsuSpriteText
                                        {
                                            Margin = new MarginPadding { Horizontal = 5, Vertical = 1 },
                                            Font = OsuFont.GetFont(size: 10, weight: FontWeight.Bold),
                                            Colour = Color4.White,
                                        },
                                    },
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(2, 0),
                            Children = new Drawable[]
                            {
                                new ChatPickerButton(this),
                                timestampsButton = createHeaderButton(FontAwesome.Regular.Clock, ScosuMenuStrings.MenuChatTimestamps, showTimestamps.Toggle),
                                customizeButton = createHeaderButton(FontAwesome.Solid.SlidersH, ScosuMenuStrings.MenuChatCustomize, toggleCustomize),
                                collapseButton = createHeaderButton(FontAwesome.Solid.ChevronDown, ScosuMenuStrings.MenuChatCollapse, toggleCollapse),
                                openChatButton = createHeaderButton(FontAwesome.Solid.Comments, ChatStrings.HeaderDescription, openChat),
                            },
                        },
                    },
                },
                headerDivider = new Box
                {
                    Anchor = Anchor.BottomLeft,
                    Origin = Anchor.BottomLeft,
                    RelativeSizeAxes = Axes.X,
                    Height = 1,
                    Colour = ScosuMenuStyle.OUTLINE,
                },
            },
        };

        private static IconButton createHeaderButton(IconUsage icon, LocalisableString tooltip, Action action) => new IconButton
        {
            Size = new Vector2(24),
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Icon = icon,
            IconScale = new Vector2(0.72f),
            IconColour = ScosuMenuStyle.TEXT_DIM,
            IconHoverColour = Color4.White,
            TooltipText = tooltip,
            Action = action,
        };

        private Container buildBody() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Child = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(GridSizeMode.Absolute, input_height),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        channelBarContainer = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = channel_bar_height,
                            Masking = true,
                            Children = new Drawable[]
                            {
                                tabScroll = new OsuScrollContainer(Direction.Horizontal)
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    ScrollbarVisible = false,
                                    Padding = new MarginPadding { Horizontal = 8 },
                                    Child = channelTabFlow = new FillFlowContainer<ChannelTab>
                                    {
                                        AutoSizeAxes = Axes.Both,
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Direction = FillDirection.Horizontal,
                                        Spacing = new Vector2(4, 0),
                                    },
                                },
                                new Box
                                {
                                    Anchor = Anchor.BottomLeft,
                                    Origin = Anchor.BottomLeft,
                                    RelativeSizeAxes = Axes.X,
                                    Height = 1,
                                    Colour = Color4.White.Opacity(0.06f),
                                },
                            },
                        },
                    },
                    new Drawable[]
                    {
                        messageFeed = new MenuMessageFeed(fontSize, showTimestamps, compactLayout, prefer24HourTime)
                        {
                            RelativeSizeAxes = Axes.Both,
                        },
                    },
                    new Drawable[]
                    {
                        quickBarContainer = new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = quick_bar_height,
                            Padding = new MarginPadding { Horizontal = 8, Vertical = 3 },
                            Child = quickCommandFlow = new FillFlowContainer<QuickCommandChip>
                            {
                                RelativeSizeAxes = Axes.Y,
                                AutoSizeAxes = Axes.X,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(4, 0),
                                ChildrenEnumerable = quick_commands.Select(c => new QuickCommandChip(c.Label, () => sendQuickCommand(c.Command))),
                            },
                        },
                    },
                    new Drawable[]
                    {
                        inputContainer = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Horizontal = 6, Vertical = 4 },
                            Child = textBox = new MenuChatTextBox
                            {
                                RelativeSizeAxes = Axes.Both,
                                // Text boxes start out 40 pixels tall, which would now mean 40 times the size of this place.
                                Height = 1,
                                PlaceholderText = Resources.Localisation.Web.ChatStrings.InputPlaceholder,
                                FontSize = 13,
                                CornerRadius = 6,
                                HoldFocus = false,
                                ReleaseFocusOnCommit = true,
                            },
                        },
                    },
                },
            },
        };

        private Container buildCustomizeOverlay()
        {
            var panel = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Padding = new MarginPadding { Top = header_height },
                Alpha = 0,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4Extensions.FromHex(@"120f19").Opacity(0.95f),
                    },
                    new OsuScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ScrollbarVisible = false,
                        Padding = new MarginPadding { Horizontal = 12, Vertical = 10 },
                        Child = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 8),
                            Children = new Drawable[]
                            {
                                new OsuSpriteText
                                {
                                    Text = ScosuMenuStrings.MenuChatPresets,
                                    Font = ScosuMenuStyle.Eyebrow,
                                    Colour = ScosuMenuStyle.TEXT_DIM,
                                },
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Full,
                                    Spacing = new Vector2(5, 5),
                                    ChildrenEnumerable = size_presets.Select(p =>
                                    {
                                        var chip = new PresetChip(p.Label, p.Width, p.Height, () =>
                                        {
                                            cardWidth.Value = p.Width;
                                            cardHeight.Value = p.Height;
                                            collapsed.Value = false;
                                        });
                                        presetChips.Add(chip);
                                        return chip;
                                    }),
                                },
                                createSliderRow(ScosuMenuStrings.MenuChatOpacity, backgroundOpacity, 0.05f, out opacitySlider, out opacityValueText, v => $"{v:P0}"),
                                createSliderRow(ScosuMenuStrings.MenuChatFontSize, fontSize, 0.5f, out fontSizeSlider, out fontSizeValueText, v => $"{v:0.#}px"),
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Full,
                                    Spacing = new Vector2(5, 5),
                                    Children = new Drawable[]
                                    {
                                        createToggleChip(ScosuMenuStrings.MenuChatChannelBar, showChannelBar),
                                        createToggleChip(ScosuMenuStrings.MenuChatCompactLayout, compactLayout),
                                        createToggleChip(ScosuMenuStrings.MenuChatTimestamps, showTimestamps),
                                        createToggleChip(ScosuMenuStrings.MenuChatQuickCommands, showQuickCommands),
                                    },
                                },
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(6, 0),
                                    Margin = new MarginPadding { Top = 2 },
                                    Children = new Drawable[]
                                    {
                                        new ActionChip(ScosuMenuStrings.MenuChatReset, resetDefaults),
                                        new ActionChip(ScosuMenuStrings.MenuChatHide, () =>
                                        {
                                            customizeOpen = false;
                                            updateCustomizeVisibility();
                                            cardVisible.Value = false;
                                        }, danger: true),
                                    },
                                },
                            },
                        },
                    },
                },
            };

            return panel;
        }

        private static Drawable createSliderRow(
            LocalisableString label,
            BindableFloat bindable,
            float keyboardStep,
            out RoundedSliderBar<float> slider,
            out OsuSpriteText valueText,
            Func<float, string> format)
        {
            var localValueText = valueText = new OsuSpriteText
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Text = format(bindable.Value),
                Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                Colour = Color4.White,
            };

            slider = new RoundedSliderBar<float>
            {
                RelativeSizeAxes = Axes.X,
                Height = 14,
                Current = bindable,
                KeyboardStep = keyboardStep,
                AccentColour = ScosuMenuStyle.VIOLET,
            };

            return new FillFlowContainer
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
                                Text = label,
                                Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                                Colour = ScosuMenuStyle.TEXT_DIM,
                            },
                            localValueText,
                        },
                    },
                    slider,
                },
            };
        }

        private ToggleChip createToggleChip(LocalisableString label, Bindable<bool> bindable)
        {
            var chip = new ToggleChip(label, bindable);
            toggleChips.Add(chip);
            return chip;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            menuArea = this.FindClosestParent<PopoverContainer>();

            textBox.OnCommit += onCommit;
            textBox.Focused += markActiveChannelRead;

            accentHue.BindValueChanged(_ => applyTheme(), true);
            cardVisible.BindValueChanged(_ => updateCardVisibility(), true);
            collapsed.BindValueChanged(_ => applyLayout(animate: true), true);
            cardWidth.BindValueChanged(_ => applyLayout(animate: false));
            cardHeight.BindValueChanged(_ => applyLayout(animate: false));
            backgroundOpacity.BindValueChanged(e =>
            {
                background.Colour = getBackgroundColour();
                opacityValueText.Text = $"{e.NewValue:P0}";
            }, true);
            fontSize.BindValueChanged(e => fontSizeValueText.Text = $"{e.NewValue:0.#}px", true);
            showTimestamps.BindValueChanged(_ => updateTimestampsButton(), true);
            showChannelBar.BindValueChanged(_ => updateSubBars(), true);
            showQuickCommands.BindValueChanged(_ => updateSubBars(), true);

            if (channelManager == null)
            {
                updateCardVisibility();
                return;
            }

            if (api != null)
            {
                apiState.BindTo(api.State);
                // The API's state changes on its own thread.
                apiState.BindValueChanged(_ => Schedule(updateCardVisibility));
                updateCardVisibility();
            }

            joinedChannels.BindTo(channelManager.JoinedChannels);
            joinedChannels.BindCollectionChanged((_, _) => Schedule(refreshTabs), true);
            hiddenChannels.BindValueChanged(_ => refreshTabs());

            applyLayout(animate: false);
            FinishTransforms(true);
        }

        private Color4 getBackgroundColour() => ScosuMenuStyle.GLASS.Opacity(Math.Clamp(backgroundOpacity.Value, 0.35f, 1f));

        private void applyTheme()
        {
            background.Colour = getBackgroundColour();
            headerText.Colour = ScosuMenuStyle.VIOLET;
            opacitySlider.AccentColour = ScosuMenuStyle.VIOLET;
            fontSizeSlider.AccentColour = ScosuMenuStyle.VIOLET;
            customizeButton.IconColour = customizeOpen ? ScosuMenuStyle.VIOLET : ScosuMenuStyle.TEXT_DIM;
            updateTimestampsButton();
            collapsedUnreadPill.Children.OfType<Box>().First().Colour = ScosuMenuStyle.VIOLET_DEEP;

            foreach (var tab in channelTabs.Values)
                tab.ApplyTheme();

            foreach (var chip in toggleChips)
                chip.ApplyTheme();

            foreach (var chip in presetChips)
                chip.ApplyTheme();

            foreach (var chip in quickCommandFlow)
                chip.ApplyTheme();

            foreach (var handle in resizeHandles)
                handle.ApplyTheme();

            messageFeed.ApplyTheme();
        }

        private void updateSubBars()
        {
            channelBarContainer.Height = showChannelBar.Value && channelTabs.Count > 0 ? channel_bar_height : 0;
            channelBarContainer.Alpha = channelBarContainer.Height > 0 ? 1 : 0;

            quickBarContainer.Height = showQuickCommands.Value && activeChannel != null ? quick_bar_height : 0;
            quickBarContainer.Alpha = quickBarContainer.Height > 0 ? 1 : 0;
        }

        private void applyLayout(bool animate)
        {
            float targetWidth = Math.Clamp(cardWidth.Value, MIN_WIDTH, availableSize.X);
            headerText.MaxWidth = targetWidth - 210;
            float targetHeight = collapsed.Value ? header_height + 2 : Math.Clamp(cardHeight.Value, MIN_HEIGHT, availableSize.Y);

            if (animate)
            {
                content.ResizeTo(new Vector2(targetWidth, targetHeight), transition_duration, Easing.OutQuint);
            }
            else
            {
                content.Size = new Vector2(targetWidth, targetHeight);
            }

            bodyContainer.FadeTo(collapsed.Value ? 0 : 1, animate ? 160 : 0, Easing.OutQuint);
            headerDivider.FadeTo(collapsed.Value ? 0 : 1, animate ? 160 : 0, Easing.OutQuint);
            collapseButton.Icon = collapsed.Value ? FontAwesome.Solid.ChevronUp : FontAwesome.Solid.ChevronDown;
            collapseButton.TooltipText = collapsed.Value ? ScosuMenuStrings.MenuChatExpand : ScosuMenuStrings.MenuChatCollapse;
            resizeHandles.Alpha = collapsed.Value ? 0 : 1;

            if (collapsed.Value && customizeOpen)
            {
                customizeOpen = false;
                updateCustomizeVisibility();
            }

            updateCollapsedUnread();
            updatePresetSelection();
        }

        protected override void Update()
        {
            base.Update();

            if (menuArea == null)
                return;

            // A size chosen in a bigger window is kept in the settings, but the card always fits in the one there is:
            // on its own half, so that the logo and the play button stay free, and below the cards at the top.
            var available = new Vector2(
                Math.Clamp(menuArea.DrawWidth / 2 - 10, MIN_WIDTH, MAX_WIDTH),
                Math.Clamp(menuArea.DrawHeight - HubBar.HEIGHT - 30 - top_cards_height, MIN_HEIGHT, MAX_HEIGHT));

            if (available == availableSize)
                return;

            availableSize = available;
            applyLayout(animate: false);
        }

        private void updatePresetSelection()
        {
            foreach (var chip in presetChips)
                chip.SetActive(Math.Abs(cardWidth.Value - chip.PresetWidth) < 1 && Math.Abs(cardHeight.Value - chip.PresetHeight) < 1);
        }

        private void updateCardVisibility()
        {
            bool shouldShow = cardVisible.Value && (joinedChannels.Any(isChat) || apiState.Value == APIState.Online);
            content.FadeTo(shouldShow ? 1 : 0, transition_duration, Easing.OutQuint);
            BypassAutoSizeAxes = shouldShow ? Axes.None : Axes.Both;
        }

        private void toggleCustomize()
        {
            if (collapsed.Value)
                collapsed.Value = false;

            customizeOpen = !customizeOpen;
            updateCustomizeVisibility();
        }

        private void updateCustomizeVisibility()
        {
            customizeOverlay.FadeTo(customizeOpen ? 1 : 0, 180, Easing.OutQuint);
            customizeButton.IconColour = customizeOpen ? ScosuMenuStyle.VIOLET : ScosuMenuStyle.TEXT_DIM;
        }

        private void updateTimestampsButton() => timestampsButton.IconColour = showTimestamps.Value ? ScosuMenuStyle.VIOLET : ScosuMenuStyle.TEXT_DIM;

        private void toggleCollapse() => collapsed.Value = !collapsed.Value;

        private void resetDefaults()
        {
            cardWidth.SetDefault();
            cardHeight.SetDefault();
            backgroundOpacity.SetDefault();
            fontSize.SetDefault();
            showTimestamps.SetDefault();
            compactLayout.SetDefault();
            showChannelBar.SetDefault();
            showQuickCommands.SetDefault();
            hiddenChannels.SetDefault();
            collapsed.SetDefault();
        }

        private static bool isChat(Channel channel) => channel.Type is ChannelType.Public or ChannelType.PM or ChannelType.Spectator;

        private HashSet<string> hiddenNames => hiddenChannels.Value.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);

        private void hideTab(Channel channel)
        {
            var hidden = hiddenNames;
            hidden.Add(Uri.EscapeDataString(channel.Name));
            hiddenChannels.Value = string.Join(',', hidden);
        }

        private void showTab(Channel channel)
        {
            if (channelManager == null)
                return;

            if (!joinedChannels.Contains(channel))
            {
                if (channel.Type != ChannelType.Public || !channelManager.AvailableChannels.Contains(channel))
                    return;

                channel = channelManager.JoinChannel(channel);
            }

            var hidden = hiddenNames;
            if (hidden.Remove(Uri.EscapeDataString(channel.Name)))
                hiddenChannels.Value = string.Join(',', hidden);
            else if (!channelTabs.ContainsKey(channel))
                refreshTabs();

            collapsed.Value = false;
            chooseChannel(channel);
        }

        /// <summary>
        /// Shows a channel the user picked, ready to type in it.
        /// </summary>
        private void chooseChannel(Channel channel)
        {
            selectChannel(channel);
            // The click takes the focus away from the box, and the keys would then go to the menu's shortcuts.
            textBox.TakeFocus();
        }

        private void refreshTabs()
        {
            var hidden = hiddenNames;
            var ordered = joinedChannels
                          .Where(c => isChat(c) && !hidden.Contains(Uri.EscapeDataString(c.Name)))
                          .OrderBy(c => c.Name == CHANNEL_NAME && c.Type == ChannelType.Public ? 0 : c.Type == ChannelType.PM ? 2 : 1)
                          .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                          .ToList();

            // Unsubscribe removed channels.
            var removed = messageHandlers.Keys.Except(ordered).ToList();

            foreach (var ch in removed)
            {
                ch.NewMessagesArrived -= messageHandlers[ch];
                messageHandlers.Remove(ch);
                unreadCounts.Remove(ch);

                if (channelTabs.Remove(ch, out var tab))
                    channelTabFlow.Remove(tab, true);
            }

            // Subscribe and add tabs for newly joined channels.
            foreach (var ch in ordered)
            {
                if (!messageHandlers.ContainsKey(ch))
                {
                    Action<IEnumerable<Message>> handler = msgs => onChannelMessages(ch, msgs);
                    messageHandlers[ch] = handler;
                    ch.NewMessagesArrived += handler;
                }

                if (!channelTabs.ContainsKey(ch))
                {
                    var tab = new ChannelTab(this, ch);
                    channelTabs[ch] = tab;
                    channelTabFlow.Add(tab);
                }
            }

            // Keep tab ordering consistent.
            for (int i = 0; i < ordered.Count; i++)
                channelTabFlow.SetLayoutPosition(channelTabs[ordered[i]], i);

            // Pick active channel: keep current if still joined, else pinned, else #general, else first.
            Channel? target = activeChannel != null && ordered.Contains(activeChannel)
                ? activeChannel
                : ordered.FirstOrDefault(c => c.Name == pinnedChannelName.Value)
                  ?? ordered.FirstOrDefault(c => c.Name == CHANNEL_NAME && c.Type == ChannelType.Public)
                  ?? ordered.FirstOrDefault();

            selectChannel(target, markRead: false, savePin: false);
        }

        private void onChannelMessages(Channel channel, IEnumerable<Message> messages) => Schedule(() =>
        {
            int count = messages.Count(m => m is not LocalMessage);
            if (count <= 0)
                return;

            if (channel != activeChannel || collapsed.Value)
            {
                unreadCounts[channel] = unreadCounts.GetValueOrDefault(channel) + count;
                if (channelTabs.TryGetValue(channel, out var tab))
                    tab.SetUnread(unreadCounts[channel]);
                updateCollapsedUnread();
            }
        });

        private void selectChannel(Channel? channel, bool markRead = true, bool savePin = true)
        {
            if (activeChannel != channel)
            {
                if (activeChannel != null)
                {
                    textBox.Current.UnbindFrom(activeChannel.TextBoxMessage);
                    if (channelTabs.TryGetValue(activeChannel, out var oldTab))
                        oldTab.SetActive(false);
                }

                activeChannel = channel;
                messageFeed.SetChannel(channel);

                if (channel != null)
                {
                    textBox.Current.BindTo(channel.TextBoxMessage);
                    if (channelTabs.TryGetValue(channel, out var newTab))
                        newTab.SetActive(true);
                }
            }

            updateHeader();
            inputContainer.Alpha = channel == null ? 0 : 1;
            updateSubBars();

            if (channel != null)
            {
                if (savePin)
                    pinnedChannelName.Value = channel.Name;

                ScheduleAfterChildren(() =>
                {
                    if (channel == activeChannel && channelTabs.TryGetValue(channel, out var tab) && tabScroll.IsPresent)
                        tabScroll.ScrollIntoView(tab);
                });

                if (markRead)
                    markActiveChannelRead();
            }

            updateCardVisibility();
        }

        private void updateHeader()
        {
            if (activeChannel == null)
            {
                headerText.Text = "CHAT";
                userCountPill.Alpha = 0;
                return;
            }

            headerText.Text = activeChannel.Name.ToUpperInvariant();

            if (activeChannel.ActiveUserCount is long users && users > 0)
            {
                userCountText.Text = users.ToString();
                userCountPill.Alpha = 1;
            }
            else
            {
                userCountPill.Alpha = 0;
            }
        }

        private void markActiveChannelRead()
        {
            if (activeChannel == null)
                return;

            unreadCounts.Remove(activeChannel);
            if (channelTabs.TryGetValue(activeChannel, out var tab))
                tab.SetUnread(0);

            updateCollapsedUnread();
            channelManager?.MarkChannelAsRead(activeChannel);
        }

        private void updateCollapsedUnread()
        {
            int total = collapsed.Value ? unreadCounts.Values.Sum() : 0;

            if (total > 0)
            {
                collapsedUnreadText.Text = total > 99 ? @"99+" : total.ToString();
                collapsedUnreadPill.Alpha = 1;
            }
            else
            {
                collapsedUnreadPill.Alpha = 0;
            }
        }

        private void onCommit(TextBox sender, bool newText)
        {
            string text = textBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(text) || activeChannel == null)
                return;

            sendText(text);
            textBox.Text = string.Empty;
        }

        private void sendQuickCommand(string command)
        {
            if (activeChannel == null)
                return;

            sendText(command);
        }

        private void sendText(string text)
        {
            if (activeChannel == null || channelManager == null)
                return;

            if (text[0] == '/')
                channelManager.PostCommand(text.Substring(1), activeChannel);
            else
                channelManager.PostMessage(text, target: activeChannel);

            markActiveChannelRead();
        }

        private void openChat()
        {
            if (channelManager != null && activeChannel != null)
                channelManager.CurrentChannel.Value = activeChannel;

            chatOverlay?.Show();
        }

        protected override void PopIn() => this.FadeIn(pop_duration, Easing.OutQuint);

        protected override void PopOut() => this.FadeOut(pop_duration, Easing.OutQuint);

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            foreach (var pair in messageHandlers)
                pair.Key.NewMessagesArrived -= pair.Value;

            messageHandlers.Clear();
        }

        /// <summary>
        /// One of the places the card can be resized from: its left edge, its top edge, or the corner between them.
        /// The card sits in the bottom right corner of the menu, so it grows up and to the left.
        /// </summary>
        internal partial class ResizeHandle : CompositeDrawable, IHasTooltip
        {
            private const float edge_thickness = 8;
            private const float corner_size = 26;

            private readonly MenuChatCard owner;
            private readonly Axes axes;
            private readonly Container<Box> marks;

            private Vector2 startSize;

            // Only on the corner: along the edges it would get in the way of the header.
            public LocalisableString TooltipText => axes == Axes.Both ? ScosuMenuStrings.MenuChatResize : default;

            public ResizeHandle(MenuChatCard owner, Axes axes)
            {
                this.owner = owner;
                this.axes = axes;

                switch (axes)
                {
                    case Axes.X:
                        RelativeSizeAxes = Axes.Y;
                        Width = edge_thickness;
                        break;

                    case Axes.Y:
                        RelativeSizeAxes = Axes.X;
                        Height = edge_thickness;
                        break;

                    default:
                        Size = new Vector2(corner_size);
                        break;
                }

                InternalChild = marks = new Container<Box> { RelativeSizeAxes = Axes.Both };

                if (axes == Axes.Both)
                {
                    // The grip: three lines across the corner.
                    for (int i = 0; i < 3; i++)
                    {
                        marks.Add(new Box
                        {
                            Size = new Vector2(6 + i * 5, 1.5f),
                            Position = new Vector2(5 + i * 1.75f),
                            Rotation = -45,
                            Origin = Anchor.Centre,
                        });
                    }
                }
                else
                {
                    marks.Add(new Box
                    {
                        RelativeSizeAxes = axes == Axes.X ? Axes.Y : Axes.X,
                        Width = axes == Axes.X ? 3 : 1,
                        Height = axes == Axes.X ? 1 : 3,
                    });
                }

                updateColour(0);
            }

            public void ApplyTheme() => updateColour(0);

            private void updateColour(double duration = 120)
            {
                bool lit = IsHovered || IsDragged;
                // The edges only show under the cursor.
                var idle = Color4.White.Opacity(axes == Axes.Both ? 0.4f : 0);

                foreach (var mark in marks)
                    mark.FadeColour(lit ? ScosuMenuStyle.VIOLET : idle, duration);
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateColour();
                return true;
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateColour();
                base.OnHoverLost(e);
            }

            protected override bool OnDragStart(DragStartEvent e)
            {
                if (e.Button != MouseButton.Left)
                    return false;

                startSize = owner.content.Size;
                return true;
            }

            protected override void OnDrag(DragEvent e)
            {
                base.OnDrag(e);

                // From where the drag started rather than from the last move: the card follows the cursor exactly, however slowly it goes.
                Vector2 moved = owner.Parent!.ToLocalSpace(e.ScreenSpaceMousePosition) - owner.Parent!.ToLocalSpace(e.ScreenSpaceMouseDownPosition);

                if (axes.HasFlag(Axes.X))
                    owner.cardWidth.Value = Math.Clamp(startSize.X - moved.X, MIN_WIDTH, owner.availableSize.X);
                if (axes.HasFlag(Axes.Y))
                    owner.cardHeight.Value = Math.Clamp(startSize.Y - moved.Y, MIN_HEIGHT, owner.availableSize.Y);
            }

            protected override void OnDragEnd(DragEndEvent e)
            {
                updateColour();
                base.OnDragEnd(e);
            }
        }

        private partial class ChannelTab : OsuClickableContainer, IHasContextMenu
        {
            private readonly MenuChatCard owner;
            private readonly Channel channel;

            public MenuItem[] ContextMenuItems => new[]
            {
                new OsuMenuItem("Open in full chat", MenuItemType.Highlighted, () =>
                {
                    owner.selectChannel(channel);
                    owner.openChat();
                }),
                new OsuMenuItem("Hide tab", MenuItemType.Standard, () => owner.hideTab(channel)),
                new OsuMenuItem("Hide other tabs", MenuItemType.Standard, () =>
                {
                    var hidden = owner.hiddenNames;
                    hidden.UnionWith(owner.channelTabs.Keys.Where(c => c != channel).Select(c => Uri.EscapeDataString(c.Name)));
                    owner.hiddenChannels.Value = string.Join(',', hidden);
                }),
                new OsuMenuItem(channel.Type == ChannelType.PM ? "Close conversation" : "Leave channel", MenuItemType.Destructive,
                    () => owner.channelManager?.LeaveChannel(channel)),
            }.SkipLast(channel.Type == ChannelType.Spectator ? 1 : 0).ToArray<MenuItem>(); // It closes when the watching ends.

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                switch (e.Button)
                {
                    case MouseButton.Middle:
                        owner.hideTab(channel);
                        return true;

                    case MouseButton.Right:
                        // The menu opens at the pointer, which can still count as over the tab: a tooltip would cover the menu.
                        setTooltips(false);
                        break;
                }

                return base.OnMouseDown(e);
            }

            private void setTooltips(bool shown)
            {
                TooltipText = shown ? channel.Topic : string.Empty;
                closeButton.TooltipText = shown ? "Hide tab • Restore with +" : string.Empty;
            }

            private readonly Box background;
            private readonly OsuSpriteText nameText;
            private readonly Container unreadBadge;
            private readonly IconButton closeButton;
            private readonly OsuSpriteText unreadText;
            private readonly Box indicator;

            private bool active;
            private int unread;

            public ChannelTab(MenuChatCard owner, Channel channel)
            {
                AutoSizeAxes = Axes.X;
                Height = 20;
                Masking = true;
                CornerRadius = 5;
                this.owner = owner;
                this.channel = channel;
                Action = () => owner.chooseChannel(channel);

                Child = new Container
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Children = new Drawable[]
                    {
                        background = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = Color4.Transparent,
                        },
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(4, 0),
                            Padding = new MarginPadding { Horizontal = 7 },
                            Children = new Drawable[]
                            {
                                nameText = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = channel.Name,
                                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                                    Colour = ScosuMenuStyle.TEXT_DIM,
                                },
                                unreadBadge = new Container
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Masking = true,
                                    CornerRadius = 5,
                                    Alpha = 0,
                                    Children = new Drawable[]
                                    {
                                        new Box
                                        {
                                            RelativeSizeAxes = Axes.Both,
                                            Colour = ScosuMenuStyle.VIOLET_DEEP,
                                        },
                                        unreadText = new OsuSpriteText
                                        {
                                            Margin = new MarginPadding { Horizontal = 4, Vertical = 0.5f },
                                            Font = OsuFont.GetFont(size: 9.5f, weight: FontWeight.Bold),
                                            Colour = Color4.White,
                                        },
                                    },
                                },
                                closeButton = new IconButton
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(15),
                                    Icon = FontAwesome.Solid.Times,
                                    IconScale = new Vector2(0.65f),
                                    IconColour = ScosuMenuStyle.TEXT_DIM,
                                    IconHoverColour = Color4.White,
                                    Action = () => owner.hideTab(channel),
                                },
                            },
                        },
                        indicator = new Box
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            RelativeSizeAxes = Axes.X,
                            Height = 2,
                            Alpha = 0,
                            Colour = ScosuMenuStyle.VIOLET,
                        },
                    },
                };

                setTooltips(true);
            }

            public void SetActive(bool value)
            {
                active = value;
                ApplyTheme();
            }

            public void SetUnread(int count)
            {
                unread = count;
                if (count > 0)
                {
                    unreadText.Text = count > 99 ? @"99+" : count.ToString();
                    unreadBadge.FadeIn(120);
                }
                else
                {
                    unreadBadge.FadeOut(120);
                }
            }

            public void ApplyTheme()
            {
                indicator.Colour = ScosuMenuStyle.VIOLET;
                unreadBadge.Children.OfType<Box>().First().Colour = ScosuMenuStyle.VIOLET_DEEP;
                background.FadeColour(active ? ScosuMenuStyle.FILL : IsHovered ? Color4.White.Opacity(0.05f) : Color4.Transparent, 120);
                nameText.FadeColour(active ? Color4.White : IsHovered ? Color4.White.Opacity(0.9f) : ScosuMenuStyle.TEXT_DIM, 120);
                indicator.FadeTo(active ? 1 : 0, 120);
            }

            protected override bool OnHover(HoverEvent e)
            {
                ApplyTheme();
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                setTooltips(true);
                ApplyTheme();
                base.OnHoverLost(e);
            }
        }

        private partial class QuickCommandChip : OsuClickableContainer
        {
            private readonly Box background;
            private readonly OsuSpriteText label;

            public QuickCommandChip(string text, Action action)
            {
                AutoSizeAxes = Axes.X;
                RelativeSizeAxes = Axes.Y;
                Masking = true;
                CornerRadius = 5;
                Action = action;

                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ScosuMenuStyle.FILL,
                    },
                    label = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Margin = new MarginPadding { Horizontal = 7 },
                        Text = text,
                        Font = OsuFont.GetFont(size: 10.5f, weight: FontWeight.SemiBold),
                        Colour = ScosuMenuStyle.VIOLET_INK,
                    },
                };
            }

            public void ApplyTheme()
            {
                label.Colour = IsHovered ? Color4.White : ScosuMenuStyle.VIOLET_INK;
                background.FadeColour(IsHovered ? ScosuMenuStyle.VIOLET_DEEP.Opacity(0.65f) : ScosuMenuStyle.FILL, 120);
            }

            protected override bool OnHover(HoverEvent e)
            {
                ApplyTheme();
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                ApplyTheme();
                base.OnHoverLost(e);
            }
        }

        private partial class ToggleChip : OsuClickableContainer
        {
            private readonly Bindable<bool> bindable;
            private readonly Box background;
            private readonly OsuSpriteText label;

            public ToggleChip(LocalisableString text, Bindable<bool> bindable)
            {
                this.bindable = bindable;
                AutoSizeAxes = Axes.Both;
                Masking = true;
                CornerRadius = 5;
                BorderThickness = 1;
                Action = () => bindable.Value = !bindable.Value;

                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    label = new OsuSpriteText
                    {
                        Margin = new MarginPadding { Horizontal = 8, Vertical = 4 },
                        Text = text,
                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                    },
                };

                bindable.BindValueChanged(_ => ApplyTheme(), true);
            }

            public void ApplyTheme()
            {
                bool on = bindable.Value;
                BorderColour = on ? ScosuMenuStyle.VIOLET.Opacity(0.75f) : Color4.White.Opacity(0.12f);
                background.FadeColour(on ? ScosuMenuStyle.VIOLET_DEEP.Opacity(0.45f) : ScosuMenuStyle.FILL, 120);
                label.FadeColour(on ? Color4.White : ScosuMenuStyle.TEXT_DIM, 120);
            }
        }

        private partial class PresetChip : OsuClickableContainer
        {
            public readonly float PresetWidth;
            public readonly float PresetHeight;

            private readonly Box background;
            private readonly OsuSpriteText label;
            private bool active;

            public PresetChip(string text, float width, float height, Action action)
            {
                PresetWidth = width;
                PresetHeight = height;
                AutoSizeAxes = Axes.Both;
                Masking = true;
                CornerRadius = 5;
                BorderThickness = 1;
                Action = action;
                TooltipText = $"{width:0}×{height:0}";

                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    label = new OsuSpriteText
                    {
                        Margin = new MarginPadding { Horizontal = 8, Vertical = 4 },
                        Text = text,
                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                    },
                };

                ApplyTheme();
            }

            public void SetActive(bool value)
            {
                active = value;
                ApplyTheme();
            }

            public void ApplyTheme()
            {
                BorderColour = active ? ScosuMenuStyle.VIOLET : Color4.White.Opacity(0.12f);
                background.FadeColour(active ? ScosuMenuStyle.VIOLET_DEEP.Opacity(0.5f) : ScosuMenuStyle.FILL, 120);
                label.FadeColour(active ? Color4.White : ScosuMenuStyle.TEXT_DIM, 120);
            }
        }

        private partial class ActionChip : OsuClickableContainer
        {
            public ActionChip(LocalisableString text, Action action, bool danger = false)
            {
                AutoSizeAxes = Axes.Both;
                Masking = true;
                CornerRadius = 5;
                BorderThickness = 1;
                BorderColour = danger ? Color4Extensions.FromHex(@"e07a7a").Opacity(0.45f) : Color4.White.Opacity(0.14f);
                Action = action;

                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = danger ? Color4Extensions.FromHex(@"4a2626").Opacity(0.8f) : ScosuMenuStyle.FILL,
                    },
                    new OsuSpriteText
                    {
                        Margin = new MarginPadding { Horizontal = 9, Vertical = 4 },
                        Text = text,
                        Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                        Colour = danger ? Color4Extensions.FromHex(@"ffd6d6") : Color4.White,
                    },
                };
            }
        }

        private partial class MenuChatTextBox : HistoryTextBox
        {
            public Action? Focused;

            private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

            protected override FontUsage Font => OsuFont.Inter.With(size: FontSize);

            public MenuChatTextBox()
            {
                // The usual one is too thick for a box this small.
                DrawBorder = false;
                BorderThickness = 1;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                // The base class sets its own colours again whenever the accent changes.
                accentHue.BindValueChanged(_ =>
                {
                    BackgroundUnfocused = Color4.Black.Opacity(0.42f);
                    BackgroundFocused = Color4.Black.Opacity(0.68f);
                    // Sent messages show up in the chat: no need for the box to flash.
                    BackgroundCommit = BackgroundUnfocused;
                    updateBorder();
                }, true);
            }

            private void updateBorder() => BorderColour = HasFocus ? ScosuMenuStyle.VIOLET : Color4.White.Opacity(0.09f);

            protected override bool OnKeyDown(KeyDownEvent e)
            {
                switch (e.Key)
                {
                    case Key.Up:
                    case Key.Down:
                        return false;

                    case Key.Enter:
                        if (string.IsNullOrEmpty(Text))
                            return false;

                        break;
                }

                return base.OnKeyDown(e);
            }

            protected override void OnFocus(FocusEvent e)
            {
                base.OnFocus(e);
                updateBorder();
                Focused?.Invoke();
            }

            protected override void OnFocusLost(FocusLostEvent e)
            {
                base.OnFocusLost(e);
                updateBorder();
            }
        }

        private partial class MenuMessageFeed : CompositeDrawable
        {
            private const int max_visible_messages = 150;

            [Resolved]
            private IAPIProvider? api { get; set; }

            private readonly IBindable<float> fontSize;
            private readonly IBindable<bool> showTimestamps;
            private readonly IBindable<bool> compactLayout;
            private readonly IBindable<bool> prefer24Hour;

            private readonly ChannelScrollContainer scroll;
            private readonly FillFlowContainer<MenuChatLine> flow;

            /// <summary>
            /// The lines from top to bottom.
            /// </summary>
            private readonly List<MenuChatLine> lines = new List<MenuChatLine>();

            private readonly OsuSpriteText emptyState;
            private readonly OsuClickableContainer jumpToBottom;

            private Channel? channel;
            private bool jumpToBottomShown;

            public MenuMessageFeed(Bindable<float> fontSize, Bindable<bool> showTimestamps, Bindable<bool> compactLayout, Bindable<bool> prefer24Hour)
            {
                this.fontSize = fontSize.GetBoundCopy();
                this.showTimestamps = showTimestamps.GetBoundCopy();
                this.compactLayout = compactLayout.GetBoundCopy();
                this.prefer24Hour = prefer24Hour.GetBoundCopy();

                InternalChildren = new Drawable[]
                {
                    scroll = new ChannelScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ScrollbarOverlapsContent = false,
                        Padding = new MarginPadding { Top = 4, Bottom = 2, Left = 6, Right = 4 },
                        Child = flow = new FillFlowContainer<MenuChatLine>
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 2),
                        },
                    },
                    emptyState = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = "Choose a chat with +",
                        Font = OsuFont.GetFont(size: 11.5f, weight: FontWeight.Regular),
                        Colour = Color4.White.Opacity(0.45f),
                    },
                    jumpToBottom = new OsuClickableContainer
                    {
                        Anchor = Anchor.BottomCentre,
                        Origin = Anchor.BottomCentre,
                        Margin = new MarginPadding { Bottom = 6 },
                        AutoSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 10,
                        Alpha = 0,
                        Action = () => scroll.ScrollToEnd(),
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ScosuMenuStyle.VIOLET_DEEP.Opacity(0.92f),
                            },
                            new OsuSpriteText
                            {
                                Margin = new MarginPadding { Horizontal = 10, Vertical = 3 },
                                Text = @"↓ Latest",
                                Font = OsuFont.GetFont(size: 10.5f, weight: FontWeight.SemiBold),
                                Colour = Color4.White,
                            },
                        },
                    },
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                fontSize.BindValueChanged(_ => rebuildLines());
                showTimestamps.BindValueChanged(_ => rebuildLines());
                compactLayout.BindValueChanged(_ => rebuildLines());
                prefer24Hour.BindValueChanged(_ => rebuildLines());
            }

            public void ApplyTheme()
            {
                jumpToBottom.Children.OfType<Box>().First().Colour = ScosuMenuStyle.VIOLET_DEEP.Opacity(0.92f);
                rebuildLines();
            }

            public void SetChannel(Channel? newChannel)
            {
                if (channel != null)
                {
                    channel.NewMessagesArrived -= onNewMessages;
                    channel.MessageRemoved -= onMessageRemoved;
                    channel.PendingMessageResolved -= onPendingResolved;
                }

                channel = newChannel;
                emptyState.Text = channel == null ? "Choose a chat with +" : ScosuMenuStrings.MenuChatEmpty;

                if (channel != null)
                {
                    channel.NewMessagesArrived += onNewMessages;
                    channel.MessageRemoved += onMessageRemoved;
                    channel.PendingMessageResolved += onPendingResolved;
                }

                rebuildLines();
            }

            protected override void Update()
            {
                base.Update();

                if (jumpToBottomShown && scroll.IsScrolledToEnd())
                    showJumpToBottom(false);
            }

            private void showJumpToBottom(bool show)
            {
                if (jumpToBottomShown == show)
                    return;

                jumpToBottomShown = show;
                jumpToBottom.FadeTo(show ? 1 : 0, 120);
            }

            private void rebuildLines()
            {
                flow.Clear();
                lines.Clear();
                showJumpToBottom(false);

                if (channel == null || channel.Messages.Count == 0)
                {
                    emptyState.FadeIn(120);
                    return;
                }

                emptyState.FadeOut(120);

                var messages = channel.Messages.Skip(Math.Max(0, channel.Messages.Count - max_visible_messages));
                foreach (var message in messages)
                    addLine(message);

                applyOrder();
                ScheduleAfterChildren(() => scroll.ScrollToEnd(false));
            }

            private void onNewMessages(IEnumerable<Message> messages)
            {
                var source = channel;

                Schedule(() =>
                {
                    // Another chat may have been opened in the meantime.
                    if (channel == null || channel != source)
                        return;

                    bool followed = scroll.IsScrolledToEnd();
                    emptyState.FadeOut(120);

                    foreach (var msg in messages)
                        addLine(msg);

                    while (lines.Count > max_visible_messages)
                    {
                        // Keeps the rest where it is on the screen.
                        scroll.OffsetScrollPosition(-(lines[0].DrawHeight + flow.Spacing.Y));
                        removeLine(lines[0]);
                    }

                    applyOrder();

                    // The scroll container follows new messages by itself when it was at the end.
                    if (messages.Any(m => m is LocalMessage))
                        scroll.ScrollToEnd();
                    else if (!followed)
                        showJumpToBottom(true);
                });
            }

            private void onMessageRemoved(Message message) => Schedule(() =>
            {
                var line = findLine(message);
                if (line != null)
                    removeLine(line);

                if (lines.Count == 0)
                    emptyState.FadeIn(120);
            });

            private void onPendingResolved(LocalEchoMessage echo, Message final) => Schedule(() =>
            {
                var line = findLine(echo);
                if (line == null)
                    return;

                removeLine(line);
                addLine(final);
                applyOrder();
            });

            private MenuChatLine? findLine(Message message) => lines.Find(l => l.Message.Equals(message));

            private void removeLine(MenuChatLine line)
            {
                lines.Remove(line);
                flow.Remove(line, true);
            }

            /// <summary>
            /// Adds a message at its place: in the order the server received them, with the ones it has yet to confirm at the end.
            /// Times can't be used for this, as the clocks of the player and the server may differ.
            /// </summary>
            private void addLine(Message message)
            {
                if (findLine(message) != null)
                    return;

                int index = lines.Count;

                if (message is not LocalMessage)
                {
                    int newer = lines.FindIndex(l => l.Message is LocalEchoMessage || l.Message.Id > message.Id);
                    if (newer >= 0)
                        index = newer;
                }

                var line = createLine(message);
                lines.Insert(index, line);
                flow.Add(line);
            }

            private void applyOrder()
            {
                for (int i = 0; i < lines.Count; i++)
                    flow.SetLayoutPosition(lines[i], i);
            }

            private MenuChatLine createLine(Message message)
            {
                string? localUsername = api?.LocalUser.Value?.Username;
                bool isMention = !string.IsNullOrEmpty(localUsername)
                                 && message is not LocalMessage
                                 && !string.Equals(message.Sender?.Username, localUsername, StringComparison.OrdinalIgnoreCase)
                                 && (message.Content?.Contains(localUsername, StringComparison.OrdinalIgnoreCase) ?? false);

                return new MenuChatLine(message, fontSize.Value, showTimestamps.Value, compactLayout.Value, prefer24Hour.Value, isMention);
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);

                if (channel != null)
                {
                    channel.NewMessagesArrived -= onNewMessages;
                    channel.MessageRemoved -= onMessageRemoved;
                    channel.PendingMessageResolved -= onPendingResolved;
                }
            }
        }

        internal partial class MenuChatLine : CompositeDrawable
        {
            public readonly Message Message;

            public MenuChatLine(Message message, float fontSize, bool showTimestamp, bool compact, bool use24Hour, bool isMention)
            {
                Message = MessageFormatter.FormatMessage(message);

                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;
                Masking = true;
                CornerRadius = 4;

                Color4 senderColour = getSenderColour(Message);
                string timestamp = Message.Timestamp.ToLocalTime().ToString(use24Hour ? @"HH:mm" : @"hh:mm tt");

                if (isMention)
                {
                    AddInternal(new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ScosuMenuStyle.VIOLET_DEEP.Opacity(0.24f),
                    });
                }

                var columns = new List<Dimension>();
                var cells = new List<Drawable>();

                if (showTimestamp)
                {
                    columns.Add(new Dimension(GridSizeMode.AutoSize));
                    cells.Add(new OsuSpriteText
                    {
                        Text = timestamp,
                        Font = OsuFont.GetFont(size: Math.Max(9.5f, fontSize - 2), weight: FontWeight.SemiBold, fixedWidth: true),
                        Colour = Color4.White.Opacity(0.42f),
                        Margin = new MarginPadding { Right = 6, Top = 1 },
                    });
                }

                if (compact)
                {
                    var flow = new LinkFlowContainer(s =>
                    {
                        s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular);
                        s.Colour = Message is InfoMessage ? ScosuMenuStyle.TEXT_DIM : Color4.White.Opacity(0.92f);
                    })
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                    };

                    if (Message is InfoMessage)
                    {
                        flow.AddLinks(Message.DisplayContent, Message.Links, s =>
                        {
                            s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular, italics: true);
                            s.Colour = ScosuMenuStyle.TEXT_DIM;
                        });
                    }
                    else
                    {
                        flow.AddUserLink(Message.Sender, s =>
                        {
                            s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Bold);
                            s.Colour = senderColour;
                        });

                        flow.AddText(Message.IsAction ? @" " : @": ", s =>
                        {
                            s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular);
                            s.Colour = Color4.White.Opacity(0.5f);
                        });

                        flow.AddLinks(Message.DisplayContent, Message.Links, s =>
                        {
                            s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular, italics: Message.IsAction);
                            s.Colour = Message is LocalEchoMessage ? Color4.White.Opacity(0.55f) : Color4.White.Opacity(0.92f);
                        });
                    }

                    columns.Add(new Dimension());
                    cells.Add(flow);
                }
                else
                {
                    var contentFlow = new LinkFlowContainer(s =>
                    {
                        s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular);
                        s.Colour = Message is InfoMessage ? ScosuMenuStyle.TEXT_DIM : Color4.White.Opacity(0.92f);
                    })
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                    };

                    if (Message is InfoMessage)
                    {
                        contentFlow.AddLinks(Message.DisplayContent, Message.Links, s =>
                        {
                            s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular, italics: true);
                            s.Colour = ScosuMenuStyle.TEXT_DIM;
                        });
                    }
                    else
                    {
                        contentFlow.AddLinks(Message.DisplayContent, Message.Links, s =>
                        {
                            s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular, italics: Message.IsAction);
                            s.Colour = Message is LocalEchoMessage ? Color4.White.Opacity(0.55f) : Color4.White.Opacity(0.92f);
                        });
                    }

                    columns.Add(new Dimension(GridSizeMode.Absolute, 84));
                    var userFlow = new LinkFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        TextAnchor = Anchor.TopRight,
                        Padding = new MarginPadding { Right = 6 },
                    };

                    if (Message is not InfoMessage)
                    {
                        userFlow.AddUserLink(Message.Sender, s =>
                        {
                            s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Bold);
                            s.Colour = senderColour;
                        });
                    }

                    cells.Add(userFlow);

                    columns.Add(new Dimension());
                    cells.Add(contentFlow);
                }

                AddInternal(new GridContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = 5, Vertical = 2 },
                    RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                    ColumnDimensions = columns.ToArray(),
                    Content = new[] { cells.ToArray() },
                });
            }

            private static Color4 getSenderColour(Message message)
            {
                if (!string.IsNullOrEmpty(message.Sender?.Colour))
                {
                    try
                    {
                        return Colour4.FromHex(message.Sender.Colour);
                    }
                    catch
                    {
                    }
                }

                if (message.Sender?.ProfileHue != null)
                    return Colour4.FromHSL(message.Sender.ProfileHue.Value / 360f, 0.9f, 0.72f);

                if (message.Sender?.IsBot == true)
                    return ScosuMenuStyle.ICE;

                return ScosuMenuStyle.VIOLET_INK;
            }
        }
    }
}
