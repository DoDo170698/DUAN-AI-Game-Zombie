using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What each bot does about a special zombie. Survivor 0 is a player who stands still and looks along z.</summary>
    public class BotRoleTests
    {
        private static MatchFixture Match(System.Action<MatchFixture> change, params int[] bots)
        {
            MatchFixture match = SpecialKit.Match(change, bots.Append(0).ToArray());
            foreach (int id in bots) match.Sim.SetBrain(id, null);
            return match;
        }

        private static BotSquadBoard Board(MatchFixture match) => match.Sim.Bots.Board;
        private static GameplayEvent[] Shots(MatchFixture match) => match.Log.Where(e => e.Type == GameplayEventType.ShotFired).ToArray();

        [Test]
        public void TheNearestBotPushesTheHelmetOffAndTheOthersWaitForTheHead()
        {
            MatchFixture match = Match(m => m.Config.Bot.botHelmetWaitSeconds = 1f, 1, 2, 3);
            match.Place(0, new Vector3(0f, 0f, -4f));
            match.Place(1, new Vector3(0f, 0f, 0f));
            match.Place(2, new Vector3(5f, 0f, -2f));
            match.Place(3, new Vector3(-5f, 0f, -2f));
            int slot = match.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 14f), 180f, Vector3.zero);
            for (int i = 0; i < 60 * 15 && match.Count(GameplayEventType.SpecialPartBroken) == 0; i++) match.Ticks(1);
            GameplayEvent fell = match.Last(GameplayEventType.SpecialPartBroken);
            Assert.AreEqual(1, fell.ActorId);
            Assert.IsEmpty(Shots(match), "Nobody wastes a bullet on the helmet.");
            Assert.AreEqual(200, match.Z(slot).Health);

            match.Seconds(0.9f);
            Assert.IsEmpty(Shots(match), "The others leave the first moment to the player.");
            for (int i = 0; i < 60 * 10 && match.Count(GameplayEventType.SpecialKilled) == 0; i++) match.Ticks(1);
            Assert.AreEqual(1, match.Last(GameplayEventType.SpecialKilled).Param2);
            Assert.AreEqual((byte)HitZone.Head, match.Last(GameplayEventType.ZombieKilled).Param2);
        }

        [Test]
        public void WhenThePushDoesNotComeTheyShootTheBody()
        {
            MatchFixture match = Match(m => m.Config.Bot.botSpecialPatience = 2f, 1, 2);
            match.Place(0, new Vector3(-6f, 0f, 0f));
            match.Place(1, Vector3.zero);
            match.Place(2, new Vector3(3f, 0f, 0f));
            int slot = match.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 8f));
            for (int i = 0; i < 60 * 10 && match.Count(GameplayEventType.SpecialKilled) == 0; i++)
            {
                match.Sim.Context.Survivors[1].ShoveCooldown = match.Sim.Context.Survivors[2].ShoveCooldown = 5f;
                match.Ticks(1);
            }
            Assert.AreEqual(slot, match.Last(GameplayEventType.SpecialKilled).TargetId);
            Assert.AreEqual(0, match.Last(GameplayEventType.SpecialKilled).Param2);
            Assert.LessOrEqual(match.Count(GameplayEventType.SpecialPartHit), 2, "Nobody aims at the helmet.");
        }

        [Test]
        public void ARifleBotAimsForTheBoxAndNobodyShootsTheBody()
        {
            // 1 to 3 carry rifles, 4 and 5 shotguns.
            MatchFixture match = Match(null, 1, 2, 3, 4, 5);
            for (int id = 1; id < 6; id++) match.Place(id, new Vector3(id * 3f - 9f, 0f, 2f));
            int slot = match.Special(SpecialKind.Speaker, new Vector3(0f, 0f, 22f));
            for (int i = 0; i < 60 * 40 && match.Count(GameplayEventType.SpecialPartBroken) == 0; i++) match.Ticks(1);
            GameplayEvent burst = match.Last(GameplayEventType.SpecialPartBroken);
            Assert.That(burst.ActorId, Is.InRange(1, 3));
            Assert.That(Shots(match).Select(e => e.ActorId).Distinct().Count(), Is.LessThanOrEqualTo(2), "One bot has this job; it may only have changed hands.");
            Assert.Greater(match.Z(slot).Health, 200, "They did not simply shoot it.");
        }

        /// <summary>The player looks at it all the time. Without one it takes a bot to do that.</summary>
        [Test]
        public void OneBotPushesTheMannequinWhileThePlayerOrAnotherBotKeepsAnEyeOnIt([Values(true, false)] bool player)
        {
            MatchFixture match = Match(null, 1, 2, 3);
            if (!player) match.Kill(0);
            match.Place(1, new Vector3(-1f, 0f, 1f));
            match.Place(2, new Vector3(3f, 0f, 1f));
            match.Place(3, new Vector3(-3f, 0f, -3f));
            match.Ticks(20);
            int slot = match.Special(SpecialKind.Mannequin, new Vector3(0f, 0f, 11f));
            // Somebody bumps into it with a bullet, so it is awake.
            match.Shoot(1, slot, HitZone.Body, 1);
            int watcher = -1;
            float moved = 0f;
            for (int i = 0; i < 60 * 15 && match.Count(GameplayEventType.SpecialPartBroken) == 0; i++)
            {
                Vector3 before = match.Z(slot).Position;
                match.Ticks(1);
                // The job may change hands.
                int now = System.Array.IndexOf(Board(match).Role, BotRole.Watcher);
                if (now >= 0) watcher = now;
                moved += Vector3.Distance(before, match.Z(slot).Position);
            }
            GameplayEvent cracked = match.Last(GameplayEventType.SpecialPartBroken);
            Assert.AreEqual(!player, watcher >= 1);
            Assert.That(cracked.ActorId, Is.GreaterThanOrEqualTo(1).And.Not.EqualTo(watcher));
            Assert.Less(moved, 0.5f, "It could hardly move.");
            for (int i = 0; i < 60 * 10 && match.Count(GameplayEventType.SpecialKilled) == 0; i++) match.Ticks(1);
            Assert.AreEqual(1, match.Last(GameplayEventType.SpecialKilled).Param2);
            Assert.IsTrue(Board(match).Role.All(r => r == BotRole.None) || match.Sim.Match.Tick % 12 != 1, "Nobody keeps a role for a dead zombie.");
        }

        [Test]
        public void AWatcherTurnsToNothingThatWouldLetTheMannequinGo()
        {
            MatchFixture match = Match(m => m.Config.Bot.botSpecialReaction = 100f, 1);
            match.Kill(0);
            match.Sim.Context.Debug.Invulnerable = true;
            match.Ticks(20);
            int slot = match.Special(SpecialKind.Mannequin, match.S(1).Position + new Vector3(0f, 0f, 8f));
            match.Shoot(1, slot, HitZone.Body, 1);
            match.Seconds(1f);
            Assert.AreEqual(BotRole.Watcher, Board(match).Role[1]);
            Vector3 stands = match.Z(slot).Position;
            // Ordinary zombies come from behind and from the side.
            for (int i = 0; i < 6; i++) match.Spawn(match.S(1).Position + new Vector3(i * 2f - 5f, 0f, -12f), 4.4f, 0f, SpawnKind.Group, match.S(1).Position);
            match.Seconds(8f);
            Assert.AreEqual(stands, match.Z(slot).Position);
            Assert.AreEqual(BotRole.Watcher, Board(match).Role[1]);
        }

        [Test]
        public void ARoleGoesToSomebodyElseWhenItsHolderGoesDown()
        {
            MatchFixture match = Match(null, 1, 2, 3);
            match.Kill(0);
            match.Place(1, new Vector3(0f, 0f, 2f));
            match.Place(2, new Vector3(3f, 0f, 1f));
            match.Place(3, new Vector3(-3f, 0f, 1f));
            match.Ticks(20);
            int slot = match.Special(SpecialKind.Mannequin, new Vector3(0f, 0f, 9f));
            match.Shoot(1, slot, HitZone.Body, 1);
            match.Seconds(0.5f);
            int holder = System.Array.IndexOf(Board(match).Role, BotRole.Watcher);
            Assert.GreaterOrEqual(holder, 1);
            match.Down(holder);
            match.Seconds(0.5f);
            int next = System.Array.IndexOf(Board(match).Role, BotRole.Watcher);
            Assert.GreaterOrEqual(next, 1);
            Assert.AreNotEqual(holder, next);
        }

        [Test]
        public void WhoeverHasBegunFinishesItBeyondTheUsualLeash()
        {
            MatchFixture match = Match(m => m.Config.Bot.botSpecialReaction = 0f, 1);
            match.Place(1, new Vector3(0f, 0f, 20f));
            match.Ticks(20);
            int slot = match.Special(SpecialKind.Mannequin, new Vector3(0f, 0f, 31f));
            match.Shoot(0, slot, HitZone.Body, 1);
            float leash = match.Config.Bot.botLeashDistance;
            int turns = 0;
            bool beyond = false;
            for (int i = 0; i < 60 * 15 && match.Count(GameplayEventType.SpecialPartBroken) == 0; i++)
            {
                BotRole before = Board(match).Role[1];
                match.Ticks(1);
                if (before == BotRole.Shover && Board(match).Role[1] != BotRole.Shover) turns++;
                beyond |= match.S(1).Position.z > leash;
            }
            Assert.AreEqual(1, match.Last(GameplayEventType.SpecialPartBroken).ActorId);
            Assert.IsTrue(beyond, "The mannequin stands farther away than a bot goes without a reason.");
            Assert.AreEqual(0, turns, "It does not turn back half-way.");
        }

        [Test]
        public void NobodyMindsAMannequinThatNobodyKnowsAbout()
        {
            MatchFixture match = Match(null, 1);
            match.Place(1, new Vector3(4f, 0f, 0f));
            int slot = match.Special(SpecialKind.Mannequin, new Vector3(4f, 0f, 3f));
            match.Hit(1, 65);
            match.Seconds(5f);
            Assert.AreEqual(95, match.S(1).Health, "It heals next to it.");
            Assert.IsEmpty(Shots(match));
            Assert.AreEqual(BotStance.Overlook, Board(match).Stances[slot]);
            Assert.AreEqual(SpecialPhase.Dormant, match.Sp(slot).Phase);
        }
    }
}
