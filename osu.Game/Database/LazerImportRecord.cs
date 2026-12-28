// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Scoring;
using osu.Game.Skinning;
using Realms;

namespace osu.Game.Database
{
    /// <summary>
    /// What has been in both osu!lazer's library and scosu's. Tells what was deleted from scosu from what is new in osu!lazer.
    /// </summary>
    public class LazerImportRecord
    {
        private const string filename = @"osu-import.json";

        /// <summary>
        /// The hashes of beatmap sets with their online IDs.
        /// </summary>
        public Dictionary<string, int> BeatmapSets { get; set; } = new Dictionary<string, int>();

        public HashSet<string> Scores { get; set; } = new HashSet<string>();

        public HashSet<string> Skins { get; set; } = new HashSet<string>();

        /// <summary>
        /// The names of collections with the beatmaps in them.
        /// </summary>
        public Dictionary<string, HashSet<string>> Collections { get; set; } = new Dictionary<string, HashSet<string>>();

        /// <summary>
        /// Whether anything has been imported before.
        /// </summary>
        public static bool Exists(Storage storage) => storage.Exists(filename);

        public static LazerImportRecord Load(Storage storage)
        {
            try
            {
                if (Exists(storage))
                {
                    using var stream = storage.GetStream(filename);
                    using var reader = new StreamReader(stream);

                    if (JsonConvert.DeserializeObject<LazerImportRecord>(reader.ReadToEnd()) is LazerImportRecord record)
                        return record;
                }
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
            {
                // What scosu still has is recognised without it.
                Logger.Log($@"Could not read the record of earlier imports from osu!lazer: {e.Message}", LoggingTarget.Database);
            }

            return new LazerImportRecord();
        }

        /// <summary>
        /// Add everything which is in both libraries.
        /// </summary>
        /// <param name="source">osu!lazer's library.</param>
        /// <param name="destination">scosu's library.</param>
        public void Update(Realm source, Realm destination)
        {
            var sets = destination.All<BeatmapSetInfo>().Where(s => !s.DeletePending).AsEnumerable().Select(s => LazerImporter.GetKey(s.Hash, s.ID)).ToHashSet();

            foreach ((var item, string key) in LazerImporter.GetItems(source, @"BeatmapSet").Where(i => sets.Contains(i.key)))
                BeatmapSets[key] = item.DynamicApi.Get<int>(nameof(BeatmapSetInfo.OnlineID));

            var scores = destination.All<ScoreInfo>().AsEnumerable().Select(s => LazerImporter.GetKey(s.Hash, s.ID)).ToHashSet();
            Scores.UnionWith(LazerImporter.GetItems(source, @"Score").Select(i => i.key).Where(scores.Contains));

            var skins = destination.All<SkinInfo>().AsEnumerable().Select(s => LazerImporter.GetKey(s.Hash, s.ID)).ToHashSet();
            Skins.UnionWith(LazerImporter.GetItems(source, @"Skin").Select(i => i.key).Where(skins.Contains));

            var collections = LazerImporter.GetCollections(destination);

            foreach (var item in source.DynamicApi.All(@"BeatmapCollection"))
            {
                string name = item.DynamicApi.Get<string>(nameof(BeatmapCollection.Name));

                if (!collections.TryGetValue(name, out var beatmaps))
                    continue;

                if (!Collections.TryGetValue(name, out var known))
                    Collections[name] = known = new HashSet<string>();

                known.UnionWith(item.DynamicApi.GetList<string>(nameof(BeatmapCollection.BeatmapMD5Hashes)).Where(beatmaps.Contains));
            }
        }

        public void Save(Storage storage)
        {
            using var stream = storage.CreateFileSafely(filename);
            using var writer = new StreamWriter(stream);
            writer.Write(JsonConvert.SerializeObject(this));
        }
    }
}
