// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;
using Realms;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Searches installed online beatmaps and adds them one by one to an owned online collection.
    /// </summary>
    public partial class OnlineCollectionBeatmapPicker : CompositeDrawable
    {
        private const int max_results = 60;

        private readonly APIBeatmapCollectionDetail collection;
        private readonly HashSet<long> existingBeatmapIds;
        private readonly HashSet<long> pendingBeatmapIds = new HashSet<long>();
        private int currentCount;

        public Action<APIBeatmapCollectionBeatmap>? BeatmapAdded { get; init; }
        public Action? Close { get; init; }

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        private BasicSearchTextBox searchBox = null!;
        private FillFlowContainer resultsFlow = null!;
        private OsuSpriteText statusText = null!;
        private OsuSpriteText countText = null!;
        private OsuSpriteText errorText = null!;

        private List<LocalCandidate> allCandidates = new List<LocalCandidate>();
        private bool disposed;

        public OnlineCollectionBeatmapPicker(APIBeatmapCollectionDetail collection)
        {
            this.collection = collection;
            existingBeatmapIds = collection.Beatmaps.Select(b => b.Id).ToHashSet();
            currentCount = Math.Max(collection.BeatmapCount, existingBeatmapIds.Count);

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            allCandidates = realm.Run(r => r.All<BeatmapInfo>()
                                            .Filter($@"{nameof(BeatmapInfo.OnlineID)} > 0 AND {nameof(BeatmapInfo.Hidden)} == false AND {nameof(BeatmapInfo.BeatmapSet)}.{nameof(BeatmapSetInfo.DeletePending)} == false")
                                            .AsEnumerable()
                                            .GroupBy(b => b.OnlineID)
                                            .Select(g => g.First())
                                            .Select(b => new LocalCandidate(
                                                b.OnlineID,
                                                b.BeatmapSet?.OnlineID ?? 0,
                                                b.Metadata.Title,
                                                b.Metadata.Artist,
                                                b.DifficultyName,
                                                b.Metadata.Author.Username,
                                                b.StarRating,
                                                b.Ruleset.ShortName,
                                                b.BPM,
                                                b.Length > 0 ? (int)Math.Round(b.Length / 1000.0) : 0))
                                            .OrderBy(c => c.Title, StringComparer.OrdinalIgnoreCase)
                                            .ThenBy(c => c.Stars)
                                            .ToList());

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
                            Padding = new MarginPadding { Horizontal = 16, Top = 10, Bottom = 10 },
                            Children = new Drawable[]
                            {
                                new FillFlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 2),
                                    Children = new Drawable[]
                                    {
                                        new TruncatingSpriteText
                                        {
                                            Text = OnlineBeatmapCollectionStrings.PickerTitle(collection.Name),
                                            Font = OsuFont.GetFont(size: 18, weight: FontWeight.SemiBold),
                                            Colour = colourProvider.Content1,
                                            MaxWidth = 560,
                                        },
                                        countText = new OsuSpriteText
                                        {
                                            Text = OnlineBeatmapCollectionStrings.BeatmapCountOfMax(currentCount),
                                            Font = OsuFont.GetFont(size: 12),
                                            Colour = colourProvider.Highlight1,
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
                            Padding = new MarginPadding { Horizontal = 16, Bottom = 8 },
                            Child = searchBox = new BasicSearchTextBox
                            {
                                RelativeSizeAxes = Axes.X,
                                Height = 36,
                                PlaceholderText = OnlineBeatmapCollectionStrings.SearchBeatmapsPlaceholder,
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
                                    Child = resultsFlow = new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FillDirection.Vertical,
                                        Spacing = new Vector2(0, 6),
                                    },
                                },
                                statusText = new OsuSpriteText
                                {
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Text = OnlineBeatmapCollectionStrings.PickerEmpty,
                                    Font = OsuFont.GetFont(size: 14),
                                    Colour = colourProvider.Content2,
                                    Alpha = 0,
                                },
                            },
                        },
                    },
                },
            };

            searchBox.Current.BindValueChanged(e => populateResults(e.NewValue), true);
        }

        public void FocusSearch() => Schedule(() => GetContainingFocusManager()?.ChangeFocus(searchBox));

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.Escape)
            {
                Close?.Invoke();
                return true;
            }

            return base.OnKeyDown(e);
        }

        private void populateResults(string query)
        {
            resultsFlow.Clear();

            string trimmed = query.Trim();
            IEnumerable<LocalCandidate> matches = allCandidates;

            if (trimmed.Length > 0)
            {
                string[] terms = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                matches = matches.Where(c => terms.All(t => c.Matches(t)));
            }

            var all = matches.ToList();
            var list = all.Take(max_results).ToList();

            statusText.Alpha = list.Count == 0 ? 1 : 0;

            foreach (var candidate in list)
                resultsFlow.Add(createCandidateRow(candidate));

            if (all.Count > list.Count)
            {
                resultsFlow.Add(new OsuSpriteText
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre,
                    Text = OnlineBeatmapCollectionStrings.PickerTruncated(list.Count, all.Count),
                    Font = OsuFont.GetFont(size: 12),
                    Colour = colourProvider.Foreground1,
                });
            }
        }

        private Drawable createCandidateRow(LocalCandidate candidate)
        {
            bool isAdded = existingBeatmapIds.Contains(candidate.Id);
            bool isPending = pendingBeatmapIds.Contains(candidate.Id);
            bool isFull = currentCount >= APIBeatmapCollection.MAX_BEATMAPS;

            var button = new RoundedButton
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                Width = 88,
                Height = 28,
                Text = isAdded
                    ? OnlineBeatmapCollectionStrings.Added
                    : isFull
                        ? OnlineBeatmapCollectionStrings.Full
                        : OnlineBeatmapCollectionStrings.Add,
                Enabled = { Value = !isAdded && !isPending && !isFull },
            };

            if (isAdded)
                button.BackgroundColour = colours.Green3;

            button.Action = () => addCandidate(candidate);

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
                        AutoSizeAxes = Axes.Y,
                        RelativeSizeAxes = Axes.X,
                        Padding = new MarginPadding { Left = 12, Right = 110 },
                        Direction = FillDirection.Vertical,
                        Spacing = new Vector2(0, 3),
                        Children = new Drawable[]
                        {
                            new TruncatingSpriteText
                            {
                                RelativeSizeAxes = Axes.X,
                                Text = $@"{candidate.Artist} - {candidate.Title}",
                                Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                                Colour = colourProvider.Content1,
                            },
                            new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(8, 0),
                                Children = new Drawable[]
                                {
                                    new StarRatingDisplay(new StarDifficulty(candidate.Stars, 0), StarRatingDisplaySize.Small)
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                    },
                                    new TruncatingSpriteText
                                    {
                                        Anchor = Anchor.CentreLeft,
                                        Origin = Anchor.CentreLeft,
                                        Text = $@"[{candidate.Difficulty}]",
                                        Font = OsuFont.GetFont(size: 12),
                                        Colour = colourProvider.Content2,
                                        MaxWidth = 340,
                                    },
                                },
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

        private void addCandidate(LocalCandidate candidate)
        {
            if (existingBeatmapIds.Contains(candidate.Id) || pendingBeatmapIds.Contains(candidate.Id) || currentCount >= APIBeatmapCollection.MAX_BEATMAPS)
                return;

            errorText.Alpha = 0;
            pendingBeatmapIds.Add(candidate.Id);
            populateResults(searchBox.Current.Value);

            var request = new AddBeatmapToCollectionRequest(collection.Id, candidate.Id);
            request.Success += () => Schedule(() =>
            {
                if (disposed)
                    return;

                pendingBeatmapIds.Remove(candidate.Id);

                if (existingBeatmapIds.Add(candidate.Id))
                {
                    currentCount++;
                    countText.Text = OnlineBeatmapCollectionStrings.BeatmapCountOfMax(currentCount);
                    BeatmapAdded?.Invoke(candidate.ToApiBeatmap());
                }

                populateResults(searchBox.Current.Value);
            });
            request.Failure += error => Schedule(() =>
            {
                if (disposed)
                    return;

                pendingBeatmapIds.Remove(candidate.Id);
                errorText.Text = OnlineBeatmapCollectionStrings.DescribeActionError(error);
                errorText.Alpha = 1;
                populateResults(searchBox.Current.Value);
            });

            api.Queue(request);
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            base.Dispose(isDisposing);
        }

        private sealed record LocalCandidate(long Id, long BeatmapSetId, string Title, string Artist, string Difficulty, string Author, double Stars, string Ruleset, double Bpm, int LengthSeconds)
        {
            public bool Matches(string term)
                => Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                   || Artist.Contains(term, StringComparison.OrdinalIgnoreCase)
                   || Difficulty.Contains(term, StringComparison.OrdinalIgnoreCase)
                   || Author.Contains(term, StringComparison.OrdinalIgnoreCase);

            public APIBeatmapCollectionBeatmap ToApiBeatmap() => new APIBeatmapCollectionBeatmap
            {
                Id = Id,
                BeatmapSetId = BeatmapSetId,
                Title = Title,
                Artist = Artist,
                Difficulty = Difficulty,
                Stars = Stars,
                Ruleset = string.IsNullOrEmpty(Ruleset) ? @"osu" : Ruleset,
                Bpm = Bpm,
                LengthSeconds = LengthSeconds,
            };
        }
    }
}
