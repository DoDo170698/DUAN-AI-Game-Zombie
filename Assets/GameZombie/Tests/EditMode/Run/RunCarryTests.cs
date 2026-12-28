using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>CT-02, the rules: what goes along into the next stage and what a safe room does to it.</summary>
    public class RunCarryTests
    {
        private static readonly Bounds Room = new Bounds(new Vector3(0f, 1f, 100f), new Vector3(12f, 6f, 12f));

        private MatchFixture _m;

        [SetUp] public void SetUp() => Begin(null);

        private void Begin(RunCarry carry)
        {
            _m = CardKit.Match(new MatchSetup { Seed = 5, Carry = carry });
            Step();
        }

        private void Step()
        {
            _m.Ticks(1);
        }

        private void Press(int id, CardAction action)
        {
            _m.Brains[id].Command.Card = action;
            _m.Brains[id].Command.CardOffer = action >= CardAction.Vote1 ? _m.TeamCards().Offer.Number : _m.Hand(id).Offer.Number;
            Step();
            _m.Brains[id].Command.Card = CardAction.None;
            Step();
        }

        /// <summary>Six who have just begun, each with one turn open.</summary>
        internal static CarriedSurvivor[] Fresh() => Enumerable.Range(0, 6).Select(id => new CarriedSurvivor
        {
            Health = 100, Medkits = 1, Turns = 1, RerollsLeft = 1, Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 30, Reserve = 100 },
            Pistol = new WeaponState { Id = WeaponId.Pistol, Magazine = 12, Reserve = -1 }
        }).ToArray();

        private void AllInside() { for (int id = 0; id < 6; id++) _m.Place(id, new Vector3(id - 2.5f, 0f, 100f)); }
        private RunCarry Leave(RunCarry before = null) => RunRules.Leave(_m.Sim, before ?? RunCarry.Begin(77), _m.Sim.Context.Cards, Room);
        private ref SurvivorState Body(int id) => ref _m.Sim.Context.Survivors[id];

        [Test]
        public void EverythingGoesAlongUnchanged()
        {
            var before = new RunCarry { RunSeed = 77, Stage = 1, Choices = 1, Elapsed = 300f, Kills = 90, TeamTurnsDone = 2, Team = Fresh() };
            Begin(before);
            Press(0, CardAction.Take2);
            _m.OpenCabinet(0);
            Press(0, CardAction.Vote1);
            Press(0, CardAction.Reroll);
            AllInside();
            for (int id = 0; id < 6; id++)
            {
                ref SurvivorState s = ref Body(id);
                (s.Health, s.Medkits, s.Active) = (61 + id, 1, WeaponSlot.Pistol);
                (s.Primary.Magazine, s.Primary.Reserve, s.Primary.Cooldown, s.Pistol.Magazine) = (3 + id, 160 + id, 0.5f, id);
                s.Stats = new SurvivorStats { Kills = 10 + id, Headshots = 4, NoiseMade = 900, WatchTicks = 7, LastZoneEntryTick = 50, Outcome = SurvivorOutcome.Escaped };
            }
            _m.Sim.Context.Match.ZombiesKilled = 40;
            RunCarry carry = Leave(before);

            Assert.AreEqual((77ul, 2, 1, 130, 3), (carry.RunSeed, (int)carry.Stage, (int)carry.Choices, carry.Kills, (int)carry.TeamTurnsDone));
            Assert.AreEqual(300f + _m.Sim.Match.Elapsed, carry.Elapsed);
            Assert.AreEqual((_m.TeamCards().Owned, 0), (carry.TeamCards, (int)carry.TeamTurns));
            Assert.AreNotEqual(0u, carry.TeamCards);
            CarriedSurvivor me = carry.Team[0];
            Assert.AreEqual((_m.Hand(0).Owned, 1, 1, 0, 1), (me.Cards, (int)me.Turns, (int)me.TurnsDone, (int)me.RerollsLeft, (int)me.Rerolled));

            // Rich enough for the safe room to add nothing but a turn.
            RunRules.Rest(carry, _m.Config);
            for (int id = 0; id < 6; id++)
            {
                var next = new SurvivorState { Id = id, Active = WeaponSlot.Primary };
                RunRules.Arrive(carry.Team[id], ref next);
                Assert.AreEqual((61 + id, 1, 3 + id, 160 + id, 0f, id), (next.Health, next.Medkits, next.Primary.Magazine, next.Primary.Reserve, next.Primary.Cooldown, next.Pistol.Magazine));
                Assert.AreEqual((_m.S(id).Primary.Id, WeaponId.Pistol, -1), (next.Primary.Id, next.Pistol.Id, next.Pistol.Reserve));
                Assert.AreEqual(new SurvivorStats { Kills = 10 + id, Headshots = 4, NoiseMade = 900, WatchTicks = 7 }, next.Stats);
                Assert.AreEqual(_m.Hand(id).Turns + 1, carry.Team[id].Turns);
            }
            Assert.AreEqual(1, carry.TeamTurns);
        }

        [Test]
        public void TheSafeRoomFillsUpToItsLimitsAndTakesNothing()
        {
            AllInside();
            (Body(0).Health, Body(0).Medkits, Body(0).Primary.Reserve) = (12, 0, 5);
            (Body(1).Health, Body(1).Medkits, Body(1).Primary.Reserve) = (100, 2, _m.Config.Weapons[(int)Body(1).Primary.Id].reserveMax);
            _m.Down(2);
            RunCarry carry = Leave();
            RunRules.Rest(carry, _m.Config);

            int most = _m.Config.Weapons[(int)_m.S(0).Primary.Id].reserveMax;
            Assert.AreEqual((60, 1, Mathf.CeilToInt(most * _m.Config.Run.safeAmmoShare)), (carry.Team[0].Health, carry.Team[0].Medkits, carry.Team[0].Primary.Reserve));
            Assert.AreEqual((100, 2, _m.S(1).Primary.Reserve), (carry.Team[1].Health, carry.Team[1].Medkits, carry.Team[1].Primary.Reserve));
            Assert.AreEqual((false, 60), (carry.Team[2].Dead, carry.Team[2].Health), "Down, but carried inside in time.");
        }

        [Test]
        public void TheDeadAndTheLeftBehindReturnAtAPrice()
        {
            Press(1, CardAction.Take1);
            Press(2, CardAction.Take1);
            Press(3, CardAction.Take1);
            _m.OpenCabinet(0);
            Press(1, CardAction.Take1);
            Press(3, CardAction.Take1);
            uint job = 0u, second = _m.Hand(1).Owned;
            foreach (GameplayEvent e in _m.Log.Where(e => e.Type == GameplayEventType.CardTaken && e.ActorId == 1).Take(1)) job = CardKit.Bit((CardId)e.Param);
            AllInside();
            _m.Kill(1);
            _m.Kill(2);
            _m.Place(3, new Vector3(0f, 0f, 80f));
            _m.Down(3);
            Body(1).Stats.Kills = 9;
            RunCarry carry = Leave();
            CollectionAssert.AreEqual(new[] { false, true, true, true, false, false }, carry.Team.Select(s => s.Dead));
            uint only = carry.Team[2].Cards;
            RunRules.Rest(carry, _m.Config);

            Assert.IsFalse(carry.Team.Any(s => s.Dead));
            foreach (int id in new[] { 1, 2, 3 })
            {
                CarriedSurvivor s = carry.Team[id];
                WeaponConfig gun = _m.Config.Weapons[(int)_m.S(id).Primary.Id];
                Assert.AreEqual((50, 0, gun.id, gun.magazineSize, Mathf.CeilToInt(gun.reserveMax * 0.5f), CardId.None),
                    (s.Health, s.Medkits, s.Primary.Id, s.Primary.Magazine, s.Primary.Reserve, s.Newest));
                Assert.AreEqual((WeaponId.Pistol, _m.Config.Weapons[0].magazineSize, -1), (s.Pistol.Id, s.Pistol.Magazine, s.Pistol.Reserve));
            }
            Assert.AreNotEqual(second, job);
            Assert.AreEqual((job, 2, 9), (carry.Team[1].Cards, (int)carry.Team[1].TurnsDone, carry.Team[1].Stats.Kills), "The newest card is gone, the first one stays.");
            Assert.AreEqual((only, 1), (carry.Team[2].Cards, (int)carry.Team[2].TurnsDone));
        }

        /// <summary>A vest, things to throw, and guns with a silencer and rounds from a tin.</summary>
        private void Equip(int id)
        {
            ref SurvivorState s = ref Body(id);
            (s.Armor, s.Throwable, s.Throwables, s.BoostLeft) = (63, GearKind.Molotov, 2, 9f);
            s.Primary = new WeaponState { Id = WeaponId.Lmg, Magazine = 40, Reserve = 200, Rounds = RoundKind.Blast, RoundsLeft = 31, Silenced = true };
            s.Pistol = new WeaponState { Id = WeaponId.Revolver, Magazine = 5, Reserve = -1, Rounds = RoundKind.Fire, RoundsLeft = 7, Silenced = true };
        }

        [Test]
        public void WhatWasFoundGoesAlongIntoTheNextStage()
        {
            AllInside();
            Equip(0);
            WeaponState primary = Body(0).Primary, pistol = Body(0).Pistol;
            RunCarry carry = Leave();
            RunRules.Rest(carry, _m.Config);
            Begin(carry);
            Assert.AreEqual((63, GearKind.Molotov, 2), (_m.S(0).Armor, _m.S(0).Throwable, _m.S(0).Throwables));
            Assert.AreEqual((primary, pistol), (_m.S(0).Primary, _m.S(0).Pistol));
            Assert.AreEqual(0f, _m.S(0).BoostLeft, "The drink has worn off.");
        }

        [Test]
        public void WhoeverReturnsFromTheDeadHasHisGunsAndNothingOnThem()
        {
            AllInside();
            Equip(1);
            _m.Kill(1);
            RunCarry carry = Leave();
            RunRules.Rest(carry, _m.Config);
            Begin(carry);
            SurvivorState s = _m.S(1);
            Assert.AreEqual((LifeState.Healthy, 0, GearKind.None, 0), (s.Life, s.Armor, s.Throwable, s.Throwables));
            Assert.AreEqual((WeaponId.Lmg, RoundKind.Plain, 0, false), (s.Primary.Id, s.Primary.Rounds, s.Primary.RoundsLeft, s.Primary.Silenced));
            Assert.AreEqual((WeaponId.Revolver, RoundKind.Plain, 0, false), (s.Pistol.Id, s.Pistol.Rounds, s.Pistol.RoundsLeft, s.Pistol.Silenced));
        }

        /// <summary>The next stage goes on counting, also for a card that was lost.</summary>
        [Test]
        public void TheCardLogGoesOnFromTheLastStage()
        {
            var before = new RunCarry { Stage = 1, Team = Fresh(), TeamTurnsDone = 1 };
            (before.Team[0].TurnsDone, before.Team[0].Turns, before.Team[0].Newest) = (2, 1, CardId.C13);
            (before.Team[1].TurnsDone, before.Team[1].Turns) = (1, 1);
            Begin(before);
            CardId taken = _m.Hand(1).Offer.A;
            Press(1, CardAction.Take1);
            RunCarry carry = Leave(before);
            Assert.AreEqual((2, CardId.C13), ((int)carry.Team[0].TurnsDone, carry.Team[0].Newest));
            Assert.AreEqual((2, taken), ((int)carry.Team[1].TurnsDone, carry.Team[1].Newest));
            Assert.AreEqual(1, carry.TeamTurnsDone);
        }

        [Test]
        public void WithoutCardsNobodyGetsATurn()
        {
            AllInside();
            RunCarry carry = Leave();
            byte turns = carry.Team[0].Turns;
            _m.Config.Roguelite.enabled = false;
            RunRules.Rest(carry, _m.Config);
            Assert.AreEqual((turns, 0), (carry.Team[0].Turns, (int)carry.TeamTurns));
        }

        [Test]
        public void ARoadIsOneBit()
        {
            var carry = new RunCarry { RunSeed = 9, Stage = 1 };
            RunRules.TakeRoad(carry, true);
            Assert.AreEqual(1, carry.Choices);
            carry.Stage = 2;
            RunRules.TakeRoad(carry, false);
            carry.Stage = 3;
            RunRules.TakeRoad(carry, true);
            Assert.AreEqual(5, carry.Choices);
            var config = new RunConfig();
            Assert.AreEqual(RunPlanner.Offer(9, 3, carry.Choices, config).B, RunPlanner.Stage(9, 3, carry.Choices, config));
            RunRules.TakeRoad(carry, false);
            Assert.AreEqual(1, carry.Choices);
        }

        [Test]
        public void TheDoorWaitsForEverybodyOnHisFeet()
        {
            AllInside();
            Assert.IsTrue(RunRules.MayCloseDoor(_m.Sim, 0, Room));
            _m.Place(4, new Vector3(0f, 0f, 93f));
            Assert.AreEqual(1 << 4, RunRules.Outside(_m.Sim, Room));
            Assert.IsFalse(RunRules.MayCloseDoor(_m.Sim, 0, Room));
            _m.Down(4);
            Assert.AreEqual(0, RunRules.Outside(_m.Sim, Room));
            Assert.IsTrue(RunRules.MayCloseDoor(_m.Sim, 0, Room));
            Assert.IsFalse(RunRules.MayCloseDoor(_m.Sim, 4, Room));
        }

        [Test]
        public void OnlyATeamOfPlayersIsHurried()
        {
            Assert.AreEqual(-1f, RunRules.SafeSeconds(_m.Sim));
            _m.Humans(0, 3);
            Assert.AreEqual(90f, RunRules.SafeSeconds(_m.Sim));
        }

        [Test]
        public void ADeadPlayerTakesTheNearestHealthyBot()
        {
            _m.Humans(0, 1);
            Assert.AreEqual(-1, RunRules.BodyFor(_m.Sim, 0, 60f), "Still alive.");
            _m.Kill(0);
            Assert.AreEqual(-1, RunRules.BodyFor(_m.Sim, 0, 14.9f));
            Assert.AreEqual(2, RunRules.BodyFor(_m.Sim, 0, 15f), "The one next to him is a player.");
            _m.Down(2);
            Assert.AreEqual(3, RunRules.BodyFor(_m.Sim, 0, 15f));
            for (int id = 3; id < 6; id++) _m.Down(id);
            Assert.AreEqual(-1, RunRules.BodyFor(_m.Sim, 0, 15f));
        }
    }
}
