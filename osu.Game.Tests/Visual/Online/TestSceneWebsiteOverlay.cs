// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Testing;
using osu.Game.Online;
using osu.Game.Overlays;

namespace osu.Game.Tests.Visual.Online
{
    /// <summary>
    /// scosu: the website in the game, with a stand-in for the web view.
    /// </summary>
    public partial class TestSceneWebsiteOverlay : OsuTestScene
    {
        private FakeBrowser browser = null!;
        private WebsiteOverlay overlay = null!;
        private bool obscured;
        private Box tooltip = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create", () =>
            {
                obscured = false;
                Children = new Drawable[]
                {
                    overlay = new WebsiteOverlay(browser = new FakeBrowser()) { IsObscured = () => obscured },
                    // Stands for a tooltip of the game over the view.
                    tooltip = new Box
                    {
                        RelativePositionAxes = Axes.Both,
                        Position = new osuTK.Vector2(0.5f),
                        Size = new osuTK.Vector2(200, 100),
                        Alpha = 0,
                    },
                };
                overlay.DrawnOver = () => new Drawable[] { tooltip };
            });
        }

        [Test]
        public void TestShowsPage()
        {
            AddStep("open a profile", () => overlay.Open("https://scosu.net/users/42"));
            AddAssert("navigated", () => browser.Url, () => Is.EqualTo("https://scosu.net/users/42"));
            AddUntilStep("view shown once settled", () => browser.Visible);
            AddAssert("in the game's language", () => browser.Language, () => Is.EqualTo("en"));
            AddAssert("page scaled like the game", () => browser.Scale, () => Is.EqualTo(overlay.ScreenSpaceDrawQuad.Width / overlay.DrawWidth).Within(0.02f));
            AddAssert("view over the body", () => browser.Bounds.Width > 0 && browser.Bounds.Height > 0);

            AddAssert("only the bar with the buttons", () => shown(overlay.ChildrenOfType<OverlayTitle>().Single()), () => Is.False);
            AddAssert("view right under it", () => browser.Bounds.Y - overlay.ScreenSpaceDrawQuad.TopLeft.Y,
                () => Is.EqualTo(44 * overlay.ScreenSpaceDrawQuad.Width / overlay.DrawWidth).Within(2));

            AddStep("something opens over it", () => obscured = true);
            AddUntilStep("view steps aside", () => !browser.Visible);
            AddStep("it closes", () => obscured = false);
            AddUntilStep("view back", () => browser.Visible);

            AddStep("escape in the view", () => browser.RaiseClose());
            AddUntilStep("overlay hidden", () => overlay.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("view hidden", () => !browser.Visible);
        }

        private static bool shown(Drawable drawable)
        {
            for (Drawable? d = drawable; d != null; d = d.Parent)
            {
                if (!d.IsPresent)
                    return false;
            }

            return true;
        }

        [Test]
        public void TestCutsOutWhatsDrawnOver()
        {
            AddStep("open a profile", () => overlay.Open("https://scosu.net/users/42"));
            AddUntilStep("view shown", () => browser.Visible);
            AddAssert("nothing cut out", () => browser.Cutouts, () => Is.Empty);

            AddStep("tooltip over the page", () => tooltip.Alpha = 1);
            AddUntilStep("cut out of the view", () => browser.Cutouts.Count == 1 && browser.Cutouts[0].Contains(tooltip.ScreenSpaceDrawQuad.AABB));
            AddAssert("view still shown", () => browser.Visible);

            AddStep("tooltip half over the header", () =>
            {
                tooltip.Position = new osuTK.Vector2(0.5f, 0);
                tooltip.Height = 400;
            });
            AddUntilStep("only the part over the view", () => browser.Cutouts.Count == 1 && browser.Cutouts[0].Y == browser.Bounds.Y);

            AddStep("tooltip gone", () => tooltip.Alpha = 0);
            AddUntilStep("nothing cut out", () => browser.Cutouts, () => Is.Empty);
        }

        [Test]
        public void TestPreloadsTheWebsite()
        {
            AddStep("start in the background", () => overlay.Preload());
            AddAssert("started on the website", () => browser.Preloaded, () => Is.EqualTo(API.Endpoints.WebsiteUrl));
            AddAssert("not shown", () => overlay.State.Value == Visibility.Hidden && !browser.Visible);
        }

        [Test]
        public void TestHandlesOsuLinks()
        {
            AddStep("open a beatmap page", () => overlay.Open("https://scosu.net/beatmapsets/123"));
            AddUntilStep("view shown", () => browser.Visible);
            AddStep("click open in game", () => browser.RaiseOsuLink("osu://b/456"));
            AddUntilStep("overlay hidden", () => overlay.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("view hidden", () => !browser.Visible);
        }

        [Test]
        public void TestFailure()
        {
            AddStep("open a profile", () => overlay.Open("https://scosu.net/users/42"));
            AddStep("the view can't be made", () => browser.RaiseFailed());
            AddUntilStep("overlay hidden", () => overlay.State.Value, () => Is.EqualTo(Visibility.Hidden));
            AddAssert("no longer used", () => !overlay.Usable);
        }

        private class FakeBrowser : IInGameBrowser
        {
            public void SetLogin(int? userId, bool connecting) { }
            public string? Url;
            public RectangleI Bounds;
            public bool Visible;
            public string? Preloaded;
            public float Scale;
            public string? Language;
            public IReadOnlyList<RectangleI> Cutouts = Array.Empty<RectangleI>();

            public void Navigate(string url) => Url = url;
            public void Preload(string url) => Preloaded = url;
            public void SetBounds(RectangleI bounds) => Bounds = bounds;
            public void SetVisible(bool visible) => Visible = visible;
            public void SetScale(float scale) => Scale = scale;
            public void SetLanguage(string culture) => Language = culture;
            public void SetCutouts(IReadOnlyList<RectangleI> cutouts) => Cutouts = cutouts.ToArray();

            public void GoBack()
            {
            }

            public void GoForward()
            {
            }

            public void Reload()
            {
            }

            public void RaiseClose() => CloseRequested?.Invoke();
            public void RaiseOsuLink(string url) => OsuLinkRequested?.Invoke(url);
            public void RaiseBeatmapDownload(int setId) => BeatmapDownloadRequested?.Invoke(setId);
            public void RaiseFailed() => Failed?.Invoke("no WebView2");

            public event Action<string>? TitleChanged
            {
                add { }
                remove { }
            }

            public event Action<string>? UrlChanged
            {
                add { }
                remove { }
            }

            public event Action<bool>? LoadingChanged
            {
                add { }
                remove { }
            }

            public event Action? CloseRequested;
            public event Action<string>? OsuLinkRequested;
            public event Action<int>? BeatmapDownloadRequested;
            public event Action<string>? Failed;

            public void Dispose()
            {
            }
        }
    }
}
