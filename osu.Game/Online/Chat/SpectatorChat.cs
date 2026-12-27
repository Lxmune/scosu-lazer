// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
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

            // The server closes the chat of players who disconnect. Not scheduled: this doesn't update while they watch a play, on another screen.
            connected = spectatorClient.IsConnected.GetBoundCopy();
            connected.BindValueChanged(c =>
            {
                if (c.NewValue)
                    join();
            }, true);
        }

        private void join()
        {
            var request = new OpenSpectatorChannelRequest(userId);

            request.Success += opened =>
            {
                if (opened.ChannelID is not int id)
                    return;

                var joined = new Channel { Id = id, Name = CHANNEL_NAME, Type = ChannelType.Spectator };

                // Stopped watching in the meantime.
                if (IsDisposed)
                    api.Queue(new LeaveChannelRequest(joined));
                else
                    channel.Value = channelManager!.JoinChannel(joined);
            };

            api.Queue(request);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (channel.Value != null)
                channelManager?.LeaveChannel(channel.Value);
        }
    }
}
