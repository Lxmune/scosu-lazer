// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Configuration;
using osu.Game.Input;
using osu.Game.Input.Bindings;
using osu.Game.Online.Rooms;
using osu.Game.Resources.Localisation.Web;
using osu.Game.Rulesets.UI;
using osu.Game.Screens.OnlinePlay.Match.Components;
using osu.Game.Screens.Play;

namespace osu.Game.Screens.OnlinePlay.Multiplayer
{
    public partial class GameplayChatDisplay : MatchChatDisplay, IKeyBindingHandler<GlobalAction>
    {
        [Resolved(CanBeNull = true)]
        private ILocalUserPlayInfo? localUserInfo { get; set; }

        [Resolved(CanBeNull = true)]
        private DrawableRuleset? drawableRuleset { get; set; }

        private Bindable<bool> openWhilePlaying = null!;

        protected new ChatTextBox TextBox => base.TextBox!;

        private readonly IBindable<LocalUserPlayingState> localUserPlaying = new Bindable<LocalUserPlayingState>();

        public override bool PropagatePositionalInputSubTree => localUserPlaying.Value != LocalUserPlayingState.Playing;

        public Bindable<bool> Expanded = new Bindable<bool>();

        private readonly Bindable<bool> expandedFromTextBoxFocus = new Bindable<bool>();

        private const float height = 100;
        private const float width = 260;

        public override bool PropagateNonPositionalInputSubTree => true;

        public GameplayChatDisplay(Room room)
            : base(room, leaveChannelOnDispose: false)
        {
            RelativeSizeAxes = Axes.X;
            Background.Alpha = 0.2f;
        }

        [BackgroundDependencyLoader]
        private void load(RealmKeyBindingStore keyBindingStore, OsuConfigManager config)
        {
            openWhilePlaying = config.GetBindable<bool>(OsuSetting.OpenChatWhilePlaying);

            resetPlaceholderText();
            TextBox.Focus = () => TextBox.PlaceholderText = ChatStrings.InputPlaceholder;
            TextBox.FocusLost = () =>
            {
                resetPlaceholderText();
                expandedFromTextBoxFocus.Value = false;
            };

            void resetPlaceholderText() => TextBox.PlaceholderText = Localisation.ChatStrings.InGameInputPlaceholder(keyBindingStore.GetBindingsStringFor(GlobalAction.ToggleChatFocus));
        }

        protected override bool OnHover(HoverEvent e) => true; // use UI mouse cursor.

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (localUserInfo != null)
                localUserPlaying.BindTo(localUserInfo.PlayingState);

            localUserPlaying.BindValueChanged(playing =>
            {
                // for now let's never hold focus. this avoids misdirected gameplay keys entering chat.
                // note that this is done within this callback as it triggers an un-focus as well.
                TextBox.HoldFocus = false;

                // only hold focus (after sending a message) during breaks
                TextBox.ReleaseFocusOnCommit = playing.NewValue == LocalUserPlayingState.Playing;
            }, true);

            Expanded.BindValueChanged(_ => updateExpandedState(), true);
            expandedFromTextBoxFocus.BindValueChanged(focus =>
            {
                if (focus.NewValue)
                    updateExpandedState();
                else
                {
                    // on finishing typing a message there should be a brief delay before hiding.
                    using (BeginDelayedSequence(600))
                        updateExpandedState();
                }
            }, true);
        }

        public bool OnPressed(KeyBindingPressEvent<GlobalAction> e)
        {
            switch (e.Action)
            {
                case GlobalAction.Back:
                    if (TextBox.HasFocus)
                    {
                        Schedule(() => TextBox.KillFocus());
                        return true;
                    }

                    break;

                case GlobalAction.ToggleChatFocus:
                    // Holding the key shouldn't close the chat again, nor open it again after sending a message.
                    if (e.Repeat)
                        return false;

                    if (TextBox.HasFocus)
                    {
                        Schedule(() => TextBox.KillFocus());
                    }
                    else
                    {
                        // The global bindings get the key before the ruleset: not handling it here leaves it to gameplay.
                        if (localUserPlaying.Value == LocalUserPlayingState.Playing && (!openWhilePlaying.Value || isGameplayKey(e)))
                            return false;

                        expandedFromTextBoxFocus.Value = true;

                        // schedule required to ensure the textbox has become present from above bindable update.
                        Schedule(() => TextBox.TakeFocus());
                    }

                    return true;
            }

            return false;
        }

        /// <summary>
        /// Whether the pressed chat key is also bound to an action of the ruleset being played.
        /// </summary>
        private bool isGameplayKey(KeyBindingPressEvent<GlobalAction> e)
        {
            var chatBindings = this.FindClosestParent<GlobalActionContainer>() is IActiveKeyBindings global
                ? global.ActiveBindings.Where(b => b.GetAction<GlobalAction>() == GlobalAction.ToggleChatFocus).ToArray()
                : [];

            // The container around the playfield knows the bindings in use: those of the player, for the key count being played.
            var gameplayBindings = getGameplayBindings()?.ActiveBindings.ToArray() ?? [];

            return KeyCombination.FromInputState(e.CurrentState).Keys
                                 .Any(key => chatBindings.Any(b => uses(b, key)) && gameplayBindings.Any(b => uses(b, key)));

            // Compared one by one: "Shift" is pressed by both of the keyboard's.
            bool uses(IKeyBinding binding, InputKey pressed)
                => binding.KeyCombination.Keys.Any(key => new KeyCombination(key).IsPressed(new KeyCombination(pressed), e.CurrentState, KeyCombinationMatchingMode.Any));
        }

        private IActiveKeyBindings? getGameplayBindings()
        {
            for (Drawable? drawable = drawableRuleset?.Playfield; drawable != null && drawable != drawableRuleset; drawable = drawable.Parent)
            {
                if (drawable is IActiveKeyBindings bindings)
                    return bindings;
            }

            return null;
        }

        public void OnReleased(KeyBindingReleaseEvent<GlobalAction> e)
        {
        }

        private void updateExpandedState()
        {
            if (Expanded.Value || expandedFromTextBoxFocus.Value)
            {
                this.FadeIn(300, Easing.OutQuint);
                this.ResizeHeightTo(height, 500, Easing.OutQuint);
            }
            else
            {
                this.FadeOut(300, Easing.OutQuint);
                this.ResizeHeightTo(0, 500, Easing.OutQuint);
            }
        }
    }
}
