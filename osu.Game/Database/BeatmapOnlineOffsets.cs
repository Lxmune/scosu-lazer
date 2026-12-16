// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Newtonsoft.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;
using Realms;

namespace osu.Game.Database
{
    // Keep offsets with the library, outside the schema shared with official schema-52 clients.
    internal sealed class ClientRealmConfiguration : RealmConfiguration
    {
        public readonly BeatmapOnlineOffsets Offsets;

        public ClientRealmConfiguration(string path, BeatmapOnlineOffsets offsets)
            : base(path)
        {
            Offsets = offsets;
        }
    }

    internal sealed class BeatmapOnlineOffsets
    {
        private readonly Storage storage;
        private readonly string filename;
        private readonly Lock sync = new Lock();
        private Dictionary<Guid, short>? offsets;

        public BeatmapOnlineOffsets(Storage storage, string database)
        {
            this.storage = storage;
            filename = Path.ChangeExtension(database, "online-offsets.json");
        }

        public short Get(Guid id)
        {
            lock (sync)
                return load().GetValueOrDefault(id);
        }

        public void Set(Guid id, short offset)
        {
            lock (sync)
            {
                var values = load();
                if (values.GetValueOrDefault(id) == offset)
                    return;

                if (offset == 0)
                    values.Remove(id);
                else
                    values[id] = offset;

                try
                {
                    save(values);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Logger.Log($"Could not cache the online beatmap offset: {e.Message}", LoggingTarget.Database);
                }
            }
        }

        public void Import(Dictionary<Guid, short> values)
        {
            lock (sync)
            {
                save(values);
                offsets = values;
            }
        }

        private Dictionary<Guid, short> load()
        {
            if (offsets != null)
                return offsets;

            if (storage.Exists(filename))
            {
                try
                {
                    using var stream = storage.GetStream(filename);
                    using var reader = new StreamReader(stream);
                    offsets = JsonConvert.DeserializeObject<Dictionary<Guid, short>>(reader.ReadToEnd());
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
                {
                    Logger.Log($"Could not read the online beatmap offsets: {e.Message}", LoggingTarget.Database);
                }
            }

            return offsets ??= new Dictionary<Guid, short>();
        }

        private void save(Dictionary<Guid, short> values)
        {
            using var stream = storage.CreateFileSafely(filename);
            using var writer = new StreamWriter(stream);
            writer.Write(JsonConvert.SerializeObject(values));
        }
    }
}
