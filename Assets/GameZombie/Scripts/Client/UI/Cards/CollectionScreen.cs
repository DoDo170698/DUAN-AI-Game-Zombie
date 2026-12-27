using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// Every card of the game: what it does, whether the player has it and what is left to do for it
    /// (roguelite-run/04-ui-spec.md section 7.4).
    /// </summary>
    internal sealed class CollectionScreen : GzScreen
    {
        private readonly GameShell _shell;
        private readonly CardGrid _grid;
        private readonly CardFace _face = new CardFace(tall: true);
        private readonly Label _line, _count, _note;
        private readonly VisualElement _progress;
        private readonly GzBar _bar = new GzBar(12f);

        /// <param name="first">The card that is chosen when the screen opens. None for a new one, or else the first of all.</param>
        public CollectionScreen(GameShell shell, CardId first = CardId.None)
        {
            _shell = shell;
            UiKit.KeepWidth(this, hasNarrow: true);
            style.backgroundColor = Palette.Ink;
            if (shell.MenuBackdrop != null) Add(new Backdrop(shell.MenuBackdrop, column: false, still: true));
            CardConfig config = shell.Config.Cards;
            CardDef[] cards = config.cards.Where(card => card.enabled).OrderBy(card => card.team).ThenBy(card => card.id.ToString(), StringComparer.Ordinal).ToArray();
            uint own = shell.OwnCards, unseen = shell.NewCards;

            VisualElement head = UiKit.At(UiKit.Block(this, "gz-row gz-edge"), top: 72f);
            UiKit.Plate(head, "t-title", UiText.CollectionPlate);
            UiKit.Text(head, "t-title is-plated", UiText.CardsOpen(cards.Count(card => (own & CardOffers.Bit(card.id)) != 0u), cards.Length)).style.marginLeft = 24f;

            Add(_grid = new CardGrid(cards, own, unseen, config, shell.Profile.Current.progress, Select));
            FirstFocus = _grid;
            UiKit.At(UiKit.Button(this, UiText.Back, shell.Menu.CloseTop, "gz-edge", UiSound.Back), top: 920f, width: 280f);

            VisualElement side = UiKit.At(UiKit.Block(this, "gz-cards__side"), top: 176f);
            side.Add(_face);
            VisualElement words = UiKit.Block(side, "gz-panel gz-cards__words");
            _line = UiKit.Text(words, "t-body is-bold is-wrapped");
            _progress = UiKit.Block(words, "gz-row");
            _bar.AddToClassList("gz-cards__bar");
            _progress.Add(_bar);
            _count = UiKit.Text(_progress, "t-button");
            _note = UiKit.Text(words, "t-small is-second is-wrapped", UiText.ChallengeNote);

            if (first == CardId.None) first = cards.FirstOrDefault(card => (unseen & CardOffers.Bit(card.id)) != 0u)?.id ?? CardId.None;
            _grid.Choose(Mathf.Max(0, Array.FindIndex(cards, card => card.id == first)));
        }

        private void Select(CardId card)
        {
            uint bit = CardOffers.Bit(card);
            ChallengeProgress done = _shell.Profile.Current.progress;
            bool open = (_shell.OwnCards & bit) != 0u, fresh = (_shell.NewCards & bit) != 0u;
            _face.Set(card, _shell.Config);
            UiKit.Show(_progress, !open);
            UiKit.Show(_note, !open);
            if (open) _line.text = fresh ? UiText.CardNew : UiText.CardOpen;
            else
            {
                CardUnlock unlock = CardUnlocks.Of(card, _shell.Config.Cards);
                _line.text = UiText.Challenge(unlock, _shell.Config.Cards);
                _count.text = UiText.ChallengeCount(unlock, done);
                _bar.Set((float)done.Of(unlock.challenge) / unlock.count, Palette.Text);
            }
            if (fresh) _shell.Profile.Edit(profile => profile.cardsSeen |= bit);
        }

        public override bool TabLeavesLists => true;
        public override bool OnRow(int direction) => focusController?.focusedElement == _grid && _grid.Row(direction);
    }

    /// <summary>All cards, eight in a row, those of the team by themselves. One stop for the focus; the arrows choose.</summary>
    internal sealed class CardGrid : VisualElement, IAdjustable
    {
        private const int Columns = 8;

        private readonly CardDef[] _cards;
        private readonly VisualElement[] _tiles;
        private readonly Action<CardId> _chosen;
        /// <summary>How many cards for one survivor come first.</summary>
        private readonly int _personal;
        private int _index = -1;

        /// <param name="cards">Those of the team last.</param>
        /// <param name="own">One bit per card, as the other two.</param>
        public CardGrid(CardDef[] cards, uint own, uint unseen, CardConfig config, ChallengeProgress done, Action<CardId> chosen)
        {
            _cards = cards;
            _chosen = chosen;
            _personal = cards.Count(card => !card.team);
            focusable = true;
            foreach (string name in new[] { "gz-control", "gz-edge", "gz-cards" }) AddToClassList(name);
            UiKit.At(UiKit.Text(this, "t-label is-plated", UiText.PersonalCards), left: 0f, top: 0f);
            VisualElement personal = UiKit.At(UiKit.Block(this, "gz-cards__tiles"), left: 0f, top: 43f);
            UiKit.At(UiKit.Text(this, "t-label is-plated", UiText.CardsOfTeam), left: 0f, top: 428f);
            VisualElement team = UiKit.At(UiKit.Block(this, "gz-cards__tiles"), left: 0f, top: 471f);
            _tiles = new VisualElement[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                int place = i;
                uint bit = CardOffers.Bit(cards[i].id);
                _tiles[i] = Tile(cards[i].team ? team : personal, cards[i], (own & bit) != 0u, (unseen & bit) != 0u, config, done);
                _tiles[i].RegisterCallback<ClickEvent>(_ => Choose(place));
            }
        }

        private static VisualElement Tile(VisualElement parent, CardDef card, bool open, bool unseen, CardConfig config, in ChallengeProgress done)
        {
            VisualElement tile = UiKit.Block(parent, "gz-tile" + (open ? "" : " is-locked"), picked: true);
            CardPicture.Dress(tile, card.rarity);
            VisualElement frame = UiKit.Block(tile, "gz-tile__frame");
            var picture = new CardPicture(1f);
            picture.StretchToParentSize();
            picture.Set(card);
            frame.Add(picture);
            VisualElement name = UiKit.Block(tile, "gz-tile__name");
            UiKit.Text(name, "t-small is-center is-wrapped", UiText.Card(card.id));
            if (card.team) CardPicture.TeamBorder(tile);
            if (!open)
            {
                picture.style.opacity = 0.25f;
                var icon = new GzIcon(Icon.None, 32f);
                icon.Set(Icon.Lock, Palette.Ink);
                icon.AddToClassList("gz-tile__lock");
                frame.Add(icon);
                CardUnlock unlock = CardUnlocks.Of(card.id, config);
                var bar = new GzBar(6f);
                bar.style.backgroundColor = Palette.Fade(Palette.Ink, 0.45f);
                bar.Set((float)done.Of(unlock.challenge) / unlock.count, Palette.Text);
                frame.Add(UiKit.At(bar, left: 0f, right: 0f, bottom: 0f));
            }
            else if (unseen) UiKit.Text(UiKit.Block(tile, "gz-tile__stamp"), "t-small is-bold is-ink", UiText.NewStamp);
            return tile;
        }

        public void Adjust(int direction) => Choose(Mathf.Clamp(_index + direction, 0, _cards.Length - 1));

        public void Choose(int index)
        {
            if (index == _index || index >= _cards.Length) return;
            bool byPlayer = _index >= 0;
            if (byPlayer) _tiles[_index].RemoveFromClassList("is-on");
            _index = index;
            _tiles[index].AddToClassList("is-on");
            // He looks at it now, so it is no longer new.
            _tiles[index].Q(className: "gz-tile__stamp")?.RemoveFromHierarchy();
            if (byPlayer) UiSoundEvent.Send(this, UiSound.Hover);
            _chosen(_cards[index].id);
        }

        /// <returns>False at the top and at the bottom, where the arrows go on to the next control.</returns>
        public bool Row(int direction)
        {
            int personalRows = (_personal + Columns - 1) / Columns, rows = personalRows + (_cards.Length - _personal + Columns - 1) / Columns;
            bool team = _index >= _personal;
            int place = team ? _index - _personal : _index, column = place % Columns, row = place / Columns + (team ? personalRows : 0) + direction;
            if (row < 0 || row >= rows) return false;
            Choose(row < personalRows ? Mathf.Min(row * Columns + column, _personal - 1) : Mathf.Min(_personal + (row - personalRows) * Columns + column, _cards.Length - 1));
            return true;
        }
    }
}
