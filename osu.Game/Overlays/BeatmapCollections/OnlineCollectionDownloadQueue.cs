// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Game.Beatmaps;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Overlays.BeatmapCollections
{
    /// <summary>
    /// Downloads the beatmap sets a collection is missing through the game's normal <see cref="BeatmapModelDownloader"/>
    /// (so they show in notifications and import like any other download), one entry per set however many of its
    /// difficulties the collection holds, a few at a time.
    /// </summary>
    public partial class OnlineCollectionDownloadQueue : Component
    {
        /// <summary>
        /// How many sets download at once; the rest wait their turn.
        /// </summary>
        public const int MAX_CONCURRENT = 3;

        /// <summary>
        /// How long a finished import may take to show up as installed before its missing difficulties count as unavailable.
        /// </summary>
        public const double IMPORT_SETTLE_TIME = 2000;

        public enum EntryState
        {
            Queued,
            Downloading,
            Importing,
            Done,

            /// <summary>
            /// The set downloaded and imported, but (some of) the collection's difficulties weren't in it.
            /// </summary>
            Unavailable,
            Failed,
        }

        public class Entry
        {
            public readonly long SetId;
            public readonly APIBeatmapSet Model;
            public readonly HashSet<long> BeatmapIds = new HashSet<long>();

            public EntryState State { get; internal set; }
            public float Progress { get; internal set; }

            internal ArchiveDownloadRequest<IBeatmapSetInfo>? Request;
            internal double? ImportEndedAt;

            public Entry(long setId, APIBeatmapCollectionBeatmap first)
            {
                SetId = setId;
                Model = new APIBeatmapSet
                {
                    OnlineID = (int)setId,
                    Title = first.Title,
                    TitleUnicode = first.Title,
                    Artist = first.Artist,
                    ArtistUnicode = first.Artist,
                };
            }

            public bool IsActive => State is EntryState.Queued or EntryState.Downloading or EntryState.Importing;

            public string DisplayName => $@"{Model.Artist} - {Model.Title}";
        }

        /// <summary>
        /// Fired (on the update thread) whenever an entry's state or progress changes.
        /// </summary>
        public event Action? Changed;

        public IReadOnlyList<Entry> Entries => entries;

        public bool IsActive => entries.Any(e => e.IsActive);

        public int CompletedCount => entries.Count(e => e.State is EntryState.Done or EntryState.Unavailable);

        public int FailedCount => entries.Count(e => e.State == EntryState.Failed);

        /// <summary>
        /// Overall progress over every entry of the current run, 0–1.
        /// </summary>
        public float OverallProgress => entries.Count == 0
            ? 0
            : entries.Sum(e => e.State switch
            {
                EntryState.Done or EntryState.Unavailable or EntryState.Failed => 1f,
                EntryState.Importing => 1f,
                EntryState.Downloading => e.Progress,
                _ => 0f,
            }) / entries.Count;

        [Resolved(CanBeNull = true)]
        private BeatmapModelDownloader? downloader { get; set; }

        private readonly Func<long, bool> isInstalled;
        private readonly List<Entry> entries = new List<Entry>();
        private bool changePending;

        /// <param name="isInstalled">Whether a difficulty (by online ID) is installed right now.</param>
        public OnlineCollectionDownloadQueue(Func<long, bool> isInstalled)
        {
            this.isInstalled = isInstalled;
        }

        public bool CanDownload => downloader != null;

        /// <summary>
        /// The sets (with the collection's difficulties in each) that aren't fully installed, in collection order.
        /// </summary>
        public static List<(long SetId, List<APIBeatmapCollectionBeatmap> Beatmaps)> FindMissingSets(IEnumerable<APIBeatmapCollectionBeatmap> beatmaps, Func<long, bool> isInstalled)
        {
            return beatmaps.Where(b => b.BeatmapSetId > 0 && !isInstalled(b.Id))
                           .GroupBy(b => b.BeatmapSetId)
                           .Select(g => (g.Key, g.ToList()))
                           .ToList();
        }

        /// <summary>
        /// Queues every set holding one of <paramref name="beatmaps"/> that isn't installed. Sets already queued or downloading are left alone;
        /// failed ones are retried. Finished entries from an earlier run are cleared when nothing else is in progress.
        /// </summary>
        /// <returns>How many sets were newly queued.</returns>
        public int Enqueue(IEnumerable<APIBeatmapCollectionBeatmap> beatmaps)
        {
            if (!IsActive)
                entries.RemoveAll(e => e.State is EntryState.Done or EntryState.Unavailable);

            int added = 0;

            foreach (var (setId, setBeatmaps) in FindMissingSets(beatmaps, isInstalled))
            {
                var existing = entries.FirstOrDefault(e => e.SetId == setId);

                if (existing == null)
                {
                    existing = new Entry(setId, setBeatmaps[0]);
                    entries.Add(existing);
                }
                else if (existing.IsActive)
                {
                    existing.BeatmapIds.UnionWith(setBeatmaps.Select(b => b.Id));
                    continue;
                }

                existing.BeatmapIds.UnionWith(setBeatmaps.Select(b => b.Id));
                existing.State = EntryState.Queued;
                existing.Progress = 0;
                existing.ImportEndedAt = null;
                added++;
            }

            pump();
            notifyChanged();
            return added;
        }

        /// <summary>
        /// Queues every failed set again.
        /// </summary>
        public void RetryFailed()
        {
            foreach (var entry in entries.Where(e => e.State == EntryState.Failed))
            {
                entry.State = EntryState.Queued;
                entry.Progress = 0;
                entry.ImportEndedAt = null;
            }

            pump();
            notifyChanged();
        }

        /// <summary>
        /// Drops sets that haven't started. Downloads already running are left to finish (they can be cancelled from notifications).
        /// </summary>
        public void CancelPending()
        {
            entries.RemoveAll(e => e.State == EntryState.Queued);
            notifyChanged();
        }

        /// <summary>
        /// Re-checks which entries are now installed. Call whenever the set of installed beatmaps may have changed.
        /// </summary>
        public void RefreshInstalled()
        {
            bool changed = false;

            foreach (var entry in entries)
            {
                if (entry.State is EntryState.Done or EntryState.Failed)
                    continue;

                if (entry.BeatmapIds.All(isInstalled))
                {
                    detach(entry);
                    entry.State = EntryState.Done;
                    entry.Progress = 1;
                    changed = true;
                }
            }

            if (changed)
            {
                pump();
                notifyChanged();
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (downloader != null)
                downloader.DownloadFailed += onDownloadFailed;
        }

        protected override void Update()
        {
            base.Update();

            // The downloader drops its request once the import is over, whether or not the difficulties we want were in it.
            foreach (var entry in entries.Where(e => e.State == EntryState.Importing))
            {
                if (downloader?.GetExistingDownload(entry.Model) != null)
                    continue;

                entry.ImportEndedAt ??= Time.Current;

                if (Time.Current - entry.ImportEndedAt < IMPORT_SETTLE_TIME)
                    continue;

                entry.State = entry.BeatmapIds.All(isInstalled) ? EntryState.Done : EntryState.Unavailable;
                changePending = true;
            }

            if (changePending)
            {
                changePending = false;
                pump();
                Changed?.Invoke();
            }
        }

        private void pump()
        {
            if (downloader == null)
            {
                foreach (var entry in entries.Where(e => e.State == EntryState.Queued))
                    entry.State = EntryState.Failed;

                return;
            }

            while (entries.Count(e => e.State == EntryState.Downloading) < MAX_CONCURRENT)
            {
                var next = entries.FirstOrDefault(e => e.State == EntryState.Queued);
                if (next == null)
                    break;

                start(next);
            }
        }

        private void start(Entry entry)
        {
            if (entry.BeatmapIds.All(isInstalled))
            {
                entry.State = EntryState.Done;
                entry.Progress = 1;
                return;
            }

            entry.State = EntryState.Downloading;
            entry.Progress = 0;

            // Join a download of the same set already started elsewhere (e.g. from the beatmap overlay) rather than starting another.
            var request = downloader!.GetExistingDownload(entry.Model);

            if (request == null)
            {
                downloader.Download(entry.Model);
                request = downloader.GetExistingDownload(entry.Model);
            }

            // Not started: e.g. not logged in, or the downloader asked the user about a locally modified copy.
            if (request == null)
            {
                if (entry.State == EntryState.Downloading)
                    entry.State = EntryState.Failed;
                return;
            }

            attach(entry, request);
        }

        private void attach(Entry entry, ArchiveDownloadRequest<IBeatmapSetInfo> request)
        {
            entry.Request = request;
            entry.Progress = request.Progress;

            if (request.Progress >= 1)
                entry.State = EntryState.Importing;

            request.DownloadProgressed += onProgress;
            request.Success += onSuccess;

            void onProgress(float progress) => Schedule(() =>
            {
                if (entry.Request != request || entry.State != EntryState.Downloading)
                    return;

                entry.Progress = progress;
                notifyChanged();
            });

            void onSuccess(string _) => Schedule(() =>
            {
                if (entry.Request != request || entry.State != EntryState.Downloading)
                    return;

                entry.Progress = 1;
                entry.State = EntryState.Importing;
                pump();
                notifyChanged();
            });
        }

        private void detach(Entry entry) => entry.Request = null;

        private void onDownloadFailed(ArchiveDownloadRequest<IBeatmapSetInfo> request) => Schedule(() =>
        {
            foreach (var entry in entries.Where(e => e.SetId == request.Model.OnlineID && e.State is EntryState.Downloading or EntryState.Importing))
            {
                detach(entry);
                entry.State = EntryState.Failed;
            }

            pump();
            notifyChanged();
        });

        private void notifyChanged() => changePending = true;

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (downloader != null)
                downloader.DownloadFailed -= onDownloadFailed;
        }
    }
}
