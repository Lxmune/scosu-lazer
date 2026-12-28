// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using NUnit.Framework;
using osu.Framework.Extensions;
using osu.Game.Beatmaps;
using osu.Game.Collections;
using osu.Game.Database;
using osu.Game.Extensions;
using osu.Game.Models;
using osu.Game.Rulesets;
using osu.Game.Scoring;
using osu.Game.Skinning;
using Realms;
using Realms.Schema;

namespace osu.Game.Tests.Database
{
    /// <summary>
    /// A data folder of osu!lazer in the temporary directory, made with the same models.
    /// </summary>
    public class TestLazerLibrary : IDisposable
    {
        private readonly string path = Directory.CreateTempSubdirectory("osu-library-").FullName;

        public LazerLibrary Library => LazerLibrary.FromFolder(path)!;

        public string DatabasePath => Path.Combine(path, "client.realm");

        private RealmConfiguration configuration => new RealmConfiguration(DatabasePath) { SchemaVersion = 53 };

        public TestLazerLibrary()
        {
            // As well as what isn't on scosu's side yet.
            Write(r => r.Add(new RulesetInfo("osu", "osu!'s", "elsewhere", 0) { Available = true }));
        }

        public Realm Open() => open(configuration);

        /// <summary>
        /// Realm sends its notifications through the context of the thread. NUnit's runs them on any other thread, where realm crashes.
        /// </summary>
        private static Realm open(RealmConfiguration configuration)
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

        public T Run<T>(Func<Realm, T> action)
        {
            using var realm = Open();
            return action(realm);
        }

        public T RunDynamic<T>(Func<Realm, T> action)
        {
            using var realm = open(new RealmConfiguration(DatabasePath) { IsDynamic = true });
            return action(realm);
        }

        public void Write(Action<Realm> action)
        {
            using var realm = Open();
            realm.Write(() => action(realm));
        }

        public string FilePath(string hash) => Path.Combine(path, "files", new RealmFile { Hash = hash }.GetStoragePath());

