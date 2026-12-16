// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Displays an online beatmap collection's metadata, actions (copy share link for public, add/remove beatmaps, edit, delete for owner),
    /// and its beatmaps in insertion order.
    /// </summary>
    public partial class OnlineCollectionDetailView : CompositeDrawable
    {
        public enum DetailStatus
        {
            Loading,
            Loaded,
            Failed,
        }

        public readonly long CollectionId;
        private readonly APIBeatmapCollectionBeatmap? currentDifficulty;
        private readonly Func<long[], HashSet<long>> findLocalIds;

        public APIBeatmapCollectionDetail? Detail { get; private set; }
        public DetailStatus Status { get; private set; } = DetailStatus.Loading;

        public Action? Back { get; init; }
        public Action<APIBeatmapCollectionBeatmap>? Navigate { get; init; }
        public Action<APIBeatmapCollectionDetail>? CopyShareLink { get; init; }
        public Action<APIBeatmapCollectionDetail>? EditRequested { get; init; }
        public Action<APIBeatmapCollectionDetail>? AddBeatmapsRequested { get; init; }
        public Action<APIBeatmapCollectionDetail>? DeleteRequested { get; init; }
        public Action<APIBeatmapCollectionDetail>? DetailChanged { get; init; }

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        [Resolved]
        private RulesetStore? rulesets { get; set; }

        private Container contentContainer = null!;
        private LoadingSpinner spinner = null!;
        private Container errorContainer = null!;
        private OsuScrollContainer? beatmapScroll;
        private FillFlowContainer? beatmapFlow;
        private OsuSpriteText? actionErrorText;
        private RoundedButton? copyLinkButton;

        private readonly List<DrawableCollectionBeatmapRow> rows = new List<DrawableCollectionBeatmapRow>();
        private readonly HashSet<long> removingBeatmapIds = new HashSet<long>();
        private bool addingCurrent;
        private int selectedIndex = -1;
        private int requestGeneration;
        private GetBeatmapCollectionRequest? activeRequest;
        private bool disposed;

        public bool IsOwn => Detail != null && api.IsLoggedIn && api.LocalUser.Value.OnlineID == Detail.OwnerId;

        public DrawableCollectionBeatmapRow? SelectedRow => selectedIndex >= 0 && selectedIndex < rows.Count ? rows[selectedIndex] : null;

        public OnlineCollectionDetailView(long collectionId, APIBeatmapCollectionBeatmap? currentDifficulty, Func<long[], HashSet<long>> findLocalIds, APIBeatmapCollectionDetail? initialDetail = null)
        {
            CollectionId = collectionId;
            this.currentDifficulty = currentDifficulty;
            this.findLocalIds = findLocalIds;
            Detail = initialDetail;

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                contentContainer = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                },
                spinner = new LoadingSpinner
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Size = new Vector2(40),
                },
                errorContainer = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Alpha = 0,
                    Child = new FillFlowContainer
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 12),
                        Children = new Drawable[]
                        {
                            new OsuSpriteText
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                Text = OnlineBeatmapCollectionStrings.DetailLoadFailed,
                                Font = OsuFont.GetFont(size: 16),
                                Colour = colourProvider.Content2,
                            },
                            new FillFlowContainer
                            {
                                Anchor = Anchor.TopCentre,
                                Origin = Anchor.TopCentre,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(10, 0),
                                Children = new Drawable[]
                                {
                                    new RoundedButton
                                    {
                                        Width = 110,
                                        Height = 32,
                                        Text = OnlineBeatmapCollectionStrings.Retry,
                                        Action = Fetch,
                                    },
                                    new RoundedButton
                                    {
                                        Width = 110,
                                        Height = 32,
                                        Text = OnlineBeatmapCollectionStrings.Back,
                                        Action = () => Back?.Invoke(),
                                    },
                                },
                            },
                        },
                    },
                },
            };

            if (Detail != null)
            {
                Status = DetailStatus.Loaded;
                rebuildView();
            }
            else
            {
                Fetch();
            }
        }

        public void ApplyUpdatedDetail(APIBeatmapCollectionDetail detail)
        {
            Detail = detail;
            Status = DetailStatus.Loaded;
            spinner.Hide();
            errorContainer.Alpha = 0;
            rebuildView();
            DetailChanged?.Invoke(detail);
        }

        public void ApplyBeatmapAdded(APIBeatmapCollectionBeatmap beatmap)
        {
            if (Detail == null)
                return;

            if (Detail.Beatmaps.All(b => b.Id != beatmap.Id))
            {
                Detail.Beatmaps.Add(beatmap);
                Detail.BeatmapCount = Detail.Beatmaps.Count;

                if (Detail.CoverBeatmapSetId <= 0 && beatmap.BeatmapSetId > 0)
                    Detail.CoverBeatmapSetId = beatmap.BeatmapSetId;

                rebuildView();
                DetailChanged?.Invoke(Detail);
            }
        }

        public void Fetch()
        {
            activeRequest?.Cancel();
            int generation = ++requestGeneration;

            Status = DetailStatus.Loading;
            contentContainer.Clear();
            rows.Clear();
            selectedIndex = -1;
            errorContainer.Alpha = 0;
            spinner.Show();

            var request = new GetBeatmapCollectionRequest(CollectionId);
            activeRequest = request;

            request.Success += detail => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                Detail = detail;
                Status = DetailStatus.Loaded;
                spinner.Hide();
                rebuildView();
            });
            request.Failure += _ => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                Status = DetailStatus.Failed;
                spinner.Hide();
                errorContainer.Alpha = 1;
            });

            api.Queue(request);
        }

        private void rebuildView()
        {
            contentContainer.Clear();
            rows.Clear();
            selectedIndex = -1;

            if (Detail == null)
                return;

            var detail = Detail;
            bool isOwn = IsOwn;

            var actionButtons = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(8, 8),
            };

            if (detail.IsPublic && CopyShareLink != null)
            {
                copyLinkButton = new RoundedButton
                {
                    Width = 112,
                    Height = 30,
                    Text = OnlineBeatmapCollectionStrings.CopyShareLink,
                    Action = () =>
                    {
                        CopyShareLink(detail);
                        if (copyLinkButton != null)
                        {
                            copyLinkButton.Text = OnlineBeatmapCollectionStrings.LinkCopied;
                            Scheduler.AddDelayed(() =>
                            {
                                if (!disposed && copyLinkButton != null)
                                    copyLinkButton.Text = OnlineBeatmapCollectionStrings.CopyShareLink;
                            }, 1500);
                        }
                    },
                };
                actionButtons.Add(copyLinkButton);
            }
            else
            {
                copyLinkButton = null;
            }

            if (isOwn)
            {
                if (currentDifficulty != null && currentDifficulty.Id > 0)
                {
                    bool alreadyIn = detail.Beatmaps.Any(b => b.Id == currentDifficulty.Id);
                    bool full = detail.IsFull && !alreadyIn;

                    var addCurrentBtn = new RoundedButton
                    {
                        Width = 176,
                        Height = 30,
                        Text = alreadyIn
                            ? OnlineBeatmapCollectionStrings.Added
                            : full
                                ? OnlineBeatmapCollectionStrings.Full
                                : OnlineBeatmapCollectionStrings.AddCurrentDifficulty,
                        Enabled = { Value = !alreadyIn && !full && !addingCurrent },
                        Action = addCurrentDifficulty,
                    };

                    if (alreadyIn)
                        addCurrentBtn.BackgroundColour = colours.Green3;
                    else if (!full)
                        addCurrentBtn.BackgroundColour = colours.Green3;

                    actionButtons.Add(addCurrentBtn);
                }

                actionButtons.Add(new RoundedButton
                {
                    Width = 124,
                    Height = 30,
                    Text = OnlineBeatmapCollectionStrings.AddBeatmap,
                    Enabled = { Value = !detail.IsFull },
                    Action = () => AddBeatmapsRequested?.Invoke(detail),
                });

                actionButtons.Add(new RoundedButton
                {
                    Width = 86,
                    Height = 30,
                    Text = OnlineBeatmapCollectionStrings.Edit,
                    Action = () => EditRequested?.Invoke(detail),
                });

                actionButtons.Add(new RoundedButton
                {
                    Width = 92,
                    Height = 30,
                    Text = OnlineBeatmapCollectionStrings.Delete,
                    BackgroundColour = colours.Red3,
                    Action = () => DeleteRequested?.Invoke(detail),
                });
            }

            var headerTextFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
                Children = new Drawable[]
                {
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(10, 0),
                        Children = new Drawable[]
                        {
                            new RoundedButton
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Width = 80,
                                Height = 28,
                                Text = OnlineBeatmapCollectionStrings.Back,
                                Action = () => Back?.Invoke(),
                            },
                            new TruncatingSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = detail.Name,
                                Font = OsuFont.GetFont(size: 20, weight: FontWeight.SemiBold),
                                Colour = Color4.White,
                                MaxWidth = 520,
                            },
                            DrawableOnlineCollectionCard.CreatePrivacyBadge(detail.IsPublic, colourProvider, colours),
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
                            new OsuSpriteText
                            {
                                Text = OnlineBeatmapCollectionStrings.OwnerBy(detail.OwnerName),
                                Font = OsuFont.GetFont(size: 13),
                                Colour = colourProvider.Content1,
                            },
                            new OsuSpriteText
                            {
                                Text = @"•",
                                Font = OsuFont.GetFont(size: 13),
                                Colour = colourProvider.Content2,
                            },
                            new OsuSpriteText
                            {
                                Text = OnlineBeatmapCollectionStrings.BeatmapCountOfMax(detail.BeatmapCount),
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Highlight1,
                            },
                        },
                    },
                },
            };

            if (!string.IsNullOrWhiteSpace(detail.Description))
            {
                headerTextFlow.Add(new OsuTextFlowContainer(s =>
                {
                    s.Font = OsuFont.GetFont(size: 13);
                    s.Colour = colourProvider.Content1;
                })
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Text = detail.Description,
                });
            }

            headerTextFlow.Add(actionButtons);

            var localIds = findLocalIds(detail.Beatmaps.Select(b => b.Id).ToArray());

            beatmapFlow = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
            };

            if (detail.Beatmaps.Count == 0)
            {
                beatmapFlow.Add(new Container
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 140,
                    Child = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = OnlineBeatmapCollectionStrings.EmptyCollectionBeatmaps,
                        Font = OsuFont.GetFont(size: 15),
                        Colour = colourProvider.Content2,
                    },
                });
            }
            else
            {
                foreach (var beatmap in detail.Beatmaps)
                {
                    var row = new DrawableCollectionBeatmapRow(beatmap, localIds.Contains(beatmap.Id), isOwn, removingBeatmapIds.Contains(beatmap.Id), rulesets)
                    {
                        Navigate = b => Navigate?.Invoke(b),
                        Remove = isOwn ? removeBeatmap : null,
                        RequestSelect = selectRow,
                    };
                    rows.Add(row);
                    beatmapFlow.Add(row);
                }

                selectIndex(0, scroll: false);
            }

            contentContainer.Child = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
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
                            Masking = true,
                            Children = new Drawable[]
                            {
                                new OnlineCollectionCover(detail.CoverBeatmapSetId)
                                {
                                    RelativeSizeAxes = Axes.Both,
                                },
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = ColourInfo.GradientVertical(colourProvider.Background5.Opacity(0.72f), colourProvider.Background5.Opacity(0.95f)),
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Padding = new MarginPadding { Horizontal = 24, Vertical = 16 },
                                    Child = headerTextFlow,
                                },
                            },
                        },
                    },
                    new Drawable[]
                    {
                        actionErrorText = new OsuSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Padding = new MarginPadding { Horizontal = 24, Top = 6 },
                            Font = OsuFont.GetFont(size: 13),
                            Colour = colours.Red1,
                            Alpha = 0,
                        },
                    },
                    new Drawable[]
                    {
                        beatmapScroll = new OsuScrollContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Horizontal = 24, Vertical = 12 },
                            Child = beatmapFlow,
                        },
                    },
                },
            };
        }

        private void addCurrentDifficulty()
        {
            if (Detail == null || currentDifficulty == null || currentDifficulty.Id <= 0 || addingCurrent || Detail.IsFull)
                return;

            if (Detail.Beatmaps.Any(b => b.Id == currentDifficulty.Id))
                return;

            addingCurrent = true;
            if (actionErrorText != null)
                actionErrorText.Alpha = 0;

            var beatmapToAdd = currentDifficulty;
            var request = new AddBeatmapToCollectionRequest(Detail.Id, beatmapToAdd.Id);
            request.Success += () => Schedule(() =>
            {
                if (disposed)
                    return;

                addingCurrent = false;
                ApplyBeatmapAdded(beatmapToAdd);
            });
            request.Failure += _ => Schedule(() =>
            {
                if (disposed)
                    return;

                addingCurrent = false;
                if (actionErrorText != null)
                {
                    actionErrorText.Text = OnlineBeatmapCollectionStrings.ActionFailed;
                    actionErrorText.Alpha = 1;
                }
            });

            api.Queue(request);
        }

        private void removeBeatmap(APIBeatmapCollectionBeatmap beatmap)
        {
            if (Detail == null || removingBeatmapIds.Contains(beatmap.Id))
                return;

            removingBeatmapIds.Add(beatmap.Id);
            if (actionErrorText != null)
                actionErrorText.Alpha = 0;

            rebuildView();

            var request = new RemoveBeatmapFromCollectionRequest(Detail.Id, beatmap.Id);
            request.Success += () => Schedule(() =>
            {
                if (disposed || Detail == null)
                    return;

                removingBeatmapIds.Remove(beatmap.Id);
                Detail.Beatmaps.RemoveAll(b => b.Id == beatmap.Id);
                Detail.BeatmapCount = Detail.Beatmaps.Count;
                Detail.CoverBeatmapSetId = Detail.Beatmaps.FirstOrDefault()?.BeatmapSetId ?? 0;

                rebuildView();
                DetailChanged?.Invoke(Detail);
            });
            request.Failure += _ => Schedule(() =>
            {
                if (disposed)
                    return;

                removingBeatmapIds.Remove(beatmap.Id);
                rebuildView();
                if (actionErrorText != null)
                {
                    actionErrorText.Text = OnlineBeatmapCollectionStrings.ActionFailed;
                    actionErrorText.Alpha = 1;
                }
            });

            api.Queue(request);
        }

        private void selectRow(DrawableCollectionBeatmapRow row)
        {
            int idx = rows.IndexOf(row);
            if (idx >= 0)
                selectIndex(idx, scroll: false);
        }

        private void selectIndex(int index, bool scroll)
        {
            if (rows.Count == 0)
            {
                selectedIndex = -1;
                return;
            }

            index = Math.Clamp(index, 0, rows.Count - 1);

            if (selectedIndex >= 0 && selectedIndex < rows.Count)
                rows[selectedIndex].Selected.Value = false;

            selectedIndex = index;
            rows[selectedIndex].Selected.Value = true;

            if (scroll)
                beatmapScroll?.ScrollIntoView(rows[selectedIndex]);
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            switch (e.Key)
            {
                case Key.Escape:
                    Back?.Invoke();
                    return true;

                case Key.Up:
                    if (rows.Count > 0)
                    {
                        selectIndex(selectedIndex <= 0 ? rows.Count - 1 : selectedIndex - 1, scroll: true);
                        return true;
                    }

                    break;

                case Key.Down:
                    if (rows.Count > 0)
                    {
                        selectIndex(selectedIndex >= rows.Count - 1 ? 0 : selectedIndex + 1, scroll: true);
                        return true;
                    }

                    break;

                case Key.Enter:
                case Key.KeypadEnter:
                    if (SelectedRow != null)
                    {
                        Navigate?.Invoke(SelectedRow.Beatmap);
                        return true;
                    }

                    break;
            }

            return base.OnKeyDown(e);
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            activeRequest?.Cancel();
            base.Dispose(isDisposing);
        }

        public partial class DrawableCollectionBeatmapRow : CompositeDrawable
        {
            public readonly APIBeatmapCollectionBeatmap Beatmap;
            public readonly bool IsLocal;
            public readonly bool IsOwn;
            private readonly bool isRemoving;
            private readonly RulesetStore? rulesets;

            public readonly BindableBool Selected = new BindableBool();

            public Action<APIBeatmapCollectionBeatmap>? Navigate { get; init; }
            public Action<APIBeatmapCollectionBeatmap>? Remove { get; init; }
            public Action<DrawableCollectionBeatmapRow>? RequestSelect { get; init; }

            private Container border = null!;
            private Box hoverLayer = null!;

            [Resolved]
            private OverlayColourProvider colourProvider { get; set; } = null!;

            public DrawableCollectionBeatmapRow(APIBeatmapCollectionBeatmap beatmap, bool isLocal, bool isOwn, bool isRemoving, RulesetStore? rulesets)
            {
                Beatmap = beatmap;
                IsLocal = isLocal;
                IsOwn = isOwn;
                this.isRemoving = isRemoving;
                this.rulesets = rulesets;

                RelativeSizeAxes = Axes.X;
                Height = 64;
            }

            [BackgroundDependencyLoader]
            private void load(OsuColour colours)
            {
                var actions = new FillFlowContainer
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Padding = new MarginPadding { Right = 12 },
                    Children = new Drawable[]
                    {
                        new RoundedButton
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            Width = 92,
                            Height = 28,
                            Text = IsLocal ? OnlineBeatmapCollectionStrings.Open : OnlineBeatmapCollectionStrings.Download,
                            BackgroundColour = IsLocal ? colours.Green3 : colours.BlueDark,
                            Action = () => Navigate?.Invoke(Beatmap),
                        },
                    },
                };

                if (IsOwn && Remove != null)
                {
                    actions.Add(new IconButton
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Icon = FontAwesome.Solid.Times,
                        TooltipText = OnlineBeatmapCollectionStrings.Remove,
                        Enabled = { Value = !isRemoving },
                        Action = () => Remove(Beatmap),
                    });
                }

                Drawable rulesetDrawable;
                var rulesetInfo = rulesets?.GetRuleset(Beatmap.Ruleset);
                if (rulesetInfo != null)
                {
                    rulesetDrawable = rulesetInfo.CreateInstance().CreateIcon();
                    rulesetDrawable.Size = new Vector2(14);
                    rulesetDrawable.Anchor = Anchor.CentreLeft;
                    rulesetDrawable.Origin = Anchor.CentreLeft;
                    rulesetDrawable.Colour = colourProvider.Content1;
                }
                else
                {
                    rulesetDrawable = new SpriteIcon
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Size = new Vector2(12),
                        Icon = FontAwesome.Solid.Music,
                        Colour = colourProvider.Content2,
                    };
                }

                InternalChild = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Masking = true,
                    CornerRadius = 6,
                    Children = new Drawable[]
                    {
                        new Box
                        {
                            RelativeSizeAxes = Axes.Both,
                            Colour = colourProvider.Background3,
                        },
                        new Container
                        {
                            Width = 96,
                            RelativeSizeAxes = Axes.Y,
                            Masking = true,
                            Children = new Drawable[]
                            {
                                new OnlineCollectionCover(Beatmap.BeatmapSetId)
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
                        new FillFlowContainer
                        {
                            Anchor = Anchor.CentreLeft,
                            Origin = Anchor.CentreLeft,
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding { Left = 104, Right = IsOwn ? 156 : 118 },
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 4),
                            Children = new Drawable[]
                            {
                                new TruncatingSpriteText
                                {
                                    RelativeSizeAxes = Axes.X,
                                    Text = $@"{Beatmap.Artist} - {Beatmap.Title}",
                                    Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                    Colour = colourProvider.Content1,
                                },
                                new FillFlowContainer
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Horizontal,
                                    Spacing = new Vector2(6, 0),
                                    Children = new Drawable[]
                                    {
                                        rulesetDrawable,
                                        new StarRatingDisplay(new StarDifficulty(Beatmap.Stars, 0), StarRatingDisplaySize.Small)
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                        },
                                        new TruncatingSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Text = $@"[{Beatmap.Difficulty}]",
                                            Font = OsuFont.GetFont(size: 12),
                                            Colour = colourProvider.Content2,
                                            MaxWidth = 260,
                                        },
                                    },
                                },
                            },
                        },
                        actions,
                        border = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 6,
                            BorderThickness = 2,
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
                hoverLayer.FadeTo(0.05f, 150, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                hoverLayer.FadeOut(150, Easing.OutQuint);
            }

            protected override bool OnClick(ClickEvent e)
            {
                RequestSelect?.Invoke(this);
                Navigate?.Invoke(Beatmap);
                return true;
            }
        }
    }
}
