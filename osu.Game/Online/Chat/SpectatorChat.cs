// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Logging;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.Spectator;

namespace osu.Game.Online.Chat
{
    /// <summary>
    /// scosu: keeps the local user in the "#spectator" chat of the player they watch for as long as this is alive.
    /// They share it with that player and their other spectators.
    /// </summary>
    public partial class SpectatorChat : Component
    {
        public const string CHANNEL_NAME = @"#spectator";

        /// <summary>
        /// The chat, once joined. Stays null on servers without it.
        /// </summary>
        public IBindable<Channel?> Channel => channel;

        private readonly Bindable<Channel?> channel = new Bindable<Channel?>();

        private readonly int userId;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private ChannelManager? channelManager { get; set; }

        [Resolved]
        private SpectatorClient spectatorClient { get; set; } = null!;

        private IBindable<bool> connected = null!;

        /// <summary>
        /// Whether the server still has the local user in <see cref="channel"/>.
        /// </summary>
        private IBindable<bool>? joined;

        private int attempts;
        private CancellationTokenSource? retry;
        private volatile bool stopped;

        public SpectatorChat(int userId)
        {
            this.userId = userId;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // Only scosu servers have it.
            if (channelManager == null || !api.Endpoints.RanksByStableScore)
                return;

            // The server closes the chat of players who disconnect.
            // Everything here is scheduled on the API: this doesn't update while they watch a play, on another screen.
            connected = spectatorClient.IsConnected.GetBoundCopy();
            connected.BindValueChanged(c =>
            {
                if (!c.NewValue)
                    return;

                api.Schedule(() =>
                {
                    attempts = 0;
                    join();
                });
            }, true);
        }

        private void join()
        {
            retry?.Cancel();

            // It tries again once connected.
            if (stopped || !connected.Value)
                return;

            var request = new OpenSpectatorChannelRequest(userId);

            request.Success += opened =>
            {
                if (opened.ChannelID is not int id)
                    return;

                var opening = new Channel { Id = id, Name = CHANNEL_NAME, Type = ChannelType.Spectator };

                // Stopped watching in the meantime.
                if (stopped)
                {
                    api.Queue(new LeaveChannelRequest(opening));
                    return;
                }

                retry?.Cancel();
                joined?.UnbindAll();
                channel.Value = channelManager!.JoinChannel(opening);
                joined = channel.Value.Joined.GetBoundCopy();
                joined.BindValueChanged(j =>
                {
                    if (!j.NewValue)
                        closedByServer();
                });
            };

            request.Failure += e =>
            {
                // Blocked, or the player is gone: asking again won't help.
                if (request.ResponseStatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
                    return;

                Logger.Log($"Failed to open the spectator chat ({e.Message})", LoggingTarget.Network);
                joinLater(request.RetryAfter);
            };

            api.Queue(request);
        }

        /// <summary>
        /// The chat no longer works, so don't leave it on screen. As this is still watching, open it again.
        /// </summary>
        private void closedByServer()
        {
            joined?.UnbindAll();
            joined = null;
            channel.Value = null;
            joinLater();
        }

        private void joinLater(TimeSpan? retryAfter = null)
        {
            retry?.Cancel();

            if (stopped)
                return;

            var token = (retry = new CancellationTokenSource()).Token;
            var delay = APIRequestBackoff.ComputeDelay(++attempts, retryAfter, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(30));

            Task.Delay(delay, token).ContinueWith(_ => api.Schedule(() =>
            {
                if (!token.IsCancellationRequested)
                    join();
            }), token, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            stopped = true;

            // Never loaded.
            if (api.IsNull())
                return;

            // Not on the update thread, where the chat may just be opening.
            api.Schedule(() =>
            {
                retry?.Cancel();
                joined?.UnbindAll();

                if (channel.Value != null)
                    channelManager?.LeaveChannel(channel.Value);
            });
        }
    }
}
