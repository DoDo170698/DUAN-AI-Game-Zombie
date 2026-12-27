using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>The player's own offer, the vote of the team, and what everybody has.</summary>
    internal enum BoardPage { Own, Vote, Team }

    /// <summary>
    /// The board with the cards on offer, without any drawing: whether it is open, which page it shows and what it asks of the
    /// match (roguelite-run/04-ui-spec.md section 2.3). The match goes on behind it, and only the match decides who gets what.
    /// </summary>
    internal sealed class CardBoardLogic
    {
        /// <summary>A key that is let go sooner was only tapped: the board stays.</summary>
        public const float TapSeconds = 0.2f;
        public const float TakenSeconds = 0.5f;
        /// <summary>After it opened by itself: whoever was about to change guns with 1 or 2 must not take a card he has not read.</summary>
        public const float SettleSeconds = 0.4f;
        private const float AnswerSeconds = 3f, VotedSeconds = 0.8f, PageSeconds = 0.12f;
        public const int NoCard = -1, OtherCards = 3;

        private bool _held, _picked, _roadSeen;
        private float _heldFor, _takenLeft, _answerLeft, _pageLeft, _votedFor, _settleLeft;

        public bool IsOpen { get; private set; }
        /// <summary>Whether the key would open it. False while the player is down, in a menu, or without cards in the match.</summary>
        public bool MayOpen { get; private set; }
        public BoardPage Page { get; private set; }
        /// <summary>The cards on the page. While one of them is being taken these are still the old ones.</summary>
        public CardOffer Offer { get; private set; }
        /// <summary>Place of the card that was just taken, 0 to 2, or <see cref="NoCard"/>.</summary>
        public int Taken { get; private set; } = NoCard;
        public float TakenFor => TakenSeconds - _takenLeft;
        /// <summary>Place of the card on this page the match has not answered for yet, or <see cref="OtherCards"/> for three new ones.</summary>
        public int Waiting => Request == CardAction.None || Page == BoardPage.Team || Request >= CardAction.Vote1 != (Page == BoardPage.Vote) ? NoCard
            : Request == CardAction.Reroll ? OtherCards : Request - (Page == BoardPage.Vote ? CardAction.Vote1 : CardAction.Take1);
        /// <summary>Goes into the player's commands until the match has answered.</summary>
        public CardAction Request { get; private set; }
        /// <summary>Place of the card a gamepad stands on, 0 to 2.</summary>
        public int Chosen { get; private set; }
        public byte RequestOffer { get; private set; }

        /// <param name="allowed">Nothing covers the match, and it has not ended.</param>
        public void Update(in PlayerInput keys, IMatchView view, int playerId, bool allowed, float dt)
        {
            LifeState life = view.Survivor(playerId).Life;
            ref readonly HandState hand = ref view.Cards.Hand(playerId);
            ref readonly TeamCardState team = ref view.Cards.Team;
            MayOpen = allowed && life != LifeState.Downed && view.Config.Roguelite.enabled;
            Await(hand, team, playerId, life, dt);
            bool roadTaken = view.Match.Phase == MatchPhase.SafeRoom && view.Run.State.Road != 0, offers = roadTaken && !_roadSeen;
            _roadSeen = roadTaken;

            if (!MayOpen) Close();
            else if ((keys.BoardPressed || keys.CloseBoard) && IsOpen) Close();
            else if (keys.BoardPressed)
            {
                IsOpen = _held = true;
                _picked = false;
                _heldFor = _settleLeft = 0f;
                Show(FirstPage(hand, team, life), hand, team);
            }
            else if (offers && !IsOpen && CardRowPanel.OpenPicks(view, playerId) > 0)
            {
                // Only the cards keep the team in the safe room now. It opens once, and goes when nothing is left to pick.
                IsOpen = _picked = true;
                _settleLeft = SettleSeconds;
                Show(FirstPage(hand, team, life), hand, team);
            }
            if (!IsOpen) return;

            if (_held) _heldFor += dt;
            _settleLeft -= dt;
            if (_held && !keys.BoardHeld)
            {
                _held = false;
                if (_heldFor >= TapSeconds)
                {
                    Close();
                    return;
                }
            }
            if (Follow(hand, team, life, dt)) Obey(keys, hand, team, playerId, life, dt);
            if (!_held && IsOpen && IsDone(hand, team, playerId, dt)) Close();
        }

        public void Close()
        {
            IsOpen = _held = false;
            Taken = NoCard;
            _takenLeft = _votedFor = 0f;
        }

        /// <summary>The match said no. The card goes back to where it was.</summary>
        public void Rejected() => Request = CardAction.None;

        // The request outlives the board: letting go of the key right after the pick must not lose it.
        private void Await(in HandState hand, in TeamCardState team, int playerId, LifeState life, float dt)
        {
            if (Request == CardAction.None) return;
            _answerLeft -= dt;
            bool vote = Request >= CardAction.Vote1;
            bool answered = vote
                ? team.Offer.Number != RequestOffer || team.VoteOf(playerId) == Request - CardAction.Vote1 + 1
                : hand.Offer.Number != RequestOffer;
            if (answered || _answerLeft <= 0f || life != LifeState.Healthy) Rejected();
        }

        /// <summary>Keeps the page in step with the match.</summary>
        /// <returns>False while the taken card is on show and keys do nothing.</returns>
        private bool Follow(in HandState hand, in TeamCardState team, LifeState life, float dt)
        {
            if (Taken != NoCard)
            {
                _takenLeft -= dt;
                if (_takenLeft > 0f) return false;
                Taken = NoCard;
                Show(FirstPage(hand, team, life), hand, team);
            }
            CardOffer now = OfferOf(Page, hand, team);
            if (Offer.Number != 0 && now.Number != Offer.Number)
            {
                Taken = PlaceOf(Offer, Page == BoardPage.Own ? hand.Owned : team.Owned);
                if (Taken != NoCard)
                {
                    _takenLeft = TakenSeconds;
                    return false;
                }
            }
            Offer = now;
            if (!Has(Page, hand, team, life)) Show(FirstPage(hand, team, life), hand, team);
            return true;
        }

        private void Obey(in PlayerInput keys, in HandState hand, in TeamCardState team, int playerId, LifeState life, float dt)
        {
            _pageLeft -= dt;
            if (keys.TurnPage != 0 && _pageLeft <= 0f)
            {
                _pageLeft = PageSeconds;
                BoardPage next = Page;
                do next = (BoardPage)(((int)next + keys.TurnPage + 3) % 3); while (!Has(next, hand, team, life));
                if (next != Page) Show(next, hand, team);
            }
            if (Offer[Chosen] == CardId.None) Chosen = 0;
            // To the next one there is; at the end it stays.
            for (int next = Chosen + keys.CardStep; keys.CardStep != 0 && next >= 0 && next < 3; next += keys.CardStep)
                if (Offer[next] != CardId.None)
                {
                    Chosen = next;
                    break;
                }
            if (Request != CardAction.None || Page == BoardPage.Team || _settleLeft > 0f) return;
            int place = keys.TakeCard ? Chosen : keys.CardNumber - 1;
            if (place >= 0 && Offer[place] != CardId.None)
            {
                if (Page == BoardPage.Own) Ask((CardAction)((int)CardAction.Take1 + place));
                else if (team.VoteOf(playerId) != place + 1) Ask((CardAction)((int)CardAction.Vote1 + place));
            }
            else if (keys.ChangeCards && Page == BoardPage.Own && hand.RerollsLeft > 0) Ask(CardAction.Reroll);
        }

        private void Ask(CardAction action)
        {
            Request = action;
            RequestOffer = Offer.Number;
            _answerLeft = AnswerSeconds;
        }

        // A board that was only tapped open would keep 1, 2 and the wheel from the guns after its work is done.
        private bool IsDone(in HandState hand, in TeamCardState team, int playerId, float dt)
        {
            _picked |= Request != CardAction.None;
            if (!_picked || Taken != NoCard || Request != CardAction.None || hand.Offer.Number != 0) return false;
            if (team.Offer.Number == 0) return true;
            _votedFor = team.VoteOf(playerId) != 0 ? _votedFor + dt : 0f;
            return _votedFor >= VotedSeconds;
        }

        private void Show(BoardPage page, in HandState hand, in TeamCardState team)
        {
            Page = page;
            Offer = OfferOf(page, hand, team);
            Chosen = 0;
        }

        private static BoardPage FirstPage(in HandState hand, in TeamCardState team, LifeState life) =>
            Has(BoardPage.Own, hand, team, life) ? BoardPage.Own : Has(BoardPage.Vote, hand, team, life) ? BoardPage.Vote : BoardPage.Team;

        private static bool Has(BoardPage page, in HandState hand, in TeamCardState team, LifeState life) =>
            page == BoardPage.Team || life == LifeState.Healthy && OfferOf(page, hand, team).Number != 0;

        private static CardOffer OfferOf(BoardPage page, in HandState hand, in TeamCardState team) =>
            page == BoardPage.Own ? hand.Offer : page == BoardPage.Vote ? team.Offer : default;

        /// <summary>An offer never holds a card one already has, so the one that is owned now was taken.</summary>
        private static int PlaceOf(in CardOffer offer, uint owned)
        {
            for (int i = 0; i < 3; i++) if (offer[i] != CardId.None && (owned & (1u << (int)offer[i])) != 0u) return i;
            return NoCard;
        }
    }
}
