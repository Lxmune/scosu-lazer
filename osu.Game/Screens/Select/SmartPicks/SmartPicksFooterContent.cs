// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.SmartPicks
{
    public partial class SmartPicksFooterContent : VisibilityContainer
    {
        private static readonly Color4 mint_colour = Color4Extensions.FromHex(@"81f5d0");
        private static readonly Color4 ink_colour = Color4Extensions.FromHex(@"151222");
        private static readonly Color4 fade_colour = Color4Extensions.FromHex(@"c3bdd5");

        private const float fps_counter_clearance = 108;

        private readonly SmartPicksOverlay overlay;
        private readonly IBindable<bool> hasSelection = new BindableBool();
        private readonly IBindable<SmartPickMapState> selectedMap = new Bindable<SmartPickMapState>();
        private readonly IBindable<bool> canRefresh = new BindableBool();

        private OsuSpriteText hintText = null!;
        private SelectMapButton selectButton = null!;
        private RefreshButton refreshButton = null!;

        public SmartPicksFooterContent(SmartPicksOverlay overlay)
        {
            this.overlay = overlay;
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new FillFlowContainer
            {
                Anchor = Anchor.BottomRight,
                Origin = Anchor.BottomRight,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Padding = new MarginPadding { Right = fps_counter_clearance },
                Spacing = new Vector2(14, 0),
                Children = new Drawable[]
                {
                    hintText = new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = ScosuSmartPicksStrings.KeyboardHintsDownload,
                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.Medium),
                        Colour = fade_colour,
                    },
                    refreshButton = new RefreshButton
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Action = () => overlay.Refresh(),
                    },
                    selectButton = new SelectMapButton
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Action = () => overlay.ConfirmSelected(),
                    }
                }
            };
        }

        protected override void Update()
        {
            base.Update();

            // Keep Refresh and Select map clear of both the left footer buttons and the bottom-right FPS counter on narrow screens.
            hintText.Alpha = DrawWidth >= 650 ? 1 : 0;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            hasSelection.BindTo(overlay.HasSelection);
            selectedMap.BindTo(overlay.SelectedMap);
            hasSelection.BindValueChanged(_ => updateSelectButton());
            selectedMap.BindValueChanged(_ => updateSelectButton(), true);

            canRefresh.BindTo(overlay.CanRefresh);
            canRefresh.BindValueChanged(v => refreshButton.Enabled.Value = v.NewValue, true);
        }

        private void updateSelectButton()
        {
            var state = selectedMap.Value;

            selectButton.Enabled.Value = hasSelection.Value && (state.IsInstalled || state.CanDownload);
            selectButton.SetContent(state.Download switch
            {
                _ when !hasSelection.Value || state.IsInstalled => ScosuSmartPicksStrings.SelectMap,
                SmartPickDownloadState.Downloading => ScosuSmartPicksStrings.Downloading(SmartPicksFormatting.FormatPercent(state.Progress)),
                SmartPickDownloadState.Queued => ScosuSmartPicksStrings.Queued,
                SmartPickDownloadState.Importing => ScosuSmartPicksStrings.Importing,
                _ => ScosuSmartPicksStrings.Download,
            }, !hasSelection.Value || state.IsInstalled ? FontAwesome.Solid.ChevronRight : FontAwesome.Solid.Download);
        }

        protected override void PopIn()
        {
            this.MoveToY(0, 300, Easing.OutQuint)
                .FadeIn(300, Easing.OutQuint);
        }

        protected override void PopOut()
        {
            this.MoveToY(100, 300, Easing.OutQuint)
                .FadeOut(300, Easing.OutQuint);
        }

        /// <summary>
        /// Loads the list again: quieter than <see cref="SelectMapButton"/>, which stays the main action.
        /// </summary>
        private partial class RefreshButton : OsuClickableContainer
        {
            private Box background = null!;
            private SpriteIcon icon = null!;

            public RefreshButton()
            {
                AutoSizeAxes = Axes.X;
                Height = 42;
                TooltipText = ScosuSmartPicksStrings.RefreshTooltip;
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
                    BorderThickness = 1.5f,
                    BorderColour = mint_colour.Opacity(0.6f),
                    Children = new Drawable[]
                    {
                        background = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = mint_colour.Opacity(0.08f),
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Shear = -OsuGame.SHEAR,
                            Padding = new MarginPadding { Horizontal = 22 },
                            Spacing = new Vector2(10, 0),
                            Children = new Drawable[]
                            {
                                icon = new SpriteIcon
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(13),
                                    Icon = FontAwesome.Solid.SyncAlt,
                                    Colour = mint_colour,
                                },
                                new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Text = ScosuSmartPicksStrings.Refresh,
                                    Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                                    Colour = mint_colour,
                                },
                            }
                        }
                    }
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                Enabled.BindValueChanged(_ => updateState(false), true);
            }

            protected override bool OnClick(ClickEvent e)
            {
                if (Enabled.Value)
                    icon.RotateTo(0).RotateTo(360, 500, Easing.OutQuint);

                return base.OnClick(e);
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateState(true);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateState(true);
                base.OnHoverLost(e);
            }

            private void updateState(bool animate)
            {
                double duration = animate ? 120 : 0;

                this.FadeTo(Enabled.Value ? 1f : 0.45f, duration, Easing.OutQuint);
                background.FadeColour(mint_colour.Opacity(Enabled.Value && IsHovered ? 0.22f : 0.08f), duration, Easing.OutQuint);
            }
        }

        /// <summary>
        /// Plays the selected map, or downloads it first.
        /// </summary>
        private partial class SelectMapButton : OsuClickableContainer
        {
            private Box background = null!;
            private OsuSpriteText label = null!;
            private SpriteIcon icon = null!;

            public void SetContent(LocalisableString text, IconUsage usage)
            {
                label.Text = text;
                icon.Icon = usage;
            }

            public SelectMapButton()
            {
                AutoSizeAxes = Axes.X;
                Height = 42;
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
                            Colour = mint_colour,
                        },
                        new FillFlowContainer
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Shear = -OsuGame.SHEAR,
                            Padding = new MarginPadding { Horizontal = 26 },
                            Spacing = new Vector2(10, 0),
                            Children = new Drawable[]
                            {
                                label = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 16, weight: FontWeight.Bold),
                                    Colour = ink_colour,
                                },
                                icon = new SpriteIcon
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(12),
                                    Colour = ink_colour,
                                }
                            }
                        }
                    }
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                Enabled.BindValueChanged(_ => updateState(false), true);
            }

            protected override bool OnHover(HoverEvent e)
            {
                updateState(true);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                updateState(true);
                base.OnHoverLost(e);
            }

            private void updateState(bool animate)
            {
                double duration = animate ? 120 : 0;

                if (!Enabled.Value)
                {
                    background.FadeColour(mint_colour.Opacity(0.35f), duration, Easing.OutQuint);
                    this.FadeTo(0.55f, duration, Easing.OutQuint);
                    return;
                }

                this.FadeTo(1f, duration, Easing.OutQuint);
                background.FadeColour(IsHovered ? Color4.White : mint_colour, duration, Easing.OutQuint);
            }
        }
    }
}
