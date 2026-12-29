// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using NUnit.Framework;
using osu.Framework.Localisation;
using osu.Game.Extensions;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Rulesets.Catch;
using osu.Game.Rulesets.Mania;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Taiko;
using WebCommonStrings = osu.Game.Resources.Localisation.Web.CommonStrings;

namespace osu.Game.Tests.Localisation
{
    /// <summary>
    /// The translation files in <c>osu.Game/Resources/Localisation</c>:
    /// <list type="bullet">
    /// <item><c>en.json</c>: the English texts scosu translates (its own, and osu!'s where scosu says something else). Every language has all of them.</item>
    /// <item><c>en-osu.json</c>: osu!'s other texts, for languages osu! isn't translated to (<c>hi-osu.json</c>).</item>
    /// </list>
    /// Both lists come from the code. After adding or changing a text, run this fixture with <c>SCOSU_WRITE_TEXTS=1</c> to write them again, then translate what's missing.
    /// </summary>
    [TestFixture]
    public class ScosuTranslationsTest
    {
        /// <summary>Languages osu! has no translations for, which need osu!'s own texts from us too.</summary>
        private static readonly string[] languages_missing_from_osu = { @"hi" };

        private static readonly Assembly[] assemblies =
        {
            typeof(OsuGameBase).Assembly, typeof(OsuRuleset).Assembly, typeof(TaikoRuleset).Assembly, typeof(CatchRuleset).Assembly, typeof(ManiaRuleset).Assembly,
        };

        private static IEnumerable<string> cultures => LanguageExtensions.SUPPORTED_LANGUAGES
                                                                         .Where(l => l != Language.en && l.ToString() != @"debug")
                                                                         .Select(l => new CultureInfo(l.ToCultureCode()).Name);

        [OneTimeSetUp]
        public void WriteTexts()
        {
            if (Environment.GetEnvironmentVariable(@"SCOSU_WRITE_TEXTS") != @"1")
                return;

            var (own, osu) = textsInCode();

            foreach (var (key, text) in webTextsInUse())
                osu[key] = text;

            write(@"en.json", own);
            write(@"en-osu.json", osu);

            Assert.Ignore($"Wrote {own.Count} own and {osu.Count} osu! texts. Build again to test them.");
        }

        [Test]
        public void TestEnglishListIsUpToDate()
        {
            var (own, osu) = textsInCode();

            const string how_to = @"run this fixture with SCOSU_WRITE_TEXTS=1";
            Assert.That(ScosuLocalisationStore.ReadTranslations(@"en"), Is.EquivalentTo(own), how_to);
            Assert.That(ScosuLocalisationStore.ReadTranslations(@"en-osu").Where(t => !t.Key.StartsWith(@"Web.", StringComparison.Ordinal)), Is.EquivalentTo(osu), how_to);
        }

        [TestCaseSource(nameof(cultures))]
        public void TestLanguageIsComplete(string culture)
        {
            check(culture, @"en");

            if (languages_missing_from_osu.Contains(culture))
                check($@"{culture}-osu", @"en-osu");
        }

        private static void check(string file, string englishFile)
        {
            var english = ScosuLocalisationStore.ReadTranslations(englishFile);
            var translated = ScosuLocalisationStore.ReadTranslations(file);

            Assert.Multiple(() =>
            {
                Assert.That(english.Keys.Except(translated.Keys), Is.Empty, $@"{file}: not translated");
                Assert.That(translated.Keys.Except(english.Keys), Is.Empty, $@"{file}: not in English");

                foreach (var (key, text) in translated)
                {
                    if (!english.TryGetValue(key, out string? original))
                        continue;

                    Assert.That(text.Trim(), Is.Not.Empty, $@"{file} {key}: empty");
                    Assert.That(text, Does.Not.Contain("\r"), $@"{file} {key}: line ending");
                    Assert.That(values(text), Is.EqualTo(values(original)), $@"{file} {key}: values like {{0}} differ from ""{original}""");

                    // Every plural form can show the number or leave it out, so forms are compared by which values they use overall (above).
                    if (!original.Contains('|'))
                        Assert.That(text, Does.Not.Contain("|"), $@"{file} {key}: plural forms in a text without any");
                    else
                        Assert.That(text.Split('|'), Has.Length.EqualTo(pluralForms(file)), $@"{file} {key}: number of plural forms");

                    object[] arguments = Enumerable.Repeat((object)1, 10).ToArray();
                    Assert.DoesNotThrow(() => _ = string.Format(CultureInfo.InvariantCulture, text, arguments), $@"{file} {key}: format");
                }
            });
        }

        /// <summary>How many <c>|</c>-separated forms a plural text has in a language, as osu!'s own translations do.</summary>
        private static int pluralForms(string file) => file.Split('-')[0] switch
        {
            @"ru" => 3,
            @"id" or @"ko" or @"ja" or @"zh" => 1,
            _ => 2,
        };

