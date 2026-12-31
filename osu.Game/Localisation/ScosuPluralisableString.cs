// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    internal sealed class ScosuPluralisableString : PluralisableString, ILocalisableStringData
    {
        private static readonly LocalisationParameters croatian = pluralParameters(@"hr");
        private static readonly LocalisationParameters latvian = pluralParameters(@"lv");
        private static readonly LocalisationParameters portuguese = pluralParameters(@"pt");
        private static readonly LocalisationParameters spanish = pluralParameters(@"es");
        private static readonly LocalisationParameters malay = pluralParameters(@"ms");
        private static readonly LocalisationParameters chinese = pluralParameters(@"zh");

        private readonly TranslatableString text;

        public ScosuPluralisableString(TranslatableString text, int quantity, char separator)
            : base(text, quantity, separator)
        {
            this.text = text;
        }

        string ILocalisableStringData.GetLocalised(LocalisationParameters parameters)
        {
            if (parameters.Store is ScosuLocalisationStore store)
            {
                string rendered = text.GetLocalised(parameters);
                var translation = store.Get(text.Key);
                var rules = translation == null || translation == text.Format
                    ? ScosuTextFormatting.EnglishParameters
                    : store.EffectiveCulture.Name switch
                    {
                        // The framework's plural table expects neutral names or region codes with underscores.
                        @"hr-HR" => croatian,
                        @"lv-LV" => latvian,
                        @"pt-BR" => portuguese,
                        @"es-419" => spanish,
                        @"ms-MY" => malay,
                        @"zh-TW" => chinese,
                        _ => parameters,
                    };

                return new PluralisableString(rendered, Quantity, Separator).GetLocalised(rules);
            }

            return base.GetLocalised(parameters.Store == null ? ScosuTextFormatting.EnglishParameters : parameters);
        }

        public override string ToString() => ((ILocalisableStringData)this).GetLocalised(LocalisationParameters.DEFAULT);

        private static LocalisationParameters pluralParameters(string culture) =>
            new LocalisationParameters(new ResourceManagerLocalisationStore(culture), false);
    }
}
