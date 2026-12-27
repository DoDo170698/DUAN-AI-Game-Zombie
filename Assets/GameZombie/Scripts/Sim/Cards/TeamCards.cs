using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What the team cards D6, D7 and D8 put into a stage and take out of it. Runs on the machine of the host only; without one of
    /// these cards it does nothing at all.
    /// </summary>
    internal sealed class TeamCards
    {
        /// <summary>Streams of this class among those of the layout, which counts its own from zero.</summary>
        private const uint StashDice = 100u, BoxDice = 101u, CallDice = 102u;
        private const int StashPlaces = 3, HornDirections = 16;
        /// <summary>Steps until the floor knows of the gates and obstacles of the level.</summary>
        private const uint HornAfterTicks = 60u;
        private const float LureEvery = 0.5f, LongestDetour = 1.6f;

        private readonly SimContext _ctx;
        private readonly CardConfig _cards;
        private readonly Vector3[] _corners = new Vector3[64];
        private SimRandom _calls;
        private bool _stood, _hornSought;
        private float _lureIn, _hornFor;
        private int _called;

        public TeamCards(SimContext ctx)
        {
            _ctx = ctx;
            _cards = ctx.Config.Cards;
            _calls = new SimRandom(ctx.Match.Seed, RandomStream.Layout, CallDice);
            // What the team brought from the stage before.
            if (Has(CardId.D8)) TakeBoxes(hidden: false);
            if (Has(CardId.D7)) PlaceStash(hidden: false);
        }

        private ref TeamCardState Team => ref _ctx.Cards.TeamState;
        private bool Has(CardId card) => TeamCardRules.Has(_ctx.View, card);

        /// <summary>In the middle of a stage nothing appears or goes while somebody looks. In the safe room it is too late for this one.</summary>
        public void OnTaken(CardId card)
        {
            if (_ctx.Match.Phase != MatchPhase.Preparing && _ctx.Match.Phase != MatchPhase.Advancing) return;
            if (card == CardId.D8) TakeBoxes(hidden: true);
            else if (card == CardId.D7) PlaceStash(hidden: true);
        }

        public void Tick(float dt)
        {
            ref TeamCardState team = ref Team;
            if (team.BellLeft > 0f) team.BellLeft = Mathf.Max(0f, team.BellLeft - dt);
            // The fight with the boss is the stand of the last stage: before he is there nobody needs a round too many.
            bool stands = _ctx.Match.Phase == MatchPhase.Holdout && (_ctx.Boss == null || _ctx.Boss.IsAlive);
            team.SpreeLeft = stands ? Mathf.Max(0f, team.SpreeLeft - dt) : 0f;
            if (stands && !_stood && Has(CardId.D8)) team.SpreeLeft = _cards.spreeSeconds;
            _stood = stands;
            if (Has(CardId.D6)) TickHorn(ref team, dt);
        }

        // D6 --------------------------------------------------------------------------------------------------------------

        private void TickHorn(ref TeamCardState team, float dt)
        {
            if (!_hornSought && _ctx.Match.Tick >= HornAfterTicks)
            {
                _hornSought = true;
                if (TryFindHornPlace(out team.HornPlace)) team.Horn = HornMode.Ready;
            }
            if (team.Horn != HornMode.Playing) return;
            _hornFor += dt;
            team.HornLeft = Mathf.Max(0f, _cards.hornSeconds - _hornFor);
            if (team.HornLeft <= SimTime.Epsilon || _ctx.Match.Phase != MatchPhase.Holdout)
            {
                team.HornLeft = 0f;
                team.Horn = HornMode.Spent;
                return;
            }
            _lureIn -= dt;
            if (_lureIn > SimTime.Epsilon) return;
            _lureIn += LureEvery;
            _ctx.Horde.LureTo(team.HornPlace, _cards.hornRadius, _cards.hornBlindRange, team.HornLeft);
        }

        public void StartHorn(int survivorId)
        {
            ref TeamCardState team = ref Team;
            if (!TeamCardRules.HornIsReady(_ctx.View)) return;
            team.Horn = HornMode.Playing;
            team.HornLeft = _cards.hornSeconds;
            _hornFor = _lureIn = 0f;
            _waveScale = _cards.hornWaveScale;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.HornStarted, ActorId = survivorId, Position = team.HornPlace, Value = _cards.hornSeconds
            });
        }

        private float _waveScale = 1f;

        /// <summary>The price of D6, for the first wave after it. Asking takes it away.</summary>
        public float TakeWaveScale()
        {
            float scale = _waveScale;
            _waveScale = 1f;
            return scale;
        }

        /// <summary>
        /// A few steps from what the team defends, on the same floor, and as far as can be from the places where they stand. It needs
        /// nothing from whoever builds the level.
        /// </summary>
        private bool TryFindHornPlace(out Vector3 place)
        {
            place = default;
            if (!_ctx.Nav.TrySample(RunRules.StandCenter(_ctx.View), 3f, out Vector3 center)) return false;
            float best = float.MinValue;
            for (int i = 0; i < HornDirections * 3; i++)
            {
                float distance = _cards.hornDistance + 2f * (i / HornDirections - 1), angle = 360f / HornDirections * (i % HornDirections);
                Vector3 wanted = center + SurvivorGeometry.Forward(angle, 0f) * distance;
                if (!_ctx.Nav.TrySample(wanted, 1f, out Vector3 on) || !TryWay(center, on, out float way) || way > distance * LongestDetour) continue;
                float nearest = distance;
                foreach (SpawnPose point in _ctx.Level.HoldoutPoints) nearest = Mathf.Min(nearest, HordeData.FlatDistance(point.Position, on));
                float score = nearest - 0.5f * Mathf.Max(0f, way - distance);
                if (score <= best) continue;
                best = score;
                place = on;
            }
            return best > float.MinValue;
        }

        private bool TryWay(Vector3 from, Vector3 to, out float length)
        {
            length = 0f;
            if (!_ctx.Nav.TryPath(from, to, _corners, out int count, out bool complete) || !complete) return false;
            for (int i = 1; i < count; i++) length += Vector3.Distance(_corners[i - 1], _corners[i]);
            return true;
        }

        // D4 --------------------------------------------------------------------------------------------------------------

        /// <summary>Bots turn to where it was told they come from. Everybody else hears and sees the events.</summary>
        public void Ring(Vector3 place, int index, int count, int zombies, float seconds)
        {
            ref TeamCardState team = ref Team;
            if (index == 0) (team.BellA, team.BellB, team.BellC) = (place, place, place);
            else if (index == 1) (team.BellB, team.BellC) = (place, team.BellA);
            else team.BellC = place;
            team.BellLeft = Mathf.Max(seconds, _cards.bellSeconds);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.BellRung, ActorId = -1, TargetId = 0, Position = place, Amount = zombies, Param = (byte)index, Param2 = (byte)count, Value = seconds
            });
        }

        // D7 --------------------------------------------------------------------------------------------------------------

        /// <summary>Medkits and boxes on places this match had left empty.</summary>
        private void PlaceStash(bool hidden)
        {
            var open = new List<int>();
            for (int id = 0; id < _ctx.Pickups.Length; id++)
                if (_ctx.Level.Pickups[id].Available && !_ctx.Layout.PickupActive[id] && !_ctx.Pickups[id].Available && _ctx.Pickups[id].Kind <= PickupKind.AmmoBox &&
                    !(hidden && VisibilityCheck.AnyoneNotices(_ctx, _ctx.Pickups[id].Position))) open.Add(id);
            var dice = new SimRandom(_ctx.Match.Seed, RandomStream.Layout, StashDice);
            uint stash = 0u;
            for (int n = 0; n < Mathf.Min(StashPlaces, _cards.stashItems) && open.Count > 0; n++)
            {
                int pick = dice.Range(0, open.Count), id = open[pick];
                open.RemoveAt(pick);
                _ctx.Pickups[id].Available = true;
                stash |= (uint)(id + 1) << 8 * n;
            }
            Team.Stash = stash;
        }

        /// <summary>Before the item is gone.</summary>
        public void OnPickup(int survivorId, int pickupId)
        {
            if (!TeamCardRules.CallsZombies(_ctx.View, pickupId)) return;
            int count = _calls.Range(_cards.stashZombiesMin, _cards.stashZombiesMax + 1);
            _called += count;
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.StashTaken, ActorId = survivorId, TargetId = pickupId, Position = _ctx.Pickups[pickupId].Position, Amount = count
            });
        }

        public int TakeCalled()
        {
            int called = _called;
            _called = 0;
            return called;
        }

        // D8 --------------------------------------------------------------------------------------------------------------

        /// <summary>At least one box stays.</summary>
        private void TakeBoxes(bool hidden)
        {
            var boxes = new List<int>();
            for (int id = 0; id < _ctx.Pickups.Length; id++)
                if (_ctx.Pickups[id].Available && _ctx.Pickups[id].Kind == PickupKind.AmmoBox && !Team.IsStashed(id)) boxes.Add(id);
            int most = Mathf.Min(_cards.spreeBoxes, boxes.Count - 1);
            if (hidden) boxes.RemoveAll(id => VisibilityCheck.AnyoneNotices(_ctx, _ctx.Pickups[id].Position));
            var dice = new SimRandom(_ctx.Match.Seed, RandomStream.Layout, BoxDice);
            for (; most > 0 && boxes.Count > 0; most--)
            {
                int pick = dice.Range(0, boxes.Count);
                _ctx.Pickups[boxes[pick]].Available = false;
                boxes.RemoveAt(pick);
            }
        }
    }
}
