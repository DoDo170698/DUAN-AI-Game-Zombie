using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The course of a stage: the stand at the breaker, the door, the safe room behind it, and what the team carries into the
    /// next stage. In the last one it only shows where the run is and lets the dead take over bots.
    /// </summary>
    internal sealed class StageFlow : IRunView
    {
        private const float PlaceDistance = 1.2f;

        private readonly SimContext _ctx;
        private readonly RunConfig _config;
        private readonly StageRules _stage;
        private readonly GateSystem _gates;
        private readonly Action<int, ISurvivorBrain> _setBrain;
        private readonly int _hostSurvivorId;
        /// <summary>By body: the seat of whoever is in it. Another number than its own only while a player borrows a bot.</summary>
        private readonly int[] _seatIn = new int[MatchSimulation.TeamSize];
        private readonly float[] _deadFor = new float[MatchSimulation.TeamSize];
        /// <summary>What everybody had when the door shut. Whatever he used of it in the room lies on the shelf again when he leaves.</summary>
        private readonly int[] _medkits = new int[MatchSimulation.TeamSize];
        private RunViewState _state;
        /// <summary>Since the door shut, and how long the team has been hurried.</summary>
        private float _safeAge, _hurried;

        public StageFlow(SimContext ctx, GateSystem gates, Action<int, ISurvivorBrain> setBrain, int hostSurvivorId)
        {
            _ctx = ctx;
            _config = ctx.Config.Run;
            _stage = ctx.Stage;
            _gates = gates;
            _setBrain = setBrain;
            _hostSurvivorId = hostSurvivorId;
            for (int id = 0; id < _seatIn.Length; id++) _seatIn[id] = id;
            _state = new RunViewState
            {
                Stage = _stage.Plan.Index, StageCount = (byte)_config.stages.Count, Seed = _stage.RunSeed, Plan = _stage.Plan, VoteLeft = -1f, SafeLeft = -1f
            };
        }

        public ref readonly RunViewState State => ref _state;
        /// <summary>For the next stage; null before this one is cleared.</summary>
        public RunCarry Result { get; private set; }

        private StageExit Exit => _ctx.Level.Exit;

        /// <returns>False when the match goes on by its ordinary rules.</returns>
        public bool Tick(MatchFlow flow)
        {
            CountTheDead();
            switch (_ctx.Match.Phase)
            {
                case MatchPhase.Holdout when _stage.Hold != null:
                    if (flow.TimeIsUp() && _state.DoorProgress < 1f) OpenDoor();
                    if (_state.DoorProgress >= 1f) _state.Outside = RunRules.Outside(_ctx.View, Exit.Room);
                    return true;
                case MatchPhase.SafeRoom:
                    TickSafeRoom(flow);
                    return true;
                default: return false;
            }
        }

        // The stand -------------------------------------------------------------------------------------------------------

        public void ThrowBreaker(int survivorId, MatchFlow flow)
        {
            if (_ctx.Match.Phase != MatchPhase.Advancing) return;
            _ctx.LeftBehind = LeftBehind.Waves(_ctx.View);
            _ctx.Early = LeftBehind.Early(_ctx.View);
            float seconds = _stage.Hold.seconds + LeftBehind.Seconds(_ctx.LeftBehind, _ctx.Config.Director);
            _ctx.Match.HoldoutSeconds = seconds;
            flow.Enter(MatchPhase.Holdout, seconds);
            Emit(GameplayEventType.StageHoldStarted, survivorId, Exit.Breaker, value: seconds, amount: _ctx.LeftBehind);
        }

        private void OpenDoor()
        {
            _state.DoorProgress = 1f;
            if (Exit.GateId >= 0) _gates.Set(Exit.GateId, true);
            Emit(GameplayEventType.SafeDoorOpened, -1, Exit.Door);
        }

        // The safe room ---------------------------------------------------------------------------------------------------

        public void ShutDoor(int survivorId, MatchFlow flow)
        {
            if (!RunRules.DoorIsOpen(_ctx.View) || !RunRules.MayCloseDoor(_ctx.View, survivorId, Exit.Room)) return;
            _state.DoorProgress = 0f;
            _state.Outside = 0;
            if (Exit.GateId >= 0) _gates.Set(Exit.GateId, false);
            Emit(GameplayEventType.SafeDoorClosed, survivorId, Exit.Door);
            flow.Enter(MatchPhase.SafeRoom, 0f);
            ClearHorde();
            Rest();
            _ctx.Cards.GrantAll();
            (_state.OfferA, _state.OfferB) = RunPlanner.Offer(_stage.RunSeed, _state.Stage + 1, _stage.Before.Choices, _config);
            Emit(GameplayEventType.RouteVoteStarted, -1, Exit.RoadA, value: _config.routeVoteSeconds);
        }

        /// <summary>
        /// Whoever stands inside falls dead, for the team is looking at him. The door hides the others, who are simply gone.
        /// Nobody gets anything for either.
        /// </summary>
        private void ClearHorde()
        {
            IZombieHordeCombat horde = _ctx.Horde;
            for (int slot = 0; slot < horde.Capacity; slot++)
            {
                ZombieState zombie = horde.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                horde.Despawn(new ZombieHandle((ushort)slot, zombie.Generation));
                if (!Exit.Room.Contains(zombie.Position + Vector3.up))
                {
                    _ctx.Events.Emit(new GameplayEvent { Type = GameplayEventType.ZombieRemoved, ActorId = -1, TargetId = slot, Position = zombie.Position });
                    continue;
                }
                Vector3 toDoor = Exit.Door - zombie.Position;
                toDoor.y = 0f;
                _ctx.Events.Emit(new GameplayEvent
                {
                    Type = GameplayEventType.ZombieKilled, ActorId = -1, TargetId = slot, Position = zombie.Position + Vector3.up * ReachQuery.ChestHeight,
                    Direction = toDoor.normalized
                });
            }
        }

        private void Rest()
        {
            RunCarry carry = RunRules.Leave(_ctx.View, _stage.Before, _ctx.Cards, Exit.Room);
            var returns = new bool[carry.Team.Length];
            for (int id = 0; id < returns.Length; id++) returns[id] = carry.Team[id].Dead;
            RunRules.Rest(carry, _ctx.Config);
            for (int id = 0; id < returns.Length; id++)
            {
                ref SurvivorState s = ref _ctx.Survivors[id];
                RunRules.Arrive(carry.Team[id], ref s);
                _medkits[id] = s.Medkits;
                if (s.Life == LifeState.Healthy) continue;
                HoldActions.Clear(_ctx, id);
                s.Life = LifeState.Healthy;
                s.BleedoutLeft = 0f;
                s.ReviverId = -1;
                s.Active = WeaponSlot.Primary;
                s.AdsProgress = 0f;
                if (!returns[id]) continue;
                CardId lost = _ctx.Cards.LoseNewest(id);
                Place(id);
                Emit(GameplayEventType.SurvivorReturned, id, s.Position, param: (byte)lost);
            }
            GiveBodiesBack();
        }

        /// <summary>Next to the first one who is in the room.</summary>
        private void Place(int id)
        {
            Vector3 host = Exit.Room.center;
            for (int other = _ctx.Survivors.Length - 1; other >= 0; other--)
                if (other != id && Exit.Room.Contains(_ctx.Survivors[other].Position)) host = _ctx.Survivors[other].Position;
            Vector3 place = host;
            for (int turn = 0; turn < 6; turn++)
            {
                Vector3 wanted = host + Quaternion.Euler(0f, 60f * (id + turn), 0f) * Vector3.forward * PlaceDistance;
                if (!_ctx.Nav.TrySample(wanted, 0.5f, out Vector3 on) || !Exit.Room.Contains(on)) continue;
                place = on;
                break;
            }
            _ctx.Motors[id].Teleport(place);
            ref SurvivorState s = ref _ctx.Survivors[id];
            s.Position = s.PrevPosition = _ctx.Motors[id].Position;
            s.Velocity = Vector3.zero;
            s.Grounded = _ctx.Motors[id].Grounded;
        }

        /// <param name="place">0 for A, 1 for B.</param>
        public void VoteForRoad(int survivorId, int place) => _state.Votes = TeamVote.With(_state.Votes, survivorId, place);

        private void TickSafeRoom(MatchFlow flow)
        {
            const float dt = SimTime.TickSeconds;
            _safeAge += dt;
            float limit = RunRules.SafeSeconds(_ctx.View);
            if (limit >= 0f) _hurried += dt;
            _state.SafeLeft = limit < 0f ? -1f : Mathf.Max(0f, limit - _hurried);
            bool late = limit >= 0f && _state.SafeLeft <= SimTime.Epsilon;
            if (_state.Road == 0) CountVotes(dt, late);
            if (_state.Road == 0 || !late && !_ctx.Cards.AllTurnsDone) return;

            for (int id = 0; id < _medkits.Length; id++) _ctx.Survivors[id].Medkits = Mathf.Max(_ctx.Survivors[id].Medkits, _medkits[id]);
            Result = RunRules.Leave(_ctx.View, _stage.Before, _ctx.Cards, Exit.Room);
            RunRules.TakeRoad(Result, _state.Road == 2);
            flow.EndStage();
            Emit(GameplayEventType.StageEnded, -1, Exit.Door, param: _state.Stage, value: Result.Elapsed);
        }

        private void CountVotes(float dt, bool late)
        {
            VoteResult vote = TeamVote.Tick(_ctx.View, ref _state.Votes, ref _state.VoteLeft, _config.routeVoteSeconds, dt);
            SimRandom dice = RunPlanner.Dice(_stage.RunSeed, _state.Stage + 1);
            if (vote == VoteResult.NoVoters && _safeAge >= _ctx.Config.Roguelite.botPickDelay) TakeRoad(dice.Range(0, 2));
            else if (vote == VoteResult.Closed || late) TakeRoad(TeamVote.Winner(_state.Votes, 2, _hostSurvivorId, dice));
        }

        private void TakeRoad(int place)
        {
            _state.Road = (byte)(place + 1);
            _state.VoteLeft = -1f;
            Emit(GameplayEventType.RouteChosen, -1, place == 0 ? Exit.RoadA : Exit.RoadB, param: (byte)place);
        }

        // The dead and the bots -------------------------------------------------------------------------------------------

        private void CountTheDead()
        {
            for (int id = 0; id < _deadFor.Length; id++)
                _deadFor[id] = _ctx.Survivors[id].Life == LifeState.Dead ? _deadFor[id] + SimTime.TickSeconds : 0f;
        }

        /// <summary>Seconds until the dead player may take over a bot; 0 when he may.</summary>
        public float TakeBodyIn(int from) => Mathf.Max(0f, _config.takeBodySeconds - _deadFor[from]);

        /// <summary>The player in a dead body goes on as the nearest healthy bot.</summary>
        /// <returns>The body he is in now, -1 when he has to go on watching.</returns>
        public int TakeBody(int from)
        {
            if (!_ctx.IsSurvivor(from) || !_ctx.Survivors[from].IsHuman) return -1;
            int to = RunRules.BodyFor(_ctx.View, from, _deadFor[from]);
            if (to < 0) return -1;
            Move(from, to);
            return to;
        }

        /// <summary>The player this body belongs to is there: whoever borrowed it goes back to his own.</summary>
        public void Vacate(int body)
        {
            int seat = _seatIn[body];
            if (seat == body) return;
            if (_ctx.Survivors[body].IsHuman) Move(body, seat);
            _seatIn[body] = body;
        }

        private void GiveBodiesBack()
        {
            // Some may have left the match in the meantime.
            for (int body = 0; body < _seatIn.Length; body++) Vacate(body);
        }

        private void Move(int from, int to)
        {
            int seat = _seatIn[from];
            ISurvivorBrain brain = _ctx.Runtime[from].Brain;
            _seatIn[from] = from;
            _setBrain(from, null);
            _setBrain(to, brain);
            _seatIn[to] = seat;
            Emit(GameplayEventType.BodyTaken, seat, _ctx.Survivors[to].Position, target: to);
        }

        private void Emit(GameplayEventType type, int actor, Vector3 position, int target = 0, byte param = 0, float value = 0f, int amount = 0) =>
            _ctx.Events.Emit(new GameplayEvent { Type = type, ActorId = actor, TargetId = target, Position = position, Param = param, Value = value, Amount = amount });
    }
}
