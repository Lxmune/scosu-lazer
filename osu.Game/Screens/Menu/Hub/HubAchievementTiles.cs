// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Globalization;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Online.API;

namespace osu.Game.Screens.Menu.Hub
{
    /// <summary>
    /// A tile showing one part of the local user's profile (see <see cref="HubProfileProvider"/>).
    /// </summary>
    public abstract partial class HubAchievementTile : HubTile
    {
        [Resolved]
        protected IAPIProvider Api { get; private set; } = null!;

        [Resolved]
        protected OsuGame? Game { get; private set; }

        protected HubProfileProvider Profile { get; }

        private readonly IconUsage icon;
        private readonly IBindable<APIState> apiState = new Bindable<APIState>();

        protected HubAchievementTile(HubProfileProvider profile, LocalisableString eyebrow, IconUsage icon)
        {
            Profile = profile;
            this.icon = icon;
            Eyebrow.Text = eyebrow.ToUpper();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            apiState.BindTo(Api.State);
            apiState.BindValueChanged(_ => Schedule(Refresh));
            BindSources();
            Refresh();
        }

        protected override void OnAccentHueChanged()
        {
            if (IsLoaded)
                Refresh();
        }

        /// <summary>
        /// Calls <see cref="Refresh"/> whenever what the tile shows changes.
        /// </summary>
        protected abstract void BindSources();

        protected void Refresh()
        {
            if (!ShouldShow())
            {
                ShowPlaceholder(icon, placeholderText());
                return;
            }

            ShowContent();
            Display();
        }

        protected abstract bool ShouldShow();

        /// <summary>
        /// What the tile says when there is nothing to show: the empty state once the profile is in, or why it isn't.
        /// </summary>
        protected abstract LocalisableString EmptyText { get; }

        private LocalisableString placeholderText()
        {
            if (!Api.IsLoggedIn)
                return MenuHubStrings.LogInForProfile;

            return Profile.User.Value != null ? EmptyText : MenuHubStrings.ProfileUnavailable;
        }

        protected abstract void Display();
    }

    /// <summary>
    /// The user's best play: its beatmap's cover behind, the title and difficulty, its score (or pp), accuracy and mods. Opens the beatmap.
    /// </summary>
    public partial class HubBestTile : HubAchievementTile
    {
        public HubBestTile(HubProfileProvider profile)
            : base(profile, MenuHubStrings.BestPlay, FontAwesome.Solid.Trophy)
        {
        }

        protected override void BindSources()
        {
            Profile.User.BindValueChanged(_ => Refresh());
            Profile.Best.BindValueChanged(_ => Refresh());
        }

        protected override bool ShouldShow() => Profile.Best.Value?.Count > 0;

        protected override LocalisableString EmptyText => MenuHubStrings.NoBest;

        protected override void Display()
        {
            var score = Profile.Best.Value![0];
            var set = score.Beatmap?.BeatmapSet;

            if (set != null)
            {
                SetCoverBackground(new UpdateableOnlineBeatmapSetCover(timeBeforeLoad: 0, timeBeforeUnload: 600_000)
                {
                    RelativeSizeAxes = Axes.Both,
                    OnlineInfo = set,
                });
            }

            Body.Add(new TruncatingSpriteText
            {
                RelativeSizeAxes = Axes.X,
                Text = set != null ? new RomanisableString(set.TitleUnicode, set.Title) : $@"#{score.BeatmapID}",
                Font = ScosuMenuStyle.Display(22),
            });
            Body.Add(new TruncatingSpriteText
            {
                RelativeSizeAxes = Axes.X,
                Text = score.Beatmap?.DifficultyName ?? string.Empty,
                Font = ScosuMenuStyle.Body(13, FontWeight.SemiBold),
                Colour = ScosuMenuStyle.TEXT_DIM,
            });

            string value = !Api.Endpoints.RanksByStableScore && score.PP is double pp && pp > 0 ? $@"{pp:N0}pp" : score.TotalScore.ToString(@"N0");
            string mods = score.Mods.Length > 0 ? @" · " + string.Join(@",", score.Mods.Select(m => m.Acronym)) : string.Empty;

            Body.Add(new TruncatingSpriteText
            {
                RelativeSizeAxes = Axes.X,
                Text = $@"{value} · {score.Accuracy * 100:0.00}%{mods}",
                Font = ScosuMenuStyle.Body(15, FontWeight.Bold),
                Colour = ScosuMenuStyle.VIOLET,
            });

            SetFoot(FontAwesome.Solid.Trophy, MenuHubStrings.OpenBeatmap);
            SetAction(() => Game?.ShowBeatmap(score.BeatmapID));
        }
    }

    /// <summary>
    /// How many medals the user has, and when they got the latest. Opens their profile.
    /// </summary>
    public partial class HubMedalsTile : HubAchievementTile
    {
        public HubMedalsTile(HubProfileProvider profile)
            : base(profile, MenuHubStrings.Medals, FontAwesome.Solid.Award)
        {
        }

        protected override void BindSources() => Profile.User.BindValueChanged(_ => Refresh());

        protected override bool ShouldShow() => Profile.User.Value?.Achievements?.Length > 0;

        protected override LocalisableString EmptyText => MenuHubStrings.NoMedals;

        protected override void Display()
        {
            var achievements = Profile.User.Value!.Achievements!;

            Body.Add(new OsuSpriteText
            {
                Text = achievements.Length.ToString(@"N0"),
                Font = ScosuMenuStyle.Display(34),
            });
            Body.Add(new OsuSpriteText
            {
                Text = MenuHubStrings.MedalsCount,
                Font = ScosuMenuStyle.Body(12),
                Colour = ScosuMenuStyle.TEXT_DIM,
            });

            var latest = achievements.Max(a => a.AchievedAt);
            SetFoot(FontAwesome.Solid.Award, MenuHubStrings.LatestMedal(latest.ToLocalTime().ToString(@"d MMM yyyy", CultureInfo.CurrentCulture)));
            SetAction(() => Game?.ShowUser(Api.LocalUser.Value));
        }
    }
}
