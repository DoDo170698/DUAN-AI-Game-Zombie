using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Which guns and gear a seed lays out, and where. What they are good for is in the other tests of this folder.</summary>
    public class FindLayoutTests
    {
        private const int Seeds = 200, OnMat = 8, InArea = 12;
        /// <summary>One in each of the areas that the two gates separate.</summary>
        private static readonly float[] Areas = { 10f, 30f, 50f };

        private MatchConfig _config;
        private LevelData _level;

        /// <summary>As many places as the levels of the game have at the most.</summary>
        [SetUp]
        public void SetUp()
        {
            _config = new MatchConfig();
            _config.Roguelite.finds = true;
            _level = WithPlaces(MatchFixture.CreateLevel(), OnMat, InArea);
        }

        private static LevelData WithPlaces(LevelData level, int onMat, int inArea)
        {
            level.AddFinds(Enumerable.Range(0, onMat).Select(i => FindKit.Mat(i, -3f))
                .Concat(Areas.SelectMany(z => Enumerable.Range(0, inArea).Select(i => FindKit.Way(i * 3f, z)))).ToArray());
            return level;
        }

        private static StagePlan Stage(int index) => new StagePlan { Index = (byte)index, First = RoutePiece.P01, Second = RoutePiece.P02 };
        private static readonly StagePlan?[] Beginnings = { null, Stage(0) }, Everywhere = { null, Stage(0), Stage(1), Stage(2) };

        private MatchLayout Choose(int seed, StagePlan? stage = null) => MatchLayout.Choose((ulong)seed, _level, _config, stage);

        private byte[] Lying(MatchLayout layout, Func<FindSpot, bool> where) => layout.Finds.Where((what, i) => what != 0 && where(_level.Finds[i])).ToArray();
        private byte[] Mat(MatchLayout layout) => Lying(layout, spot => spot.OnMat);
        private byte[] Area(MatchLayout layout, int area) => Lying(layout, spot => !spot.OnMat && spot.Position.z == Areas[area]);
        private static WeaponId[] Guns(IEnumerable<byte> finds) => finds.Where(f => !FindCode.IsGear(f)).Select(f => FindCode.Gun(f)).ToArray();
        private static GearKind[] Gear(IEnumerable<byte> finds) => finds.Where(f => FindCode.IsGear(f)).Select(f => FindCode.Gear(f)).ToArray();

        // The seed decides ------------------------------------------------------------------------------------------------

        [Test]
        public void EveryMachineLaysOutTheSameAndTheMatchUsesIt()
        {
            for (int seed = 1; seed <= 20; seed++)
            {
                MatchLayout layout = Choose(seed);
                CollectionAssert.AreEqual(layout.Finds, Choose(seed).Finds);
                var match = new MatchFixture(new MatchSetup { Seed = (ulong)seed }, false, m =>
                {
                    m.Config.Roguelite.finds = true;
                    WithPlaces(m.Level, OnMat, InArea);
                });
                for (int i = 0; i < layout.Finds.Length; i++)
                {
                    PickupState pickup = match.Sim.Pickup(match.Level.FirstFind + i);
                    Assert.AreEqual(layout.Finds[i], pickup.Available ? FindCode.Of(pickup) : 0, "Seed " + seed + ", place " + i);
                    Assert.AreEqual(_level.Finds[i].Position, pickup.Position);
                }
            }
        }

        [Test]
        public void NoTwoNightsAreAlike() =>
            Assert.AreEqual(Seeds, Enumerable.Range(0, Seeds).Select(seed => string.Join(" ", Choose(seed).Finds)).Distinct().Count());

        [Test]
        public void WhateverLiesThereExistsAndIsThereToBeTaken()
        {
            foreach (StagePlan? stage in Everywhere)
                for (int seed = 0; seed < Seeds; seed++)
                {
                    MatchLayout layout = Choose(seed, stage);
                    Assert.AreEqual(_level.Finds.Count, layout.Finds.Length);
                    for (int i = 0; i < layout.Finds.Length; i++)
                    {
                        Assert.IsTrue(FindCode.IsValid(layout.Finds[i]), "Seed " + seed + ": " + layout.Finds[i]);
                        Assert.AreEqual(layout.Finds[i] != 0, layout.PickupActive[_level.FirstFind + i], "Seed " + seed + ", place " + i);
                    }
                }
        }

        // The mat ---------------------------------------------------------------------------------------------------------

        [Test]
        public void WhenARunBeginsABigGunForEverybodyLiesOnTheMat()
        {
            foreach (StagePlan? stage in Beginnings)
                for (int seed = 0; seed < Seeds; seed++)
                {
                    WeaponId[] mat = Guns(Mat(Choose(seed, stage)));
                    Assert.AreEqual(OnMat, mat.Length, "No place is empty, and there is no gear among them.");
                    CollectionAssert.IsSubsetOf(_config.Roguelite.matGuns, mat, "These lie there every night.");
                    Assert.GreaterOrEqual(mat.Count(gun => !gun.IsSidearm() && !_config.Weapons[(int)gun].IsMelee), MatchSimulation.TeamSize, "Seed " + seed + ": " + string.Join(", ", mat));
                }
        }

        [Test]
        public void AfterASafeRoomOnlyAFewLieThere()
        {
            for (int index = 1; index < _config.Run.stages.Count; index++)
                for (int seed = 0; seed < Seeds; seed++)
                {
                    WeaponId[] mat = Guns(Mat(Choose(seed, Stage(index))));
                    Assert.AreEqual(_config.Roguelite.matLater, mat.Length, "Stage " + index + ", seed " + seed);
                    CollectionAssert.IsSubsetOf(mat.Distinct(), _config.Roguelite.wayGuns);
                }
        }

        // Along the way ---------------------------------------------------------------------------------------------------

        [Test]
        public void EveryAreaBetweenTheGatesHasGunsAndGear()
        {
            foreach (StagePlan? stage in Everywhere)
                for (int seed = 0; seed < Seeds; seed++)
                {
                    MatchLayout layout = Choose(seed, stage);
                    for (int area = 0; area < Areas.Length; area++)
                    {
                        byte[] here = Area(layout, area);
                        Assert.AreEqual((_config.Roguelite.areaGuns, _config.Roguelite.areaGear), (Guns(here).Length, Gear(here).Length), "Seed " + seed + ", area " + area);
                        CollectionAssert.IsSubsetOf(Guns(here).Distinct(), _config.Roguelite.wayGuns);
                        CollectionAssert.IsSubsetOf(Gear(here).Distinct(), _config.Roguelite.wayGear);
                    }
                }
        }

        [Test]
        public void EveryKindHasItsTurnBeforeAnyComesAgain()
        {
            _config.Roguelite.wayGuns = new[] { WeaponId.Lmg, WeaponId.Sniper, WeaponId.Axe };
            _config.Roguelite.wayGear = new[] { GearKind.Grenade, GearKind.Vest, GearKind.Drink, GearKind.Silencer };
            (_config.Roguelite.areaGuns, _config.Roguelite.areaGear) = (2, 4);
            for (int seed = 0; seed < Seeds; seed++)
            {
                byte[] way = Lying(Choose(seed), spot => !spot.OnMat);
                foreach (WeaponId gun in _config.Roguelite.wayGuns) Assert.AreEqual(2, Guns(way).Count(g => g == gun), "Six guns, three kinds. Seed " + seed);
                foreach (GearKind gear in _config.Roguelite.wayGear) Assert.AreEqual(3, Gear(way).Count(g => g == gear), "Twelve pieces, four kinds. Seed " + seed);
            }
        }

        [Test]
        public void WhereThereIsLittleRoomGunsComeFirst()
        {
            int guns = _config.Roguelite.areaGuns;
            for (int places = 0; places <= guns + 1; places++)
            {
                _level = WithPlaces(MatchFixture.CreateLevel(), 2, places);
                for (int seed = 0; seed < 20; seed++)
                {
                    MatchLayout layout = Choose(seed);
                    Assert.AreEqual(2, Mat(layout).Length);
                    for (int area = 0; area < Areas.Length; area++)
                        Assert.AreEqual((Mathf.Min(places, guns), Mathf.Max(0, places - guns)), (Guns(Area(layout, area)).Length, Gear(Area(layout, area)).Length), places + " places");
                }
            }
        }

        [TestCase(WeaponId.Lmg, 100, 200, 100)]
        [TestCase(WeaponId.Sniper, 5, 35, 18)]
        [TestCase(WeaponId.Launcher, 1, 12, 6)]
        [TestCase(WeaponId.Revolver, 6, -1, -1)]
        [TestCase(WeaponId.Axe, 1, -1, -1)]
        public void AGunOnTheMatComesWithAllItsRoundsAndOneOnTheWayWithHalf(WeaponId gun, int magazine, int onTheMat, int onTheWay)
        {
            _config.Roguelite.matGuns = _config.Roguelite.matExtras = _config.Roguelite.wayGuns = new[] { gun };
            PickupState[] pickups = _level.Pickups.ToArray();
            MatchLayout layout = Choose(3);
            layout.ApplyFinds(pickups, _level, _config);
            for (int i = 0; i < layout.Finds.Length; i++)
            {
                if (layout.Finds[i] == 0 || FindCode.IsGear(layout.Finds[i])) continue;
                WeaponState there = pickups[_level.FirstFind + i].Gun;
                Assert.AreEqual(new WeaponState { Id = gun, Magazine = magazine, Reserve = _level.Finds[i].OnMat ? onTheMat : onTheWay }, there, "Place " + i);
            }
        }

        // Without them ----------------------------------------------------------------------------------------------------

        [Test]
        public void WithTheSwitchOffNothingLiesThere()
        {
            _config.Roguelite.finds = false;
            foreach (StagePlan? stage in Everywhere)
            {
                MatchLayout layout = Choose(7, stage);
                Assert.AreEqual(_level.Finds.Count, layout.Finds.Length);
                CollectionAssert.AreEqual(new byte[_level.Finds.Count], layout.Finds);
                Assert.IsFalse(layout.PickupActive.Skip(_level.FirstFind).Any(there => there));
            }
            var match = new MatchFixture(null, false, m => WithPlaces(m.Level, OnMat, InArea));
            for (int id = match.Level.FirstFind; id < match.Sim.PickupCount; id++) Assert.IsFalse(match.Sim.Pickup(id).Available);
        }

        [Test]
        public void ALevelWithoutPlacesHasNone()
        {
            _level = MatchFixture.CreateLevel();
            Assert.IsEmpty(Choose(7).Finds);
            var match = new MatchFixture(null, false, m => m.Config.Roguelite.finds = true);
            match.Seconds(1f);
            Assert.AreEqual(_level.Pickups.Count, match.Sim.PickupCount);
        }

        /// <summary>A level that gets places for finds keeps its nights: medkits, boxes, obstacles and special zombies stay where a seed put them.</summary>
        [Test]
        public void EverythingElseStaysWhereItWas()
        {
            var pickups = new List<PickupState>();
            void Place(PickupKind kind, int count)
            {
                for (int i = 0; i < count; i++) pickups.Add(new PickupState { Id = pickups.Count, Kind = kind, Available = kind != PickupKind.AmmoHalf, Position = new Vector3(i, 0f, Areas[i % 3]) });
            }
            Place(PickupKind.Medkit, 9);
            Place(PickupKind.AmmoBox, 9);
            // Of a jammed road.
            Place(PickupKind.AmmoBox, 2);
            Place(PickupKind.AmmoHalf, LevelData.DropSlots);
            LevelData Level()
            {
                LevelData level = MatchFixture.CreateLevel();
                (level.Pickups, level.JamBoxes, level.ObstacleGroups) = (pickups.ToArray(), 2, 3);
                level.MannequinSpots = Enumerable.Range(0, 24).Select(i => new MannequinSpot { Position = new Vector3(i, 0f, 30f) }).ToArray();
                level.GuardPaths = Enumerable.Range(0, 4).Select(i => new GuardPath { A = new Vector3(i, 0f, 30f), B = new Vector3(i, 0f, 34f), C = new Vector3(i, 0f, 38f) }).ToArray();
                return level;
            }
            LevelData before = Level();
            _level = WithPlaces(Level(), OnMat, InArea);
            StagePlan jam = Stage(1), quiet = Stage(2);
            (jam.Mark, quiet.Mark) = (RouteMark.Jam, RouteMark.Quiet);
            foreach (StagePlan? stage in Everywhere.Append(jam).Append(quiet))
                for (int seed = 0; seed < Seeds; seed++)
                {
                    MatchLayout was = MatchLayout.Choose((ulong)seed, before, _config, stage), now = Choose(seed, stage);
                    CollectionAssert.AreEqual(was.PickupActive, now.PickupActive.Take(_level.FirstFind), "Seed " + seed);
                    Assert.AreEqual(was.ObstacleGroup, now.ObstacleGroup);
                    CollectionAssert.AreEqual(was.LiveMannequins, now.LiveMannequins);
                    CollectionAssert.AreEqual(was.LiveGuards, now.LiveGuards);
                }
        }

        [Test]
        public void ALevelWhosePlacesDoNotComeLastIsRefused()
        {
            string[] Errors(int id, PickupKind kind)
            {
                PickupState[] pickups = _level.Pickups.ToArray();
                pickups[id].Kind = kind;
                LevelData level = _level.Copy();
                level.Pickups = pickups;
                var errors = new List<string>();
                LevelValidator.Validate(level, errors);
                return errors.ToArray();
            }
            CollectionAssert.IsEmpty(Errors(0, PickupKind.Medkit));
            StringAssert.StartsWith("Pickup 0 ", Errors(0, PickupKind.Gun).Single());
            StringAssert.StartsWith("Pickup " + _level.FirstFind + " ", Errors(_level.FirstFind, PickupKind.AmmoBox).Single());
        }

        // What everybody has at the start ---------------------------------------------------------------------------------

        [Test]
        public void WhereGunsLieAboutEverybodyBeginsWithAPistolAndABlade()
        {
            SurvivorState[] Start(bool finds, WeaponId chosen = default)
            {
                var m = new MatchFixture(new MatchSetup { Seed = 3, HumanPrimary = chosen }, false, f => f.Config.Roguelite.finds = finds);
                return Enumerable.Range(0, MatchSimulation.TeamSize).Select(id => m.S(id)).ToArray();
            }
            foreach (SurvivorState s in Start(true)) Assert.AreEqual((WeaponId.Machete, WeaponId.Pistol, WeaponSlot.Primary, 0, 0), (s.Primary.Id, s.Pistol.Id, s.Active, s.Throwables, s.Armor));
            SurvivorState[] without = Start(false);
            Assert.AreEqual(WeaponId.Rifle, without[0].Primary.Id);
            foreach (SurvivorState s in without) Assert.IsFalse(_config.Weapons[(int)s.Primary.Id].IsMelee, "Nothing to be found, so there is a gun from the start.");
            Assert.AreEqual((WeaponId.Shotgun, WeaponId.Machete), (Start(true, WeaponId.Shotgun)[0].Primary.Id, Start(true, WeaponId.Shotgun)[1].Primary.Id), "A test or a film may choose for the player.");
        }
    }
}
