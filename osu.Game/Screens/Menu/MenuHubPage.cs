// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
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

        private const float cell_gap = 8;
        private const float main_row_height = 168;
        private const float daily_row_height = 150;
        private const float community_row_height = 154;
        private const float compact_online_height = 116;
        private const float compact_supporter_height = 154;
        private const float min_column_height = main_row_height + compact_online_height + compact_supporter_height;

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
        private readonly Container scoreCell;
        private readonly Container progressCell;
        private readonly Container eventCell;
        private readonly Container dailyCell;
        private readonly Container onlineCell;
        private readonly Container tasksCell;
        private readonly Container supporterCell;
        private readonly (HubTile tile, Container cell)[] community;
        private readonly HubOnlineTile online;
        private readonly HubFriendsTile friends;
        private readonly HubEventTile eventTile;
        private bool layoutDirty = true;
        private float lastViewHeight;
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

            friends = new HubFriendsTile();
            online = new HubOnlineTile();
            newsTile = new HubNewsTile();
            var progress = new HubProgressTile(profile);
            eventTile = new HubEventTile();
            supporterTile = new HubSupporterTile();
            tasksTile = new HubTasksTile { TasksChanged = tasks => supporterTile.SetTasks(tasks) };

            gridHolder = new Container
            {
                RelativeSizeAxes = Axes.X,
                Padding = new MarginPadding(-cell_gap / 2),
            };

            scoreCell = addCell(new HubScoreTile(profile));
            progressCell = addCell(progress);
            eventCell = addCell(eventTile);
            dailyCell = addCell(dailyTile);
            onlineCell = addCell(online);
            tasksCell = addCell(tasksTile);
            supporterCell = addCell(supporterTile);
            community = new HubTile[] { friends, new HubReportTile(), newsTile }.Select(tile => (tile, addCell(tile))).ToArray();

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
                    Padding = new MarginPadding { Top = HubDock.HEIGHT + 16, Bottom = HubBar.HEIGHT + 16, Horizontal = 20 },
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

        // Keep collapsed tiles updating so their data can arrive while their row has no height.
        private Container addCell(HubTile tile)
        {
            var cell = new HubCell
            {
                RelativeSizeAxes = Axes.X,
                RelativePositionAxes = Axes.X,
                Padding = new MarginPadding(cell_gap / 2),
                AlwaysPresent = true,
                Size = new Vector2(0.25f, community_row_height),
                Alpha = 0,
                Child = tile,
            };

            gridHolder.Add(cell);
            return cell;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            foreach (var (tile, _) in community)
                tile.HasContent.BindValueChanged(_ => layoutDirty = true);

            eventTile.HasContent.BindValueChanged(_ => layoutDirty = true);
        }

        protected override void Update()
        {
            base.Update();

            bool showEvent = eventTile.HasContent.Value;
            if (!layoutDirty && (showEvent || lastViewHeight == scroll.DrawHeight))
                return;

            layoutDirty = false;
            lastViewHeight = scroll.DrawHeight;

            online.ShowFriendsShortcut(!friends.HasContent.Value);
            foreach (var (tile, cell) in community)
            {
                if (!tile.HasContent.Value)
                    collapse(cell);
            }

            var visible = community.Where(c => c.tile.HasContent.Value).Select(c => c.cell).ToArray();
            float communityHeight = visible.Length > 0 ? community_row_height : 0;

            if (showEvent)
            {
                placeRow(new[] { scoreCell, progressCell, eventCell }, 0, main_row_height, new[] { 0.28f, 0.39f, 0.33f });
                placeRow(new[] { dailyCell, onlineCell, tasksCell, supporterCell }, main_row_height, daily_row_height,
                    new[] { 0.25f, 0.23f, 0.29f, 0.23f });
                gridHolder.Height = main_row_height + daily_row_height;
            }
            else
            {
                collapse(eventCell);
                float height = Math.Max(lastViewHeight - communityHeight, min_column_height);
                placeColumnsWithoutEvent(height);
                gridHolder.Height = height;
            }

            if (visible.Length > 0)
            {
                placeRow(visible, gridHolder.Height, communityHeight, Enumerable.Repeat(1f / visible.Length, visible.Length).ToArray());
                gridHolder.Height += communityHeight;
            }
        }

        // Let the recent plays and beatmap showcase use the height freed up by the event.
        private void placeColumnsWithoutEvent(float height)
        {
            const float sideWidth = 0.27f;
            float extra = height - min_column_height;
            float scoreHeight = main_row_height + extra * 0.25f;
            float onlineHeight = compact_online_height + extra * 0.5f;
            float challengeHeight = height - daily_row_height;

            place(scoreCell, 0, 0, sideWidth, scoreHeight);
            place(onlineCell, 0, scoreHeight, sideWidth, onlineHeight);
            place(supporterCell, 0, scoreHeight + onlineHeight, sideWidth, height - scoreHeight - onlineHeight);

            place(progressCell, sideWidth, 0, 1 - 2 * sideWidth, height);

            place(dailyCell, 1 - sideWidth, 0, sideWidth, challengeHeight);
            place(tasksCell, 1 - sideWidth, challengeHeight, sideWidth, daily_row_height);
        }

        private static void collapse(Container cell)
        {
            cell.Alpha = 0;
            cell.Position = Vector2.Zero;
        }

        private static void placeRow(Container[] cards, float y, float height, float[] widths)
        {
            float x = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                place(cards[i], x, y, widths[i], height);
                x += widths[i];
            }
        }

        private static void place(Container cell, float x, float y, float width, float height)
        {
            cell.Position = new Vector2(x, y);
            cell.Size = new Vector2(width, height);
            cell.Alpha = 1;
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
        }

        protected override void PopOut()
        {
            // Hidden at the end, so that nothing of the panel shows through the bar once it is a screen below.
            panel.MoveToY(1, SCROLL_DURATION, Easing.OutQuint).Then().FadeOut();
        }

        private partial class HubCell : Container
        {
            public override bool PropagatePositionalInputSubTree => Alpha > 0 && base.PropagatePositionalInputSubTree;

            public override bool PropagateNonPositionalInputSubTree => Alpha > 0 && base.PropagateNonPositionalInputSubTree;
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
