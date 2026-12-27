using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>The home-made SMG and the machete: where they lie, what they do, and who takes them.</summary>
    public class GunTests
    {
        private const int Smg = 2, Machete = 3;

        /// <summary>Four places, two of them used, with both guns in the match.</summary>
        private static void WithGuns(MatchFixture m)
        {
            m.Config.Roguelite.foundGuns = true;
            m.Config.Roguelite.smgChance = m.Config.Roguelite.macheteChance = 1f;
            m.Config.Rescue.mapMedkits = m.Config.Rescue.mapAmmoBoxes = 1;
            m.Level.Pickups = Enumerable.Range(0, 4).Select(i => new PickupState
            {
                Id = i, Kind = i % 2 == 0 ? PickupKind.Medkit : PickupKind.AmmoBox, Position = new Vector3(-30f, 0f, 3f * i), Available = true
            }).ToArray();
        }

        private static int Find(MatchFixture m, WeaponId gun) => Enumerable.Range(0, m.Sim.PickupCount).Single(i => m.Sim.Pickup(i).Kind == PickupKind.Gun && m.Sim.Pickup(i).Gun.Id == gun);

        private static void Take(MatchFixture m, int id, int pickup)
        {
            m.Place(id, m.Sim.Pickup(pickup).Position + Vector3.right * 0.5f);
            m.Release(id);
            m.HoldInteract(id, InteractKind.Pickup, pickup);
            m.Ticks(1);
            m.Release(id);
        }

        private static MatchFixture Armed(WeaponId gun, bool realHorde = true)
        {
            var m = new MatchFixture(new MatchSetup { Seed = 1, HumanPrimary = gun }, realHorde);
            for (int id = 1; id < 6; id++) m.Place(id, new Vector3(id * 5f, 0f, -200f));
            m.Place(0, Vector3.zero);
            return m;
        }

        // Where they lie ----------------------------------------------------------------------------------------------

        [Test]
        public void AStageHasAtMostOneOfEachWhereNothingElseLies()
        {
            MatchConfig without = new MatchConfig(), with = new MatchConfig();
            with.Roguelite.foundGuns = true;
            LevelData level = MatchFixture.CreateLevel();
            level.Pickups = Enumerable.Range(0, 30).Select(i => new PickupState
            {
                Id = i, Kind = i < 24 ? i % 3 == 0 ? PickupKind.Medkit : PickupKind.AmmoBox : PickupKind.AmmoHalf, Position = new Vector3(i, 0f, 20f * (i % 3) + 5f), Available = i < 24
            }).ToArray();
            int smgs = 0, machetes = 0;
            var places = new HashSet<int>();
            for (ulong seed = 0; seed < 4000; seed++)
            {
                MatchLayout plain = MatchLayout.Choose(seed, level, without), found = MatchLayout.Choose(seed, level, with);
                Assert.IsEmpty(plain.Guns);
                CollectionAssert.AreEqual(found.Guns, MatchLayout.Choose(seed, level, with).Guns);
                Assert.IsTrue(found.Guns.Length <= 2 && found.Guns.Select(g => g.Gun).Distinct().Count() == found.Guns.Length);
                foreach ((int pickup, WeaponId gun) in found.Guns)
                {
                    Assert.IsTrue(!plain.PickupActive[pickup] && found.PickupActive[pickup] && pickup < 24);
                    found.PickupActive[pickup] = false;
                    places.Add(pickup);
                    if (gun == WeaponId.Smg) smgs++;
                    else if (gun == WeaponId.Machete) machetes++;
                    else Assert.Fail(gun.ToString());
                }
                CollectionAssert.AreEqual(plain.PickupActive, found.PickupActive, "Everything else stays where it was.");
                Assert.AreEqual((plain.ObstacleGroup, plain.LiveMannequins.Length), (found.ObstacleGroup, found.LiveMannequins.Length));
            }
            Assert.AreEqual(4000 * with.Roguelite.smgChance, smgs, 120f);
            Assert.AreEqual(4000 * with.Roguelite.macheteChance, machetes, 120f);
            Assert.AreEqual(24, places.Count);
        }

        [Test]
        public void ALevelWithoutRoomHasNone()
        {
            var config = new MatchConfig();
            config.Roguelite.foundGuns = true;
            Assert.IsEmpty(MatchLayout.Choose(1, MatchFixture.CreateLevel(), config).Guns);
        }

        // Taking one -------------------------------------------------------------------------------------------------

        [Test]
        public void WhoeverTakesAGunLeavesHisOwnAndCanTakeItBack()
        {
            var m = new MatchFixture(beforeStart: WithGuns);
            int smg = Find(m, WeaponId.Smg);
            ref SurvivorState s = ref m.Sim.Context.Survivors[0];
            s.Primary.Magazine = 7;
            s.Primary.Reserve = 55;
            s.Active = WeaponSlot.Pistol;
            Take(m, 0, smg);
            Assert.AreEqual((WeaponId.Smg, 40, 100, WeaponSlot.Primary), (s.Primary.Id, s.Primary.Magazine, s.Primary.Reserve, s.Active));
            Assert.Greater(s.EquipLeft, 0.3f);
            GameplayEvent e = m.Last(GameplayEventType.PickupTaken);
            Assert.AreEqual((0, (byte)PickupKind.Gun, (int)WeaponId.Smg), (e.ActorId, e.Param, e.Amount));
            PickupState left = m.Sim.Pickup(smg);
            Assert.AreEqual((PickupKind.Gun, true, WeaponId.Rifle, 7, 55), (left.Kind, left.Available, left.Gun.Id, left.Gun.Magazine, left.Gun.Reserve));
            Take(m, 0, smg);
            Assert.AreEqual((WeaponId.Rifle, 7, 55), (s.Primary.Id, s.Primary.Magazine, s.Primary.Reserve));
            Assert.AreEqual(WeaponId.Smg, m.Sim.Pickup(smg).Gun.Id);
        }

        [Test]
        public void AHeldButtonDoesNotSwapBackAndForth()
        {
            var m = new MatchFixture(beforeStart: WithGuns);
            int smg = Find(m, WeaponId.Smg);
            Take(m, 0, smg);
            m.HoldInteract(0, InteractKind.Pickup, smg);
            m.Ticks(60);
            Assert.AreEqual(2, m.Count(GameplayEventType.PickupTaken));
        }

        [Test]
        public void ABoxFillsTheSmgAndIsNoUseWithABlade()
        {
            var m = new MatchFixture(beforeStart: WithGuns);
            int box = Enumerable.Range(0, 4).Single(i => m.Sim.Pickup(i).Available && m.Sim.Pickup(i).Kind == PickupKind.AmmoBox);
            Take(m, 0, Find(m, WeaponId.Machete));
            Assert.AreEqual((WeaponId.Machete, 1, -1), (m.S(0).Primary.Id, m.S(0).Primary.Magazine, m.S(0).Primary.Reserve));
            Take(m, 0, box);
            Assert.AreEqual((true, 1), (m.Sim.Pickup(box).Available, m.Rejections(RejectReason.AmmoFull)));
            Take(m, 0, Find(m, WeaponId.Smg));
            m.Sim.Context.Survivors[0].Primary.Reserve = 50;
            Take(m, 0, box);
            Assert.AreEqual((false, 150), (m.Sim.Pickup(box).Available, m.S(0).Primary.Reserve));
        }

        [Test]
        public void BothGoAlongToTheNextStage()
        {
            var config = new MatchConfig();
            foreach (WeaponId gun in new[] { WeaponId.Smg, WeaponId.Machete })
            {
                RunCarry carry = RunShortcut.To(7, 2, gun, config, RunVariant.Usual);
                Assert.AreEqual(gun, carry.Team[0].Primary.Id);
                Assert.IsTrue(RunRules.IsValid(carry, config));
                RunRules.Rest(carry, config);
                Assert.IsTrue(RunRules.IsValid(carry, config));
                carry.Team[0].Dead = true;
                RunRules.Rest(carry, config);
                Assert.IsTrue(RunRules.IsValid(carry, config) && carry.Team[0].Primary.Id == gun, "back from the dead with the same one");
                MatchFixture m = CardKit.Match(new MatchSetup { Seed = 1, Carry = carry });
                Assert.AreEqual(carry.Team[0].Primary, m.S(0).Primary);
                carry.Team[0].Primary.Magazine = 41;
                Assert.IsFalse(RunRules.IsValid(carry, config));
            }
        }

        // The blade ---------------------------------------------------------------------------------------------------

        [Test]
        public void TwoSwingsKillThreeInFrontOfHim()
        {
            MatchFixture m = Armed(WeaponId.Machete);
            int[] near = { m.Spawn(new Vector3(-0.8f, 0f, 1.2f), 0f), m.Spawn(new Vector3(0f, 0f, 1.4f), 0f), m.Spawn(new Vector3(0.8f, 0f, 1.3f), 0f) };
            int fourth = m.Spawn(new Vector3(0.2f, 0f, 1.9f), 0f), behind = m.Spawn(new Vector3(0f, 0f, -1.2f), 0f), away = m.Spawn(new Vector3(0f, 0f, 4f), 0f);
            m.Hold(0, CommandButtons.Fire);
            m.Ticks(1);
            foreach (int slot in near) Assert.AreEqual(45, m.Z(slot).Health);
            foreach (int slot in new[] { fourth, behind, away }) Assert.AreEqual(100, m.Z(slot).Health);
            Assert.AreEqual((1, 1, 1), (m.S(0).Stats.ShotsFired, m.S(0).Stats.ShotsHit, m.S(0).Primary.Magazine), "Nothing is used up.");
            Assert.AreEqual((byte)WeaponId.Machete, m.Last(GameplayEventType.ShotFired).Param);
            Assert.AreEqual(3, m.Last(GameplayEventType.ShotFired).Amount);
            for (int i = 0; i < 60 && m.Count(GameplayEventType.ShotFired) < 2; i++) m.Ticks(1);
            Assert.AreEqual(0.6f, SimTime.ToSeconds(m.Sim.Match.Tick) - SimTime.TickSeconds, 0.05f);
            Assert.AreEqual(3, m.S(0).Stats.Kills);
            Assert.AreEqual(0, m.Count(GameplayEventType.BulletImpact) + m.Count(GameplayEventType.DryFire) + m.Count(GameplayEventType.ReloadStarted));
        }

        [Test]
        public void ItIsQuietAndPushesALittle()
        {
            MatchFixture m = Armed(WeaponId.Machete);
            int struck = m.Spawn(new Vector3(0f, 0f, 1.5f), 0f), sleeper = m.Spawn(new Vector3(0f, 0f, -9f), 0f, yaw: 180f);
            m.Hold(0, CommandButtons.Fire);
            m.Ticks(1);
            m.Release(0);
            m.Seconds(0.3f);
            Assert.AreEqual(2f, m.Z(struck).Position.z, 0.25f);
            Assert.Less(m.Z(sleeper).TargetSurvivorId, 0, "A shot would have woken it.");
            Assert.AreEqual(8, m.S(0).Stats.NoiseMade);
        }

        [Test]
        public void AWallStopsItAndNobodyReloadsOrAimsWithIt()
        {
            MatchFixture m = Armed(WeaponId.Machete);
            m.Hold(0, CommandButtons.Reload | CommandButtons.Aim);
            m.Ticks(30);
            Assert.IsFalse(m.S(0).Reloading || m.S(0).Aiming);
            Assert.AreEqual(0f, m.S(0).AdsProgress, "and the camera stays where it is");
            Assert.AreEqual(0, m.Count(GameplayEventType.CommandRejected));
            m.Release(0);
            m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 1f), new Vector3(6f, 4f, 0.2f)));
            int beyond = m.Spawn(new Vector3(0f, 0f, 1.7f), 0f);
            m.Hold(0, CommandButtons.Fire);
            m.Ticks(40);
            Assert.AreEqual(100, m.Z(beyond).Health);
        }

        [Test]
        public void ChanDatMakesTheFirstBlowDeadly()
        {
            MatchFixture m = Armed(WeaponId.Machete);
            m.Sim.Context.Cards.Give(0, CardId.C04);
            int sleeper = m.Spawn(new Vector3(0f, 0f, 1.5f), 0f);
            m.Hold(0, CommandButtons.Fire);
            m.Ticks(1);
            Assert.AreEqual(1, m.S(0).Stats.Kills);
        }

        [Test]
        public void SwingingAllocatesNothing()
        {
            MatchFixture m = Armed(WeaponId.Machete);
            m.Sim.Context.Debug.Invulnerable = true;
            m.Hold(0, CommandButtons.Fire);
            for (int i = 0; i < 1200; i++) m.Sim.Tick();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++) m.Sim.Tick();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, allocated);
        }

        // How strong they are ------------------------------------------------------------------------------------------

        /// <summary>Until n zombies in a row across the way are dead, by a hand that goes from one to the next and pulls against the recoil.</summary>
        private static float SecondsFor(WeaponId gun, int zombies, float distance, bool comes = false)
        {
            MatchFixture m = Armed(gun);
            m.Sim.Context.Debug.Invulnerable = true;
            int[] slots = Enumerable.Range(0, zombies).Select(i => m.Spawn(new Vector3((i - (zombies - 1) * 0.5f) * 0.9f, 0f, distance), comes ? 4.4f : 0f, 180f, SpawnKind.Group, comes ? Vector3.zero : (Vector3?)null)).ToArray();
            int ticks = 0;
            for (; ticks < 1800; ticks++)
            {
                int next = Array.FindIndex(slots, slot => m.Z(slot).Mode != ZombieMode.Inactive && m.Z(slot).Health > 0);
                if (next < 0) break;
                Vector3 to = m.Z(slots[next]).Position + Vector3.up * 1.15f - SurvivorGeometry.EyePosition(m.S(0), m.Config.Survivor);
                m.Brains[0].Command.Yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - m.S(0).RecoilYaw;
                m.Brains[0].Command.Pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg - m.S(0).RecoilPitch;
                // The shotgun wants a new press for every shot.
                m.Hold(0, (ticks % 2 == 0 || gun != WeaponId.Shotgun ? CommandButtons.Fire : 0) | (distance > 8f ? CommandButtons.Aim : 0));
                m.Ticks(1);
            }
            return ticks * SimTime.TickSeconds;
        }

        [Test]
        public void EveryGunHasADistanceOfItsOwn()
        {
            WeaponId[] guns = { WeaponId.Pistol, WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Smg, WeaponId.Machete };
            var times = new Dictionary<(WeaponId, float), float>();
            foreach (float distance in new[] { 6f, 12f, 25f, 40f })
                foreach (WeaponId gun in guns.Skip(1))
                    if (gun != WeaponId.Machete) times[(gun, distance)] = SecondsFor(gun, 6, distance);
            // Zero: they come running from 8 m.
            foreach (WeaponId gun in guns) times[(gun, 0f)] = SecondsFor(gun, 6, 8f, comes: true);
            foreach (WeaponId gun in guns)
                Console.WriteLine("      six zombies, " + gun + ": " + string.Join(", ", times.Where(t => t.Key.Item1 == gun).Select(t => t.Key.Item2 + " m " + t.Value.ToString("0.0") + " s")));
            Assert.Less(times[(WeaponId.Smg, 6f)], times[(WeaponId.Rifle, 6f)], "the SMG for a crowd close by");
            Assert.Greater(times[(WeaponId.Smg, 25f)], times[(WeaponId.Rifle, 25f)], "the rifle for everything beyond");
            Assert.Greater(times[(WeaponId.Machete, 0f)], times[(WeaponId.Smg, 0f)], "the blade is never the fastest");
        }

        // Bots ---------------------------------------------------------------------------------------------------------

        [Test]
        public void ABotKnowsABetterGun()
        {
            var config = new MatchConfig();
            WeaponState Gun(WeaponId id, int magazine, int reserve) => new WeaponState { Id = id, Magazine = magazine, Reserve = reserve };
            WeaponState blade = Gun(WeaponId.Machete, 1, -1), smg = Gun(WeaponId.Smg, 40, 100);
            Assert.IsFalse(BotCardUse.IsBetterGun(config, Gun(WeaponId.Rifle, 30, 180), smg));
            Assert.IsTrue(BotCardUse.IsBetterGun(config, Gun(WeaponId.Rifle, 10, 20), smg));
            Assert.IsFalse(BotCardUse.IsBetterGun(config, smg, Gun(WeaponId.Rifle, 10, 20)), "and does not go back");
            Assert.IsFalse(BotCardUse.IsBetterGun(config, Gun(WeaponId.Rifle, 10, 20), blade));
            Assert.IsTrue(BotCardUse.IsBetterGun(config, Gun(WeaponId.Shotgun, 0, 0), blade));
            Assert.IsFalse(BotCardUse.IsBetterGun(config, blade, Gun(WeaponId.Shotgun, 0, 0)));
            Assert.IsTrue(BotCardUse.IsBetterGun(config, blade, smg));
            Assert.IsFalse(BotCardUse.IsBetterGun(config, blade, blade));
        }

        private static MatchFixture WithBot(Action<MatchFixture> change)
        {
            MatchFixture m = SpecialKit.Match(change, 1, 0);
            m.Sim.SetBrain(1, null);
            return m;
        }

        [Test]
        public void ABotShortOfRoundsGoesForTheSmg()
        {
            MatchFixture m = WithBot(x =>
            {
                WithGuns(x);
                x.Config.Roguelite.enabled = true;
            });
            m.Kill(0);
            int smg = Find(m, WeaponId.Smg);
            m.Place(1, m.Sim.Pickup(smg).Position + Vector3.right * 5f);
            m.Sim.Context.Survivors[1].Primary.Magazine = 5;
            m.Sim.Context.Survivors[1].Primary.Reserve = 5;
            foreach (int id in Enumerable.Range(0, 4)) if (m.Sim.Pickup(id).Kind != PickupKind.Gun) m.Sim.Context.Pickups[id].Available = false;
            m.Seconds(6f);
            Assert.AreEqual(WeaponId.Smg, m.S(1).Primary.Id);
            Assert.AreEqual(1, m.Count(GameplayEventType.PickupTaken));
        }

        [Test]
        public void ABotDrawsTheBladeWhenTheyAreClose()
        {
            MatchFixture m = WithBot(null);
            m.Kill(0);
            m.Place(1, Vector3.zero);
            m.Sim.Context.Survivors[1].Primary = new WeaponState { Id = WeaponId.Machete, Magazine = 1, Reserve = -1 };
            m.Sim.Context.Survivors[1].Pistol.Reserve = 0;
            m.Seconds(3f);
            Assert.AreEqual(WeaponSlot.Pistol, m.S(1).Active, "Nobody is near.");
            m.Sim.Context.Survivors[1].Pistol.Magazine = 0;
            for (int i = 0; i < 3; i++) m.Spawn(new Vector3(i - 1f, 0f, 14f), 4.4f, 180f, SpawnKind.Group, Vector3.zero);
            m.Seconds(9f);
            Assert.IsTrue(m.Log.Any(e => e.Type == GameplayEventType.ZombieKilled && e.ActorId == 1 && e.Param2 == (byte)WeaponId.Machete));
            Assert.AreEqual(3, m.S(1).Stats.Kills);
        }
    }
}
