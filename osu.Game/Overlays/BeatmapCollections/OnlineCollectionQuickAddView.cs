// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Input;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Lets the logged-in player quickly add the currently selected difficulty to any of their existing online collections,
    /// or create a new named collection seeded with that difficulty.
    /// </summary>
    public partial class OnlineCollectionQuickAddView : CompositeDrawable
    {
        private readonly APIBeatmapCollectionBeatmap beatmap;

        public Action<APIBeatmapCollectionBeatmap>? CreateNewRequested { get; init; }
        public Action<long>? BeatmapAddedToCollection { get; init; }
        public Action? Close { get; init; }

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private readonly List<APIBeatmapCollection> collections = new List<APIBeatmapCollection>();
        private readonly HashSet<long> addedCollectionIds = new HashSet<long>();
        private readonly HashSet<long> pendingCollectionIds = new HashSet<long>();

        private FillFlowContainer listFlow = null!;
        private LoadingSpinner spinner = null!;
        private OsuSpriteText statusText = null!;
        private OsuSpriteText errorText = null!;
        private RoundedButton loadMoreButton = null!;

        private int currentPage = 1;
        private bool hasMore;
        private int requestGeneration;
        private GetMyBeatmapCollectionsRequest? activeListRequest;
        private bool disposed;

        public OnlineCollectionQuickAddView(APIBeatmapCollectionBeatmap beatmap)
        {
            this.beatmap = beatmap;
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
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
                            Padding = new MarginPadding { Horizontal = 16, Top = 10, Bottom = 8 },
                            Children = new Drawable[]
                            {
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 3),
                                    Children = new Drawable[]
                                    {
                                        new OsuSpriteText
                                        {
                                            Text = OnlineBeatmapCollectionStrings.QuickAddTitle,
                                            Font = OsuFont.GetFont(size: 18, weight: FontWeight.SemiBold),
                                            Colour = colourProvider.Content1,
                                        },
                                        new TruncatingSpriteText
                                        {
                                            Text = beatmap.ToString(),
                                            Font = OsuFont.GetFont(size: 13),
                                            Colour = colourProvider.Highlight1,
                                            MaxWidth = 560,
                                        },
                                    },
                                },
                                new RoundedButton
                                {
                                    Anchor = Anchor.CentreRight,
                                    Origin = Anchor.CentreRight,
                                    Width = 96,
                                    Height = 32,
                                    Text = OnlineBeatmapCollectionStrings.Done,
                                    Action = () => Close?.Invoke(),
                                },
                            },
                        },
                    },
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding { Horizontal = 16, Bottom = 10 },
                            Child = new RoundedButton
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 36,
                                Text = OnlineBeatmapCollectionStrings.QuickAddCreateNew,
                                BackgroundColour = colourProvider.Colour3,
                                Action = () => CreateNewRequested?.Invoke(beatmap),
                            },
                        },
                    },
                    new Drawable[]
                    {
                        errorText = new OsuSpriteText
                        {
                            RelativeSizeAxes = Axes.X,
                            Padding = new MarginPadding { Horizontal = 16, Bottom = 6 },
                            Font = OsuFont.GetFont(size: 13),
                            Colour = colours.Red1,
                            Alpha = 0,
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
                                    Padding = new MarginPadding { Horizontal = 16, Bottom = 10 },
                                    Child = new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FillDirection.Vertical,
                                        Spacing = new Vector2(0, 10),
                                        Children = new Drawable[]
                                        {
                                            listFlow = new FillFlowContainer
                                            {
                                                RelativeSizeAxes = Axes.X,
                                                AutoSizeAxes = Axes.Y,
                                                Direction = FillDirection.Vertical,
                                                Spacing = new Vector2(0, 6),
                                            },
                                            loadMoreButton = new RoundedButton
                                            {
                                                Anchor = Anchor.TopCentre,
                                                Origin = Anchor.TopCentre,
                                                Width = 160,
                                                Height = 32,
                                                Text = OnlineBeatmapCollectionStrings.LoadMore,
                                                Alpha = 0,
                                                Action = () => fetchPage(collections.Count == 0 ? 1 : currentPage + 1),
                                            },
                                        },
                                    },
                                },
                                spinner = new LoadingSpinner
                                {
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Size = new Vector2(36),
                                },
                                statusText = new OsuSpriteText
                                {
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Font = OsuFont.GetFont(size: 14),
                                    Colour = colourProvider.Content2,
                                    Alpha = 0,
                                },
                            },
                        },
                    },
                },
            };

            fetchPage(1);
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.Escape)
            {
                Close?.Invoke();
                return true;
            }

            return base.OnKeyDown(e);
        }

        private void fetchPage(int page)
        {
            activeListRequest?.Cancel();
            int generation = ++requestGeneration;

            if (page == 1)
            {
                collections.Clear();
                listFlow.Clear();
                statusText.Alpha = 0;
                errorText.Alpha = 0;
                spinner.Show();
            }

            if (page == 1)
                loadMoreButton.Alpha = 0;
            else
            {
                errorText.Alpha = 0;
                loadMoreButton.Text = OnlineBeatmapCollectionStrings.LoadingMore;
                loadMoreButton.Enabled.Value = false;
            }

            var request = new GetMyBeatmapCollectionsRequest(page);
            activeListRequest = request;

            request.Success += response => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                spinner.Hide();
                currentPage = page;
                hasMore = response.HasMore;

                foreach (var item in response.Collections)
                {
                    if (collections.All(c => c.Id != item.Id))
                        collections.Add(item);
                }

                rebuildRows();
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed || generation != requestGeneration)
                    return;

                spinner.Hide();

                if (collections.Count == 0)
                {
                    statusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(request, error, OnlineBeatmapCollectionStrings.LoadFailed);
                    statusText.Alpha = 1;
                }
                else
                {
                    errorText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(request, error, OnlineBeatmapCollectionStrings.ActionFailed);
                    errorText.Alpha = 1;
                }

                showLoadMore(OnlineBeatmapCollectionStrings.Retry);
            });

            api.Queue(request);
        }

        private void rebuildRows()
        {
            listFlow.Clear();

            if (collections.Count == 0)
            {
                statusText.Text = OnlineBeatmapCollectionStrings.QuickAddEmpty;
                statusText.Alpha = 1;
                loadMoreButton.Alpha = 0;
                return;
            }

            statusText.Alpha = 0;

            foreach (var collection in collections)
                listFlow.Add(createCollectionRow(collection));

            // Rows are also rebuilt while a page is in flight (adding a map). Leave the button alone then.
            if (activeListRequest?.CompletionState != APIRequestCompletionState.Waiting)
            {
                if (hasMore)
                    showLoadMore(OnlineBeatmapCollectionStrings.LoadMore);
                else
                    loadMoreButton.Alpha = 0;
            }
        }

        private void showLoadMore(LocalisableString text)
        {
            loadMoreButton.Text = text;
            loadMoreButton.Enabled.Value = true;
            loadMoreButton.Alpha = 1;
        }

        private Drawable createCollectionRow(APIBeatmapCollection collection)
        {
            bool isAdded = addedCollectionIds.Contains(collection.Id);
            bool isPending = pendingCollectionIds.Contains(collection.Id);
            bool isFull = collection.IsFull && !isAdded;

            var button = new RoundedButton
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Width = 92,
                Height = 28,
                Text = isAdded
                    ? OnlineBeatmapCollectionStrings.Added
                    : isFull
                        ? OnlineBeatmapCollectionStrings.Full
                        : OnlineBeatmapCollectionStrings.Add,
                Enabled = { Value = !isAdded && !isPending && !isFull },
                Action = () => addToCollection(collection),
            };

            if (isAdded)
                button.BackgroundColour = colours.Green3;

            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 50,
                Masking = true,
                CornerRadius = 6,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = colourProvider.Background3,
                    },
                    new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding { Left = 14, Right = 114 },
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 3),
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
                                        Text = collection.Name,
                                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                        Colour = colourProvider.Content1,
                                        MaxWidth = 380,
                                    },
                                    DrawableOnlineCollectionCard.CreatePrivacyBadge(collection.IsPublic, colourProvider),
                                },
                            },
                            new OsuSpriteText
                            {
                                Text = OnlineBeatmapCollectionStrings.BeatmapCountOfMax(collection.BeatmapCount),
                                Font = OsuFont.GetFont(size: 12),
                                Colour = colourProvider.Content2,
                            },
                        },
                    },
                    new Container
                    {
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        AutoSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Right = 12 },
                        Child = button,
                    },
                },
            };
        }

        private void addToCollection(APIBeatmapCollection collection)
        {
            if (addedCollectionIds.Contains(collection.Id) || pendingCollectionIds.Contains(collection.Id) || collection.IsFull)
                return;

            errorText.Alpha = 0;
            pendingCollectionIds.Add(collection.Id);
            rebuildRows();

            var request = new AddBeatmapToCollectionRequest(collection.Id, beatmap.Id);
            request.Success += () => Schedule(() =>
            {
                if (disposed)
                    return;

                pendingCollectionIds.Remove(collection.Id);

                if (addedCollectionIds.Add(collection.Id))
                    collection.BeatmapCount++;

                BeatmapAddedToCollection?.Invoke(collection.Id);
                rebuildRows();
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed)
                    return;

                pendingCollectionIds.Remove(collection.Id);
                errorText.Text = OnlineBeatmapCollectionStrings.DescribeActionError(error);
                errorText.Alpha = 1;
                rebuildRows();
            });

            api.Queue(request);
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            activeListRequest?.Cancel();
            base.Dispose(isDisposing);
        }
    }
}
