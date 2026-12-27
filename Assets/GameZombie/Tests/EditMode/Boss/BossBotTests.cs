using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Six bots against Bầu Sô, and what they leave to a player (BT-02, BT-04, BT-06). On an endless floor.</summary>
    public class BossBotTests
    {
        private static readonly Vector3 Entrance = new Vector3(0f, 0f, 105f);

        /// <summary>With a horde for the chorus.</summary>
        private static void Horde(MatchFixture m) => m.Level.ZombieSpawns = Enumerable.Range(0, 24).Select(i => new ZombieSpawnPoint
        {
            Position = new Vector3(48f * Mathf.Cos(i * Mathf.PI / 12f), 0f, 65f + 48f * Mathf.Sin(i * Mathf.PI / 12f)), Group = (byte)(i / 4)
        }).ToArray();

        private static BossStage Bots(ulong seed = 1, System.Action<MatchFixture> change = null, params int[] players)
        {
            var stage = BossStage.WithHim(Entrance, seed, false, change);
            stage.LetThemPlay(players);
            return stage;
        }

        [Test]
        public void SixBotsBeatHimAndLeave()
        {
            var stage = Bots();
            stage.M.Seconds(2f);
            Assert.GreaterOrEqual(stage.Holder(BossDuty.Bait), 0);
            Assert.GreaterOrEqual(stage.Holder(BossDuty.Switch), 0);
            Assert.AreEqual(4, Enumerable.Range(0, 6).Count(id => stage.DutyOf(id) == BossDuty.Gunner));
            float arrived = SimTime.ToSeconds(stage.M.Last(GameplayEventType.BossArrived).Tick);
            for (int i = 0; i < 420 && stage.M.Sim.Match.Phase != MatchPhase.Ended; i++) stage.M.Seconds(1f);
            Assert.AreEqual(MatchResult.Won, stage.M.Sim.Match.Result);
            GameplayEvent[] shorts = stage.M.Log.Where(e => e.Type == GameplayEventType.BossShorted).ToArray();
            Assert.LessOrEqual(SimTime.ToSeconds(shorts[0].Tick) - arrived, 45f, "BT-04");
            for (int part = 1; part <= BossConfig.Stages; part++) Assert.That(shorts.Count(e => e.Param == part), Is.InRange(1, 3), "BT-03, part " + part);
            Assert.That(shorts.Select(e => e.ActorId), Is.All.InRange(0, 5));
        }

        /// <summary>BT-02. The way of everybody and every event.</summary>
        [Test]
        public void TheSameSeedGivesTheSameFight()
        {
            (List<GameplayEvent> Log, List<Vector3> Way) Play(ulong seed)
            {
                var stage = Bots(seed, Horde);
                var way = new List<Vector3>();
                for (int i = 0; i < 100; i++)
                {
                    stage.M.Seconds(1f);
                    for (int id = 0; id < 6; id++) way.Add(stage.M.S(id).Position);
                    for (int slot = 0; slot < stage.M.RealHorde.Capacity; slot++) if (stage.M.Z(slot).Mode != ZombieMode.Inactive) way.Add(stage.M.Z(slot).Position);
                }
                return (stage.M.Log, way);
            }
            Vector3[] Calls(List<GameplayEvent> log) => log.Where(e => e.Type == GameplayEventType.ZombieSpawned).Select(e => e.Position).ToArray();

            var first = Play(5);
            var again = Play(5);
            var other = Play(6);
            Assert.AreEqual(first.Log.Count, again.Log.Count);
            for (int i = 0; i < first.Log.Count; i++)
                Assert.AreEqual((first.Log[i].Type, first.Log[i].Tick, first.Log[i].ActorId, first.Log[i].TargetId, first.Log[i].Position), (again.Log[i].Type, again.Log[i].Tick, again.Log[i].ActorId, again.Log[i].TargetId, again.Log[i].Position));
            Assert.AreEqual(first.Way, again.Way);
            Assert.Greater(Calls(first.Log).Length, 40);
            Assert.AreNotEqual(Calls(first.Log), Calls(other.Log), "Another seed calls the horde from somewhere else.");
        }

        // BT-04: a part that is free is taken ------------------------------------------------------------------------------

        [Test]
        public void WhenTheCallerGoesDownAnotherOneCallsWithinFiveSeconds()
        {
            var stage = Bots();
            stage.M.Seconds(3f);
            for (int round = 0; round < 3; round++)
            {
                int caller = stage.Holder(BossDuty.Bait);
                Assert.GreaterOrEqual(caller, 0);
                stage.M.Down(caller);
                stage.M.Log.Clear();
                stage.M.Seconds(5f);
                int next = stage.Holder(BossDuty.Bait);
                Assert.AreNotEqual(caller, next);
                Assert.GreaterOrEqual(next, 0);
                Assert.IsTrue(stage.M.Log.Any(e => e.Type == GameplayEventType.WhistleBlown && e.ActorId == next) || stage.State.Act == BossAct.Shorted, "round " + round);
            }
        }

        [Test]
        public void ThePlaceAtTheSwitchIsTakenToo()
        {
            var stage = Bots();
            stage.M.Seconds(3f);
            int first = stage.Holder(BossDuty.Switch);
            Assert.GreaterOrEqual(first, 0);
            stage.M.Down(first);
            stage.M.Seconds(1f);
            Assert.AreNotEqual(first, stage.Holder(BossDuty.Switch));
            Assert.GreaterOrEqual(stage.Holder(BossDuty.Switch), 0);
        }

        // BT-04: what a player does, no bot does ---------------------------------------------------------------------------

        [Test]
        public void APlayerWhoCallsHimHasThatPart()
        {
            var stage = Bots(1, null, 0);
            stage.M.Seconds(2f);
            Assert.GreaterOrEqual(stage.Holder(BossDuty.Bait), 0, "The player does nothing.");
            stage.M.Hold(0, CommandButtons.Whistle);
            stage.M.Seconds(0.3f);
            Assert.AreEqual(1, stage.M.Log.Count(e => e.Type == GameplayEventType.WhistleBlown && e.ActorId == 0));
            Assert.AreEqual(-1, stage.Holder(BossDuty.Bait));
            stage.M.Release(0);
            stage.M.Seconds(stage.M.Config.Bot.botPlayerCallsSeconds - 0.7f);
            Assert.AreEqual(-1, stage.Holder(BossDuty.Bait), "The pause between two whistles.");
            stage.M.Seconds(1f);
            Assert.GreaterOrEqual(stage.Holder(BossDuty.Bait), 0, "He has stopped.");
        }

        [Test]
        public void APlayerAtASwitchHasThatPart()
        {
            var stage = Bots(1, null, 0);
            stage.M.Seconds(1f);
            stage.M.Place(0, stage.M.Level.Circles[1].SwitchPosition + new Vector3(0.6f, -1f, 0f));
            stage.M.Seconds(stage.M.Config.Bot.botPlayerSwitchSeconds + 0.2f);
            Assert.AreEqual((-1, 1), (stage.Holder(BossDuty.Switch), stage.M.Sim.Bots.Boss.Circle), "He is led to the circle of the player.");
            stage.M.Place(0, BossStage.Radio);
            stage.M.Seconds(0.2f);
            Assert.GreaterOrEqual(stage.Holder(BossDuty.Switch), 0);
        }

        /// <summary>A player who is short of ammunition has the first claim on a box, but he cannot keep all of them from the others by standing there.</summary>
        [Test]
        public void ABoxThatThePlayerLeavesIsTakenAfterSomeSeconds()
        {
            var stage = Bots(1, m => m.Level.Pickups = Enumerable.Range(0, LevelData.DropSlots).Select(id => new PickupState { Id = id, Kind = PickupKind.AmmoHalf }).ToArray(), 0);
            stage.M.Seconds(8f);
            for (int id = 0; id < 6; id++) stage.M.Sim.Context.Survivors[id].Primary.Reserve = 5;
            int gunner = Enumerable.Range(1, 5).First(id => stage.DutyOf(id) == BossDuty.Gunner);
            Vector3 outward = (stage.M.S(gunner).Position - stage.M.Level.Circles[stage.M.Sim.Bots.Boss.Circle].Center).normalized, player = stage.M.S(gunner).Position + outward * 6f;
            stage.M.Place(0, player);
            stage.M.Seconds(0.2f);
            stage.M.Log.Clear();
            stage.M.Sim.Context.Cards.DropAmmo(player - SurvivorGeometry.Forward(stage.M.S(0).Yaw, 0f) * 2f);
            stage.M.Seconds(stage.M.Config.Bot.botBossPickupDelay - 0.5f);
            Assert.AreEqual(0, stage.M.Log.Count(e => e.Type == GameplayEventType.PickupTaken));
            // Whoever calls him or stands at the switch stays there; one of the others gets it.
            for (int i = 0; i < 20 && !stage.M.Log.Any(e => e.Type == GameplayEventType.PickupTaken); i++) stage.M.Seconds(1f);
            Assert.AreNotEqual(0, stage.M.Log.Single(e => e.Type == GameplayEventType.PickupTaken).ActorId);
        }

        /// <summary>What keeps him alive stays his, in this fight too.</summary>
        [Test]
        public void TheMedkitNextToAHurtPlayerStaysThere()
        {
            var stage = Bots(1, m => m.Level.Pickups = new[] { new PickupState { Id = 0, Kind = PickupKind.Medkit, Position = new Vector3(4f, 0f, 60f), Available = true } }, 0);
            for (int id = 0; id < 6; id++) stage.M.Sim.Context.Survivors[id].Medkits = 0;
            stage.M.Place(0, new Vector3(4f, 0f, 64f));
            stage.M.Sim.Context.Survivors[0].Health = 40;
            stage.M.Seconds(15f);
            Assert.AreEqual((LifeState.Healthy, true), (stage.M.S(0).Life, stage.M.Sim.Pickup(0).Available));
            stage.M.Place(0, BossStage.Radio);
            for (int i = 0; i < 20 && stage.M.Sim.Pickup(0).Available; i++) stage.M.Seconds(1f);
            Assert.IsFalse(stage.M.Sim.Pickup(0).Available, "He has gone away.");
        }

        /// <summary>Ammunition that is left over after the last fight is worth nothing.</summary>
        [Test]
        public void ABotLoadsItsRifleInsteadOfFightingOnWithThePistol()
        {
            var stage = Bots();
            for (int id = 0; id < 6; id++)
            {
                ref SurvivorState s = ref stage.M.Sim.Context.Survivors[id];
                s.Primary.Magazine = 0;
                s.Primary.Reserve = 10;
            }
            stage.M.Seconds(6f);
            int caller = stage.Holder(BossDuty.Bait);
            for (int id = 0; id < 6; id++)
            {
                WeaponState rifle = stage.M.S(id).Primary;
                if (id != caller) Assert.LessOrEqual(rifle.Reserve, Mathf.Max(0, 10 - stage.M.Config.Weapons[(int)rifle.Id].magazineSize), "bot " + id);
            }
        }
    }
}
