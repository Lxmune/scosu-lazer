// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Containers;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Database;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.BeatmapCollections;
using osu.Game.Scoring;
using Realms;

namespace osu.Game.Screens.Select.SmartPicks
{
    public enum SmartPickDownloadState
    {
        NotDownloaded,
        Queued,
        Downloading,
        Importing,
        Failed,

        /// <summary>
        /// The set was downloaded, but the pick's difficulty isn't in it (the map was updated since).
        /// </summary>
        Unavailable,
        Installed,
    }

    /// <summary>
    /// Where a pick's map is on its way to the local library.
    /// </summary>
    public readonly record struct SmartPickMapState(SmartPickDownloadState Download, float Progress = 0, bool PlayedSince = false)
    {
        public bool IsInstalled => Download == SmartPickDownloadState.Installed;

        public bool CanDownload => Download is SmartPickDownloadState.NotDownloaded or SmartPickDownloadState.Failed;
    }

    /// <summary>
    /// What Smart picks keeps while the game runs, whichever screen is open: its downloads (which must go on when song select
    /// is left) and the list as it was last seen (so it opens where the player left it).
    /// </summary>
    public partial class SmartPicksSession : CompositeDrawable
    {
        /// <summary>
        /// Fired (on the update thread) when the state of any pick's map may have changed.
        /// </summary>
        public event Action? Changed;

        /// <summary>
        /// Fired before <see cref="Changed"/> when maps were added to or removed from the library.
        /// </summary>
        public event Action? InstalledChanged;

        /// <summary>
        /// The list as it was when Smart picks was last closed.
        /// </summary>
        internal SmartPicksOverlay.Snapshot? LastList { get; set; }

        /// <summary>
        /// How many sets wait for their turn to download.
        /// </summary>
        public int WaitingCount => queue.Entries.Count(e => e.State == OnlineCollectionDownloadQueue.EntryState.Queued);

        private readonly OnlineCollectionDownloadQueue queue;

        /// <summary>
        /// Beatmap IDs that were shown, whose installed state is kept up to date.
        /// </summary>
        private readonly HashSet<int> tracked = new HashSet<int>();

        private HashSet<int> installed = new HashSet<int>();

        /// <summary>
        /// Picks the player downloaded or selected here.
        /// </summary>
        private readonly HashSet<int> chosen = new HashSet<int>();

        private readonly HashSet<int> played = new HashSet<int>();

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        private readonly Bindable<ScoreInfo?> lastScore = new Bindable<ScoreInfo?>();
        private IDisposable? realmSubscription;
        private bool reportsRefused;

        public SmartPicksSession()
        {
            AlwaysPresent = true;
            InternalChild = queue = new OnlineCollectionDownloadQueue(id => installed.Contains((int)id));
        }

        [BackgroundDependencyLoader(true)]
        private void load(SessionStatics? statics)
        {
            statics?.BindWith(Static.LastLocalUserScore, lastScore);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            queue.Changed += () => Changed?.Invoke();

            realmSubscription = realm.RegisterForNotifications(r => r.All<BeatmapSetInfo>(), (_, changes) =>
            {
                if (changes != null)
                    Scheduler.AddOnce(RefreshInstalled);
            });

            lastScore.BindValueChanged(score => onPlayed(score.NewValue));

            // The main menu may show picks before this is loaded.
            RefreshInstalled();
        }

        /// <summary>
        /// Looks up which of <paramref name="picks"/> are installed, and keeps that up to date from now on.
        /// </summary>
        public void Track(IEnumerable<APISmartPick> picks)
        {
            int[] added = picks.Select(p => p.BeatmapId).Where(id => id > 0 && tracked.Add(id)).ToArray();

            if (added.Length > 0 && IsLoaded)
                installed.UnionWith(FindInstalled(added));
        }

