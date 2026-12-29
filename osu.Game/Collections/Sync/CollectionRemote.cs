// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Localisation;
using osu.Game.Localisation;
using osu.Game.Online.API;

namespace osu.Game.Collections.Sync
{
    /// <summary>
    /// The server as collection sync sees it: who is signed in, and a way to send one request.
    /// </summary>
    public interface ICollectionRemote
    {
        /// <summary>
        /// The signed-in player, or null when signed out.
        /// </summary>
        CollectionAccount? Account { get; }

        /// <summary>
        /// Sends <paramref name="request"/> once; nothing is retried.
        /// </summary>
        /// <exception cref="CollectionRemoteException">It failed. The message can be shown to the player.</exception>
        /// <exception cref="OperationCanceledException">It was cancelled; the server may still have received it.</exception>
        Task<T> RequestAsync<T>(APIRequest<T> request, CancellationToken cancellationToken = default) where T : class;
    }

    /// <summary>
    /// A request the server refused, or which never reached it.
    /// </summary>
    public class CollectionRemoteException : Exception, IHasLocalisableMessage
    {
        public LocalisableString LocalisableMessage { get; }

        /// <summary>The server's answer; null if there was none.</summary>
        public readonly HttpStatusCode? StatusCode;

        public CollectionRemoteException(LocalisableString message, HttpStatusCode? statusCode = null, Exception? inner = null)
            : base(message.ToEnglish(), inner)
        {
            LocalisableMessage = message;
            StatusCode = statusCode;
        }
    }

    /// <summary>
    /// <see cref="ICollectionRemote"/> over the game's API, backing off after rate limits and outages.
    /// </summary>
    public class APICollectionRemote : ICollectionRemote
    {
        private const string cooldown_key = @"collection-library";

        private readonly IAPIProvider api;
        private readonly ScopedCooldownTracker<string> cooldown = new ScopedCooldownTracker<string>();

        public APICollectionRemote(IAPIProvider api)
        {
            this.api = api;
        }

        public CollectionAccount? Account
        {
            get
            {
                var user = api.LocalUser.Value;
                return api.IsLoggedIn && user.Id > 1 ? new CollectionAccount(api.Endpoints.APIUrl, user.Id) : null;
            }
        }

        public Task<T> RequestAsync<T>(APIRequest<T> request, CancellationToken cancellationToken = default) where T : class
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (cooldown.IsInCooldown(cooldown_key, out var remaining))
                return Task.FromException<T>(new CollectionRemoteException(ScosuCollectionErrorStrings.ServerBusyFor(Math.Ceiling(remaining.TotalSeconds)), HttpStatusCode.TooManyRequests));

            // During an outage queued requests wait for as long as it lasts,
            // which would leave the library (and whatever is waiting on it) stuck.
            if (api.State.Value == APIState.Failing)
                return Task.FromException<T>(new CollectionRemoteException(ScosuCollectionErrorStrings.ServerUnreachable));

            // Continuations do database work, which must not run on the thread that completes requests.
            var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            request.Success += result =>
            {
                cooldown.RecordSuccess(cooldown_key);
                completion.TrySetResult(result);
            };

            request.Failure += e =>
            {
                var status = APIRequestBackoff.ExtractStatusCode(request.ResponseStatusCode, e);

                if (APIRequestBackoff.IsRateLimitOrUpstreamFailure(status, e))
                    cooldown.RecordFailure(cooldown_key, status, request.RetryAfter);

                completion.TrySetException(new CollectionRemoteException(describeFailure(e, status), status, e));
            };

            api.Queue(request);

            // Registered once queued: cancelling a request which has no API attached yet is an error.
            var registration = cancellationToken.Register(() =>
            {
                completion.TrySetCanceled(cancellationToken);
                request.Cancel();
            });
            completion.Task.ContinueWith(_ => registration.Dispose(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

            return completion.Task;
        }

        /// <summary>
        /// The server's own explanation when it gave one, otherwise one for the status.
        /// Framework messages such as "InternalServerError" are not shown.
        /// </summary>
        private static LocalisableString describeFailure(Exception e, HttpStatusCode? status)
        {
            if (e is APIException && !string.IsNullOrWhiteSpace(e.Message))
            {
                string message = e.Message.Trim();
                return char.ToUpperInvariant(message[0]) + message[1..] + (message[^1] is '.' or '!' or '?' ? string.Empty : ".");
            }

            return status switch
            {
                null => ScosuCollectionErrorStrings.ConnectionFailed,
                HttpStatusCode.TooManyRequests => ScosuCollectionErrorStrings.ServerBusy,
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => ScosuCollectionErrorStrings.ServerRefused,
                HttpStatusCode.NotFound => ScosuCollectionErrorStrings.ServerNotFound,
                >= HttpStatusCode.InternalServerError => ScosuCollectionErrorStrings.ServerError,
                _ => ScosuCollectionErrorStrings.ServerRejected,
            };
        }
    }
}
