// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using osu.Framework;
using osu.Framework.Bindables;
using osu.Framework.Configuration;
using osu.Framework.Configuration.Tracking;
using osu.Framework.Extensions;
using osu.Framework.Extensions.LocalisationExtensions;
using osu.Framework.Localisation;
using osu.Framework.Platform;
using osu.Game.Beatmaps.Drawables.Cards;
using osu.Game.Database;
using osu.Game.Input;
using osu.Game.Input.Bindings;
using osu.Game.Localisation;
using osu.Game.Online.Leaderboards;
using osu.Game.Overlays;
using osu.Game.Overlays.Dashboard.Friends;
using osu.Game.Overlays.Mods.Input;
using osu.Game.Rulesets.Scoring;
using osu.Game.Screens.Edit.Compose.Components;
using osu.Game.Screens.OnlinePlay.Lounge.Components;
using osu.Game.Screens.Select;
using osu.Game.Screens.Select.Filter;
using osu.Game.Skinning;
using osu.Game.Users;

namespace osu.Game.Configuration
{
    public class OsuConfigManager : IniConfigManager<OsuSetting>, IGameplaySettings
    {
        public OsuConfigManager(Storage storage)
            : base(storage)
        {
        }

        protected override void PerformLoad()
        {
            base.PerformLoad();

            // scosu: the score display mode isn't a setting here, so a "Classic" saved before it was removed doesn't stay.
            SetValue(OsuSetting.ScoreDisplayMode, ScoringMode.Standardised);

            // scosu: there is no "appear offline", so an offline status saved before it was removed doesn't stay.
            if (Get<UserStatus>(OsuSetting.UserOnlineStatus) == UserStatus.Offline)
                SetValue(OsuSetting.UserOnlineStatus, UserStatus.Online);
        }

