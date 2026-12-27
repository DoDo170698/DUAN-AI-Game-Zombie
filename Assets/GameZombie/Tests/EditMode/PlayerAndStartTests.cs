using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    public class PlayerAndStartTests
    {
        private static SurvivorCommand Think(HumanBrain brain, MatchFixture match) =>
            brain.Think(new BrainContext(match.Sim, 0, SimTime.TickSeconds));

        [Test]
        public void TapBetweenTwoStepsIsKeptForExactlyOneStep()
        {
            var match = new MatchFixture();
            var brain = new HumanBrain(0f, 0f);
            brain.Sample(new PlayerInput { Held = CommandButtons.Fire, Pressed = CommandButtons.Fire, SelectWeapon = WeaponSlot.Pistol });
            brain.Sample(new PlayerInput());
            SurvivorCommand first = Think(brain, match), second = Think(brain, match);
            Assert.AreEqual(CommandButtons.Fire, first.Buttons);
            Assert.AreEqual(WeaponSlot.Pistol, first.SelectWeapon);
            Assert.AreEqual(CommandButtons.None, second.Buttons);
            Assert.AreEqual(WeaponSlot.None, second.SelectWeapon);
        }

        [Test]
        public void LookAddsUpAndPitchIsLimited()
        {
            var match = new MatchFixture();
            var brain = new HumanBrain(350f, 0f);
            brain.Sample(new PlayerInput { Look = new Vector2(15f, 0f) });
            brain.Sample(new PlayerInput { Look = new Vector2(5f, 500f) });
            Assert.AreEqual(10f, Think(brain, match).Yaw, 0.001f);
            Assert.AreEqual(-89f, Think(brain, match).Pitch, 0.001f);
        }

        [Test]
        public void BlockedBrainSendsNothing()
        {
            var match = new MatchFixture();
            var brain = new HumanBrain(0f, 0f);
            var input = new PlayerInput { Move = Vector2.up, Held = CommandButtons.Fire, Pressed = CommandButtons.Fire, Look = Vector2.one * 20f };
            brain.Sample(input);
            brain.Blocked = true;
            brain.Sample(input);
            SurvivorCommand command = Think(brain, match);
            Assert.AreEqual(CommandButtons.None, command.Buttons);
            Assert.AreEqual(Vector2.zero, command.Move);
            Assert.AreEqual(20f, command.Yaw, 0.001f);
        }

        private static MatchFixture StartWithSpawns(ulong seed)
        {
            var match = new MatchFixture(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle }, realHorde: true, beforeStart: m =>
            {
                var spawns = new List<ZombieSpawnPoint>();
                for (int group = 0; group < 12; group++)
                for (int i = 0; i < 4; i++)
                    spawns.Add(new ZombieSpawnPoint { Group = (byte)group, Position = new Vector3(-60f + group * 12f, 0f, (group % 2 == 0 ? -8f : -40f) - i) });
                // These are in plain sight.
                for (int i = 0; i < 6; i++) spawns.Add(new ZombieSpawnPoint { Group = 99, Position = new Vector3(i * 5f, 0f, 18f) });
                m.Level.ZombieSpawns = spawns.ToArray();
            });
            match.Ticks(1);
            return match;
        }

        private static List<Vector3> Positions(MatchFixture match) => Enumerable.Range(0, match.RealHorde.Capacity)
            .Where(s => match.Z(s).Mode != ZombieMode.Inactive).Select(s => match.Z(s).Position).ToList();

        [Test]
        public void InitialWanderersAreHiddenFarAwaySpreadAndRepeatable()
        {
            MatchFixture match = StartWithSpawns(5);
            List<Vector3> placed = Positions(match);
            Assert.AreEqual(match.Config.Director.initialWanderers, placed.Count);
            foreach (Vector3 position in placed)
            {
                Assert.Less(position.z, 0f, "Never in view of the team.");
                for (int id = 0; id < 6; id++)
                    Assert.Greater(Vector3.Distance(match.S(id).Position, position), match.Config.Director.spawnMinDistance - 0.5f);
            }
            Assert.GreaterOrEqual(placed.Select(p => Mathf.RoundToInt((p.x + 60f) / 12f)).Distinct().Count(), 6);
            CollectionAssert.AreEqual(placed, Positions(StartWithSpawns(5)));
            CollectionAssert.AreNotEqual(placed, Positions(StartWithSpawns(6)));
        }
    }
}
