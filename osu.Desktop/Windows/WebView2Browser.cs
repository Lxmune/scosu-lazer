// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using osu.Framework.Extensions;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Online;

namespace osu.Desktop.Windows
{
    /// <summary>
    /// scosu: the in-game browser on Windows: a WebView2 (Microsoft Edge's engine, part of Windows 10 and 11) made a child of the game's window.
    /// WebView2 must be used from the thread of that window, which is the input thread: every call goes there.
    /// It only goes to this server's website and osu.ppy.sh; any other link is refused.
    /// To be quick, it's made in the background (<see cref="Preload"/>), a page of the website already shown opens another one in place
    /// (the site's <c>scosuNavigate</c>, without loading it again), and the page asked for only shows once it's drawn: until then the one before it
    /// (the website's home, the first time) is kept out of the window.
    /// What the game shows over it (<see cref="SetCutouts"/>) is cut out of its window (a window region), for the game to show through.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal class WebView2Browser : IInGameBrowser
    {
        private readonly GameHost host;
        private readonly string userDataFolder;
        private readonly string websiteHost;
        private readonly WebsiteSessionRequest sessionRequest;
        private readonly WebsiteBrowserSession session;

        private const string osu_host = @"osu.ppy.sh";

        private CoreWebView2Controller? controller;
        private bool creating;
        private bool failed;
        private bool disposed;

        private string? pendingUrl;
        private System.Drawing.Rectangle bounds;
        private bool visible;
        private float scale = 1;
        private string language = @"en";
        private string? defaultUserAgent;

        private IReadOnlyList<RectangleI> cutouts = Array.Empty<RectangleI>();

        // The windows the view made in the game's (its direct children), which the cutouts are taken out of.
        private IntPtr[] viewWindows = Array.Empty<IntPtr>();
        private HashSet<IntPtr> windowsBefore = new HashSet<IntPtr>();

        // The page asked for isn't drawn yet, the view still has the one before it: it's kept out of the window meanwhile.
        // Not hidden, as pages aren't drawn while they are.
        private bool awaitingContent;

        // Which page is awaited: the ones asked for before it no longer matter.
        private int awaitedPage;

        // The awaited page is being loaded, rather than opened by the website in the page already there.
        private bool awaitingDocument;

        // The view shows whatever it has after this long.
        private const double longest_wait = 8000;

        public event Action<string>? TitleChanged;
        public event Action<string>? UrlChanged;
        public event Action<bool>? LoadingChanged;
        public event Action? CloseRequested;
        public event Action<string>? OsuLinkRequested;
        public event Action<int>? BeatmapDownloadRequested;
        public event Action<string>? Failed;

        private WebView2Browser(GameHost host, string userDataFolder, string websiteUrl, string apiUrl, Func<string?> accessToken)
        {
            this.host = host;
            this.userDataFolder = userDataFolder;
            websiteHost = new Uri(websiteUrl).Host;
            sessionRequest = new WebsiteSessionRequest(websiteUrl, apiUrl, accessToken);
            session = new WebsiteBrowserSession(sessionRequest.Origin, currentPage, navigate, () => awaitContent(document: false),
                installCookies, clearCookies, exchangeSession, cookies => _ = sessionRequest.RevokeAsync(cookies),
                (action, delay) => host.InputThread.Scheduler.AddDelayed(() => onWindowThread(action), delay));
        }

        /// <summary>
        /// The browser, or null where WebView2 isn't installed.
        /// </summary>
        public static WebView2Browser? Create(GameHost host, string userDataFolder, string websiteUrl, string apiUrl, Func<string?> accessToken)
        {
            try
            {
                string version = CoreWebView2Environment.GetAvailableBrowserVersionString();

                if (string.IsNullOrEmpty(version))
                    return null;

                Logger.Log($@"In-game browser: WebView2 {version}");
                return new WebView2Browser(host, userDataFolder, websiteUrl, apiUrl, accessToken);
            }
            catch (Exception e)
            {
                Logger.Log($@"In-game browser unavailable (WebView2 isn't installed?): {e.Message}");
                return null;
            }
        }

        public void Navigate(string url) => onWindowThread(() =>
        {
            if (!isAllowed(url))
            {
                Logger.Log($@"In-game browser: refused {url}");
                LoadingChanged?.Invoke(false);
                return;
            }

            pendingUrl = url;

            if (controller == null)
            {
                ensureCreated();
                return;
            }

            session.Open(url);
        });

        public void SetLogin(int? userId, bool connecting) => onWindowThread(() => session.SetLogin(userId, connecting));

        private string? currentPage()
        {
            if (controller == null)
                return null;

            if (awaitingContent && pendingUrl != null)
                return pendingUrl;

            string source = controller.CoreWebView2.Source;
            return source == @"about:blank" || string.IsNullOrEmpty(source) ? pendingUrl : source;
        }

        private void navigate(string url, bool forceReload)
        {
            pendingUrl = url;
            var web = controller!.CoreWebView2;

            if (forceReload)
            {
                if (web.Source == url)
                {
                    awaitContent(document: true);
                    web.Reload();
                }
                else
                    load(url);

                return;
            }

            if (web.Source == url)
            {
                contentShown();
                LoadingChanged?.Invoke(false);
                return;
            }

            // A page of the website opens another one in place: much quicker than loading the site again.
            if (sameWebsitePage(web.Source, url, out string path))
            {
                awaitContent(document: false);

                string script = $@"(() => {{
                    if (typeof window.scosuNavigate !== 'function') return false;
                    const before = location.href;
                    window.scosuNavigate({JsonSerializer.Serialize(path)});
                    ({tell_when_drawn})({awaitedPage}, () => location.href !== before);
                    return true;
                }})()";

