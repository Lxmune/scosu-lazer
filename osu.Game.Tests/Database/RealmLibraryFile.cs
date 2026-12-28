// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using osu.Game.Collections;
using Realms;
using Realms.Exceptions;
using Realms.Schema;

namespace osu.Game.Tests.Database
{
    /// <summary>
    /// Makes and inspects library files without scosu's own code.
    /// </summary>
    public static class RealmLibraryFile
    {
        /// <summary>
        /// Realm sends its notifications through the context of the thread. NUnit's runs them on any other thread, where realm crashes.
        /// </summary>
        public static Realm Open(RealmConfiguration configuration)
        {
            var context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);

            try
            {
                return Realm.GetInstance(configuration);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(context);
            }
        }

        /// <summary>
        /// Make a library as a much later version of osu!lazer would.
        /// </summary>
        /// <param name="path">The file to make.</param>
        /// <param name="usable">Whether it still has everything scosu needs.</param>
        public static void CreateNewer(string path, bool usable)
        {
            var configuration = new RealmConfiguration(path) { SchemaVersion = 1000 };

            if (!usable)
            {
                var schema = configuration.Schema.GetBuilder();
                var collection = schema[nameof(BeatmapCollection)].GetBuilder();
                collection.Remove(nameof(BeatmapCollection.LastModified));
                schema[nameof(BeatmapCollection)] = collection.Build();
                configuration.Schema = schema.Build();
            }

            Open(configuration).Dispose();
        }

        /// <summary>
        /// The version a library is stored at, whatever scosu asks for.
        /// </summary>
        public static ulong GetVersion(string path)
        {
            string copy = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.realm");
            File.Copy(path, copy);

            try
            {
                // Realm only tells when the version doesn't match. A dynamic one isn't checked.
                var error = Assert.Throws<RealmException>(() => Open(new RealmConfiguration(copy) { SchemaVersion = 1 }).Dispose())!;
                var match = Regex.Match(error.Message, @"last set version (\d+)");
                Assert.That(match.Success, Is.True, error.Message);
                return ulong.Parse(match.Groups[1].Value);
            }
            finally
            {
                Realm.DeleteRealm(new RealmConfiguration(copy));
            }
        }

        /// <summary>
        /// Every item of a table with everything in it, linked items included.
        /// </summary>
        public static IEnumerable<string> Describe(Realm realm, string table, params string[] except)
        {
            return realm.DynamicApi.All(table).ToArray().Select(o => item(o, 0));

            string item(IRealmObjectBase o, int depth) => string.Join(", ", o.ObjectSchema!.Where(p => p.LinkOriginPropertyName == null && !except.Contains(p.Name)).OrderBy(p => p.Name, StringComparer.Ordinal).Select(p =>
                $"{p.Name}={(p.Type.HasFlag(PropertyType.Array) ? string.Join(";", o.DynamicApi.GetList<RealmValue>(p.Name).Select(v => value(v, depth))) : value(o.DynamicApi.Get<RealmValue>(p.Name), depth))}"));

            string value(RealmValue v, int depth)
            {
                if (v.Type != RealmValueType.Object)
                    return v.ToString();

                var o = v.AsIRealmObject();

                switch (o.ObjectSchema!.Name)
                {
                    case "Ruleset":
                        return o.DynamicApi.Get<string>("ShortName");

                    case "File":
                        return o.DynamicApi.Get<string>("Hash");

                    case "Beatmap":
                    case "BeatmapSet":
                        return o.DynamicApi.Get<Guid>("ID").ToString();

                    default:
                        return $"({item(o, depth + 1)})";
                }
            }
        }
    }
}
