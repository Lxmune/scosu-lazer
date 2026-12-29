// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests;
using osu.Game.Online.Chat;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Menu
{
    public partial class MenuChatCard
    {
        private partial class ChatPickerButton : IconButton, IHasPopover
        {
            private readonly MenuChatCard owner;
            private ChatPicker? picker;

            // The pointer is still on the button when the picker opens: the tooltip would cover it.
            public override LocalisableString TooltipText => picker?.State.Value == Visibility.Visible ? string.Empty : ScosuMenuStrings.MenuChatPickerTooltip;

            public ChatPickerButton(MenuChatCard owner)
            {
                this.owner = owner;
                Size = new Vector2(24);
                Anchor = Origin = Anchor.CentreLeft;
                Icon = FontAwesome.Solid.Plus;
                IconScale = new Vector2(0.72f);
                IconColour = ScosuMenuStyle.VIOLET;
                IconHoverColour = Color4.White;
                Action = this.ShowPopover;
            }

            public Popover GetPopover() => picker = new ChatPicker(owner);
        }

        private partial class ChatPicker : OsuPopover
        {
            private readonly MenuChatCard owner;
            private readonly OsuTextBox search;
            private readonly FillFlowContainer results;
            private readonly RoundedButton message;
            private GetUserRequest? lookup;

            public ChatPicker(MenuChatCard owner)
                : base(false)
            {
                this.owner = owner;
                Child = new FillFlowContainer
                {
                    Width = 270,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(12),
                    Spacing = new Vector2(0, 6),
                    Children = new Drawable[]
                    {
                        new OsuSpriteText { Text = ScosuMenuStrings.MenuChatPickerTitle, Font = OsuFont.GetFont(size: 17, weight: FontWeight.Bold) },
                        search = new OsuTextBox
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 32,
                            FontSize = 15,
                            PlaceholderText = ScosuMenuStrings.MenuChatPickerPlaceholder,
                        },
                        new OsuScrollContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 196,
                            Child = results = new FillFlowContainer
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Vertical,
                                Spacing = new Vector2(0, 2),
                            },
                        },
                        message = new RoundedButton
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 32,
                            Text = ScosuMenuStrings.MenuChatStartDirectMessage,
                            BackgroundColour = ScosuMenuStyle.VIOLET_DEEP,
                            Action = startMessage,
                        },
                    },
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                search.Current.BindValueChanged(_ => refresh(), true);
            }

            private void refresh()
            {
                lookup?.Cancel();
                lookup = null;
                string term = search.Text.Trim();
                message.Text = ScosuMenuStrings.MenuChatStartDirectMessage;
                message.Enabled.Value = term.Length > 0 && !term.StartsWith('#');
                results.Clear();

                var chats = owner.joinedChannels.Where(isChat)
                                 .Concat(owner.channelManager!.AvailableChannels.Where(c => c.Type == ChannelType.Public))
                                 .DistinctBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                                 .Where(c => c.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                                 .OrderBy(c => owner.channelTabs.ContainsKey(c))
                                 .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase);

                foreach (var channel in chats)
                {
                    LocalisableString label = owner.channelTabs.ContainsKey(channel) ? ScosuMenuStrings.MenuChatSwitch : owner.joinedChannels.Contains(channel) ? ScosuMenuStrings.MenuChatRestore : ScosuMenuStrings.MenuChatJoin;
                    results.Add(new OsuHoverContainer
                    {
                        HoverColour = ScosuMenuStyle.VIOLET_INK,
                        RelativeSizeAxes = Axes.X,
                        Height = 26,
                        TooltipText = channel.Topic,
                        Action = () =>
                        {
                            owner.showTab(channel);
                            this.HidePopover();
                        },
                        Children = new Drawable[]
                        {
                            new TruncatingSpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = channel.Name,
                                MaxWidth = 175,
                                Font = OsuFont.GetFont(size: 15),
                            },
                            new OsuSpriteText
                            {
                                Anchor = Anchor.CentreRight,
                                Origin = Anchor.CentreRight,
                                Margin = new MarginPadding { Right = 10 },
                                Text = label,
                                Colour = ScosuMenuStyle.VIOLET_INK,
                                Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                            },
                        },
                    });
                }

                if (results.Count == 0)
                    results.Add(new OsuSpriteText { Text = ScosuMenuStrings.MenuChatNoMatches, Font = OsuFont.GetFont(size: 14) });
            }

            private void startMessage()
            {
                if (owner.api == null || owner.channelManager == null)
                    return;

                message.Enabled.Value = false;
                message.Text = ScosuMenuStrings.MenuChatLookingUpPlayer;
                var request = lookup = new GetUserRequest(search.Text.Trim());
                request.Success += user =>
                {
                    if (lookup != request || State.Value != Visibility.Visible)
                        return;

                    if (user.Id == owner.api.LocalUser.Value.Id)
                    {
                        message.Text = ScosuMenuStrings.MenuChatChooseAnotherPlayer;
                        return;
                    }

                    owner.channelManager.OpenPrivateChannel(user);
                    owner.showTab(owner.channelManager.CurrentChannel.Value);
                    this.HidePopover();
                };
                request.Failure += _ =>
                {
                    if (lookup != request || State.Value != Visibility.Visible)
                        return;

                    message.Text = ScosuMenuStrings.MenuChatLookupFailed;
                    message.Enabled.Value = true;
                };
                owner.api.Queue(request);
            }
        }
    }
}
