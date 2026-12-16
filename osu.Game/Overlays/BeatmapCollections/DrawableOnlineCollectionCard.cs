// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// A card representing an online beatmap collection in a list: cover, name, owner, description, beatmap count, and privacy.
    /// </summary>
    public partial class DrawableOnlineCollectionCard : CompositeDrawable
    {
        public const float HEIGHT = 92;

        public readonly APIBeatmapCollection Collection;
        public readonly bool IsOwn;

        public readonly BindableBool Selected = new BindableBool();

        public Action<APIBeatmapCollection>? Open { get; init; }
        public Action<APIBeatmapCollection>? CopyShareLink { get; init; }
        public Action<DrawableOnlineCollectionCard>? RequestSelect { get; init; }

        private Container border = null!;
        private Box hoverLayer = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public DrawableOnlineCollectionCard(APIBeatmapCollection collection, bool isOwn)
        {
            Collection = collection;
            IsOwn = isOwn;

            RelativeSizeAxes = Axes.X;
            Height = HEIGHT;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            var rightActions = new FillFlowContainer
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 0),
                Padding = new MarginPadding { Right = 14 },
            };

            if (Collection.IsPublic && CopyShareLink != null)
            {
                rightActions.Add(new IconButton
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Icon = FontAwesome.Solid.Link,
                    TooltipText = OnlineBeatmapCollectionStrings.CopyShareLink,
                    Action = () => CopyShareLink(Collection),
                });
            }

            rightActions.Add(new SpriteIcon
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Size = new Vector2(12),
                Icon = FontAwesome.Solid.ChevronRight,
                Colour = colourProvider.Content2,
            });

            var metadataFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Children = new Drawable[]
                {
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(8, 0),
                        Children = new Drawable[]
                        {
                            new TruncatingSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = Collection.Name,
                                Font = OsuFont.GetFont(size: 17, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Content1,
                                MaxWidth = 420,
                            },
                            CreatePrivacyBadge(Collection.IsPublic, colourProvider, colours),
                        },
                    },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(8, 0),
                        Children = new Drawable[]
                        {
                            new TruncatingSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = OnlineBeatmapCollectionStrings.OwnerBy(Collection.OwnerName),
                                Font = OsuFont.GetFont(size: 13),
                                Colour = colourProvider.Content2,
                                MaxWidth = 220,
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = @"•",
                                Font = OsuFont.GetFont(size: 13),
                                Colour = colourProvider.Content2,
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = OnlineBeatmapCollectionStrings.BeatmapCount(Collection.BeatmapCount),
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Highlight1,
                            },
                        },
                    },
                },
            };

            if (!string.IsNullOrWhiteSpace(Collection.Description))
            {
                metadataFlow.Add(new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = Collection.Description,
                    Font = OsuFont.GetFont(size: 12),
                    Colour = colourProvider.Content2,
                });
            }

            InternalChild = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 8,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background3,
                    },
                    new Container
                    {
                        Width = 148,
                        RelativeSizeAxes = Axes.Y,
                        Masking = true,
                        Children = new Drawable[]
                        {
                            new OnlineCollectionCover(Collection.CoverBeatmapSetId)
                            {
                                RelativeSizeAxes = Axes.Both,
                            },
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ColourInfo.GradientHorizontal(Color4.Black.Opacity(0.15f), colourProvider.Background3),
                            },
                        },
                    },
                    hoverLayer = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White,
                        Alpha = 0,
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Left = 152, Right = Collection.IsPublic && CopyShareLink != null ? 84 : 40, Vertical = 8 },
                        Child = metadataFlow,
                    },
                    rightActions,
                    border = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 8,
                        BorderThickness = 2.5f,
                        BorderColour = colourProvider.Highlight1,
                        Alpha = 0,
                        Child = new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Alpha = 0,
                            AlwaysPresent = true,
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Selected.BindValueChanged(s => border.FadeTo(s.NewValue ? 1 : 0, 150, Easing.OutQuint), true);
        }

        protected override bool OnHover(HoverEvent e)
        {
            hoverLayer.FadeTo(0.06f, 150, Easing.OutQuint);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hoverLayer.FadeOut(150, Easing.OutQuint);
            return;
        }

        protected override bool OnClick(ClickEvent e)
        {
            RequestSelect?.Invoke(this);
            Open?.Invoke(Collection);
            return true;
        }

        internal static Drawable CreatePrivacyBadge(bool isPublic, OverlayColourProvider colourProvider, OsuColour colours)
        {
            var badgeColour = isPublic ? colours.Green3 : colourProvider.Background1;
            var contentColour = isPublic ? Color4.White : colourProvider.Content2;

            return new CircularContainer
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                AutoSizeAxes = Axes.Both,
                Masking = true,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = badgeColour,
                    },
                    new FillFlowContainer
                    {
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(4, 0),
                        Padding = new MarginPadding { Horizontal = 7, Vertical = 2 },
                        Children = new Drawable[]
                        {
                            new SpriteIcon
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(9),
                                Icon = isPublic ? FontAwesome.Solid.Globe : FontAwesome.Solid.Lock,
                                Colour = contentColour,
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = isPublic ? OnlineBeatmapCollectionStrings.Public : OnlineBeatmapCollectionStrings.Private,
                                Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                                Colour = contentColour,
                            },
                        },
                    },
                },
            };
        }
    }

    /// <summary>
    /// Displays a beatmap set card cover for an online collection or beatmap row, falling back to a subtle placeholder when empty.
    /// </summary>
    internal partial class OnlineCollectionCover : CompositeDrawable
    {
        private readonly long beatmapSetId;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public OnlineCollectionCover(long beatmapSetId)
        {
            this.beatmapSetId = beatmapSetId;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = colourProvider.Background4,
            });

            if (beatmapSetId <= 0)
            {
                AddInternal(new SpriteIcon
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(22),
                    Icon = FontAwesome.Solid.LayerGroup,
                    Colour = colourProvider.Content2.Opacity(0.45f),
                });
                return;
            }

            AddInternal(new DelayedLoadUnloadWrapper(() => new CoverSprite(beatmapSetId)
            {
                RelativeSizeAxes = Axes.Both,
            }, 100)
            {
                RelativeSizeAxes = Axes.Both,
            });
        }

        private partial class CoverSprite : Sprite
        {
            private readonly long beatmapSetId;

            public CoverSprite(long beatmapSetId)
            {
                this.beatmapSetId = beatmapSetId;
                FillMode = FillMode.Fill;
                Anchor = Anchor.Centre;
                Origin = Anchor.Centre;
            }

            [BackgroundDependencyLoader]
            private void load(LargeTextureStore textures)
            {
                Texture = textures.Get($@"https://assets.ppy.sh/beatmaps/{beatmapSetId}/covers/card@2x.jpg");
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                this.FadeInFromZero(250, Easing.OutQuint);
            }
        }
    }
}
