using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Bots near Ông Gác on his round, and what becomes of his whistle (GT-01).</summary>
    public class BotGuardTests
    {
        private const int Everybody = 6;

        /// <summary>Survivor 0 and some bots, on a floor without anything else.</summary>
        private static MatchFixture Match(System.Action<MatchFixture> change, ulong seed, params int[] bots)
        {
            MatchFixture match = SpecialKit.Match(m =>
            {
                m.Level.GuardPaths = new[] { new GuardPath() };
                m.Config.Specials.Guard.maxAlive = 1;
                // Here it is about what he sees. Shots would call him and the other zombies away.
                m.Config.Zombie.hearingMultiplier = 0.001f;
                m.Config.Zombie.zombieHealth = 100000;
                change?.Invoke(m);
            }, seed, bots.Append(0).ToArray());
            foreach (int id in bots) match.Sim.SetBrain(id, null);
            return match;
        }

        /// <summary>He stands still and looks along +z, away from the team, unless the test turns him.</summary>
        private static int Standing(MatchFixture match, Vector3 position, float yaw = 0f)
        {
            match.Config.Specials.guardStopSeconds = 100000f;
            match.Level.GuardPaths = new[] { new GuardPath { A = position, B = position, C = position } };
            return match.Special(SpecialKind.Guard, position, yaw);
        }

        private static bool WasShot(MatchFixture match, int slot) => match.Log.Any(e => e.Type == GameplayEventType.ZombieHit && e.TargetId == slot);
        private static float Farthest(MatchFixture match) => Enumerable.Range(0, Everybody).Max(id => match.S(id).Position.z);
        private static int FinishedWhistles(MatchFixture match) => match.Log.Count(e => e.Type == GameplayEventType.GuardWhistleEnded && e.Param == 0);

        [Test]
        public void NearHimTheyLeaveAloneWhatHasNotNoticedThemUntilThePlayerShoots()
        {
            MatchFixture match = Match(null, 1, 1, 2, 3);
            Standing(match, new Vector3(20f, 0f, 45f));
            int nearHim = match.Spawn(new Vector3(6f, 0f, 24f)), farFromHim = match.Spawn(new Vector3(-20f, 0f, 14f));
            match.Seconds(4f);
            Assert.IsTrue(WasShot(match, farFromHim));
            Assert.IsFalse(WasShot(match, nearHim));
            match.LookAt(0, new Vector3(0f, 0f, -10f));
            match.Hold(0, CommandButtons.Fire);
            match.Ticks(1);
            match.Release(0);
            match.RealHorde.Despawn(match.Handle(farFromHim));
            match.Seconds(3f);
            Assert.IsTrue(WasShot(match, nearHim), "The player has broken the silence.");
        }

        [Test]
        public void WhatChasesThemIsShotNextToHimToo()
        {
            MatchFixture match = Match(null, 1, 1, 2, 3);
            Standing(match, new Vector3(20f, 0f, 45f));
            int slot = match.Spawn(new Vector3(6f, 0f, 24f), 4.4f, 180f, SpawnKind.Horde, Vector3.zero);
            match.Seconds(3f);
            Assert.IsTrue(WasShot(match, slot));
        }

        [TestCase(20f, true)]
        [TestCase(32f, false)]
        public void WhereHisLightReachesTheyDuck(float distance, bool duck)
        {
            MatchFixture match = Match(m => m.Config.Bot.botGuardShotRange = 1f, 1, 1, 2);
            Standing(match, new Vector3(0f, 0f, distance));
            match.Seconds(2f);
            Assert.AreEqual((duck, duck), (match.S(1).Crouching, match.S(2).Crouching));
        }

        [Test]
        public void WithAPlayerTheyKeepTheirGunsOnHimAndWait()
        {
            MatchFixture match = Match(null, 1, 1, 2, 3);
            int slot = Standing(match, new Vector3(0f, 0f, 28f));
            match.Seconds(20f);
            Assert.AreEqual(0, match.Count(GameplayEventType.ShotFired));
            Assert.AreEqual(0, match.Count(GameplayEventType.GuardAlerted));
            CollectionAssert.AreEqual(new[] { slot, slot, slot }, new[] { 1, 2, 3 }.Select(id => match.Sim.Bots.Board.AimedAt[id]));
        }

        [Test]
        public void WhenHeSeesThePlayerHisWhistleIsShort()
        {
            int whistles = 0, finished = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MatchFixture match = Match(m => m.Config.Specials.guardNearRange = 1f, seed, 1, 2, 3);
                Standing(match, new Vector3(0f, 0f, 27f), 180f);
                match.Seconds(3f);
                Assert.AreEqual(0, match.Count(GameplayEventType.GuardAlerted));
                match.Place(0, new Vector3(-1f, 0f, 9f));
                match.Seconds(4f);
                whistles += match.Count(GameplayEventType.GuardWhistleStarted);
                finished += FinishedWhistles(match);
            }
            Assert.AreEqual(20, whistles);
            Assert.LessOrEqual(finished, 6);
        }

        [Test]
        public void NobodyGivesTheBeatWhereHeWouldHearIt([Values(false, true)] bool guard)
        {
            MatchFixture match = Match(m => m.Config.Survivor.maxHealth = 100000, 1, 1);
            match.Give(1, CardId.C02);
            match.Place(0, new Vector3(0f, 0f, -5f));
            match.Place(1, Vector3.zero);
            for (int id = 0; id < 2; id++) match.Sim.Context.Survivors[id].Health = 100000;
            if (guard) Standing(match, new Vector3(0f, 0f, -45f), 180f);
            for (int i = 0; i < 6; i++) match.Spawn(new Vector3(i * 1.5f - 4f, 0f, 6f), 4.4f, 180f, SpawnKind.Horde, Vector3.zero);
            match.Seconds(3f);
            Assert.AreEqual(guard ? 0 : 1, match.Count(GameplayEventType.WhistleBlown));
        }

        /// <summary>GT-01: six bots on a road that leads through his round. Without walls he sees as far as his light reaches.</summary>
        [Test]
        public void WithoutAPlayerTheyGetPastHimBeforeHisWhistleIsOver()
        {
            int good = 0;
            for (ulong seed = 1; seed <= 50; seed++)
            {
                MatchFixture match = Match(m =>
                {
                    m.Level.Route = new[] { new RouteNode { Position = new Vector3(0f, 0f, 30f) }, new RouteNode { Position = new Vector3(0f, 0f, 90f) } };
                    m.Level.GuardPaths = new[] { new GuardPath { A = new Vector3(-9f, 0f, 55f), B = new Vector3(6f, 0f, 55f), C = new Vector3(6f, 0f, 68f) } };
                }, seed, Enumerable.Range(1, Everybody - 1).ToArray());
                match.Sim.SetBrain(0, null);
                match.Special(SpecialKind.Guard, match.Level.GuardPaths[0].A, 90f);
                float lastStart = -100f;
                for (int second = 0; second < 90 && Farthest(match) < 85f; second++)
                {
                    int before = match.Count(GameplayEventType.GuardWhistleStarted);
                    match.Seconds(1f);
                    if (match.Count(GameplayEventType.GuardWhistleStarted) == before) continue;
                    Assert.Greater(second - lastStart, 23f, "He does not call again within 25 seconds.");
                    lastStart = second;
                }
                Assert.Greater(Farthest(match), 84f, "They do not wait for ever. Seed " + seed);
                if (FinishedWhistles(match) == 0) good++;
            }
            Assert.GreaterOrEqual(good, 35);
        }
    }
}
