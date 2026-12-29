// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Localisation;
using osu.Game.Online.API;
using osu.Game.Online.Chat;
using osu.Game.Overlays.Chat;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu
{
    public partial class MenuChatCard
    {
        private partial class MenuMessageFeed : CompositeDrawable
        {
            private const int max_visible_messages = 150;

            [Resolved]
            private IAPIProvider? api { get; set; }

            private readonly IBindable<float> fontSize;
            private readonly IBindable<bool> showTimestamps;
            private readonly IBindable<bool> compactLayout;
            private readonly IBindable<bool> prefer24Hour;

            private readonly ChannelScrollContainer scroll;
            private readonly FillFlowContainer<MenuChatLine> flow;

            /// <summary>
            /// The lines from top to bottom.
            /// </summary>
            private readonly List<MenuChatLine> lines = new List<MenuChatLine>();

            private readonly OsuSpriteText emptyState;
            private readonly OsuClickableContainer jumpToBottom;

            private Channel? channel;
            private bool jumpToBottomShown;

            public MenuMessageFeed(Bindable<float> fontSize, Bindable<bool> showTimestamps, Bindable<bool> compactLayout, Bindable<bool> prefer24Hour)
            {
                this.fontSize = fontSize.GetBoundCopy();
                this.showTimestamps = showTimestamps.GetBoundCopy();
                this.compactLayout = compactLayout.GetBoundCopy();
                this.prefer24Hour = prefer24Hour.GetBoundCopy();

                InternalChildren = new Drawable[]
                {
                    scroll = new ChannelScrollContainer
                    {
                        RelativeSizeAxes = Axes.Both,
                        ScrollbarOverlapsContent = false,
                        Padding = new MarginPadding { Top = 4, Bottom = 2, Left = 6, Right = 4 },
                        Child = flow = new FillFlowContainer<MenuChatLine>
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 2),
                        },
                    },
                    emptyState = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Text = ScosuMenuStrings.MenuChatChooseWithPlus,
                        Font = OsuFont.GetFont(size: 11.5f, weight: FontWeight.Regular),
                        Colour = Color4.White.Opacity(0.45f),
                    },
                    jumpToBottom = new OsuClickableContainer
                    {
                        Anchor = Anchor.BottomCentre,
                        Origin = Anchor.BottomCentre,
                        Margin = new MarginPadding { Bottom = 6 },
                        AutoSizeAxes = Axes.Both,
                        Masking = true,
                        CornerRadius = 10,
                        Alpha = 0,
                        Action = () => scroll.ScrollToEnd(),
                        Children = new Drawable[]
                        {
                            new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = ScosuMenuStyle.VIOLET_DEEP.Opacity(0.92f),
                            },
                            new OsuSpriteText
                            {
                                Margin = new MarginPadding { Horizontal = 10, Vertical = 3 },
                                Text = ScosuMenuStrings.MenuChatJumpToLatest,
                                Font = OsuFont.GetFont(size: 10.5f, weight: FontWeight.SemiBold),
                                Colour = Color4.White,
                            },
                        },
                    },
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                fontSize.BindValueChanged(_ => rebuildLines());
                showTimestamps.BindValueChanged(_ => rebuildLines());
                compactLayout.BindValueChanged(_ => rebuildLines());
                prefer24Hour.BindValueChanged(_ => rebuildLines());
            }

            public void ApplyTheme()
            {
                jumpToBottom.Children.OfType<Box>().First().Colour = ScosuMenuStyle.VIOLET_DEEP.Opacity(0.92f);
                rebuildLines();
            }

            public void SetChannel(Channel? newChannel)
            {
                if (channel != null)
                {
                    channel.NewMessagesArrived -= onNewMessages;
                    channel.MessageRemoved -= onMessageRemoved;
                    channel.PendingMessageResolved -= onPendingResolved;
                }

                channel = newChannel;
                emptyState.Text = channel == null ? ScosuMenuStrings.MenuChatChooseWithPlus : ScosuMenuStrings.MenuChatEmpty;

                if (channel != null)
                {
                    channel.NewMessagesArrived += onNewMessages;
                    channel.MessageRemoved += onMessageRemoved;
                    channel.PendingMessageResolved += onPendingResolved;
                }

                rebuildLines();
            }

            protected override void Update()
            {
                base.Update();

                if (jumpToBottomShown && scroll.IsScrolledToEnd())
                    showJumpToBottom(false);
            }

            private void showJumpToBottom(bool show)
            {
                if (jumpToBottomShown == show)
                    return;

                jumpToBottomShown = show;
                jumpToBottom.FadeTo(show ? 1 : 0, 120);
            }

            private void rebuildLines()
            {
                flow.Clear();
                lines.Clear();
                showJumpToBottom(false);

                if (channel == null || channel.Messages.Count == 0)
                {
                    emptyState.FadeIn(120);
                    return;
                }

                emptyState.FadeOut(120);

                var messages = channel.Messages.Skip(Math.Max(0, channel.Messages.Count - max_visible_messages));
                foreach (var message in messages)
                    addLine(message);

                applyOrder();
                ScheduleAfterChildren(() => scroll.ScrollToEnd(false));
            }

            private void onNewMessages(IEnumerable<Message> messages)
            {
                var source = channel;

                Schedule(() =>
                {
                    // Another chat may have been opened in the meantime.
                    if (channel == null || channel != source)
                        return;

                    bool followed = scroll.IsScrolledToEnd();
                    emptyState.FadeOut(120);

                    foreach (var msg in messages)
                        addLine(msg);

                    while (lines.Count > max_visible_messages)
                    {
                        // Keeps the rest where it is on the screen.
                        scroll.OffsetScrollPosition(-(lines[0].DrawHeight + flow.Spacing.Y));
                        removeLine(lines[0]);
                    }

                    applyOrder();

                    // The scroll container follows new messages by itself when it was at the end.
                    if (messages.Any(m => m is LocalMessage))
                        scroll.ScrollToEnd();
                    else if (!followed)
                        showJumpToBottom(true);
                });
            }

            private void onMessageRemoved(Message message) => Schedule(() =>
            {
                var line = findLine(message);
                if (line != null)
                    removeLine(line);

                if (lines.Count == 0)
                    emptyState.FadeIn(120);
            });

            private void onPendingResolved(LocalEchoMessage echo, Message final) => Schedule(() =>
            {
                var line = findLine(echo);
                if (line == null)
                    return;

                removeLine(line);
                addLine(final);
                applyOrder();
            });

            private MenuChatLine? findLine(Message message) => lines.Find(l => l.Message.Equals(message));

            private void removeLine(MenuChatLine line)
            {
                lines.Remove(line);
                flow.Remove(line, true);
            }

            /// <summary>
            /// Adds a message at its place: in the order the server received them, with the ones it has yet to confirm at the end.
            /// Times can't be used for this, as the clocks of the player and the server may differ.
            /// </summary>
            private void addLine(Message message)
            {
                if (findLine(message) != null)
                    return;

                int index = lines.Count;

                if (message is not LocalMessage)
                {
                    int newer = lines.FindIndex(l => l.Message is LocalEchoMessage || l.Message.Id > message.Id);
                    if (newer >= 0)
                        index = newer;
                }

                var line = createLine(message);
                lines.Insert(index, line);
                flow.Add(line);
            }

            private void applyOrder()
            {
                for (int i = 0; i < lines.Count; i++)
                    flow.SetLayoutPosition(lines[i], i);
            }

            private MenuChatLine createLine(Message message)
            {
                string? localUsername = api?.LocalUser.Value?.Username;
                bool isMention = !string.IsNullOrEmpty(localUsername)
                                 && message is not LocalMessage
                                 && !string.Equals(message.Sender?.Username, localUsername, StringComparison.OrdinalIgnoreCase)
                                 && (message.Content?.Contains(localUsername, StringComparison.OrdinalIgnoreCase) ?? false);

                return new MenuChatLine(message, fontSize.Value, showTimestamps.Value, compactLayout.Value, prefer24Hour.Value, isMention);
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);

                if (channel != null)
                {
                    channel.NewMessagesArrived -= onNewMessages;
                    channel.MessageRemoved -= onMessageRemoved;
                    channel.PendingMessageResolved -= onPendingResolved;
                }
            }
        }

        internal partial class MenuChatLine : CompositeDrawable
        {
            public readonly Message Message;

            public MenuChatLine(Message message, float fontSize, bool showTimestamp, bool compact, bool use24Hour, bool isMention)
            {
                Message = MessageFormatter.FormatMessage(message);

                RelativeSizeAxes = Axes.X;
                AutoSizeAxes = Axes.Y;
                Masking = true;
                CornerRadius = 4;

                Color4 senderColour = getSenderColour(Message);
                string timestamp = Message.Timestamp.ToLocalTime().ToString(use24Hour ? @"HH:mm" : @"hh:mm tt");

                if (isMention)
                {
                    AddInternal(new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Colour = ScosuMenuStyle.VIOLET_DEEP.Opacity(0.24f),
                    });
                }

                var columns = new List<Dimension>();
                var cells = new List<Drawable>();

                if (showTimestamp)
                {
                    columns.Add(new Dimension(GridSizeMode.AutoSize));
                    cells.Add(new OsuSpriteText
                    {
                        Text = timestamp,
                        Font = OsuFont.GetFont(size: Math.Max(9.5f, fontSize - 2), weight: FontWeight.SemiBold, fixedWidth: true),
                        Colour = Color4.White.Opacity(0.42f),
                        Margin = new MarginPadding { Right = 6, Top = 1 },
                    });
                }

                if (!compact)
                {
                    var userFlow = new LinkFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        TextAnchor = Anchor.TopRight,
                        Padding = new MarginPadding { Right = 6 },
                    };

                    if (Message is not InfoMessage)
                        addSender(userFlow);

                    columns.Add(new Dimension(GridSizeMode.Absolute, 84));
                    cells.Add(userFlow);
                }

                var contentFlow = new LinkFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                };

                if (compact && Message is not InfoMessage)
                {
                    addSender(contentFlow);
                    contentFlow.AddText(Message.IsAction ? @" " : @": ", s =>
                    {
                        s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular);
                        s.Colour = Color4.White.Opacity(0.5f);
                    });
                }

                contentFlow.AddLinks(Message.DisplayContent, Message.Links, s =>
                {
                    s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Regular, italics: Message.IsAction || Message is InfoMessage);
                    s.Colour = Message switch
                    {
                        InfoMessage => ScosuMenuStyle.TEXT_DIM,
                        LocalEchoMessage => Color4.White.Opacity(0.55f),
                        _ => Color4.White.Opacity(0.92f),
                    };
                });

                columns.Add(new Dimension());
                cells.Add(contentFlow);

                AddInternal(new GridContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = 5, Vertical = 2 },
                    RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                    ColumnDimensions = columns.ToArray(),
                    Content = new[] { cells.ToArray() },
                });

                void addSender(LinkFlowContainer flow) => flow.AddUserLink(Message.Sender, s =>
                {
                    s.Font = OsuFont.GetFont(size: fontSize, weight: FontWeight.Bold);
                    s.Colour = senderColour;
                });
            }

            private static Color4 getSenderColour(Message message)
            {
                if (!string.IsNullOrEmpty(message.Sender?.Colour))
                {
                    try
                    {
                        return Colour4.FromHex(message.Sender.Colour);
                    }
                    catch
                    {
                    }
                }

                if (message.Sender?.ProfileHue != null)
                    return Colour4.FromHSL(message.Sender.ProfileHue.Value / 360f, 0.9f, 0.72f);

                if (message.Sender?.IsBot == true)
                    return ScosuMenuStyle.ICE;

                return ScosuMenuStyle.VIOLET_INK;
            }
        }
    }
}