        private static string[] values(string text) => Regex.Matches(text, @"\{\d+[^}]*\}").Select(m => m.Value).Distinct().Order().ToArray();

        /// <summary>
        /// Every text in the code: the ones scosu translates, and the ones osu!'s translations are right for.
        /// </summary>
        private static (SortedDictionary<string, string> own, SortedDictionary<string, string> osu) textsInCode()
        {
            var own = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var osu = new SortedDictionary<string, string>(StringComparer.Ordinal);

            foreach (var type in assemblies.SelectMany(a => a.GetTypes()).Where(t => t.IsAbstract && t.IsSealed && t.Name.EndsWith(@"Strings", StringComparison.Ordinal)))
            {
                foreach (var (key, text) in textsIn(type))
                {
                    if (osuText(key) == text)
                        osu[key] = text;
                    else
                        own[key] = text;
                }
            }

            return (own, osu);
        }

        private static string? osuText(string key)
        {
            string[] split = key.Split(':', 2);

            try
            {
                return new ResourceManager(ScosuLocalisationStore.KEY_PREFIX + split[0], typeof(WebCommonStrings).Assembly).GetString(split[1], CultureInfo.InvariantCulture)?.ReplaceLineEndings("\n");
            }
            catch (MissingManifestResourceException)
            {
                return null;
            }
        }

        /// <summary>The texts of the website's (osu-web's) translations which the game shows.</summary>
        private static IEnumerable<(string key, string text)> webTextsInUse()
        {
            var webTypes = typeof(WebCommonStrings).Assembly.GetTypes().Where(t => t.Namespace == typeof(WebCommonStrings).Namespace).ToDictionary(t => t.Name);
            var used = new HashSet<(Type, string)>();

            foreach (string file in Directory.EnumerateFiles(repository(), @"*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(@".Tests") && !f.Contains(@"/obj/")))
            {
                foreach (Match match in Regex.Matches(File.ReadAllText(file), @"\b(\w+Strings)\.(\w+)"))
                {
                    if (webTypes.TryGetValue(match.Groups[1].Value, out var type))
                        used.Add((type, match.Groups[2].Value));
                }
            }

            return used.SelectMany(u => textsIn(u.Item1, u.Item2)).Distinct();
        }

        private static IEnumerable<(string key, string text)> textsIn(Type type, string? member = null)
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            foreach (var method in type.GetMethods(flags).Where(m => m.ReturnType == typeof(LocalisableString) || m.ReturnType == typeof(LocalisableString?)))
            {
                if (member != null && method.Name != member && method.Name != $@"get_{member}")
                    continue;

                // Picks one of the other texts.
                if (method.GetParameters().Any(p => p.ParameterType == typeof(APIRequest)))
                    continue;

                object? value = method.Invoke(null, method.GetParameters().Select(p => argumentFor(p.ParameterType)).ToArray());

                foreach (var translatable in translatablesIn(value))
                {
                    if (translatable.Key.StartsWith(ScosuLocalisationStore.KEY_PREFIX, StringComparison.Ordinal))
                        yield return (translatable.Key.Substring(ScosuLocalisationStore.KEY_PREFIX.Length), translatable.Format.ReplaceLineEndings("\n"));
                }
            }
        }

        private static object? argumentFor(Type type)
        {
            if (type == typeof(string)) return @"x";
            if (type == typeof(LocalisableString)) return (LocalisableString)@"x";
            if (Nullable.GetUnderlyingType(type) is Type inner) return argumentFor(inner);
            if (type == typeof(LocalisableString[])) return Enumerable.Repeat((LocalisableString)@"x", 10).ToArray();
            if (type == typeof(int)) return 2;

            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }

        private static IEnumerable<TranslatableString> translatablesIn(object? value)
        {
            if (value == null || value is string || value.GetType().IsPrimitive)
                yield break;

            if (value is TranslatableString translatable)
                yield return translatable;

            if (value is IEnumerable values)
            {
                foreach (object? inner in values)
                {
                    foreach (var found in translatablesIn(inner))
                        yield return found;
                }

                yield break;
            }

            if (value.GetType().Namespace?.StartsWith(@"osu.Framework.Localisation", StringComparison.Ordinal) != true)
                yield break;

            for (Type? type = value.GetType(); type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    foreach (var found in translatablesIn(field.GetValue(value)))
                        yield return found;
                }
            }
        }

        private static void write(string name, SortedDictionary<string, string> texts) =>
            File.WriteAllText(Path.Combine(repository(), @"osu.Game", @"Resources", @"Localisation", name), JsonConvert.SerializeObject(texts, Formatting.Indented).ReplaceLineEndings("\n") + "\n");

        private static string repository()
        {
            var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);

            while (!File.Exists(Path.Combine(directory!.FullName, @"osu.sln")))
                directory = directory.Parent;

            return directory.FullName;
        }
    }
}
