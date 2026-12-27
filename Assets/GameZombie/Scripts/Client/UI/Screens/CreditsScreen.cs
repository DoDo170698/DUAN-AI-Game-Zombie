using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>Section 4.5. Every line of the file is one label, untouched.</summary>
    internal sealed class CreditsScreen : GzScreen
    {
        private const float Step = 66f, Page = 640f;
        private const int LongWord = 32;
        private const char BreakPoint = '\u200B';

        private readonly ScrollView _scroll;

        public CreditsScreen(GameShell shell)
        {
            style.backgroundColor = Palette.Ink;
            style.alignItems = Align.Center;
            VisualElement page = UiKit.Block(this);
            page.style.width = 1200f;
            page.style.flexGrow = 1f;
            UiKit.Plate(UiKit.At(UiKit.Block(page), left: 0f, top: 96f), "t-title", UiText.Credits);

            _scroll = UiKit.At(new ScrollView(ScrollViewMode.Vertical), left: 0f, top: 200f, width: 1200f, height: 720f);
            _scroll.AddToClassList("gz-credits");
            _scroll.AddToClassList("gz-scroll");
            _scroll.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
            _scroll.mouseWheelScrollSize = Step;
            _scroll.focusable = _scroll.verticalScroller.slider.focusable = false;
            page.Add(_scroll);

            string[] lines = CreditsFile.Read(shell.Credits);
            if (lines == null)
            {
                Debug.LogError("UI/Credits.json is missing or cannot be read.");
                Line("t-body is-danger-text", UiText.CreditsFailed);
            }
            else
            {
                Line("t-body is-second", UiText.CreditsIntro);
                foreach (string line in lines) Line("t-body gz-credit", line);
                Line("t-body is-second", UiText.CreditsOutro);
            }
            GzButton back = UiKit.At(UiKit.Button(page, UiText.Back, shell.Menu.CloseTop, sound: UiSound.Back), left: 410f, top: 960f, width: 380f);
            FirstFocus = back;
            schedule.Execute(ReadPageKeys).Every(0);
        }

        /// <summary>Up and down scroll; the only button keeps the focus.</summary>
        public override bool OnMove(int direction)
        {
            ScrollBy(direction * Step);
            return true;
        }

        private void Line(string classes, string text) => UiKit.Text(_scroll, classes, Breakable(text));

        private void ScrollBy(float distance) => _scroll.scrollOffset = new Vector2(0f, Mathf.Clamp(_scroll.scrollOffset.y + distance, 0f, _scroll.verticalScroller.highValue));

        private void ReadPageKeys()
        {
            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            if (keys.pageDownKey.wasPressedThisFrame) ScrollBy(Page);
            if (keys.pageUpKey.wasPressedThisFrame) ScrollBy(-Page);
            if (keys.homeKey.wasPressedThisFrame) ScrollBy(float.MinValue);
            if (keys.endKey.wasPressedThisFrame) ScrollBy(float.MaxValue);
        }

        /// <summary>Invisible places to break web addresses, which have no spaces. Taking them out gives the line back.</summary>
        internal static string Breakable(string text)
        {
            var result = new StringBuilder(text.Length + 16);
            foreach (string word in text.Split(' '))
            {
                if (result.Length > 0) result.Append(' ');
                for (int i = 0; i < word.Length; i++)
                {
                    result.Append(word[i]);
                    if (word.Length > LongWord && i < word.Length - 1 && "/-_.".IndexOf(word[i]) >= 0) result.Append(BreakPoint);
                }
            }
            return result.ToString();
        }
    }
}
