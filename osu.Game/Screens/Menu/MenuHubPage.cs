// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osu.Game.Online.Rooms;
using osu.Game.Screens.Menu.Hub;
using osuTK;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// scosu: the main menu's second screen, showing social activity, personal progress and events above
    /// the daily challenge, daily tasks, supporter hearts and news.
    /// The menu scrolls down to it (the band, the logo and the corner cards leave at the top while it comes in from below),
    /// and back up (see MainMenu.setHub()).
    /// </summary>
    public partial class MenuHubPage : VisibilityContainer
    {
        /// <summary>
        /// How long the menu takes to scroll from one screen to the other.
        /// </summary>
        public const float SCROLL_DURATION = 400;

        /// <summary>
        /// Below this the tiles stop shrinking and the page scrolls instead.
        /// </summary>
        private const float min_grid_height = 520;

        private const float cell_gap = 12;

        private const int columns = 6;
        private const int rows = 3;

        /// <summary>
        /// Called when the daily challenge tile is clicked, with the challenge's room.
        /// </summary>
        public Action<Room>? OnDailyChallenge;

        /// <summary>
        /// Today's daily challenge room, once the daily challenge tile has it.
        /// </summary>
        public Room? DailyChallengeRoom => dailyTile.Room;

        private readonly Container panel;
        private readonly HubScrollContainer scroll;
        private readonly Container gridHolder;
        private readonly HubTile[] tiles;
        private readonly HubDailyTile dailyTile;
        private readonly HubNewsTile newsTile;
        private readonly HubTasksTile tasksTile;
        private readonly HubSupporterTile supporterTile;
        private readonly HubProfileProvider profile;

        public MenuHubPage()
        {
            RelativeSizeAxes = Axes.Both;

            profile = new HubProfileProvider(State);

            dailyTile = new HubDailyTile { OnDailyChallenge = room => OnDailyChallenge?.Invoke(room) };

            var eventTile = new HubEventTile();

            var score = new HubScoreTile(profile);
            var friends = new HubFriendsTile();
            var online = new HubOnlineTile();
            var report = new HubReportTile();
            newsTile = new HubNewsTile();
            var progress = new HubProgressTile(profile);
            supporterTile = new HubSupporterTile();
            tasksTile = new HubTasksTile { TasksChanged = tasks => supporterTile.SetTasks(tasks) };

            // Keep the main tiles in place when an event ends or a new report arrives.
            var layout = new (HubTile tile, int column, int row, int width)[]
            {
                (friends, 0, 0, 2),
                (score, 2, 0, 2),
                (eventTile, 4, 0, 2),
                (online, 0, 1, 2),
                (progress, 2, 1, 2),
                (report, 4, 1, 2),
                (dailyTile, 0, 2, 2),
                (tasksTile, 2, 2, 2),
                (supporterTile, 4, 2, 1),
                (newsTile, 5, 2, 1),
            };
            tiles = new HubTile[layout.Length];

            gridHolder = new Container
            {
                RelativeSizeAxes = Axes.X,
                Padding = new MarginPadding(-cell_gap / 2),
            };

            for (int i = 0; i < layout.Length; i++)
            {
                var (tile, column, row, width) = layout[i];
                tiles[i] = tile;
                gridHolder.Add(new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    RelativePositionAxes = Axes.Both,
                    Position = new Vector2((float)column / columns, (float)row / rows),
                    Size = new Vector2((float)width / columns, 1f / rows),
                    Padding = new MarginPadding(cell_gap / 2),
                    Child = tile,
                });
            }

            InternalChildren = new Drawable[]
            {
                profile,
                panel = new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    RelativePositionAxes = Axes.Y,
                    // Closed: a screen below, out of sight (and hidden, so that nothing of it shows through the bar).
                    Y = 1,
                    Alpha = 0,
                    // Under the dock along the top, above the bar along the bottom.
                    Padding = new MarginPadding { Top = HubDock.HEIGHT + 16, Bottom = HubBar.HEIGHT + 16, Horizontal = 24 },
                    Children = new Drawable[]
                    {
                        new InputBlocker { RelativeSizeAxes = Axes.Both },
                        // No heading: the dock above already says where this is.
                        scroll = new HubScrollContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Child = gridHolder,
                        },
                    },
                },
            };
        }

        protected override void Update()
        {
            base.Update();

            // The grid fills the page, unless the window is too small for the tiles.
            gridHolder.Height = Math.Max(scroll.DrawHeight, min_grid_height);
        }

        protected override void PopIn()
        {
            panel.FadeIn();
            panel.MoveToY(0, SCROLL_DURATION, Easing.OutQuint);

            scroll.ScrollToStart(false);
            newsTile.RefreshIfStale();
            tasksTile.RefreshIfStale();
            supporterTile.RefreshIfStale();
            profile.RefreshIfStale();

            // The tiles settle in with the page, a touch after one another (all within ~0.4s).
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i].FadeOut().MoveToY(12)
                        .Delay(Math.Min(i, 5) * 25)
                        .FadeIn(250, Easing.OutQuint).MoveToY(0, 300, Easing.OutQuint);
            }
        }

        protected override void PopOut()
        {
            // Hidden at the end, so that nothing of the panel shows through the bar once it is a screen below.
            panel.MoveToY(1, SCROLL_DURATION, Easing.OutQuint).Then().FadeOut();
        }

        /// <summary>
        /// Keeps clicks on the page from reaching the menu behind it.
        /// </summary>
        private partial class InputBlocker : Container
        {
            // Scrolling is left to the menu behind the page (it scrolls between the band and the hub), see HubScrollContainer.
            protected override bool OnHover(HoverEvent e) => true;

            protected override bool OnMouseDown(MouseDownEvent e) => true;

            protected override bool OnClick(ClickEvent e) => true;
        }
    }
}
