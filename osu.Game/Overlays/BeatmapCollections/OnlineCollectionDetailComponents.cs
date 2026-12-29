// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Globalization;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Effects;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// A small floating panel shown under a button of the detail view (a native, compact menu). Closed by clicking outside or Escape.
    /// </summary>
    public partial class OnlineCollectionDetailFlyout : Container
    {
        public readonly Drawable AnchorDrawable;

        protected override Container<Drawable> Content => content;

        private readonly FillFlowContainer content;

        public OnlineCollectionDetailFlyout(Drawable anchorDrawable, float width)
        {
            AnchorDrawable = anchorDrawable;

            Width = width;
            AutoSizeAxes = Axes.Y;
            Masking = true;
            CornerRadius = 8;
            EdgeEffect = new EdgeEffectParameters
            {
                Type = EdgeEffectType.Shadow,
                Colour = Color4.Black.Opacity(0.45f),
                Radius = 14,
                Offset = new Vector2(0, 3),
            };

            InternalChildren = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                content = new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(6),
                    Spacing = new Vector2(0, 2),
                },
            };
        }

        private readonly Box background;

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider)
        {
            background.Colour = colourProvider.Background3;
            BorderColour = colourProvider.Background1;
            BorderThickness = 1;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            this.FadeInFromZero(120, Easing.OutQuint);
            this.MoveToOffset(new Vector2(0, -4)).MoveToOffset(new Vector2(0, 4), 160, Easing.OutQuint);
        }

        // Swallow input so clicks inside the panel don't fall through to the click-outside catcher.
        protected override bool OnMouseDown(MouseDownEvent e) => true;
        protected override bool OnClick(ClickEvent e) => true;
        protected override bool OnHover(HoverEvent e) => true;
        protected override bool OnScroll(ScrollEvent e) => true;
    }

    /// <summary>
    /// One action in a <see cref="OnlineCollectionDetailFlyout"/>.
    /// </summary>
    public partial class OnlineCollectionFlyoutItem : OsuClickableContainer
    {
        public readonly LocalisableString Title;

        private readonly IconUsage icon;
        private readonly LocalisableString description;
        private readonly bool dangerous;

        private Box hover = null!;

        public OnlineCollectionFlyoutItem(IconUsage icon, LocalisableString title, LocalisableString description = default, bool dangerous = false)
        {
            this.icon = icon;
            Title = title;
            this.description = description;
            this.dangerous = dangerous;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Masking = true;
            CornerRadius = 5;
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider, OsuColour colours)
        {
            Color4 accent = dangerous ? colours.Red1 : colourProvider.Content1;

            var text = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Padding = new MarginPadding { Left = 30, Right = 8, Vertical = 7 },
                Spacing = new Vector2(0, 1),
                Child = new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = Title,
                    Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                    Colour = accent,
                },
            };

            if (!string.IsNullOrEmpty(description.ToString()))
            {
                text.Add(new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = description,
                    Font = OsuFont.GetFont(size: 12),
                    Colour = colourProvider.Content2,
                });
            }

            Children = new Drawable[]
            {
                hover = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.White,
                    Alpha = 0,
                },
                new SpriteIcon
                {
                    Position = new Vector2(10, 10),
                    Size = new Vector2(13),
                    Icon = icon,
                    Colour = accent,
                },
                text,
            };

            Enabled.BindValueChanged(e => this.FadeTo(e.NewValue ? 1 : 0.45f, 100), true);
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (Enabled.Value)
                hover.FadeTo(0.08f, 100);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hover.FadeOut(100);
            base.OnHoverLost(e);
        }
    }

    /// <summary>
    /// A heart and count. Toggles the viewer's favourite.
    /// </summary>
    public partial class OnlineCollectionFavouriteButton : OsuClickableContainer
    {
        public readonly BindableBool IsFavourite = new BindableBool();
        public readonly BindableInt FavouriteCount = new BindableInt();

        private SpriteIcon heart = null!;
        private OsuSpriteText countText = null!;
        private Box background = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public OnlineCollectionFavouriteButton()
        {
            AutoSizeAxes = Axes.X;
            Height = 26;
            Masking = true;
            CornerRadius = 13;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                background = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background3,
                },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(5, 0),
                    Padding = new MarginPadding { Horizontal = 10 },
                    Children = new Drawable[]
                    {
                        heart = new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(12),
                        },
                        countText = new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            IsFavourite.BindValueChanged(_ => updateState());
            FavouriteCount.BindValueChanged(_ => updateState());
            Enabled.BindValueChanged(_ => updateState(), true);
        }

        public override LocalisableString TooltipText => IsFavourite.Value ? OnlineCollectionDetailStrings.Unfavourite : OnlineCollectionDetailStrings.Favourite;

        private void updateState()
        {
            heart.Icon = IsFavourite.Value ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart;
            heart.Colour = IsFavourite.Value ? colours.Pink1 : colourProvider.Content1;
            countText.Text = FavouriteCount.Value.ToString(@"N0");
            countText.Colour = IsFavourite.Value ? colours.Pink1 : colourProvider.Content1;
            this.FadeTo(Enabled.Value ? 1 : 0.6f, 100);
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.FadeColour(colourProvider.Background2, 100);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.FadeColour(colourProvider.Background3, 100);
            base.OnHoverLost(e);
        }
    }

    /// <summary>
    /// A compact on/off pill (used for the "Installed only" filter).
    /// </summary>
    public partial class OnlineCollectionFilterToggle : OsuClickableContainer
    {
        public readonly BindableBool Current = new BindableBool();

        private readonly LocalisableString label;

        private Box background = null!;
        private SpriteIcon check = null!;
        private OsuSpriteText text = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public OnlineCollectionFilterToggle(LocalisableString label)
        {
            this.label = label;

            AutoSizeAxes = Axes.X;
            Height = 26;
            Masking = true;
            CornerRadius = 13;
            Action = () => Current.Toggle();
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Padding = new MarginPadding { Horizontal = 10 },
                    Children = new Drawable[]
                    {
                        check = new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(11),
                        },
                        text = new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = label,
                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Current.BindValueChanged(_ => updateState(), true);
            Enabled.BindValueChanged(_ => updateState(), true);
        }

        private void updateState()
        {
            bool on = Current.Value;

            background.Colour = on ? colourProvider.Colour3 : colourProvider.Background3;
            check.Icon = on ? FontAwesome.Solid.CheckSquare : FontAwesome.Regular.Square;
            check.Colour = text.Colour = on ? Color4.White : colourProvider.Content1;
            this.FadeTo(Enabled.Value ? 1 : 0.5f, 100);
        }
    }

    /// <summary>
    /// One of the detail view's tabs. Primary tabs are larger and carry an icon; the rest stay quiet.
    /// </summary>
    public partial class OnlineCollectionDetailTabButton : OsuClickableContainer
    {
        public readonly OnlineCollectionDetailTab Tab;
        public readonly bool Primary;

        private readonly IconUsage? icon;
        private LocalisableString label;

        private Box background = null!;
        private Box underline = null!;
        private OsuSpriteText text = null!;
        private SpriteIcon? sprite;

        public bool Active { get; private set; }

        public LocalisableString Text => label;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public OnlineCollectionDetailTabButton(OnlineCollectionDetailTab tab, LocalisableString label, IconUsage? icon = null)
        {
            Tab = tab;
            this.label = label;
            this.icon = icon;
            Primary = icon != null;

            AutoSizeAxes = Axes.X;
            Height = 30;
            Masking = true;
            CornerRadius = 5;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var content = new FillFlowContainer
            {
                AutoSizeAxes = Axes.X,
                RelativeSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(7, 0),
                Padding = new MarginPadding { Horizontal = Primary ? 14 : 8 },
            };

            if (icon != null)
            {
                content.Add(sprite = new SpriteIcon
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Size = new Vector2(13),
                    Icon = icon.Value,
                });
            }

            content.Add(text = new OsuSpriteText
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Text = label,
                Font = OsuFont.GetFont(size: Primary ? 15 : 12, weight: Primary ? FontWeight.Bold : FontWeight.SemiBold),
            });

            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                content,
                underline = new Box
                {
                    Anchor = Anchor.BottomCentre,
                    Origin = Anchor.BottomCentre,
                    RelativeSizeAxes = Axes.X,
                    Height = 2,
                    Colour = colourProvider.Highlight1,
                },
            };

            updateState();
        }

        public void SetText(LocalisableString newLabel)
        {
            label = newLabel;

            if (text != null)
                text.Text = newLabel;
        }

        public void SetActive(bool active)
        {
            Active = active;
            updateState();
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateState();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateState();
            base.OnHoverLost(e);
        }

        private void updateState()
        {
            if (background == null)
                return;

            background.Colour = Active && Primary ? colourProvider.Background3 : colourProvider.Background4;
            background.Alpha = Active && Primary ? 1 : IsHovered ? 0.8f : 0;
            underline.Alpha = Active ? 1 : 0;

            Color4 colour = Active || IsHovered ? Color4.White : Primary ? colourProvider.Content1 : colourProvider.Content2;
            text.Colour = colour;

            if (sprite != null)
                sprite.Colour = colour;
        }
    }

    /// <summary>
    /// Opens the maps filter drawer. Carries a count of the filters in force.
    /// </summary>
    public partial class OnlineCollectionFilterButton : OsuClickableContainer
    {
        private Box background = null!;
        private Container badge = null!;
        private OsuSpriteText badgeText = null!;

        public int ActiveCount { get; private set; }
        public bool Open { get; private set; }

        /// <summary>
        /// Whether the count of active filters is shown.
        /// </summary>
        public bool BadgeShown => ActiveCount > 0;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public OnlineCollectionFilterButton()
        {
            AutoSizeAxes = Axes.X;
            Height = 26;
            Masking = true;
            CornerRadius = 6;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            BorderColour = colourProvider.Highlight1;

            Children = new Drawable[]
            {
                background = new Box { RelativeSizeAxes = Axes.Both },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Padding = new MarginPadding { Horizontal = 10 },
                    Children = new Drawable[]
                    {
                        new SpriteIcon
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(11),
                            Icon = FontAwesome.Solid.Filter,
                            Colour = Color4.White,
                        },
                        new OsuSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = OnlineCollectionDetailStrings.Filters,
                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                            Colour = Color4.White,
                        },
                        badge = new CircularContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(16),
                            Masking = true,
                            Children = new Drawable[]
                            {
                                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Highlight1 },
                                badgeText = new OsuSpriteText
                                {
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                                    Colour = colourProvider.Background6,
                                },
                            },
                        },
                    },
                },
            };

            updateState();
        }

        public void SetState(int activeCount, bool open)
        {
            ActiveCount = activeCount;
            Open = open;
            updateState();
        }

        protected override bool OnHover(HoverEvent e)
        {
            updateState();
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            updateState();
            base.OnHoverLost(e);
        }

        private void updateState()
        {
            if (background == null)
                return;

            background.Colour = Open ? colourProvider.Colour3 : IsHovered ? colourProvider.Background1 : colourProvider.Background2;
            BorderThickness = ActiveCount > 0 ? 1.5f : 0;
            badge.Alpha = BadgeShown ? 1 : 0;
            badgeText.Text = ActiveCount.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Two options side by side, one of them picked. <see cref="Current"/> is <c>true</c> for the second.
    /// </summary>
    public partial class OnlineCollectionSegmentedToggle : CompositeDrawable
    {
        public readonly BindableBool Current = new BindableBool();

        private readonly CollectionPillButton first;
        private readonly CollectionPillButton second;

        public OnlineCollectionSegmentedToggle(LocalisableString firstLabel, LocalisableString secondLabel)
        {
            AutoSizeAxes = Axes.X;
            Height = 28;
            Masking = true;
            CornerRadius = 14;

            first = new CollectionPillButton(firstLabel) { Action = () => Current.Value = false };
            second = new CollectionPillButton(secondLabel) { Action = () => Current.Value = true };
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider)
        {
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background5 },
                new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Direction = FillDirection.Horizontal,
                    Padding = new MarginPadding { Horizontal = 3 },
                    Spacing = new Vector2(2, 0),
                    Children = new Drawable[] { first, second },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Current.BindValueChanged(e =>
            {
                first.SetActive(!e.NewValue);
                second.SetActive(e.NewValue);
            }, true);
        }
    }

    /// <summary>
    /// A small note with an icon: a state worth knowing that there is nothing to press for.
    /// </summary>
    public partial class OnlineCollectionNote : CompositeDrawable, IHasTooltip
    {
        private readonly IconUsage icon;

        public readonly LocalisableString Text;

        public LocalisableString TooltipText { get; }

        public OnlineCollectionNote(IconUsage icon, LocalisableString text, LocalisableString tooltip)
        {
            this.icon = icon;
            Text = text;
            TooltipText = tooltip;

            AutoSizeAxes = Axes.X;
            Height = 26;
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider)
        {
            InternalChild = new FillFlowContainer
            {
                AutoSizeAxes = Axes.X,
                RelativeSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(5, 0),
                Padding = new MarginPadding { Horizontal = 4 },
                Children = new Drawable[]
                {
                    new SpriteIcon
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Size = new Vector2(10),
                        Icon = icon,
                        Colour = colourProvider.Content2,
                    },
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = Text,
                        Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Content2,
                    },
                },
            };
        }
    }

    /// <summary>
    /// A read-only tag of the collection.
    /// </summary>
    public partial class OnlineCollectionTagChip : CompositeDrawable, IHasTooltip
    {
        private readonly string value;

        public LocalisableString TooltipText => OnlineCollectionDetailStrings.TagsAreAutomatic;

        public OnlineCollectionTagChip(string value)
        {
            this.value = value;

            AutoSizeAxes = Axes.Both;
            Masking = true;
            CornerRadius = 4;
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider)
        {
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background3 },
                new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 5, Vertical = 1 },
                    Text = $@"#{value}",
                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                    Colour = colourProvider.Content2,
                },
            };
        }
    }

    /// <summary>
    /// "x/y installed" with a bar beneath. While maps are downloading the bar shows the download's progress instead.
    /// </summary>
    public partial class OnlineCollectionInstalledIndicator : OsuClickableContainer
    {
        private OsuSpriteText text = null!;
        private Box installedBar = null!;
        private Box downloadBar = null!;
        private SpriteIcon icon = null!;

        public int Installed { get; private set; }
        public int Total { get; private set; }

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public OnlineCollectionInstalledIndicator()
        {
            AutoSizeAxes = Axes.X;
            Height = 26;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                new Container
                {
                    AutoSizeAxes = Axes.X,
                    RelativeSizeAxes = Axes.Y,
                    Masking = true,
                    CornerRadius = 13,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = colourProvider.Background3,
                        },
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Children = new Drawable[]
                            {
                                installedBar = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Width = 0,
                                    Colour = colourProvider.Background1.Opacity(0.6f),
                                },
                                downloadBar = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Width = 0,
                                    Colour = colourProvider.Colour3.Opacity(0.7f),
                                },
                            },
                        },
                        new FillFlowContainer
                        {
                            AutoSizeAxes = Axes.X,
                            RelativeSizeAxes = Axes.Y,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Padding = new MarginPadding { Horizontal = 10 },
                            Children = new Drawable[]
                            {
                                icon = new SpriteIcon
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(11),
                                    Icon = FontAwesome.Solid.Hdd,
                                    Colour = colourProvider.Content1,
                                },
                                text = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content1,
                                },
                            },
                        },
                    },
                },
            };
        }

        public LocalisableString Text => text.Text;

        public void SetInstalled(int installed, int total)
        {
            Installed = installed;
            Total = total;
            text.Text = OnlineCollectionDetailStrings.Installed(installed, total);
            icon.Icon = total > 0 && installed >= total ? FontAwesome.Solid.Check : FontAwesome.Solid.Hdd;
            TooltipText = installed < total ? OnlineCollectionDetailStrings.DownloadMissing : OnlineCollectionDetailStrings.AllInstalled;
            installedBar.ResizeWidthTo(total == 0 ? 0 : (float)installed / total, 300, Easing.OutQuint);
        }

        public void SetDownloadProgress(float? progress)
        {
            if (progress == null)
                downloadBar.FadeOut(300).ResizeWidthTo(0, 300, Easing.OutQuint);
            else
                downloadBar.FadeIn(100).ResizeWidthTo(progress.Value, 200, Easing.OutQuint);
        }
    }

    /// <summary>
    /// The contents of the "Download missing" flyout: what's missing, live progress, failures and retry.
    /// </summary>
    public partial class OnlineCollectionDownloadPanel : CompositeDrawable
    {
        private readonly OnlineCollectionDownloadQueue queue;
        private readonly Func<(int sets, int difficulties)> missing;
        private readonly Action startAll;

        private OsuTextFlowContainer statusText = null!;
        private Container progressBar = null!;
        private Box progressFill = null!;
        private FillFlowContainer failedFlow = null!;
        private RoundedButton primaryButton = null!;
        private RoundedButton retryButton = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public OnlineCollectionDownloadPanel(OnlineCollectionDownloadQueue queue, Func<(int sets, int difficulties)> missing, Action startAll)
        {
            this.queue = queue;
            this.missing = missing;
            this.startAll = startAll;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 8),
                Padding = new MarginPadding { Horizontal = 6, Vertical = 6 },
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Text = OnlineCollectionDetailStrings.DownloadMissing,
                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Content1,
                    },
                    statusText = new OsuTextFlowContainer(s =>
                    {
                        s.Font = OsuFont.GetFont(size: 12);
                        s.Colour = colourProvider.Content2;
                    })
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                    },
                    progressBar = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 5,
                        Masking = true,
                        CornerRadius = 2.5f,
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = colourProvider.Background5,
                            },
                            progressFill = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Width = 0,
                                Colour = colourProvider.Highlight1,
                            },
                        },
                    },
                    failedFlow = new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 2),
                    },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(6, 0),
                        Children = new Drawable[]
                        {
                            primaryButton = new RoundedButton
                            {
                                Width = 130,
                                Height = 28,
                            },
                            retryButton = new RoundedButton
                            {
                                Width = 110,
                                Height = 28,
                                BackgroundColour = colourProvider.Background2,
                                Text = OnlineCollectionDetailStrings.RetryFailed,
                                Action = queue.RetryFailed,
                            },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            queue.Changed += refresh;
            refresh();
        }

        public void Refresh() => refresh();

        private void refresh()
        {
            if (!IsLoaded)
                return;

            var (sets, difficulties) = missing();
            var entries = queue.Entries;

            int failed = queue.FailedCount;
            int unavailable = entries.Where(e => e.State == OnlineCollectionDownloadQueue.EntryState.Unavailable).Sum(e => e.BeatmapIds.Count);

            if (queue.IsActive)
            {
                statusText.Text = LocalisableString.Interpolate($@"{OnlineCollectionDetailStrings.Downloading}: {OnlineCollectionDetailStrings.DownloadProgress(queue.CompletedCount, entries.Count)}");
                progressBar.Show();
                progressFill.ResizeWidthTo(queue.OverallProgress, 200, Easing.OutQuint);

                primaryButton.Text = OnlineCollectionDetailStrings.Cancel;
                primaryButton.BackgroundColour = colourProvider.Background2;
                primaryButton.Action = queue.CancelPending;
                primaryButton.Enabled.Value = entries.Any(e => e.State == OnlineCollectionDownloadQueue.EntryState.Queued);
            }
            else
            {
                statusText.Text = sets == 0 && failed == 0
                    ? OnlineCollectionDetailStrings.NoMissingMaps
                    : OnlineCollectionDetailStrings.MissingSets(sets, difficulties);

                if (entries.Count > 0)
                {
                    progressBar.Show();
                    progressFill.ResizeWidthTo(1, 200, Easing.OutQuint);
                    progressFill.Colour = failed > 0 ? colours.Red1 : colours.Green1;
                }
                else
                    progressBar.Hide();

                primaryButton.Text = sets == 0 ? OnlineCollectionDetailStrings.AllInstalled : OnlineCollectionDetailStrings.DownloadAll;
                primaryButton.BackgroundColour = colourProvider.Colour3;
                primaryButton.Action = startAll;
                primaryButton.Enabled.Value = sets > 0 && queue.CanDownload;
            }

            if (queue.IsActive)
                progressFill.Colour = colourProvider.Highlight1;

            retryButton.Alpha = failed > 0 && !queue.IsActive ? 1 : 0;

            failedFlow.Clear();

            if (failed > 0)
            {
                failedFlow.Add(new OsuSpriteText
                {
                    Text = OnlineCollectionDetailStrings.DownloadFailures(failed),
                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                    Colour = colours.Red1,
                });

                foreach (var entry in entries.Where(e => e.State == OnlineCollectionDownloadQueue.EntryState.Failed).Take(4))
                {
                    failedFlow.Add(new TruncatingSpriteText
                    {
                        RelativeSizeAxes = Axes.X,
                        Text = $@"• {entry.DisplayName}",
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colourProvider.Content2,
                    });
                }

                if (failed > 4)
                {
                    failedFlow.Add(new OsuSpriteText
                    {
                        Text = $@"+{failed - 4}",
                        Font = OsuFont.GetFont(size: 12),
                        Colour = colourProvider.Content2,
                    });
                }
            }

            if (unavailable > 0)
            {
                failedFlow.Add(new OsuTextFlowContainer(s =>
                {
                    s.Font = OsuFont.GetFont(size: 12);
                    s.Colour = colours.Yellow;
                })
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Text = OnlineCollectionDetailStrings.UnavailableAfterDownload(unavailable),
                });
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            queue.Changed -= refresh;
        }
    }
}