        public string Store(string contents)
        {
            string hash = contents.ComputeSHA2Hash();
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath(hash))!);
            File.WriteAllText(FilePath(hash), contents);
            return hash;
        }

        private RealmNamedFileUsage file(Realm realm, string name, string contents)
        {
            string hash = Store(contents);
            return new RealmNamedFileUsage(realm.Find<RealmFile>(hash) ?? realm.Add(new RealmFile { Hash = hash }), name);
        }

        /// <summary>
        /// Adds a set with an easy and a hard difficulty, with something other than the default for every field.
        /// </summary>
        public Guid AddSet(int onlineId, string title)
        {
            Guid id = Guid.Empty;

            Write(r =>
            {
                var set = new BeatmapSetInfo
                {
                    OnlineID = onlineId,
                    DateAdded = new DateTimeOffset(2020, 1, 1 + onlineId % 28, 0, 0, 0, TimeSpan.Zero),
                    DateRanked = new DateTimeOffset(2019, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    DateSubmitted = new DateTimeOffset(2018, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    Status = BeatmapOnlineStatus.Ranked,
                    OnlineOffset = 3,
                };

                set.Files.Add(file(r, "audio.mp3", $"audio of {title}"));
                set.Files.Add(file(r, "sb/shared.png", "in every set"));

                foreach (string difficulty in new[] { "Easy", "Hard" })
                {
                    string contents = $"{title} {difficulty}";
                    set.Files.Add(file(r, $"{difficulty}.osu", contents));

                    var beatmap = new BeatmapInfo(r.Find<RulesetInfo>("osu"), new BeatmapDifficulty { ApproachRate = 9.5f, CircleSize = 4, SliderMultiplier = 1.8 },
                        new BeatmapMetadata(new RealmUser { Username = "mapper", OnlineID = 7, CountryString = "FR" })
                        {
                            Title = title, TitleUnicode = $"{title} é", Artist = "artist", ArtistUnicode = "ártist", Source = "source", Tags = "a b",
                            PreviewTime = 1234, AudioFile = "audio.mp3", BackgroundFile = "sb/shared.png", UserTags = { "aim", "tech" }
                        })
                    {
                        BeatmapSet = set,
                        DifficultyName = difficulty,
                        OnlineID = onlineId * 10 + (difficulty == "Easy" ? 1 : 2),
                        Hash = contents.ComputeSHA2Hash(),
                        MD5Hash = contents.ComputeMD5Hash(),
                        OnlineMD5Hash = contents.ComputeMD5Hash(),
                        Status = BeatmapOnlineStatus.Ranked,
                        StarRating = 5.5,
                        BPM = 180,
                        Length = 90000,
                        Hidden = difficulty == "Hard",
                        TotalObjectCount = 500,
                        EndTimeObjectCount = 40,
                        LastPlayed = new DateTimeOffset(2021, 1, 1, 0, 0, 0, TimeSpan.Zero),
                        LastOnlineUpdate = new DateTimeOffset(2021, 2, 1, 0, 0, 0, TimeSpan.Zero),
                        LastLocalUpdate = new DateTimeOffset(2021, 3, 1, 0, 0, 0, TimeSpan.Zero),
                        BeatDivisor = 6,
                        EditorTimestamp = 12.5,
                    };
                    beatmap.UserSettings.Offset = -12;
                    set.Beatmaps.Add(beatmap);
                }

                set.Hash = hashOf(set);
                id = set.ID;
                r.Add(set);
            });

            return id;
        }

        private static string hashOf(BeatmapSetInfo set) => string.Concat(set.Beatmaps.Select(b => b.Hash)).ComputeSHA2Hash();

        /// <summary>
        /// Replaces a set, as osu!lazer does for an update.
        /// </summary>
        public void UpdateSet(int onlineId, string difficulty, string contents)
        {
            Write(r =>
            {
                var set = r.All<BeatmapSetInfo>().Single(s => s.OnlineID == onlineId);
                var beatmap = set.Beatmaps.Single(b => b.DifficultyName == difficulty);
                string previous = beatmap.MD5Hash;

                set.Files.Remove(set.Files.Single(f => f.Filename == $"{difficulty}.osu"));
                set.Files.Add(file(r, $"{difficulty}.osu", contents));
                beatmap.Hash = contents.ComputeSHA2Hash();
                beatmap.MD5Hash = beatmap.OnlineMD5Hash = contents.ComputeMD5Hash();
                beatmap.TransferCollectionReferences(r, previous);
                set.Hash = hashOf(set);
            });
        }

        public void AddScore(Guid set, string replay) => Write(r =>
        {
            var beatmap = r.Find<BeatmapSetInfo>(set)!.Beatmaps[0];
            r.Add(new ScoreInfo(beatmap, beatmap.Ruleset, new RealmUser { Username = "player", OnlineID = 1234, CountryString = "FR" })
            {
                TotalScore = 987654, TotalScoreWithoutMods = 900000, MaxCombo = 321, Accuracy = 0.98, OnlineID = 5, LegacyOnlineID = 6, PP = 123.4, ClientVersion = "2026.1215.0",
                Date = new DateTimeOffset(2022, 1, 1, 0, 0, 0, TimeSpan.Zero), ModsJson = @"[{""acronym"":""HD""}]", StatisticsJson = @"{""great"":300}", MaximumStatisticsJson = @"{""great"":310}",
                Rank = ScoreRank.S, Hash = replay.ComputeSHA2Hash(), LegacyTotalScore = 11, IsLegacyScore = true, Combo = 7,
                Pauses = { 100, 2000 },
                Files = { file(r, "replay.osr", replay) },
            });
        });

        public void AddSkin(string name) => Write(r => r.Add(new SkinInfo(name, "creator", typeof(LegacySkin).AssemblyQualifiedName)
        {
            Hash = name.ComputeSHA2Hash(),
            Files = { file(r, "skin.ini", $"[General] {name}"), file(r, "cursor.png", "cursor") },
        }));

        public void AddCollection(string name, Guid set) => Write(r => r.Add(new BeatmapCollection(name, r.Find<BeatmapSetInfo>(set)!.Beatmaps.Select(b => b.MD5Hash).ToList())
        {
            LastModified = new DateTimeOffset(2023, 1, 1, 0, 0, 0, TimeSpan.Zero)
        }));

        public void AddToCollection(string name, Guid set) => Write(r =>
        {
            foreach (var beatmap in r.Find<BeatmapSetInfo>(set)!.Beatmaps)
                r.All<BeatmapCollection>().Single(c => c.Name == name).BeatmapMD5Hashes.Add(beatmap.MD5Hash);
        });

        public void ChangeLayout(ulong version, Action<RealmSchema.Builder> change)
        {
            var changed = new RealmConfiguration(DatabasePath) { SchemaVersion = version };
            var schema = changed.Schema.GetBuilder();
            change(schema);
            changed.Schema = schema.Build();
            open(changed).Dispose();
        }

        /// <summary>
        /// Everything in the library, and the files in its folder.
        /// </summary>
        public string[] Read() => RunDynamic(r => r.Schema.Where(t => t.BaseType == ObjectSchema.ObjectType.RealmObject).OrderBy(t => t.Name, StringComparer.Ordinal)
                                                   .SelectMany(t => Describe(r, t.Name)).ToArray())
                                  .Concat(Directory.GetFiles(Path.Combine(path, "files"), "*", SearchOption.AllDirectories).Order().Select(f => $"{f} {Convert.ToHexString(File.ReadAllBytes(f))}"))
                                  .ToArray();

        public ulong Version()
        {
            string copy = Path.Combine(path, "version.realm");
            File.Copy(DatabasePath, copy);
            var error = Assert.Throws<Realms.Exceptions.RealmException>(() => open(new RealmConfiguration(copy) { SchemaVersion = 1 }).Dispose())!;
            return ulong.Parse(Regex.Match(error.Message, @"last set version (\d+)").Groups[1].Value);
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

        public void Dispose()
        {
            try
            {
                Directory.Delete(path, true);
            }
            catch (IOException)
            {
                // Realm may still hold on to its files.
            }
        }
    }
}
