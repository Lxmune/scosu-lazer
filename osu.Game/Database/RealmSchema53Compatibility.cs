// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using osu.Framework.Logging;
using Realms;
using Realms.Schema;

namespace osu.Game.Database
{
    /// <summary>
    /// Exports the known online-offset schema to a separate schema-52 Realm. Realm migrations
    /// only run forwards, and WriteCopy preserves the original schema version.
    /// </summary>
    internal sealed class RealmSchema53Compatibility
    {
        private readonly Realm destination;
        private readonly Dictionary<IRealmObject, IRealmObject> links = new Dictionary<IRealmObject, IRealmObject>();
        private readonly Dictionary<Guid, short> offsets = new Dictionary<Guid, short>();
        private readonly HashSet<string> linkedTypes;

        private RealmSchema53Compatibility(Realm destination)
        {
            this.destination = destination;
            linkedTypes = destination.Schema.SelectMany(t => t)
                                     .Where(p => p.ObjectType != null && p.LinkOriginPropertyName == null)
                                     .Select(p => p.ObjectType!).ToHashSet();
        }

        public static void Convert(ClientRealmConfiguration config)
        {
            string path = config.DatabasePath;
            string temporary = $"{path}.{Guid.NewGuid():N}.realm";
            string backup = $"{Path.ChangeExtension(path, null)}_{Guid.NewGuid():N}_schema53.realm";
            var target = new RealmConfiguration(temporary)
            {
                SchemaVersion = config.SchemaVersion,
                Schema = config.Schema,
                IsDynamic = true,
                FallbackPipePath = config.FallbackPipePath,
            };

            try
            {
                Logger.Log($"Converting {path} for schema 52. Keeping the original at {backup}.", LoggingTarget.Database);
                // Block concurrent writers on Windows and detect changes on filesystems
                // which do not enforce sharing flags.
                using var guard = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                var modified = File.GetLastWriteTimeUtc(path);
                long length = guard.Length;
                Dictionary<Guid, short> offsets;
                using (var source = Realm.GetInstance(new RealmConfiguration(path) { IsReadOnly = true, IsDynamic = true }))
                using (var output = Realm.GetInstance(target))
                {
                    var converter = new RealmSchema53Compatibility(output);
                    converter.checkSchema(source.Schema);
                    output.Write(() => converter.copy(source));
                    converter.verifyCounts(source);
                    offsets = converter.offsets;
                }

                // Reopen with the game's actual models before atomically exchanging the files.
                using (Realm.GetInstance(new RealmConfiguration(temporary) { SchemaVersion = config.SchemaVersion, IsReadOnly = true }))
                {
                }

                if (File.GetLastWriteTimeUtc(path) != modified || new FileInfo(path).Length != length)
                    throw new IOException("The database changed during conversion. Close both clients and retry.");

                config.Offsets.Import(offsets);
                File.Replace(temporary, path, backup);
            }
            finally
            {
                Realm.DeleteRealm(target);
                File.Delete(temporary + ".lock");
            }
        }

        private void checkSchema(RealmSchema source)
        {
            if (source.Count != destination.Schema.Count)
                throw new InvalidDataException("Unexpected Realm tables in the version 53 library.");

            if (!source.TryFindObjectSchema("BeatmapSet", out var set) || !set.TryFindProperty("OnlineOffset", out var offset) || offset.Type != PropertyType.Int)
                throw new InvalidDataException("Unrecognised version 53 beatmap schema.");

            foreach (var table in source)
            {
                if (!destination.Schema.TryFindObjectSchema(table.Name, out var expected) || expected.BaseType != table.BaseType)
                    throw new InvalidDataException($"Unexpected Realm table {table.Name}.");

                foreach (var property in table)
                {
                    if (table.Name == "BeatmapSet" && property.Name == "OnlineOffset" && property.Type == PropertyType.Int)
                        continue;

                    if (!expected.TryFindProperty(property.Name, out var field) || field.Type != property.Type
                        || field.ObjectType != property.ObjectType || field.IsPrimaryKey != property.IsPrimaryKey)
                        throw new InvalidDataException($"Unexpected Realm field {table.Name}.{property.Name}.");
                }

                if (expected.Any(p => p.LinkOriginPropertyName == null && !table.TryFindProperty(p.Name, out _)))
                    throw new InvalidDataException($"Missing fields in Realm table {table.Name}.");
            }
        }

