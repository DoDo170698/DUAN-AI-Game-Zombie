using System;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The picture of a card in the ink of its rarity. A rare card was printed twice, the second time a little to the right.
    /// Paper, ink and pictures are in GameZombie.uss.
    /// </summary>
    internal sealed class CardPicture : VisualElement
    {
        private static readonly string[] RarityClasses = { "is-common", "is-rare", "is-unique" };
        /// <summary>In the order of CardId.</summary>
        private static readonly string[] PictureClasses =
        {
            "gz-picture-none", "gz-picture-c01", "gz-picture-c07", "gz-picture-c08", "gz-picture-c12", "gz-picture-c13", "gz-picture-c14", "gz-picture-c15",
            "gz-picture-d1", "gz-picture-d2", "gz-picture-d5", "gz-picture-c02", "gz-picture-c03", "gz-picture-c04", "gz-picture-c05", "gz-picture-c06",
            "gz-picture-c09", "gz-picture-c10", "gz-picture-c11", "gz-picture-c16", "gz-picture-d3", "gz-picture-d4", "gz-picture-d6", "gz-picture-d7", "gz-picture-d8"
        };

        private readonly VisualElement _second, _first;
        private CardId _card;

        /// <param name="shift">How far the second print of a rare card misses the first.</param>
        public CardPicture(float shift)
        {
            pickingMode = PickingMode.Ignore;
            _second = UiKit.Block(this, "gz-print is-second-ink");
            _second.style.left = shift;
            _second.style.right = -shift;
            _first = UiKit.Block(this, "gz-print");
        }

        public void Set(CardDef card)
        {
            if (card.id == _card) return;
            foreach (VisualElement print in new[] { _first, _second })
            {
                print.RemoveFromClassList(PictureClasses[(int)_card]);
                print.AddToClassList(PictureClasses[(int)card.id]);
            }
            _card = card.id;
            UiKit.Show(_second, card.rarity == CardRarity.Rare);
        }

        /// <summary>Paper and ink for everything inside.</summary>
        public static void Dress(VisualElement element, CardRarity rarity)
        {
            for (int i = 0; i < RarityClasses.Length; i++) element.EnableInClassList(RarityClasses[i], i == (int)rarity);
        }

        /// <summary>The dots of a rarity, one to three.</summary>
        public static VisualElement Dots(VisualElement parent)
        {
            VisualElement dots = UiKit.Block(parent, "gz-row");
            for (int i = 0; i < RarityClasses.Length; i++) UiKit.Block(dots, "gz-dot");
            return dots;
        }

        public static void Count(VisualElement dots, CardRarity rarity)
        {
            for (int i = 0; i < dots.childCount; i++) UiKit.Show(dots[i], i <= (int)rarity);
        }

        /// <summary>The double line around a card of the whole team.</summary>
        public static VisualElement TeamBorder(VisualElement parent)
        {
            VisualElement outer = UiKit.Block(parent, "gz-card__border");
            UiKit.Block(outer, "gz-card__border is-inner");
            return outer;
        }
    }

    /// <summary>
    /// A card as a bill pasted on an alley wall: tall in the menu, small during a match (roguelite-run/04-ui-spec.md section 1).
    /// All places and sizes are in GameZombie.uss.
    /// </summary>
    internal sealed class CardFace : VisualElement
    {
        // The small card uses the tall paper: its middle is squeezed, the torn edges are not.
        private const int PaperTop = 120, PaperBottom = 192;
        private const float SmallScale = 330f / 720f;

        private readonly CardPicture _picture;
        private readonly VisualElement _dots, _border, _stamp;
        private readonly GzIcon _groupIcon;
        private readonly Label _group, _rarity, _name, _effect, _price;
        private CardId _card;
        private CardGroup _groupShown;
        private bool _busy;
        private MatchConfig _config;

        /// <param name="tilt">Degrees. Only the sheet leans, the words stay straight.</param>
        public CardFace(bool tall, string key = null, float tilt = 0f) : this(tall, key == null ? null : () => key, tilt) { }

        /// <param name="key">What to press for this card. Null shows none.</param>
        public CardFace(bool tall, Func<string> key, float tilt = 0f)
        {
            AddToClassList("gz-card");
            AddToClassList(tall ? "is-tall" : "is-small");
            pickingMode = PickingMode.Ignore;
            VisualElement sheet = UiKit.Block(this, "gz-card__sheet");
            sheet.style.rotate = new Rotate(tilt);
            VisualElement paper = UiKit.Block(sheet, "gz-card__paper");
            if (!tall)
            {
                paper.style.unitySliceTop = PaperTop;
                paper.style.unitySliceBottom = PaperBottom;
                paper.style.unitySliceScale = SmallScale;
            }
            UiKit.Block(sheet, "gz-card__strip");
            _picture = new CardPicture(tall ? 4f : 1f);
            _picture.AddToClassList("gz-card__picture");
            _border = CardPicture.TeamBorder(sheet);

            VisualElement head = UiKit.Block(this, "gz-card__head gz-row");
            if (tall)
            {
                sheet.Add(_picture);
                _groupIcon = new GzIcon(Icon.None, 28f);
                head.Add(_groupIcon);
                _group = UiKit.Text(head, "t-label");
                UiKit.Block(head).style.flexGrow = 1f;
                _rarity = UiKit.Text(head, "t-label");
                _dots = CardPicture.Dots(head);
                _name = UiKit.Text(this, "gz-card__name");
                _stamp = UiKit.Block(sheet, "gz-card__stamp");
                UiKit.Text(_stamp, "t-label", UiText.TeamStamp);
            }
            else
            {
                if (key != null) Key = UiKit.Key(head, key, 8f);
                head.Add(_picture);
                VisualElement texts = UiKit.Block(head);
                _name = UiKit.Text(texts, "gz-card__name");
                VisualElement line = UiKit.Block(texts, "gz-row");
                _groupIcon = new GzIcon(Icon.None, 22f);
                line.Add(_groupIcon);
                _group = UiKit.Text(line, "t-small");
                _dots = CardPicture.Dots(line);
            }
            _group.style.marginLeft = 6f;
            _dots.style.marginLeft = 6f;
            _effect = UiKit.Text(this, "gz-card__effect");
            VisualElement price = UiKit.Block(this, "gz-card__price gz-row");
            UiKit.Text(price, "t-label", UiText.Price).style.marginRight = 10f;
            _price = UiKit.Text(price, "gz-card__cost is-bold");
            // The sentences of some cards name a key.
            UiKit.FollowKeys(this, () =>
            {
                if (_config != null) _effect.text = UiText.NoLoneWord(UiText.CardEffect(_card, _config));
            });
        }

        public CardId Card => _card;
        public KeySign Key { get; }

        public void Set(CardId id, MatchConfig config)
        {
            CardDef card = config.Cards.Find(id);
            style.visibility = card != null ? Visibility.Visible : Visibility.Hidden;
            if (card == null || id == _card) return;
            _card = id;
            _config = config;
            CardPicture.Dress(this, card.rarity);
            _picture.Set(card);
            CardPicture.Count(_dots, card.rarity);
            UiKit.Show(_border, card.team);
            if (_stamp != null) UiKit.Show(_stamp, card.team);
            _groupIcon.Set(Icon.Loud + (int)card.group, Palette.CardInk(card.rarity));
            _groupShown = card.group;
            if (_rarity != null) _rarity.text = UiText.Rarity(card.rarity);
            _name.text = UiText.Card(id);
            _effect.text = UiText.NoLoneWord(UiText.CardEffect(id, config));
            _price.text = UiText.NoLoneWord(UiText.CardPrice(id, config));
            _busy = true;
            Busy(false);
        }

        /// <summary>The match has not answered yet.</summary>
        public void Busy(bool busy)
        {
            if (busy == _busy) return;
            _busy = busy;
            _group.text = busy ? UiText.Taking : UiText.Group(_groupShown);
            UiKit.Show(_groupIcon, !busy);
            UiKit.Show(_dots, !busy);
        }
    }
}
