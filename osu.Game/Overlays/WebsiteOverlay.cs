// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Graphics.UserInterface;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osuTK;

namespace osu.Game.Overlays
{
    /// <summary>
    /// scosu: the website in the game (players' profiles), in an <see cref="IInGameBrowser"/> laid over the overlay's body.
    /// The view is a window of its own over the game's: it only shows once the overlay is in place (the overlay appears at once, without
    /// the waves), and steps aside while something else (settings, notifications, a dialog, ...) is open over it (<see cref="IsObscured"/>).
    /// What the game shows over it for a moment (a tooltip, a notification popping up, <see cref="DrawnOver"/>) is cut out of it, to show through.
    /// It's started in the background a little after the game (<see cref="Preload"/>), on the website's home, so that a profile opens in the page already there.
    /// </summary>
    public partial class WebsiteOverlay : FullscreenOverlay<WebsiteOverlay.WebsiteHeader>
    {
        /// <summary>
        /// Whether something the view would cover is open.
        /// </summary>
        public Func<bool>? IsObscured;

        /// <summary>
        /// What the game shows over the view (a tooltip, a notification popping up): it's cut out of the view.
        /// </summary>
        public Func<IEnumerable<Drawable>>? DrawnOver;

        [Resolved]
        private OsuGame? game { get; set; }

        [Resolved]
        private BeatmapManager? beatmaps { get; set; }

        [Resolved]
        private BeatmapModelDownloader? beatmapDownloader { get; set; }

        [Resolved]
        private LocalisationManager localisation { get; set; } = null!;

        private IBindable<LocalisationParameters> localisationParameters = null!;

        private IBindable<APIState> apiState = null!;
        private IBindable<APIUser> apiUser = null!;

        private readonly IInGameBrowser browser;

        private Container body = null!;
        private LoadingSpinner spinner = null!;

        private string? currentUrl;
        private RectangleI lastBounds;
        private readonly List<RectangleI> cutouts = new List<RectangleI>();
        private readonly List<RectangleI> newCutouts = new List<RectangleI>();
        private float lastScale;
        private int stableFrames;
        private bool viewVisible;
        private bool failed;

        public WebsiteOverlay(IInGameBrowser browser)
            : base(OverlayColourScheme.Purple)
        {
            this.browser = browser;
        }

        protected override WebsiteHeader CreateHeader() => new WebsiteHeader();

