using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Marks: what the crosshair picks, when it is a call, and what bots do about it (GT-02).</summary>
    public class MarkTests
    {
        private const byte Talk = 120;
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = CardKit.Calm();

        private MarkState Mark(int id) => _m.Sim.Marks.Of(id);

        private ZombieHandle Handle(int slot) => new ZombieHandle((ushort)slot, _m.Horde.Get(slot).Generation);

        private void Aim(int id, Vector3 point)
        {
            Vector3 way = point - _m.Sim.Context.Eye(id);
            _m.Brains[id].Command.Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            _m.Brains[id].Command.Pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
        }

        private void Press(int id, CommandButtons with = CommandButtons.None)
        {
            _m.Hold(id, CommandButtons.Mark | with);
            _m.Ticks(1);
            _m.Release(id);
        }

        private int ZombieAt(Vector3 position)
        {
            int slot = _m.Horde.Add(position);
            Aim(0, position + Vector3.up);
            _m.Ticks(1);
            return slot;
        }

        [Test]
        public void ItPointsAtTheZombieAndGoesWithIt()
        {
            int slot = ZombieAt(new Vector3(3f, 0f, 20f));
            Press(0);
            MarkState mark = Mark(0);
            Assert.AreEqual((MarkKind.Zombie, false, slot), (mark.Kind, mark.Called, (int)mark.Slot));
            GameplayEvent told = _m.Last(GameplayEventType.MarkPlaced);
            Assert.AreEqual((0, slot, (byte)MarkKind.Zombie, (byte)0), (told.ActorId, told.TargetId, told.Param, told.Param2));
            _m.Horde.ApplyShove(Handle(slot), Vector3.right, 4f, 0f);
            _m.Ticks(1);
            Assert.AreEqual(new Vector3(7f, 0f, 20f), Mark(0).Position);
            _m.Seconds(2.3f);
            Assert.AreEqual(MarkKind.Zombie, Mark(0).Kind);
            _m.Seconds(0.2f);
            Assert.AreEqual(MarkKind.None, Mark(0).Kind, "Two and a half seconds.");
        }

        [Test]
        public void ItEndsWithTheZombie()
        {
            int slot = ZombieAt(new Vector3(3f, 0f, 20f));
            Press(0);
            _m.Horde.Despawn(Handle(slot));
            // Another one in the same place is another zombie.
            Assert.AreEqual(slot, _m.Horde.Add(new Vector3(3f, 0f, 20f)));
            _m.Ticks(1);
            Assert.AreEqual(MarkKind.None, Mark(0).Kind);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AWordAroundThePressMakesItACall(bool before)
        {
            void Speak()
            {
                _m.Brains[0].Command.Voice = Talk;
                _m.Seconds(0.2f);
                _m.Brains[0].Command.Voice = 0;
            }
            int slot = ZombieAt(new Vector3(3f, 0f, 20f));
            if (before) Speak();
            _m.Seconds(0.6f);
            Press(0);
            Assert.AreEqual(before, Mark(0).Called);
            if (!before)
            {
                _m.Seconds(0.6f);
                Speak();
            }
            Assert.AreEqual((true, slot), (Mark(0).Called, (int)Mark(0).Slot));
            Assert.AreEqual((before ? 1 : 2, (byte)1), (_m.Count(GameplayEventType.MarkPlaced), _m.Last(GameplayEventType.MarkPlaced).Param2));
            _m.Seconds(5.5f);
            Assert.AreEqual(MarkKind.Zombie, Mark(0).Kind);
            _m.Seconds(0.6f);
            Assert.AreEqual(MarkKind.None, Mark(0).Kind, "Six seconds.");
        }

        [Test]
        public void AWhistleCallsAndAWordTooEarlyOrTooLateDoesNot()
        {
            ZombieAt(new Vector3(3f, 0f, 20f));
            Press(0, CommandButtons.Whistle);
            Assert.IsTrue(Mark(0).Called);
            _m.Seconds(1.1f);
            Press(0);
            Assert.IsFalse(Mark(0).Called, "The whistle was too long ago.");
            _m.Seconds(1.1f);
            _m.Brains[0].Command.Voice = Talk;
            _m.Seconds(0.3f);
            Assert.IsFalse(Mark(0).Called, "Too late.");
            Assert.AreEqual(2, _m.Count(GameplayEventType.MarkPlaced));
        }

        [Test]
        public void ZombiesComeBeforeItemsAndItemsBeforeTheGround()
        {
            Vector3 there = _m.Level.Pickups[MatchFixture.AmmoBox].Position;
            _m.Place(0, there + new Vector3(0f, 0f, -12f));
            _m.Ticks(1);
            Aim(0, there + new Vector3(0.3f, 0.3f, 0f));
            _m.Ticks(1);
            int slot = _m.Horde.Add(there + new Vector3(0.6f, 0f, 0.5f));
            Press(0);
            Assert.AreEqual((MarkKind.Zombie, slot), (Mark(0).Kind, (int)Mark(0).Slot));
            _m.Horde.Despawn(Handle(slot));
            _m.Seconds(0.6f);
            Press(0);
            Assert.AreEqual((MarkKind.Pickup, MatchFixture.AmmoBox), (Mark(0).Kind, (int)Mark(0).Slot));
            Assert.AreEqual(-1, _m.Last(GameplayEventType.MarkPlaced).TargetId);
            _m.Sim.Context.Pickups[MatchFixture.AmmoBox].Available = false;
            _m.Ticks(1);
            Assert.AreEqual(MarkKind.None, Mark(0).Kind, "Somebody took it.");
            _m.Seconds(0.6f);
            Press(0);
            Assert.AreEqual(MarkKind.Place, Mark(0).Kind);
            Assert.AreEqual(0f, Mark(0).Position.y, 0.01f);
        }

        [Test]
        public void ANearMissCountsButNotThroughAWall()
        {
            int slot = ZombieAt(new Vector3(0f, 0f, 30f));
            Aim(0, new Vector3(1.1f, 1.2f, 30f));
            _m.Ticks(1);
            Press(0);
            Assert.AreEqual((MarkKind.Zombie, slot), (Mark(0).Kind, (int)Mark(0).Slot));
            _m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 15f), new Vector3(20f, 4f, 1f)));
            _m.Seconds(0.6f);
            Press(0);
            Assert.AreEqual(MarkKind.Place, Mark(0).Kind);
            Assert.AreEqual(14.5f, Mark(0).Position.z, 0.1f);
        }

        [Test]
        public void OnePerSurvivorAndTwoASecond()
        {
            ZombieAt(new Vector3(0f, 0f, 20f));
            int right = _m.Horde.Add(new Vector3(8f, 0f, 20f));
            for (int i = 0; i < 20; i++)
            {
                _m.Hold(0, i % 2 == 0 ? CommandButtons.Mark : CommandButtons.None);
                _m.Ticks(1);
            }
            Assert.AreEqual(1, _m.Count(GameplayEventType.MarkPlaced));
            Aim(0, new Vector3(8f, 1f, 20f));
            _m.Seconds(0.5f);
            Press(0);
            Assert.AreEqual(right, (int)Mark(0).Slot);
            _m.Seconds(0.6f);
            _m.Hold(0, CommandButtons.Mark);
            _m.Seconds(3f);
            Assert.AreEqual((3, MarkKind.None), (_m.Count(GameplayEventType.MarkPlaced), Mark(0).Kind), "Holding the key is one press.");
        }

        [Test]
        public void TheDownedCanPointAndTheDeadCannot()
        {
            for (int id = 1; id < 3; id++) _m.Horde.Add(_m.S(id).Position + Vector3.forward * 6f);
            _m.Down(1);
            _m.Kill(2);
            foreach (int id in new[] { 1, 2 }) Aim(id, _m.S(id).Position + new Vector3(0f, 0.9f, 6f));
            _m.Ticks(1);
            foreach (int id in new[] { 1, 2 }) _m.Hold(id, CommandButtons.Mark);
            _m.Ticks(1);
            Assert.AreEqual((MarkKind.Zombie, MarkKind.None), (Mark(1).Kind, Mark(2).Kind));
        }

        [Test]
        public void NobodyLearnsThatAMannequinIsNone()
        {
            _m = CardKit.Field(WeaponId.Rifle, 0);
            int slot = _m.Special(SpecialKind.Mannequin, _m.S(0).Position + Vector3.forward * 12f);
            Aim(0, _m.Z(slot).Position + Vector3.up);
            _m.Ticks(1);
            Press(0);
            Assert.AreEqual((MarkKind.Place, 0), (Mark(0).Kind, (int)Mark(0).Slot));
            Assert.AreEqual(-1, _m.Last(GameplayEventType.MarkPlaced).TargetId);
        }

        // Bots ------------------------------------------------------------------------------------------------------------

        /// <summary>A player with five bots around him, and zombies in front of them that take their time to die.</summary>
        private static MatchFixture WithBots(ulong seed, int zombies, float spread = 6f)
        {
            var m = new MatchFixture(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle }, false, f =>
            {
                f.Config.Zombie.zombieHealth = 1000000;
                f.Config.Roguelite.enabled = false;
            });
            var dice = new SimRandom(seed, RandomStream.Bot, 99);
            m.Place(0, Vector3.zero);
            for (int id = 1; id < 6; id++)
            {
                m.Sim.SetBrain(id, null);
                m.Place(id, new Vector3(dice.Range(-spread, spread), 0f, dice.Range(-spread, 1f)));
            }
            for (int i = 0; i < zombies; i++) m.Horde.Add(new Vector3(-8f + 16f * i / (zombies - 1), 0f, dice.Range(7f, 11f)));
            m.Seconds(2f);
            return m;
        }

        private static int AimingAt(MatchFixture m, int slot) => Enumerable.Range(1, 5).Count(id => m.Sim.Bots.Board.AimedAt[id] == slot);

        [Test]
        public void GT02_FourOfFiveBotsTurnToTheOneThatIsCalledOut()
        {
            for (ulong seed = 1; seed <= 50; seed++)
            {
                _m = WithBots(seed, 6);
                int slot = Enumerable.Range(0, 6).OrderBy(s => AimingAt(_m, s)).First(), before = AimingAt(_m, slot);
                Aim(0, _m.Horde.Get(slot).Position + Vector3.up);
                _m.Ticks(1);
                _m.Hold(0, CommandButtons.Mark | CommandButtons.Whistle);
                _m.Seconds(0.5f);
                Assert.AreEqual((true, slot), (Mark(0).Called, (int)Mark(0).Slot));
                Assert.GreaterOrEqual(AimingAt(_m, slot), 4, "Seed " + seed + ", " + before + " before.");
                // And they shoot at it.
                _m.Log.Clear();
                _m.Seconds(2f);
                Assert.GreaterOrEqual(_m.Log.Where(e => e.Type == GameplayEventType.ShotFired).Select(e => e.ActorId).Distinct().Count(), 4);
                _m.Release(0);
                _m.Seconds(5f);
                Assert.Less(AimingAt(_m, slot), 4, "The call is over.");
            }
        }

        [Test]
        public void GT02_NobodyLeavesTheOneHeHelps()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                _m = WithBots(seed, 4);
                _m.Down(5);
                for (int i = 0; i < 1200 && _m.S(5).ReviverId < 0; i++) _m.Ticks(1);
                int helper = _m.S(5).ReviverId;
                Assert.GreaterOrEqual(helper, 1);
                Aim(0, _m.Horde.Get(0).Position + Vector3.up);
                _m.Ticks(1);
                _m.Hold(0, CommandButtons.Mark | CommandButtons.Whistle);
                for (int i = 0; i < 300 && _m.S(5).Life == LifeState.Downed; i++)
                {
                    _m.Ticks(1);
                    Assert.IsTrue(_m.S(5).Life != LifeState.Downed || _m.S(5).ReviverId == helper, "Seed " + seed);
                }
                Assert.AreEqual(LifeState.Healthy, _m.S(5).Life);
                Assert.AreEqual(0, _m.Count(GameplayEventType.ReviveCancelled));
            }
        }

        [Test]
        public void AFingerIsNoOrder()
        {
            int silent = 0, called = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            for (int call = 0; call < 2; call++)
            {
                _m = WithBots(seed, 6);
                int slot = Enumerable.Range(0, 6).OrderBy(s => AimingAt(_m, s)).First();
                Aim(0, _m.Horde.Get(slot).Position + Vector3.up);
                _m.Ticks(1);
                _m.Hold(0, call == 1 ? CommandButtons.Mark | CommandButtons.Whistle : CommandButtons.Mark);
                _m.Seconds(0.5f);
                if (call == 1) called += AimingAt(_m, slot);
                else silent += AimingAt(_m, slot);
            }
            Assert.Greater(silent, 0, "It helps a little.");
            Assert.Less(silent, called / 2);
        }

        [Test]
        public void ACallReachesOnlyThoseWhoStandNear()
        {
            _m = WithBots(3, 6);
            var gunner = new BotGunner(_m.Sim.Bots, _m.Config.Bot, new BotGuardWatch(_m.Sim.Bots, _m.Config.Bot, 1), 1);
            var dice = new SimRandom(1, RandomStream.Bot);
            Aim(0, _m.Horde.Get(5).Position + Vector3.up);
            _m.Ticks(1);
            Press(0, CommandButtons.Whistle);
            // The others have turned to it by now, which leaves it as the last choice for anybody who only sees the finger.
            _m.Seconds(0.5f);
            _m.Sim.Context.Survivors[1].Position = new Vector3(0f, 0f, -17f);
            gunner.LookAround(_m.Sim, _m.S(1), false, ref dice);
            Assert.AreNotEqual(5, gunner.Target);
            _m.Sim.Context.Survivors[1].Position = new Vector3(0f, 0f, -15f);
            gunner.LookAround(_m.Sim, _m.S(1), false, ref dice);
            Assert.AreEqual(5, gunner.Target);
        }

        [Test]
        public void ACallBreaksTheRuleToHoldFireButNotAtAMannequin()
        {
            foreach (SpecialKind kind in new[] { SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Guard, SpecialKind.Mannequin, SpecialKind.Showman })
            {
                _m = WithBots(3, 4);
                _m.Horde.MakeSpecial(2, kind);
                _m.Sim.Bots.Board.Stances[2] = BotStance.HoldFire;
                var gunner = new BotGunner(_m.Sim.Bots, _m.Config.Bot, new BotGuardWatch(_m.Sim.Bots, _m.Config.Bot, 1), 1);
                var dice = new SimRandom(1, RandomStream.Bot);
                gunner.LookAround(_m.Sim, _m.S(1), false, ref dice);
                Assert.AreNotEqual(2, gunner.Target);
                Aim(0, _m.Horde.Get(2).Position + Vector3.up);
                _m.Ticks(1);
                Press(0, CommandButtons.Whistle);
                _m.Sim.Bots.Board.Stances[2] = BotStance.HoldFire;
                gunner.LookAround(_m.Sim, _m.S(1), false, ref dice);
                Assert.AreEqual(kind != SpecialKind.Mannequin && kind != SpecialKind.Showman, gunner.Target == 2, kind.ToString());
            }
        }
    }
}
