// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections.Library
{
    /// <summary>
    /// A clickable control which can also be reached and activated with the keyboard.
    /// </summary>
    public partial class LibraryButton : OsuClickableContainer
    {
        public enum Style
        {
            Normal,
            Primary,
            Row,
        }

        private readonly Style style;
        private readonly Box background;
        private readonly Container ring;
        private readonly Container content;

        private bool keyboardFocused;
        private bool selected;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public string Label { get; }

        public bool HasKeyboardFocus
        {
            get => keyboardFocused;
            set
            {
                keyboardFocused = value;

                if (IsLoaded)
                    updateState();
            }
        }

        public bool Selected
        {
            get => selected;
            set
            {
                selected = value;

                if (IsLoaded)
                    updateState();
            }
        }

        /// <param name="label">The text; also how tests and assistive output identify the control.</param>
        /// <param name="style">The look.</param>
        /// <param name="body">Replaces the centred label.</param>
        public LibraryButton(LocalisableString label, Style style = Style.Normal, Drawable? body = null)
        {
            Label = label.ToEnglish();
            this.style = style;

            Height = 30;

            Child = content = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 5,
                Children = new[]
                {
                    background = new Box { RelativeSizeAxes = Axes.Both },
                    body ?? new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = label,
                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                    },
                    ring = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 5,
                        BorderThickness = 3,
                        BorderColour = Color4.White,
                        Alpha = 0,
                        Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true },
                    },
                }
            };

            // Without an action the base class treats a control as disabled.
            Action = () => { };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Enabled.BindValueChanged(_ => updateState());
            updateState();
        }

        public void Activate()
        {
            if (Enabled.Value)
                Action?.Invoke();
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
            Color4 colour = style switch
            {
                Style.Primary => colourProvider.Colour3,
                Style.Row => selected ? colourProvider.Background2 : colourProvider.Background4,
                _ => selected ? colourProvider.Colour3 : colourProvider.Background2,
            };

            background.FadeColour(IsHovered && Enabled.Value ? colour.Lighten(0.15f) : colour, 120);
            content.Alpha = Enabled.Value ? 1 : 0.4f;
            ring.Alpha = keyboardFocused ? 1 : 0;
        }
    }

    /// <summary>
    /// A number with a caption, used to summarise a preview.
    /// </summary>
    public partial class LibraryStatTile : CompositeDrawable
    {
        public LocalisableString Caption { get; }
        public int Value { get; }

        private readonly Color4? accent;

        public LibraryStatTile(LocalisableString caption, int value, Color4? accent = null)
        {
            Caption = caption;
            Value = value;
            this.accent = accent;

            Size = new Vector2(148, 52);
        }

        [BackgroundDependencyLoader]
        private void load(OverlayColourProvider colourProvider)
        {
            Masking = true;
            CornerRadius = 6;

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding { Horizontal = 10, Vertical = 6 },
                    Children = new Drawable[]
                    {
                        new OsuSpriteText
                        {
                            Text = Value.ToString("N0"),
                            Font = OsuFont.GetFont(size: 22, weight: FontWeight.Bold),
                            Colour = Value > 0 && accent != null ? accent.Value : Color4.White,
                        },
                        new OsuSpriteText
                        {
                            Text = Caption,
                            Font = OsuFont.GetFont(size: 12),
                            Colour = colourProvider.Content2,
                        },
                    }
                }
            };
        }
    }

    /// <summary>
    /// A titled list of map names, cut off so that thousands of them stay quick to show.
    /// </summary>
    public partial class LibraryMapList : FillFlowContainer
    {
        public const int SHOWN = 30;

        /// <param name="title">What the list is.</param>
        /// <param name="names">Only the first few are read.</param>
        /// <param name="count">How many there are altogether.</param>
        /// <param name="accent">The title's colour.</param>
        public LibraryMapList(LocalisableString title, IEnumerable<LocalisableString> names, int count, Color4 accent)
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
            Direction = FillDirection.Vertical;
            Spacing = new Vector2(0, 2);
            Margin = new MarginPadding { Bottom = 6 };

            Add(new OsuSpriteText
            {
                Text = LocalisableString.Interpolate($"{title} ({count:N0})"),
                Font = OsuFont.GetFont(size: 14, weight: FontWeight.Bold),
                Colour = accent,
            });

            foreach (var name in names.Take(SHOWN))
            {
                Add(new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = name,
                    Font = OsuFont.GetFont(size: 13),
                });
            }

            if (count > SHOWN)
                Add(new OsuSpriteText { Text = ScosuCollectionLibraryStrings.AndMore(count - SHOWN), Font = OsuFont.GetFont(size: 13, italics: true) });
        }
    }
}
