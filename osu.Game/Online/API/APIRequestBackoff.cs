// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;

namespace osu.Game.Online.API
{
    /// <summary>
    /// Helpers for classifying transient rate-limit / upstream failures and computing bounded backoff delays.
    /// </summary>
    public static class APIRequestBackoff
    {
        public static readonly TimeSpan DefaultBaseDelay = TimeSpan.FromSeconds(5);
        public static readonly TimeSpan DefaultMaxDelay = TimeSpan.FromSeconds(60);
        public static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(120);

        private const int cloudflare_origin_error = 530;

        /// <summary>
        /// Returns whether the given HTTP status code or exception represents a rate-limit (429)
        /// or transient upstream / gateway failure (502, 503, 504, 530) that should trigger backoff.
        /// </summary>
        public static bool IsRateLimitOrUpstreamFailure(HttpStatusCode? statusCode, Exception? exception = null)
        {
            if (statusCode != null && isBackoffStatusCode(statusCode.Value))
                return true;

            return exception != null && isBackoffException(exception);
        }

        /// <summary>
        /// Extracts an HTTP status code from a response or exception when available.
        /// </summary>
        public static HttpStatusCode? ExtractStatusCode(HttpStatusCode? statusCode, Exception? exception = null)
        {
            if (statusCode != null)
                return statusCode;

            if (exception == null)
                return null;

            switch (exception)
            {
                case OperationCanceledException:
                    return null;

                case APIException apiException when apiException.StatusCode != null:
                    return apiException.StatusCode;

                case HttpRequestException httpException when httpException.StatusCode != null:
                    return httpException.StatusCode;

                case WebException webException:
                    if (webException.Response is HttpWebResponse response)
                        return response.StatusCode;

                    return parseStatusCodeFromMessage(webException.Message);

                case AggregateException aggregate:
                    foreach (var inner in aggregate.InnerExceptions)
                    {
                        var found = ExtractStatusCode(null, inner);
                        if (found != null)
                            return found;
                    }

                    return null;

                default:
                    return exception.InnerException != null ? ExtractStatusCode(null, exception.InnerException) : null;
            }
        }

        /// <summary>
        /// Parses an HTTP Retry-After header value (either delta-seconds or HTTP-date),
        /// clamped to [0, <paramref name="maxDelay"/>].
        /// </summary>
        public static TimeSpan? TryParseRetryAfter(string? headerValue, DateTimeOffset now, TimeSpan? maxDelay = null)
        {
            if (string.IsNullOrWhiteSpace(headerValue))
                return null;

            string trimmed = headerValue.Trim();
            var cap = maxDelay ?? MaxRetryAfter;

            if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds))
            {
                if (double.IsNaN(seconds) || double.IsInfinity(seconds))
                    return null;

                if (seconds <= 0)
                    return TimeSpan.Zero;

                return seconds >= cap.TotalSeconds ? cap : TimeSpan.FromSeconds(seconds);
            }

