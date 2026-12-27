using System;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// What the next match starts with. It stays the same until that match begins, so going back to the menu does not deal new
    /// cards.
    /// </summary>
    internal sealed class OpeningDraw
    {
        public ulong Seed;
        /// <summary>The player has already asked for three other cards; the match gives no second chance.</summary>
        public bool Changed;
        /// <summary>None until the player picks one.</summary>
        public CardId Card;
        /// <summary>Who the player will be.</summary>
        public int Survivor;
    }

    /// <summary>Three cards before the match loads; one goes along (roguelite-run/04-ui-spec.md section 2.1).</summary>
    internal sealed class OpeningScreen : GzScreen
    {
        // The second half of a double click on "Play" lands on the first card.
        private const float LockSeconds = 0.25f;
        private static readonly float[] Tilts = { -2f, 1f, -1f };

        private readonly GameShell _shell;
        /// <summary>Of the match that comes: a card that is still locked is not among the three.</summary>
        private readonly MatchConfig _rules;
        private readonly CardButton[] _cards = new CardButton[Tilts.Length];
        private readonly GzButton _change;
        private readonly VisualElement _changeKey;
        private readonly float _opened = Time.unscaledTime;
        private bool _gone;

        public OpeningScreen(GameShell shell)
        {
            _shell = shell;
            _rules = shell.NextRules;
            style.backgroundColor = Palette.Ink;
            if (shell.MenuBackdrop != null) Add(new Backdrop(shell.MenuBackdrop, column: false, still: true));
            UiKit.Plate(UiKit.CentredRow(this, 96f), "t-title", UiText.PickOpening).parent.parent.style.alignSelf = Align.Center;

            VisualElement row = UiKit.CentredRow(this, 217f);
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            for (int i = 0; i < _cards.Length; i++)
            {
                int place = i;
                VisualElement column = UiKit.Block(row);
                column.style.alignItems = Align.Center;
                column.style.marginLeft = column.style.marginRight = 21f;
                column.Add(_cards[i] = new CardButton(Tilts[i], () => Take(place)));
                VisualElement key = UiKit.Key(column, () => UiText.ForPad ? null : (place + 1).ToString(), 0f);
                key.style.marginTop = 13f;
                key.style.backgroundColor = Palette.Scrim;
            }
            VisualElement buttons = UiKit.CentredRow(this, 860f);
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.Center;
            _change = UiKit.Button(buttons, UiText.ChangeCards, Change);
            _change.style.marginRight = 32f;
            _changeKey = UiKit.Key(_change.Face, () => UiText.OpeningRerollKey, 0f);
            _changeKey.style.marginLeft = 14f;
            UiKit.Button(buttons, UiText.Back, shell.Menu.CloseTop, sound: UiSound.Back);
            UiKit.Text(UiKit.CentredRow(this, 964f), "t-small is-second is-plated", UiText.Odds(_rules.Cards));
            FirstFocus = _cards[0];
            Deal();
        }

        private CardOffer Offer =>
            CardOffers.Personal(_shell.Opening.Seed, _shell.Opening.Survivor, 0, _shell.Opening.Changed ? 1 : 0, 0u, _rules.Cards);

        private void Deal()
        {
            CardOffer offer = Offer;
            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i].Face.Set(offer[i], _rules);
                _cards[i].SetEnabled(offer[i] != CardId.None);
            }
            bool changed = _shell.Opening.Changed;
            _change.Title = changed ? UiText.CardsChanged : UiText.ChangeCards;
            _change.SetEnabled(!changed && _rules.Roguelite.rerollsPerMatch > 0);
            UiKit.Show(_changeKey, _change.enabledSelf);
        }

        private void Change()
        {
            if (_shell.Opening.Changed || _rules.Roguelite.rerollsPerMatch == 0) return;
            _shell.Opening.Changed = true;
            Deal();
            _cards[0].Focus();
        }

        private void Take(int place)
        {
            CardId card = Offer[place];
            if (_gone || card == CardId.None || Time.unscaledTime - _opened < LockSeconds) return;
            _gone = true;
            UiSoundEvent.Send(this, UiSound.Start);
            _shell.PlayWith(card);
        }

        /// <summary>Digits and letters reach no control of the interface, so they are read here.</summary>
        public override void OnFrame()
        {
            int digit = DigitKeys.Pressed(_cards.Length);
            if (digit >= 0) Take(digit);
            if (_shell.Devices.ChangesCards && _change.enabledSelf)
            {
                UiSoundEvent.Send(this, UiSound.Click);
                Change();
            }
        }

        /// <summary>A card that can be picked with the mouse or the keyboard.</summary>
        private sealed class CardButton : VisualElement
        {
            public readonly CardFace Face;

            public CardButton(float tilt, Action chosen)
            {
                focusable = true;
                AddToClassList("gz-control");
                AddToClassList("gz-card-button");
                Add(Face = new CardFace(true, tilt: tilt));
                RegisterCallback<ClickEvent>(_ => chosen());
                RegisterCallback<NavigationSubmitEvent>(_ => chosen());
            }
        }
    }
}
