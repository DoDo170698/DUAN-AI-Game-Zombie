using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Bots play the cards they have (04-game-design.md of the roguelite run, section 3, last column).</summary>
    public class BotCardUseTests
    {
        private static MatchFixture Match(System.Action<MatchFixture> change, params int[] bots)
        {
            MatchFixture match = SpecialKit.Match(change, bots.Append(0).ToArray());
            foreach (int id in bots) match.Sim.SetBrain(id, null);
            return match;
        }

        [Test]
        public void C01_AHealthyBotWhistlesZombiesOffSomebodyOnTheGround([Values(true, false)] bool healthy)
        {
            MatchFixture match = Match(m => m.Config.Bot.botReviveMaxPath = 5f, 1);
            match.Give(1, CardId.C01);
            match.Place(0, new Vector3(0f, 0f, 14f));
            match.Place(1, Vector3.zero);
            if (!healthy) match.Hit(1, 45);
            match.Down(0);
            int slot = match.Spawn(new Vector3(0f, 0f, 18f), 4.4f, 180f, SpawnKind.Group, new Vector3(0f, 0f, 14f));
            match.Seconds(2.5f);
            Assert.AreEqual(healthy ? 1 : 0, match.Count(GameplayEventType.LureStarted));
            if (healthy) Assert.IsTrue(match.Log.Any(e => e.Type == GameplayEventType.ZombieKilled) || match.Z(slot).TargetSurvivorId == 1);
        }

        [Test]
        public void C01_TheOneWhoGoesToHelpKeepsQuiet()
        {
            MatchFixture match = Match(null, 1);
            match.Give(1, CardId.C01);
            match.Place(0, new Vector3(0f, 0f, 14f));
            match.Place(1, Vector3.zero);
            match.Down(0);
            match.Spawn(new Vector3(0f, 0f, 30f), 4.4f, 180f, SpawnKind.Group, new Vector3(0f, 0f, 14f));
            match.Ticks(30);
            Assert.AreEqual(0, match.Sim.Bots.Board.ReviveTarget[1]);
            match.Seconds(2f);
            Assert.AreEqual(0, match.Count(GameplayEventType.WhistleBlown));
        }

        [Test]
        public void C07_WhileHoldingOutItStandsWithSomebodyBehindIt()
        {
            MatchFixture match = Match(m =>
            {
                m.Level.RescueZoneCenter = Vector3.zero;
                m.Level.RadioPosition = new Vector3(0f, 1f, 3f);
                m.Level.HoldoutPoints = Enumerable.Range(0, 5)
                    .Select(i => new SpawnPose { Position = SurvivorGeometry.Forward(i * 72f, 0f) * 8f }).ToArray();
            }, 1, 2, 3);
            match.Give(2, CardId.C07);
            // The player stands in the middle and has nobody in front of the gun.
            match.Place(0, new Vector3(0f, 0f, 2f));
            match.HoldInteract(0, InteractKind.CallRescue, 0);
            match.Seconds(match.Config.Rescue.radioHoldSeconds + 0.1f);
            match.Release(0);
            match.Brains[0].Command.Yaw = 180f;
            match.Seconds(8f);
            Assert.AreEqual(MatchPhase.Holdout, match.Sim.Match.Phase);
            Assert.GreaterOrEqual(CardRules.BlockerBehind(match.Sim, 2), 0);
            Assert.AreEqual(-1, CardRules.BlockerBehind(match.Sim, 1));
        }

        [Test]
        public void C08_ItReloadsSoonerNextToSomebodyWithRoundsToSpare([Values(180, 40)] int reserveOfTheOther)
        {
            MatchFixture match = Match(null, 1);
            match.Give(1, CardId.C08);
            match.Place(0, new Vector3(2f, 0f, 0f));
            match.Place(1, Vector3.zero);
            match.Sim.Context.Survivors[0].Primary.Reserve = reserveOfTheOther;
            match.Sim.Context.Survivors[1].Primary.Magazine = 18;
            match.Seconds(1f);
            Assert.AreEqual(reserveOfTheOther > 100, match.S(1).Reloading);
        }

        [Test]
        public void C13_TheOneWhoIsQuickWithSwitchesLeadsAndOpensTheGate()
        {
            MatchFixture match = Match(m =>
            {
                m.Level.Gates = MatchFixture.CreateLevel().Gates;
                m.Level.RegionAnchors = MatchFixture.CreateLevel().RegionAnchors;
                m.Level.Route = new[] { new RouteNode { Position = new Vector3(3f, 0f, 17f), Interact = InteractKind.OpenGate, TargetId = 0 } };
                m.Config.Director.openingGraceSeconds = 0.1f;
            }, 1, 2, 3);
            match.Kill(0);
            match.Give(3, CardId.C13);
            // The way, the patience of a leader whose team never stands close enough, and the switch.
            match.Seconds(40f);
            Assert.AreEqual(3, match.Sim.Bots.Board.LeaderId);
            Assert.AreEqual(3, match.Last(GameplayEventType.GateActivated).ActorId);
        }

        [Test]
        public void C14_ItReloadsOnlyAnEmptyMagazineAndNeverAsksForMore()
        {
            MatchFixture match = Match(null, 1);
            match.Give(1, CardId.C14);
            match.Sim.Context.Survivors[1].Primary.Magazine = 4;
            match.Seconds(2f);
            Assert.IsFalse(match.S(1).Reloading);
            Assert.AreEqual(0, match.Rejections(RejectReason.WrongState));
            match.Sim.Context.Survivors[1].Primary.Magazine = 0;
            match.Seconds(1f);
            Assert.IsTrue(match.S(1).Reloading);
        }

        [Test]
        public void C15_ThePushWaitsForThreeZombies([Values(2, 3)] int zombies)
        {
            MatchFixture match = Match(m => m.Config.Zombie.zombieHealth = 100000, 1);
            match.Give(1, CardId.C15);
            match.Place(0, new Vector3(0f, 0f, -30f));
            match.Kill(0);
            match.Place(1, Vector3.zero);
            for (int i = 0; i < zombies; i++) match.Spawn(new Vector3(i * 0.8f - 0.8f, 0f, 1.6f), 4.4f, 180f, SpawnKind.Group, Vector3.zero);
            match.Seconds(1.5f);
            Assert.AreEqual(zombies >= 3, match.Count(GameplayEventType.Shoved) > 0);
        }

        [Test]
        public void D1_AHealthyBotUsesItsMedkitForTheOthersAroundIt([Values(1, 2)] int hurt)
        {
            MatchFixture match = Match(null, 1, 2, 3);
            match.Give(0, CardId.D1);
            for (int id = 1; id < 4; id++) match.Place(id, new Vector3(id * 1.5f, 0f, 0f));
            match.Kill(0);
            // Not hurt enough to be healed by anybody without the card.
            for (int id = 1; id < 4; id++) match.Sim.Context.Survivors[id].Medkits = id == 3 ? 1 : 0;
            for (int id = 1; id <= hurt; id++) match.Hit(id, 30);
            match.Seconds(4f);
            Assert.AreEqual(hurt >= 2 ? 0 : 1, match.S(3).Medkits);
            Assert.AreEqual(hurt >= 2 ? 95 : 70, match.S(1).Health);
        }

        [Test]
        public void D2_ItWaitsForTheOthersBeforeItOpensAnAmmoBox()
        {
            MatchFixture match = Match(m => m.Level.Pickups = new[] { new PickupState { Id = 0, Kind = PickupKind.AmmoBox, Position = new Vector3(0f, 0f, 9f), Available = true } }, 1, 2, 3);
            match.Give(0, CardId.D2);
            match.Kill(0);
            match.Place(1, new Vector3(0f, 0f, 4f));
            match.Sim.Context.Survivors[1].Primary.Reserve = 10;
            foreach (int id in new[] { 2, 3 }) match.Sim.SetBrain(id, new ScriptedBrain());
            match.Place(2, new Vector3(0f, 0f, -14f));
            match.Place(3, new Vector3(3f, 0f, -14f));
            match.Seconds(3f);
            Assert.IsTrue(match.Sim.Pickup(0).Available);
            match.Place(2, new Vector3(0f, 0f, 2f));
            match.Place(3, new Vector3(3f, 0f, 2f));
            match.Seconds(4f);
            Assert.IsFalse(match.Sim.Pickup(0).Available);
        }

        [Test]
        public void D5_OneMoreGoesAlongToHelp([Values(true, false)] bool card)
        {
            MatchFixture match = Match(null, 1, 2, 3, 4, 5);
            if (card) match.Give(0, CardId.D5);
            match.Down(0);
            match.Ticks(20);
            Assert.AreEqual(card ? 3 : 2, match.Sim.Bots.Board.GuardTarget.Count(t => t == 0));
        }

        [Test]
        public void WithoutAPlayerTheLeaderOpensTheCabinet([Values(true, false)] bool player)
        {
            MatchFixture match = Match(m =>
            {
                m.Level.Gates = MatchFixture.CreateLevel().Gates;
                m.Level.RegionAnchors = MatchFixture.CreateLevel().RegionAnchors;
                m.Config.Roguelite.enabled = true;
                m.Level.Cabinets = new[] { new CabinetDef { Id = 0, GateId = 0, Position = new Vector3(8f, 1f, 12f) } };
            }, 1, 2);
            if (!player) match.Kill(0);
            match.Seconds(4f);
            Assert.AreEqual(0, match.Count(GameplayEventType.CabinetOpened), "Its gate is closed.");
            match.OpenGate(0);
            match.Seconds(8f);
            Assert.AreEqual(player ? 0 : 1, match.Count(GameplayEventType.CabinetOpened));
        }
    }
}
