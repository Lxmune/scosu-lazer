// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Rulesets;
using osu.Game.Screens.Select.SmartPicks;
using osuTK;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// scosu: a map where the player can gain ranked score, or a few of them when there is room (see <see cref="ShowList"/>),
    /// from song select's smart picks. It takes the place of tiles that have nothing to show (see <see cref="MenuHubPage"/>).
    /// Clicking a pick opens it in song select, or its page if the map isn't installed.
    /// </summary>
    public partial class HubSmartPickTile : HubTile
    {
        /// <summary>
        /// Picks only change with new plays, and working them out is a lot for the server: opening the hub again within this doesn't ask again.
        /// </summary>
        private static readonly TimeSpan refresh_interval = TimeSpan.FromMinutes(5);

        private const int max_picks = 8;
        private const float row_height = 38;

        [Resolved]
        private IAPIProvider api { get; set; } = null!;

        [Resolved]
        private IBindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private BeatmapManager? beatmaps { get; set; }

        [Resolved]
        private BeatmapSetOverlay? beatmapOverlay { get; set; }

        [Resolved]
        private OsuGame? game { get; set; }

        private readonly IBindable<APIState> apiState = new Bindable<APIState>();
        private readonly BindableBool hasPicks = new BindableBool();

        /// <summary>
        /// Whether there are picks to show. Without any the hub leaves this tile out.
        /// </summary>
        public IBindable<bool> HasPicks => hasPicks;

        private IReadOnlyList<APISmartPick> picks = Array.Empty<APISmartPick>();
        private GetSmartPicksRequest? request;
        private DateTimeOffset? lastFetch;
        private bool wanted;
        private bool showList;

        /// <summary>
        /// Whether to list several picks rather than show the first one, for a tile over two rows.
        /// </summary>
        public bool ShowList
        {
            get => showList;
            set
            {
                if (showList == value)
                    return;

                showList = value;
                display();
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // The API's state changes on its own thread.
            apiState.BindTo(api.State);
            apiState.BindValueChanged(_ => Schedule(reset));
            ruleset.BindValueChanged(_ => reset());

            // The page may have asked before this was loaded.
            if (wanted)
                RefreshIfStale();
        }

        /// <summary>
        /// Fetches picks for the selected ruleset, unless that was done a moment ago.
        /// </summary>
        public void RefreshIfStale()
        {
            wanted = true;

            // Only scosu servers have smart picks.
            if (request != null || !IsLoaded || api.State.Value != APIState.Online || !api.Endpoints.RanksByStableScore)
                return;

            if (lastFetch != null && DateTimeOffset.Now - lastFetch < refresh_interval)
                return;

            if (SmartPicksFormatting.GetBaseRulesetShortName(ruleset.Value) is not string shortName)
                return;

            var req = request = new GetSmartPicksRequest(shortName, SmartPicksCategory.ForYou, (IEnumerable<string>?)null) { Limit = max_picks };

            req.Success += response => Schedule(() =>
            {
                if (req != request)
                    return;

                request = null;
                lastFetch = DateTimeOffset.Now;
                setPicks(response.Picks);
            });
            // The picks there were are still good; the next time the hub opens asks again.
            req.Failure += _ => Schedule(() =>
            {
                if (req == request)
                    request = null;
            });

            api.Queue(req);
        }

        /// <summary>
        /// Another player or ruleset: the picks are no longer theirs.
        /// </summary>
        private void reset()
        {
            request?.Cancel();
            request = null;
            lastFetch = null;
            setPicks(Array.Empty<APISmartPick>());

            if (wanted)
                RefreshIfStale();
        }

        private void setPicks(IReadOnlyList<APISmartPick> value)
        {
            picks = value;
            display();
            hasPicks.Value = picks.Count > 0;
        }

        protected override void OnAccentHueChanged()
        {
            if (IsLoaded)
                display();
        }

        private void display()
        {
            ShowContent();
            SetFoot(null, default);
            SetAction(null);

            Eyebrow.Text = (showList ? MenuHubStrings.SmartPicks : MenuHubStrings.SmartPick).ToUpper();

            if (picks.Count == 0)
                return;

            if (showList)
            {
                SetEyebrowDetail(SmartPicksFormatting.FormatTotalGainText(picks));
                Body.AddRange(picks.Select(pick => new PickRow(pick, () => open(pick)) { Height = row_height }));
                return;
            }

            var featured = picks[0];

            // Evenly dark: there is text over its whole width.
            SetBackground(new UpdateableOnlineBeatmapSetCover(timeBeforeLoad: 0, timeBeforeUnload: 600_000)
            {
                RelativeSizeAxes = Axes.Both,
                OnlineInfo = SmartPicksFormatting.CreateCoverInfo(featured.BeatmapSetId),
            }, 0.72f);
            SetEyebrowDetail(SmartPicksFormatting.FormatKindText(SmartPicksFormatting.GetKind(featured)));

            Body.AddRange(new Drawable[]
            {
                new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = featured.Title,
                    Font = ScosuMenuStyle.Display(20),
                },
                new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = details(featured),
                    Font = ScosuMenuStyle.Body(13, FontWeight.SemiBold),
                    Colour = ScosuMenuStyle.TEXT_DIM,
                },
                new TruncatingSpriteText
                {
                    RelativeSizeAxes = Axes.X,
                    Text = featured.Explanation,
                    Font = ScosuMenuStyle.Body(12),
                    Colour = ScosuMenuStyle.TEXT_DIM,
                },
            });

            LocalisableString perMinute = SmartPicksFormatting.FormatGainPerMinuteText(featured.EstimatedGain, featured.LengthSeconds);
            string gain = SmartPicksFormatting.FormatGain(featured.EstimatedGain);
            SetFoot(FontAwesome.Solid.ArrowUp, featured.LengthSeconds > 0 ? LocalisableString.Interpolate($@"{gain} · {perMinute}") : gain, ScosuMenuStyle.VIOLET_INK);
            SetAction(() => open(featured));
        }

        private static string details(APISmartPick pick)
            => $@"{pick.Difficulty} · {SmartPicksFormatting.FormatStars(pick.Stars)}★ · {SmartPicksFormatting.FormatLength(pick.LengthSeconds)}";

        private void open(APISmartPick pick)
        {
            var local = pick.BeatmapId > 0 ? beatmaps?.QueryBeatmap(b => b.OnlineID == pick.BeatmapId && !b.Hidden) : null;

            if (local?.BeatmapSet != null)
                game?.PresentBeatmap(local.BeatmapSet, b => b.OnlineID == pick.BeatmapId);
            else if (pick.BeatmapId > 0)
                beatmapOverlay?.FetchAndShowBeatmap(pick.BeatmapId);
            else if (pick.BeatmapSetId > 0)
                beatmapOverlay?.FetchAndShowBeatmapSet(pick.BeatmapSetId);
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (!showList)
                return;

            // Only whole rows.
            for (int i = 0; i < Body.Count; i++)
                Body[i].Alpha = i * (row_height + Body.Spacing.Y) + row_height <= AvailableBodyHeight ? 1 : 0;
        }

        protected override void Dispose(bool isDisposing)
        {
            request?.Cancel();
            base.Dispose(isDisposing);
        }

        /// <summary>
        /// One pick of the list: its map, and what it could give.
        /// </summary>
        public partial class PickRow : OsuClickableContainer
        {
            private readonly OsuSpriteText title;

            public PickRow(APISmartPick pick, Action action)
            {
                Action = action;
                RelativeSizeAxes = Axes.X;

                Child = new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            new FillFlowContainer
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Padding = new MarginPadding { Right = 10 },
                                Children = new Drawable[]
                                {
                                    title = new TruncatingSpriteText
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Text = pick.Title,
                                        Font = ScosuMenuStyle.Body(14, FontWeight.SemiBold),
                                    },
                                    new TruncatingSpriteText
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        Text = details(pick),
                                        Font = ScosuMenuStyle.Body(11),
                                        Colour = ScosuMenuStyle.TEXT_DIM,
                                    },
                                },
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Text = SmartPicksFormatting.FormatGain(pick.EstimatedGain),
                                Font = ScosuMenuStyle.Body(14, FontWeight.Bold),
                                Colour = ScosuMenuStyle.VIOLET_INK,
                            },
                        },
                    },
                };
            }

            protected override bool OnHover(HoverEvent e)
            {
                title.FadeColour(ScosuMenuStyle.VIOLET_INK, HOVER_DURATION, Easing.OutQuint);
                return base.OnHover(e);
            }

            protected override void OnHoverLost(HoverLostEvent e)
            {
                title.FadeColour(Colour4.White, HOVER_DURATION, Easing.OutQuint);
                base.OnHoverLost(e);
            }
        }
    }
}
