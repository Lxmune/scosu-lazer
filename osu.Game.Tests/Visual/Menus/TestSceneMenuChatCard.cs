// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Chat;
using osu.Game.Screens.Menu;
using osuTK;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestSceneMenuChatCard : OsuTestScene
    {
        [Cached]
        private ChannelManager channelManager { get; set; } = new ChannelManager(new DummyAPIAccess());

        private MenuChatCard card = null!;
        private Channel general = null!;
        private Channel announcements = null!;
        private Channel pm = null!;

        [Resolved]
        private OsuConfigManager config { get; set; } = null!;

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("reset config", () =>
            {
                config.SetValue(OsuSetting.ScosuMenuChatVisible, true);
                config.SetValue(OsuSetting.ScosuMenuChatCollapsed, false);
                config.SetValue(OsuSetting.ScosuMenuChatWidth, 360f);
                config.SetValue(OsuSetting.ScosuMenuChatHeight, 240f);
                config.SetValue(OsuSetting.ScosuMenuChatOpacity, 0.82f);
                config.SetValue(OsuSetting.ScosuMenuChatFontSize, 12.5f);
                config.SetValue(OsuSetting.ScosuMenuChatShowTimestamps, false);
                config.SetValue(OsuSetting.ScosuMenuChatCompactLayout, true);
                config.SetValue(OsuSetting.ScosuMenuChatShowChannelBar, true);
                config.SetValue(OsuSetting.ScosuMenuChatShowQuickCommands, false);
                config.SetValue(OsuSetting.ScosuMenuChatPinnedChannel, MenuChatCard.CHANNEL_NAME);
            });

            AddStep("create channels and card", () =>
            {
                foreach (var existing in channelManager.JoinedChannels.ToList())
                    channelManager.LeaveChannel(existing);

                general = new Channel
                {
                    Id = 1,
                    Name = @"#general",
                    Topic = @"General scosu chat",
                    Type = ChannelType.Public,
                    ActiveUserCount = 14,
                };
                general.AddNewMessages(
                    new Message(1)
                    {
                        Sender = new APIUser { Id = 2, Username = @"alice", ProfileHue = 190 },
                        Content = @"anyone up for a multi?",
                        Timestamp = DateTimeOffset.UtcNow.AddMinutes(-3),
                    },
                    new Message(2)
                    {
                        Sender = new APIUser { Id = 3, Username = @"ScosuBot", IsBot = true },
                        Content = @"Welcome to scosu! Type !help for commands.",
                        Timestamp = DateTimeOffset.UtcNow.AddMinutes(-1),
                    });

                announcements = new Channel
                {
                    Id = 2,
                    Name = @"#announcements",
                    Topic = @"Server news",
                    Type = ChannelType.Public,
                    ActiveUserCount = 14,
                };
                announcements.AddNewMessages(new Message(10)
                {
                    Sender = new APIUser { Id = 4, Username = @"admin", Colour = @"#e07a7a" },
                    Content = @"Weekly reports are live!",
                    Timestamp = DateTimeOffset.UtcNow.AddMinutes(-5),
                });

                pm = new Channel(new APIUser { Id = 5, Username = @"bob", ProfileHue = 45 })
                {
                    Id = 3,
                };

                channelManager.JoinChannel(general);
                channelManager.JoinChannel(announcements);
                channelManager.JoinChannel(pm);

                Child = card = new MenuChatCard
                {
                    Anchor = Anchor.BottomRight,
                    Origin = Anchor.BottomRight,
                    Margin = new MarginPadding(20),
                };
                card.Show();
            });
        }

        [Test]
        public void TestCustomizationAndUnread()
        {
            AddAssert("card visible", () => card.Alpha, () => Is.GreaterThan(0.5f));

            AddStep("toggle timestamps", () => config.SetValue(OsuSetting.ScosuMenuChatShowTimestamps, true));
            AddStep("toggle column layout", () => config.SetValue(OsuSetting.ScosuMenuChatCompactLayout, false));
            AddStep("toggle compact layout back", () => config.SetValue(OsuSetting.ScosuMenuChatCompactLayout, true));
            AddStep("show quick commands", () => config.SetValue(OsuSetting.ScosuMenuChatShowQuickCommands, true));

            AddStep("send message in inactive channel", () => announcements.AddNewMessages(new Message(11)
            {
                Sender = new APIUser { Id = 4, Username = @"admin" },
                Content = @"New spotlight posted!",
                Timestamp = DateTimeOffset.UtcNow,
            }));

            AddStep("collapse card", () => config.SetValue(OsuSetting.ScosuMenuChatCollapsed, true));
            AddUntilStep("card collapsed", () => card.DrawHeight, () => Is.LessThan(70));

            AddStep("expand card", () => config.SetValue(OsuSetting.ScosuMenuChatCollapsed, false));
            AddUntilStep("card expanded", () => card.DrawHeight, () => Is.GreaterThan(200));

            AddStep("hide card", () => config.SetValue(OsuSetting.ScosuMenuChatVisible, false));
            AddUntilStep("card bypassed", () => card.BypassAutoSizeAxes, () => Is.EqualTo(Axes.Both));
        }

        [Test]
        public void TestSizeAndOpacity()
        {
            AddStep("make wide", () =>
            {
                config.SetValue(OsuSetting.ScosuMenuChatWidth, 480f);
                config.SetValue(OsuSetting.ScosuMenuChatHeight, 320f);
                config.SetValue(OsuSetting.ScosuMenuChatOpacity, 0.95f);
                config.SetValue(OsuSetting.ScosuMenuChatFontSize, 14f);
            });
            AddUntilStep("resized wide", () => card.DrawWidth, () => Is.EqualTo(500).Within(5));
        }
    }
}
