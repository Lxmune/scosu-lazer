// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osu.Game.Configuration;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.Rooms;
using osu.Game.Screens.Menu.Hub;
using osuTK;

namespace osu.Game.Screens.Menu
{
    /// <summary>
    /// scosu: the main menu's second screen, showing social activity, personal progress and events above
    /// the daily challenge, daily tasks, supporter hearts and news. Tiles with nothing to show leave their room to others:
    /// friends and the weekly report to smart picks, the rest to their neighbours. Tiles can also be hidden in the settings.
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
        private const float min_row_height = 170;

        private const float cell_gap = 12;

        private const int columns = 6;
        private const int max_rows = 4;

        /// <summary>
        /// How many tiles go on a row once the user has hidden some (see <see cref="placeRemainingTiles"/>).
        /// </summary>
        private const int tiles_per_row = 3;

        private int rows = max_rows;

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
        private readonly HubFriendsTile friendsTile;
        private readonly HubScoreTile scoreTile;
        private readonly HubOnlineTile onlineTile;
        private readonly HubProgressTile progressTile;
        private readonly HubReportTile reportTile;
        private readonly HubSmartPickTile smartPickTile;
        private readonly HubNewsTile newsTile;
        private readonly HubTasksTile tasksTile;
        private readonly HubSupporterTile supporterTile;
        private readonly HubProfileProvider profile;
        private readonly HubEventTile eventTile;
        private readonly HubBestTile bestTile;
        private readonly HubMedalsTile medalsTile;
        private readonly OsuSpriteText nothingShown;
        private readonly Dictionary<HubTile, HubCell> cells = new Dictionary<HubTile, HubCell>();

        /// <summary>
        /// Whether the user wants each tile (see the settings).
        /// </summary>
        private readonly Dictionary<HubTile, Bindable<bool>> enabled = new Dictionary<HubTile, Bindable<bool>>();

        /// <summary>
        /// The room to leave at the bottom, for the menu's bar when there is one.
        /// </summary>
        public float BottomInset
        {
            set => panel.Padding = panel.Padding with { Bottom = value + 16 };
        }

        /// <summary>
        /// Where a tile sits in the grid, in columns and rows.
        /// </summary>
        private readonly record struct Cell(int Column, int Row, int Width, int Height = 1);

