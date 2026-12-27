using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    public class HordeTests
    {
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = new MatchFixture(realHorde: true);

        private static readonly Vector3 Far = new Vector3(0f, 0f, -200f);

        /// <summary>Moves everybody except survivor 0 far away, so there is a single target.</summary>
        private void Isolate()
        {
            for (int id = 1; id < 6; id++) _m.Place(id, Far + Vector3.right * id * 5f);
        }

        private void MakeNoise(Vector3 position, float radius, NoiseKind kind = NoiseKind.Voice, int source = -1) =>
            _m.Sim.Noise.Emit(new NoiseEvent { Position = position, Radius = radius, Kind = kind, SourceSurvivorId = source });

        [TestCase(NoiseKind.Gunshot)]
        [TestCase(NoiseKind.Voice)]
        public void AC16_NoiseInsideRadiusAttractsAndOutsideDoesNot(NoiseKind kind)
        {
            Vector3 source = new Vector3(100f, 0f, 0f);
            int near = _m.Spawn(source + Vector3.right * 19f), far = _m.Spawn(source + Vector3.right * 21f);
            _m.Ticks(5);
            MakeNoise(source, 20f, kind);
            _m.Ticks(1);
            Assert.AreEqual(ZombieMode.Investigate, _m.Z(near).Mode);
            Assert.AreNotEqual(ZombieMode.Investigate, _m.Z(far).Mode);
            float closest = float.MaxValue;
            for (int i = 0; i < 300; i++)
            {
                _m.Ticks(1);
                closest = Mathf.Min(closest, Vector3.Distance(source, _m.Z(near).Position));
            }
            Assert.Less(closest, 1.1f);
            Assert.IsFalse(_m.RealHorde.Mind(far).Alerted);
        }

        [Test]
        public void AC16_ClueIsGivenOnceAndNotUpdated()
        {
            Isolate();
            Vector3 start = _m.S(0).Position;
            int slot = _m.Spawn(start + Vector3.right * 40f, clue: start, yaw: 270f, kind: SpawnKind.Horde);
            _m.Place(0, start + Vector3.back * 60f);
            _m.Seconds(12f);
            Assert.AreEqual(start, _m.Z(slot).LastKnownPosition);
            Assert.Less(Vector3.Distance(start, _m.Z(slot).Position), 7f);
            _m.Seconds(10f);
            Assert.That(_m.Z(slot).Mode, Is.EqualTo(ZombieMode.Idle).Or.EqualTo(ZombieMode.Wander));
        }

        [Test]
        public void SightNeedsAngleLineAndConfirmation()
        {
            Isolate();
            Vector3 survivor = _m.S(0).Position;
            int facing = _m.Spawn(survivor + Vector3.forward * 10f, yaw: 180f);
            int turnedAway = _m.Spawn(survivor + new Vector3(3f, 0f, 10f), yaw: 0f);
            int tooFar = _m.Spawn(survivor + Vector3.back * 27f, yaw: 0f);
            _m.World.Walls.Add(new Bounds(survivor + new Vector3(-10f, 2f, 0f), new Vector3(1f, 4f, 40f)));
            int behindWall = _m.Spawn(survivor + Vector3.left * 13f, yaw: 90f);
            _m.Seconds(0.3f);
            Assert.AreEqual(ZombieMode.Idle, _m.Z(facing).Mode);
            _m.Seconds(0.6f);
            Assert.AreEqual(ZombieMode.Chase, _m.Z(facing).Mode);
            foreach (int slot in new[] { turnedAway, tooFar, behindWall })
                Assert.IsFalse(_m.RealHorde.Mind(slot).Alerted, slot.ToString());
        }

        [Test]
        public void LosingSightLeadsToLastKnownPositionOnly()
        {
            Isolate();
            Vector3 survivor = _m.S(0).Position;
            int slot = _m.Spawn(survivor + Vector3.forward * 12f, yaw: 180f);
            _m.Seconds(1f);
            Assert.AreEqual(ZombieMode.Chase, _m.Z(slot).Mode);
            _m.Place(0, survivor + Vector3.back * 80f);
            _m.Seconds(1f);
            Assert.AreEqual(ZombieMode.Investigate, _m.Z(slot).Mode);
            Assert.AreEqual(survivor, _m.Z(slot).LastKnownPosition);
            Assert.AreEqual(-1, _m.Z(slot).TargetSurvivorId);
        }

        [Test]
        public void ZombieBehindClosedGateIgnoresNoiseSightAndBulletsAndIsKept()
        {
            for (int id = 0; id < 6; id++) _m.Place(id, new Vector3(id * 3f, 0f, 15f));
            // The gate blocks walking only: this is the view under a half-raised shutter.
            int slot = _m.Spawn(new Vector3(0f, 0f, 24f), yaw: 180f, kind: SpawnKind.Initial);
            _m.Ticks(5);
            Assert.AreEqual(1, _m.RealHorde.Mind(slot).Region);
            for (int second = 0; second < 60; second++)
            {
                MakeNoise(_m.S(0).Position, 45f, NoiseKind.Gunshot, source: 0);
                MakeNoise(new Vector3(0f, 0f, 16f), 45f, NoiseKind.Other);
                if (second % 10 == 0)
                    Assert.AreEqual(DamageResult.Applied, _m.Sim.Damage.DamageZombie(_m.Handle(slot),
                        new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Amount = 5, Zone = HitZone.Head }));
                _m.Seconds(1f);
            }
            Assert.AreEqual(70, _m.Z(slot).Health);
            Assert.AreEqual(6, _m.Count(GameplayEventType.ZombieHit));
            Assert.IsFalse(_m.RealHorde.Mind(slot).Alerted);
            Assert.AreEqual(0, _m.Count(GameplayEventType.ZombieRemoved));
            Assert.AreEqual(1, _m.RealHorde.AliveCount);

            _m.Sim.Context.Gates[0].Mode = GateMode.Open;
            _m.World.GateBlockers.Remove(0);
            _m.Seconds(1f);
            MakeNoise(_m.S(0).Position, 45f, NoiseKind.Gunshot, source: 0);
            _m.Ticks(2);
            Assert.IsTrue(_m.RealHorde.Mind(slot).Alerted);
        }

        [Test]
        public void ZombieAttacksAtDesignPace()
        {
            Isolate();
            _m.Spawn(_m.S(0).Position + Vector3.forward * 1.2f, yaw: 180f);
            _m.Seconds(10f);
            uint[] hits = _m.Log.Where(e => e.Type == GameplayEventType.SurvivorDamaged).Select(e => e.Tick).ToArray();
            uint[] swings = _m.Log.Where(e => e.Type == GameplayEventType.ZombieAttack).Select(e => e.Tick).ToArray();
            Assert.Greater(hits.Length, 4);
            Assert.AreEqual(27, (int)(hits[0] - swings[0]));
            for (int i = 1; i < swings.Length; i++) Assert.AreEqual(90, (int)(swings[i] - swings[i - 1]), 1);
            Assert.AreEqual(100 - 10 * hits.Length, _m.S(0).Health);
            Vector3 direction = _m.Last(GameplayEventType.SurvivorDamaged).Direction;
            Assert.Less(Vector3.Angle(Vector3.back, direction), 20f);
        }

        [Test]
        public void AttackSlotIsGivenBackWhenTheVictimDies()
        {
            Isolate();
            int slot = _m.Spawn(_m.S(0).Position + Vector3.forward * 1.2f, yaw: 180f);
            for (int i = 0; i < 600 && _m.S(0).Life != LifeState.Dead; i++)
            {
                _m.Ticks(1);
                if (_m.Z(slot).Mode == ZombieMode.Attack) _m.Kill(0);
            }
            Assert.AreEqual(LifeState.Dead, _m.S(0).Life);
            _m.Seconds(2f);
            Assert.AreEqual(0, _m.RealHorde.AttackersOn(0));
            Assert.AreEqual(-1, _m.Z(slot).TargetSurvivorId);
        }

        [Test]
        public void AttackMissesWhenTargetLeavesOrIsTooHigh()
        {
            Isolate();
            Vector3 home = _m.S(0).Position;
            _m.Spawn(home + Vector3.forward * 1.2f, yaw: 180f);
            while (_m.Count(GameplayEventType.ZombieAttack) == 0) _m.Ticks(1);
            _m.Place(0, home + Vector3.back * 3f);
            _m.Seconds(0.5f);
            Assert.AreEqual(100, _m.S(0).Health);
        }

        [Test]
        public void AtMostFourAttackersAndTheRestKeepMoving()
        {
            Isolate();
            _m.Sim.Context.Debug.Invulnerable = true;
            Vector3 center = _m.S(0).Position;
            for (int i = 0; i < 12; i++) _m.Spawn(center + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 8f, yaw: i * 30f + 180f);
            var travelled = new float[12];
            for (int i = 0; i < 1200; i++)
            {
                _m.Ticks(1);
                Assert.LessOrEqual(_m.RealHorde.AttackersOn(0), 4);
                Assert.AreEqual(Enumerable.Range(0, 12).Count(s => _m.RealHorde.Mind(s).HasAttackSlot), _m.RealHorde.AttackersOn(0));
                if (i < 600) continue;
                for (int s = 0; s < 12; s++) travelled[s] += Vector3.Distance(_m.Z(s).Position, _m.Z(s).PrevPosition);
            }
            int waiting = Enumerable.Range(0, 12).Count(s => _m.Z(s).Mode == ZombieMode.WaitTurn);
            Assert.AreEqual(8, waiting);
            for (int s = 0; s < 12; s++)
            {
                if (_m.Z(s).Mode == ZombieMode.WaitTurn) Assert.Greater(travelled[s], 1f);
                Assert.Greater(HordeData.FlatDistance(_m.Z(s).Position, center), 0.6f, "Zombies must not stand inside a survivor.");
            }
            Assert.AreEqual(0, _m.Count(GameplayEventType.ZombieRemoved));
        }

        [Test]
        public void AC33_ShoveInterruptsTheSwing()
        {
            Isolate();
            int slot = _m.Spawn(_m.S(0).Position + Vector3.forward * 1.2f, yaw: 180f);
            while (_m.Z(slot).Mode != ZombieMode.Attack) _m.Ticks(1);
            _m.Ticks(10);
            Vector3 before = _m.Z(slot).Position;
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual(ZombieMode.Stagger, _m.Z(slot).Mode);
            _m.Seconds(0.7f);
            Assert.AreEqual(ZombieMode.Stagger, _m.Z(slot).Mode);
            Assert.AreEqual(1.5f, Vector3.Distance(before, _m.Z(slot).Position), 0.1f);
            Assert.AreEqual(100, _m.Z(slot).Health);
            Assert.AreEqual(100, _m.S(0).Health);
            _m.Release(0);
            _m.Seconds(0.2f);
            Assert.AreNotEqual(ZombieMode.Stagger, _m.Z(slot).Mode);
        }

        [Test]
        public void AC33_ShoveHitsAtMostFourAndRespectsCooldown()
        {
            Isolate();
            Vector3 home = _m.S(0).Position;
            for (int i = 0; i < 6; i++) _m.Spawn(home + new Vector3(-0.75f + 0.3f * i, 0f, 1.2f), chaseSpeed: 0f, yaw: 180f);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual(4, Enumerable.Range(0, 6).Count(s => _m.Z(s).Mode == ZombieMode.Stagger));
            _m.Release(0);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual(1, _m.Count(GameplayEventType.Shoved));
        }

        [Test]
        public void ShotgunKnockbackCountsOncePerShot()
        {
            _m = new MatchFixture(new MatchSetup { HumanPrimary = WeaponId.Shotgun }, realHorde: true);
            Isolate();
            _m.Config.Weapons[2].damage = 1;
            _m.Config.Weapons[2].spreadStand = 0f;
            _m.Config.Weapons[2].headMultiplier = 1f;
            Vector3 home = _m.S(0).Position;
            int slot = _m.Spawn(home + Vector3.forward * 5f, chaseSpeed: 0f, yaw: 180f);
            Vector3 before = _m.Z(slot).Position;
            _m.Brains[0].Command.Pitch = 7f;
            _m.Hold(0, CommandButtons.Fire);
            _m.Seconds(0.5f);
            Assert.AreEqual(9, _m.Count(GameplayEventType.ZombieHit), "One event per pellet, none from the horde itself.");
            Assert.AreEqual(91, _m.Z(slot).Health);
            Assert.AreEqual(0.8f, Vector3.Distance(before, _m.Z(slot).Position), 0.05f);
        }

        [Test]
        public void HeadshotsAndHeavyDamageStagger()
        {
            int slot = _m.Spawn(new Vector3(60f, 0f, 0f), chaseSpeed: 0f);
            _m.Ticks(5);
            void Hit(int amount, HitZone zone) => _m.Sim.Damage.DamageZombie(_m.Handle(slot),
                new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Amount = amount, Zone = zone });
            Hit(1, HitZone.Head);
            Assert.AreEqual(ZombieMode.Stagger, _m.Z(slot).Mode);
            _m.Seconds(0.5f);
            Assert.AreNotEqual(ZombieMode.Stagger, _m.Z(slot).Mode);
            _m.Seconds(1f);
            Hit(25, HitZone.Body);
            Assert.AreNotEqual(ZombieMode.Stagger, _m.Z(slot).Mode);
            _m.Seconds(0.3f);
            Hit(25, HitZone.Body);
            Assert.AreNotEqual(ZombieMode.Stagger, _m.Z(slot).Mode, "The first hit has left the window.");
            Hit(25, HitZone.Body);
            Assert.AreEqual(ZombieMode.Stagger, _m.Z(slot).Mode);
        }

        [Test]
        public void StaleHandlesAreIgnored()
        {
            int slot = _m.Spawn(new Vector3(60f, 0f, 0f));
            ZombieHandle old = _m.Handle(slot);
            var lethal = new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Amount = 100 };
            Assert.AreEqual(DamageResult.Killed, _m.Sim.Damage.DamageZombie(old, lethal));
            Assert.AreEqual(slot, _m.Spawn(new Vector3(60f, 0f, 0f)));
            Assert.AreEqual(DamageResult.Ignored, _m.Sim.Damage.DamageZombie(old, lethal));
            _m.RealHorde.ApplyShove(old, Vector3.right, 1f, 1f);
            _m.RealHorde.Despawn(old);
            Assert.AreEqual(100, _m.Z(slot).Health);
            Assert.AreEqual(ZombieMode.Idle, _m.Z(slot).Mode);
            Assert.AreEqual(1, _m.RealHorde.AliveCount);
            Assert.AreEqual(1, _m.Sim.Match.ZombiesKilled);
        }

        [Test]
        public void FarUnseenZombiesAreRecycledButUnalertedWanderersStay()
        {
            Vector3 far = new Vector3(0f, 0f, -90f);
            int wanderer = _m.Spawn(far, kind: SpawnKind.Initial);
            int group = _m.Spawn(far + Vector3.right * 5f, kind: SpawnKind.Group);
            _m.Seconds(14f);
            Assert.AreEqual(2, _m.RealHorde.AliveCount);
            _m.Seconds(2f);
            Assert.AreEqual(ZombieMode.Inactive, _m.Z(group).Mode);
            _m.Seconds(30f);
            Assert.AreNotEqual(ZombieMode.Inactive, _m.Z(wanderer).Mode);
            MakeNoise(_m.Z(wanderer).Position + Vector3.back * 20f, 30f);
            _m.Seconds(17f);
            Assert.AreEqual(ZombieMode.Inactive, _m.Z(wanderer).Mode);
        }

        [Test]
        public void StuckChaserIsRemovedOnlyWhenNobodyLooks()
        {
            // The fake path claims to be complete but a wall stops every step.
            _m.World.Walls.Add(new Bounds(new Vector3(-20f, 2f, -10f), new Vector3(1f, 4f, 60f)));
            int slot = _m.Spawn(new Vector3(-22f, 0f, -10f), clue: new Vector3(-10f, 0f, -10f));
            _m.Seconds(12f);
            Assert.AreEqual(ZombieMode.Inactive, _m.Z(slot).Mode);

            slot = _m.Spawn(new Vector3(-22f, 0f, -10f), clue: new Vector3(-10f, 0f, -10f));
            _m.Place(3, new Vector3(-22f, 0f, -40f));
            _m.Seconds(12f);
            Assert.AreNotEqual(ZombieMode.Inactive, _m.Z(slot).Mode);
        }

        [Test]
        public void StuckClockWaitsForThePathQueue()
        {
            var data = new HordeData(_m.Sim.Context, _m.Sim);
            var budget = new PathBudget(1);
            var corners = new Vector3[HordeData.MaxCorners];
            var locomotion = new ZombieLocomotion(data, new NavRegions(_m.Sim.Context, budget, data.Ground, corners), budget, corners);
            data.States[0].Mode = ZombieMode.Investigate;
            data.Minds[0].WaitingForPath = true;
            for (int i = 0; i < 60 * 20; i++) Assert.IsFalse(locomotion.UpdateStuck(0, SimTime.TickSeconds));
            Assert.AreEqual(0f, data.Minds[0].StuckTime);
            data.Minds[0].WaitingForPath = false;
            int ticks = 1;
            while (!locomotion.UpdateStuck(0, SimTime.TickSeconds)) ticks++;
            Assert.AreEqual(480, ticks, 2);
            Assert.IsTrue(data.Minds[0].ForcePath, "It tried another path on the way.");
        }

        [Test]
        public void UnreachableGoalIsForgottenInsteadOfPushedAgainst()
        {
            int slot = _m.Spawn(new Vector3(60f, 0f, 0f));
            _m.Ticks(5);
            _m.World.Walls.Add(new Bounds(new Vector3(65f, 2f, 0f), new Vector3(1f, 4f, 40f)));
            _m.World.PathsBlocked = true;
            MakeNoise(new Vector3(70f, 0f, 0f), 30f, source: 0);
            _m.Seconds(1f);
            Assert.AreEqual(ZombieMode.Idle, _m.Z(slot).Mode);
        }

        [TestCase(1ul)]
        [TestCase(2ul)]
        [TestCase(3ul)]
        public void AWaveComesAsABroadStreamAndNobodyIsLate(ulong seed)
        {
            const int count = 30;
            _m = new MatchFixture(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle }, realHorde: true);
            Isolate();
            _m.Sim.Context.Debug.Invulnerable = true;
            Vector3 target = _m.S(0).Position;
            // Out of one alley mouth, two abreast, as a real wave comes.
            for (int i = 0; i < count; i++)
                _m.Spawn(target + new Vector3(40f + i / 2 * 0.8f, 0f, i % 2 * 0.8f - 0.4f), clue: target, yaw: 270f, kind: SpawnKind.Horde);
            float left = 0f, right = 0f;
            int arrived = 0, level = 0;
            var passed = new bool[count];
            var there = new bool[count];
            // In single file, before zombies had lanes, the last one arrived after 10.7 s.
            for (int tick = 0; tick < 10.7f * 1.15f * SimTime.TicksPerSecond && arrived < count; tick++)
            {
                _m.Ticks(1);
                for (int slot = 0; slot < count; slot++)
                {
                    Vector3 offset = _m.Z(slot).Position - target;
                    if (!passed[slot] && offset.x < 20f)
                    {
                        passed[slot] = true;
                        level++;
                        left = Mathf.Min(left, offset.z);
                        right = Mathf.Max(right, offset.z);
                    }
                    if (there[slot] || offset.magnitude > _m.Config.Zombie.waitCircleRadius * 2f) continue;
                    there[slot] = true;
                    arrived++;
                }
            }
            Assert.AreEqual(count, level);
            Assert.GreaterOrEqual(right - left, 4f);
            Assert.AreEqual(count, arrived, "Everybody arrives in at most 115 % of the time it took in single file.");
            Assert.AreEqual(0, _m.Count(GameplayEventType.ZombieRemoved));
        }

        private static MatchFixture FullHorde(ulong seed)
        {
            var match = new MatchFixture(new MatchSetup
            {
                Seed = seed, HumanPrimary = WeaponId.Rifle,
                Debug = new DebugOptions { HoldZombieCount = true, Invulnerable = true, InfiniteReserve = true }
            }, realHorde: true, beforeStart: m => m.Level.ZombieSpawns = Enumerable.Range(0, 24)
                .Select(i => new ZombieSpawnPoint { Position = new Vector3(12f, 0f, -10f) + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * 25f }).ToArray());
            for (int id = 0; id < 6; id++)
            {
                match.Brains[id].Command.Yaw = id * 60f;
                match.Hold(id, CommandButtons.Fire);
            }
            return match;
        }

        [Test]
        public void FullHordeStaysAtCapWithinPathBudgetWithoutAllocating()
        {
            MatchFixture match = FullHorde(1);
            int most = 0;
            for (int i = 0; i < 600; i++)
            {
                match.World.PathCalls = 0;
                match.Sim.Tick();
                most = Mathf.Max(most, match.World.PathCalls);
                Assert.AreEqual(150, match.RealHorde.AliveCount);
            }
            // A sourceless noise adds one lookup of up to three searches on top of the budget.
            Assert.LessOrEqual(most, match.Config.Tech.pathsPerTick + 3);
            Assert.Greater(match.Sim.Match.ZombiesKilled, 5);
            Assert.That(() => { for (int i = 0; i < 120; i++) match.Sim.Tick(); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void SameSeedGivesTheSameHorde()
        {
            string Run(ulong seed)
            {
                MatchFixture match = FullHorde(seed);
                match.Ticks(400);
                return string.Join(";", Enumerable.Range(0, 150).Select(i => match.Z(i).Position.ToString("F4") + match.Z(i).Mode + match.Z(i).Health));
            }
            Assert.AreEqual(Run(4), Run(4));
            Assert.AreNotEqual(Run(4), Run(5));
        }

        [Test]
        public void CapIsNeverExceeded()
        {
            _m.Config.Director.hardMaxAlive = 10;
            for (int i = 0; i < 10; i++) _m.Spawn(new Vector3(60f + i, 0f, 0f));
            Assert.IsFalse(_m.RealHorde.TrySpawn(new SpawnRequest { Position = new Vector3(90f, 0f, 0f) }, out _));
            Assert.AreEqual(10, _m.RealHorde.AliveCount);
        }

        [Test]
        public void VisibilityUsesHumanFrustumBotAngleAndWalls()
        {
            _m.Ticks(1);
            bool Sees(int id, Vector3 offset) => VisibilityCheck.Sees(_m.Sim, _m.World, id, _m.S(id).Position + offset);
            // Human: half width 54 degrees plus a margin of 10. Bot: half of 100 degrees.
            Assert.IsTrue(Sees(0, Quaternion.Euler(0f, 62f, 0f) * Vector3.forward * 20f));
            Assert.IsFalse(Sees(0, Quaternion.Euler(0f, 68f, 0f) * Vector3.forward * 20f));
            Assert.IsTrue(Sees(1, Quaternion.Euler(0f, 48f, 0f) * Vector3.forward * 20f));
            Assert.IsFalse(Sees(1, Quaternion.Euler(0f, 54f, 0f) * Vector3.forward * 20f));
            _m.World.Walls.Add(new Bounds(_m.S(1).Position + new Vector3(0f, 0.6f, 10f), new Vector3(6f, 1.2f, 1f)));
            Assert.IsTrue(Sees(1, Vector3.forward * 12f), "The head shows above a low wall.");
            _m.World.Walls.Add(new Bounds(_m.S(1).Position + new Vector3(0f, 2f, 10f), new Vector3(6f, 4f, 1f)));
            Assert.IsFalse(Sees(1, Vector3.forward * 12f));
        }

        [Test]
        public void VariantsFollowWeightsAndSpeedCap()
        {
            var config = new ZombieConfig();
            var random = new SimRandom(1, RandomStream.ZombieVariant);
            var counts = new int[3];
            for (int i = 0; i < 20000; i++) counts[ZombieVariants.Pick(config, ref random)]++;
            Assert.AreEqual(0.25f, counts[0] / 20000f, 0.02f);
            Assert.AreEqual(0.55f, counts[1] / 20000f, 0.02f);
            Assert.AreEqual(3.52f, ZombieVariants.ChaseSpeed(config, 0, 1f), 0.001f);
            Assert.AreEqual(5.6f, ZombieVariants.ChaseSpeed(config, 2, 1.2f), 0.001f);
        }

        // Players stood between two motorbikes in the bus station and on a bed in the alley, and nobody could touch them.
        [TestCase(1f)]
        [TestCase(2.5f)]
        [TestCase(4f)]
        [TestCase(5.5f)]
        public void NobodyIsSafeBetweenThings(float width)
        {
            Isolate();
            Vector3 place = _m.S(0).Position;
            _m.World.Props.Add(new Bounds(place + Vector3.up * 0.4f, new Vector3(width, 0.8f, width)));
            for (int i = -1; i <= 1; i++) _m.Spawn(place + new Vector3(i, 0f, 8f), yaw: 180f, clue: place);
            _m.Seconds(10f);
            Assert.Less(_m.S(0).Health, _m.Config.Survivor.maxHealth);
        }

        // Players climbed on the wardrobes of the houses and on the shelves of the market, 2 to 2.4 metres high.
        [TestCase(1.2f, 0.6f)]
        [TestCase(2f, 0.6f)]
        [TestCase(2.4f, 0.6f)]
        [TestCase(2.4f, 1.6f)]
        public void NobodyIsSafeOnTopOfThings(float height, float width)
        {
            Isolate();
            Vector3 place = _m.S(0).Position;
            _m.World.Props.Add(new Bounds(place + Vector3.up * (height * 0.5f), new Vector3(3f, height, width)));
            _m.Place(0, place + Vector3.up * height);
            for (int i = -1; i <= 1; i++) _m.Spawn(place + new Vector3(i, 0f, 8f), yaw: 180f, clue: place);
            _m.Seconds(10f);
            Assert.AreEqual(height, _m.S(0).Position.y, 0.01f, "The survivor fell down.");
            Assert.Less(_m.S(0).Health, _m.Config.Survivor.maxHealth);
        }

        [Test]
        public void HordeStaysOnTheSurvivorsSideOfAWall()
        {
            Isolate();
            Vector3 place = _m.S(0).Position;
            // On a fallen motorbike against a wall: the nearest ground is the one behind the wall.
            _m.World.Walls.Add(new Bounds(place + new Vector3(0f, 1.5f, -0.4f), new Vector3(20f, 3f, 0.2f)));
            _m.World.Props.Add(new Bounds(place + new Vector3(0f, 0.25f, 0.15f), new Vector3(2f, 0.5f, 0.9f)));
            Assert.IsTrue(_m.World.TrySample(place, 2f, out Vector3 nearest));
            Assert.Less(nearest.z, place.z, "The trap is not set.");

            int seeing = _m.Spawn(place + Vector3.forward * 8f, yaw: 180f), hearing = _m.Spawn(place + Vector3.forward * 12f, yaw: 0f);
            _m.Ticks(5);
            MakeNoise(place, 20f, source: 0);
            _m.Ticks(1);
            Assert.AreEqual(ZombieMode.Investigate, _m.Z(hearing).Mode);
            Assert.Greater(_m.RealHorde.Mind(hearing).Goal.z, place.z);
            _m.Seconds(1.5f);
            Assert.AreEqual(ZombieMode.Chase, _m.Z(seeing).Mode);
            Assert.Greater(_m.RealHorde.Mind(seeing).Goal.z, place.z);
            _m.Seconds(8f);
            Assert.Less(_m.S(0).Health, _m.Config.Survivor.maxHealth);
        }

        [Test]
        public void GroundBehindAWallIsOnlyTheLastResort()
        {
            var world = new FlatWorld();
            var ground = new NearbyGround(world, world, 1.3f, 1.65f);
            world.Walls.Add(new Bounds(new Vector3(0f, 1.5f, -0.4f), new Vector3(20f, 3f, 0.2f)));
            Assert.IsTrue(ground.TryFind(Vector3.zero, 2f, out Vector3 found));
            Assert.AreEqual(0f, Vector3.Distance(Vector3.zero, found), 0.1f);

            world.Props.Add(new Bounds(new Vector3(0f, 0.25f, 0.15f), new Vector3(2f, 0.5f, 0.9f)));
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(ground.TryFind(Vector3.up * 0.5f, 2f, out found));
                Assert.AreEqual(0.95f, found.z, 0.3f);
            }
            // Nothing on this side: better the wrong yard than no goal, and the caller is told.
            world.Props.Add(new Bounds(new Vector3(0f, 0.25f, 5f), new Vector3(20f, 0.5f, 10.2f)));
            ground.Forget();
            Assert.IsFalse(ground.TryFind(Vector3.up * 0.5f, 2f, out found));
            Assert.Less(found.z, -0.8f);
            Assert.IsFalse(ground.TryFind(new Vector3(0f, 0.5f, 5f), 2f, out found));
            Assert.AreEqual(new Vector3(0f, 0.5f, 5f), found);
        }

        // On a parked motorbike and on a wardrobe, both against a wall. Behind the wall the ground is nearer.
        [TestCase(1.1f)]
        [TestCase(2.4f)]
        public void GroundBelowIsFoundOnTheSurvivorsSideOfTheWall(float height)
        {
            var world = new FlatWorld();
            var ground = new NearbyGround(world, world, 1.3f, 1.65f);
            Vector3 top = new Vector3(0f, height, 0f);
            world.Props.Add(new Bounds(new Vector3(0f, height * 0.5f, 0f), new Vector3(3f, height, 0.6f)));
            Assert.IsTrue(ground.TryFind(top, 2f, out Vector3 found));
            Assert.AreEqual(0f, found.y);
            Assert.AreEqual(0.65f, Mathf.Abs(found.z), 0.1f);

            world.Walls.Add(new Bounds(new Vector3(0f, 2.5f, -0.33f), new Vector3(20f, 5f, 0.04f)));
            world.Props.Add(new Bounds(new Vector3(0f, height * 0.5f, 0.2f), new Vector3(3f, height, 0.6f)));
            Assert.IsTrue(world.TrySample(top, 3f, out Vector3 nearest));
            Assert.Less(nearest.z, 0f, "The trap is not set.");
            ground.Forget();
            Assert.IsTrue(ground.TryFind(top, 2f, out found));
            Assert.AreEqual(0f, found.y);
            Assert.Greater(found.z, 0.8f);
        }
    }
}
