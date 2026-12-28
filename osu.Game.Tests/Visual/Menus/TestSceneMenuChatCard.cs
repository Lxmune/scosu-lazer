// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Extensions.IEnumerableExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Testing;
using osu.Game.Configuration;
using osu.Game.Graphics.Cursor;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Online.API;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Chat;
using osu.Game.Screens.Menu;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.Menus
{
    public partial class TestSceneMenuChatCard : OsuManualInputManagerTestScene
    {
        private ChannelManager channelManager = null!;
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
                config.SetValue(OsuSetting.ScosuMenuChatHiddenChannels, string.Empty);
                config.SetValue(OsuSetting.ScosuMenuChatPinnedChannel, MenuChatCard.CHANNEL_NAME);
            });

            AddStep("create card", () =>
            {
                ((DummyAPIAccess)API).HandleRequest = handleRequest;

                card = new MenuChatCard
                {
                    Anchor = Anchor.BottomRight,
                    Origin = Anchor.BottomRight,
                    Margin = new MarginPadding(20),
                };

                // A manager per test, in the hierarchy so that its scheduled work (such as leaving a channel) runs.
                channelManager = new ChannelManager(API);
                Child = new DependencyProvidingContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    CachedDependencies = new (Type, object)[] { (typeof(ChannelManager), channelManager) },
                    Children = new Drawable[]
                    {
                        channelManager,
                        new OsuContextMenuContainer
                        {
                            RelativeSizeAxes = Axes.Both,
                            Child = new PopoverContainer { RelativeSizeAxes = Axes.Both, Child = card },
                        },
                    },
                };
                card.Show();
            });

            AddStep("join channels", () =>
            {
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

                general = channelManager.JoinChannel(general);
                announcements = channelManager.JoinChannel(announcements);
                pm = channelManager.JoinChannel(pm);
            });
        }

        private bool handleRequest(APIRequest request)
        {
            switch (request)
            {
                // An unhandled join fails, which makes the manager leave the channel again.
                case JoinChannelRequest join:
                    join.TriggerSuccess();
                    return true;

                case GetUserRequest user:
                    user.TriggerSuccess(new APIUser { Id = 42, Username = user.Lookup });
                    return true;

                // The message itself comes back separately (see confirmSent()).
                case PostMessageRequest post:
                    post.TriggerSuccess(new Message());
                    return true;

                default:
                    return false;
            }
        }

        private OsuSpriteText label(string text) => this.ChildrenOfType<OsuSpriteText>().First(t => t.Text.ToString() == text && t.IsPresent);

        private bool tooltipShown => InputManager.ChildrenOfType<OsuTooltipContainer>().Any(c => c.ShownTooltip != null);

        private IconButton closeButton(int index) => card.ChildrenOfType<IconButton>().Where(b => b.Icon.Equals(FontAwesome.Solid.Times)).ElementAt(index);

        private void click(Drawable target, MouseButton button = MouseButton.Left)
        {
            InputManager.MoveMouseTo(target);
            InputManager.Click(button);
        }

        [Test]
        public void TestHideAndRestore()
        {
            AddUntilStep("tabs ready", () => card.ChildrenOfType<IconButton>().Count(b => b.TooltipText.ToString().StartsWith("Hide tab", StringComparison.Ordinal)), () => Is.GreaterThanOrEqualTo(3));
            AddStep("middle click general", () => click(label("#general"), MouseButton.Middle));
            AddAssert("general hidden", () => config.Get<string>(OsuSetting.ScosuMenuChatHiddenChannels).Contains("%23general"));
            AddAssert("still joined", () => channelManager.JoinedChannels.Contains(general));
            AddStep("open chat picker", () => click(card.ChildrenOfType<IconButton>().Single(b => b is IHasPopover)));
            AddUntilStep("restore available", () => this.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "Restore" && t.IsPresent));
            AddStep("restore general", () => click(label("Restore")));
            AddUntilStep("no hidden tabs", () => config.Get<string>(OsuSetting.ScosuMenuChatHiddenChannels), () => Is.Empty);
            AddAssert("general selected", () => label("#GENERAL").IsPresent);
        }

        [Test]
        public void TestNewDirectMessage()
        {
            AddStep("open chat picker", () => click(card.ChildrenOfType<IconButton>().Single(b => b is IHasPopover)));
            AddStep("search new player", () => this.ChildrenOfType<OsuTextBox>().Single(t => t.PlaceholderText.ToString().Contains("username")).Text = "carol");
            AddStep("start DM", () => click(label("Start a direct message")));
            AddUntilStep("DM selected", () => config.Get<string>(OsuSetting.ScosuMenuChatPinnedChannel), () => Is.EqualTo("carol"));
            AddAssert("one DM created", () => channelManager.JoinedChannels.Count(c => c.Name == "carol"), () => Is.EqualTo(1));
        }

        [Test]
        public void TestTabMenu()
        {
            AddStep("right click general", () => click(label("#general"), MouseButton.Right));
            AddUntilStep("menu open", () => this.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "Hide other tabs" && t.IsPresent));
            AddStep("hide others", () => click(label("Hide other tabs")));
            AddUntilStep("other chats hidden", () => config.Get<string>(OsuSetting.ScosuMenuChatHiddenChannels).Split(',').Length, () => Is.EqualTo(2));
            AddStep("hide last chat", () => click(card.ChildrenOfType<IconButton>().Single(b => b.TooltipText.ToString().StartsWith("Hide tab", StringComparison.Ordinal))));
            AddUntilStep("picker remains accessible", () => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "Choose a chat with +" && t.IsPresent));
            AddAssert("still joined to all chats", () => channelManager.JoinedChannels.Count, () => Is.EqualTo(3));
        }

        [Test]
        public void TestLeaveFromTabMenu()
        {
            AddStep("right click announcements", () => click(label("#announcements"), MouseButton.Right));
            AddUntilStep("menu open", () => this.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "Leave channel" && t.IsPresent));
            AddStep("leave", () => click(label("Leave channel")));
            AddUntilStep("left the channel", () => channelManager.JoinedChannels.Any(c => c.Name == "#announcements"), () => Is.False);
            AddUntilStep("tab removed", () => this.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "#announcements" && t.IsPresent), () => Is.False);
            AddAssert("other chats kept", () => channelManager.JoinedChannels.Count, () => Is.EqualTo(2));
        }

        // A tooltip left over from the click would be drawn on top of what the click opened.
        [TestCase(false)]
        [TestCase(true)]
        public void TestTooltipMakesWayForTabMenu(bool onCloseButton)
        {
            int attempt = 0;

            // The menu opens at the pointer, which rounding can leave just outside of it, so still over the tab.
            AddStep("use an uneven scale", () => Child.Scale = new Vector2(0.9137f));
            AddUntilStep("menu opened beside the pointer", () =>
            {
                Drawable target = onCloseButton ? closeButton(1) : label("#announcements");
                bool menuOpen = this.ChildrenOfType<OsuContextMenu>().Any(m => m.State == MenuState.Open);

                if (menuOpen && InputManager.HoveredDrawables.Any(d => d is IHasTooltip && d.IsHovered && target.FindClosestParent<IHasContextMenu>() is Drawable tab && (d == tab || d == target)))
                    return true;

                InputManager.Key(Key.Escape);
                InputManager.MoveMouseTo(target, new Vector2(attempt++ % 9 * 0.37f - 1.5f, 0));
                InputManager.Click(MouseButton.Right);
                return false;
            });
            AddWaitStep("wait", 10);
            AddAssert("no tooltip", () => !tooltipShown);

            AddStep("move away", () => InputManager.MoveMouseTo(Vector2.Zero));
            AddStep("close menu", () => InputManager.Click(MouseButton.Left));
            AddStep("hover the tab again", () => InputManager.MoveMouseTo(label("#announcements")));
            AddUntilStep("topic shown", () => tooltipShown);
        }

        [Test]
        public void TestTooltipMakesWayForChatPicker()
        {
            AddStep("hover add button", () => InputManager.MoveMouseTo(card.ChildrenOfType<IconButton>().Single(b => b is IHasPopover)));
            AddUntilStep("hint shown", () => tooltipShown);
            AddStep("open picker", () => InputManager.Click(MouseButton.Left));
            AddUntilStep("tooltip gone", () => !tooltipShown);
            AddWaitStep("wait", 5);
            AddAssert("still gone", () => !tooltipShown);

            AddStep("close picker", () => InputManager.Key(Key.Escape));
            AddStep("move away", () => InputManager.MoveMouseTo(Vector2.Zero));
            AddStep("hover add button again", () => InputManager.MoveMouseTo(card.ChildrenOfType<IconButton>().Single(b => b is IHasPopover)));
            AddUntilStep("hint shown again", () => tooltipShown);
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

        /// <summary>
        /// The connection's state changes on a thread of its own, at every login: changing what is drawn from there crashes the game.
        /// </summary>
        [Test]
        public void TestLoginFromAnotherThread()
        {
            Exception? error = null;

            AddStep("no chats", () => channelManager.JoinedChannels.ToArray().ForEach(channelManager.LeaveChannel));
            setState(APIState.Offline);
            AddUntilStep("card hidden", () => body().Parent!.IsPresent, () => Is.False);
            setState(APIState.Online);
            AddUntilStep("card shown", () => body().Parent!.IsPresent, () => Is.True);

            void setState(APIState state)
            {
                AddStep($"{state} from another thread", () =>
                {
                    error = null;
                    var thread = new Thread(() =>
                    {
                        try
                        {
                            ((DummyAPIAccess)API).SetState(state);
                        }
                        catch (Exception e)
                        {
                            error = e;
                        }
                    });
                    thread.Start();
                    thread.Join();
                });
                AddAssert("no error", () => error, () => Is.Null);
            }
        }

        /// <summary>
        /// Slow drags used to be lost to rounding: each move was added to a size kept in steps of ten.
        /// </summary>
        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void TestResizeByDragging(bool horizontal, bool vertical)
        {
            Vector2 start = Vector2.Zero;

            AddUntilStep("card laid out", () => body().DrawSize, () => Is.EqualTo(new Vector2(360, 240)));
            AddStep("grab the corner or an edge", () =>
            {
                var quad = body().ScreenSpaceDrawQuad;
                float scale = quad.Width / 360;

                start = new Vector2(
                    horizontal ? quad.TopLeft.X + 4 * scale : quad.Centre.X,
                    vertical ? quad.TopLeft.Y + 4 * scale : quad.Centre.Y);

                InputManager.MoveMouseTo(start);
                InputManager.PressButton(MouseButton.Left);
            });

            // 60 moves of one unit.
            AddRepeatStep("drag slowly", () =>
            {
                float scale = body().ScreenSpaceDrawQuad.Width / body().DrawWidth;

                for (int i = 0; i < 6; i++)
                    InputManager.MoveMouseTo(start -= new Vector2(scale));
            }, 10);
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));

            AddUntilStep("followed the cursor", () => body().DrawWidth, () => Is.EqualTo(horizontal ? 420 : 360).Within(1.5f));
            AddUntilStep("followed the cursor", () => body().DrawHeight, () => Is.EqualTo(vertical ? 300 : 240).Within(1.5f));
            AddAssert("size kept", () => config.Get<float>(OsuSetting.ScosuMenuChatWidth), () => Is.EqualTo(horizontal ? 420 : 360).Within(1.5f));
        }

        [Test]
        public void TestLargestSizeFitsTheMenu()
        {
            AddStep("as large as it goes", () =>
            {
                config.SetValue(OsuSetting.ScosuMenuChatWidth, MenuChatCard.MAX_WIDTH);
                config.SetValue(OsuSetting.ScosuMenuChatHeight, MenuChatCard.MAX_HEIGHT);
            });
            AddUntilStep("grew", () => body().DrawHeight, () => Is.GreaterThan(460));
            AddUntilStep("top still on screen", () => body().ScreenSpaceDrawQuad.TopLeft.Y, () => Is.GreaterThanOrEqualTo(card.Parent!.ScreenSpaceDrawQuad.TopLeft.Y));
        }

        /// <summary>
        /// The box used to be forty times as tall as its place, with the text in the middle of it: out of view.
        /// </summary>
        [Test]
        public void TestTypedTextIsVisible()
        {
            AddUntilStep("placeholder in the box", () => insideBox(textBox().ChildrenOfType<SpriteText>().First()));
            AddStep("click the box", () => click(textBox().Parent!));
            AddAssert("box focused", () => textBox().HasFocus);
            AddStep("type", () => textBox().Text = "hello");
            AddUntilStep("letters in the box", () => typedLetters().Count(insideBox), () => Is.EqualTo(5));

            AddStep("type a long message", () => textBox().Text = string.Concat(Enumerable.Repeat("long", 60)));
            AddUntilStep("end of it in the box", () => insideBox(typedLetters().Last()));

            SpriteText[] typedLetters() => textBox().ChildrenOfType<SpriteText>().Where(t => t.Text.ToString().Length == 1).ToArray();

            bool insideBox(Drawable text)
            {
                var box = textBox().Parent!.ScreenSpaceDrawQuad.AABBFloat;
                var area = text.ScreenSpaceDrawQuad.AABBFloat;
                return area.Height > 0 && area.Top >= box.Top && area.Bottom <= box.Bottom && area.Left >= box.Left && area.Right <= box.Right;
            }
        }

        /// <summary>
        /// Without the focus on the box, what is typed next would trigger the menu's shortcuts.
        /// </summary>
        [Test]
        public void TestChoosingAChatFocusesTheBox()
        {
            AddStep("click a tab", () => click(label("#announcements")));
            AddUntilStep("tab selected", () => config.Get<string>(OsuSetting.ScosuMenuChatPinnedChannel), () => Is.EqualTo("#announcements"));
            AddAssert("box focused", () => textBox().HasFocus);

            AddStep("click another tab while typing", () => click(label("bob")));
            AddUntilStep("tab selected", () => config.Get<string>(OsuSetting.ScosuMenuChatPinnedChannel), () => Is.EqualTo("bob"));
            AddAssert("box focused", () => textBox().HasFocus);

            AddStep("click outside", () =>
            {
                InputManager.MoveMouseTo(Child.ScreenSpaceDrawQuad.TopLeft + new Vector2(5));
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("box not focused", () => textBox().HasFocus, () => Is.False);
            AddStep("click the tab already shown", () => click(label("bob")));
            AddWaitStep("wait", 1);
            AddAssert("box focused", () => textBox().HasFocus);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TestChoosingAChatFromThePickerFocusesTheBox(bool collapsed)
        {
            AddStep("hide announcements", () => click(label("#announcements"), MouseButton.Middle));
            AddStep("set collapsed", () => config.SetValue(OsuSetting.ScosuMenuChatCollapsed, collapsed));
            AddWaitStep("settle", 5);
            AddStep("open chat picker", () => click(card.ChildrenOfType<IconButton>().Single(b => b is IHasPopover)));
            AddUntilStep("restore available", () => this.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "Restore" && t.IsPresent));
            AddStep("restore it", () => click(label("Restore")));
            AddUntilStep("picker closed", () => this.ChildrenOfType<Popover>().Any(p => p.State.Value == Visibility.Visible), () => Is.False);
            AddWaitStep("settle", 5);
            AddAssert("box focused", () => textBox().HasFocus);
        }

        [Test]
        public void TestReceivingAChatDoesNotTakeTheFocus()
        {
            AddStep("join another channel", () => channelManager.JoinChannel(new Channel { Id = 9, Name = @"#late", Type = ChannelType.Public }));
            AddUntilStep("tab added", () => card.ChildrenOfType<OsuSpriteText>().Any(t => t.Text.ToString() == "#late"));
            AddAssert("box not focused", () => textBox().HasFocus, () => Is.False);
        }

        [Test]
        public void TestMessagesKeepTheirOrder()
        {
            waitForLines(@"anyone up for a multi?", @"Welcome to scosu! Type !help for commands.");

            send(@"me!");
            waitForLines(@"anyone up for a multi?", @"Welcome to scosu! Type !help for commands.", @"me!");

            AddStep("someone answers before it is confirmed", () => general.AddNewMessages(message(3, @"same here")));
            waitForLines(@"anyone up for a multi?", @"Welcome to scosu! Type !help for commands.", @"same here", @"me!");

            confirmSent(4);
            AddStep("someone answers after it", () => general.AddNewMessages(message(5, @"room is up")));
            waitForLines(@"anyone up for a multi?", @"Welcome to scosu! Type !help for commands.", @"same here", @"me!", @"room is up");

            AddStep("older messages arrive", () => general.AddNewMessages(message(0, @"hi all")));
            waitForLines(@"hi all", @"anyone up for a multi?", @"Welcome to scosu! Type !help for commands.", @"same here", @"me!", @"room is up");
        }

        /// <summary>
        /// Sending a message moves the ones above it up once, and nothing else.
        /// </summary>
        [Test]
        public void TestSendingScrollsOnce()
        {
            float lastTop = 0;
            bool movedDown = false;
            bool pillSeen = false;

            AddStep("fill the chat", () => general.AddNewMessages(Enumerable.Range(3, 30).Select(i => message(i, $@"message {i}")).ToArray()));
            AddUntilStep("filled", () => lines().Length, () => Is.EqualTo(32));
            AddWaitStep("settle", 5);
            AddStep("watch the first message", () =>
            {
                lastTop = lines()[0].ScreenSpaceDrawQuad.TopLeft.Y;
                movedDown = false;
                pillSeen = false;
                card.OnUpdate += _ =>
                {
                    float top = lines()[0].ScreenSpaceDrawQuad.TopLeft.Y;
                    movedDown |= top > lastTop + 0.5f;
                    lastTop = top;
                    pillSeen |= latestPill().Alpha > 0;
                };
            });

            send(@"one");
            confirmSent(40);
            AddWaitStep("settle", 5);
            AddAssert("never went back down", () => !movedDown);

            AddStep("several at once", () =>
            {
                for (int i = 41; i < 46; i++)
                    general.AddNewMessages(message(i, $@"message {i}"));
            });
            AddWaitStep("next frame", 1);
            AddStep("one more", () => general.AddNewMessages(message(46, @"last")));
            AddUntilStep("last one in view", () => lines().Last().ScreenSpaceDrawQuad.BottomLeft.Y, () => Is.LessThanOrEqualTo(textBox().Parent!.ScreenSpaceDrawQuad.TopLeft.Y));
            AddAssert("no offer to go to the latest", () => pillSeen, () => Is.False);

            AddStep("scroll up", () =>
            {
                InputManager.MoveMouseTo(card);
                InputManager.ScrollVerticalBy(10);
            });
            AddWaitStep("settle", 5);
            AddStep("someone writes", () => general.AddNewMessages(message(47, @"new one")));
            AddUntilStep("offered now", () => latestPill().Alpha, () => Is.GreaterThan(0.9f));
            AddStep("go to it", () => click(latestPill()));
            AddUntilStep("not offered anymore", () => latestPill().Alpha, () => Is.Zero);

            Drawable latestPill() => card.ChildrenOfType<OsuSpriteText>().Single(t => t.Text.ToString() == "↓ Latest").Parent!.Parent!;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TestClockButton(bool compact)
        {
            AddStep("set layout", () => config.SetValue(OsuSetting.ScosuMenuChatCompactLayout, compact));
            AddAssert("no times", () => times(), () => Is.Empty);
            AddStep("click the clock", () => click(clock()));
            AddUntilStep("a time per message", () => times().Length, () => Is.EqualTo(2));
            AddUntilStep("left of the message", () => lines().All(l => l.ChildrenOfType<SpriteText>().Where(t => t.DrawWidth > 0).MinBy(t => t.ScreenSpaceDrawQuad.TopLeft.X)?.Text.ToString().Contains(':') == true));
            AddStep("click again", () => click(clock()));
            AddUntilStep("no times", () => times(), () => Is.Empty);

            IconButton clock() => card.ChildrenOfType<IconButton>().Single(b => b.Icon.Equals(FontAwesome.Regular.Clock));

            string[] times() => lines().SelectMany(l => l.ChildrenOfType<OsuSpriteText>()).Select(t => t.Text.ToString()).Where(t => System.Text.RegularExpressions.Regex.IsMatch(t, @"^\d\d:\d\d")).ToArray();
        }

        private OsuTextBox textBox() => card.ChildrenOfType<OsuTextBox>().Single();

        private MenuChatCard.MenuChatLine[] lines() => card.ChildrenOfType<MenuChatCard.MenuChatLine>().OrderBy(l => l.ScreenSpaceDrawQuad.TopLeft.Y).ToArray();

        private void waitForLines(params string[] expected) =>
            AddUntilStep("messages in order", () => lines().Select(l => l.Message.Content), () => Is.EqualTo(expected));

        private static Message message(long id, string content) => new Message(id)
        {
            Sender = new APIUser { Id = 2, Username = @"alice" },
            Content = content,
            Timestamp = DateTimeOffset.UtcNow,
        };

        private void send(string text)
        {
            AddStep("click the box", () => click(textBox().Parent!));
            AddStep($"send \"{text}\"", () =>
            {
                textBox().Text = text;
                InputManager.Key(Key.Enter);
            });
        }

        private void confirmSent(long id) => AddStep("server confirms the message", () =>
        {
            var echo = general.Messages.OfType<LocalEchoMessage>().Single();
            general.AddNewMessages(new Message(id)
            {
                Sender = echo.Sender,
                Content = echo.Content,
                Uuid = echo.Uuid,
                Timestamp = DateTimeOffset.UtcNow,
            });
        });

        // The card itself, without its margin.
        private Drawable body() => card.ChildrenOfType<MenuChatCard.ResizeHandle>().First().Parent!;
    }
}
