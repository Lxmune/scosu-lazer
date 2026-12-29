// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// One tile of the hub: an eyebrow, a body the subclass fills in and a foot line, on a glass fill that lights up under the cursor.
    /// A tile without an action (see <see cref="SetAction"/>) is just information and doesn't react to the cursor.
    /// </summary>
    public abstract partial class HubTile : OsuClickableContainer
    {
        /// <summary>
        /// The space between a tile's edges and its content, the same in every tile (graphs are inset by it too).
        /// </summary>
        public const float CONTENT_PADDING = 18;

        private const float vertical_padding = 16;

        /// <summary>
        /// How fast tiles answer the cursor.
        /// </summary>
        public const double HOVER_DURATION = 120;

        protected OsuSpriteText Eyebrow { get; }

        /// <summary>
        /// What the tile says, below the eyebrow.
        /// </summary>
        protected FillFlowContainer Body { get; }

        private readonly BindableBool isEmpty = new BindableBool();

        /// <summary>
        /// Whether the tile is known to have nothing to show, so that the hub can give its room to others.
        /// Not while it is loading or the player is logged out.
        /// </summary>
        public IBindable<bool> IsEmpty => isEmpty;

        protected float AvailableBodyHeight => Math.Max(0, DrawHeight - Body.ToSpaceOfOtherDrawable(Vector2.Zero, this).Y - vertical_padding);

        private readonly Box fill;
        private readonly Container background;
        private readonly Container placeholder;
        private readonly SpriteIcon placeholderIcon;
        private readonly OsuTextFlowContainer placeholderText;
        private readonly Container hoverOutline;
        private readonly Drawable foot;
        private readonly SpriteIcon footIcon;
        /// <summary>The least space between the eyebrow and its detail.</summary>
        private const float min_eyebrow_gap = 6;

        private readonly OsuSpriteText eyebrowDetail;
        private readonly OsuSpriteText footText;
        private readonly IBindable<int> accentHue = ScosuMenuStyle.AccentHue.GetBoundCopy();

        protected HubTile(Color4? accent = null)
        {
            RelativeSizeAxes = Axes.Both;
            Masking = true;
            CornerRadius = ScosuMenuStyle.CORNER_RADIUS;
            CornerExponent = 2.5f;
            BorderThickness = 1.5f;
            BorderColour = ScosuMenuStyle.OUTLINE;

            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = ScosuMenuStyle.TILE,
                },
                background = new Container { RelativeSizeAxes = Axes.Both },
                fill = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = Color4.White,
                    Alpha = base_fill,
                },
                placeholder = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Top = 20, Horizontal = CONTENT_PADDING, Bottom = 8 },
                    Alpha = 0,
                    Child = new FillFlowContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 6),
                        Children = new Drawable[]
                        {
                            placeholderIcon = new SpriteIcon
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Size = new Vector2(20),
                                Colour = ScosuMenuStyle.TEXT_DIM,
                                Alpha = 0.6f,
                            },
                            placeholderText = new OsuTextFlowContainer(t =>
                            {
                                t.Font = ScosuMenuStyle.Body(13);
                                t.Colour = ScosuMenuStyle.TEXT_DIM;
                            })
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                TextAnchor = Anchor.TopCentre,
                            },
                        },
                    },
                },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = CONTENT_PADDING + (accent != null ? 4 : 0), Vertical = vertical_padding },
                    Children = new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 6),
                            Children = new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Children = new Drawable[]
                                    {
                                        Eyebrow = new OsuSpriteText
                                        {
                                            Font = ScosuMenuStyle.Eyebrow,
                                            // Neutral: violet is kept for what can be clicked and each tile's one accent.
                                            Colour = accent ?? ScosuMenuStyle.TEXT_DIM,
                                            Spacing = new Vector2(1.2f, 0),
                                        },
                                        eyebrowDetail = new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreRight,
                                            Origin = Anchor.CentreRight,
                                            Font = ScosuMenuStyle.Body(11, FontWeight.SemiBold),
                                            Colour = ScosuMenuStyle.TEXT_DIM,
                                        },
                                    },
                                },
                                Body = new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 4),
                                },
                            },
                        },
                        foot = new FillFlowContainer
                        {
                            Anchor = Anchor.BottomLeft,
                            Origin = Anchor.BottomLeft,
                            AutoSizeAxes = Axes.Both,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Alpha = 0,
                            Children = new Drawable[]
                            {
                                footIcon = new SpriteIcon
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(11),
                                },
                                footText = new TruncatingSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = ScosuMenuStyle.Body(12),
                                },
                            },
                        },
                    },
                },
                hoverOutline = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = ScosuMenuStyle.CORNER_RADIUS,
                    CornerExponent = 2.5f,
                    BorderThickness = 2,
                    BorderColour = ScosuMenuStyle.VIOLET,
                    Alpha = 0,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0,
                        AlwaysPresent = true,
                    },
                },
            };

            if (accent != null)
            {
                AddInternal(new Box
                {
                    RelativeSizeAxes = Axes.Y,
                    Width = 4,
                    Colour = accent.Value,
                });
            }

            SetAction(null);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            hoverOutline.BorderColour = ScosuMenuStyle.VIOLET;
            accentHue.BindValueChanged(_ =>
            {
                hoverOutline.BorderColour = ScosuMenuStyle.VIOLET;
                OnAccentHueChanged();
            });
        }

        protected virtual void OnAccentHueChanged()
        {
        }

        private const float base_fill = 0.045f;

        /// <summary>
        /// What clicking the tile does, or nothing for a tile that has nothing to open.
        /// </summary>
        protected void SetAction(Action? action)
        {
            Action = action;
            Enabled.Value = action != null;

            if (action == null)
                setHovered(false);
        }

        /// <summary>
        /// The line at the bottom of the tile; empty text hides it.
        /// </summary>
        protected void SetFoot(IconUsage? icon, LocalisableString text, Color4? colour = null)
        {
            footText.Text = text;
            foot.Alpha = string.IsNullOrEmpty(text.ToString()) ? 0 : 1;

            footIcon.Alpha = icon == null ? 0 : 1;

            if (icon != null)
                footIcon.Icon = icon.Value;

            var c = colour ?? ScosuMenuStyle.TEXT_DIM;
            footIcon.Colour = c;
            footText.Colour = c;
        }

        /// <summary>
        /// Both ends of the heading get smaller when a language's words are too long for the tile.
        /// </summary>
        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            float wanted = Eyebrow.DrawWidth + eyebrowDetail.DrawWidth;

            if (wanted <= 0 || Eyebrow.Parent == null)
                return;

            var scale = new Vector2(Math.Clamp((Eyebrow.Parent.ChildSize.X - min_eyebrow_gap) / wanted, 0.7f, 1));
            Eyebrow.Scale = scale;
            eyebrowDetail.Scale = scale;
        }

        /// <summary>
        /// A short dim line to the right of the eyebrow (e.g. a summary of what the tile lists); empty text hides it.
        /// </summary>
        protected void SetEyebrowDetail(LocalisableString text) => eyebrowDetail.Text = text;

        /// <summary>
        /// Starts a tile's content afresh: no placeholder, no body, no background.
        /// </summary>
        protected void ShowContent()
        {
            isEmpty.Value = false;
            placeholder.Hide();
            Body.Clear();
            SetBackground(null);
            SetEyebrowDetail(default);
        }

        /// <summary>
        /// Called once the placeholder replaces the tile's content, for a tile to hide content it keeps outside of <see cref="Body"/>.
        /// </summary>
        protected virtual void OnPlaceholderShown()
        {
        }

        /// <summary>
        /// A picture or graph behind the tile's text, darkened by <paramref name="dim"/> so that the text stays readable.
        /// </summary>
        protected void SetBackground(Drawable? drawable, float dim = 0.5f)
        {
            background.Clear();

            if (drawable == null)
                return;

            background.Add(drawable);

            if (dim > 0)
            {
                background.Add(new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    // 1f: Opacity(1) would be the byte overload, an alpha of 1/255.
                    Colour = ScosuMenuStyle.TILE.Opacity(1f),
                    Alpha = dim,
                });
            }
        }

        /// <summary>
        /// A picture behind the tile, faded from the left: dark under the text, visible towards the right.
        /// </summary>
        protected void SetCoverBackground(Drawable cover)
        {
            SetBackground(cover, 0);

            background.Add(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = ColourInfo.GradientHorizontal(ScosuMenuStyle.TILE.Opacity(0.96f), ScosuMenuStyle.TILE.Opacity(0.4f)),
            });
        }

        /// <summary>
        /// Replaces the tile's content by a muted icon and line, centred, for when there is nothing to show.
        /// </summary>
        /// <param name="icon">The icon.</param>
        /// <param name="text">The line.</param>
        /// <param name="empty">Whether there is nothing to come either (see <see cref="IsEmpty"/>).</param>
        protected void ShowPlaceholder(IconUsage icon, LocalisableString text, bool empty = false)
        {
            isEmpty.Value = empty;
            Body.Clear();
            SetBackground(null);

            placeholderIcon.Icon = icon;
            placeholderText.Text = text;
            placeholder.Show();

            SetFoot(null, default);
            SetEyebrowDetail(default);
            SetAction(null);
            OnPlaceholderShown();
        }

        private void setHovered(bool hovered)
        {
            fill.FadeTo(hovered ? 0.1f : base_fill, HOVER_DURATION, Easing.OutQuint);
            hoverOutline.FadeTo(hovered ? 1 : 0, HOVER_DURATION, Easing.OutQuint);
        }

        protected override bool OnHover(HoverEvent e)
        {
            if (Enabled.Value)
                setHovered(true);

            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            setHovered(false);
            base.OnHoverLost(e);
        }
    }
}