            if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out var retryDate))
            {
                var delta = retryDate - now;

                if (delta <= TimeSpan.Zero)
                    return TimeSpan.Zero;

                return delta > cap ? cap : delta;
            }

            return null;
        }

        /// <summary>
        /// Extracts and parses a Retry-After header from <see cref="HttpResponseHeaders"/>.
        /// </summary>
        public static TimeSpan? TryParseRetryAfter(HttpResponseHeaders? responseHeaders, DateTimeOffset now, TimeSpan? maxDelay = null)
        {
            if (responseHeaders == null)
                return null;

            var cap = maxDelay ?? MaxRetryAfter;

            if (responseHeaders.RetryAfter != null)
            {
                if (responseHeaders.RetryAfter.Delta is TimeSpan delta)
                {
                    if (delta <= TimeSpan.Zero)
                        return TimeSpan.Zero;

                    return delta > cap ? cap : delta;
                }

                if (responseHeaders.RetryAfter.Date is DateTimeOffset date)
                {
                    var fromDate = date - now;
                    if (fromDate <= TimeSpan.Zero)
                        return TimeSpan.Zero;

                    return fromDate > cap ? cap : fromDate;
                }
            }

            if (responseHeaders.TryGetValues(@"Retry-After", out var values))
            {
                foreach (string value in values)
                {
                    var parsed = TryParseRetryAfter(value, now, maxDelay);
                    if (parsed != null)
                        return parsed;
                }
            }

            return null;
        }

        /// <summary>
        /// Computes a bounded exponential backoff delay, honoring a server-supplied Retry-After when larger.
        /// </summary>
        public static TimeSpan ComputeDelay(int consecutiveFailures, TimeSpan? retryAfter = null, TimeSpan? baseDelay = null, TimeSpan? maxDelay = null)
        {
            var effectiveBase = baseDelay ?? DefaultBaseDelay;
            var effectiveMax = maxDelay ?? DefaultMaxDelay;

            int exponent = Math.Clamp(consecutiveFailures - 1, 0, 6);
            double backoffSeconds = effectiveBase.TotalSeconds * (1 << exponent);
            var delay = TimeSpan.FromSeconds(Math.Min(backoffSeconds, effectiveMax.TotalSeconds));

            if (retryAfter != null)
            {
                var clampedRetryAfter = retryAfter.Value < TimeSpan.Zero
                    ? TimeSpan.Zero
                    : (retryAfter.Value > MaxRetryAfter ? MaxRetryAfter : retryAfter.Value);

                if (clampedRetryAfter > delay)
                    delay = clampedRetryAfter;
            }

            return delay;
        }

        private static bool isBackoffStatusCode(HttpStatusCode statusCode)
        {
            int code = (int)statusCode;
            return statusCode is HttpStatusCode.TooManyRequests
                   or HttpStatusCode.BadGateway
                   or HttpStatusCode.ServiceUnavailable
                   or HttpStatusCode.GatewayTimeout
                   || code == cloudflare_origin_error;
        }

        private static bool isBackoffException(Exception exception)
        {
            if (exception is OperationCanceledException)
                return false;

            var code = ExtractStatusCode(null, exception);
            return code != null && isBackoffStatusCode(code.Value);
        }

        private static HttpStatusCode? parseStatusCodeFromMessage(string? message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return null;

            string trimmed = message.Trim().TrimEnd('.');

            if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numericCode) && numericCode >= 100 && numericCode <= 599)
                return (HttpStatusCode)numericCode;

            if (Enum.TryParse<HttpStatusCode>(trimmed, ignoreCase: true, out var parsed))
                return parsed;

            if (trimmed.Contains(@"TooManyRequests", StringComparison.OrdinalIgnoreCase))
                return HttpStatusCode.TooManyRequests;

            if (trimmed.Contains(@"BadGateway", StringComparison.OrdinalIgnoreCase))
                return HttpStatusCode.BadGateway;

            if (trimmed.Contains(@"ServiceUnavailable", StringComparison.OrdinalIgnoreCase))
                return HttpStatusCode.ServiceUnavailable;

            if (trimmed.Contains(@"GatewayTimeout", StringComparison.OrdinalIgnoreCase))
                return HttpStatusCode.GatewayTimeout;

            var match = standaloneBackoffCode.Match(trimmed);
            return match.Success ? (HttpStatusCode)int.Parse(match.Value, CultureInfo.InvariantCulture) : null;
        }

        // A status code standing by itself, not part of an address, port or other number such as "10.0.0.1:50429".
        private static readonly Regex standaloneBackoffCode = new Regex(@"(?<![\d.:])(429|502|503|504|530)(?!\d|[.:]\d)", RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Bounded, thread-safe, scoped cooldown tracker for repeat upstream/rate-limit failures.
    /// </summary>
    public sealed class ScopedCooldownTracker<TKey> where TKey : notnull
    {
        private readonly Lock syncLock = new Lock();
        private readonly Dictionary<TKey, CooldownEntry> entries = new Dictionary<TKey, CooldownEntry>();
        private readonly Func<DateTimeOffset> clock;
        private readonly int maxEntries;
        private readonly TimeSpan baseDelay;
        private readonly TimeSpan maxDelay;

        private DateTimeOffset? globalRetryAt;

        // The key whose rate limit set globalRetryAt.
        private TKey? globalKey;

        public ScopedCooldownTracker(
            Func<DateTimeOffset>? clock = null,
            int maxEntries = 256,
            TimeSpan? baseDelay = null,
            TimeSpan? maxDelay = null)
        {
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);
            this.maxEntries = Math.Max(1, maxEntries);
            this.baseDelay = baseDelay ?? APIRequestBackoff.DefaultBaseDelay;
            this.maxDelay = maxDelay ?? APIRequestBackoff.DefaultMaxDelay;
        }

        /// <summary>
        /// Whether a request for <paramref name="key"/> should be held back, and for how much longer.
        /// </summary>
        public bool IsInCooldown(TKey key, out TimeSpan remaining)
        {
            var now = clock();

            lock (syncLock)
            {
                DateTimeOffset? retryAt = null;

                if (globalRetryAt != null)
                {
                    if (globalRetryAt.Value > now)
                        retryAt = globalRetryAt.Value;
                    else
                        globalRetryAt = null;
                }

                if (entries.TryGetValue(key, out var entry) && entry.RetryAt > now)
                {
                    if (retryAt == null || entry.RetryAt > retryAt.Value)
                        retryAt = entry.RetryAt;
                }

                if (retryAt != null)
                {
                    remaining = retryAt.Value - now;
                    return true;
                }

                remaining = TimeSpan.Zero;
                return false;
            }
        }

        /// <summary>
        /// Starts or extends the cooldown of <paramref name="key"/>; a rate limit (429) holds back every key too.
        /// </summary>
        /// <returns>How long this failure is waited out.</returns>
        public TimeSpan RecordFailure(TKey key, HttpStatusCode? statusCode, TimeSpan? retryAfter = null, bool applyGlobalOnRateLimit = true)
        {
            var now = clock();

            lock (syncLock)
            {
                int consecutiveFailures = entries.TryGetValue(key, out var existing)
                    ? existing.ConsecutiveFailures + 1
                    : 1;

                var delay = APIRequestBackoff.ComputeDelay(consecutiveFailures, retryAfter, baseDelay, maxDelay);
                var retryAt = now + delay;

                entries[key] = new CooldownEntry(consecutiveFailures, retryAt, now);

                if (applyGlobalOnRateLimit && statusCode == HttpStatusCode.TooManyRequests)
                {
                    if (globalRetryAt == null || retryAt > globalRetryAt.Value)
                    {
                        globalRetryAt = retryAt;
                        globalKey = key;
                    }
                }

                pruneIfNeeded(now);
                return delay;
            }
        }

        /// <summary>
        /// Forgets the failures of <paramref name="key"/>. A rate limit is lifted early only by the key which hit it:
        /// another request succeeding (often one sent before the limit) doesn't overrule the server's Retry-After.
        /// </summary>
        public void RecordSuccess(TKey key)
        {
            lock (syncLock)
            {
                entries.Remove(key);

                if (globalRetryAt != null && EqualityComparer<TKey>.Default.Equals(globalKey, key))
                    globalRetryAt = null;
            }
        }

        /// <summary>Forgets every cooldown.</summary>
        public void Clear()
        {
            lock (syncLock)
            {
                entries.Clear();
                globalRetryAt = null;
            }
        }

        private void pruneIfNeeded(DateTimeOffset now)
        {
            if (entries.Count <= maxEntries)
                return;

            List<TKey>? expired = null;

            foreach (var kvp in entries)
            {
                if (kvp.Value.RetryAt <= now)
                {
                    expired ??= new List<TKey>();
                    expired.Add(kvp.Key);
                }
            }

            if (expired != null)
            {
                foreach (var k in expired)
                    entries.Remove(k);
            }

            while (entries.Count > maxEntries)
            {
                bool foundOldest = false;
                TKey oldestKey = default!;
                DateTimeOffset oldestTime = DateTimeOffset.MaxValue;

                foreach (var kvp in entries)
                {
                    if (!foundOldest || kvp.Value.LastUpdated < oldestTime)
                    {
                        foundOldest = true;
                        oldestKey = kvp.Key;
                        oldestTime = kvp.Value.LastUpdated;
                    }
                }

                if (!foundOldest)
                    break;

                entries.Remove(oldestKey);
            }
        }

        private readonly record struct CooldownEntry(int ConsecutiveFailures, DateTimeOffset RetryAt, DateTimeOffset LastUpdated);
    }
}
