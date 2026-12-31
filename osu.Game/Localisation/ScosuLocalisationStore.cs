// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    /// <summary>
    /// scosu's own translations (<c>osu.Game/Resources/Localisation/&lt;culture&gt;.json</c>), and osu!'s for every other text.
    /// </summary>
    /// <remarks>
    /// scosu translates its own texts, and osu!'s where scosu changed the English one: osu!'s translation would still say what osu! says.
    /// <c>en.json</c> lists those keys so that missing scosu translations use the English text from the code.
    /// </remarks>
    public class ScosuLocalisationStore : ILocalisationStore
    {
        public const string KEY_PREFIX = @"osu.Game.Resources.Localisation.";

        private const string resource_prefix = @"osu.Game.Resources.Localisation.";

        private static readonly Lazy<Dictionary<string, string>> scosu_english = new Lazy<Dictionary<string, string>>(() => ReadTranslations(@"en"));

        private readonly ResourceManagerLocalisationStore osuStore;
        private readonly Lazy<Dictionary<string, string>> translations;

        public CultureInfo EffectiveCulture { get; }

        public ScosuLocalisationStore(string cultureCode)
        {
            osuStore = new ResourceManagerLocalisationStore(cultureCode);
            EffectiveCulture = cultureCode == @"hi" ? HindiDates.CreateCulture(osuStore.EffectiveCulture) : osuStore.EffectiveCulture;
            // The stores of all languages are made at startup: read a language's texts when it is used.
            translations = new Lazy<Dictionary<string, string>>(() => EffectiveCulture.Name == @"en" ? new Dictionary<string, string>() : loadTranslations(EffectiveCulture.Name));
        }

        private static Dictionary<string, string> loadTranslations(string culture)
        {
            var texts = ReadTranslations(culture);
            var supplemental = readFile($@"{culture}-osu");

            if (supplemental != null)
            {
                foreach (var (key, value) in supplemental)
                    texts.TryAdd(key, value);
            }

            if (culture == @"hi")
            {
                foreach (string key in texts.Keys)
                    texts[key] = HindiText.Encode(texts[key]);
            }

            return texts;
        }

        /// <summary>
        /// The texts of one language, by key without <see cref="KEY_PREFIX"/>. Empty if scosu has none.
        /// </summary>
        public static Dictionary<string, string> ReadTranslations(string cultureName) => readFile(cultureName) ?? new Dictionary<string, string>();

        private static Dictionary<string, string>? readFile(string cultureName)
        {
            using (var stream = typeof(ScosuLocalisationStore).Assembly.GetManifestResourceStream($@"{resource_prefix}{cultureName}.json"))
            {
                if (stream == null)
                    return null;

                using (var reader = new StreamReader(stream))
                    return JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd());
            }
        }

        public string? Get(string lookup)
        {
            if (EffectiveCulture.Name == @"en")
                return null;

            if (lookup.StartsWith(KEY_PREFIX, StringComparison.Ordinal))
            {
                string key = lookup.Substring(KEY_PREFIX.Length);

                if (translations.Value.TryGetValue(key, out string? translation) && !string.IsNullOrWhiteSpace(translation))
                    return translation;

                if (scosu_english.Value.ContainsKey(key))
                    return null;
            }

            return osuStore.Get(lookup);
        }

        public Task<string?> GetAsync(string lookup, CancellationToken cancellationToken = default) => Task.FromResult(Get(lookup));

        public Stream GetStream(string name) => osuStore.GetStream(name);

        public IEnumerable<string> GetAvailableResources() => osuStore.GetAvailableResources();

        public void Dispose() => osuStore.Dispose();
    }
}