        private void copy(Realm source)
        {
            foreach (var table in source.Schema.Where(t => t.BaseType == ObjectSchema.ObjectType.RealmObject))
            {
                foreach (var row in source.DynamicApi.All(table.Name))
                    copyRow(row);
            }
        }

        private IRealmObject copyRow(IRealmObject row)
        {
            if (links.TryGetValue(row, out var existing))
                return existing;

            var table = row.ObjectSchema!;
            var key = table.FirstOrDefault(p => p.IsPrimaryKey);
            var result = (IRealmObject)(!key.IsPrimaryKey
                ? destination.DynamicApi.CreateObject(table.Name)
                : key.Type == PropertyType.Guid
                    ? destination.DynamicApi.CreateObject(table.Name, row.DynamicApi.Get<Guid>(key.Name))
                    : destination.DynamicApi.CreateObject(table.Name, row.DynamicApi.Get<string>(key.Name)));

            // Register before descending so BeatmapSet -> Beatmap -> BeatmapSet retains identity.
            if (linkedTypes.Contains(table.Name))
                links.Add(row, result);

            copyFields(row, result);
            return result;
        }

        private void copyFields(IRealmObjectBase row, IRealmObjectBase result)
        {
            foreach (var field in row.ObjectSchema!)
            {
                if (field.IsPrimaryKey || field.LinkOriginPropertyName != null)
                    continue;

                string name = field.Name;
                if (row.ObjectSchema.Name == "BeatmapSet" && name == "OnlineOffset")
                {
                    short offset = row.DynamicApi.Get<short>(name);
                    if (offset != 0)
                        offsets.Add(row.DynamicApi.Get<Guid>("ID"), offset);
                }
                else if (field.Type.HasFlag(PropertyType.Array))
                    copyList(row, result, field);
                else if (field.ObjectType == null)
                    result.DynamicApi.Set(name, row.DynamicApi.Get<RealmValue>(name));
                else if (row.DynamicApi.Get<IRealmObjectBase?>(name) is { } child)
                {
                    if (child is IRealmObject linked)
                        result.DynamicApi.Set(name, RealmValue.Object(copyRow(linked)));
                    else
                        copyFields(child, destination.DynamicApi.CreateEmbeddedObjectForProperty(result, name));
                }
            }
        }

        private void copyList(IRealmObjectBase row, IRealmObjectBase result, Property field)
        {
            string name = field.Name;
            if (field.ObjectType == null)
            {
                if (name == "Pauses")
                    copyValues<long>();
                else
                    copyValues<string>();
            }
            else if (field.ObjectType == "RealmNamedFileUsage")
            {
                var output = result.DynamicApi.GetList<IEmbeddedObject>(name);
                foreach (var item in row.DynamicApi.GetList<IEmbeddedObject>(name))
                    copyFields(item, destination.DynamicApi.AddEmbeddedObjectToList(output));
            }
            else
            {
                var output = result.DynamicApi.GetList<IRealmObject>(name);
                foreach (var item in row.DynamicApi.GetList<IRealmObject>(name))
                    output.Add(copyRow(item));
            }

            void copyValues<T>()
            {
                var output = result.DynamicApi.GetList<T>(name);
                foreach (var item in row.DynamicApi.GetList<T>(name))
                    output.Add(item);
            }
        }

        private void verifyCounts(Realm source)
        {
            foreach (var table in source.Schema.Where(t => t.BaseType == ObjectSchema.ObjectType.RealmObject))
            {
                if (source.DynamicApi.All(table.Name).Count() != destination.DynamicApi.All(table.Name).Count())
                    throw new InvalidDataException($"Failed to preserve all rows of {table.Name}.");
            }
        }
    }
}
