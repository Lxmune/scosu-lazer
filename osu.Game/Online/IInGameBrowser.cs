// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using osu.Framework.Graphics.Primitives;

namespace osu.Game.Online
{
    /// <summary>
    /// scosu: a web view shown over the game window (see <see cref="Overlays.WebsiteOverlay"/>), for the platforms that have one.
    /// It only goes to this server's website and osu.ppy.sh. Its methods can be called from any thread; its events can come from any thread.
    /// </summary>
    public interface IInGameBrowser : IDisposable
    {
        void Navigate(string url);

        void SetLogin(int? userId, bool connecting);

        /// <summary>
        /// Starts the view, hidden, on <paramref name="url"/> (unless it already has a page), so that opening a page later is quick.
        /// </summary>
        void Preload(string url);

        /// <summary>
        /// Where the view goes, in pixels of the window.
        /// </summary>
        void SetBounds(RectangleI bounds);

        void SetVisible(bool visible);

        /// <summary>
        /// Parts of the view (in pixels of the window) where the game shows something over it (a tooltip, a notification):
        /// the view leaves them out so that the game shows through. Empty for none.
        /// </summary>
        void SetCutouts(IReadOnlyList<RectangleI> cutouts);

        /// <summary>
        /// How many pixels of the window a pixel of the page takes: the game's UI scale, so pages are as big as the game around them.
        /// </summary>
        void SetScale(float scale);

        /// <summary>
        /// The game's language (a culture name, <c>fr</c>, <c>pt-BR</c>): the website shows its pages in it.
        /// A page already shown is loaded again in the new language.
        /// </summary>
        void SetLanguage(string culture);

        void GoBack();

        void GoForward();

        void Reload();

        event Action<string>? TitleChanged;

        event Action<string>? UrlChanged;

        event Action<bool>? LoadingChanged;

        /// <summary>
        /// Escape was pressed in the view.
        /// </summary>
        event Action? CloseRequested;

        /// <summary>
        /// An <c>osu://</c> link was activated inside the view (for example, "Open in game" on a beatmap page).
        /// </summary>
        event Action<string>? OsuLinkRequested;

        /// <summary>
        /// A beatmap set download link (<c>/api/v2/beatmapsets/{id}/download</c>) was activated inside the view.
        /// Handed to the game's built-in downloader so it downloads and imports straight into scosu.
        /// </summary>
        event Action<int>? BeatmapDownloadRequested;

        /// <summary>
        /// The view couldn't be made: pages open in the system's browser instead.
        /// </summary>
        event Action<string>? Failed;
    }
}