                web.ExecuteScriptAsync(script)
                   .ContinueWith(t => onWindowThread(() =>
                   {
                       if (pendingUrl != url)
                           return;

                       if (t.IsFaulted || t.GetResultSafely() != @"true")
                           load(url);
                   }));
                return;
            }

            load(url);
        }

        public void Preload(string url) => onWindowThread(() =>
        {
            if (controller != null || creating || !isAllowed(url))
                return;

            pendingUrl ??= url;
            ensureCreated();
        });

        private void exchangeSession(Action<WebsiteSessionResult> completed) => readCookies((session, csrf) =>
            sessionRequest.ExchangeAsync(session, csrf).ContinueWith(result => onWindowThread(() =>
                completed(result.IsCompletedSuccessfully ? result.GetResultSafely() : default))));

        // Set like the server's own answer would: for a URL and without a domain, which makes the cookie host-only, as the __Host- prefix requires.
        // The answer doesn't tell whether the browser kept it, so it's read again.
        private void installCookies(WebsiteSessionCookies cookies, Action<bool> installed)
        {
            Task.WhenAll(setCookie(WebsiteSessionRequest.SESSION_COOKIE, cookies.Session, true), setCookie(WebsiteSessionRequest.CSRF_COOKIE, cookies.Csrf, false))
                .ContinueWith(_ => onWindowThread(() => readCookies((session, csrf) =>
                {
                    bool kept = session == cookies.Session && csrf == cookies.Csrf;

                    if (!kept)
                        Logger.Log(@"In-game browser: the login's cookies weren't kept, pages are shown signed out");

                    installed(kept);
                })));
        }

        private Task setCookie(string name, string value, bool httpOnly)
        {
            try
            {
                return controller!.CoreWebView2.CallDevToolsProtocolMethodAsync(@"Network.setCookie", JsonSerializer.Serialize(new
                {
                    name,
                    value,
                    url = sessionRequest.Origin!.AbsoluteUri,
                    path = @"/",
                    secure = true,
                    httpOnly,
                    sameSite = @"Lax",
                }));
            }
            catch (Exception)
            {
                // Seen when the cookies are read again. Nothing of it is logged, as it could hold their values.
                return Task.CompletedTask;
            }
        }

        private void clearCookies()
        {
            if (controller == null || sessionRequest.Origin == null)
                return;

            var manager = controller.CoreWebView2.CookieManager;
            manager.DeleteCookies(WebsiteSessionRequest.SESSION_COOKIE, sessionRequest.Origin.AbsoluteUri);
            manager.DeleteCookies(WebsiteSessionRequest.CSRF_COOKIE, sessionRequest.Origin.AbsoluteUri);
        }

        // The values of the session's cookies, null for those missing.
        private void readCookies(Action<string?, string?> read)
        {
            Task<List<CoreWebView2Cookie>> request;

            try
            {
                request = controller!.CoreWebView2.CookieManager.GetCookiesAsync(sessionRequest.Origin!.AbsoluteUri);
            }
            catch (Exception)
            {
                read(null, null);
                return;
            }

            request.ContinueWith(t => onWindowThread(() =>
            {
                string? session = null, csrf = null;

                try
                {
                    session = value(WebsiteSessionRequest.SESSION_COOKIE);
                    csrf = value(WebsiteSessionRequest.CSRF_COOKIE);
                }
                catch (Exception)
                {
                }

                read(session, csrf);

                string? value(string name) => t.GetResultSafely().FirstOrDefault(c => c.Name == name)?.Value;
            }));
        }

        // A whole new page.
        private void load(string url)
        {
            awaitContent(document: true);
            controller!.CoreWebView2.Navigate(url);
        }

        // Runs in the page: once `arrived` (the page asked for is in place) and drawn, says so with the number of the page.
        // Frames only come while the view is visible, which is waited for. The website fades from a page to the next: that's skipped, as it starts from the page before.
        private const string tell_when_drawn = @"async (page, arrived) => {
            const frame = () => new Promise(done => { requestAnimationFrame(done); setTimeout(done, 100); });
            const start = performance.now();
            while (!arrived() && performance.now() - start < 5000) await frame();
            while (document.visibilityState !== 'visible') await new Promise(done => document.addEventListener('visibilitychange', done, { once: true }));
            for (let i = 0; i < 5; i++) {
                await frame();
                for (const animation of document.getAnimations())
                    if (animation.effect?.pseudoElement?.startsWith('::view-transition')) animation.finish();
            }
            window.chrome.webview.postMessage('scosu-drawn:' + page);
        }";

        // The website puts its pages in #app, once its scripts have run.
        private const string document_arrived = @"() => document.getElementById('app')?.childElementCount !== 0";

        private void awaitContent(bool document)
        {
            int page = ++awaitedPage;
            awaitingContent = true;
            awaitingDocument = document;
            applyBounds();

            host.InputThread.Scheduler.AddDelayed(() =>
            {
                if (!disposed && page == awaitedPage)
                    contentShown();
            }, longest_wait);
        }

        private void contentShown()
        {
            if (!awaitingContent)
                return;

            awaitingContent = false;
            applyBounds();
            LoadingChanged?.Invoke(false);
        }

        // Off to the left of the window while the page asked for isn't drawn.
        private void applyBounds()
        {
            if (controller != null)
                controller.Bounds = awaitingContent ? bounds with { X = -bounds.Width - 100 } : bounds;
        }

        private void applyVisibility()
        {
            // Without its windows (not found), the cutouts can't be made: the view steps aside while there are any.
            if (controller != null)
                controller.IsVisible = visible && (cutouts.Count == 0 || viewWindows.Length > 0);
        }

        public void SetCutouts(IReadOnlyList<RectangleI> value) => onWindowThread(() =>
        {
            cutouts = value;

            if (controller == null)
                return;

            applyCutouts();
            applyVisibility();
        });

        private void applyCutouts()
        {
            foreach (IntPtr window in viewWindows)
            {
                if (cutouts.Count == 0)
                {
                    SetWindowRgn(window, IntPtr.Zero, true);
                    continue;
                }

                // In the window's coordinates, which start at the view's corner.
                IntPtr region = CreateRectRgn(0, 0, bounds.Width, bounds.Height);

                foreach (var cutout in cutouts)
                {
                    IntPtr hole = CreateRectRgn(cutout.X - bounds.X, cutout.Y - bounds.Y, cutout.Right - bounds.X, cutout.Bottom - bounds.Y);
                    CombineRgn(region, region, hole, rgn_diff);
                    DeleteObject(hole);
                }

                // The window owns the region from there.
                if (SetWindowRgn(window, region, true) == 0)
                    DeleteObject(region);
            }
        }

        private void findViewWindows()
        {
            IntPtr parent = windowHandle();

            if (parent == IntPtr.Zero)
                return;

            viewWindows = childWindows(parent).Where(w => !windowsBefore.Contains(w)).ToArray();

            if (viewWindows.Length == 0)
                Logger.Log(@"In-game browser: its window wasn't found, it steps aside for tooltips");
        }

        private static IEnumerable<IntPtr> childWindows(IntPtr parent)
        {
            for (IntPtr child = GetWindow(parent, gw_child); child != IntPtr.Zero; child = GetWindow(child, gw_hwndnext))
                yield return child;
        }

        public void SetBounds(RectangleI rect) => onWindowThread(() =>
        {
            bounds = new System.Drawing.Rectangle(rect.X, rect.Y, rect.Width, rect.Height);

            if (controller == null)
                return;

            applyBounds();

            // The cutouts are relative to the view's corner.
            if (cutouts.Count > 0)
                applyCutouts();
        });

        public void SetVisible(bool value) => onWindowThread(() =>
        {
            visible = value;

            if (controller == null)
                return;

            applyVisibility();

            // Give the keyboard back to the game.
            if (!value && windowHandle() is IntPtr hwnd && hwnd != IntPtr.Zero)
                SetFocus(hwnd);
        });

        public void SetScale(float value) => onWindowThread(() =>
        {
            scale = value;
            applyZoom();
        });

        // Pages are shown two zoom steps below the game's scale (100% → 90% → 80%): the website is made for a browser, its text is bigger than the game's.
        private const double page_zoom = 0.8;

        // The page's zoom on top of Windows' display scaling, which the view applies itself.
        private void applyZoom()
        {
            if (controller != null)
                controller.ZoomFactor = Math.Clamp(scale * page_zoom / controller.RasterizationScale, 0.25, 4);
        }

        public void SetLanguage(string culture) => onWindowThread(() =>
        {
            if (culture == language)
                return;

            language = culture;

            if (controller == null)
                return;

            applyUserAgent();

            // The site picks its language when it loads.
            if (!string.IsNullOrEmpty(controller.CoreWebView2.Source) && controller.CoreWebView2.Source != @"about:blank")
                controller.CoreWebView2.Reload();
        });

        // The website knows it's in the game (it leaves its navigation bar out) and in which language (see scosu-web's utils/inGame.ts).
        private void applyUserAgent()
        {
            var settings = controller!.CoreWebView2.Settings;
            defaultUserAgent ??= settings.UserAgent;
            settings.UserAgent = $@"{defaultUserAgent} scosu-lazer/1 scosu-lang/{language}";
        }

        public void GoBack() => onWindowThread(() =>
        {
            if (controller?.CoreWebView2.CanGoBack == true)
                controller.CoreWebView2.GoBack();
        });

        public void GoForward() => onWindowThread(() =>
        {
            if (controller?.CoreWebView2.CanGoForward == true)
                controller.CoreWebView2.GoForward();
        });

        public void Reload() => onWindowThread(() =>
        {
            if (currentPage() is string page)
                session.Open(page, forceReload: true);
        });

        private void onWindowThread(Action action) => host.InputThread.Scheduler.Add(() =>
        {
            if (disposed || failed)
                return;

            try
            {
                action();
            }
            catch (Exception e)
            {
                fail(e);
            }
        });

        private void ensureCreated()
        {
            if (creating || controller != null)
                return;

            IntPtr hwnd = windowHandle();

            if (hwnd == IntPtr.Zero)
            {
                fail(new InvalidOperationException(@"The game's window handle isn't known."));
                return;
            }

            creating = true;
            windowsBefore = childWindows(hwnd).ToHashSet();

            // Nothing it needs takes time: no SmartScreen check of each page (only two sites are allowed), no background networking of its own.
            var options = new CoreWebView2EnvironmentOptions
            {
                AdditionalBrowserArguments = @"--disable-features=msSmartScreenProtection,BackForwardCache --disable-background-networking",
                Language = language,
            };

            CoreWebView2Environment.CreateAsync(null, userDataFolder, options).ContinueWith(environment => onWindowThread(() =>
            {
                if (environment.Exception != null)
                {
                    fail(environment.Exception);
                    return;
                }

                environment.GetResultSafely().CreateCoreWebView2ControllerAsync(hwnd).ContinueWith(created => onWindowThread(() =>
                {
                    creating = false;

                    if (created.Exception != null)
                    {
                        fail(created.Exception);
                        return;
                    }

                    setUp(created.GetResultSafely());
                }));
            }));
        }

        private void setUp(CoreWebView2Controller c)
        {
            controller = c;
            controller.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 24, 22, 30);
            applyBounds();
            findViewWindows();
            applyCutouts();
            applyZoom();
            controller.RasterizationScaleChanged += (_, _) => applyZoom();

            var web = controller.CoreWebView2;
            web.Settings.AreDevToolsEnabled = false;
            web.Settings.IsStatusBarEnabled = false;
            web.Settings.IsZoomControlEnabled = true;
            applyUserAgent();

            web.DocumentTitleChanged += (_, _) => TitleChanged?.Invoke(web.DocumentTitle);
            web.SourceChanged += (_, _) => UrlChanged?.Invoke(web.Source);
            web.WebMessageReceived += (_, e) =>
            {
                if (e.WebMessageAsJson == $@"""scosu-drawn:{awaitedPage}""")
                    contentShown();
            };

            ulong navigation = 0;

            web.DOMContentLoaded += (_, e) =>
            {
                if (awaitingContent && awaitingDocument && e.NavigationId == navigation)
                    web.ExecuteScriptAsync($@"void ({tell_when_drawn})({awaitedPage}, {document_arrived})");
            };
            web.NavigationCompleted += (_, e) =>
            {
                // One that another replaced, like the website's home when a page is opened before it loaded.
                if (e.NavigationId != navigation)
                    return;

                if (!awaitingContent)
                    LoadingChanged?.Invoke(false);
                else if (!e.IsSuccess)
                    contentShown();
            };

            // This server's website and osu.ppy.sh only; osu:// links and beatmap downloads are handed back to the game.
            web.NavigationStarting += (_, e) =>
            {
                if (isOsuLink(e.Uri))
                {
                    Logger.Log($@"In-game browser: osu link {e.Uri}");
                    e.Cancel = true;
                    contentShown();
                    OsuLinkRequested?.Invoke(e.Uri);
                    return;
                }

                if (tryParseBeatmapDownload(e.Uri, out int setId))
                {
                    Logger.Log($@"In-game browser: beatmap download {setId} ({e.Uri})");
                    e.Cancel = true;
                    contentShown();
                    BeatmapDownloadRequested?.Invoke(setId);
                    return;
                }

                if (isAllowed(e.Uri))
                {
                    navigation = e.NavigationId;
                    LoadingChanged?.Invoke(true);
                    return;
                }

                Logger.Log($@"In-game browser: refused {e.Uri}");
                e.Cancel = true;
                contentShown();
            };

            web.DownloadStarting += (_, e) =>
            {
                if (tryParseBeatmapDownload(e.DownloadOperation.Uri, out int setId))
                {
                    Logger.Log($@"In-game browser: intercepted download {setId} ({e.DownloadOperation.Uri})");
                    e.Cancel = true;
                    e.Handled = true;
                    BeatmapDownloadRequested?.Invoke(setId);
                }
            };

            web.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;

                if (isOsuLink(e.Uri))
                {
                    Logger.Log($@"In-game browser: osu link (new window) {e.Uri}");
                    OsuLinkRequested?.Invoke(e.Uri);
                }
                else if (tryParseBeatmapDownload(e.Uri, out int setId))
                {
                    Logger.Log($@"In-game browser: beatmap download (new window) {setId} ({e.Uri})");
                    BeatmapDownloadRequested?.Invoke(setId);
                }
                else if (isAllowed(e.Uri))
                {
                    load(e.Uri);
                }
            };

            controller.AcceleratorKeyPressed += (_, e) =>
            {
                const uint escape = 0x1B;

                if (e.VirtualKey == escape && e.KeyEventKind == CoreWebView2KeyEventKind.KeyDown)
                {
                    e.Handled = true;
                    CloseRequested?.Invoke();
                }
            };

            if (pendingUrl != null)
                session.Open(pendingUrl);
        }

        private static bool isOsuLink(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && string.Equals(uri.Scheme, @"osu", StringComparison.OrdinalIgnoreCase);

        // Matches /api/v2/beatmapsets/{id}/download or /beatmapsets/{id}/download on this website or osu.ppy.sh,
        // as well as direct mirror links (e.g. osu.direct/api/d/{id}).
        private bool tryParseBeatmapDownload(string url, out int setId)
        {
            setId = 0;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return false;

            if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                return false;

            string[] parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

            if (isWebsiteHost(uri.Host) || uri.Host == osu_host)
            {
                if (parts.Length == 5
                    && parts[0] == @"api" && parts[1] == @"v2" && parts[2] == @"beatmapsets" && parts[4] == @"download"
                    && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out setId) && setId > 0)
                    return true;

                if (parts.Length == 3
                    && parts[0] == @"beatmapsets" && parts[2] == @"download"
                    && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out setId) && setId > 0)
                    return true;
            }

            if (uri.Host.EndsWith(@"osu.direct", StringComparison.OrdinalIgnoreCase)
                && parts.Length == 3 && parts[0] == @"api" && parts[1] == @"d"
                && int.TryParse(parts[2].TrimEnd('n'), NumberStyles.Integer, CultureInfo.InvariantCulture, out setId) && setId > 0)
                return true;

            return false;
        }

        private bool isAllowed(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && (isWebsiteHost(uri.Host) || uri.Host == osu_host);

        private bool isWebsiteHost(string host) => host == websiteHost || host.EndsWith($@".{websiteHost}", StringComparison.Ordinal);

        // Both pages are the website's (the same host): the path (and query, and fragment) of the one to open.
        private bool sameWebsitePage(string current, string next, out string path)
        {
            path = string.Empty;

            if (!Uri.TryCreate(current, UriKind.Absolute, out var from) || !Uri.TryCreate(next, UriKind.Absolute, out var to))
                return false;

            if (!WebsiteSessionRequest.SameOrigin(from, to) || !isWebsiteHost(to.Host))
                return false;

            path = to.PathAndQuery + to.Fragment;
            return true;
        }

        // The SDL window's handle (HWND); the framework has it on a type of its own.
        private IntPtr windowHandle()
        {
            object? window = host.Window;
            return window?.GetType().GetProperty(@"WindowHandle")?.GetValue(window) is IntPtr handle ? handle : IntPtr.Zero;
        }

        private void fail(Exception e)
        {
            if (failed)
                return;

            failed = true;
            creating = false;
            Logger.Error(e, @"The in-game browser failed");
            Failed?.Invoke(e.Message);
        }

        public void Dispose()
        {
            host.InputThread.Scheduler.Add(() =>
            {
                disposed = true;
                controller?.Close();
                controller = null;
            });
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetFocus(IntPtr hWnd);

        private const uint gw_hwndnext = 2;
        private const uint gw_child = 5;
        private const int rgn_diff = 4;

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

        [DllImport("gdi32.dll")]
        private static extern int CombineRgn(IntPtr dest, IntPtr src1, IntPtr src2, int mode);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);
    }
}
