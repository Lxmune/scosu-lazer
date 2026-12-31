// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;

namespace osu.Game.Online
{
    /// <summary>
    /// Coordinates game login and top-level website navigation on the browser's thread.
    /// </summary>
    public sealed class WebsiteBrowserSession
    {
        public const double LOGIN_WAIT = 1200;

        private readonly Uri? origin;
        private readonly Func<string?> currentPage;
        private readonly Action<string, bool> navigate;
        private readonly Action holdPage;
        private readonly Action<WebsiteSessionCookies, Action<bool>> installCookies;
        private readonly Action clearCookies;
        private readonly Action<Action<WebsiteSessionResult>> exchange;
        private readonly Action<WebsiteSessionCookies> revoke;
        private readonly Action<Action, double> delay;

        private string? pendingPage;
        private WebsiteSessionCookies? managedCookies;
        private int? userId;
        private bool waiting = true;
        private bool exchanging;
        private bool unsupported;
        private bool reload;
        private int loginGeneration;
        private int navigationGeneration;

        public WebsiteBrowserSession(
            Uri? origin, Func<string?> currentPage, Action<string, bool> navigate, Action holdPage,
            Action<WebsiteSessionCookies, Action<bool>> installCookies, Action clearCookies, Action<Action<WebsiteSessionResult>> exchange,
            Action<WebsiteSessionCookies> revoke, Action<Action, double> delay)
        {
            this.origin = origin;
            this.currentPage = currentPage;
            this.navigate = navigate;
            this.holdPage = holdPage;
            this.installCookies = installCookies;
            this.clearCookies = clearCookies;
            this.exchange = exchange;
            this.revoke = revoke;
            this.delay = delay;
        }

        public void SetLogin(int? player, bool connecting)
        {
            if (userId == player && waiting == connecting)
                return;

            bool switched = userId.HasValue && userId != player;
            if (userId != player)
                loginGeneration++;

            userId = player;
            waiting = connecting;

            if (switched)
            {
                if (managedCookies != null)
                    revoke(managedCookies);

                managedCookies = null;

                clearCookies();
                if (pendingPage == null && isWebsite(currentPage()))
                    pendingPage = currentPage();

                reload = pendingPage != null;
            }

            if (pendingPage == null && player.HasValue && !waiting && isWebsite(currentPage()))
                pendingPage = currentPage();

            if (pendingPage != null)
                advance();
        }

        public void Open(string url, bool forceReload = false)
        {
            navigationGeneration++;
            pendingPage = null;

            if (!isWebsite(url) || unsupported)
            {
                reload = false;
                navigate(url, forceReload);
                return;
            }

            pendingPage = url;
            reload |= forceReload;
            advance();
        }

        private bool isWebsite(string? url) => origin != null && Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && WebsiteSessionRequest.SameOrigin(origin, uri);

        private void advance()
        {
            if (unsupported)
            {
                showPage();
                return;
            }

            if (waiting)
            {
                holdPage();
                int generation = navigationGeneration;
                delay(() =>
                {
                    if (generation != navigationGeneration || !waiting || pendingPage == null)
                        return;

                    showWithoutLogin();
                }, LOGIN_WAIT);
                return;
            }

            if (!userId.HasValue)
            {
                showPage();
                return;
            }

            holdPage();

            if (exchanging)
                return;

            exchanging = true;
            int player = userId.Value;
            int generationAtStart = loginGeneration;
            exchange(result =>
            {
                if (result.Cookies == null || result.AlreadyInBrowser || loginGeneration != generationAtStart || result.UserId != player)
                {
                    finish(result, true);
                    return;
                }

                // The page only loads once the browser has the cookies.
                installCookies(result.Cookies, installed =>
                {
                    // The player changed in the meantime: these are not theirs.
                    if (loginGeneration != generationAtStart)
                        clearCookies();

                    finish(result, installed);
                });
            });

            void finish(WebsiteSessionResult result, bool installed)
            {
                exchanging = false;

                if (loginGeneration != generationAtStart || (result.Cookies != null && (result.UserId != player || !installed)))
                {
                    if (result.Cookies != null)
                        revoke(result.Cookies);

                    if (pendingPage == null)
                        return;

                    if (loginGeneration != generationAtStart)
                        advance();
                    else
                    {
                        managedCookies = null;
                        showWithoutLogin();
                    }

                    return;
                }

                if (result.Unsupported)
                    unsupported = true;
                else if (result.Cookies != null)
                {
                    reload |= !result.AlreadyInBrowser || managedCookies?.Session != result.Cookies.Session;
                    managedCookies = result.Cookies;
                }
                else
                {
                    showWithoutLogin();
                    return;
                }

                showPage();
            }
        }

        /// <summary>
        /// Shows the page when the login couldn't be checked. Cookies which this player got from the server earlier are kept: a request
        /// failing once doesn't sign them out. Others can be from another account.
        /// </summary>
        private void showWithoutLogin()
        {
            if (managedCookies == null)
            {
                clearCookies();
                reload = true;
            }

            showPage();
        }

        private void showPage()
        {
            if (pendingPage == null)
                return;

            string url = pendingPage;
            pendingPage = null;
            bool forceReload = reload;
            reload = false;
            navigate(url, forceReload);
        }
    }
}
