using System;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// Who the player will be and which of the two cards of his job he starts with (04-game-design.md of the roguelite run,
    /// section 5.1). Before a match of his own the card begins it; in the lobby of a room it only says what he wants.
    /// </summary>
    internal sealed class JobScreen : GzScreen
    {
        // The second half of a double click on the screen before lands on one of the cards.
        private const float LockSeconds = 0.25f;
        // Three columns between the margins of the other screens: who there is, who the player will be, and what he takes along.
        private const float Left = 120f, Top = 208f, RowHeight = 84f, RowStep = 92.4f, RowWidth = 400f, HeroLeft = 544f, HeroWidth = 452f, Height = 546f, CardsLeft = 1020f, CardStep = 414f, HeadTop = 152f, Below = 768f;
        /// <summary>The team of the picture stands behind the cards and would mix with whoever is chosen here.</summary>
        private const float Shade = 0.9f;
        /// <summary>Of a picture that is not to be had: darker, but not transparent, or the alley would shine through a person.</summary>
        private static readonly Color Dimmed = new Color(0.42f, 0.42f, 0.42f);
        private static readonly float[] Tilts = { -1.5f, 1f };

        private readonly GameShell _shell;
        /// <summary>Null when he plays alone.</summary>
        private readonly RoomSession _room;
        private readonly bool _daily;
        private readonly Row[] _rows = new Row[JobCards.Count];
        private readonly CardChoice[] _cards = new CardChoice[2];
        private readonly GzButton _back;
        private readonly Hero _hero;
        private readonly Label _note;
        private readonly float _opened = Time.unscaledTime;
        private int _job;
        private bool _gone;

        public JobScreen(GameShell shell)
        {
            _shell = shell;
            _room = shell.Rooms.Session;
            _daily = shell.PlaysDaily && _room == null;
            _job = _room != null ? _room.Seat : _daily ? shell.Opening.Survivor : shell.OwnJob;
            UiKit.KeepWidth(this);
            style.backgroundColor = Palette.Ink;
            if (shell.MenuBackdrop != null) Add(new Backdrop(shell.MenuBackdrop, column: false, still: true) { Shade = Shade });
            UiKit.Plate(UiKit.At(UiKit.Block(this), left: Left, top: 72f), "t-title", _daily ? UiText.Daily.ToUpperInvariant() : UiText.PickJob);

            // Everybody is the same one on that day, so there is nothing to choose.
            float hero = _daily ? Left : HeroLeft, cards = _daily ? CardsLeft - HeroLeft + Left : CardsLeft;
            // First, so that wide shoulders are behind the other two columns.
            Add(UiKit.At(_hero = new Hero(), left: hero, top: Top, width: HeroWidth, height: Height));
            for (int id = 0; !_daily && id < _rows.Length; id++)
            {
                int job = id;
                Add(UiKit.At(_rows[id] = new Row(id, () => Select(job), () => _cards[Preferred].Focus()), left: Left, top: Top + RowStep * id, width: RowWidth, height: RowHeight));
            }

            UiKit.At(UiKit.Text(this, "t-label is-plated", _room != null ? UiText.PickJobCard : UiText.PickJobCardAndGo), left: cards, top: HeadTop);
            for (int i = 0; i < _cards.Length; i++)
            {
                bool second = i == 1;
                CardChoice card = _cards[i] = new CardChoice(Tilts[i], () => Take(second));
                Add(UiKit.At(card, left: cards + CardStep * i, top: Top));
                VisualElement under = UiKit.At(UiKit.Block(this), left: cards + CardStep * i, top: Below, width: 366f);
                under.style.alignItems = Align.Center;
                // On a gamepad the sign goes with the focus, as it does on the cards of a match. Nothing to press for a card that cannot be had.
                KeySign key = UiKit.Key(under, () => !card.IsFree ? null : !UiText.ForPad ? second ? "2" : "1" : card.HasFocus ? UiText.PadTakes : null, 0f);
                key.style.backgroundColor = Palette.Scrim;
                card.FocusChanged = key.Refresh;
            }
            _note = UiKit.At(UiKit.Text(this, "t-body is-plated"), left: cards, top: Below + 52f);
            _back = UiKit.At(UiKit.Button(this, UiText.Back, shell.Menu.CloseTop, sound: UiSound.Back), left: Left, top: 920f, width: 280f);
            if (_room != null) _room.Changed += Refresh;
            Refresh();
            FirstFocus = _cards[Preferred];
        }

        public override void OnClosing()
        {
            if (_room != null) _room.Changed -= Refresh;
        }

        private MatchConfig Config => _shell.Config;
        /// <summary>The day has every card for everybody, whatever he has unlocked.</summary>
        private bool HasSecond => _daily || _shell.Profile.Current.HasSecondCard(_job);
        private int Preferred => HasSecond && _shell.Profile.Current.lastSecond ? 1 : 0;

        private bool IsTaken(int job) => _room != null && job != _room.Seat && _room.Room.Seats[job].Holder != SeatHolder.Bot;

        private void Select(int job)
        {
            if (job == _job) return;
            _job = job;
            Refresh();
        }

        private void Refresh()
        {
            for (int id = 0; id < _rows.Length; id++) _rows[id]?.Set(id == _job, IsTaken(id) ? _room.Room.Seats[id].Name : null);
            bool taken = IsTaken(_job);
            _hero.Set(_job, taken ? UiText.JobHeldBy(_room.Room.Seats[_job].Name) : _daily ? UiText.TodayAllAre : UiText.YouWillBe, taken);
            _note.text = taken ? UiText.JobIsTaken : UiText.JobCardStays;
            _note.EnableInClassList("is-warn", taken);
            _note.RemoveFromClassList("is-bold");
            for (int i = 0; i < _cards.Length; i++)
                _cards[i].Set(JobCards.Card(Config, _job, i == 1), Config, i == 1 && !HasSecond ? UiText.JobCardLocked(_job) : null, taken, i == 1 && !_daily && _shell.NewJob == _job);
        }

        private void Take(bool second)
        {
            if (_gone || Time.unscaledTime - _opened < LockSeconds) return;
            if (IsTaken(_job))
            {
                // The line that says why gets louder.
                _note.AddToClassList("is-bold");
                UiSoundEvent.Send(this, UiSound.Reject);
                return;
            }
            if (second && !HasSecond)
            {
                _cards[1].Insist();
                return;
            }
            _gone = true;
            UiSoundEvent.Send(this, _room == null ? UiSound.Start : UiSound.Click);
            if (!_daily) _shell.Profile.Edit(profile => (profile.lastJob, profile.lastSecond) = (_job, second));
            if (_room == null)
            {
                _shell.PlayAs(_job, second);
                return;
            }
            _room.Choose(_job, second);
            _shell.Menu.CloseTop();
        }

        /// <summary>Digits reach no control of the interface, so they are read here.</summary>
        public override void OnFrame()
        {
            int digit = DigitKeys.Pressed(_cards.Length);
            if (digit >= 0) Take(digit == 1);
        }

        private VisualElement Focused => focusController?.focusedElement as VisualElement;

        /// <summary>The jobs on the left, their cards on the right.</summary>
        public override bool OnSide(int direction)
        {
            if (Focused is Row && direction > 0) Go(_cards[Preferred]);
            else if (Focused is CardChoice card)
            {
                int next = Array.IndexOf(_cards, card) + direction;
                if (next < 0 && _rows[_job] != null) Go(_rows[_job]);
                else if (next >= 0 && next < _cards.Length) Go(_cards[next]);
            }
            return true;
        }

        /// <summary>The way back stands below everything.</summary>
        public override bool OnRow(int direction)
        {
            VisualElement focused = Focused;
            if (focused == _back)
            {
                if (direction < 0) Go(Above ?? _cards[Preferred]);
            }
            else if (focused is Row row)
            {
                int next = Array.IndexOf(_rows, row) + direction;
                if (next >= 0 && next < _rows.Length) Go(_rows[next]);
                else if (direction > 0) Down(focused);
            }
            else if (direction > 0) Down(focused);
            return true;
        }

        private VisualElement Above { get; set; }

        private void Down(VisualElement from)
        {
            Above = from;
            Go(_back);
        }

        private static void Go(VisualElement target)
        {
            target.Focus();
            UiSoundEvent.Send(target, UiSound.Hover);
        }

        /// <summary>One job and who does it. Whoever stands on it sees him and his cards.</summary>
        internal sealed class Row : VisualElement
        {
            // Inside of the border of the focus.
            private const float FaceSize = RowHeight - 6f;

            private readonly int _id;
            private readonly Portrait _face = new Portrait(FaceSize);
            private readonly Label _who;
            private readonly GzIcon _tick = new GzIcon(Icon.None, 28f);

            public Row(int id, Action chosen, Action goOn)
            {
                _id = id;
                focusable = true;
                foreach (string name in new[] { "gz-control", "gz-panel", "is-solid", "gz-row", "gz-job" }) AddToClassList(name);
                _face.Set(id);
                Add(_face);
                VisualElement texts = UiKit.Block(this);
                texts.style.flexGrow = texts.style.flexShrink = 1f;
                texts.style.marginLeft = 16f;
                UiKit.Text(texts, "t-button", UiText.JobName(id));
                _who = UiKit.Text(texts, "t-body is-second gz-name");
                _tick.Set(Icon.Tick, Palette.Ink);
                Add(_tick);
                RegisterCallback<FocusEvent>(_ => chosen());
                RegisterCallback<NavigationSubmitEvent>(_ => goOn());
            }

            /// <param name="player">Who has it already, or null.</param>
            public void Set(bool chosen, string player)
            {
                EnableInClassList("is-on", chosen);
                UiKit.Show(_tick, chosen && player == null);
                _who.text = player == null ? UiText.Character(_id) : UiText.JobHeldBy(player);
                _face.style.unityBackgroundImageTintColor = player == null ? Color.white : Dimmed;
            }
        }

        /// <summary>Large, between the jobs and the cards: choosing the job chooses this person. He stands in the alley, behind his name.</summary>
        internal sealed class Hero : VisualElement
        {
            /// <summary>One frame at most, so that the style sheet sees both ends of the step.</summary>
            private const long StepInMs = 16;

            private readonly VisualElement _figure;
            private readonly Label _above, _name, _job;
            private int _shown = -1;

            public Hero()
            {
                pickingMode = PickingMode.Ignore;
                _figure = UiKit.Block(this, "gz-job__figure");
                VisualElement words = UiKit.Block(this, "gz-panel is-solid gz-job__words");
                _above = UiKit.Text(words, "t-small is-second gz-name");
                VisualElement line = UiKit.Block(words, "gz-row");
                _name = UiKit.Text(line, "t-title");
                _job = UiKit.Text(line, "t-label is-second");
                _job.style.marginLeft = 16f;
            }

            /// <param name="above">Whose he is.</param>
            public void Set(int id, string above, bool taken)
            {
                _above.text = above;
                _figure.style.unityBackgroundImageTintColor = taken ? Dimmed : Color.white;
                if (id == _shown) return;
                if (_shown >= 0)
                {
                    _figure.RemoveFromClassList("gz-figure-" + _shown);
                    // The next one steps in from the list.
                    _figure.AddToClassList("is-coming");
                    _figure.schedule.Execute(() => _figure.RemoveFromClassList("is-coming")).ExecuteLater(StepInMs);
                }
                _figure.AddToClassList("gz-figure-" + id);
                _shown = id;
                _name.text = UiText.Character(id).ToUpperInvariant();
                _job.text = UiText.JobName(id);
            }
        }

        /// <summary>A card of the job. While it is locked, what has to be done for it stands on its picture.</summary>
        internal sealed class CardChoice : VisualElement
        {
            private readonly CardFace _face;
            private readonly VisualElement _plate;
            private readonly Label _why, _new;

            /// <summary>It can be taken now.</summary>
            public bool IsFree { get; private set; }
            public bool HasFocus { get; private set; }
            public Action FocusChanged { get; set; }

            public CardChoice(float tilt, Action chosen)
            {
                focusable = true;
                AddToClassList("gz-control");
                AddToClassList("gz-card-button");
                Add(_face = new CardFace(true, tilt: tilt));
                _plate = UiKit.Block(this, "gz-job__lock");
                var sign = new GzIcon(Icon.None, 64f);
                sign.Set(Icon.Lock, Palette.Text);
                _plate.Add(sign);
                _why = UiKit.Text(_plate, "t-body is-bold is-wrapped is-center");
                _new = UiKit.Text(this, "t-label gz-job__new", UiText.NewJobCard);
                RegisterCallback<FocusEvent>(_ => Stand(true));
                RegisterCallback<BlurEvent>(_ => Stand(false));
                RegisterCallback<ClickEvent>(_ => chosen());
                RegisterCallback<NavigationSubmitEvent>(_ => chosen());
            }

            private void Stand(bool here)
            {
                HasFocus = here;
                FocusChanged?.Invoke();
            }

            /// <param name="locked">What has to be done for it, or null.</param>
            /// <param name="taken">Somebody else has the job.</param>
            /// <param name="fresh">The last run has opened it.</param>
            public void Set(CardId card, MatchConfig config, string locked, bool taken, bool fresh)
            {
                _face.Set(card, config);
                IsFree = locked == null && !taken;
                // In the shade, but what it does can still be read: it is a reason to win.
                EnableInClassList("is-shaded", !IsFree);
                UiKit.Show(_plate, locked != null);
                UiKit.Show(_new, fresh && locked == null);
                _why.text = locked ?? "";
                _plate.RemoveFromClassList("is-loud");
                FocusChanged?.Invoke();
            }

            /// <summary>Not yet: the line that says why gets louder.</summary>
            public void Insist()
            {
                _plate.AddToClassList("is-loud");
                UiSoundEvent.Send(this, UiSound.Reject);
            }
        }
    }
}
