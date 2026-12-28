// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Game.Models;
using osu.Game.Rulesets;
using Realms;
using Realms.Schema;

namespace osu.Game.Database
{
    /// <summary>
    /// Copies items between libraries with different layouts.
    /// </summary>
    internal static class RealmItemCopier
    {
        /// <summary>
        /// Add a copy of an item, with everything scosu has a place for.
        /// </summary>
        public static IRealmObject Copy(Realm destination, IRealmObject item)
        {
            string table = item.ObjectSchema!.Name;
            IRealmObject copy;

            if (item.ObjectSchema.TryFindProperty(@"ID", out _))
            {
                var id = item.DynamicApi.Get<Guid>(@"ID");

                if (destination.DynamicApi.Find(table, id) != null)
                    id = Guid.NewGuid();

                copy = (IRealmObject)destination.DynamicApi.CreateObject(table, id);
            }
            else
                copy = (IRealmObject)destination.DynamicApi.CreateObject(table);

            copyFields(destination, item, copy);
            return copy;
        }

        private static void copyFields(Realm destination, IRealmObjectBase item, IRealmObjectBase copy)
        {
            foreach (var field in copy.ObjectSchema!)
            {
                string name = field.Name;

                if (field.IsPrimaryKey || field.LinkOriginPropertyName != null || !item.ObjectSchema!.TryFindProperty(name, out _))
                    continue;

                if (field.Type.HasFlag(PropertyType.Array))
                    copyList(destination, item, copy, field);
                else if (field.ObjectType == null)
                    copy.DynamicApi.Set(name, item.DynamicApi.Get<RealmValue>(name));
                else if (item.DynamicApi.Get<IRealmObjectBase?>(name) is IRealmObjectBase child)
                {
                    if (child is IEmbeddedObject)
                        copyFields(destination, child, destination.DynamicApi.CreateEmbeddedObjectForProperty(copy, name));
                    else if (getLinked(destination, (IRealmObject)child) is IRealmObject linked)
                        copy.DynamicApi.Set(name, RealmValue.Object(linked));
                }
            }
        }

        private static IRealmObject? getLinked(Realm destination, IRealmObject item)
        {
            switch (item.ObjectSchema!.Name)
            {
                case @"File":
                    string hash = item.DynamicApi.Get<string>(nameof(RealmFile.Hash));
                    return destination.Find<RealmFile>(hash) ?? destination.Add(new RealmFile { Hash = hash });

                case @"Ruleset":
                    return destination.Find<RulesetInfo>(item.DynamicApi.Get<string>(nameof(RulesetInfo.ShortName)));

                case @"BeatmapMetadata":
                    return Copy(destination, item);

                default:
                    // Between a beatmap set, its beatmaps and their scores, which are linked once they are all there.
                    return null;
            }
        }

        private static void copyList(Realm destination, IRealmObjectBase item, IRealmObjectBase copy, Property field)
        {
            string name = field.Name;

            if (field.ObjectType == null)
            {
                var values = copy.DynamicApi.GetList<RealmValue>(name);

                foreach (var value in item.DynamicApi.GetList<RealmValue>(name))
                    values.Add(value);
            }
            else if (destination.Schema.TryFindObjectSchema(field.ObjectType, out var schema) && schema.BaseType == ObjectSchema.ObjectType.EmbeddedObject)
            {
                var values = copy.DynamicApi.GetList<IEmbeddedObject>(name);

                foreach (var value in item.DynamicApi.GetList<IEmbeddedObject>(name))
                    copyFields(destination, value, destination.DynamicApi.AddEmbeddedObjectToList(values));
            }
        }
    }
}
