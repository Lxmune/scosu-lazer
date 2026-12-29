// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Metadata;
using osu.Game.Users;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Toolbar
{
    /// <summary>
    /// scosu: a status dot and live player count beside the toolbar account.
    /// Clicking it opens the dashboard's list of everyone online, or the login overlay when disconnected.
    /// </summary>
    public partial class ToolbarServerStatus : OsuClickableContainer
    {
        private static readonly Color4 online_colour = Color4Extensions.FromHex(@"6ee39a");
        private static readonly Color4 warning_colour = Color4Extensions.FromHex(@"f6b94c");
        private static readonly Color4 offline_colour = Color4Extensions.FromHex(@"7a7689");

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private MetadataClient? metadataClient { get; set; }

        [Resolved]
        private DashboardOverlay? dashboard { get; set; }

        [Resolved]
        private LoginOverlay? login { get; set; }

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly IBindable<APIUser> localUser = new Bindable<APIUser>();
        private readonly IBindableDictionary<int, UserPresence> presences = new BindableDictionary<int, UserPresence>();

        private Container content = null!;
        private Box hoverBackground = null!;
        private Box flashBackground = null!;
        private Circle statusDot = null!;
        private OsuSpriteText label = null!;

        private IDisposable? presenceWatch;

        public ToolbarServerStatus()
        {
            RelativeSizeAxes = Axes.Y;
            AutoSizeAxes = Axes.X;

            // Its schedule runs while the content is hidden.
            AlwaysPresent = true;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                content = new Container
                {
                    RelativeSizeAxes = Axes.Y,
                    AutoSizeAxes = Axes.X,
                    Alpha = 0,
                    Padding = new MarginPadding(ToolbarButton.PADDING),
                    Children = new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 6,
                            CornerExponent = 3f,
                            Children = new Drawable[]
                            {
                                hoverBackground = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = OsuColour.Gray(80).Opacity(180),
                                    Blending = BlendingParameters.Additive,
                                    Alpha = 0,
                                },
                                flashBackground = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Alpha = 0,
                                    Colour = Color4.White.Opacity(100),
                                    Blending = BlendingParameters.Additive,
                                },
                            }
                        },
                        new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.Y,
                            AutoSizeAxes = Axes.X,
                            Direction = FillDirection.Horizontal,
                            Spacing = new Vector2(6, 0),
                            Padding = new MarginPadding { Horizontal = 5 },
                            Children = new Drawable[]
                            {
                                statusDot = new Circle
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Size = new Vector2(7),
                                    Colour = offline_colour,
                                },
                                label = new OsuSpriteText
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Font = OsuFont.GetFont(size: 12, weight: FontWeight.SemiBold, fixedWidth: true),
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState.BindTo(api.State);
            localUser.BindTo(api.LocalUser);
            localUser.BindValueChanged(_ => Schedule(updateDisplay));
            apiState.BindValueChanged(state => Schedule(() => onApiStateChanged(state.NewValue)), true);

            if (metadataClient != null)
            {
                presences.BindTo(metadataClient.UserPresences);
                presences.BindCollectionChanged((_, _) => Schedule(updateDisplay), true);
            }
        }

        private void onApiStateChanged(APIState state)
        {
            if (state == APIState.Online)
                presenceWatch ??= metadataClient?.BeginWatchingUserPresence();
            else
            {
                presenceWatch?.Dispose();
                presenceWatch = null;
            }

            updateDisplay();
        }

        private void updateDisplay()
        {
            string host = getHostName();

            switch (apiState.Value)
            {
                case APIState.Online:
                {
                    int userId = api.LocalUser.Value.OnlineID;
                    int onlineCount = CountOnline(presences.Count, presences.ContainsKey(userId), userId);
                    statusDot.FadeColour(online_colour, 200, Easing.OutQuint);
                    label.Colour = Color4.White;
                    label.Text = FormatOnlineLabel(onlineCount);
                    TooltipText = ScosuMenuStrings.ServerStatusOnline(host, onlineCount.ToLocalisableString());
                    content.FadeIn(200, Easing.OutQuint);
                    return;
                }

                case APIState.Connecting:
                case APIState.RequiresSecondFactorAuth:
                    statusDot.FadeColour(warning_colour, 200, Easing.OutQuint);
                    label.Colour = warning_colour;
                    label.Text = @"...";
                    TooltipText = LocalisableString.Interpolate($@"{host} · {ScosuMenuStrings.ServerStatusConnecting}");
                    break;

                case APIState.Failing:
                    statusDot.FadeColour(warning_colour, 200, Easing.OutQuint);
                    label.Colour = warning_colour;
                    label.Text = ScosuMenuStrings.ServerStatusUnreachable;
                    TooltipText = ScosuMenuStrings.ServerUnreachable;
                    break;

                default:
                    statusDot.FadeColour(offline_colour, 200, Easing.OutQuint);
                    label.Colour = OsuColour.Gray(0.65f);
                    label.Text = ScosuMenuStrings.ServerStatusOffline;
                    TooltipText = LocalisableString.Interpolate($@"{host} · {ScosuMenuStrings.ServerStatusOffline}");
                    break;
            }

            content.FadeIn(200, Easing.OutQuint);
        }

        /// <summary>
        /// The players online: those the server lists, plus the local user when it doesn't list them yet (never fewer than one).
        /// </summary>
        internal static int CountOnline(int listed, bool localListed, int localId) => Math.Max(localId > 1 && !localListed ? listed + 1 : listed, 1);

        private string getHostName()
        {
            return Uri.TryCreate(api.Endpoints.WebsiteUrl, UriKind.Absolute, out var uri)
                ? uri.Host
                : api.Endpoints.WebsiteUrl;
        }

        internal static string FormatOnlineLabel(int onlineCount) => onlineCount.ToString(@"N0");

        protected override bool OnClick(ClickEvent e)
        {
            flashBackground.FadeOutFromOne(800, Easing.OutQuint);

            if (apiState.Value == APIState.Online)
                dashboard?.ShowCurrentlyOnline();
            else
                login?.Show();

            return base.OnClick(e);
        }

        protected override bool OnHover(HoverEvent e)
        {
            hoverBackground.FadeIn(200);
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            hoverBackground.FadeOut(200);
            base.OnHoverLost(e);
        }

        protected override HoverSounds CreateHoverSounds(HoverSampleSet sampleSet) => new HoverClickSounds(sampleSet);

        protected override void Dispose(bool isDisposing)
        {
            presenceWatch?.Dispose();
            presenceWatch = null;
            base.Dispose(isDisposing);
        }
    }
}
