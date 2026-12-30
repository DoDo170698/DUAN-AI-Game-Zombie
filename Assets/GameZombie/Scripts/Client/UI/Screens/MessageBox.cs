using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>One piece of news and what the player can do about it. The first button has the focus, Esc presses the last one.</summary>
    internal sealed class MessageBox : GzScreen
    {
        private readonly MenuStack _menu;
        private readonly Action _last;

        /// <param name="buttons">An action of null only closes the box.</param>
        public MessageBox(MenuStack menu, string title, string note, params (string Text, Action Clicked)[] buttons)
        {
            _menu = menu;
            style.backgroundColor = Palette.Fade(Palette.Ink, 0.6f);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            VisualElement box = UiKit.Block(this, picked: true);
            box.style.width = 760f;
            box.style.backgroundColor = Palette.Surface;
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 8f;
            box.style.paddingLeft = box.style.paddingRight = box.style.paddingTop = 32f;
            box.style.paddingBottom = 16f;
            UiKit.Text(box, "t-title is-wrapped", title);
            if (note != null) UiKit.Text(box, "t-body is-second is-wrapped", note);
            VisualElement row = UiKit.Block(box, "gz-row");
            row.style.marginTop = 32f;
            row.style.justifyContent = buttons.Length > 1 ? Justify.SpaceBetween : Justify.Center;
            foreach ((string text, Action clicked) in buttons)
            {
                GzButton button = UiKit.Button(row, text, () => Finish(clicked));
                FirstFocus ??= button;
                _last = clicked;
            }
        }

        public override bool OnEscape()
        {
            UiSoundEvent.Send(this, UiSound.Back);
            Finish(_last);
            return true;
        }

        private void Finish(Action action)
        {
            _menu.CloseTop();
            action?.Invoke();
        }
    }

    /// <summary>Something takes a moment and may take too long. Esc and the only button give up.</summary>
    internal sealed class WaitScreen : GzScreen
    {
        private readonly Action _cancel;
        private readonly Label _note;

        public WaitScreen(string text, string cancel, Action cancelled)
        {
            _cancel = cancelled;
            style.backgroundColor = Palette.Fade(Palette.Ink, 0.85f);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            VisualElement box = UiKit.Block(this, "gz-panel");
            box.style.width = 760f;
            box.style.paddingLeft = box.style.paddingRight = 40f;
            box.style.paddingTop = 32f;
            box.style.paddingBottom = 16f;
            box.style.alignItems = Align.Center;
            UiKit.Text(box, "t-title is-center is-wrapped", text);
            _note = UiKit.Text(box, "t-body is-second is-center is-wrapped");
            _note.style.marginTop = 12f;
            UiKit.Show(_note, false);
            GzButton button = UiKit.Button(box, cancel, cancelled, sound: UiSound.Back);
            button.style.marginTop = 32f;
            FirstFocus = button;
        }

        /// <summary>How far it has come. It may change while the panel is open.</summary>
        public string Note
        {
            set
            {
                if (_note.text == value) return;
                _note.text = value;
                UiKit.Show(_note, true);
            }
        }

        public override bool OnEscape()
        {
            UiSoundEvent.Send(this, UiSound.Back);
            _cancel();
            return true;
        }
    }
}
