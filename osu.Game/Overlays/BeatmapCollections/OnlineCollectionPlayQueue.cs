// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Overlays.BeatmapCollections
{
    public enum OnlineCollectionPlayOrder
    {
        Sequential,
        Shuffle,
    }

    /// <summary>
    /// The order a collection play session walks through a collection's difficulties, skipping those that aren't installed
    /// at the moment they come up (so a map that finishes downloading mid-session still gets played).
    /// </summary>
    public class OnlineCollectionPlayQueue
    {
        public readonly string CollectionName;
        public readonly OnlineCollectionPlayOrder Order;

        /// <summary>
        /// Every difficulty, in play order (shuffled once up front for <see cref="OnlineCollectionPlayOrder.Shuffle"/>).
        /// </summary>
        public IReadOnlyList<APIBeatmapCollectionBeatmap> Items => items;

        /// <summary>
        /// The difficulty currently being played, if any.
        /// </summary>
        public APIBeatmapCollectionBeatmap? Current { get; private set; }

        /// <summary>
        /// 1-based position of <see cref="Current"/> in <see cref="Items"/>; 0 before the first.
        /// </summary>
        public int Position => position + 1;

        public int PlayedCount { get; private set; }

        public readonly List<APIBeatmapCollectionBeatmap> Skipped = new List<APIBeatmapCollectionBeatmap>();

        public bool IsFinished { get; private set; }

        private readonly List<APIBeatmapCollectionBeatmap> items;
        private int position = -1;

        public OnlineCollectionPlayQueue(string collectionName, IEnumerable<APIBeatmapCollectionBeatmap> beatmaps, OnlineCollectionPlayOrder order, Random? random = null)
        {
            CollectionName = collectionName;
            Order = order;

            // A difficulty can only be in a collection once, but guard anyway so the session never plays a map twice.
            items = beatmaps.Where(b => b.Id > 0).DistinctBy(b => b.Id).ToList();

            if (order == OnlineCollectionPlayOrder.Shuffle)
            {
                random ??= new Random();

                for (int i = items.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (items[i], items[j]) = (items[j], items[i]);
                }
            }
        }

        /// <summary>
        /// The next installed difficulty after <see cref="Current"/>, without advancing. Missing ones are not skipped (counted) by peeking.
        /// </summary>
        public APIBeatmapCollectionBeatmap? PeekNext(Func<long, bool> isInstalled)
        {
            for (int i = position + 1; i < items.Count; i++)
            {
                if (isInstalled(items[i].Id))
                    return items[i];
            }

            return null;
        }

        /// <summary>
        /// Moves to the next installed difficulty, recording any missing ones on the way in <see cref="Skipped"/>.
        /// </summary>
        /// <returns>The difficulty to play now, or null when the session is over.</returns>
        public APIBeatmapCollectionBeatmap? Advance(Func<long, bool> isInstalled)
        {
            if (IsFinished)
                return null;

            while (++position < items.Count)
            {
                var candidate = items[position];

                if (!isInstalled(candidate.Id))
                {
                    Skipped.Add(candidate);
                    continue;
                }

                Current = candidate;
                PlayedCount++;
                return candidate;
            }

            position = items.Count - 1;
            Current = null;
            IsFinished = true;
            return null;
        }

        /// <summary>
        /// Marks a difficulty that came up as installed but couldn't be loaded as skipped instead of played.
        /// </summary>
        public void MarkCurrentUnplayable()
        {
            if (Current == null)
                return;

            PlayedCount--;
            Skipped.Add(Current);
            Current = null;
        }
    }
}
