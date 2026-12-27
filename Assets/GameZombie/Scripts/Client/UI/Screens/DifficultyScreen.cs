using System;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>What kind of night a run will be: three pieces of cardboard before the first card (roguelite-run/04-ui-spec.md section 7.2).</summary>
    internal sealed class DifficultyScreen : GzScreen
    {
        // The second half of a double click on the menu lands on one of the boards.
        private const float LockSeconds = 0.25f;

        private readonly GameShell _shell;
        private readonly Board[] _boards = new Board[RunVariant.Difficulties];
        private readonly GzButton _back;
        private readonly float _opened = Time.unscaledTime;

        public DifficultyScreen(GameShell shell)
        {
            _shell = shell;
            style.backgroundColor = Palette.Ink;
            if (shell.MenuBackdrop != null) Add(new Backdrop(shell.MenuBackdrop, column: false, still: true));
            UiKit.Plate(UiKit.At(UiKit.Block(this, "gz-edge"), top: 72f), "t-title", UiText.PickNight);

            VisualElement row = UiKit.CentredRow(this, 300f);
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            for (int i = 0; i < _boards.Length; i++)
            {
                int difficulty = i;
                VisualElement column = UiKit.Block(row);
                column.style.alignItems = Align.Center;
                column.style.marginLeft = column.style.marginRight = 10f;
                column.Add(_boards[i] = new Board(difficulty, shell.Config.Run, !shell.Profile.Current.MayPlay(difficulty), () => Take(difficulty)));
                VisualElement key = UiKit.Key(column, () => UiText.ForPad ? null : (difficulty + 1).ToString(), 0f);
                key.style.marginTop = 13f;
                key.style.backgroundColor = Palette.Scrim;
            }
            _back = UiKit.At(UiKit.Button(this, UiText.Back, shell.Menu.CloseTop, "gz-edge", UiSound.Back), top: 920f, width: 280f);
            FirstFocus = _boards[shell.Profile.Current.OfferedDifficulty];
        }

        private void Take(int difficulty)
        {
            if (Time.unscaledTime - _opened < LockSeconds) return;
            if (_shell.Profile.Current.MayPlay(difficulty))
            {
                UiSoundEvent.Send(this, UiSound.Click);
                _shell.PlayNight(difficulty);
                return;
            }
            _boards[difficulty].Insist();
            _boards[difficulty].Focus();
        }

        public override void OnFrame()
        {
            int digit = DigitKeys.Pressed(_boards.Length);
            if (digit >= 0) Take(digit);
        }

        /// <summary>Left and right stay on the boards.</summary>
        public override bool OnSide(int direction)
        {
            int at = Array.IndexOf(_boards, focusController?.focusedElement), next = Mathf.Clamp(at + direction, 0, _boards.Length - 1);
            if (at >= 0 && next != at) Go(_boards[next]);
            return true;
        }

        /// <summary>The way back stands below all of them.</summary>
        public override bool OnRow(int direction)
        {
            var focused = focusController?.focusedElement as VisualElement;
            if (direction > 0 && focused is Board)
            {
                LastBoard = focused;
                Go(_back);
            }
            else if (direction < 0 && focused == _back) Go(LastBoard ?? (VisualElement)FirstFocus);
            return true;
        }

        private VisualElement LastBoard { get; set; }

        private static void Go(VisualElement target)
        {
            target.Focus();
            UiSoundEvent.Send(target, UiSound.Hover);
        }

        private sealed class Board : VisualElement
        {
            private static readonly float[] Tilts = { -1f, 0.8f, -0.6f };

            private readonly Label _line;

            public Board(int difficulty, RunConfig config, bool locked, Action chosen)
            {
                focusable = true;
                foreach (string name in new[] { "gz-control", "gz-card-button", "gz-board", "gz-night" }) AddToClassList(name);
                VisualElement paper = UiKit.Block(this, "gz-route__paper");
                paper.style.rotate = new Rotate(Tilts[difficulty]);
                // The same picture next to itself must not look like it.
                if (difficulty == RunVariant.Normal) paper.style.scale = new Scale(new Vector3(-1f, 1f, 1f));
                VisualElement words = UiKit.Block(this, "gz-board__words");
                // Dark ink cannot be read on faded cardboard.
                string ink = locked ? "" : " gz-route__ink";
                VisualElement head = UiKit.Block(words, "gz-row");
                UiKit.Text(head, "gz-board__name" + ink, UiText.Nights[difficulty]);
                _line = UiKit.Text(words, "t-body is-wrapped" + ink, locked ? UiText.HardLocked : UiText.NightNote(difficulty, config));
                _line.style.marginTop = 10f;
                if (difficulty == RunVariant.Easy) UiKit.Text(words, "t-body is-bold" + ink, UiText.GoodForFirst).style.marginTop = 6f;
                if (locked)
                {
                    AddToClassList("is-locked");
                    head.style.justifyContent = Justify.SpaceBetween;
                    var icon = new GzIcon(Icon.None, 40f);
                    icon.Set(Icon.Lock, Palette.Text);
                    head.Add(icon);
                }
                RegisterCallback<ClickEvent>(_ => chosen());
                RegisterCallback<NavigationSubmitEvent>(_ => chosen());
            }

            /// <summary>Not yet: the line that says why gets louder.</summary>
            public void Insist()
            {
                _line.AddToClassList("is-bold");
                UiSoundEvent.Send(this, UiSound.Reject);
            }
        }
    }
}
