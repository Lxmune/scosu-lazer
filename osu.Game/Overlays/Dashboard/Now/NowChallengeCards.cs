// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Localisation;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Rooms;
using osu.Game.Overlays.ScosuEvent;
using osu.Game.Screens.Menu;
using osu.Game.Screens.Menu.Hub;
using osuTK.Graphics;

namespace osu.Game.Overlays.Dashboard.Now
{
    /// <summary>
    /// scosu: today's daily challenge: its beatmap, how long is left and how many have played, with Play.
    /// </summary>
    public partial class NowDailyChallengeCard : NowCard
    {
        public readonly Room Room;

        [Resolved]
        private OsuGame? game { get; set; }

        private readonly APIBeatmap? beatmap;

        public NowDailyChallengeCard(Room room)
        {
            Room = room;
            beatmap = room.Playlist.FirstOrDefault()?.Beatmap as APIBeatmap;
        }

        public override NowCardKind Kind => NowCardKind.DailyChallenge;

        public override int Priority => 3;

        public override IEnumerable<string> SearchTerms => Words(Room.Name, beatmap?.BeatmapSet?.Title, beatmap?.BeatmapSet?.Artist, beatmap?.DifficultyName);

        protected override void LoadComplete()
        {
            base.LoadComplete();

            SetBadge(ScosuDashboardStrings.DailyChallengeBadge(Room.EndDate is DateTimeOffset end ? EventDisplay.ShortCountdown(end - DateTimeOffset.Now) : @"—"),
                Color4.Black.Opacity(0.6f), Color4.White);

            if (beatmap != null)
            {
                SetCover(beatmap.BeatmapSet);
                SetTitle(beatmap.BeatmapSet?.Title ?? beatmap.DifficultyName, $@"{beatmap.DifficultyName} · {Stars(beatmap.StarRating)}");
            }
            else
                SetTitle(Room.Name, default);

            Content.Add(Line(ScosuDashboardStrings.PlayersSoFar(Room.ParticipantCount)));
            Content.Add(Line(ScosuDashboardStrings.CountsForTask));

            SetButtons(true, (ScosuDashboardStrings.Play, () => game?.PerformFromScreen(s => ((MainMenu)s).OpenDailyChallenge(Room), new[] { typeof(MainMenu) })));
        }
    }

    /// <summary>
    /// scosu: the current scosu event: where the player stands in it and its next objective, with Play and Standings.
    /// </summary>
    public partial class NowEventCard : NowCard
    {
        public readonly APIScosuEvent Event;

        [Resolved]
        private ScosuEventOverlay? eventOverlay { get; set; }

        public NowEventCard(APIScosuEvent ev)
        {
            Event = ev;
        }

        public override NowCardKind Kind => NowCardKind.Event;

        public override int Priority => 4;

        public override IEnumerable<string> SearchTerms => Words(Event.Title, Event.Tagline);

        protected override void LoadComplete()
        {
            base.LoadComplete();

            var target = EventDisplay.CountdownTarget(Event);
            string when = target is DateTimeOffset t ? EventDisplay.ShortCountdown(t - DateTimeOffset.Now) : EventDisplay.StatusText(Event.Status).ToString();

            SetBadge(ScosuDashboardStrings.EventBadge(when), EventDisplay.Accent(Event), Color4.White);

            string? picture = Event.Appearance.MenuImageUrl ?? Event.Appearance.BannerUrl;
            if (!string.IsNullOrEmpty(picture))
                SetCover(EventDisplay.Picture(picture, 0.2f));

            var ranking = Event.RankingFor(null);
            LocalisableString place = Event.Me?.Rank is int rank
                ? ScosuDashboardStrings.EventPlace(rank, ranking.PlayerCount)
                : ScosuDashboardStrings.EventNotRanked(ranking.PlayerCount);

            SetTitle(Event.Title, place);

            if (!string.IsNullOrWhiteSpace(Event.Tagline))
                Content.Add(Line(Event.Tagline));

            if (Event.Objectives.Count > 0)
                Content.Add(Line(goal()));

            if (Event.Status == ScosuEventStatus.Live)
            {
                SetButtons(true,
                    (ScosuDashboardStrings.PlayNow, () => eventOverlay?.PlayNow()),
                    (ScosuDashboardStrings.Standings, () => eventOverlay?.ShowStandings()));
            }
            else
            {
                SetButtons(false,
                    (ScosuDashboardStrings.Details, () => eventOverlay?.Show()),
                    (ScosuDashboardStrings.Standings, () => eventOverlay?.ShowStandings()));
            }
        }

        private LocalisableString goal()
        {
            if (Event.Me?.Objectives.Count != Event.Objectives.Count)
                return MenuHubStrings.FirstGoal(Event.Objectives[0].Label);

            int next = Event.Me.Objectives.FindIndex(p => !p.Done);
            return next < 0
                ? ScosuEventStrings.AllObjectivesDone
                : ScosuEventStrings.NextObjective(Event.Objectives[next].Label, $@"{Event.Me.Objectives[next].Text} / {Event.Objectives[next].TargetText}");
        }
    }
}