        protected override void InitialiseDefaults()
        {
            // UI/selection defaults
            SetDefault(OsuSetting.Ruleset, string.Empty);
            SetDefault(OsuSetting.Skin, SkinInfo.ARGON_SKIN.ToString());

            // scosu: the server's leaderboard first (saved choices are kept).
            SetDefault(OsuSetting.BeatmapDetailTab, BeatmapDetailTab.Global);
            SetDefault(OsuSetting.BeatmapLeaderboardSortMode, LeaderboardSortMode.Score);
            SetDefault(OsuSetting.BeatmapDetailModsFilter, false);

            SetDefault(OsuSetting.ShowConvertedBeatmaps, true);
            SetDefault(OsuSetting.DisplayStarsMinimum, 0.0, 0, 10, 0.1);
            SetDefault(OsuSetting.DisplayStarsMaximum, 10.1, 0, 10.1, 0.1);

            SetDefault(OsuSetting.SongSelectGroupMode, GroupMode.None);
            // scosu: newest beatmaps first (saved choices are kept).
            SetDefault(OsuSetting.SongSelectSortingMode, SortMode.DateAdded);
            SetDefault(OsuSetting.SongSelectCollectionFilter, string.Empty);
            SetDefault(OsuSetting.ScosuRelaxLeaderboards, string.Empty);

            SetDefault(OsuSetting.RandomSelectAlgorithm, RandomSelectAlgorithm.RandomPermutation);
            SetDefault(OsuSetting.ModSelectHotkeyStyle, ModSelectHotkeyStyle.Sequential);
            // scosu: mod hotkeys work as soon as mod select opens (the search box would take the keys).
            SetDefault(OsuSetting.ModSelectTextSearchStartsActive, false);

            SetDefault(OsuSetting.ChatDisplayHeight, ChatOverlay.DEFAULT_HEIGHT, 0.2f, 1f, 0.01f);

            SetDefault(OsuSetting.BeatmapListingCardSize, BeatmapCardSize.Normal);
            SetDefault(OsuSetting.BeatmapListingFeaturedArtistFilter, true);

            SetDefault(OsuSetting.ProfileCoverExpanded, true);

            SetDefault(OsuSetting.ToolbarClockDisplayMode, ToolbarClockDisplayMode.Full);

            SetDefault(OsuSetting.SongSelectBackgroundBlur, false);
            SetDefault(OsuSetting.AccentHue, Screens.Menu.ScosuMenuStyle.DEFAULT_HUE, 0, 360);

            // Online settings
            SetDefault(OsuSetting.ScosuUsername, string.Empty);
            SetDefault(OsuSetting.ScosuToken, string.Empty);
            SetDefault(OsuSetting.ScosuTokenServer, string.Empty);
            SetDefault(OsuSetting.ScosuDeviceId, string.Empty);

            SetDefault(OsuSetting.AutomaticallyDownloadMissingBeatmaps, true);

            SetDefault(OsuSetting.SavePassword, true).ValueChanged += enabled =>
            {
                if (enabled.NewValue)
                    SetValue(OsuSetting.SaveUsername, true);
                else
                    GetBindable<string>(OsuSetting.ScosuToken).SetDefault();
            };

            SetDefault(OsuSetting.SaveUsername, true).ValueChanged += enabled =>
            {
                if (!enabled.NewValue)
                {
                    GetBindable<string>(OsuSetting.ScosuUsername).SetDefault();
                    SetValue(OsuSetting.SavePassword, false);
                }
            };

            SetDefault(OsuSetting.ExternalLinkWarning, true);
            SetDefault(OsuSetting.PreferNoVideo, false);

            SetDefault(OsuSetting.ShowOnlineExplicitContent, false);

            SetDefault(OsuSetting.NotifyOnUsernameMentioned, true);
            SetDefault(OsuSetting.NotifyOnPrivateMessage, true);
            SetDefault(OsuSetting.NotifyOnFriendPresenceChange, true);

            // Audio
            SetDefault(OsuSetting.VolumeInactive, 0.25, 0, 1, 0.01);

            SetDefault(OsuSetting.HitsoundVolume, 0.6, 0, 1, 0.01);

            SetDefault(OsuSetting.MenuVoice, true);
            SetDefault(OsuSetting.MenuMusic, true);
            SetDefault(OsuSetting.MenuTips, true);

            SetDefault(OsuSetting.AudioOffset, 0, -500.0, 500.0, 1);

            SetDefault(OsuSetting.AutomaticallyAdjustBeatmapOffset, false);

            // Input
            SetDefault(OsuSetting.MenuCursorSize, 1.0f, 0.5f, 2f, 0.01f);
            SetDefault(OsuSetting.GameplayCursorSize, 1.0f, 0.1f, 2f, 0.01f);
            SetDefault(OsuSetting.GameplayCursorDuringTouch, false);
            SetDefault(OsuSetting.AutoCursorSize, false);

            SetDefault(OsuSetting.MouseDisableButtons, false);
            SetDefault(OsuSetting.MouseDisableWheel, false);
            SetDefault(OsuSetting.ConfineMouseMode, OsuConfineMouseMode.DuringGameplay);

            SetDefault(OsuSetting.TouchDisableGameplayTaps, false);

            // Graphics
            SetDefault(OsuSetting.ShowFpsDisplay, false);

            SetDefault(OsuSetting.ShowStoryboard, true);
            SetDefault(OsuSetting.BeatmapSkins, true);
            SetDefault(OsuSetting.BeatmapColours, true);
            SetDefault(OsuSetting.BeatmapHitsounds, true);

            SetDefault(OsuSetting.CursorRotation, true);

#pragma warning disable CS0612 // Type or member is obsolete (setting default value to avoid risk of any future crashes)
            SetDefault(OsuSetting.MenuParallax, true);
#pragma warning restore CS0612 // Type or member is obsolete
            SetDefault(OsuSetting.MenuParallaxScale, 1.0f, 0.0f, 2.0f, 0.1f);

            // See https://stackoverflow.com/a/63307411 for default sourcing.
            SetDefault(OsuSetting.Prefer24HourTime, !CultureInfoHelper.SystemCulture.DateTimeFormat.ShortTimePattern.Contains(@"tt"));

            // Gameplay
            SetDefault(OsuSetting.PositionalHitsoundsLevel, 0.2f, 0, 1, 0.01f);
            SetDefault(OsuSetting.DimLevel, 0.7, 0, 1, 0.01);
            SetDefault(OsuSetting.BlurLevel, 0, 0, 1, 0.01);
            SetDefault(OsuSetting.LightenDuringBreaks, true);

            SetDefault(OsuSetting.HitLighting, true);
            SetDefault(OsuSetting.StarFountains, true);

            SetDefault(OsuSetting.HUDVisibilityMode, HUDVisibilityMode.Always);
            SetDefault(OsuSetting.ShowHealthDisplayWhenCantFail, true);
            SetDefault(OsuSetting.FadePlayfieldWhenHealthLow, true);
            // scosu: the key overlay is shown unless turned off.
            SetDefault(OsuSetting.KeyOverlay, true);
            SetDefault(OsuSetting.ReplaySettingsOverlay, true);
            SetDefault(OsuSetting.ReplayPlaybackControlsExpanded, true);
            SetDefault(OsuSetting.GameplayLeaderboard, true);
            SetDefault(OsuSetting.AlwaysPlayFirstComboBreak, true);

            SetDefault(OsuSetting.FloatingComments, false);

            SetDefault(OsuSetting.ScoreDisplayMode, ScoringMode.Standardised);

            SetDefault(OsuSetting.IncreaseFirstObjectVisibility, true);
            SetDefault(OsuSetting.GameplayDisableWinKey, true);
            SetDefault(OsuSetting.OpenChatWhilePlaying, true);

            // Update
            SetDefault(OsuSetting.ReleaseStream, ReleaseStream.Lazer);

            SetDefault(OsuSetting.Version, string.Empty);

            SetDefault(OsuSetting.ShowScosuFirstRunSetup, true);
            SetDefault(OsuSetting.ScosuSeenWeeklyReport, string.Empty);
            SetDefault(OsuSetting.ScosuConfirmRetryQuit, true);
            SetDefault(OsuSetting.LazerImportMode, LazerImportMode.Ask);
            SetDefault(OsuSetting.LazerImportContent, LazerImportContent.All);
            SetDefault(OsuSetting.LazerImportPath, string.Empty);
            SetDefault(OsuSetting.LazerImportSeenMaps, 0);
            SetDefault(OsuSetting.ScosuMenuChatVisible, true);
            SetDefault(OsuSetting.ScosuMenuChatCollapsed, false);
            SetDefault(OsuSetting.ScosuMenuChatWidth, 360f, Screens.Menu.MenuChatCard.MIN_WIDTH, Screens.Menu.MenuChatCard.MAX_WIDTH, 1f);
            SetDefault(OsuSetting.ScosuMenuChatHeight, 240f, Screens.Menu.MenuChatCard.MIN_HEIGHT, Screens.Menu.MenuChatCard.MAX_HEIGHT, 1f);
            SetDefault(OsuSetting.ScosuMenuChatOpacity, 0.82f, 0.35f, 1f, 0.01f);
            SetDefault(OsuSetting.ScosuMenuChatFontSize, 12.5f, 10.5f, 16f, 0.5f);
            SetDefault(OsuSetting.ScosuMenuChatShowTimestamps, false);
            SetDefault(OsuSetting.ScosuMenuChatCompactLayout, true);
            SetDefault(OsuSetting.ScosuMenuChatShowChannelBar, true);
            SetDefault(OsuSetting.ScosuMenuChatShowQuickCommands, false);
            SetDefault(OsuSetting.ScosuMenuChatHiddenChannels, string.Empty);
            SetDefault(OsuSetting.ScosuMenuChatPinnedChannel, Screens.Menu.MenuChatCard.CHANNEL_NAME);

            // scosu: what the main menu shows (see MenuElementsSettings).
            SetDefault(OsuSetting.ScosuMenuShowScoreSummary, true);
            SetDefault(OsuSetting.ScosuMenuShowEvent, true);
            SetDefault(OsuSetting.ScosuMenuShowWeeklyReport, true);
            SetDefault(OsuSetting.ScosuMenuShowBriefing, true);
            SetDefault(OsuSetting.ScosuMenuShowBanner, true);
            SetDefault(OsuSetting.ScosuMenuShowHubHint, true);
            SetDefault(OsuSetting.ScosuMenuShowBar, true);
            SetDefault(OsuSetting.ScosuMenuShowBarScore, true);
            SetDefault(OsuSetting.ScosuMenuShowBarNextRank, true);
            SetDefault(OsuSetting.ScosuMenuShowBarEvent, true);
            SetDefault(OsuSetting.ScosuMenuShowBarFriends, true);
            SetDefault(OsuSetting.ScosuMenuShowBarNowPlaying, true);
            SetDefault(OsuSetting.ScosuHubShowFriends, true);
            SetDefault(OsuSetting.ScosuHubShowScore, true);
            SetDefault(OsuSetting.ScosuHubShowEvent, true);
            SetDefault(OsuSetting.ScosuHubShowOnline, true);
            SetDefault(OsuSetting.ScosuHubShowProgress, true);
            SetDefault(OsuSetting.ScosuHubShowReport, true);
            SetDefault(OsuSetting.ScosuHubShowSmartPicks, true);
            SetDefault(OsuSetting.ScosuHubShowDailyChallenge, true);
            SetDefault(OsuSetting.ScosuHubShowTasks, true);
            SetDefault(OsuSetting.ScosuHubShowSupporter, true);
            SetDefault(OsuSetting.ScosuHubShowNews, true);
            SetDefault(OsuSetting.ScosuHubShowBestPlay, true);
            SetDefault(OsuSetting.ScosuHubShowMedals, true);

            SetDefault(OsuSetting.CollectionSkipResults, false);
            SetDefault(OsuSetting.CollectionNextDelay, 5, 0, 30);
            SetDefault(OsuSetting.ShowMobileDisclaimer, RuntimeInfo.IsMobile);

            SetDefault(OsuSetting.ScreenshotFormat, ScreenshotFormat.Jpg);
            SetDefault(OsuSetting.ScreenshotCaptureMenuCursor, false);

            SetDefault(OsuSetting.Scaling, ScalingMode.Off);
            SetDefault(OsuSetting.SafeAreaConsiderations, true);
            SetDefault(OsuSetting.ScalingBackgroundDim, 0.9f, 0.5f, 1f, 0.01f);

            SetDefault(OsuSetting.ScalingSizeX, 0.8f, 0.2f, 1f, 0.01f);
            SetDefault(OsuSetting.ScalingSizeY, 0.8f, 0.2f, 1f, 0.01f);

            SetDefault(OsuSetting.ScalingPositionX, 0.5f, 0f, 1f, 0.01f);
            SetDefault(OsuSetting.ScalingPositionY, 0.5f, 0f, 1f, 0.01f);

            if (RuntimeInfo.IsMobile)
                SetDefault(OsuSetting.UIScale, 1f, 0.8f, 1.1f, 0.01f);
            else
                SetDefault(OsuSetting.UIScale, 1f, 0.8f, 1.6f, 0.01f);

            SetDefault(OsuSetting.UIHoldActivationDelay, 200.0, 0.0, 500.0, 50.0);

            SetDefault(OsuSetting.IntroSequence, IntroSequence.Triangles);

            SetDefault(OsuSetting.MenuBackgroundSource, BackgroundSource.Skin);
            SetDefault(OsuSetting.SeasonalBackgroundMode, SeasonalBackgroundMode.Sometimes);

            SetDefault(OsuSetting.DiscordRichPresence, DiscordRichPresenceMode.Full);

            SetDefault(OsuSetting.EditorDim, 0.25f, 0f, 1f, 0.25f);
            SetDefault(OsuSetting.EditorWaveformOpacity, 0.25f, 0f, 1f, 0.25f);
            SetDefault(OsuSetting.EditorShowHitMarkers, true);
            SetDefault(OsuSetting.EditorAutoSeekOnPlacement, true);
            SetDefault(OsuSetting.EditorLimitedDistanceSnap, false);
            SetDefault(OsuSetting.EditorShowSpeedChanges, false);
            SetDefault(OsuSetting.EditorScaleOrigin, EditorOrigin.GridCentre);
            SetDefault(OsuSetting.EditorRotationOrigin, EditorOrigin.GridCentre);
            SetDefault(OsuSetting.EditorAdjustExistingObjectsOnTimingChanges, true);

            SetDefault(OsuSetting.HideCountryFlags, false);

            SetDefault(OsuSetting.MultiplayerRoomFilter, RoomPermissionsFilter.All);
            SetDefault(OsuSetting.MultiplayerShowInProgressFilter, true);
            SetDefault(OsuSetting.MultiplayerShowFullFilter, false);

            SetDefault(OsuSetting.LastProcessedMetadataId, -1);

            SetDefault(OsuSetting.ComboColourNormalisationAmount, 0.2f, 0f, 1f, 0.01f);
            SetDefault(OsuSetting.UserOnlineStatus, UserStatus.Online);

            SetDefault(OsuSetting.EditorTimelineShowTimingChanges, true);
            SetDefault(OsuSetting.EditorTimelineShowBreaks, true);
            SetDefault(OsuSetting.EditorTimelineShowTicks, true);

            SetDefault(OsuSetting.EditorContractSidebars, false);

            SetDefault(OsuSetting.AlwaysShowHoldForMenuButton, false);
            SetDefault(OsuSetting.AlwaysRequireHoldingForPause, false);
            SetDefault(OsuSetting.EditorShowStoryboard, true);

            SetDefault(OsuSetting.EditorSubmissionNotifyOnDiscussionReplies, true);
            SetDefault(OsuSetting.EditorSubmissionLoadInBrowserAfterSubmission, true);

            SetDefault(OsuSetting.WasSupporter, false);

            // intentionally uses `DateTime?` and not `DateTimeOffset?` because the latter fails due to `DateTimeOffset` not implementing `IConvertible`
            SetDefault(OsuSetting.LastOnlineTagsPopulation, (DateTime?)null);

            SetDefault(OsuSetting.DashboardSortMode, UserSortCriteria.LastVisit);
            SetDefault(OsuSetting.DashboardDisplayStyle, OverlayPanelDisplayStyle.Card);

            SetDefault(OsuSetting.PMFriendsOnly, false);

            SetDefault(OsuSetting.UseResultsV2, false);

            SetDefault(OsuSetting.CustomServerUrl, string.Empty);
        }

