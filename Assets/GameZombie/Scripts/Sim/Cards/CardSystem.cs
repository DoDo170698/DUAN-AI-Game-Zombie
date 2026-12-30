using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Who may pick, what is offered and what was taken. What a card does is written where its rule applies.</summary>
    internal sealed class CardSystem : ICardView
    {
        private readonly SimContext _ctx;
        private readonly RogueliteConfig _config;
        private readonly CardConfig _cards;
        private readonly int _hostSurvivorId;
        /// <summary>Of the whole run when the match is a stage, so no offer comes twice in it.</summary>
        private readonly ulong _seed;
        private readonly HandState[] _hands;
        /// <summary>Turns a survivor has finished.</summary>
        private readonly int[] _turnsDone;
        /// <summary>The price of dying in a run.</summary>
        private readonly CardId[] _newest;
        private readonly byte[] _lastNumbers;
        private readonly uint[] _dropTicks;
        /// <summary>C06: for how long a survivor has been sitting without a move.</summary>
        private readonly float[] _still;
        private TeamCardState _team = new TeamCardState { VoteLeft = -1f };
        private int _teamTurnsDone, _rareTeamTurns;
        private byte _teamLastNumber;
        private float _teamAge;
        /// <summary>For how long only the vote of the one player there is has been missing.</summary>
        private float _undecidedFor;

        /// <param name="hostSurvivorId">Whose vote decides a tie.</param>
        public CardSystem(SimContext ctx, StartCard[] startCards, int hostSurvivorId)
        {
            _ctx = ctx;
            _config = ctx.Config.Roguelite;
            _cards = ctx.Config.Cards;
            _hostSurvivorId = hostSurvivorId;
            _seed = ctx.Stage?.RunSeed ?? ctx.Match.Seed;
            int team = ctx.Survivors.Length;
            _hands = new HandState[team];
            _turnsDone = new int[team];
            _newest = new CardId[team];
            _lastNumbers = new byte[team];
            _dropTicks = new uint[ctx.Pickups.Length];
            _still = new float[team];
            if (!_config.enabled) return;
            if (ctx.Stage?.Before.Team != null)
            {
                Unpack(ctx.Stage);
                return;
            }
            for (int id = 0; id < team; id++)
            {
                StartCard start = startCards != null ? startCards[id] : default;
                CardDef card = _cards.Find(start.Card);
                _hands[id].RerollsLeft = (byte)Mathf.Clamp(_config.rerollsPerMatch - (start.RerollUsed ? 1 : 0), 0, byte.MaxValue);
                CardId job = JobCards.Choose(ctx.Config, id, start.Card);
                // Nobody has picked anything, so there is nothing to tell either.
                if (job != CardId.None) Begin(id, job);
                else if (card != null && card.enabled && !card.team) Keep(id, start.Card);
                else Grant(id);
            }
        }

        public ref readonly HandState Hand(int survivorId) => ref _hands[survivorId];
        public ref readonly TeamCardState Team => ref _team;
        /// <summary>For <see cref="TeamCards"/>.</summary>
        public ref TeamCardState TeamState => ref _team;
        /// <summary>For the systems that run the cooldowns in it.</summary>
        public ref HandState HandOf(int survivorId) => ref _hands[survivorId];

        public void Tick(float dt)
        {
            for (int id = 0; id < _hands.Length; id++)
            {
                ref HandState hand = ref _hands[id];
                hand.LureLeft = Mathf.Max(0f, hand.LureLeft - dt);
                hand.LureCooldownLeft = Mathf.Max(0f, hand.LureCooldownLeft - dt);
                hand.BlockCooldownLeft = Mathf.Max(0f, hand.BlockCooldownLeft - dt);
                hand.WhistleCooldownLeft = Mathf.Max(0f, hand.WhistleCooldownLeft - dt);
                hand.SteadyLeft = Mathf.Max(0f, hand.SteadyLeft - dt);
                hand.LidCooldownLeft = Mathf.Max(0f, hand.LidCooldownLeft - dt);
                hand.LampLeft = Mathf.Max(0f, hand.LampLeft - dt);
                hand.Hidden = HoldsBreath(id, dt);
                hand.TurnAge += dt;
            }
            if (!_config.enabled) return;
            _teamAge += dt;
            for (int id = 0; id < _hands.Length; id++) Obey(id);
            CountVotes(dt);
        }

        // Turns ---------------------------------------------------------------------------------------------------------

        private void Grant(int id)
        {
            ref HandState hand = ref _hands[id];
            hand.Turns++;
            if (hand.Offer.Number == 0) OfferNext(id);
            if (hand.Turns > 0) Emit(GameplayEventType.CardTurnGranted, id, 1);
        }

        private void OfferNext(int id)
        {
            ref HandState hand = ref _hands[id];
            hand.Offer = hand.Turns > 0
                ? CardOffers.Personal(_seed, id, _turnsDone[id], hand.Changed, hand.Owned, _cards)
                : default;
            // Nobody waits for a card that does not exist.
            if (hand.Offer.A == CardId.None) hand.Turns = 0;
            else hand.Offer.Number = _lastNumbers[id] = Next(_lastNumbers[id]);
            hand.TurnAge = 0f;
        }

        /// <summary>The card of a job is the first turn, already taken, and dying does not cost it.</summary>
        private void Begin(int id, CardId card)
        {
            _hands[id].Owned |= CardOffers.Bit(card);
            _turnsDone[id]++;
        }

        private void Keep(int id, CardId card)
        {
            ref HandState hand = ref _hands[id];
            hand.Owned |= CardOffers.Bit(card);
            // The first card is what the character does for a living, and nobody loses that.
            if (_turnsDone[id] > 0) _newest[id] = card;
            _turnsDone[id]++;
            hand.Changed = 0;
            Emit(GameplayEventType.CardTaken, id, (byte)card);
        }

        private void GrantTeam()
        {
            _team.Turns++;
            if (_team.Offer.Number == 0) OfferNextTeam();
            if (_team.Turns > 0) Emit(GameplayEventType.CardTurnGranted, -1, 1);
        }

        private void OfferNextTeam()
        {
            _team.Offer = _team.Turns > 0 ? CardOffers.Team(_seed, _teamTurnsDone, _team.Owned, _cards, _rareTeamTurns > 0) : default;
            if (_team.Offer.A == CardId.None) _team.Turns = 0;
            else _team.Offer.Number = _teamLastNumber = Next(_teamLastNumber);
            _team.Votes = 0;
            _team.VoteLeft = -1f;
            _teamAge = _undecidedFor = 0f;
        }

        private static byte Next(byte number) => (byte)(number % CardOffers.LastNumber + 1);

        /// <summary>Everybody who is still alive gets a turn, and the team gets one.</summary>
        public void OpenCabinet(int survivorId, int cabinetId)
        {
            _team.OpenedCabinets |= (byte)(1 << cabinetId);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.CabinetOpened, ActorId = survivorId, TargetId = cabinetId,
                Position = _ctx.Level.Cabinets[cabinetId].Position
            });
            GrantAll();
        }

        /// <summary>A turn for everybody who is alive, and one for the team.</summary>
        public void GrantAll()
        {
            if (!_config.enabled) return;
            for (int id = 0; id < _hands.Length; id++) if (_ctx.Survivors[id].Life != LifeState.Dead) Grant(id);
            GrantTeam();
        }

        // A run ---------------------------------------------------------------------------------------------------------

        public byte TeamTurnsDone => (byte)_teamTurnsDone;
        public byte RareTeamTurns => (byte)_rareTeamTurns;
        public bool AllTurnsDone
        {
            get
            {
                for (int id = 0; id < _hands.Length; id++) if (_hands[id].Turns > 0) return false;
                return _team.Turns == 0;
            }
        }

        private void Unpack(StageRules stage)
        {
            RunCarry carry = stage.Before;
            for (int id = 0; id < _hands.Length; id++)
            {
                CarriedSurvivor from = carry.Team[id];
                ref HandState hand = ref _hands[id];
                hand.Owned = from.Cards;
                hand.Turns = from.Turns;
                hand.RerollsLeft = (byte)Mathf.Min(byte.MaxValue, from.RerollsLeft + stage.ExtraRerolls);
                (_turnsDone[id], hand.Changed, _newest[id]) = (from.TurnsDone, from.Rerolled, from.Newest);
                if (hand.Turns > 0) OfferNext(id);
            }
            (_team.Owned, _team.Turns, _teamTurnsDone) = (carry.TeamCards, carry.TeamTurns, carry.TeamTurnsDone);
            _rareTeamTurns = carry.RareTeamTurns + stage.RareTeamTurns;
            if (_team.Turns > 0) OfferNextTeam();
        }

        public void Pack(int id, ref CarriedSurvivor into)
        {
            HandState hand = _hands[id];
            (into.Cards, into.RerollsLeft, into.Turns) = (hand.Owned, hand.RerollsLeft, hand.Turns);
            (into.TurnsDone, into.Newest) = ((byte)_turnsDone[id], _newest[id]);
            into.Rerolled = hand.Turns > 0 ? hand.Changed : (byte)0;
        }

        /// <summary>The turn stays used, or the same offer would come back.</summary>
        public CardId LoseNewest(int id)
        {
            CardId lost = _newest[id];
            if (lost != CardId.None) _hands[id].Owned &= ~CardOffers.Bit(lost);
            _newest[id] = CardId.None;
            if (_hands[id].Turns > 0) OfferNext(id);
            return lost;
        }

        /// <summary>Puts a card into the right hand without a turn. For tests and for trying cards out.</summary>
        public void Give(int survivorId, CardId card)
        {
            if (_cards.Find(card)?.team ?? false)
            {
                _team.Owned |= CardOffers.Bit(card);
                _ctx.TeamCards?.OnTaken(card);
            }
            else _hands[survivorId].Owned |= CardOffers.Bit(card);
        }

        // Commands ------------------------------------------------------------------------------------------------------

        private void Obey(int id)
        {
            SurvivorRuntime rt = _ctx.Runtime[id];
            CardAction action = rt.Command.Card;
            if (action == CardAction.None || action == rt.PreviousCard && rt.Command.CardOffer == rt.PreviousCardOffer) return;

            ref readonly SurvivorState s = ref _ctx.Survivors[id];
            bool vote = action >= CardAction.Vote1;
            CardOffer offer = vote ? _team.Offer : _hands[id].Offer;
            int place = action - (vote ? CardAction.Vote1 : CardAction.Take1);
            // A turn waits until its owner is on his feet again. Bots leave the cards of the team to the players.
            if (s.Life != LifeState.Healthy || vote && !s.IsHuman) _ctx.Reject(id, RejectReason.WrongState);
            else if (offer.Number == 0 || rt.Command.CardOffer != offer.Number) _ctx.Reject(id, RejectReason.CardGone);
            else if (action == CardAction.Reroll) Reroll(id);
            else if (offer[place] == CardId.None) _ctx.Reject(id, RejectReason.CardGone);
            else if (vote) _team.Votes = TeamVote.With(_team.Votes, id, place);
            else
            {
                _hands[id].Turns--;
                Keep(id, offer[place]);
                OfferNext(id);
            }
        }

        private void Reroll(int id)
        {
            ref HandState hand = ref _hands[id];
            if (hand.RerollsLeft == 0)
            {
                _ctx.Reject(id, RejectReason.CardGone);
                return;
            }
            float age = hand.TurnAge;
            hand.RerollsLeft--;
            hand.Changed++;
            OfferNext(id);
            hand.TurnAge = age;
        }

        // The vote ------------------------------------------------------------------------------------------------------

        private void CountVotes(float dt)
        {
            if (_team.Offer.Number == 0) return;
            switch (TeamVote.Tick(_ctx.View, ref _team.Votes, ref _team.VoteLeft, _config.voteSeconds, dt))
            {
                case VoteResult.Waiting:
                    if (IsLate(dt)) TakeForTeam(BotCards.DecideTeam(_ctx.View));
                    break;
                case VoteResult.NoVoters:
                    if (_teamAge >= _config.botPickDelay) TakeForTeam(BotCards.DecideTeam(_ctx.View));
                    break;
                case VoteResult.Closed:
                    TakeForTeam(TeamVote.Winner(_team.Votes, TeamVote.MostPlaces, _hostSurvivorId, CardOffers.Dice(_seed, -1, _team.Offer.Number)));
                    break;
            }
        }

        /// <summary>
        /// One player alone has no clock in the safe room, and who does not know of the vote would never get out. His own cards
        /// are never hurried.
        /// </summary>
        private bool IsLate(float dt)
        {
            if (_ctx.View.Match.Phase != MatchPhase.SafeRoom || RunRules.SafeSeconds(_ctx.View) >= 0f || OwnTurnsLeft())
            {
                _undecidedFor = 0f;
                return false;
            }
            _undecidedFor += dt;
            float left = Mathf.Max(0f, _config.aloneVoteSeconds - _undecidedFor);
            if (left <= _config.aloneVoteWarnSeconds) _team.VoteLeft = left;
            return left <= SimTime.Epsilon;
        }

        private bool OwnTurnsLeft()
        {
            for (int id = 0; id < _hands.Length; id++) if (_ctx.View.Survivor(id).IsHuman && _hands[id].Turns > 0) return true;
            return false;
        }

        private void TakeForTeam(int place)
        {
            CardId card = place < 0 ? CardId.None : _team.Offer[place];
            if (card == CardId.None) return;
            _team.Owned |= CardOffers.Bit(card);
            _team.Turns--;
            _teamTurnsDone++;
            _rareTeamTurns = Mathf.Max(0, _rareTeamTurns - 1);
            OfferNextTeam();
            _ctx.TeamCards?.OnTaken(card);
            Emit(GameplayEventType.TeamCardTaken, -1, (byte)card);
        }

        // Rules that need the memory of a card ---------------------------------------------------------------------------

        /// <summary>C07: a teammate at the back takes the blow, once in a while.</summary>
        public bool Blocks(int survivorId, in DamageInfo info)
        {
            ref HandState hand = ref _hands[survivorId];
            if (hand.BlockCooldownLeft > SimTime.Epsilon || !CardRules.ComesFromBehind(_ctx.View, survivorId, info.Direction) ||
                CardRules.BlockerBehind(_ctx.View, survivorId) < 0) return false;
            hand.BlockCooldownLeft = _cards.blockCooldown;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.HitBlocked, ActorId = survivorId, TargetId = info.SourceId,
                Position = _ctx.Survivors[survivorId].Position, Direction = info.Direction, Amount = info.Amount
            });
            return true;
        }

        /// <summary>C06. Looking around, helping and reloading are fine; a step, a shot, a push and the lamp of C16 are not.</summary>
        private bool HoldsBreath(int id, float dt)
        {
            const float still = 0.1f;
            ref readonly SurvivorState s = ref _ctx.Survivors[id];
            SurvivorRuntime rt = _ctx.Runtime[id];
            bool sits = s.Life == LifeState.Healthy && s.Crouching && s.Grounded && s.PushLeft <= SimTime.Epsilon &&
                        s.Velocity.x * s.Velocity.x + s.Velocity.z * s.Velocity.z < still * still &&
                        !rt.Held(CommandButtons.Fire) && !rt.Held(CommandButtons.Shove) && CardRules.Has(_ctx.View, id, CardId.C06) &&
                        !CardRules.IsLampLit(_ctx.View, id);
            _still[id] = sits ? _still[id] + dt : 0f;
            return _still[id] + SimTime.Epsilon >= _cards.hideSeconds;
        }

        /// <summary>C12: what a special zombie leaves behind. When every place is taken, the oldest one moves.</summary>
        public void DropAmmo(Vector3 position)
        {
            int best = -1;
            for (int i = 0; i < _ctx.Pickups.Length; i++)
            {
                if (_ctx.Pickups[i].Kind != PickupKind.AmmoHalf) continue;
                if (!_ctx.Pickups[i].Available)
                {
                    best = i;
                    break;
                }
                if (best < 0 || _dropTicks[i] < _dropTicks[best]) best = i;
            }
            if (best < 0) return;
            _dropTicks[best] = _ctx.Match.Tick;
            _ctx.Pickups[best].Position = position;
            _ctx.Pickups[best].Available = true;
        }

        private void Emit(GameplayEventType type, int id, byte param) => _ctx.Events.Emit(new GameplayEvent
        {
            Type = type, ActorId = id, Position = id >= 0 ? _ctx.Survivors[id].Position : Vector3.zero, Param = param
        });
    }
}
