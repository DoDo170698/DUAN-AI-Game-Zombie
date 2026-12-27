using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RT-10. Items, obstacles and living mannequins follow from the seed.</summary>
    public class MatchLayoutTests
    {
        private const int Seeds = 200;
        private MatchConfig _config;
        private LevelData _level;

        /// <summary>Half as many places again as a match uses, the ones of the old map first.</summary>
        [SetUp]
        public void SetUp()
        {
            _config = new MatchConfig();
            _level = MatchFixture.CreateLevel();
            var pickups = new List<PickupState>();
            void Place(PickupKind kind, int count)
            {
                for (int i = 0; i < count; i++)
                    pickups.Add(new PickupState { Id = pickups.Count, Kind = kind, Available = true, Position = new Vector3(i, 0f, 20f * (i % 3) + 5f) });
            }
            Place(PickupKind.Medkit, _config.Rescue.mapMedkits);
            Place(PickupKind.AmmoBox, _config.Rescue.mapAmmoBoxes);
            Place(PickupKind.Medkit, _config.Rescue.mapMedkits / 2);
            Place(PickupKind.AmmoBox, _config.Rescue.mapAmmoBoxes / 2);
            for (int i = 0; i < LevelData.DropSlots; i++) pickups.Add(new PickupState { Id = pickups.Count, Kind = PickupKind.AmmoHalf });
            _level.Pickups = pickups;
            _level.ObstacleGroups = 3;
            _level.MannequinSpots = Enumerable.Range(0, 24).Select(i => new MannequinSpot { Position = new Vector3(i, 0f, 30f), Pose = (byte)(i % 4) }).ToArray();
        }

        private MatchLayout Choose(int seed) => MatchLayout.Choose((ulong)seed, _level, _config);
        private PickupState[] Items(MatchLayout layout, PickupKind kind) => _level.Pickups.Where(p => p.Kind == kind && layout.PickupActive[p.Id]).ToArray();

        [Test]
        public void RT10_EveryMatchHasItsItemsAndEveryAreaHasOneOfEach()
        {
            for (int seed = 0; seed < Seeds; seed++)
            {
                MatchLayout layout = Choose(seed);
                foreach ((PickupKind kind, int count) in new[] { (PickupKind.Medkit, _config.Rescue.mapMedkits), (PickupKind.AmmoBox, _config.Rescue.mapAmmoBoxes) })
                {
                    PickupState[] items = Items(layout, kind);
                    Assert.AreEqual(count, items.Length, "Seed " + seed);
                    for (int region = 0; region < 3; region++)
                        Assert.IsTrue(items.Any(p => MatchLayout.RegionOf(_level, p.Position) == region), "Seed " + seed + ": no " + kind + " in area " + region);
                }
                Assert.IsEmpty(Items(layout, PickupKind.AmmoHalf), "Those come from zombies.");
            }
        }

        [Test]
        public void RT10_AnAreaWithASinglePlaceAlwaysUsesIt()
        {
            _level.Pickups = _level.Pickups.Select(p =>
            {
                if (p.Kind == PickupKind.Medkit) p.Position = p.Id == 2 ? new Vector3(0f, 0f, 45f) : new Vector3(0f, 0f, 5f);
                return p;
            }).ToArray();
            for (int seed = 0; seed < Seeds; seed++)
            {
                Assert.IsTrue(Choose(seed).PickupActive[2]);
                Assert.AreEqual(_config.Rescue.mapMedkits, Items(Choose(seed), PickupKind.Medkit).Length, "The area without a place does not cost one.");
            }
        }

        [Test]
        public void RT10_EverythingIsUsedSometimeAndNothingTooOften()
        {
            var groups = new int[3];
            var pickups = new int[_level.Pickups.Count];
            for (int seed = 0; seed < Seeds; seed++)
            {
                MatchLayout layout = Choose(seed);
                groups[layout.ObstacleGroup]++;
                for (int id = 0; id < pickups.Length; id++) if (layout.PickupActive[id]) pickups[id]++;
            }
            Assert.That(groups.Min(), Is.GreaterThan(Seeds / 5));
            for (int id = 0; id < pickups.Length - LevelData.DropSlots; id++) Assert.That(pickups[id], Is.InRange(Seeds / 3, Seeds * 9 / 10), "Pickup " + id);
        }

        [Test]
        public void RT10_LivingMannequinsStandInDifferentPlaces()
        {
            int most = 0;
            var used = new HashSet<byte>();
            for (int seed = 0; seed < Seeds; seed++)
            {
                byte[] alive = Choose(seed).LiveMannequins;
                Assert.AreEqual(SpecialPlan.Choose((ulong)seed, _config).Mannequins, alive.Length);
                Assert.AreEqual(alive.Length, alive.Distinct().Count());
                Assert.IsTrue(alive.All(spot => spot < _level.MannequinSpots.Count));
                used.UnionWith(alive);
                most = Mathf.Max(most, alive.Length);
            }
            if (most > 0) Assert.AreEqual(_level.MannequinSpots.Count, used.Count);
            _level.MannequinSpots = Array.Empty<MannequinSpot>();
            Assert.IsEmpty(Choose(1).LiveMannequins, "A level without mannequins.");
        }

        /// <summary>In a stage that begins with the market two of the places are right outside the safe room.</summary>
        [Test]
        public void NoMannequinIsAliveNearTheStart()
        {
            MannequinSpot[] Spots(params float[] distances) => distances.Select(z => new MannequinSpot { Position = new Vector3(0f, 0f, z) }).ToArray();
            _level.MannequinSpots = Spots(12f, 18.5f, 17.5f, 40f, 30f);
            var used = new HashSet<byte>();
            for (int seed = 0; seed < Seeds; seed++)
            {
                byte[] alive = Choose(seed).LiveMannequins;
                Assert.AreEqual(SpecialPlan.Choose((ulong)seed, _config).Mannequins, alive.Length, "There are enough other places.");
                used.UnionWith(alive);
            }
            CollectionAssert.AreEquivalent(new byte[] { 1, 3, 4 }, used);
            _level.MannequinSpots = Spots(12f, 17.5f);
            for (int seed = 0; seed < Seeds; seed++) Assert.IsEmpty(Choose(seed).LiveMannequins, "None rather than one at the door.");
        }

        [Test]
        public void EveryMachineGetsTheSameAndTheMatchUsesIt()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                MatchLayout layout = Choose(seed), again = Choose(seed);
                CollectionAssert.AreEqual(layout.PickupActive, again.PickupActive);
                CollectionAssert.AreEqual(layout.LiveMannequins, again.LiveMannequins);
                Assert.AreEqual(layout.ObstacleGroup, again.ObstacleGroup);

                var match = new MatchFixture(new MatchSetup { Seed = (ulong)seed }, false, f => { f.Level.Pickups = _level.Pickups; f.Level.ObstacleGroups = 3; });
                for (int id = 0; id < _level.Pickups.Count; id++) Assert.AreEqual(layout.PickupActive[id], match.Sim.Pickup(id).Available);
                Assert.AreEqual(layout.ObstacleGroup, match.Sim.Context.Layout.ObstacleGroup);
            }
        }

        [Test]
        public void WithoutTheRogueliteTheOldMapComesBack()
        {
            _config.Roguelite.enabled = false;
            int old = _config.Rescue.mapMedkits + _config.Rescue.mapAmmoBoxes;
            for (int seed = 0; seed < 20; seed++)
            {
                MatchLayout layout = Choose(seed);
                Assert.IsTrue(layout.PickupActive.Take(old).All(on => on) && !layout.PickupActive.Skip(old).Any(on => on));
                Assert.AreEqual((-1, 0), (layout.ObstacleGroup, layout.LiveMannequins.Length));
            }
        }

        [Test]
        public void AreasFollowTheRouteWhicheverWayItRuns()
        {
            Assert.AreEqual(new[] { 0, 1, 2 }, new[] { 19f, 21f, 41f }.Select(z => MatchLayout.RegionOf(_level, new Vector3(50f, 0f, z))).ToArray());
            // The same map walked from east to west.
            _level.Gates = _level.Gates.Select(g => new GateDef { Id = g.Id, Center = new Vector3(-g.Center.z, 2f, 0f), Size = new Vector3(1f, 4f, 9f) }).ToArray();
            _level.RegionAnchors = _level.RegionAnchors.Select(a => new Vector3(-a.z, 0f, a.x)).ToArray();
            Assert.AreEqual(new[] { 0, 1, 2 }, new[] { -19f, -21f, -41f }.Select(x => MatchLayout.RegionOf(_level, new Vector3(x, 0f, 50f))).ToArray());
        }
    }
}