        public MenuHubPage()
        {
            RelativeSizeAxes = Axes.Both;

            profile = new HubProfileProvider(State);

            dailyTile = new HubDailyTile { OnDailyChallenge = room => OnDailyChallenge?.Invoke(room) };

            eventTile = new HubEventTile();

            scoreTile = new HubScoreTile(profile);
            friendsTile = new HubFriendsTile();
            onlineTile = new HubOnlineTile();
            reportTile = new HubReportTile();
            smartPickTile = new HubSmartPickTile();
            newsTile = new HubNewsTile();
            progressTile = new HubProgressTile(profile);
            bestTile = new HubBestTile(profile);
            medalsTile = new HubMedalsTile(profile);
            supporterTile = new HubSupporterTile();
            tasksTile = new HubTasksTile { TasksChanged = tasks => supporterTile.SetTasks(tasks) };

            // In the order they settle in (see PopIn()).
            tiles = new HubTile[]
            {
                friendsTile, scoreTile, eventTile, onlineTile, progressTile, reportTile, smartPickTile,
                dailyTile, tasksTile, supporterTile, newsTile, bestTile, medalsTile,
            };

            gridHolder = new Container
            {
                RelativeSizeAxes = Axes.X,
                Padding = new MarginPadding(-cell_gap / 2),
            };

            foreach (var tile in tiles)
            {
                gridHolder.Add(cells[tile] = new HubCell
                {
                    RelativeSizeAxes = Axes.Both,
                    RelativePositionAxes = Axes.Both,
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
                        nothingShown = new OsuSpriteText
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            Text = ScosuMenuStrings.HubNothingShown,
                            Font = ScosuMenuStyle.Body(16),
                            Colour = ScosuMenuStyle.TEXT_DIM,
                            Alpha = 0,
                        },
                    },
                },
            };
        }

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            foreach (var (tile, setting) in new (HubTile, OsuSetting)[]
                     {
                         (friendsTile, OsuSetting.ScosuHubShowFriends),
                         (scoreTile, OsuSetting.ScosuHubShowScore),
                         (eventTile, OsuSetting.ScosuHubShowEvent),
                         (onlineTile, OsuSetting.ScosuHubShowOnline),
                         (progressTile, OsuSetting.ScosuHubShowProgress),
                         (reportTile, OsuSetting.ScosuHubShowReport),
                         (smartPickTile, OsuSetting.ScosuHubShowSmartPicks),
                         (dailyTile, OsuSetting.ScosuHubShowDailyChallenge),
                         (tasksTile, OsuSetting.ScosuHubShowTasks),
                         (supporterTile, OsuSetting.ScosuHubShowSupporter),
                         (newsTile, OsuSetting.ScosuHubShowNews),
                         (bestTile, OsuSetting.ScosuHubShowBestPlay),
                         (medalsTile, OsuSetting.ScosuHubShowMedals),
                     })
                enabled[tile] = config.GetBindable<bool>(setting);
        }

        private bool isEnabled(HubTile tile) => !enabled.TryGetValue(tile, out var setting) || setting.Value;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            eventTile.HasEvent.BindValueChanged(_ => placeTiles());
            smartPickTile.HasPicks.BindValueChanged(_ => placeTiles());

            foreach (var tile in new HubTile[] { friendsTile, reportTile, tasksTile, supporterTile })
                tile.IsEmpty.BindValueChanged(_ => placeTiles());

            foreach (var setting in enabled.Values)
                setting.BindValueChanged(_ => placeTiles());

            placeTiles();
        }

        private void placeTiles()
        {
            bool showEvent = eventTile.HasEvent.Value && isEnabled(eventTile);

            nothingShown.Hide();

            // The layout below has room to give for what comes and goes on its own. Hiding any other tile asks for a new one.
            if (new HubTile[] { friendsTile, scoreTile, onlineTile, progressTile, reportTile, dailyTile, newsTile, bestTile, medalsTile }.Any(tile => !isEnabled(tile)))
            {
                placeRemainingTiles(showEvent);
                return;
            }

            rows = max_rows;

            place(eventTile, showEvent ? new Cell(4, 0, 2) : null);
            place(scoreTile, new Cell(showEvent ? 2 : 0, 0, 2));
            // Without an event, the score takes the friends' place, the friends the event's, and personal progress grows
            // down the middle column over two rows.
            place(progressTile, showEvent ? new Cell(2, 1, 2) : new Cell(2, 0, 2, 2));

            // Smart picks only come in for a tile that has nothing to show, and only once there are some.
            bool wantsPicks = friendsTile.IsEmpty.Value || reportTile.IsEmpty.Value;
            bool showPicks = wantsPicks && smartPickTile.HasPicks.Value && isEnabled(smartPickTile);
            bool showFriends = !(showPicks && friendsTile.IsEmpty.Value);
            bool showReport = !(showPicks && reportTile.IsEmpty.Value);

            var friendsCell = new Cell(showEvent ? 0 : 4, 0, 2);
            var reportCell = new Cell(4, 1, 2);
            var onlineCell = new Cell(0, 1, 2);
            var picksCell = showReport ? friendsCell : reportCell;

            if (!showFriends && !showReport)
            {
                // Both places go to a list of picks, over two rows. With an event they aren't next to each other:
                // the players online, between them, move to the report's.
                picksCell = new Cell(friendsCell.Column, 0, 2, 2);

                if (showEvent)
                    onlineCell = reportCell;
            }

            place(friendsTile, showFriends ? friendsCell : null);
            place(reportTile, showReport ? reportCell : null);
            place(onlineTile, onlineCell);
            place(smartPickTile, showPicks ? picksCell : null);
            smartPickTile.ShowList = picksCell.Height > 1;

            // The third row is always full: the daily challenge and the news take the room of what is missing between them.
            bool showTasks = !tasksTile.IsEmpty.Value && isEnabled(tasksTile);
            bool showSupporter = !supporterTile.IsEmpty.Value && isEnabled(supporterTile);
            int dailyWidth = showTasks ? 2 : 3;
            int supporterColumn = showTasks ? 4 : 3;
            int newsColumn = supporterColumn + (showSupporter ? 1 : 0);

            place(dailyTile, new Cell(0, 2, dailyWidth));
            place(tasksTile, showTasks ? new Cell(2, 2, 2) : null);
            place(supporterTile, showSupporter ? new Cell(supporterColumn, 2, 1) : null);
            place(newsTile, new Cell(newsColumn, 2, columns - newsColumn));

            place(bestTile, new Cell(0, 3, 4));
            place(medalsTile, new Cell(4, 3, 2));

            refreshPicks(wantsPicks);
        }

        /// <summary>
        /// Lays out the tiles the user kept: up to three on a row, as evenly as possible, each row filled from side to side.
        /// Those with nothing to show are left out, and smart picks take the place of friends or the weekly report.
        /// </summary>
        private void placeRemainingTiles(bool showEvent)
        {
            bool wantsPicks = !isEnabled(friendsTile) || !isEnabled(reportTile) || friendsTile.IsEmpty.Value || reportTile.IsEmpty.Value;
            bool showPicks = wantsPicks && smartPickTile.HasPicks.Value && isEnabled(smartPickTile);

            var shown = new List<HubTile>();

            foreach (var (tile, hasContent) in new (HubTile, bool)[]
                     {
                         (scoreTile, true),
                         (friendsTile, !(showPicks && friendsTile.IsEmpty.Value)),
                         (eventTile, showEvent),
                         (onlineTile, true),
                         (progressTile, true),
                         (reportTile, !(showPicks && reportTile.IsEmpty.Value)),
                         (smartPickTile, showPicks),
                         (dailyTile, true),
                         (tasksTile, !tasksTile.IsEmpty.Value),
                         (supporterTile, !supporterTile.IsEmpty.Value),
                         (newsTile, true),
                         (bestTile, true),
                         (medalsTile, true),
                     })
            {
                if (hasContent && isEnabled(tile))
                    shown.Add(tile);
                else
                    place(tile, null);
            }

            smartPickTile.ShowList = false;
            nothingShown.Alpha = shown.Count == 0 ? 1 : 0;

            int usedRows = (shown.Count + tiles_per_row - 1) / tiles_per_row;
            // One row alone keeps to half of the page, rather than stretching its tiles over all of it.
            rows = Math.Max(usedRows, 2);

            int next = 0;

            for (int row = 0; row < usedRows; row++)
            {
                int count = shown.Count / usedRows + (row < shown.Count % usedRows ? 1 : 0);
                int width = columns / count;

                for (int i = 0; i < count; i++)
                    place(shown[next++], new Cell(i * width, row, width));
            }

            refreshPicks(wantsPicks);
        }

        private void refreshPicks(bool wanted)
        {
            if (wanted && isEnabled(smartPickTile))
                smartPickTile.RefreshIfStale();
        }

        /// <summary>
        /// Moves a tile to its place, or leaves it out: hidden rather than removed, so that it keeps up to date and can come back.
        /// </summary>
        private void place(HubTile tile, Cell? cell)
        {
            var holder = cells[tile];
            holder.Shown = cell != null;

            if (cell is not Cell c)
                return;

            holder.Position = new Vector2((float)c.Column / columns, (float)c.Row / rows);
            holder.Size = new Vector2((float)c.Width / columns, (float)c.Height / rows);
        }

        protected override void Update()
        {
            base.Update();

            // The grid fills the page, unless the window is too small for the tiles.
            gridHolder.Height = Math.Max(scroll.DrawHeight, rows * min_row_height);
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

            refreshPicks(!isEnabled(friendsTile) || !isEnabled(reportTile) || friendsTile.IsEmpty.Value || reportTile.IsEmpty.Value);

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
        /// One tile's place in the grid. A cell can be left out (hidden, taking no input) while its tile still keeps up to date,
        /// as the event tile does while there is no event.
        /// </summary>
        private partial class HubCell : Container
        {
            private bool shown = true;

            public bool Shown
            {
                get => shown;
                set
                {
                    shown = value;
                    Alpha = value ? 1 : 0;
                }
            }

            public HubCell()
            {
                AlwaysPresent = true;
            }

            public override bool PropagatePositionalInputSubTree => shown && base.PropagatePositionalInputSubTree;

            public override bool PropagateNonPositionalInputSubTree => shown && base.PropagateNonPositionalInputSubTree;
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
