// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Threading.Tasks;
using osu.Framework.Graphics.Rendering;
using osu.Framework.IO.Stores;
using osu.Framework.Text;

namespace osu.Game.Localisation
{
    /// <summary>
    /// Keep the main font list fixed while drawables load on other threads.
    /// Register the Hindi fonts inside this store only on the first Hindi glyph lookup.
    /// </summary>
    internal sealed class HindiFontStore : FontStore, ITexturedGlyphLookupStore
    {
        private readonly Lazy<FontStore> fonts;

        public HindiFontStore(IRenderer renderer, Action<FontStore> load)
            : base(renderer, null, 100)
        {
            fonts = new Lazy<FontStore>(() =>
            {
                load(this);
                return this;
            });
        }

        ITexturedCharacterGlyph? ITexturedGlyphLookupStore.Get(string? fontName, char character) =>
            character is >= '\uE000' and <= '\uEFFF' ? fonts.Value.Get(fontName, character) : null;

        Task<ITexturedCharacterGlyph?> ITexturedGlyphLookupStore.GetAsync(string fontName, char character) =>
            character is >= '\uE000' and <= '\uEFFF' ? fonts.Value.GetAsync(fontName, character) : Task.FromResult<ITexturedCharacterGlyph?>(null);
    }
}
