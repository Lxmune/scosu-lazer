// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;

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

        public static LazerImportRecord Load(Storage storage)
        {
            try
            {
                if (storage.Exists(filename))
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

        public void Save(Storage storage)
        {
            using var stream = storage.CreateFileSafely(filename);
            using var writer = new StreamWriter(stream);
            writer.Write(JsonConvert.SerializeObject(this));
        }
    }
}