        protected override bool CheckLookupContainsPrivateInformation(OsuSetting lookup)
        {
            switch (lookup)
            {
                case OsuSetting.ScosuToken:
                case OsuSetting.ScosuDeviceId:
                    return true;
            }

            return false;
        }

        public override TrackedSettings CreateTrackedSettings()
        {
            return new TrackedSettings
            {
                new TrackedSetting<bool>(OsuSetting.ShowFpsDisplay, state => new SettingDescription(
                    rawValue: state,
                    name: GlobalActionKeyBindingStrings.ToggleFPSCounter,
                    value: state ? CommonStrings.Enabled.ToLower() : CommonStrings.Disabled.ToLower(),
                    shortcut: LookupKeyBindings(GlobalAction.ToggleFPSDisplay))
                ),
                new TrackedSetting<bool>(OsuSetting.MouseDisableButtons, disabledState => new SettingDescription(
                    rawValue: !disabledState,
                    name: GlobalActionKeyBindingStrings.ToggleGameplayMouseButtons,
                    value: disabledState ? CommonStrings.Disabled.ToLower() : CommonStrings.Enabled.ToLower(),
                    shortcut: LookupKeyBindings(GlobalAction.ToggleGameplayMouseButtons))
                ),
                new TrackedSetting<bool>(OsuSetting.GameplayLeaderboard, state => new SettingDescription(
                    rawValue: state,
                    name: GlobalActionKeyBindingStrings.ToggleInGameLeaderboard,
                    value: state ? CommonStrings.Enabled.ToLower() : CommonStrings.Disabled.ToLower(),
                    shortcut: LookupKeyBindings(GlobalAction.ToggleInGameLeaderboard))
                ),
                new TrackedSetting<HUDVisibilityMode>(OsuSetting.HUDVisibilityMode, visibilityMode => new SettingDescription(
                    rawValue: visibilityMode,
                    name: GameplaySettingsStrings.HUDVisibilityMode,
                    value: visibilityMode.GetLocalisableDescription(),
                    shortcut: new TranslatableString(@"_", @"{0}: {1} {2}: {3}",
                        GlobalActionKeyBindingStrings.ToggleInGameInterface,
                        LookupKeyBindings(GlobalAction.ToggleInGameInterface),
                        GlobalActionKeyBindingStrings.HoldForHUD,
                        LookupKeyBindings(GlobalAction.HoldForHUD)))
                ),
                new TrackedSetting<ScalingMode>(OsuSetting.Scaling, scalingMode => new SettingDescription(
                        rawValue: scalingMode,
                        name: GraphicsSettingsStrings.ScreenScaling,
                        value: scalingMode.GetLocalisableDescription()
                    )
                ),
                new TrackedSetting<string>(OsuSetting.Skin, skin =>
                {
                    string skinName = string.Empty;

                    if (Guid.TryParse(skin, out var id))
                        skinName = LookupSkinName(id);

                    return new SettingDescription(
                        rawValue: skinName,
                        name: SkinSettingsStrings.SkinSectionHeader,
                        value: skinName,
                        shortcut: new TranslatableString(@"_", @"{0}: {1}",
                            GlobalActionKeyBindingStrings.RandomSkin,
                            LookupKeyBindings(GlobalAction.RandomSkin))
                    );
                }),
                new TrackedSetting<float>(OsuSetting.UIScale, scale => new SettingDescription(
                        rawValue: scale,
                        name: GraphicsSettingsStrings.UIScaling,
                        value: $"{scale:N2}x"
                        // TODO: implement lookup for framework platform key bindings
                    )
                ),
            };
        }

