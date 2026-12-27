// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osu.Game.Configuration;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;

namespace osu.Game.Overlays.Settings.Sections.UserInterface
{
    /// <summary>
    /// scosu: shows or hides each thing on the main menu (its first screen) except the logo and the buttons.
    /// The bottom bar and the hub's tiles have their own lists below this one.
    /// </summary>
    public partial class MenuElementsSettings : MenuVisibilitySettings
    {
        /// <summary>
        /// Everything on the main menu that can be hidden.
        /// </summary>
        public static readonly OsuSetting[] ALL =
        {
            OsuSetting.MenuTips,
            OsuSetting.ScosuMenuChatVisible,
            OsuSetting.ScosuMenuShowScoreSummary,
            OsuSetting.ScosuMenuShowEvent,
            OsuSetting.ScosuMenuShowWeeklyReport,
            OsuSetting.ScosuMenuShowBriefing,
            OsuSetting.ScosuMenuShowBanner,
            OsuSetting.ScosuMenuShowHubHint,
            OsuSetting.ScosuMenuShowBar,
            OsuSetting.ScosuMenuShowBarScore,
            OsuSetting.ScosuMenuShowBarNextRank,
            OsuSetting.ScosuMenuShowBarEvent,
            OsuSetting.ScosuMenuShowBarFriends,
            OsuSetting.ScosuMenuShowBarNowPlaying,
            OsuSetting.ScosuHubShowFriends,
            OsuSetting.ScosuHubShowScore,
            OsuSetting.ScosuHubShowEvent,
            OsuSetting.ScosuHubShowOnline,
            OsuSetting.ScosuHubShowProgress,
            OsuSetting.ScosuHubShowReport,
            OsuSetting.ScosuHubShowSmartPicks,
            OsuSetting.ScosuHubShowDailyChallenge,
            OsuSetting.ScosuHubShowTasks,
            OsuSetting.ScosuHubShowSupporter,
            OsuSetting.ScosuHubShowNews,
            OsuSetting.ScosuHubShowBestPlay,
            OsuSetting.ScosuHubShowMedals,
        };

        protected override LocalisableString Header => ScosuMenuStrings.MenuElementsHeader;

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                CreateCheckbox(ScosuMenuStrings.MenuShowScoreSummary, OsuSetting.ScosuMenuShowScoreSummary),
                CreateCheckbox(ScosuMenuStrings.MenuShowEvent, OsuSetting.ScosuMenuShowEvent),
                CreateCheckbox(ScosuMenuStrings.MenuShowWeeklyReport, OsuSetting.ScosuMenuShowWeeklyReport),
                CreateCheckbox(ScosuMenuStrings.MenuShowBriefing, OsuSetting.ScosuMenuShowBriefing),
                CreateCheckbox(ScosuMenuStrings.MenuShowBanner, OsuSetting.ScosuMenuShowBanner),
                CreateCheckbox(ScosuMenuStrings.MenuShowHubHint, OsuSetting.ScosuMenuShowHubHint),
                CreateCheckbox(ScosuMenuStrings.MenuShowChat, OsuSetting.ScosuMenuChatVisible),
                CreateCheckbox(UserInterfaceStrings.ShowMenuTips, OsuSetting.MenuTips),
                new SettingsButtonV2
                {
                    Text = ScosuMenuStrings.MenuShowEverything,
                    Action = () => setAll(true),
                },
                new SettingsButtonV2
                {
                    Text = ScosuMenuStrings.MenuHideEverything,
                    Action = () => setAll(false),
                },
            };
        }

        private void setAll(bool shown)
        {
            foreach (var setting in ALL)
                Config.SetValue(setting, shown);
        }
    }

    /// <summary>
    /// scosu: shows or hides the main menu's bottom bar and each of its pieces.
    /// </summary>
    public partial class MenuBarSettings : MenuVisibilitySettings
    {
        protected override LocalisableString Header => ScosuMenuStrings.MenuBarHeader;

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                CreateCheckbox(ScosuMenuStrings.MenuShowBar, OsuSetting.ScosuMenuShowBar),
                CreateCheckbox(ScosuMenuStrings.MenuShowBarScore, OsuSetting.ScosuMenuShowBarScore),
                CreateCheckbox(ScosuMenuStrings.MenuShowBarNextRank, OsuSetting.ScosuMenuShowBarNextRank),
                CreateCheckbox(ScosuMenuStrings.MenuShowBarEvent, OsuSetting.ScosuMenuShowBarEvent),
                CreateCheckbox(ScosuMenuStrings.MenuShowBarFriends, OsuSetting.ScosuMenuShowBarFriends),
                CreateCheckbox(ScosuMenuStrings.MenuShowBarNowPlaying, OsuSetting.ScosuMenuShowBarNowPlaying),
            };
        }
    }

    /// <summary>
    /// scosu: shows or hides each tile of the main menu's hub.
    /// </summary>
    public partial class MenuHubSettings : MenuVisibilitySettings
    {
        protected override LocalisableString Header => ScosuMenuStrings.MenuHubHeader;

        [BackgroundDependencyLoader]
        private void load()
        {
            Children = new Drawable[]
            {
                CreateCheckbox(ScosuMenuStrings.HubShowFriends, OsuSetting.ScosuHubShowFriends),
                CreateCheckbox(ScosuMenuStrings.HubShowScore, OsuSetting.ScosuHubShowScore),
                CreateCheckbox(ScosuMenuStrings.HubShowEvent, OsuSetting.ScosuHubShowEvent),
                CreateCheckbox(ScosuMenuStrings.HubShowOnline, OsuSetting.ScosuHubShowOnline),
                CreateCheckbox(ScosuMenuStrings.HubShowProgress, OsuSetting.ScosuHubShowProgress),
                CreateCheckbox(ScosuMenuStrings.HubShowReport, OsuSetting.ScosuHubShowReport),
                CreateCheckbox(ScosuMenuStrings.HubShowSmartPicks, OsuSetting.ScosuHubShowSmartPicks),
                CreateCheckbox(ScosuMenuStrings.HubShowDailyChallenge, OsuSetting.ScosuHubShowDailyChallenge),
                CreateCheckbox(ScosuMenuStrings.HubShowTasks, OsuSetting.ScosuHubShowTasks),
                CreateCheckbox(ScosuMenuStrings.HubShowSupporter, OsuSetting.ScosuHubShowSupporter),
                CreateCheckbox(ScosuMenuStrings.HubShowNews, OsuSetting.ScosuHubShowNews),
                CreateCheckbox(ScosuMenuStrings.HubShowBestPlay, OsuSetting.ScosuHubShowBestPlay),
                CreateCheckbox(ScosuMenuStrings.HubShowMedals, OsuSetting.ScosuHubShowMedals),
            };
        }
    }

    public abstract partial class MenuVisibilitySettings : SettingsSubsection
    {
        [Resolved]
        protected OsuConfigManager Config { get; private set; } = null!;

        protected SettingsItemV2 CreateCheckbox(LocalisableString caption, OsuSetting setting) => new SettingsItemV2(new FormCheckBox
        {
            Caption = caption,
            Current = Config.GetBindable<bool>(setting),
        })
        {
            Keywords = new[] { @"main menu", @"show", @"hide" },
        };
    }
}
