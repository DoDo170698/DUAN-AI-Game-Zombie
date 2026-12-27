using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>A card cut down to a square: in the row of the HUD and in the results.</summary>
    internal sealed class CardCell : VisualElement
    {
        /// <summary>In a hand.</summary>
        private const float Largest = 44f, Gap = 4f;

        private readonly CardPicture _picture = new CardPicture(1f);
        private readonly VisualElement _dots, _border;
        private float _size;

        public CardCell(CardDef card, float size)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("gz-cell");
            CardPicture.Dress(this, card.rarity);
            _picture.AddToClassList("gz-cell__picture");
            Add(_picture);
            _picture.Set(card);
            _border = CardPicture.TeamBorder(this);
            UiKit.Show(_border, card.team);
            _dots = CardPicture.Dots(this);
            _dots.AddToClassList("gz-cell__dots");
            CardPicture.Count(_dots, card.rarity);
            Resize(size);
        }

        /// <summary>One size for the hands of several people, in which the fullest of them fits.</summary>
        public static float SizeFor(uint[] hands, CardConfig cards, float width)
        {
            int most = 1;
            foreach (uint owned in hands)
            {
                int count = 0;
                foreach (CardDef card in cards.cards) if ((owned & CardOffers.Bit(card.id)) != 0u) count++;
                most = Mathf.Max(most, count);
            }
            return Mathf.Min(Largest, Mathf.Floor((width + Gap) / most) - Gap);
        }

        /// <summary>The cards of one hand side by side.</summary>
        public static void Lay(VisualElement row, uint owned, CardConfig cards, float size)
        {
            foreach (CardDef card in cards.cards)
            {
                if ((owned & CardOffers.Bit(card.id)) == 0u) continue;
                var cell = new CardCell(card, size);
                cell.style.marginRight = Gap;
                row.Add(cell);
            }
        }

        public void Resize(float size)
        {
            if (size == _size) return;
            _size = size;
            style.width = style.height = size;
        }
    }
}