        public Func<Guid, string> LookupSkinName { private get; set; } = _ => @"unknown";
        public Func<GlobalAction, LocalisableString> LookupKeyBindings { private get; set; } = _ => @"unknown";

        IBindable<float> IGameplaySettings.ComboColourNormalisationAmount => GetOriginalBindable<float>(OsuSetting.ComboColourNormalisationAmount);
        IBindable<float> IGameplaySettings.PositionalHitsoundsLevel => GetOriginalBindable<float>(OsuSetting.PositionalHitsoundsLevel);
    }

    // IMPORTANT: These are used in user configuration files.
    // The naming of these keys should not be changed once they are deployed in a release, unless migration logic is also added.
    public enum OsuSetting
    {
        Ruleset,
        /// <summary>
        /// Not osu!'s <c>Token</c>: scosu can share its game.ini with osu!lazer, and osu!'s login
        /// must never be sent to a scosu server (or the other way round).
        /// </summary>
        ScosuToken,
        MenuCursorSize,
        GameplayCursorSize,
        AutoCursorSize,
        GameplayCursorDuringTouch,
        DimLevel,
        BlurLevel,
        EditorDim,
        LightenDuringBreaks,
        ShowStoryboard,
        KeyOverlay,
        GameplayLeaderboard,
        PositionalHitsoundsLevel,
        AlwaysPlayFirstComboBreak,
        FloatingComments,
        HUDVisibilityMode,

