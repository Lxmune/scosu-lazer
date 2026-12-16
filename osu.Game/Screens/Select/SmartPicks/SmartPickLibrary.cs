// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Online.API.Requests.Responses;

namespace osu.Game.Screens.Select.SmartPicks
{
    /// <summary>
    /// scosu: saved and hidden Smart Picks, kept in a separate JSON file (never the shared Realm).
    /// Each account, ruleset and mod setting has its own lists. Nothing is read or written until <see cref="SetScope"/> is called.
    /// </summary>
    public class SmartPickLibrary
    {
        public const string FILENAME = @"smart-picks.json";

        private readonly Storage storage;
        private readonly Lock sync = new Lock();

        private Dictionary<string, ScopeData>? scopes;
        private string? scopeKey;

        /// <summary>
        /// Set when the file exists but could not be read. Writes are then skipped so the file is never replaced.
        /// </summary>
        private bool readOnly;

        public SmartPickLibrary(Storage storage)
        {
            this.storage = storage;
        }

        /// <summary>
        /// Selects the account, ruleset and mod setting whose lists the other members use.
        /// </summary>
        public void SetScope(int userId, string ruleset, string mods)
        {
            lock (sync)
                scopeKey = CreateScopeKey(userId, ruleset, mods);
        }

        /// <summary>
        /// Saved picks, most recently saved first. Each is a copy; changing it does not change the library.
        /// </summary>
        public IReadOnlyList<APISmartPick> Saved
        {
            get
            {
                lock (sync)
                    return current()?.Saved.Select(clone).ToArray() ?? Array.Empty<APISmartPick>();
            }
        }

        public int HiddenCount
        {
            get
            {
                lock (sync)
                    return current()?.Hidden.Count ?? 0;
            }
        }

        public bool IsSaved(int beatmapId)
        {
            lock (sync)
                return current()?.Saved.Any(p => p.BeatmapId == beatmapId) ?? false;
        }

        public bool IsHidden(int beatmapId)
        {
            lock (sync)
                return current()?.Hidden.Contains(beatmapId) ?? false;
        }

        /// <summary>
        /// Saves a snapshot of <paramref name="pick"/>, or removes it if its beatmap is already saved.
        /// </summary>
        public void ToggleSaved(APISmartPick pick)
        {
            ArgumentNullException.ThrowIfNull(pick);

            if (pick.BeatmapId <= 0)
                return;

            lock (sync)
            {
                var data = current(true);
                if (data == null)
                    return;

                if (data.Saved.RemoveAll(p => p.BeatmapId == pick.BeatmapId) == 0)
                    data.Saved.Insert(0, clone(pick));

                save();
            }
        }

        public void Hide(int beatmapId)
        {
            if (beatmapId <= 0)
                return;

            lock (sync)
            {
                var data = current(true);
                if (data == null || data.Hidden.Contains(beatmapId))
                    return;

                data.Hidden.Add(beatmapId);
                save();
            }
        }

        public void ClearHidden()
        {
            lock (sync)
            {
                var data = current();
                if (data == null || data.Hidden.Count == 0)
                    return;

                data.Hidden.Clear();
                save();
            }
        }

        /// <summary>
        /// Replaces saved snapshots with the current data for the same beatmaps. Saved order and membership are unchanged;
        /// picks that are not saved are ignored. When <paramref name="picks"/> repeats a beatmap, the last one wins.
        /// </summary>
        public void Update(IEnumerable<APISmartPick> picks)
        {
            ArgumentNullException.ThrowIfNull(picks);

            lock (sync)
            {
                var data = current();
                if (data == null || data.Saved.Count == 0)
                    return;

                var latest = new Dictionary<int, APISmartPick>();

                foreach (var pick in picks)
                {
                    if (pick != null && pick.BeatmapId > 0)
                        latest[pick.BeatmapId] = pick;
                }

                bool changed = false;

                for (int i = 0; i < data.Saved.Count; i++)
                {
                    if (!latest.TryGetValue(data.Saved[i].BeatmapId, out var fresh))
                        continue;

                    var snapshot = clone(fresh);

                    if (JsonConvert.SerializeObject(snapshot) == JsonConvert.SerializeObject(data.Saved[i]))
                        continue;

                    data.Saved[i] = snapshot;
                    changed = true;
                }

                if (changed)
                    save();
            }
        }

