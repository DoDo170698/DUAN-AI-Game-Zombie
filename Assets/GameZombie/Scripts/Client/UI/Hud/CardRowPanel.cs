using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// H15: the cards of the team and of the player, right above the guns, and before them a reminder while a pick is open
    /// (roguelite-run/04-ui-spec.md section 3).
    /// </summary>
    internal sealed class CardRowPanel : VisualElement
    {
        private const float Top = 732f, Large = 56f, Small = 44f, Gap = 6f, GroupGap = 14f, IdleOpacity = 0.7f, WordsSeconds = 30f, ReadySeconds = 0.5f, Bar = 4f;
        /// <summary>With more cards than this they get smaller.</summary>
        private const int RoomForLarge = 5;

        private sealed class Slot
        {
            public CardDef Card;
            public CardCell Cell;
            public VisualElement Key, Active;
            public Label Seconds;
            public GzBar Left;
            public Shade Cover;
            public int SecondsShown = -1;
            public float ReadyLeft;
            public bool Cooling;
            public Color Border;
        }

        /// <summary>Ink over the part of a cooldown that is still to come, like the face of a clock.</summary>
        private sealed class Shade : VisualElement
        {
            private const float Step = 1f / 90f;
            private float _left;

            public Shade()
            {
                this.StretchToParentSize();
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void Set(float left)
            {
                left = Mathf.Clamp01(left);
                if (Mathf.Abs(left - _left) < Step && left > 0f == _left > 0f) return;
                _left = left;
                MarkDirtyRepaint();
            }

            private void Draw(MeshGenerationContext context)
            {
                if (_left <= 0f) return;
                Painter2D p = context.painter2D;
                Vector2 center = contentRect.center;
                p.fillColor = Palette.Fade(Palette.Ink, 0.6f);
                p.BeginPath();
                p.MoveTo(center);
                // Larger than the cell, which cuts it square.
                p.Arc(center, contentRect.width, 270f - 360f * _left, 270f);
                p.ClosePath();
                p.Fill();
            }
        }

        private readonly Slot[] _slots = new Slot[System.Enum.GetValues(typeof(CardId)).Length];
        private readonly VisualElement _reminder;
        private readonly Label _words, _turns;
        private (uint, uint) _owned = (uint.MaxValue, uint.MaxValue);
        private (int, bool, bool) _reminded = (-1, false, false);
        private float _remindedFor;
        private int _openTurns;

        public CardRowPanel()
        {
            UiKit.At(this, right: 0f, top: Top, height: Large);
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.FlexEnd;
            _reminder = UiKit.Block(this, "gz-panel gz-row");
            _reminder.style.height = Small;
            _reminder.style.paddingLeft = _reminder.style.paddingRight = 10f;
            UiKit.Key(_reminder, () => UiText.BoardKey, 10f);
            _words = UiKit.Text(_reminder, "t-small is-bold", UiText.ChooseCard);
            _words.style.marginRight = 10f;
            _turns = UiKit.Text(_reminder, "t-label is-warn");
        }

        /// <summary>Picks the player could make now: own turns, and votes that were not cast yet.</summary>
        public static int OpenPicks(IMatchView view, int playerId)
        {
            ref readonly TeamCardState team = ref view.Cards.Team;
            return view.Cards.Hand(playerId).Turns + (team.Offer.Number != 0 ? team.Turns - (team.VoteOf(playerId) != 0 ? 1 : 0) : 0);
        }

        public void Refresh(HudContext hud, bool visible)
        {
            UiKit.Show(this, visible);
            if (!visible) return;
            ref readonly HandState hand = ref hud.View.Cards.Hand(hud.PlayerId);
            uint team = hud.View.Cards.Team.Owned;
            Remind(hud);
            if (UiKit.Changed(ref _owned, (hand.Owned, team))) Arrange(hud.View.Config.Cards, hand.Owned, team);
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i] != null && _slots[i].Cell.parent != null) Refresh(_slots[i], hud, hand);
        }

        private void Remind(HudContext hud)
        {
            int open = OpenPicks(hud.View, hud.PlayerId);
            _remindedFor = open > _openTurns ? 0f : _remindedFor + hud.Dt;
            _openTurns = open;
            // The board itself says how many there are.
            bool shown = open > 0 && !hud.BoardOpen, words = WordsStay(hud.View, _remindedFor);
            if (!UiKit.Changed(ref _reminded, (open, shown, words))) return;
            UiKit.Show(_reminder, shown);
            UiKit.Show(_words, words);
            _turns.text = open.ToString();
        }

        /// <summary>In the safe room the team waits for these cards, so there the words do not go away.</summary>
        internal static bool WordsStay(IMatchView view, float remindedFor) => view.Match.Phase == MatchPhase.SafeRoom || remindedFor < WordsSeconds;

        /// <summary>From the left: the cards of the team, a gap, the player's own.</summary>
        private void Arrange(CardConfig config, uint own, uint team)
        {
            int count = 0;
            foreach (Slot slot in _slots) slot?.Cell.RemoveFromHierarchy();
            foreach (CardDef card in config.cards) if (((own | team) & (1u << (int)card.id)) != 0u) count++;
            float size = count > RoomForLarge ? Small : Large;
            for (int pass = 0; pass < 2; pass++)
            {
                bool first = true;
                foreach (CardDef card in config.cards)
                {
                    if (card.team != (pass == 0) || ((pass == 0 ? team : own) & (1u << (int)card.id)) == 0u) continue;
                    Slot slot = _slots[(int)card.id] ??= Create(card);
                    slot.Cell.Resize(size);
                    slot.Cell.style.marginLeft = first ? GroupGap : Gap;
                    Add(slot.Cell);
                    first = false;
                }
            }
        }

        private static Slot Create(CardDef card)
        {
            var slot = new Slot { Card = card, Cell = new CardCell(card, Large), Cover = new Shade(), Left = new GzBar(Bar) };
            VisualElement inside = UiKit.Block(slot.Cell, "gz-cell__inside");
            inside.Add(slot.Cover);
            slot.Left.style.backgroundColor = Palette.Ink;
            inside.Add(UiKit.At(slot.Left, left: 0f, right: 0f, bottom: 0f));
            slot.Active = UiKit.Block(slot.Cell, "gz-cell__active");
            VisualElement middle = UiKit.At(UiKit.Block(slot.Cell), 0f, 0f, 0f, 0f);
            middle.style.alignItems = Align.Center;
            middle.style.justifyContent = Justify.Center;
            slot.Seconds = UiKit.Text(middle, "gz-cell__seconds is-plated");
            VisualElement above = UiKit.At(UiKit.Block(slot.Cell), 0f, right: 0f);
            above.style.top = -30f;
            above.style.alignItems = Align.Center;
            slot.Key = UiKit.Key(above, () => UiText.WhistleKey, 0f);
            slot.Key.AddToClassList("is-small-key");
            return slot;
        }

        private static void Refresh(Slot slot, HudContext hud, in HandState hand)
        {
            CardConfig cards = hud.View.Config.Cards;
            CardId id = slot.Card.id;
            ref readonly TeamCardState team = ref hud.View.Cards.Team;
            // How much is left of what works for a few seconds.
            float runs = id == CardId.C01 ? hand.LureLeft / cards.lureSeconds : id == CardId.D6 ? team.HornLeft / cards.hornSeconds : id == CardId.D8 ? team.SpreeLeft / cards.spreeSeconds : 0f;
            bool whistle = id == CardId.C01, luring = runs > 0f;
            float left = luring ? 0f : whistle ? hand.LureCooldownLeft : id == CardId.C07 ? hand.BlockCooldownLeft : 0f;
            bool cooling = left > 0f, active = !luring && !cooling && CardRules.IsActiveNow(hud.View, hud.PlayerId, id);
            if (slot.Cooling && !cooling) slot.ReadyLeft = ReadySeconds;
            slot.Cooling = cooling;
            slot.ReadyLeft -= hud.Dt;

            slot.Cell.style.opacity = luring || cooling || active || whistle || slot.ReadyLeft > 0f ? 1f : IdleOpacity;
            UiKit.Show(slot.Key, whistle && !luring && !cooling);
            UiKit.Show(slot.Active, active);
            UiKit.Show(slot.Left, luring);
            if (luring) slot.Left.Set(runs, Palette.Warn);
            slot.Cover.Set(cooling ? left / (whistle ? cards.lureCooldown : cards.blockCooldown) : 0f);
            UiKit.Show(slot.Seconds.parent, cooling);
            if (cooling && UiKit.Changed(ref slot.SecondsShown, Mathf.CeilToInt(left))) slot.Seconds.text = slot.SecondsShown.ToString();

            if (id == CardId.C16)
            {
                // How long the one in the light stays slow.
                UiKit.Show(slot.Left, hand.LampLeft > 0f);
                slot.Left.Set(hand.LampLeft / cards.lampSlowSeconds, Palette.Warn);
            }

            Color border = luring ? Palette.Warn : slot.ReadyLeft > 0f ? Palette.Text : Color.clear;
            if (border == slot.Border) return;
            slot.Border = border;
            IStyle style = slot.Cell.style;
            style.borderTopColor = style.borderBottomColor = style.borderLeftColor = style.borderRightColor = border;
        }
    }
}
