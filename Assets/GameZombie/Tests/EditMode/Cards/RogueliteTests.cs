using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>RT-01 and RT-02: whole matches of six bots on a street with two gates.</summary>
    public class RogueliteTests
    {
        private const int ThreeMinutes = 180 * SimTime.TicksPerSecond;

        /// <summary>The street, or what the roguelite adds to it: cabinets, more places for items, obstacles and mannequins.</summary>
        /// <param name="carry">Makes a stage of a run of it.</param>
        internal static MatchFixture Street(ulong seed, bool enabled, bool extended, RunCarry carry = null)
        {
            var match = new MatchFixture(new MatchSetup { Seed = seed, Carry = carry }, true, f =>
            {
                f.Config.Roguelite.enabled = enabled;
                f.Config.Rescue.mapMedkits = f.Config.Rescue.mapAmmoBoxes = 1;
                LevelData level = f.Level;
                level.ZombieSpawns = Enumerable.Range(0, 24).Select(i => new ZombieSpawnPoint
                {
                    Position = new Vector3(40f * Mathf.Cos(i * Mathf.PI / 12f), 0f, 40f * Mathf.Sin(i * Mathf.PI / 12f)), Group = (byte)(i / 4)
                }).ToArray();
                level.Route = level.Gates.Select(g => new RouteNode { Position = g.SwitchPosition + Vector3.down * 1.2f, Interact = InteractKind.OpenGate, TargetId = g.Id }).ToArray();
                if (!extended) return;
                level.Cabinets = level.Gates.Select(g => new CabinetDef { Id = g.Id, GateId = g.Id, Position = g.SwitchPosition + Vector3.right * 3f }).ToArray();
                level.Pickups = level.Pickups
                    .Append(new PickupState { Id = 2, Kind = PickupKind.Medkit, Position = new Vector3(-20f, 0f, 30f), Available = true })
                    .Append(new PickupState { Id = 3, Kind = PickupKind.AmmoBox, Position = new Vector3(-20f, 0f, 45f), Available = true })
                    .Concat(Enumerable.Range(4, LevelData.DropSlots).Select(id => new PickupState { Id = id, Kind = PickupKind.AmmoHalf })).ToArray();
                level.ObstacleGroups = 3;
                level.MannequinSpots = Enumerable.Range(0, 6).Select(i => new MannequinSpot { Position = new Vector3(10f + i, 0f, 30f) }).ToArray();
            });
            for (int id = 0; id < MatchSimulation.TeamSize; id++) match.Sim.SetBrain(id, null);
            return match;
        }

        /// <summary>One number for everything the match has shown.</summary>
        internal static ulong Play(MatchFixture match, int ticks)
        {
            ulong hash = 14695981039346656037ul;
            void Add(float value) => hash = (hash ^ (uint)System.BitConverter.ToInt32(System.BitConverter.GetBytes(value), 0)) * 1099511628211ul;
            MatchSimulation sim = match.Sim;
            for (int t = 0; t < ticks; t++)
            {
                match.Ticks(1);
                foreach (GameplayEvent e in sim.Events)
                {
                    Add((int)e.Type);
                    Add(e.ActorId);
                    Add(e.TargetId);
                    Add(e.Amount);
                    Add(e.Param);
                    Add(e.Value);
                    Add(e.Position.x);
                    Add(e.Position.z);
                }
                for (int id = 0; id < sim.SurvivorCount; id++)
                {
                    ref readonly SurvivorState s = ref sim.Survivor(id);
                    Add(s.Position.x);
                    Add(s.Position.z);
                    Add(s.Yaw);
                    Add(s.Health);
                    Add(s.Primary.Magazine + 1000 * s.Primary.Reserve);
                    Add(s.ReloadLeft);
                }
                for (int slot = 0; slot < sim.Zombies.Capacity; slot++)
                {
                    ref readonly ZombieState z = ref sim.Zombies.Get(slot);
                    if (z.Mode == ZombieMode.Inactive) continue;
                    Add(z.Position.x);
                    Add(z.Position.z);
                    Add(z.Health + 1000 * (int)z.Mode);
                }
            }
            return hash;
        }

        [Test]
        public void RT01_SwitchedOffTheMatchIsThePlainOne()
        {
            for (ulong seed = 1; seed <= 5; seed++)
            {
                MatchFixture plain = Street(seed, false, false), extended = Street(seed, false, true);
                Assert.AreEqual(Play(plain, ThreeMinutes), Play(extended, ThreeMinutes), "Seed " + seed);
                Assert.IsFalse(extended.Log.Any(e => e.Type > GameplayEventType.MatchEnded && e.Type != GameplayEventType.WhistleBlown));
                for (int id = 0; id < MatchSimulation.TeamSize; id++)
                    Assert.AreEqual((0u, 0, 0), (extended.Hand(id).Owned, (int)extended.Hand(id).Turns, (int)extended.Hand(id).Offer.Number));
                Assert.AreEqual(0, extended.TeamCards().Turns);
                for (int i = 0; i < extended.Sim.Specials.Capacity; i++) Assert.AreEqual(SpecialKind.None, extended.Sim.Specials.Get(i).Kind);
            }
        }

        [Test]
        public void RT01_SwitchedOffACabinetStaysShut()
        {
            MatchFixture match = Street(1, false, true);
            match.Humans(0);
            match.OpenGate(0);
            match.Place(0, match.Level.Cabinets[0].Position + new Vector3(0f, -1.2f, -1f));
            match.HoldInteract(0, InteractKind.OpenCabinet, 0);
            match.Ticks(5);
            Assert.AreEqual(0, match.Count(GameplayEventType.CabinetOpened));
        }

        [Test]
        public void RT02_TheSameSeedGivesTheSameMatchTwice()
        {
            var hashes = new HashSet<ulong>();
            for (ulong seed = 1; seed <= 3; seed++)
            {
                ulong hash = Play(Street(seed, true, true), ThreeMinutes);
                Assert.AreEqual(hash, Play(Street(seed, true, true), ThreeMinutes));
                hashes.Add(hash);
            }
            Assert.AreEqual(3, hashes.Count);
        }

        [Test]
        public void RT02_ThreeMatchesInARowStartDifferently()
        {
            var config = new MatchConfig();
            uint Cards(ulong seed) => CardOffers.Bits(CardOffers.Personal(seed, 0, 0, 0, 0u, config.Cards));
            string Specials(ulong seed)
            {
                SpecialPlan plan = SpecialPlan.Choose(seed, config);
                return string.Join(" ", plan.Helmets, plan.Speakers, plan.Mannequins, plan.Guards, plan.Cables, plan.Porters);
            }
            for (ulong start = 0; start < 500; start++)
            {
                ulong first = RunVariety.NextSeed(start * 7919, 0, 0, 0, config);
                ulong second = RunVariety.NextSeed(start * 104729, first, 0, 0, config);
                ulong third = RunVariety.NextSeed(start * 1299709, second, first, 0, config);
                var seeds = new[] { first, second, third };
                CollectionAssert.DoesNotContain(seeds, 0ul);
                Assert.AreEqual(3, seeds.Select(Cards).Distinct().Count());
                Assert.AreEqual(3, seeds.Select(Specials).Distinct().Count());
            }
        }

        [Test]
        public void CardsAllocateNothingWhileTheMatchRuns()
        {
            MatchFixture match = Street(5, true, true);
            foreach (CardId card in CardKit.Personal.Concat(CardKit.Team)) for (int id = 0; id < MatchSimulation.TeamSize; id++) match.Give(id, card);
            match.Ticks(60);
            match.OpenCabinet(0);
            match.Ticks(20 * SimTime.TicksPerSecond);
            Assert.That(() => { for (int i = 0; i < 600; i++) match.Sim.Tick(); }, Is.Not.AllocatingGCMemory());
        }
    }
}
