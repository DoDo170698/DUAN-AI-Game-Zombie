using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The cards on offer, low on the screen while the match goes on (roguelite-run/04-ui-spec.md section 2.3). Draws what
    /// CardBoardLogic says and what the match knows; nothing here decides anything.
    /// </summary>
    internal sealed class CardBoard : VisualElement
    {
        private const float Width = 1014f, HeadHeight = 40f, CardTop = 44f, CardStep = 342f, CardWidth = 330f, CardHeight = 304f, Height = CardTop + CardHeight;
        /// <summary>From the upper edge of the HUD.</summary>
        private const float Top = 636f;
        // Between the panels of the player's health and guns; only on narrow screens is there less room than the board needs.
        private const float SidePanel = 405f, SmallestScale = 0.8f, FlashSeconds = 0.15f;

        private sealed class Place
        {
            public VisualElement Box, Frame;
            public CardFace Face;
            public GzIcon Tick;
            public Label Voters;
        }

        private sealed class Mate
        {
            public Label Name, Job, Bot, None;
            /// <summary>Two columns. A whole run gives seven cards.</summary>
            public readonly VisualElement[] Rows = new VisualElement[8];
            public (uint, bool, string, bool) Shown = (uint.MaxValue, false, null, false);
        }

        private readonly VisualElement _sheet, _reroll, _rerollKey, _cards, _team;
        private readonly Label _title, _rerollText, _note, _other;
        private readonly Place[] _places = new Place[3];
        private readonly Mate[] _mates = new Mate[6];
        private (BoardPage, int, int, int, uint, bool, int) _headShown = (BoardPage.Team, -1, -1, -1, 0u, false, -1);
        private (int, int) _votesShown = (-1, -1);
        private float _scale = 1f;
        /// <summary>The card a gamepad stands on.</summary>
        private int _chosen;

        public CardBoard()
        {
            UiKit.At(this, 0f, Top, 0f, height: Height);
            pickingMode = PickingMode.Ignore;
            style.alignItems = Align.Center;
            _sheet = UiKit.Block(this);
            _sheet.style.width = Width;
            _sheet.style.height = Height;
            _sheet.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(100f));

            VisualElement head = UiKit.At(UiKit.Block(_sheet, "gz-panel gz-row"), 0f, 0f, width: Width, height: HeadHeight);
            head.style.paddingLeft = head.style.paddingRight = 16f;
            _title = UiKit.Text(head, "t-label");
            _reroll = UiKit.Block(head, "gz-row");
            _reroll.style.marginLeft = 28f;
            _rerollKey = UiKit.Key(_reroll, () => UiText.RerollKey, 8f);
            _rerollKey.style.height = 32f;
            _rerollText = UiKit.Text(_reroll, "t-small");
            _note = UiKit.Text(head, "t-small");
            _note.style.marginLeft = 28f;
            UiKit.Block(head).style.flexGrow = 1f;
            _other = UiKit.Text(head, "t-small is-second");

            _cards = UiKit.At(UiKit.Block(_sheet), 0f, CardTop, width: Width, height: CardHeight);
            for (int i = 0; i < _places.Length; i++) _places[i] = CreatePlace(i);
            _team = UiKit.At(UiKit.Block(_sheet), 0f, CardTop, width: Width, height: CardHeight);
            for (int i = 0; i < _mates.Length; i++) _mates[i] = CreateMate(i);
            UiKit.Show(this, false);
        }

        private Place CreatePlace(int index)
        {
            var place = new Place { Box = UiKit.At(UiKit.Block(_cards), index * CardStep, 0f, width: CardWidth, height: CardHeight), Face = new CardFace(false, () => !UiText.ForPad ? UiText.CardKey(index) : index == _chosen ? UiText.PadTakes : null) };
            place.Box.Add(place.Face);
            place.Frame = UiKit.Block(place.Box, "gz-card__frame");
            place.Tick = UiKit.At(new GzIcon(Icon.Tick, 36f), right: 12f, top: 8f);
            place.Box.Add(place.Tick);
            VisualElement row = UiKit.At(UiKit.Block(place.Box), 0f, CardHeight + 2f, 0f);
            row.style.alignItems = Align.Center;
            place.Voters = UiKit.Text(row, "t-small is-plated");
            return place;
        }

        private Mate CreateMate(int id)
        {
            VisualElement box = UiKit.At(UiKit.Block(_team, "gz-panel"), id % 3 * CardStep, id / 3 * 156f, width: CardWidth, height: 148f);
            box.style.paddingLeft = box.style.paddingRight = 12f;
            box.style.paddingTop = 6f;
            var mate = new Mate();
            VisualElement head = UiKit.Block(box, "gz-row");
            head.style.marginBottom = 2f;
            mate.Name = UiKit.Text(head, "t-small is-bold gz-name");
            mate.Job = UiKit.Text(head, "t-small is-second");
            mate.Job.style.marginLeft = 8f;
            mate.Job.style.flexShrink = 0f;
            mate.Bot = UiKit.Text(head, "t-small gz-tag", UiText.Bot);
            mate.Bot.style.marginLeft = 8f;
            mate.Bot.style.flexShrink = 0f;
            VisualElement cards = UiKit.Block(box);
            cards.style.flexDirection = FlexDirection.Row;
            cards.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < mate.Rows.Length; i++)
            {
                VisualElement row = mate.Rows[i] = UiKit.Block(cards, "gz-row");
                row.style.width = Length.Percent(50f);
                row.style.height = 26f;
                row.Add(new GzIcon(Icon.None, 20f));
                UiKit.Text(row, "gz-card__short").style.marginLeft = 5f;
            }
            mate.None = UiKit.Text(box, "t-small is-second", UiText.NoCards);
            return mate;
        }

        public void Refresh(HudContext hud, CardBoardLogic board)
        {
            bool open = board != null && board.IsOpen;
            UiKit.Show(this, open);
            if (!open) return;
            float room = float.IsNaN(layout.width) ? Width : layout.width - 2f * SidePanel, scale = Mathf.Clamp(room / Width, SmallestScale, 1f);
            if (Mathf.Abs(scale - _scale) > 0.001f)
            {
                _scale = scale;
                _sheet.style.scale = new Scale(new Vector2(scale, scale));
            }

            bool team = board.Page == BoardPage.Team;
            UiKit.Show(_cards, !team);
            UiKit.Show(_team, team);
            RefreshHead(hud, board);
            if (team) RefreshTeam(hud);
            else RefreshCards(hud, board);
        }

        private void RefreshHead(HudContext hud, CardBoardLogic board)
        {
            ref readonly HandState hand = ref hud.View.Cards.Hand(hud.PlayerId);
            ref readonly TeamCardState team = ref hud.View.Cards.Team;
            bool own = board.Page == BoardPage.Own, vote = board.Page == BoardPage.Vote;
            int turns = own ? hand.Turns : vote ? team.Turns : 0, seconds = vote && team.VoteLeft >= 0f ? Mathf.CeilToInt(team.VoteLeft) : -1;
            bool bots = vote && AnyBot(hud.View);
            if (!UiKit.Changed(ref _headShown, (board.Page, turns, hand.RerollsLeft, seconds, team.Owned, bots, UiText.KeysVersion))) return;
            _title.text = own ? UiText.YourCards + UiText.TurnsLeft(turns) : vote ? UiText.TeamCards + UiText.TurnsLeft(turns)
                : UiText.TeamHas(team.Owned == 0u ? UiText.NoCards : UiText.CardList(team.Owned, hud.View.Config.Cards));
            UiKit.Show(_reroll, own);
            _rerollKey.EnableInClassList("is-locked", hand.RerollsLeft == 0);
            _rerollText.EnableInClassList("is-line", hand.RerollsLeft == 0);
            _rerollText.text = hand.RerollsLeft > 0 ? UiText.ChangeCardsLeft(hand.RerollsLeft) : UiText.CardsChanged;
            UiKit.Show(_note, seconds >= 0 || bots);
            _note.text = seconds >= 0 ? UiText.VoteLeft(seconds) : UiText.BotsFollow;
            _note.EnableInClassList("is-warn", seconds >= 0);
            _other.text = own ? UiText.TeamPage : UiText.OtherPage;
            UiKit.Show(_other, !(board.Page == BoardPage.Team && hand.Offer.Number == 0 && team.Offer.Number == 0));
        }

        private static bool AnyBot(IMatchView view)
        {
            for (int id = 0; id < view.SurvivorCount; id++) if (!view.Survivor(id).IsHuman && view.Survivor(id).Life != LifeState.Dead) return true;
            return false;
        }

        private void RefreshCards(HudContext hud, CardBoardLogic board)
        {
            ref readonly TeamCardState team = ref hud.View.Cards.Team;
            bool vote = board.Page == BoardPage.Vote;
            int mine = vote ? team.VoteOf(hud.PlayerId) - 1 : -1;
            bool votesChanged = UiKit.Changed(ref _votesShown, (vote ? team.Votes : -1, board.Offer.Number));
            if (UiKit.Changed(ref _chosen, board.Chosen))
                foreach (Place each in _places) each.Face.Key.Refresh();
            for (int i = 0; i < _places.Length; i++)
            {
                Place place = _places[i];
                UiKit.Show(place.Box, board.Taken == CardBoardLogic.NoCard || board.Taken == i);
                place.Face.Set(board.Offer[i], hud.View.Config);
                place.Face.Busy(board.Waiting == i);
                // One flash; with fewer flashes the frame stands still instead. On a gamepad it is also the place where one stands.
                UiKit.Show(place.Frame, board.Taken == i ? hud.Still || board.TakenFor < FlashSeconds : UiText.ForPad && board.Taken == CardBoardLogic.NoCard && board.Chosen == i);
                CardDef card = board.Offer[i] == CardId.None ? null : hud.View.Config.Cards.Find(board.Offer[i]);
                UiKit.Show(place.Tick, mine == i && card != null);
                if (card != null) place.Tick.Set(Icon.Tick, Palette.CardInk(card.rarity));
                if (votesChanged) Names(place.Voters, vote ? team.Votes : 0, i, hud.View.SurvivorCount);
            }
        }

        private static void Names(Label label, int votes, int place, int survivors)
        {
            string names = "";
            for (int id = 0; id < survivors; id++)
                if (((votes >> (2 * id)) & 3) == place + 1) names += (names.Length > 0 ? ", " : "") + UiText.Name(id);
            label.text = names;
            UiKit.Show(label, names.Length > 0);
        }

        private void RefreshTeam(HudContext hud)
        {
            for (int id = 0; id < hud.View.SurvivorCount && id < _mates.Length; id++)
            {
                ref readonly HandState hand = ref hud.View.Cards.Hand(id);
                Mate mate = _mates[id];
                bool choosing = hand.Turns > 0 && hud.View.Survivor(id).Life != LifeState.Dead, bot = !hud.View.Survivor(id).IsHuman;
                if (!UiKit.Changed(ref mate.Shown, (hand.Owned, choosing, UiText.Name(id), bot))) continue;
                mate.Name.text = UiText.Name(id);
                bool jobs = JobCards.AreOn(hud.View.Config);
                UiKit.Show(mate.Job, jobs);
                if (jobs) mate.Job.text = UiText.JobName(id);
                UiKit.Show(mate.Bot, bot);
                int row = 0;
                foreach (CardDef card in hud.View.Config.Cards.cards)
                {
                    if ((hand.Owned & (1u << (int)card.id)) == 0u || row == mate.Rows.Length) continue;
                    ((GzIcon)mate.Rows[row][0]).Set(Icon.Loud + (int)card.group, Palette.Text2);
                    ((Label)mate.Rows[row][1]).text = UiText.Card(card.id);
                    UiKit.Show(mate.Rows[row++], true);
                }
                // Where the card will stand: beside a long name of a job there is no room for it.
                if (choosing && row < mate.Rows.Length)
                {
                    ((GzIcon)mate.Rows[row][0]).Set(Icon.None, Palette.Text2);
                    ((Label)mate.Rows[row][1]).text = UiText.Choosing;
                    UiKit.Show(mate.Rows[row++], true);
                }
                UiKit.Show(mate.None, row == 0);
                for (; row < mate.Rows.Length; row++) UiKit.Show(mate.Rows[row], false);
            }
        }
    }
}
