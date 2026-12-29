// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Framework.Threading;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Mods;
using osu.Game.Users;
using osu.Game.Users.Drawables;
using osu.Game.Utils;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Drill-down Updates panel (Feature M): changes since last visit, mark as seen, and incremental download of newly added maps.
    /// </summary>
    public partial class OnlineCollectionUpdatesPanel : CompositeDrawable
    {
        private readonly APIBeatmapCollectionDetail detail;
        private readonly Action<IReadOnlyCollection<long>> downloadAddedBeatmaps;
        private readonly Action<int> onMarkedSeen;
        private readonly Action onRefreshDetail;
        private readonly OnlineCollectionDownloadQueue downloadQueue;
        private readonly Func<long, bool> isInstalled;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        private OsuSpriteText statusText = null!;
        private OsuSpriteText downloadStatusText = null!;
        private RoundedButton downloadNewButton = null!;
        private RoundedButton markSeenButton = null!;
        private FillFlowContainer changesFlow = null!;
        private LoadingSpinner spinner = null!;

        private readonly HashSet<long> newlyAddedIds = new HashSet<long>();

        // The added maps that had to be downloaded, once a download of them has been seen: what "x/N" counts.
        private HashSet<long>? batch;
        private bool changedElsewhere;
        private int latestRevision;
        private int generation;
        private RoundedButton retryButton = null!;
        private bool hasFetched;
        private bool disposed;

        public OnlineCollectionUpdatesPanel(
            APIBeatmapCollectionDetail detail,
            Action<IReadOnlyCollection<long>> downloadAddedBeatmaps,
            Action<int> onMarkedSeen,
            Action onRefreshDetail,
            OnlineCollectionDownloadQueue downloadQueue,
            Func<long, bool> isInstalled)
        {
            this.detail = detail;
            this.downloadAddedBeatmaps = downloadAddedBeatmaps;
            this.onMarkedSeen = onMarkedSeen;
            this.onRefreshDetail = onRefreshDetail;
            this.downloadQueue = downloadQueue;
            this.isInstalled = isInstalled;
            latestRevision = detail.Revision;

            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChild = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Horizontal,
                            Padding = new MarginPadding { Horizontal = 16, Top = 8, Bottom = 4 },
                            Spacing = new Vector2(8, 0),
                            Children = new Drawable[]
                            {
                                downloadNewButton = new RoundedButton
                                {
                                    Width = 165,
                                    Height = 26,
                                    BackgroundColour = colourProvider.Colour3,
                                    Text = ScosuCollectionsStrings.DownloadNewMaps,
                                    Alpha = 0,
                                    Action = downloadNew,
                                },
                                markSeenButton = new RoundedButton
                                {
                                    Width = 116,
                                    Height = 26,
                                    BackgroundColour = colourProvider.Background3,
                                    Text = ScosuCollectionsStrings.MarkAsSeen,
                                    Alpha = 0,
                                    Action = markSeen,
                                },
                                retryButton = new RoundedButton
                                {
                                    Width = 90,
                                    Height = 26,
                                    BackgroundColour = colourProvider.Background3,
                                    Text = OnlineBeatmapCollectionStrings.Retry,
                                    Alpha = 0,
                                    Action = Fetch,
                                },
                                statusText = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 12),
                                    Colour = colourProvider.Content2,
                                },
                                downloadStatusText = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 12),
                                    Colour = colours.Yellow,
                                },
                            },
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
                                    Padding = new MarginPadding { Horizontal = 16, Vertical = 6 },
                                    Child = changesFlow = new FillFlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FillDirection.Vertical,
                                        Spacing = new Vector2(0, 5),
                                    },
                                },
                                spinner = new LoadingSpinner
                                {
                                    Anchor = Anchor.Centre,
                                    Origin = Anchor.Centre,
                                    Size = new Vector2(32),
                                },
                            },
                        },
                    },
                },
            };
        }

        public void EnsureFetched()
        {
            if (!hasFetched)
                Fetch();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            downloadQueue.Changed += RefreshDownloadState;
        }

        private void downloadNew()
        {
            if (changedElsewhere)
            {
                onRefreshDetail();
                return;
            }

            // Remembered before queueing, so that anything already downloading elsewhere is counted too.
            // A retry keeps the first count.
            batch ??= addedMaps().Where(b => !isInstalled(b.Id)).Select(b => b.Id).ToHashSet();
            downloadAddedBeatmaps(newlyAddedIds);
            RefreshDownloadState();
        }

        private List<APIBeatmapCollectionBeatmap> addedMaps() => detail.Beatmaps.Where(b => newlyAddedIds.Contains(b.Id)).ToList();

        /// <summary>
        /// Brings the download button up to date with the queue and what is installed. Update thread only.
        /// </summary>
        public void RefreshDownloadState()
        {
            if (disposed || downloadNewButton == null || newlyAddedIds.Count == 0 || changedElsewhere)
                return;

            var added = addedMaps();

            if (added.Count == 0)
            {
                // Everything added was removed again since.
                downloadNewButton.Alpha = 0;
                return;
            }

            downloadNewButton.Alpha = 1;
            downloadStatusText.Text = string.Empty;

            var missing = added.Where(b => !isInstalled(b.Id)).ToList();

            if (missing.Count == 0)
            {
                setDownloadButton(batch?.Count > 0 ? ScosuCollectionsStrings.Downloaded : ScosuCollectionsStrings.AlreadyInstalled, false);
                return;
            }

            var missingSets = missing.Select(b => b.BeatmapSetId).ToHashSet();
            var entries = downloadQueue.Entries.Where(e => missingSets.Contains(e.SetId)).ToList();

            if (entries.Count > 0)
            {
                batch ??= missing.Select(b => b.Id).ToHashSet();
            }

            if (entries.Any(e => e.IsActive))
                setDownloadButton(ScosuCollectionsStrings.DownloadingProgress(batch!.Count(isInstalled), batch!.Count), false);
            else if (entries.Any(e => e.State == OnlineCollectionDownloadQueue.EntryState.Failed))
            {
                setDownloadButton(OnlineBeatmapCollectionStrings.Retry, true);
                downloadStatusText.Text = ScosuCollectionsStrings.DownloadFailed;
            }
            else if (entries.Any(e => e.State == OnlineCollectionDownloadQueue.EntryState.Unavailable))
            {
                setDownloadButton(ScosuCollectionsStrings.NotAvailable, false);
                downloadStatusText.Text = ScosuCollectionsStrings.SomeMapsMissing;
            }
            else
                setDownloadButton(ScosuCollectionsStrings.DownloadNew(missing.Count), true);
        }

        private void setDownloadButton(LocalisableString text, bool enabled)
        {
            downloadNewButton.Text = text;
            downloadNewButton.Enabled.Value = enabled;
        }

        public void Fetch()
        {
            hasFetched = true;
            int gen = ++generation;
            retryButton.Alpha = 0;
            changesFlow.Clear();
            newlyAddedIds.Clear();
            batch = null;
            changedElsewhere = false;
            downloadNewButton.Alpha = 0;
            downloadStatusText.Text = string.Empty;
            markSeenButton.Alpha = 0;
            statusText.Text = ScosuCollectionsStrings.CheckingUpdates;
            spinner.Show();

            var req = new GetBeatmapCollectionChangesRequest(detail.Id);
            req.Success += res => Schedule(() =>
            {
                if (disposed || gen != generation) return;
                spinner.Hide();
                latestRevision = Math.Max(detail.Revision, res.Revision);

                if (res.Reset)
                {
                    statusText.Text = ScosuCollectionsStrings.HistoryReset;
                    changesFlow.Add(new RoundedButton
                    {
                        Width = 140,
                        Height = 28,
                        Text = ScosuCollectionsStrings.RefreshDetail,
                        Action = onRefreshDetail,
                    });
                    return;
                }

                if (res.Changes.Count == 0)
                {
                    statusText.Text = ScosuCollectionsStrings.UpToDate;
                    return;
                }

                foreach (var change in res.Changes)
                {
                    foreach (long id in change.Added)
                        newlyAddedIds.Add(id);

                    var parts = new List<LocalisableString>();
                    if (change.Added.Count > 0) parts.Add(ScosuCollectionsStrings.AddedCount(change.Added.Count));
                    if (change.Removed.Count > 0) parts.Add(ScosuCollectionsStrings.Removed(change.Removed.Count));
                    if (change.Reordered) parts.Add(ScosuCollectionsStrings.Reordered);
                    if (change.Fields.Count > 0) parts.Add(ScosuCollectionsStrings.UpdatedFields(ScosuTextFormatting.Join(change.Fields.Select(fieldName), @", ")));

                    changesFlow.Add(new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 36,
                        Masking = true,
                        CornerRadius = 6,
                        Children = new Drawable[]
                        {
                            new Box { RelativeSizeAxes = Axes.Both, Colour = colourProvider.Background4 },
                            new GridContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                Padding = new MarginPadding { Horizontal = 10 },
                                ColumnDimensions = new[]
                                {
                                    new Dimension(GridSizeMode.AutoSize),
                                    new Dimension(),
                                    new Dimension(GridSizeMode.AutoSize),
                                },
                                Content = new[]
                                {
                                    new Drawable[]
                                    {
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            Margin = new MarginPadding { Right = 8 },
                                            Text = ScosuCollectionsStrings.Revision(change.Revision),
                                            Font = OsuFont.GetFont(size: 12, weight: FontWeight.Bold),
                                            Colour = OnlineCollectionFilterEngine.VIOLET_ACCENT_COLOUR,
                                        },
                                        new TruncatingSpriteText
                                        {
                                            Anchor = Anchor.CentreLeft,
                                            Origin = Anchor.CentreLeft,
                                            RelativeSizeAxes = Axes.X,
                                            Text = parts.Count > 0 ? ScosuTextFormatting.Join(parts) : ScosuCollectionsStrings.Updated,
                                            Font = OsuFont.GetFont(size: 12),
                                            Colour = Color4.White,
                                        },
                                        new OsuSpriteText
                                        {
                                            Anchor = Anchor.CentreRight,
                                            Origin = Anchor.CentreRight,
                                            Margin = new MarginPadding { Left = 8 },
                                            Text = ScosuTextFormatting.Day(change.At.LocalDateTime, withTime: true),
                                            Font = OsuFont.GetFont(size: 11),
                                            Colour = colourProvider.Content2,
                                        },
                                    },
                                },
                            },
                        },
                    });
                }

                statusText.Text = ScosuCollectionsStrings.UpdatesSince(res.Changes.Count, res.Since);

                // Maps added since this view was loaded aren't known here yet.
                if (res.Revision > detail.Revision && newlyAddedIds.Any(id => detail.Beatmaps.All(b => b.Id != id)))
                {
                    changedElsewhere = true;
                    downloadNewButton.Alpha = 1;
                    setDownloadButton(ScosuCollectionsStrings.RefreshToDownload, true);
                }
                else
                    RefreshDownloadState();

                markSeenButton.Alpha = detail.IsSubscribed && api.IsLoggedIn ? 1 : 0;
                markSeenButton.Enabled.Value = true;
            });

            req.Failure += ex => Schedule(() =>
            {
                if (disposed || gen != generation) return;
                spinner.Hide();
                statusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuCollectionsStrings.LoadChangesFailed);
                retryButton.Alpha = 1;
            });

            api.Queue(req);
        }

        private static LocalisableString fieldName(string field) => field switch
        {
            @"name" => ScosuCollectionsStrings.FieldName,
            @"description" => ScosuCollectionsStrings.FieldDescription,
            @"visibility" => ScosuCollectionsStrings.FieldVisibility,
            @"appearance" => ScosuCollectionsStrings.FieldAppearance,
            @"tags" => ScosuCollectionsStrings.FieldTags,
            _ => field,
        };

        private void markSeen()
        {
            if (!api.IsLoggedIn)
                return;

            markSeenButton.Enabled.Value = false;
            var req = new MarkBeatmapCollectionSeenRequest(detail.Id, latestRevision);
            req.Success += () => Schedule(() =>
            {
                if (disposed) return;
                detail.UnseenChanges = 0;
                markSeenButton.Alpha = 0;
                statusText.Text = ScosuCollectionsStrings.MarkedAsSeen;
                onMarkedSeen(latestRevision);
            });
            req.Failure += ex => Schedule(() =>
            {
                if (disposed) return;
                markSeenButton.Enabled.Value = true;
                statusText.Text = OnlineBeatmapCollectionStrings.DescribeFailure(req, ex, ScosuCollectionsStrings.MarkAsSeenFailed);
            });
            api.Queue(req);
        }

        protected override void Dispose(bool isDisposing)
        {
            disposed = true;
            downloadQueue.Changed -= RefreshDownloadState;
            base.Dispose(isDisposing);
        }
    }
}
