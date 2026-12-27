using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Bots with the loud and the quiet cards, C02 to C06.</summary>
    public class BotNewCardTests
    {
        private static MatchFixture Match(System.Action<MatchFixture> change, params int[] bots)
        {
            MatchFixture match = SpecialKit.Match(m =>
            {
                m.Config.Zombie.zombieHealth = 100000;
                change?.Invoke(m);
            }, bots.Append(0).ToArray());
            foreach (int id in bots) match.Sim.SetBrain(id, null);
            return match;
        }

        /// <summary>Zombies on the way to a place where somebody heard something, in a row across it.</summary>
        private static void Coming(MatchFixture match, int count, float distance, Vector3 clue)
        {
            for (int i = 0; i < count; i++) match.Spawn(new Vector3(i * 1.2f - count * 0.6f, 0f, distance), 1.5f, 180f, SpawnKind.Group, clue);
        }

        [TestCase(6, 6f)]
        [TestCase(5, 6f)]
        [TestCase(6, 20f)]
        public void C02_ItGivesTheBeatWhenAHordeIsUponItAndAMateIsNear(int zombies, float mate)
        {
            MatchFixture match = Match(m => m.Config.Survivor.maxHealth = 100000, 1);
            match.Give(1, CardId.C02);
            match.Place(0, new Vector3(0f, 0f, -mate));
            match.Place(1, Vector3.zero);
            match.Sim.Context.Survivors[0].Health = match.Sim.Context.Survivors[1].Health = 100000;
            for (int i = 0; i < zombies; i++) match.Spawn(new Vector3(i * 1.5f - 4f, 0f, 6f), 4.4f, 180f, SpawnKind.Horde, Vector3.zero);
            match.Seconds(3f);
            Assert.AreEqual(zombies >= 6 && mate < 8f ? 1 : 0, match.Count(GameplayEventType.WhistleBlown));
            if (match.Count(GameplayEventType.WhistleBlown) == 0) return;
            match.Seconds(8f);
            Assert.AreEqual(1, match.Count(GameplayEventType.WhistleBlown), "Not all the time: it is loud.");
            match.Seconds(4f);
            Assert.AreEqual(2, match.Count(GameplayEventType.WhistleBlown));
        }

        [Test]
        public void C03_ItThrowsTheLidAwayFromTheTeamBeforeTheyArrive()
        {
            // Farther than they see, and nobody shoots meanwhile.
            MatchFixture match = Match(m => m.Config.Bot.botFireRangeRifle = 5f, 1, 2);
            match.Give(1, CardId.C03);
            match.Give(2, CardId.C03);
            match.Place(1, new Vector3(2f, 0f, 0f));
            match.Place(2, new Vector3(-2f, 0f, 0f));
            Coming(match, 8, 32f, Vector3.zero);
            match.Seconds(3f);
            Assert.AreEqual(1, match.Count(GameplayEventType.LidThrown), "One is enough.");
            GameplayEvent rang = match.Log.First(e => e.Type == GameplayEventType.LidRang);
            for (int id = 0; id < 3; id++) Assert.Greater(HordeData.FlatDistance(match.S(id).Position, rang.Position), 10f);
            int drawn = Enumerable.Range(0, 8).Count(slot => HordeData.FlatDistance(match.Z(slot).LastKnownPosition, rang.Position) < 3f);
            Assert.GreaterOrEqual(drawn, 6, "They go for the noise.");
            Assert.AreEqual(0, match.Count(GameplayEventType.CommandRejected));
        }

        [TestCase(3, 24f)]
        [TestCase(8, 7f)]
        public void C03_ItKeepsTheLidForWhenItHelps(int zombies, float distance)
        {
            MatchFixture match = Match(null, 1);
            match.Give(1, CardId.C03);
            match.Place(1, new Vector3(2f, 0f, 0f));
            Coming(match, zombies, distance, Vector3.zero);
            match.Seconds(2f);
            Assert.AreEqual(0, match.Count(GameplayEventType.LidThrown));
        }

        [TestCase(true, 30f, false)]
        [TestCase(true, 20f, true)]
        [TestCase(false, 30f, true)]
        public void C05_ItLetsThemComeNearer(bool muffled, float distance, bool shoots)
        {
            MatchFixture match = Match(null, 1);
            if (muffled) match.Give(1, CardId.C05);
            match.Place(0, new Vector3(0f, 0f, -3f));
            match.Place(1, Vector3.zero);
            match.Spawn(new Vector3(0f, 0f, distance), 0.01f, 180f, SpawnKind.Group, new Vector3(0f, 0f, distance));
            match.Seconds(3f);
            Assert.AreEqual(shoots, match.Count(GameplayEventType.ShotFired) > 0);
        }

        [Test]
        public void C06_BadlyHurtItSitsStillUntilTheyForgetIt([Values(20, 80)] int health)
        {
            MatchFixture match = Match(null, 1);
            match.Give(1, CardId.C06);
            match.Place(0, new Vector3(0f, 0f, -8f));
            match.Place(1, Vector3.zero);
            match.Sim.Context.Survivors[1].Health = health;
            int slot = match.Spawn(new Vector3(0f, 0f, 13f), 1.5f, 180f, SpawnKind.Group, Vector3.zero);
            match.Seconds(1f);
            Assert.AreEqual(1, match.Z(slot).TargetSurvivorId);
            Assert.AreEqual(health < 30, match.S(1).Crouching);
            match.Seconds(2f);
            Assert.AreEqual(health < 30, match.Hand(1).Hidden);
            Assert.AreEqual(health >= 30, match.Z(slot).TargetSurvivorId == 1);
            Assert.AreEqual(health < 30, match.Count(GameplayEventType.ShotFired) == 0);
        }

        [Test]
        public void C06_ItNeverWhistlesAndNeverSitsWhileSomebodyLies()
        {
            MatchFixture match = Match(null, 1, 2);
            match.Give(1, CardId.C06, CardId.C01, CardId.C02);
            match.Place(0, new Vector3(0f, 0f, 14f));
            match.Place(1, Vector3.zero);
            match.Place(2, new Vector3(3f, 0f, 0f));
            match.Sim.Context.Survivors[1].Health = 25;
            match.Down(0);
            for (int i = 0; i < 6; i++) match.Spawn(new Vector3(i * 1.5f - 4f, 0f, 20f), 1.5f, 180f, SpawnKind.Group, new Vector3(0f, 0f, 14f));
            match.Seconds(3f);
            Assert.AreEqual(0, match.Count(GameplayEventType.WhistleBlown));
            Assert.AreEqual(0, match.Rejections(RejectReason.HoldsBreath));
            Assert.IsFalse(match.Hand(1).Hidden);
        }
    }
}