        internal static string CreateScopeKey(int userId, string ruleset, string mods)
            => string.Join('|',
                userId.ToString(CultureInfo.InvariantCulture),
                (ruleset ?? string.Empty).Trim().ToLowerInvariant(),
                (mods ?? string.Empty).Trim().ToUpperInvariant());

        private ScopeData? current(bool create = false)
        {
            if (scopeKey == null)
                return null;

            var all = load();

            if (all.TryGetValue(scopeKey, out var data))
                return data;

            if (!create)
                return null;

            return all[scopeKey] = new ScopeData();
        }

        private Dictionary<string, ScopeData> load()
        {
            if (scopes != null)
                return scopes;

            scopes = new Dictionary<string, ScopeData>();

            if (!storage.Exists(FILENAME))
                return scopes;

            string json;

            try
            {
                using var stream = storage.GetStream(FILENAME, FileAccess.Read, FileMode.Open);
                using var reader = new StreamReader(stream);
                json = reader.ReadToEnd();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Keep the file as it is; changes stay in memory for this session.
                readOnly = true;
                Logger.Log($"Could not read saved Smart Picks: {e.Message}", LoggingTarget.Database);
                return scopes;
            }

            try
            {
                var file = JsonConvert.DeserializeObject<LibraryFile>(json);

                if (file?.Scopes != null)
                {
                    foreach (var (key, value) in file.Scopes)
                    {
                        if (key != null && value != null)
                            scopes[key] = sanitise(value);
                    }
                }
            }
            catch (JsonException e)
            {
                Logger.Log($"Saved Smart Picks were unreadable and have been set aside: {e.Message}", LoggingTarget.Database);
                setAside();
            }

            return scopes;
        }

        private void setAside()
        {
            try
            {
                storage.Move(FILENAME, $"{FILENAME}.{DateTime.UtcNow.ToString(@"yyyyMMddHHmmss", CultureInfo.InvariantCulture)}.corrupt");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Could not move it out of the way: never overwrite it.
                readOnly = true;
                Logger.Log($"Could not set aside unreadable Smart Picks: {e.Message}", LoggingTarget.Database);
            }
        }

        private void save()
        {
            if (readOnly || scopes == null)
                return;

            try
            {
                string json = JsonConvert.SerializeObject(new LibraryFile { Scopes = scopes });

                using var stream = storage.CreateFileSafely(FILENAME);
                using var writer = new StreamWriter(stream);
                writer.Write(json);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Logger.Log($"Could not save Smart Picks: {e.Message}", LoggingTarget.Database);
            }
        }

        private static ScopeData sanitise(ScopeData data)
        {
            var result = new ScopeData();
            var seen = new HashSet<int>();

            foreach (var pick in data.Saved ?? new List<APISmartPick>())
            {
                if (pick == null || pick.BeatmapId <= 0 || !seen.Add(pick.BeatmapId))
                    continue;

                pick.Tags ??= new List<string>();
                result.Saved.Add(pick);
            }

            foreach (int id in data.Hidden ?? new List<int>())
            {
                if (id > 0 && !result.Hidden.Contains(id))
                    result.Hidden.Add(id);
            }

            return result;
        }

        private static APISmartPick clone(APISmartPick pick)
        {
            var copy = JsonConvert.DeserializeObject<APISmartPick>(JsonConvert.SerializeObject(pick))!;
            copy.Tags ??= new List<string>();
            return copy;
        }

        private class LibraryFile
        {
            [JsonProperty(@"version")]
            public int Version { get; set; } = 1;

            [JsonProperty(@"scopes")]
            public Dictionary<string, ScopeData>? Scopes { get; set; }
        }

        private class ScopeData
        {
            [JsonProperty(@"saved")]
            public List<APISmartPick> Saved { get; set; } = new List<APISmartPick>();

            [JsonProperty(@"hidden")]
            public List<int> Hidden { get; set; } = new List<int>();
        }
    }
}