        ShowHealthDisplayWhenCantFail,
        FadePlayfieldWhenHealthLow,

        /// <summary>
        /// Disables mouse buttons clicks during gameplay.
        /// </summary>
        MouseDisableButtons,
        MouseDisableWheel,
        ConfineMouseMode,

        /// <summary>
        /// Globally applied audio offset.
        /// This is added to the audio track's current time. Higher values will cause gameplay to occur earlier, relative to the audio track.
        /// </summary>
        AudioOffset,

        VolumeInactive,
        MenuMusic,
        MenuVoice,
        MenuTips,
        CursorRotation,

        [Obsolete]
        MenuParallax, // todo: can be removed 20270101

        MenuParallaxScale,
        Prefer24HourTime,
        BeatmapDetailTab,
        BeatmapLeaderboardSortMode,
        BeatmapDetailModsFilter,
        /// <summary>
        /// Not osu!'s <c>Username</c>, for the same reason as <see cref="ScosuToken"/>.
        /// </summary>
        ScosuUsername,
        ReleaseStream,
        SavePassword,
        SaveUsername,
        DisplayStarsMinimum,
        DisplayStarsMaximum,
        SongSelectGroupMode,
        SongSelectSortingMode,
        SongSelectCollectionFilter,
        RandomSelectAlgorithm,
        ModSelectHotkeyStyle,
        ShowFpsDisplay,
        ChatDisplayHeight,
        BeatmapListingCardSize,
        ToolbarClockDisplayMode,
        SongSelectBackgroundBlur,
        Version,

