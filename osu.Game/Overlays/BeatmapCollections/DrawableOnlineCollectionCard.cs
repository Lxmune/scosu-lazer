// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.Textures;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Users.Drawables;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// A card representing an online beatmap collection in a list: cover, name, owner, stats, description, favourite toggle, and privacy.
    /// </summary>
    public partial class DrawableOnlineCollectionCard : CompositeDrawable
    {
        public const float HEIGHT = 72;

        public readonly APIBeatmapCollection Collection;
        public readonly bool IsOwn;
        public readonly int? InstalledCount;

        internal bool IsDynamic { get; init; }
        internal bool HasEvaluatedCount { get; init; }

        /// <summary>
        /// A dynamic collection's rules, shown as chips in place of the description.
        /// </summary>
        internal IReadOnlyList<DynamicRuleChip>? RuleChips { get; init; }

        /// <summary>
        /// When a dynamic collection's rules last changed ("Updated 2h ago").
        /// </summary>
        internal LocalisableString UpdatedText { get; init; }

        /// <summary>
        /// Opens a dynamic collection's rules straight away, from a button on the card.
        /// </summary>
        internal Action<APIBeatmapCollection>? EditRules { get; init; }

        public readonly BindableBool Selected = new BindableBool();

        public Action<APIBeatmapCollection>? Open { get; init; }
        public Action<APIBeatmapCollection>? CopyShareLink { get; init; }
        public Action<APIBeatmapCollection>? ToggleFavourite { get; init; }
        public Action<DrawableOnlineCollectionCard>? RequestSelect { get; init; }

        private Box selection = null!;
        private Container border = null!;
        private Box hoverLayer = null!;
        private FavouritePillButton? favouriteButton;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public DrawableOnlineCollectionCard(APIBeatmapCollection collection, bool isOwn, int? installedCount = null)
        {
            Collection = collection;
            IsOwn = isOwn;
            InstalledCount = installedCount;

            RelativeSizeAxes = Axes.X;
            Height = HEIGHT + (Collection.Tags is { Count: > 0 } ? 16 : 0);
        }

        public void UpdateFavourite(bool isFavourite, int favouriteCount, bool pending = false)
        {
            Collection.IsFavourite = isFavourite;
            Collection.FavouriteCount = Math.Max(0, favouriteCount);
            favouriteButton?.UpdateState(Collection.IsFavourite, Collection.FavouriteCount, pending);
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var rightActions = new FillFlowContainer
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
                Padding = new MarginPadding { Left = 8, Right = 12 },
            };

            if (Collection.IsSubscribed && Collection.UnseenChanges is > 0)
            {
                rightActions.Add(new Container
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 9,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = OnlineCollectionFilterEngine.MINT_GAIN_COLOUR.Opacity(0.18f),
                        },
                        new OsuSpriteText
                        {
                            Margin = new MarginPadding { Horizontal = 7, Vertical = 2 },
                            Text = ScosuCollectionsStrings.NewUpdates(Collection.UnseenChanges.Value),
                            Font = OsuFont.GetFont(size: 11, weight: FontWeight.Bold),
                            Colour = OnlineCollectionFilterEngine.MINT_GAIN_COLOUR,
                        },
                    },
                });
            }

            if (ToggleFavourite != null)
            {
                rightActions.Add(favouriteButton = new FavouritePillButton(Collection.IsFavourite, Collection.FavouriteCount, colourProvider)
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Action = () => ToggleFavourite(Collection),
                });
            }

            if (EditRules != null)
            {
                rightActions.Add(new IconButton
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Icon = FontAwesome.Solid.SlidersH,
                    TooltipText = ScosuCollectionsStrings.EditRules,
                    Action = () => EditRules(Collection),
                });
            }

            rightActions.Add(IsDynamic
                ? CreateAutoUpdatingBadge(colourProvider)
                : CreatePrivacyBadge(Collection.IsPublic, colourProvider));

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

            var statsFlow = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(6, 0),
            };

            if (!IsDynamic)
            {
                statsFlow.Add(CreateOwner(Collection, colourProvider));
                statsFlow.Add(createSeparator());
                statsFlow.Add(createBeatmapCountText());
            }
            else
            {
                statsFlow.Add(HasEvaluatedCount
                    ? createBeatmapCountText()
                    : new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = ScosuCollectionsStrings.OpenToSeeMatches,
                        Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                        Colour = colourProvider.Content2,
                    });

                if (!LocalisableString.IsNullOrEmpty(UpdatedText))
                {
                    statsFlow.Add(createSeparator());
                    statsFlow.Add(new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = UpdatedText,
                        Font = OsuFont.GetFont(size: 13),
                        Colour = colourProvider.Content2,
                    });
                }
            }

            if (Collection.BeatmapCount > 0)
            {
                string avgStars = OnlineBeatmapCollectionStrings.FormatAverageStars(Collection.AverageStars);
                if (!string.IsNullOrEmpty(avgStars))
                {
                    statsFlow.Add(createSeparator());
                    statsFlow.Add(new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(3, 0),
                        Children = new Drawable[]
                        {
                            new SpriteIcon
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(10),
                                Icon = FontAwesome.Solid.Star,
                                Colour = Color4Extensions.FromHex(@"ffcc22"),
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = avgStars,
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                Colour = Color4Extensions.FromHex(@"ffd966"),
                            },
                        },
                    });
                }

                string bpmRange = OnlineBeatmapCollectionStrings.FormatBpmRange(Collection.MinBpm, Collection.MaxBpm);
                if (!string.IsNullOrEmpty(bpmRange))
                {
                    statsFlow.Add(createSeparator());
                    statsFlow.Add(new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = bpmRange,
                        Font = OsuFont.GetFont(size: 13),
                        Colour = colourProvider.Content2,
                    });
                }

                string duration = OnlineBeatmapCollectionStrings.FormatDuration(Collection.DurationSeconds);
                if (!string.IsNullOrEmpty(duration))
                {
                    statsFlow.Add(createSeparator());
                    statsFlow.Add(new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = duration,
                        Font = OsuFont.GetFont(size: 13),
                        Colour = colourProvider.Content2,
                    });
                }
            }

            var tags = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(5, 0),
            };

            if (Collection.Tags is { Count: > 0 })
            {
                int added = 0;
                foreach (var tag in Collection.Tags)
                {
                    if (added++ >= 2) break;
                    tags.Add(new Container
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        AutoSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 3,
                        Children = new Drawable[]
                        {
                            new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background3 },
                            new OsuSpriteText
                            {
                                Margin = new MarginPadding { Horizontal = 5, Vertical = 1 },
                                Text = $@"#{tag.Value}",
                                Font = OsuFont.GetFont(size: 10, weight: FontWeight.SemiBold),
                                Colour = OnlineCollectionFilterEngine.VIOLET_ACCENT_COLOUR,
                            },
                        },
                    });
                }
            }

            var metadataFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 2),
                Children = new Drawable[]
                {
                    new TruncatingSpriteText
                    {
                        RelativeSizeAxes = Axes.X,
                        Text = Collection.Name,
                        Font = OsuFont.GetFont(size: 19, weight: FontWeight.Bold),
                        Colour = Color4.White,
                    },
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Masking = true,
                        Child = statsFlow,
                    },
                },
            };

            if (tags.Count > 0)
                metadataFlow.Add(new Container { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Masking = true, Child = tags });

            if (RuleChips is { Count: > 0 })
            {
                var chipsFlow = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(4, 0),
                    Margin = new MarginPadding { Top = 2 },
                };

                foreach (var chip in RuleChips)
                    chipsFlow.Add(createRuleChip(chip));

                metadataFlow.Add(new Container { Name = @"rule chips", RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Masking = true, Child = chipsFlow });
            }
            else if (!string.IsNullOrWhiteSpace(Collection.Description))
            {
                metadataFlow.Add(new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = Collection.Description.Replace('\n', ' '),
                    Font = OsuFont.GetFont(size: 13),
                    Colour = colourProvider.Content2,
                });
            }

            Color4? accentColour = OnlineCollectionFilterEngine.TryParseAccentColour(Collection.AccentColour);

            InternalChild = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = 9,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background4,
                    },
                    new Box
                    {
                        RelativeSizeAxes = Axes.Y,
                        Width = accentColour.HasValue ? 3 : 0,
                        Colour = accentColour ?? Color4.Transparent,
                    },
                    selection = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ColourInfo.GradientHorizontal(colourProvider.Highlight1.Opacity(0.04f), colourProvider.Highlight1.Opacity(0.22f)),
                        Alpha = 0,
                    },
                    hoverLayer = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White,
                        Alpha = 0,
                    },
                    new GridContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ColumnDimensions = new[]
                        {
                            new Dimension(GridSizeMode.Absolute, 114),
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                        },
                        Content = new[]
                        {
                            new Drawable[]
                            {
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Child = new Container
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        X = 6,
                                        Width = 100,
                                        Height = HEIGHT - 12,
                                        CornerRadius = 7,
                                        Masking = true,
                                        Children = new Drawable[]
                                        {
                                            new OnlineCollectionCover(Collection.CoverBeatmapSetId, IsDynamic ? accentColour : null)
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                            },
                                            new Box
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                Colour = ColourInfo.GradientVertical(Color4.Black.Opacity(0), Color4.Black.Opacity(0.16f)),
                                            },
                                        },
                                    },
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Padding = new MarginPadding { Left = 4, Right = 4, Vertical = 4 },
                                    Masking = true,
                                    Child = metadataFlow,
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.Y,
                                    AutoSizeAxes = Axes.X,
                                    Child = rightActions,
                                },
                            },
                        },
                    },
                    border = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 9,
                        BorderThickness = 1.5f,
                        BorderColour = colourProvider.Colour0,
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

        /// <summary>
        /// The colour of a kind of rule, so rules of a kind read alike across cards.
        /// </summary>
        public static Color4 RuleChipColour(DynamicRuleChipKind kind, OverlayColourProvider colourProvider) => kind switch
        {
            DynamicRuleChipKind.Ruleset => colourProvider.Highlight1,
            DynamicRuleChipKind.Stars => Color4Extensions.FromHex(@"ffd966"),
            DynamicRuleChipKind.Score => OnlineCollectionFilterEngine.MINT_GAIN_COLOUR,
            DynamicRuleChipKind.Timing => Color4Extensions.FromHex(@"7dd3fc"),
            _ => colourProvider.Content1,
        };

        private Drawable createRuleChip(DynamicRuleChip chip) => new Container
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            AutoSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 4,
            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background3 },
                new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 6, Vertical = 1.5f },
                    Text = chip.Label,
                    Font = OsuFont.GetFont(size: 11, weight: FontWeight.SemiBold),
                    Colour = RuleChipColour(chip.Kind, colourProvider),
                },
            },
        };

        private Drawable createSeparator() => new OsuSpriteText
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            Text = @"•",
            Font = OsuFont.GetFont(size: 13),
            Colour = colourProvider.Content2,
        };

        private Drawable createBeatmapCountText()
        {
            if (InstalledCount.HasValue && Collection.BeatmapCount > 0)
            {
                bool allInstalled = InstalledCount.Value >= Collection.BeatmapCount;
                return new OsuSpriteText
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    Text = OnlineBeatmapCollectionStrings.BeatmapInstalledProgress(InstalledCount.Value, Collection.BeatmapCount),
                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                    Colour = allInstalled ? Color4Extensions.FromHex(@"82eed0") : colourProvider.Colour0,
                };
            }

            return new OsuSpriteText
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Text = OnlineBeatmapCollectionStrings.BeatmapCount(Collection.BeatmapCount),
                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                Colour = colourProvider.Colour0,
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Selected.BindValueChanged(s =>
            {
                border.FadeTo(s.NewValue ? 1 : 0, 150, Easing.OutQuint);
                selection.FadeTo(s.NewValue ? 1 : 0, 150, Easing.OutQuint);
            }, true);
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

        internal static Drawable CreateAutoUpdatingBadge(OverlayColourProvider colourProvider) => new Container
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            AutoSizeAxes = Axes.Both,
            Masking = true,
            CornerRadius = 9,
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = OnlineCollectionFilterEngine.VIOLET_ACCENT_COLOUR.Opacity(0.18f),
                },
                new OsuSpriteText
                {
                    Margin = new MarginPadding { Horizontal = 8, Vertical = 3 },
                    Text = ScosuCollectionsStrings.AutoUpdating,
                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                    Colour = colourProvider.Content1,
                },
            },
        };

        internal static Drawable CreateOwner(APIBeatmapCollection collection, OverlayColourProvider colourProvider)
            => new OnlineCollectionOwnerDisplay(collection, colourProvider);

        internal static Drawable CreatePrivacyBadge(bool isPublic, OverlayColourProvider colourProvider)
        {
            var contentColour = isPublic ? Color4Extensions.FromHex(@"82eed0") : colourProvider.Content2;
            var badgeColour = isPublic ? contentColour.Opacity(0.12f) : Color4.Black.Opacity(0.25f);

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
                        Padding = new MarginPadding { Horizontal = 9, Vertical = 5 },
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
                                Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                                Colour = contentColour,
                            },
                        },
                    },
                },
            };
        }

        private partial class OnlineCollectionOwnerDisplay : OsuClickableContainer
        {
            private readonly APIBeatmapCollection collection;
            private readonly OverlayColourProvider colourProvider;
            private readonly bool canOpenProfile;
            private TruncatingSpriteText nameText = null!;

            [Resolved]
            private UserProfileOverlay? profileOverlay { get; set; }

            [Resolved]
            private OsuGame? game { get; set; }

            public override LocalisableString TooltipText => canOpenProfile ? OnlineBeatmapCollectionStrings.ViewProfile : default;

            public OnlineCollectionOwnerDisplay(APIBeatmapCollection collection, OverlayColourProvider colourProvider)
            {
                this.collection = collection;
                this.colourProvider = colourProvider;
                canOpenProfile = collection.OwnerId is > 0 and <= int.MaxValue;

                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;
                AutoSizeAxes = Axes.Both;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                var owner = new APIUser
                {
                    Id = canOpenProfile ? (int)collection.OwnerId : 0,
                    Username = collection.OwnerName,
                };

                Child = new FillFlowContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(5, 0),
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Size = new Vector2(18),
                            Masking = true,
                            Child = new DelayedLoadWrapper(() => new DrawableAvatar(owner) { FillMode = FillMode.Fill }, 100)
                            {
                                RelativeSizeAxes = Axes.Both,
                            },
                        },
                        nameText = new TruncatingSpriteText
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Text = collection.OwnerName,
                            Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                            Colour = colourProvider.Content2,
                            MaxWidth = 130,
                        },
                    },
                };

                if (canOpenProfile)
                {
                    Action = () =>
                    {
                        if (profileOverlay != null)
                            profileOverlay.ShowUser(owner);
                        else
                            game?.ShowUser(owner);
                    };
                }
                else
                {
                    Enabled.Value = false;
                }
            }

            protected override bool OnHover(HoverEvent e)
            {
                if (canOpenProfile)
                    nameText.FadeColour(Color4.White, 120, Easing.OutQuint);

                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                if (canOpenProfile)
                    nameText.FadeColour(colourProvider.Content2, 120, Easing.OutQuint);

                base.OnHoverLost(e);
            }
        }

        private partial class FavouritePillButton : OsuClickableContainer, IHasTooltip
        {
            private static readonly Color4 favourite_colour = Color4Extensions.FromHex(@"ff66aa");

            private readonly OverlayColourProvider colourProvider;
            private bool isFavourite;
            private int count;
            private bool pending;

            private Box background = null!;
            private Box hoverLayer = null!;
            private SpriteIcon icon = null!;
            private OsuSpriteText countText = null!;

            public override LocalisableString TooltipText => isFavourite ? OnlineBeatmapCollectionStrings.Unfavourite : OnlineBeatmapCollectionStrings.Favourite;

            public FavouritePillButton(bool isFavourite, int count, OverlayColourProvider colourProvider)
            {
                this.isFavourite = isFavourite;
                this.count = Math.Max(0, count);
                this.colourProvider = colourProvider;

                AutoSizeAxes = Axes.X;
                Height = 24;
                Masking = true;
                CornerRadius = 12;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                Children = new Drawable[]
                {
                    background = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                    },
                    hoverLayer = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = Color4.White,
                        Alpha = 0,
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(4, 0),
                        Padding = new MarginPadding { Horizontal = 8 },
                        Children = new Drawable[]
                        {
                            icon = new SpriteIcon
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(11),
                            },
                            countText = new OsuSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold),
                            },
                        },
                    },
                };

                applyState();
            }

            public void UpdateState(bool isFavourite, int count, bool pending)
            {
                this.isFavourite = isFavourite;
                this.count = Math.Max(0, count);
                this.pending = pending;

                if (IsLoaded)
                    applyState();
            }

            private void applyState()
            {
                Enabled.Value = !pending;
                var foreground = isFavourite ? favourite_colour : colourProvider.Content2;
                icon.Icon = isFavourite ? FontAwesome.Solid.Heart : FontAwesome.Regular.Heart;
                icon.Colour = foreground;
                countText.Text = OnlineBeatmapCollectionStrings.FormatCompactCount(count);
                countText.Colour = foreground;
                background.Colour = isFavourite ? favourite_colour.Opacity(0.16f) : Color4.Black.Opacity(0.25f);
                this.FadeTo(pending ? 0.6f : 1f, 100, Easing.OutQuint);
            }

            protected override bool OnHover(HoverEvent e)
            {
                hoverLayer.FadeTo(0.08f, 120, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                hoverLayer.FadeOut(120, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }
    }

    /// <summary>
    /// Displays the background of a collection's chosen or automatic cover beatmap set,
    /// falling back gracefully to a subtle violet placeholder when empty or unavailable.
    /// </summary>
    public partial class OnlineCollectionCover : CompositeDrawable
    {
        private readonly long beatmapSetId;
        private readonly Color4? accent;

        public bool HasLoadedTexture { get; private set; }

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public OnlineCollectionCover(long beatmapSetId, Color4? accent = null)
        {
            this.beatmapSetId = beatmapSetId;
            this.accent = accent;
        }

        public OnlineCollectionCover(APIBeatmapCollection collection)
            : this(collection.CoverBeatmapSetId)
        {
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            AddInternal(new Box
            {
                RelativeSizeAxes = Axes.Both,
                Colour = accent.HasValue
                    ? ColourInfo.GradientHorizontal(accent.Value.Darken(0.55f), colourProvider.Dark5)
                    : ColourInfo.GradientHorizontal(colourProvider.Dark3, colourProvider.Dark5),
            });

            AddInternal(new SpriteIcon
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(22),
                Icon = FontAwesome.Solid.CompactDisc,
                Colour = colourProvider.Content2.Opacity(0.45f),
            });

            if (beatmapSetId <= 0)
                return;

            AddInternal(new DelayedLoadUnloadWrapper(() => new CoverSprite(beatmapSetId, loaded => HasLoadedTexture = loaded)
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
            private readonly Action<bool> onTextureResolved;

            public CoverSprite(long beatmapSetId, Action<bool> onTextureResolved)
            {
                this.beatmapSetId = beatmapSetId;
                this.onTextureResolved = onTextureResolved;
                FillMode = FillMode.Fill;
                Anchor = Anchor.Centre;
                Origin = Anchor.Centre;
                AlwaysPresent = true;
            }

            [BackgroundDependencyLoader]
            private void load(LargeTextureStore textures)
            {
                Texture = textures.Get($@"https://assets.ppy.sh/beatmaps/{beatmapSetId}/covers/card@2x.jpg");
                onTextureResolved(Texture != null);
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                if (Texture != null)
                    this.FadeInFromZero(250, Easing.OutQuint);
                else
                    Alpha = 0;
            }
        }
    }
}
