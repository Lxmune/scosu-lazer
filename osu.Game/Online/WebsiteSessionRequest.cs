// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace osu.Game.Online
{
    public sealed class WebsiteSessionCookies
    {
        public string Session { get; }
        public string Csrf { get; }

        public WebsiteSessionCookies(string session, string csrf)
        {
            Session = session;
            Csrf = csrf;
        }
    }

    public readonly record struct WebsiteSessionResult(int UserId, WebsiteSessionCookies? Cookies, bool AlreadyInBrowser = false, bool Unsupported = false);

    /// <summary>
    /// Makes the exchange outside the browser, with redirects and automatic cookies disabled.
    /// </summary>
    public sealed class WebsiteSessionRequest
    {
        public const string SESSION_COOKIE = "__Host-scosu_session";
        public const string CSRF_COOKIE = "__Host-scosu_csrf";

        private static readonly HttpClient client = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
        })
        {
            Timeout = TimeSpan.FromSeconds(3),
        };

        private readonly Func<string?> accessToken;
        public Uri? Origin { get; }

        public WebsiteSessionRequest(string websiteUrl, string apiUrl, Func<string?> accessToken)
        {
            this.accessToken = accessToken;

            if (Uri.TryCreate(websiteUrl, UriKind.Absolute, out var website)
                && Uri.TryCreate(apiUrl, UriKind.Absolute, out var api)
                && website.Scheme == Uri.UriSchemeHttps && website.Host != "osu.ppy.sh"
                && SameOrigin(website, api))
                Origin = new Uri(website.GetLeftPart(UriPartial.Authority));
        }

        public static bool SameOrigin(Uri a, Uri b) => a.Scheme == b.Scheme && a.IdnHost == b.IdnHost && a.Port == b.Port
                                                        && a.UserInfo.Length == 0 && b.UserInfo.Length == 0;

        public static bool IsCookieValue(string? value) => value?.Length == 64 && value.All(Uri.IsHexDigit);

        public async Task<WebsiteSessionResult> ExchangeAsync(string? currentSession, string? currentCsrf)
        {
            if (Origin == null)
                return default;

            try
            {
                // Acquiring the token can synchronously refresh it.
                string? bearer = await Task.Run(accessToken).WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
                if (string.IsNullOrEmpty(bearer))
                    return default;

                using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Origin, "/api/web/session/game"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
                if (IsCookieValue(currentSession))
                    request.Headers.Add("Cookie", $"{SESSION_COOKIE}={currentSession}");

                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
                // An older server: its website answers any address it doesn't know, for GET only.
                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed)
                    return new WebsiteSessionResult(0, null, Unsupported: true);

                if (response.StatusCode != HttpStatusCode.NoContent
                    || !response.Headers.TryGetValues("X-Scosu-User-Id", out var users)
                    || !int.TryParse(users.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out int user)
                    || !response.Headers.TryGetValues("Set-Cookie", out var headers))
                    return default;

                string? session = readCookie(headers, SESSION_COOKIE, true);
                string? csrf = readCookie(headers, CSRF_COOKIE, false);
                if (session == null || csrf == null)
                    return default;

                return new WebsiteSessionResult(user, new WebsiteSessionCookies(session, csrf), session == currentSession && csrf == currentCsrf);
            }
            catch (Exception)
            {
                return default;
            }
        }

        public async Task RevokeAsync(WebsiteSessionCookies cookies)
        {
            if (Origin == null)
                return;

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Delete, new Uri(Origin, "/api/web/session"));
                request.Headers.Add("Cookie", $"{SESSION_COOKIE}={cookies.Session}; {CSRF_COOKIE}={cookies.Csrf}");
                request.Headers.Add("X-CSRF-Token", cookies.Csrf);
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The local cookies are removed even if the server is unreachable.
            }
        }

        private static string? readCookie(IEnumerable<string> headers, string name, bool httpOnly)
        {
            string prefix = name + "=";
            string suffix = (httpOnly ? "; HttpOnly" : string.Empty) + "; Path=/; Secure; SameSite=Lax";
            string? header = headers.FirstOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
            if (header?.EndsWith(suffix, StringComparison.Ordinal) != true)
                return null;

            string value = header[prefix.Length..^suffix.Length];
            return IsCookieValue(value) ? value : null;
        }
    }
}