        /// <summary>
        /// Not osu!'s <c>ShowFirstRunSetup</c>: scosu can share its storage (and game.ini) with osu!lazer,
        /// where that one is already off, and scosu's setup should still show once.
        /// </summary>
        ShowScosuFirstRunSetup,

        /// <summary>
        /// The API URL <see cref="ScosuToken"/> was issued by, so a token is never sent to another server.
        /// </summary>
        ScosuTokenServer,

        /// <summary>
        /// A random id this installation made for itself (see <see cref="Online.API.OAuth.IsValidDeviceId"/>), sent with logins so the server can link accounts played from one install.
        /// </summary>
        ScosuDeviceId,

        /// <summary>
        /// The newest weekly report (its week's Monday, <c>yyyy-MM-dd</c>) the main menu's card was shown for or dismissed.
        /// </summary>
        ScosuSeenWeeklyReport,

        /// <summary>
        /// scosu: after a minute of play, retrying or quitting (pause and fail menus, quick retry and quick exit) needs a second press.
        /// </summary>
        ScosuConfirmRetryQuit,

        /// <summary>
        /// What to do at startup when osu!lazer has new maps.
        /// </summary>
        LazerImportMode,

        /// <summary>
        /// What was last chosen to be imported from osu!lazer.
        /// </summary>
        LazerImportContent,

