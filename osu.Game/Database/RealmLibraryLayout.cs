// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using Realms;
using Realms.Schema;

namespace osu.Game.Database
{
    /// <summary>
    /// Fits scosu's models to a library which a later version of osu!lazer has updated.
    /// </summary>
    internal static class RealmLibraryLayout
    {
        /// <summary>
        /// Get a layout which has everything in the library, with scosu's models for what they know of it.
        /// </summary>
        /// <param name="known">The layout of scosu's models.</param>
        /// <param name="stored">The layout of the library, as read from the file.</param>
        /// <param name="problems">What makes the library unusable, if anything.</param>
        public static RealmSchema Merge(RealmSchema known, RealmSchema stored, out IReadOnlyList<string> problems)
        {
            var found = new List<string>();
            var merged = known.GetBuilder();

            foreach (var table in known)
            {
                if (stored.TryFindObjectSchema(table.Name, out var storedTable))
                    merged[table.Name] = mergeTable(table, storedTable, found);
                else
                    found.Add($"{table.Name} is missing");
            }

            foreach (var table in stored.Where(t => !known.TryFindObjectSchema(t.Name, out _)))
                merged.Add(table);

            problems = found;
            return merged.Build();
        }

        private static ObjectSchema mergeTable(ObjectSchema known, ObjectSchema stored, List<string> problems)
        {
            var merged = known.GetBuilder();

            if (known.BaseType != stored.BaseType)
                problems.Add($"{known.Name} is now {stored.BaseType}");

            foreach (var property in known)
            {
                // Links from the other side only exist in the models.
                if (property.LinkOriginPropertyName != null)
                    continue;

                if (!stored.TryFindProperty(property.Name, out var storedProperty))
                {
                    problems.Add($"{known.Name}.{property.Name} is missing");
                    continue;
                }

                if (property.Type != storedProperty.Type || property.ObjectType != storedProperty.ObjectType || property.IsPrimaryKey != storedProperty.IsPrimaryKey)
                {
                    problems.Add($"{known.Name}.{property.Name} has changed");
                    continue;
                }

                // Realm adds and removes indexes to match the layout it is given.
                if (property.IndexType != storedProperty.IndexType)
                    merged[property.Name] = withIndex(property, storedProperty.IndexType);
            }

            foreach (var property in stored.Where(p => !known.TryFindProperty(p.Name, out _)))
            {
                // Anything added by scosu would be without the linked object. osu!lazer may expect one to always be there, and crash.
                if ((property.Type & ~PropertyType.Nullable) == PropertyType.Object)
                    problems.Add($"{known.Name}.{property.Name} is a new link");

                merged.Add(property);
            }

            return merged.Build();
        }

        private static Property withIndex(Property property, IndexType indexType) =>
            Property.Primitive(property.Name, getValueType(property.Type), property.IsPrimaryKey, indexType, property.Type.HasFlag(PropertyType.Nullable), property.ManagedName);

        /// <summary>
        /// Only covers the types which can have an index.
        /// </summary>
        private static RealmValueType getValueType(PropertyType type) => (type & ~PropertyType.Nullable) switch
        {
            PropertyType.Int => RealmValueType.Int,
            PropertyType.Bool => RealmValueType.Bool,
            PropertyType.String => RealmValueType.String,
            PropertyType.Date => RealmValueType.Date,
            PropertyType.ObjectId => RealmValueType.ObjectId,
            PropertyType.Guid => RealmValueType.Guid,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };
    }
}
