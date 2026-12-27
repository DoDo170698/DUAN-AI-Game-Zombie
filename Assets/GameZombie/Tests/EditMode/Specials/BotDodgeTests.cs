using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>What the bots do about a cable and a porter. Survivor 0 is a player who only does what the test says.</summary>
    public class BotDodgeTests
    {
        private static MatchFixture Match(System.Action<MatchFixture> change, params int[] bots)
        {
            MatchFixture match = SpecialKit.Match(change, bots.Append(0).ToArray());
            foreach (int id in bots) match.Sim.SetBrain(id, null);
            return match;
        }

        /// <summary>So that no bullet ends it before the test does.</summary>
        private static void Tough(MatchFixture m)
        {
            m.Config.Specials.Cable.health = 100000;
            m.Config.Specials.Porter.partHealth = 100000;
        }

        private static float Nearest(MatchFixture match, params int[] ids) =>
            ids.SelectMany(a => ids.Where(b => b > a).Select(b => HordeData.FlatDistance(match.S(a).Position, match.S(b).Position))).Min();

        private static void UntilItCharges(MatchFixture match, int slot)
        {
            for (int i = 0; i < 60 * 8 && match.Sp(slot).Phase != SpecialPhase.Windup; i++) match.Ticks(1);
            Assert.AreEqual(SpecialPhase.Windup, match.Sp(slot).Phase);
        }

        [Test]
        public void TheyLeaveEachOtherWhileItChargesAndComeBackAfterwards([Values(false, true)] bool alley)
        {
            MatchFixture match = Match(m =>
            {
                Tough(m);
                if (!alley) return;
                // Only next to some thing the ground of this world ends at the walls.
                m.World.Props.Add(new Bounds(new Vector3(100f, 0.4f, 0f), Vector3.one));
                m.World.Walls.Add(new Bounds(new Vector3(-3f, 2f, 0f), new Vector3(0.5f, 4f, 80f)));
                m.World.Walls.Add(new Bounds(new Vector3(3f, 2f, 0f), new Vector3(0.5f, 4f, 80f)));
            }, 1, 2, 3);
            match.Place(0, new Vector3(0f, 0f, 4f));
            for (int id = 1; id < 4; id++) match.Place(id, new Vector3(0f, 0f, 4f - id));
            int slot = match.Special(SpecialKind.Cable, new Vector3(0f, 0f, 13f));
            UntilItCharges(match, slot);
            // Shoulder to shoulder, as it happens in front of a door.
            for (int id = 1; id < 4; id++) match.Place(id, new Vector3(id % 2 * 1.2f - 0.6f, 0f, 3.6f - id * 1.2f));
            Assert.Less(Nearest(match, 0, 1, 2, 3), 1.8f);
            match.Seconds(match.Config.Specials.Cable.windupSeconds - 0.05f);
            Assert.AreEqual(SpecialPhase.Windup, match.Sp(slot).Phase);
            // Between two walls five and a half metres apart there is not room for four of them; pushing it is what helps there.
            Assert.Greater(Nearest(match, 0, 1, 2, 3), alley ? 2.8f : match.Config.Specials.shockJumpRange);
            match.Seconds(0.2f);
            if (!alley) Assert.AreEqual(1, match.Count(GameplayEventType.ShockArc));
            match.Seconds(3f);
            Assert.IsTrue(Enumerable.Range(1, 3).All(id => HordeData.FlatDistance(match.S(id).Position, match.S(0).Position) <= match.Config.Bot.botFollowMax));
        }

        [Test]
        public void TheNearestOnePushesAndNobodyElseRunsThere()
        {
            MatchFixture match = Match(Tough, 1, 2, 3);
            match.Place(0, new Vector3(0f, 0f, -9f));
            match.Place(1, new Vector3(0f, 0f, 0f));
            match.Place(2, new Vector3(-5f, 0f, -4f));
            match.Place(3, new Vector3(5f, 0f, -4f));
            int slot = match.Special(SpecialKind.Cable, new Vector3(0f, 0f, 3.4f));
            UntilItCharges(match, slot);
            uint start = match.Sim.Match.Tick;
            for (int i = 0; i < 80 && match.Sp(slot).Phase == SpecialPhase.Windup; i++)
            {
                match.Ticks(1);
                Assert.IsTrue(Enumerable.Range(2, 2).All(id => match.Sim.Bots.Board.Role[id] == BotRole.None));
            }
            Assert.IsTrue(match.Sp(slot).Countered);
            Assert.AreEqual((ZombieMode.Stagger, 1), (match.Z(slot).Mode, match.Last(GameplayEventType.Shoved).ActorId));
            Assert.Greater(match.Sim.Match.Tick - start, SimTime.ToTicks(match.Config.Bot.botDodgeReaction) - 2, "Nobody is that quick.");
            Assert.AreEqual(0, match.Count(GameplayEventType.ShockArc));
        }

        /// <summary>He has the first go. When he sleeps on, somebody does it for him in the last moment.</summary>
        [Test]
        public void APlayerNextToItMayPushItHimself()
        {
            MatchFixture match = Match(Tough, 1);
            match.Place(0, new Vector3(1f, 0f, 0f));
            match.Place(1, new Vector3(-1f, 0f, 0f));
            int slot = match.Special(SpecialKind.Cable, new Vector3(0f, 0f, 1.4f));
            UntilItCharges(match, slot);
            match.Seconds(match.Config.Specials.Cable.windupSeconds - match.Config.Bot.botPlayerPushSeconds - 0.05f);
            Assert.AreEqual((SpecialPhase.Windup, 0), (match.Sp(slot).Phase, match.Count(GameplayEventType.Shoved)));
            match.Seconds(0.4f);
            Assert.IsTrue(match.Sp(slot).Countered);
            Assert.AreEqual(1, match.Last(GameplayEventType.Shoved).ActorId);
        }

        [Test]
        public void TheyDoNotStandNextToOneThatIsDying()
        {
            MatchFixture match = Match(null, 1, 2);
            match.Place(0, new Vector3(0f, 0f, -12f));
            match.Place(1, new Vector3(1.2f, 0f, 0f));
            match.Place(2, new Vector3(-1.5f, 0f, 1.5f));
            match.Ticks(20);
            int slot = match.Special(SpecialKind.Cable, new Vector3(0f, 0f, 1f));
            match.Shoot(0, slot, HitZone.Body, 1000);
            match.Seconds(0.7f);
            Assert.AreEqual(1, match.Count(GameplayEventType.ShockBurst));
            Assert.AreEqual((100, 100), (match.S(1).Health, match.S(2).Health));
        }

        [Test]
        public void TheyStepOutOfTheSweepAndKeepAwayFromTheOneWhoMakesIt()
        {
            MatchFixture match = Match(Tough, 1, 2, 3);
            match.Kill(0);
            for (int id = 1; id < 4; id++) match.Place(id, new Vector3(id * 4f - 8f, 0f, 0f));
            match.Ticks(20);
            int slot = match.Special(SpecialKind.Porter, new Vector3(0f, 0f, 9f));
            float least = float.MaxValue;
            for (int i = 0; i < 60 * 9; i++)
            {
                match.Ticks(1);
                for (int id = 1; id < 4; id++) least = Mathf.Min(least, HordeData.FlatDistance(match.S(id).Position, match.Z(slot).Position));
            }
            Assert.Greater(least, match.Config.Specials.sweepRange, "It never gets near enough.");
            // Now it stands right among them.
            for (int id = 1; id < 4; id++) match.Place(id, match.Z(slot).Position + SurvivorGeometry.Forward(120f * id, 0f) * 1.6f);
            for (int i = 0; i < 60 * 3 && match.Count(GameplayEventType.PorterSweep) == 0; i++) match.Ticks(1);
            Assert.AreEqual(0, match.Last(GameplayEventType.PorterSweep).Amount);
            Assert.AreEqual(300, Enumerable.Range(1, 3).Sum(id => match.S(id).Health));
        }

        /// <summary>Everybody takes the basket on his side, and the body is left alone.</summary>
        [Test]
        public void TheyShootTheBasketsFromBothSides()
        {
            MatchFixture match = SpecialKit.Match(m => m.Config.Specials.Porter.chaseSpeed = 0.001f, 0, 1, 2, 3, 4);
            match.Kill(0);
            for (int id = 1; id < 5; id++) match.Sim.SetBrain(id, null);
            for (int id = 1; id < 5; id++) match.Place(id, new Vector3(id % 2 * 2f - 1f, 0f, id < 3 ? 0f : 17f));
            match.Config.Bot.botFollowMax = 100f;
            match.Ticks(20);
            int slot = match.Special(SpecialKind.Porter, new Vector3(0f, 0f, 8.5f));
            for (int i = 0; i < 60 * 20 && match.Sp(slot).Phase != SpecialPhase.Broken; i++) match.Ticks(1);
            Assert.AreEqual(SpecialPhase.Broken, match.Sp(slot).Phase);
            GameplayEvent[] hits = match.Log.Where(e => e.Type == GameplayEventType.SpecialPartHit).ToArray();
            Assert.AreEqual(2, hits.Select(e => e.Param2).Distinct().Count());
            Assert.Greater(match.Z(slot).Health, 700, "Few bullets go astray.");
            Assert.AreEqual(0, match.Log.Count(e => e.Type == GameplayEventType.ShotFired && e.Tick < match.Config.Bot.botSpecialReaction * 60f), "First they have a look at it.");
        }

        [Test]
        public void TheBasketThatAPlayerShootsAtIsHis([Values(0, 1)] int his)
        {
            MatchFixture match = SpecialKit.Match(m =>
            {
                m.Config.Specials.Porter.chaseSpeed = 0.001f;
                m.Config.Specials.Porter.partHealth = 2000;
            }, 0, 1, 2);
            for (int id = 1; id < 3; id++) match.Sim.SetBrain(id, null);
            for (int id = 0; id < 3; id++) match.Place(id, new Vector3(id * 2f - 2f, 0f, 0f));
            match.Ticks(20);
            int slot = match.Special(SpecialKind.Porter, new Vector3(0f, 0f, 9f));
            for (int i = 0; i < 60 * 14; i++)
            {
                Vector3 way = PorterBaskets.Center(match.Z(slot).Position, match.Z(slot).Yaw, match.Sp(slot), his, match.Config.Specials) - match.Sim.Context.Eye(0);
                match.Brains[0].Command.Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg - match.S(0).RecoilYaw;
                match.Brains[0].Command.Pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg - match.S(0).RecoilPitch;
                match.Hold(0, i % 60 < 6 ? CommandButtons.Fire : CommandButtons.None);
                match.Ticks(1);
            }
            Assert.AreEqual(his, match.Sim.Bots.Board.PlayersBasket[match.Sim.Specials.IndexOf(slot)]);
            GameplayEvent[] hits = match.Log.Where(e => e.Type == GameplayEventType.SpecialPartHit).ToArray();
            Assert.Greater(hits.Count(e => e.ActorId == 0 && e.Param2 == his), 5);
            Assert.Greater(hits.Count(e => e.ActorId != 0), 5);
            Assert.Less(hits.Count(e => e.ActorId != 0 && e.Param2 == his), 0.1f * hits.Length, "A bullet may stray.");
        }
    }
}