        /// <summary>
        /// The folder of osu!lazer's library, if it was chosen rather than found.
        /// </summary>
        LazerImportPath,

        /// <summary>
        /// The number of new maps in osu!lazer the player has been told about. They are only asked again once there are more.
        /// </summary>
        LazerImportSeenMaps,
        ScosuMenuChatVisible,
        ScosuMenuChatCollapsed,
        ScosuMenuChatWidth,
        ScosuMenuChatHeight,
        ScosuMenuChatOpacity,
        ScosuMenuChatFontSize,
        ScosuMenuChatShowTimestamps,
        ScosuMenuChatCompactLayout,
        ScosuMenuChatShowChannelBar,
        ScosuMenuChatShowQuickCommands,
        ScosuMenuChatPinnedChannel,
        ScosuMenuChatHiddenChannels,
        ScosuMenuShowScoreSummary,
        ScosuMenuShowEvent,
        ScosuMenuShowWeeklyReport,
        ScosuMenuShowBriefing,
        ScosuMenuShowBanner,
        ScosuMenuShowHubHint,
        ScosuMenuShowBar,
        ScosuMenuShowBarScore,
        ScosuMenuShowBarNextRank,
        ScosuMenuShowBarEvent,
        ScosuMenuShowBarFriends,
        ScosuMenuShowBarNowPlaying,
        ScosuHubShowFriends,
        ScosuHubShowScore,
        ScosuHubShowEvent,
        ScosuHubShowOnline,
        ScosuHubShowProgress,
        ScosuHubShowReport,
        ScosuHubShowSmartPicks,
        ScosuHubShowDailyChallenge,
        ScosuHubShowTasks,
        ScosuHubShowSupporter,
        ScosuHubShowNews,
        ScosuHubShowBestPlay,
        ScosuHubShowMedals,
        CollectionSkipResults,
        CollectionNextDelay,