        [BackgroundDependencyLoader]
        private void load()
        {
            Header.BackAction = browser.GoBack;
            Header.ForwardAction = browser.GoForward;
            Header.ReloadAction = () =>
            {
                spinner.Show();
                browser.Reload();
            };
            Header.OpenExternallyAction = () =>
            {
                if (currentUrl != null)
                    game?.OpenUrlExternally(currentUrl);
                Hide();
            };

            Child = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                RowDimensions = new[]
                {
                    new Dimension(GridSizeMode.AutoSize),
                    new Dimension(),
                },
                Content = new[]
                {
                    new Drawable[] { Header },
                    new Drawable[]
                    {
                        body = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Colour = ColourProvider.Background6,
                                },
                                spinner = new LoadingSpinner(),
                            },
                        },
                    },
                },
            };

            browser.UrlChanged += url => Schedule(() => currentUrl = url);
            browser.LoadingChanged += loading => Schedule(() =>
            {
                if (loading)
                    spinner.Show();
                else
                    spinner.Hide();
            });
            browser.CloseRequested += () => Schedule(Hide);
            browser.OsuLinkRequested += url => Schedule(() =>
            {
                Hide();
                game?.HandleLink(url);
            });
            browser.BeatmapDownloadRequested += setId => Schedule(() => downloadBeatmapSet(setId));
            browser.Failed += error => Schedule(() =>
            {
                Logger.Log($@"The in-game browser couldn't be opened, pages open in the system's browser: {error}", LoggingTarget.Runtime, LogLevel.Important);
                failed = true;

                if (currentUrl != null && State.Value == Visibility.Visible)
                    game?.OpenUrlExternally(currentUrl);

                Hide();
            });
        }

        /// <summary>
        /// Whether pages can still be shown here (the view could be made, or hasn't been tried yet).
        /// </summary>
        public bool Usable => !failed;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState = API.State.GetBoundCopy();
            apiUser = API.LocalUser.GetBoundCopy();
            apiState.BindValueChanged(_ => Schedule(updateBrowserLogin), true);
            apiUser.BindValueChanged(_ => Schedule(updateBrowserLogin));

            // The website speaks the game's language.
            localisationParameters = localisation.CurrentParameters.GetBoundCopy();
            localisationParameters.BindValueChanged(p => browser.SetLanguage(p.NewValue.Store?.EffectiveCulture.Name ?? @"en"), true);
        }

        private void updateBrowserLogin()
        {
            var state = apiState.Value;
            bool waiting = state is APIState.Connecting or APIState.Failing or APIState.RequiresSecondFactorAuth;
            int? userId = state != APIState.Offline && state != APIState.RequiresSecondFactorAuth && apiUser.Value is not GuestUser
                ? apiUser.Value.Id
                : null;
            browser.SetLogin(userId, waiting);
        }

        /// <summary>
        /// Starts the view in the background, on the website's home (see <see cref="OsuGame"/>, a little after the game starts).
        /// </summary>
        public void Preload()
        {
            if (!failed)
                browser.Preload(API.Endpoints.WebsiteUrl);
        }

        /// <summary>
        /// Shows <paramref name="url"/>.
        /// </summary>
        public void Open(string url)
        {
            currentUrl = url;
            spinner.Show();
            browser.Navigate(url);
            Show();
        }

        protected override void PopIn()
        {
            base.PopIn();

            // At once, without sliding in with the waves: the view can only show once the overlay is in place.
            FinishTransforms();
            (Waves.Children.FirstOrDefault()?.Parent as Drawable)?.FinishTransforms();
            stableFrames = 0;
        }

        protected override void PopOut()
        {
            setViewVisible(false);
            base.PopOut();
        }

        protected override void Update()
        {
            base.Update();

            if (State.Value != Visibility.Visible || failed || IsObscured?.Invoke() == true)
            {
                setViewVisible(false);
                stableFrames = 0;
                return;
            }

            // A pixel of the page is a unit of the game's UI: pages are as big as the game around them, whatever the window's size.
            float scale = body.DrawWidth > 0 ? body.ScreenSpaceDrawQuad.Width / body.DrawWidth : 1;

            if (Math.Abs(scale - lastScale) > 0.01f)
            {
                lastScale = scale;
                browser.SetScale(scale);
            }

            var rect = body.ScreenSpaceDrawQuad.AABB;
            var bounds = new RectangleI(rect.X, rect.Y, Math.Max(0, rect.Width), Math.Max(0, rect.Height));

            updateCutouts(bounds);

            // The view can't follow the overlay sliding in: it waits for it to stop.
            if (bounds != lastBounds)
            {
                lastBounds = bounds;
                stableFrames = 0;
                browser.SetBounds(bounds);
                return;
            }

            if (++stableFrames >= 2 && Alpha >= 1)
                setViewVisible(true);
        }

        // A little around each, for its shadow.
        private const int cutout_margin = 8;

        private void updateCutouts(RectangleI bounds)
        {
            newCutouts.Clear();

            foreach (var drawable in DrawnOver?.Invoke() ?? Enumerable.Empty<Drawable>())
            {
                if (!drawable.IsPresent || drawable.Alpha <= 0)
                    continue;

                var aabb = drawable.ScreenSpaceDrawQuad.AABB;
                var cutout = RectangleI.Intersect(bounds, new RectangleI(aabb.X - cutout_margin, aabb.Y - cutout_margin, aabb.Width + cutout_margin * 2, aabb.Height + cutout_margin * 2));

                if (cutout.Width > 0 && cutout.Height > 0)
                    newCutouts.Add(cutout);
            }

            if (newCutouts.SequenceEqual(cutouts))
                return;

            cutouts.Clear();
            cutouts.AddRange(newCutouts);
            browser.SetCutouts(cutouts.ToArray());
        }

        /// <summary>
        /// The parts of the view the game shows through (for tests).
        /// </summary>
        public IReadOnlyList<RectangleI> Cutouts => cutouts;

        private void downloadBeatmapSet(int setId)
        {
            // Already installed locally: close the browser and open the beatmap set in-game.
            if (beatmaps?.QueryBeatmapSet(s => s.OnlineID == setId && !s.DeletePending) != null)
            {
                Logger.Log($@"In-game browser: beatmap set {setId} already installed, opening in-game");
                Hide();
                game?.ShowBeatmapSet(setId);
                return;
            }

            if (beatmapDownloader == null)
                return;

            Logger.Log($@"In-game browser: queueing download for beatmap set {setId}");
            var req = new GetBeatmapSetRequest(setId);
            req.Success += res => Schedule(() => beatmapDownloader.Download(res));
            req.Failure += _ => Schedule(() => beatmapDownloader.Download(new APIBeatmapSet { OnlineID = setId }));
            API.Queue(req);
        }

        private void setViewVisible(bool visible)
        {
            if (viewVisible == visible)
                return;

            viewVisible = visible;
            browser.SetVisible(visible);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            browser.Dispose();
        }

        public partial class WebsiteHeader : OverlayHeader
        {
            public Action? BackAction;
            public Action? ForwardAction;
            public Action? ReloadAction;
            public Action? OpenExternallyAction;

            public WebsiteHeader()
            {
                // Only the bar with the buttons: the page has its own title.
                HeaderInfo.Hide();
            }

            protected override OverlayTitle CreateTitle() => new WebsiteTitle();

            protected override Drawable CreateContent() => new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 44,
                Padding = new MarginPadding { Horizontal = WaveOverlayContainer.HORIZONTAL_PADDING },
                Child = new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    ColumnDimensions = new[]
                    {
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(),
                        new Dimension(GridSizeMode.AutoSize),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new FillFlowContainer
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                AutoSizeAxes = Axes.Both,
                                Direction = FillDirection.Horizontal,
                                Spacing = new Vector2(4, 0),
                                Children = new Drawable[]
                                {
                                    button(FontAwesome.Solid.ChevronLeft, ScosuWebsiteStrings.Back, () => BackAction?.Invoke()),
                                    button(FontAwesome.Solid.ChevronRight, ScosuWebsiteStrings.Forward, () => ForwardAction?.Invoke()),
                                    button(FontAwesome.Solid.Redo, ScosuWebsiteStrings.Reload, () => ReloadAction?.Invoke()),
                                },
                            },
                            Empty(),
                            button(FontAwesome.Solid.ExternalLinkAlt, ScosuWebsiteStrings.OpenExternally, () => OpenExternallyAction?.Invoke()).With(b =>
                            {
                                b.Anchor = Anchor.CentreRight;
                                b.Origin = Anchor.CentreRight;
                            }),
                        },
                    },
                },
            };

            private static IconButton button(IconUsage icon, osu.Framework.Localisation.LocalisableString tooltip, Action action) => new IconButton
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Icon = icon,
                TooltipText = tooltip,
                Action = action,
            };

            private partial class WebsiteTitle : OverlayTitle
            {
                public WebsiteTitle()
                {
                    Title = ScosuWebsiteStrings.Title;
                    Description = ScosuWebsiteStrings.Description;
                    Icon = FontAwesome.Solid.Globe;
                }
            }
        }
    }
}
