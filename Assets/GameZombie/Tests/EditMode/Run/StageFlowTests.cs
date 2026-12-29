using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>A match as one stage of a run: breaker, stand, door, safe room and the way into the next stage.</summary>
    public class StageFlowTests
    {
        private static readonly Vector3 Breaker = new Vector3(20f, 0f, 59f), Inside = new Vector3(0f, 0f, 60f);

        private MatchFixture _m;

        private void Begin(RunCarry carry = null, bool realHorde = false, System.Action<MatchFixture> change = null) =>
            _m = CardKit.Match(new MatchSetup { Seed = 1, Carry = carry ?? RunCarry.Begin(7) }, realHorde, change);

        [SetUp] public void SetUp() => Begin();

        private RunViewState Run => ((IMatchView)_m.Sim).Run.State;

        private void AllInside() { for (int id = 0; id < 6; id++) _m.Place(id, Inside + new Vector3(id % 3, 0f, id / 3)); }

        private void Throw()
        {
            _m.Ticks(1);
            _m.Place(0, Breaker);
            _m.HoldInteract(0, InteractKind.HoldBreaker, 0);
            _m.Seconds(2.1f);
            _m.Release(0);
        }

        private void OpenDoor()
        {
            Throw();
            _m.Seconds(60f);
        }

        private void Shut(int id = 0)
        {
            _m.HoldInteract(id, InteractKind.CloseSafeDoor, 0);
            _m.Seconds(2.1f);
            _m.Release(id);
        }

        private void ToSafeRoom()
        {
            OpenDoor();
            AllInside();
            Shut();
        }

        private void PickEverything()
        {
            for (int round = 0; round < 4; round++)
            {
                for (int id = 0; id < 6; id++) if (_m.Hand(id).Turns > 0) _m.Press(id, CardAction.Take1);
                if (_m.TeamCards().Turns > 0) _m.Press(0, CardAction.Vote1);
            }
        }

        private void Vote(int id, int road)
        {
            _m.Place(id, Inside + new Vector3(road == 0 ? -1.5f : 1.5f, 0f, 1.5f));
            _m.HoldInteract(id, InteractKind.TakeRoad, road);
            _m.Ticks(2);
            _m.Release(id);
        }

        [Test]
        public void TheBreakerStartsAStandOfFixedLength()
        {
            Assert.AreEqual((0, 4, 7ul), ((int)Run.Stage, (int)Run.StageCount, Run.Seed));
            Assert.AreEqual(RunPlanner.Stage(7, 0, 0, _m.Config.Run).Seed, _m.Sim.Match.Seed, "The run decides, not the setup.");
            _m.Ticks(1);
            _m.Place(0, Breaker);
            Assert.IsFalse(InteractionRules.Check(_m.Sim, 0, InteractKind.CallRescue, 0, 3f, out _), "Nobody comes to a stage.");
            _m.Sim.Context.Survivors[0].Pitch = 30f;
            Assert.IsTrue(InteractionQuery.FindFocus(_m.Sim, 0, out InteractKind kind, out _));
            Assert.AreEqual(InteractKind.HoldBreaker, kind);
            Throw();
            Assert.AreEqual((MatchPhase.Holdout, 60f), (_m.Sim.Match.Phase, _m.Sim.Match.HoldoutSeconds));
            Assert.AreEqual(0, _m.Last(GameplayEventType.StageHoldStarted).ActorId);
            Assert.IsFalse(InteractionRules.Check(_m.Sim, 0, InteractKind.HoldBreaker, 0, 3f, out _), "Only once.");
            _m.Seconds(59f);
            Assert.AreEqual((0, 0f), (_m.Count(GameplayEventType.SafeDoorOpened), Run.DoorProgress));
            _m.Seconds(1.2f);
            Assert.AreEqual((1, 1f), (_m.Count(GameplayEventType.SafeDoorOpened), Run.DoorProgress));
            _m.Seconds(30f);
            Assert.AreEqual(MatchPhase.Holdout, _m.Sim.Match.Phase, "The door waits for the team.");
        }

        [TestCase(0, 4, 140f)]
        [TestCase(28, 3, 120f)]
        [TestCase(77, 0, 60f)]
        public void WhoRanPastThemStandsLonger(int killed, int waves, float seconds)
        {
            Begin(change: f =>
            {
                f.Config.Run.stages[0].wayZombies = 100;
                f.Config.Director.leftBehindWave = 24;
                f.Config.Director.leftBehindWaveSeconds = 20f;
            });
            _m.Sim.Context.Match.ZombiesKilled = killed;
            Assert.AreEqual(waves, LeftBehind.Waves(_m.Sim), "Anybody can see it before he throws the breaker.");
            Throw();
            GameplayEvent stand = _m.Last(GameplayEventType.StageHoldStarted);
            Assert.AreEqual((waves, seconds), (stand.Amount, stand.Value));
            Assert.AreEqual((MatchPhase.Holdout, seconds), (_m.Sim.Match.Phase, _m.Sim.Match.HoldoutSeconds));
            _m.Seconds(seconds - 1f);
            Assert.AreEqual(0f, Run.DoorProgress);
            _m.Seconds(1.2f);
            Assert.AreEqual(1f, Run.DoorProgress);
        }

        [Test]
        public void WhoHuntsTheTeamIsNotLeftBehind()
        {
            Begin(realHorde: true, change: f =>
            {
                f.Config.Run.stages[0].wayZombies = 24;
                f.Config.Director.leftBehindWave = 24;
                f.Config.Director.initialWanderers = 0;
            });
            _m.Ticks(1);
            Assert.AreEqual(1, LeftBehind.Waves(_m.Sim));
            int slot = _m.Spawn(_m.S(0).Position + new Vector3(0f, 0f, 6f), yaw: 180f);
            _m.Seconds(1f);
            Assert.GreaterOrEqual(_m.Z(slot).TargetSurvivorId, 0);
            Assert.AreEqual(0, LeftBehind.Waves(_m.Sim), "It is at the stand anyway.");
        }

        /// <summary>With nothing owed they are a part of the first wave, and with something owed they pay that first.</summary>
        [TestCase(0, 0, 5)]
        [TestCase(3, 0, 2)]
        [TestCase(29, 1, 0)]
        public void WhoIsOnTheWayToTheStandCountsOnce(int owed, int waves, int early)
        {
            Begin(realHorde: true, change: f =>
            {
                f.Config.Run.stages[0].wayZombies = owed;
                f.Config.Director.leftBehindWave = 24;
                f.Config.Director.initialWanderers = 0;
            });
            _m.Ticks(1);
            // Five follow a noise, and two wander about where nobody is.
            for (int i = 0; i < 5; i++) _m.Spawn(new Vector3(-40f - i, 0f, 0f), clue: _m.S(0).Position);
            for (int i = 0; i < 2; i++) _m.Spawn(new Vector3(-90f - i, 0f, 0f));
            Throw();
            Assert.AreEqual((waves, early), (_m.Sim.Context.LeftBehind, _m.Sim.Context.Early));
        }

        [Test]
        public void TheWavesComeOnTime()
        {
            StageHold hold = new RunConfig().holds[2];
            int[] due = new[] { 0f, 4.9f, 5f, 34f, 35f, 61.9f, 62f, 90f }.Select(t => StageHoldSchedule.WavesDue(hold, t, 3f)).ToArray();
            CollectionAssert.AreEqual(new[] { 0, 0, 1, 1, 2, 2, 3, 3 }, due, "The last one is ordered with its warning.");
        }

        [Test]
        public void TheDoorShutsBehindEverybodyOnHisFeet()
        {
            OpenDoor();
            AllInside();
            _m.Place(4, Inside + Vector3.forward * 20f);
            _m.Ticks(1);
            Assert.AreEqual(1 << 4, Run.Outside);
            Assert.IsFalse(InteractionRules.Check(_m.Sim, 0, InteractKind.CloseSafeDoor, 0, 3f, out RejectReason reason));
            Assert.AreEqual(RejectReason.Busy, reason);
            Shut();
            Assert.AreEqual(MatchPhase.Holdout, _m.Sim.Match.Phase);
            _m.Down(4);
            Shut();
            Assert.AreEqual(MatchPhase.SafeRoom, _m.Sim.Match.Phase);
            Assert.AreEqual((LifeState.Healthy, 50), (_m.S(4).Life, _m.S(4).Health), "Left behind counts as dead, and the dead return.");
            Assert.IsTrue(_m.Level.RescueZoneCenter == Inside && (_m.S(4).Position - Inside).magnitude < 6f);
            Assert.AreEqual(4, _m.Last(GameplayEventType.SurvivorReturned).ActorId);
        }

        [Test]
        public void ThePhysicalDoorOpensAndShuts()
        {
            Begin(change: f => f.Level.Exit = new StageExit { Breaker = Breaker + Vector3.up, Door = Inside + Vector3.up, GateId = 1, Room = new Bounds(Inside + Vector3.up, new Vector3(12f, 4f, 12f)) });
            Assert.IsFalse(InteractionRules.TryGetPoint(_m.Sim, 0, InteractKind.OpenGate, 1, out _), "It has no switch.");
            OpenDoor();
            Assert.AreEqual(GateMode.Open, ((IMatchView)_m.Sim).Gate(1).Mode);
            AllInside();
            Shut();
            Assert.AreEqual((GateMode.Closed, 0f), (((IMatchView)_m.Sim).Gate(1).Mode, ((IMatchView)_m.Sim).Gate(1).Progress));
            Assert.AreEqual(GateMode.Closed, _m.World.AppliedGates.Last(g => g.Id == 1).Mode);
        }

        [Test]
        public void TheSafeRoomClearsTheStreetAndHealsAndReturnsTheDead()
        {
            Begin(realHorde: true, change: f => f.Config.Director.initialWanderers = 0);
            _m.Press(1, CardAction.Take1);
            _m.OpenCabinet(0);
            _m.Press(1, CardAction.Take1);
            CardId lost = (CardId)_m.Last(GameplayEventType.CardTaken).Param;
            Throw();
            _m.Sim.Context.Debug.Invulnerable = true;
            for (int i = 0; i < 5; i++) _m.Spawn(new Vector3(60f + i, 0f, 60f));
            _m.Seconds(60f);
            _m.Sim.Context.Debug.Invulnerable = false;
            _m.Kill(1);
            AllInside();
            _m.Sim.Context.Survivors[2].Health = 9;
            Shut();
            Assert.AreEqual((MatchPhase.SafeRoom, 0), (_m.Sim.Match.Phase, _m.Sim.Zombies.AliveCount));
            Assert.AreEqual((LifeState.Healthy, 50, false), (_m.S(1).Life, _m.S(1).Health, _m.Owns(1, lost)));
            Assert.AreEqual((byte)lost, _m.Last(GameplayEventType.SurvivorReturned).Param);
            Assert.AreEqual(60, _m.S(2).Health);
            _m.Seconds(30f);
            Assert.AreEqual(0, _m.Sim.Zombies.AliveCount, "Nothing comes any more.");
        }

        [Test]
        public void WhoeverIsInsideWhenTheDoorShutsFallsDeadBeforeTheirEyes()
        {
            Begin(realHorde: true, change: f => f.Config.Director.initialWanderers = 0);
            _m.Sim.Context.Debug.Invulnerable = true;
            OpenDoor();
            AllInside();
            _m.HoldInteract(0, InteractKind.CloseSafeDoor, 0);
            _m.Seconds(1.8f);
            for (int slot = 0; slot < _m.Sim.Zombies.Capacity; slot++) _m.Sim.Context.Horde.Despawn(new ZombieHandle((ushort)slot, _m.Z(slot).Generation));
            int inside = _m.Spawn(Inside + Vector3.forward * 2f, 0f), outside = _m.Spawn(Inside + Vector3.forward * 40f, 0f);
            int kills = Enumerable.Range(0, 6).Sum(id => _m.S(id).Stats.Kills);
            _m.Log.Clear();
            _m.Seconds(0.4f);
            Assert.AreEqual((MatchPhase.SafeRoom, 0), (_m.Sim.Match.Phase, _m.Sim.Zombies.AliveCount));
            Assert.AreEqual(inside, _m.Log.Single(e => e.Type == GameplayEventType.ZombieKilled && e.ActorId < 0).TargetId);
            Assert.IsTrue(_m.Log.Any(e => e.Type == GameplayEventType.ZombieRemoved && e.TargetId == outside));
            Assert.AreEqual(kills, Enumerable.Range(0, 6).Sum(id => _m.S(id).Stats.Kills));
        }

        [Test]
        public void TheTeamTakesItsCardsAndTheRoadThePlayerChose([Values(0, 1)] int road)
        {
            ToSafeRoom();
            (StagePlan a, StagePlan b) = RunPlanner.Offer(7, 1, 0, _m.Config.Run);
            Assert.AreEqual((a, b), (Run.OfferA, Run.OfferB));
            Assert.AreEqual(2, _m.Hand(3).Turns, "The one from the start and the one of the room.");
            Assert.AreEqual(1, _m.TeamCards().Turns);
            _m.Seconds(100f);
            Assert.AreEqual((MatchPhase.SafeRoom, -1f), (_m.Sim.Match.Phase, Run.SafeLeft), "One player alone is never hurried.");
            Vote(3, 1 - road);
            Assert.AreEqual(0, Run.Votes, "Bots have no say.");
            Vote(0, road);
            Assert.AreEqual((byte)road, _m.Last(GameplayEventType.RouteChosen).Param);
            Assert.AreEqual((MatchPhase.SafeRoom, true), (_m.Sim.Match.Phase, _m.Sim.Carry == null));
            PickEverything();
            Assert.AreEqual((MatchPhase.Ended, MatchResult.StageCleared), (_m.Sim.Match.Phase, _m.Sim.Match.Result));
            Assert.AreEqual((1, 0), (_m.Count(GameplayEventType.StageEnded), _m.Count(GameplayEventType.MatchEnded)));
            RunCarry carry = _m.Sim.Carry;
            Assert.AreEqual((7ul, 1, road), (carry.RunSeed, (int)carry.Stage, (int)carry.Choices));
            Assert.IsTrue(RunRules.IsValid(carry, _m.Config));

            CarriedSurvivor me = carry.Team[0];
            Begin(carry);
            Assert.AreEqual((1, road == 0 ? a : b), ((int)Run.Stage, Run.Plan));
            Assert.AreEqual((me.Cards, me.Health, me.Primary, me.Stats), (_m.Hand(0).Owned, _m.S(0).Health, _m.S(0).Primary, _m.S(0).Stats));
            Assert.AreEqual(0, _m.Hand(0).Turns, "Only the first stage begins with a card.");
            _m.OpenCabinet(0);
            CollectionAssert.AreEqual(CardOffers.Personal(7, 0, me.TurnsDone, 0, me.Cards, _m.Config.Cards).Cards(), _m.Hand(0).Offer.Cards());
        }

        [Test]
        public void AMedkitUsedInTheRoomLiesOnTheShelfAgain()
        {
            OpenDoor();
            _m.Kill(1);
            AllInside();
            _m.Sim.Context.Survivors[0].Health = _m.Sim.Context.Survivors[2].Health = 9;
            Shut();
            Assert.AreEqual((1, 0), (_m.S(0).Medkits, _m.S(1).Medkits), "The dead come back without one.");
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(_m.Config.Survivor.medkitUseSeconds + 0.2f);
            _m.Release(0);
            Assert.AreEqual((0, 100), (_m.S(0).Medkits, _m.S(0).Health));
            Vote(0, 0);
            PickEverything();
            Assert.AreEqual((1, 0, 1), (_m.Sim.Carry.Team[0].Medkits, _m.Sim.Carry.Team[1].Medkits, _m.Sim.Carry.Team[2].Medkits));
        }

        [Test]
        public void SeveralPlayersAreHurriedAndKeepWhatTheyDidNotPick()
        {
            ToSafeRoom();
            _m.Humans(0, 1);
            _m.Seconds(1f);
            Assert.AreEqual(89f, Run.SafeLeft, 0.1f);
            Vote(0, 1);
            Assert.AreEqual(20f, Run.VoteLeft, 0.2f);
            _m.Seconds(21f);
            Assert.AreEqual(2, Run.Road, "The vote closes by its own clock.");
            _m.Seconds(68.5f);
            Assert.AreEqual(MatchResult.StageCleared, _m.Sim.Match.Result);
            RunCarry carry = _m.Sim.Carry;
            Assert.AreEqual((2, 1), ((int)carry.Team[0].Turns, (int)carry.TeamTurns));
            CardOffer open = _m.Hand(0).Offer;
            Begin(carry);
            CollectionAssert.AreEqual(open.Cards(), _m.Hand(0).Offer.Cards());
            Assert.AreEqual(2, _m.Hand(0).Turns);
        }

        [Test]
        public void ADeadPlayerGoesOnAsABotUntilTheSafeRoom()
        {
            Throw();
            _m.Kill(0);
            _m.Seconds(10f);
            Assert.AreEqual(-1, _m.Sim.Stage.TakeBody(0));
            Assert.AreEqual(5f, _m.Sim.Stage.TakeBodyIn(0), 0.1f);
            _m.Seconds(5.1f);
            Assert.AreEqual(-1, _m.Sim.Stage.TakeBody(3), "Not dead.");
            ISurvivorBrain me = _m.Brains[0];
            int body = _m.Sim.Stage.TakeBody(0);
            Assert.AreEqual((true, true, false), (body > 0, _m.S(body).IsHuman, _m.S(0).IsHuman));
            Assert.AreSame(me, _m.Sim.Context.Runtime[body].Brain);
            _m.Ticks(1);
            Assert.AreEqual((0, body), (_m.Last(GameplayEventType.BodyTaken).ActorId, _m.Last(GameplayEventType.BodyTaken).TargetId));

            // Dies again: the next one, and still the same seat.
            _m.Kill(body);
            _m.Seconds(15.1f);
            int second = _m.Sim.Stage.TakeBody(body);
            Assert.IsTrue(second > 0 && second != body);
            _m.Seconds(31f);
            AllInside();
            _m.Release(second);
            _m.HoldInteract(0, InteractKind.CloseSafeDoor, 0);
            _m.Seconds(2.2f);
            Assert.AreEqual(MatchPhase.SafeRoom, _m.Sim.Match.Phase);
            Assert.AreSame(me, _m.Sim.Context.Runtime[0].Brain);
            Assert.AreEqual((true, false, false), (_m.S(0).IsHuman, _m.S(body).IsHuman, _m.S(second).IsHuman));
            Assert.AreEqual((0, 0), (_m.Last(GameplayEventType.BodyTaken).ActorId, _m.Last(GameplayEventType.BodyTaken).TargetId));
        }

        [Test]
        public void TheLastStageEndsLikeAMatch()
        {
            Begin(new RunCarry { RunSeed = 7, Stage = 3, Team = RunCarryTests.Fresh() });
            _m.Ticks(1);
            _m.Place(0, Breaker);
            Assert.IsFalse(InteractionRules.Check(_m.Sim, 0, InteractKind.HoldBreaker, 0, 3f, out _));
            Assert.IsTrue(InteractionRules.Check(_m.Sim, 0, InteractKind.CallRescue, 0, 3f, out _));
            for (int id = 0; id < 6; id++) _m.Down(id);
            _m.Ticks(1);
            Assert.AreEqual((MatchResult.Lost, true), (_m.Sim.Match.Result, _m.Sim.Carry == null));
            Assert.Throws<System.ArgumentException>(() => Begin(new RunCarry { RunSeed = 7, Stage = 4, Team = RunCarryTests.Fresh() }));
        }

        [Test]
        public void ARoadKeepsItsPromise()
        {
            var config = new MatchConfig();
            LevelData level = MatchFixture.CreateLevel();
            level.Pickups = Enumerable.Range(0, 40).Select(i => new PickupState
            {
                Id = i, Kind = i % 2 == 0 ? PickupKind.Medkit : PickupKind.AmmoBox, Available = true, Position = new Vector3(i, 0f, 10f + 20f * (i % 3))
            }).ToArray();
            (int medkits, int boxes, int early) Items(RouteMark mark)
            {
                MatchLayout layout = MatchLayout.Choose(5, level, config, new StagePlan { Index = 1, Mark = mark });
                int[] active = Enumerable.Range(0, 40).Where(i => layout.PickupActive[i]).ToArray();
                return (active.Count(i => i % 2 == 0), active.Count(i => i % 2 == 1), active.Count(i => i % 2 == 0 && i % 3 == 0));
            }
            (int medkits, int boxes, int early) crowded = Items(RouteMark.Crowded), quiet = Items(RouteMark.Quiet), familiar = Items(RouteMark.Familiar);
            Assert.AreEqual((3, 5), (crowded.medkits, crowded.boxes));
            Assert.AreEqual((5, 5, crowded.early + 2), quiet);
            Assert.AreEqual((3, 6), (familiar.medkits, familiar.boxes));

            // As few places as the stages have: two before the first gate, three behind it.
            level.Pickups = new[] { 5f, 12f, 25f, 30f, 35f }.Select((z, i) => new PickupState { Id = i, Kind = PickupKind.Medkit, Available = true, Position = new Vector3(i, 0f, z) }).ToArray();
            for (ulong seed = 1; seed <= 100; seed++)
            {
                bool[] Lie(RouteMark mark, byte stage) => MatchLayout.Choose(seed, level, config, new StagePlan { Index = stage, Mark = mark }).PickupActive;
                Assert.AreEqual(3, Lie(RouteMark.Familiar, 2).Count(active => active), "seed " + seed);
                Assert.IsTrue(Lie(RouteMark.Quiet, 2).All(active => active), "All that was promised lies there, seed " + seed);
            }

            config.Run.rainChance = config.Run.jamChance = 0f;
            StageRules Rules(byte stage, byte choices) => new StageRules(new RunCarry { RunSeed = 7, Stage = stage, Choices = choices }, config.Run);
            StageRules[] all = { Rules(1, 0), Rules(1, 1), Rules(2, 0), Rules(2, 2) };
            Assert.AreEqual((1.15f, 1, 1f), all.Where(r => r.Plan.Mark == RouteMark.Crowded).Select(r => (r.HordeScale, r.ExtraRerolls, r.NoiseScale)).First());
            Assert.AreEqual((0.65f, 0, 1.3f), all.Where(r => r.Plan.Mark == RouteMark.Quiet).Select(r => (r.HordeScale, r.ExtraRerolls, r.NoiseScale)).First());
            Assert.AreEqual(60f * (config.Run.stages[1].startMinute + config.Run.stages[1].minuteRate), all[0].CurveSeconds(60f), 1e-3f);

            var bus = new NoiseBus { TeamScale = 1.3f };
            bus.Emit(new NoiseEvent { Radius = 10f, SourceSurvivorId = 2 });
            bus.Emit(new NoiseEvent { Radius = 10f, SourceSurvivorId = -1 });
            Assert.AreEqual((13f, 10f), (bus[0].Radius, bus[1].Radius));
        }

        /// <summary>Two boxes more, in the vehicles; everything else lies where it lies on any other road.</summary>
        [Test]
        public void AJamHasAmmunitionInIt()
        {
            var config = new MatchConfig();
            config.Run.familiarAmmoBoxes = 0;
            PickupState At(int id, PickupKind kind) => new PickupState { Id = id, Kind = kind, Available = true, Position = new Vector3(id, 0f, 10f + 20f * (id % 3)) };
            LevelData level = MatchFixture.CreateLevel();
            level.Pickups = Enumerable.Range(0, 40).Select(i => At(i, i % 2 == 0 ? PickupKind.Medkit : PickupKind.AmmoBox)).ToArray();
            MatchLayout usual = MatchLayout.Choose(5, level, config, new StagePlan { Index = 1, Mark = RouteMark.Familiar });
            level.Pickups = level.Pickups.Concat(new[] { At(40, PickupKind.AmmoBox), At(41, PickupKind.AmmoBox) }).ToArray();
            level.JamBoxes = 2;
            MatchLayout jam = MatchLayout.Choose(5, level, config, new StagePlan { Index = 1, Mark = RouteMark.Jam });
            CollectionAssert.AreEqual(Enumerable.Range(0, 40).Select(i => usual.PickupActive[i]).Concat(new[] { true, true }), Enumerable.Range(0, 42).Select(i => jam.PickupActive[i]));
            Assert.AreEqual(usual.ObstacleGroup, jam.ObstacleGroup);
            StageRules rules = new StageRules(RunShortcut.To(7, 1, WeaponId.Rifle, new MatchConfig(), RunVariant.Usual, RouteMark.Jam), new RunConfig());
            Assert.AreEqual((RouteMark.Jam, 1f, 0, 1f, 1f), (rules.Plan.Mark, rules.HordeScale, rules.ExtraRerolls, rules.NoiseScale, rules.RainNoiseScale), "nothing else");
        }

        [Test]
        public void OnePlayerAloneIsNotStuckOnTheCardOfTheTeam()
        {
            ToSafeRoom();
            Vote(0, 0);
            _m.Seconds(60f);
            Assert.AreEqual((1, -1f), ((int)_m.TeamCards().Turns, _m.TeamCards().VoteLeft), "His own cards are never hurried.");
            for (int id = 0; id < 6; id++) while (_m.Hand(id).Turns > 0) _m.Press(id, CardAction.Take1);
            float since = 0f;
            void Wait(float until) { _m.Seconds(until - since); since = until; }
            Wait(29f);
            Assert.AreEqual((1, -1f), ((int)_m.TeamCards().Turns, _m.TeamCards().VoteLeft));
            Wait(35f);
            Assert.AreEqual(10f, _m.TeamCards().VoteLeft, 0.8f, "The last 15 of 45 seconds are counted down.");
            uint wanted = 1u << (int)_m.TeamCards().Offer[BotCards.DecideTeam(_m.Sim)];
            Wait(43f);
            Assert.AreEqual(MatchPhase.SafeRoom, _m.Sim.Match.Phase);
            Wait(46f);
            Assert.AreEqual((wanted, MatchResult.StageCleared), (_m.TeamCards().Owned, _m.Sim.Match.Result));

            Begin();
            ToSafeRoom();
            _m.Humans(0, 1);
            for (int id = 0; id < 6; id++) while (_m.Hand(id).Turns > 0) _m.Press(id, CardAction.Take1);
            _m.Seconds(50f);
            Assert.AreEqual((1, -1f), ((int)_m.TeamCards().Turns, _m.TeamCards().VoteLeft), "Two players have the clock of the room.");
        }

        [Test]
        public void ASafeRoomAllocatesNothingWhileTheTeamThinks()
        {
            ToSafeRoom();
            _m.Humans(0, 1);
            _m.Seconds(2f);
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++) _m.Sim.Tick();
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated);
        }
    }
}
