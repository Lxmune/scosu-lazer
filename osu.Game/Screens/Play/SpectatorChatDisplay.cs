// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Input;
using osu.Game.Input.Bindings;
using osu.Game.Online.Chat;
using osu.Game.Resources.Localisation.Web;

namespace osu.Game.Screens.Play
{
    /// <summary>
    /// scosu: the "#spectator" chat, shown to those watching someone (see <see cref="SpectatorChat"/>).
    /// Typing starts with the key that focuses the chat in multiplayer, or a click; Esc gives the keyboard back.
    /// </summary>
    public partial class SpectatorChatDisplay : StandAloneChatDisplay, IKeyBindingHandler<GlobalAction>
    {
        private readonly IBindable<Channel?> joinedChannel;

        public SpectatorChatDisplay(IBindable<Channel?> channel)
            : base(true)
        {
            joinedChannel = channel.GetBoundCopy();

            Background.Alpha = 0.4f;
            Alpha = 0;
        }

        [BackgroundDependencyLoader]
        private void load(RealmKeyBindingStore keyBindingStore)
        {
            // Watching has its own keys.
            TextBox!.HoldFocus = false;

            resetPlaceholderText();
            TextBox.Focus = () => TextBox.PlaceholderText = ChatStrings.InputPlaceholder;
            TextBox.FocusLost = resetPlaceholderText;

            void resetPlaceholderText() => TextBox.PlaceholderText = Localisation.ChatStrings.InGameInputPlaceholder(keyBindingStore.GetBindingsStringFor(GlobalAction.ToggleChatFocus));
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            joinedChannel.BindValueChanged(c =>
            {
                Channel.Value = c.NewValue;
                this.FadeTo(c.NewValue == null ? 0 : 1, 300, Easing.OutQuint);
            }, true);
        }

        protected override bool OnHover(HoverEvent e) => true; // use UI mouse cursor.

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            switch (e.Action)
            {
                case GlobalAction.Back when TextBox!.HasFocus:
                    Schedule(() => TextBox.KillFocus());
                    return true;

                case GlobalAction.ToggleChatFocus:
                    if (TextBox!.HasFocus)
                        Schedule(() => TextBox.KillFocus());
                    else
                        Schedule(() => TextBox.TakeFocus());

                    return true;
            }

            return false;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }
    }
}
