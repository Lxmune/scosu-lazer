// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays.ScosuEvent;
using osuTK;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// The current event and the player's next objective, with direct access to play and standings.
    /// </summary>
    public partial class HubEventTile : HubTile
    {
        [Resolved]
        private ScosuEventProvider? provider { get; set; }

        [Resolved]
        private ScosuEventOverlay? eventOverlay { get; set; }

        private readonly IBindable<APIScosuEvent?> currentEvent = new Bindable<APIScosuEvent?>();
        private readonly BindableBool hasEvent = new BindableBool();

        /// <summary>
        /// Whether there is an event to show. Without one the hub leaves this tile out and gives its room to the others.
        /// </summary>
        public IBindable<bool> HasEvent => hasEvent;

        public HubEventTile()
            : base(ScosuMenuStyle.ICE)
        {
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (provider != null)
                currentEvent.BindTo(provider.Event);

            currentEvent.BindValueChanged(e => refresh(e.NewValue), true);
            Scheduler.AddDelayed(updateCountdown, 1000, true);
        }

        private void refresh(APIScosuEvent? ev)
        {
            hasEvent.Value = ev != null;

            if (ev == null)
            {
                Eyebrow.Text = ScosuEventStrings.Label.ToUpper();
                ShowPlaceholder(FontAwesome.Solid.Flag, ScosuEventStrings.None);
                return;
            }

            Eyebrow.Text = LocalisableString.Interpolate($@"{ScosuEventStrings.Label} · {EventDisplay.StatusText(ev.Status)}").ToUpper();
            ShowContent();

            string? picture = ev.Appearance.BannerUrl ?? ev.Appearance.MenuImageUrl;
            if (!string.IsNullOrEmpty(picture))
                SetCoverBackground(EventDisplay.Picture(picture, Math.Max(ev.Appearance.MenuDim, 0.25f)));

            Body.Add(new TruncatingSpriteText
            {
                RelativeSizeAxes = Axes.X,
                Text = ev.Title,
                Font = ScosuMenuStyle.Display(24),
            });

            if (!string.IsNullOrWhiteSpace(ev.Tagline))
                Body.Add(line(ev.Tagline));

            if (ev.Objectives.Count > 0)
            {
                Body.Add(line(MenuHubStrings.EventProgress(ev.Me?.Completed ?? 0, ev.Objectives.Count)));
                Body.Add(line(goal(ev)));
            }

            Action openDetails = () => eventOverlay?.Show();
            Body.Add(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Full,
                Spacing = new Vector2(6, 4),
                Margin = new MarginPadding { Top = 4 },
                Children = new Drawable[]
                {
                    ev.Status == ScosuEventStatus.Live
                        ? new HubTileButton(MenuHubStrings.ContinueEvent, () => eventOverlay?.PlayNow(), highlighted: true)
                        : new HubTileButton(ev.Status == ScosuEventStatus.Ended ? MenuHubStrings.EventResults : MenuHubStrings.EventDetails, openDetails),
                    new HubTileButton(MenuHubStrings.Standings, () => eventOverlay?.ShowStandings()),
                },
            });

            SetAction(openDetails);
            updateCountdown();
        }

        private static Drawable line(LocalisableString text) => new TruncatingSpriteText
        {
            RelativeSizeAxes = Axes.X,
            Text = text,
            Font = ScosuMenuStyle.Body(12),
            Colour = ScosuMenuStyle.TEXT_DIM,
        };

        private static LocalisableString goal(APIScosuEvent ev)
        {
            if (ev.Me?.Objectives.Count != ev.Objectives.Count)
                return MenuHubStrings.FirstGoal(ev.Objectives[0].Label);

            int next = ev.Me.Objectives.FindIndex(p => !p.Done);
            return next < 0
                ? ScosuEventStrings.AllObjectivesDone
                : ScosuEventStrings.NextObjective(ev.Objectives[next].Label, $@"{ev.Me.Objectives[next].Text} / {ev.Objectives[next].TargetText}");
        }

        private void updateCountdown()
        {
            var ev = currentEvent.Value;
            if (ev == null || EventDisplay.CountdownTarget(ev) is not DateTimeOffset target)
            {
                SetEyebrowDetail(default);
                return;
            }

            var left = target - DateTimeOffset.Now;
            if (left <= TimeSpan.Zero)
            {
                SetEyebrowDetail(default);
                return;
            }

            LocalisableString time = left.TotalDays >= 1 ? ScosuTimeStrings.DaysHours((int)left.TotalDays, left.Hours) : ScosuTimeStrings.HoursMinutes(left.Hours, left.Minutes);
            SetEyebrowDetail(ev.Status == ScosuEventStatus.Upcoming ? MenuHubStrings.StartsIn(time) : MenuHubStrings.EndsInTime(time));
        }
    }
}