        ShowConvertedBeatmaps,
        Skin,
        ScreenshotFormat,
        ScreenshotCaptureMenuCursor,
        BeatmapSkins,
        BeatmapColours,
        BeatmapHitsounds,
        IncreaseFirstObjectVisibility,
        ScoreDisplayMode,
        ExternalLinkWarning,
        PreferNoVideo,
        Scaling,
        ScalingPositionX,
        ScalingPositionY,
        ScalingSizeX,
        ScalingSizeY,
        ScalingBackgroundDim,
        UIScale,
        IntroSequence,
        NotifyOnUsernameMentioned,
        NotifyOnPrivateMessage,
        NotifyOnFriendPresenceChange,
        UIHoldActivationDelay,
        HitLighting,
        StarFountains,
        MenuBackgroundSource,
        GameplayDisableWinKey,
        SeasonalBackgroundMode,
        EditorWaveformOpacity,
        EditorShowHitMarkers,
        EditorAutoSeekOnPlacement,
        DiscordRichPresence,

        ShowOnlineExplicitContent,
        LastProcessedMetadataId,
        SafeAreaConsiderations,
        ComboColourNormalisationAmount,
        ProfileCoverExpanded,
        EditorLimitedDistanceSnap,
        ReplaySettingsOverlay,
        ReplayPlaybackControlsExpanded,
        AutomaticallyDownloadMissingBeatmaps,
        EditorShowSpeedChanges,
        TouchDisableGameplayTaps,
        ModSelectTextSearchStartsActive,

        /// <summary>
        /// The status for the current user to broadcast to other players.
        /// </summary>
        UserOnlineStatus,

        MultiplayerRoomFilter,
        HideCountryFlags,
        EditorTimelineShowTimingChanges,
        EditorTimelineShowTicks,
        AlwaysShowHoldForMenuButton,
        EditorContractSidebars,
        EditorScaleOrigin,
        EditorRotationOrigin,
        EditorTimelineShowBreaks,
        EditorAdjustExistingObjectsOnTimingChanges,
        AlwaysRequireHoldingForPause,
        MultiplayerShowInProgressFilter,
        MultiplayerShowFullFilter,
        BeatmapListingFeaturedArtistFilter,
        ShowMobileDisclaimer,
        EditorShowStoryboard,
        EditorSubmissionNotifyOnDiscussionReplies,
        EditorSubmissionLoadInBrowserAfterSubmission,

        /// <summary>
        /// Cached state of whether local user is a supporter.
        /// Used to allow early checks (ie for startup samples) to be in the correct state, even if the API authentication process has not completed.
        /// </summary>
        WasSupporter,

        LastOnlineTagsPopulation,

        AutomaticallyAdjustBeatmapOffset,

        DashboardSortMode,
        DashboardDisplayStyle,

        /// <summary>
        /// Blocks private messages, multiplayer room invites, and duel requests from people not on the user's friends list.
        /// </summary>
        PMFriendsOnly,
        HitsoundVolume,

        /// <summary>
        /// Whether to use the new results screen game-wide.
        /// </summary>
        UseResultsV2,

        /// <summary>
        /// The HTTPS address of the server to connect to. Empty for the scosu server (see <see cref="Online.ProductionEndpointConfiguration.DEFAULT_SERVER_URL"/>).
        /// </summary>
        CustomServerUrl,

        /// <summary>
        /// scosu: the Relax or Autopilot leaderboard last chosen in song select, per ruleset (see <see cref="Rulesets.RelaxLeaderboardMemory"/>),
        /// restored when the game starts and when switching back to that ruleset.
        /// </summary>
        ScosuRelaxLeaderboards,

        /// <summary>
        /// scosu: client UI accent colour hue in degrees (0..360, default 256 for scosu violet).
        /// </summary>
        AccentHue,

        /// <summary>
        /// scosu: whether the chat key opens the chat during multiplayer gameplay, when the ruleset doesn't use that key.
        /// </summary>
        OpenChatWhilePlaying,
    }
}
