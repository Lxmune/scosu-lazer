// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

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
    /// <c>en.json</c> lists all of them. It is only read by tests, as the English texts are in the code.
    /// </remarks>
    public class ScosuLocalisationStore : ILocalisationStore
    {
        public const string KEY_PREFIX = @"osu.Game.Resources.Localisation.";

        private const string resource_prefix = @"osu.Game.Resources.Localisation.";

        private readonly ResourceManagerLocalisationStore osuStore;
        private readonly IReadOnlyDictionary<string, string> translations;

        public CultureInfo EffectiveCulture => osuStore.EffectiveCulture;

        public ScosuLocalisationStore(string cultureCode)
        {
            osuStore = new ResourceManagerLocalisationStore(cultureCode);
            translations = EffectiveCulture.Name == @"en" ? new Dictionary<string, string>() : ReadTranslations(EffectiveCulture.Name);
        }

        /// <summary>
        /// The texts of one language, by key without <see cref="KEY_PREFIX"/>. Empty if scosu has none.
        /// </summary>
        public static Dictionary<string, string> ReadTranslations(string cultureName)
        {
            using (var stream = typeof(ScosuLocalisationStore).Assembly.GetManifestResourceStream($@"{resource_prefix}{cultureName}.json"))
            {
                if (stream == null)
                    return new Dictionary<string, string>();

                using (var reader = new StreamReader(stream))
                    return JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd()) ?? new Dictionary<string, string>();
            }
        }

        public string? Get(string lookup)
        {
            if (lookup.StartsWith(KEY_PREFIX, System.StringComparison.Ordinal) && translations.TryGetValue(lookup.Substring(KEY_PREFIX.Length), out string? translation))
                return translation;

            return osuStore.Get(lookup);
        }

        public Task<string?> GetAsync(string lookup, CancellationToken cancellationToken = default) => Task.FromResult(Get(lookup));

        public Stream GetStream(string name) => osuStore.GetStream(name);

        public IEnumerable<string> GetAvailableResources() => osuStore.GetAvailableResources();

        public void Dispose() => osuStore.Dispose();
    }
}