        public SmartPickMapState GetState(APISmartPick pick)
        {
            if (installed.Contains(pick.BeatmapId))
                return new SmartPickMapState(SmartPickDownloadState.Installed, 1, played.Contains(pick.BeatmapId));

            // An entry holds a whole set: one of its other difficulties says nothing about this one.
            var entry = queue.Entries.FirstOrDefault(e => e.SetId == pick.BeatmapSetId && e.BeatmapIds.Contains(pick.BeatmapId));

            return entry?.State switch
            {
                OnlineCollectionDownloadQueue.EntryState.Queued => new SmartPickMapState(SmartPickDownloadState.Queued),
                OnlineCollectionDownloadQueue.EntryState.Downloading => new SmartPickMapState(SmartPickDownloadState.Downloading, entry.Progress),
                OnlineCollectionDownloadQueue.EntryState.Importing => new SmartPickMapState(SmartPickDownloadState.Importing, 1),
                OnlineCollectionDownloadQueue.EntryState.Unavailable => new SmartPickMapState(SmartPickDownloadState.Unavailable),
                OnlineCollectionDownloadQueue.EntryState.Failed => new SmartPickMapState(SmartPickDownloadState.Failed),
                _ => new SmartPickMapState(SmartPickDownloadState.NotDownloaded),
            };
        }

        /// <summary>
        /// Downloads the picks that aren't installed or on their way, a few at a time.
        /// </summary>
        public void Download(params APISmartPick[] picks)
        {
            if (!IsLoaded)
                return;

            Track(picks);

            var missing = picks.Where(p => p.BeatmapSetId > 0 && GetState(p).CanDownload).ToArray();

            if (missing.Length == 0)
                return;

            chosen.UnionWith(missing.Select(p => p.BeatmapId));

            queue.Enqueue(missing.Select(p => new APIBeatmapCollectionBeatmap
            {
                Id = p.BeatmapId,
                BeatmapSetId = p.BeatmapSetId,
                Title = p.Title,
                Artist = p.Artist,
            }));

            foreach (var _ in missing)
                Report(ReportSmartPicksUseRequest.DOWNLOAD);
        }

        /// <summary>
        /// Drops the downloads that haven't started.
        /// </summary>
        public void CancelWaiting() => queue.CancelPending();

        /// <summary>
        /// Notes that the player chose to play <paramref name="pick"/>.
        /// </summary>
        public void Choose(APISmartPick pick) => chosen.Add(pick.BeatmapId);

        /// <summary>
        /// Whether the player downloaded or chose this difficulty in Smart picks: the one to open when its set is presented.
        /// </summary>
        public bool WasChosen(int beatmapId) => chosen.Contains(beatmapId);

        /// <summary>
        /// The picks' numbers were loaded again, so earlier plays are in them.
        /// </summary>
        public void ForgetPlayed() => played.Clear();

        /// <summary>
        /// Adds to the server's daily totals, which say whether Smart picks is any use.
        /// </summary>
        public void Report(string action)
        {
            if (!IsLoaded || reportsRefused || api.State.Value != APIState.Online || !api.Endpoints.RanksByStableScore)
                return;

            var request = new ReportSmartPicksUseRequest(action);
            // Most likely an older server.
            request.Failure += _ => reportsRefused = true;
            api.Queue(request);
        }

        private void onPlayed(ScoreInfo? score)
        {
            int id = score?.BeatmapInfo?.OnlineID ?? -1;

            // A pick counts once, however often it is retried.
            if (id <= 0 || !tracked.Contains(id) || !played.Add(id))
                return;

            if (chosen.Contains(id))
                Report(ReportSmartPicksUseRequest.PLAY);

            Changed?.Invoke();
        }

        /// <summary>
        /// Looks up again which of the picks shown are installed.
        /// </summary>
        protected void RefreshInstalled()
        {
            var now = FindInstalled(tracked);
            bool changed = !now.SetEquals(installed);

            installed = now;
            queue.RefreshInstalled();

            if (!changed)
                return;

            InstalledChanged?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>
        /// Which of these beatmaps are in the library and can be selected.
        /// </summary>
        protected virtual HashSet<int> FindInstalled(IReadOnlyCollection<int> ids)
        {
            if (ids.Count == 0)
                return new HashSet<int>();

            return realm.Run(r => r.All<BeatmapInfo>()
                                   .Filter(string.Join(@" OR ", ids.Select(id => $@"(OnlineID == {id})")))
                                   .AsEnumerable()
                                   .Where(b => !b.Hidden && b.BeatmapSet?.DeletePending == false)
                                   .Select(b => b.OnlineID)
                                   .ToHashSet());
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            realmSubscription?.Dispose();
        }
    }
}
