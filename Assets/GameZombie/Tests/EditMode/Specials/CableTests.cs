using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Câu Điện: charging, the current that jumps from one survivor to the next, and its last discharge.</summary>
    public class CableTests
    {
        private static MatchFixture Match(System.Action<MatchFixture> change = null, params Vector3[] places)
        {
            MatchFixture m = SpecialKit.Match(change, Enumerable.Range(0, places.Length).ToArray());
            for (int id = 0; id < places.Length; id++) m.Place(id, places[id]);
            m.Ticks(1);
            return m;
        }

        private static GameplayEvent[] Arcs(MatchFixture m) => m.Log.Where(e => e.Type == GameplayEventType.ShockArc).ToArray();
        private static float At(MatchFixture m, GameplayEvent e) => SimTime.ToSeconds(e.Tick);

        private static void Until(MatchFixture m, GameplayEventType type, float seconds)
        {
            int before = m.Count(type);
            for (int i = 0; i < seconds * 60f && m.Count(type) == before; i++) m.Ticks(1);
            Assert.AreEqual(before + 1, m.Count(type), type + " within " + seconds + " s");
        }

        [Test]
        public void ItStopsWithinItsRangeChargesAndHitsAgainFiveSecondsLater()
        {
            MatchFixture m = Match(null, Vector3.zero);
            int slot = m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 16f));
            Assert.AreEqual((300, 3.6f), (m.Z(slot).Health, m.RealHorde.Mind(slot).ChaseSpeed));
            Until(m, GameplayEventType.SpecialWindup, 5f);
            GameplayEvent charge = m.Last(GameplayEventType.SpecialWindup);
            Assert.AreEqual((0, slot, (byte)SpecialKind.Cable, 1.2f), (charge.ActorId, charge.TargetId, charge.Param, charge.Value));
            Assert.That(HordeData.FlatDistance(m.Z(slot).Position, m.S(0).Position), Is.InRange(9f, 10f));
            Assert.AreEqual(SpecialPhase.Windup, m.Sp(slot).Phase);
            Vector3 stands = m.Z(slot).Position;
            m.Seconds(1.1f);
            Assert.IsEmpty(Arcs(m));
            Until(m, GameplayEventType.ShockArc, 0.2f);
            GameplayEvent arc = Arcs(m).Single();
            Assert.AreEqual((0, slot, 15, (byte)0), (arc.ActorId, arc.TargetId, arc.Amount, arc.Param));
            Assert.AreEqual(85, m.S(0).Health);
            Assert.Less(HordeData.FlatDistance(stands, m.Z(slot).Position), 0.05f, "It stands while it charges.");
            Assert.AreEqual(SpecialPhase.Active, m.Sp(slot).Phase);
            Until(m, GameplayEventType.SpecialWindup, 5f);
            Assert.AreEqual(5f, At(m, m.Last(GameplayEventType.SpecialWindup)) - At(m, charge), 0.12f);
            Assert.AreEqual(0, m.Count(GameplayEventType.ZombieAttack), "It has no use for its hands.");
        }

        [Test]
        public void TheCurrentJumpsToWhoeverStandsCloseAndPassesNobodyTwice()
        {
            // 0 to 2 in a row, 3 a little too far from all of them, 4 behind a wall, 5 far away.
            MatchFixture m = Match(null, Vector3.zero, new Vector3(3f, 0f, 0f), new Vector3(6f, 0f, 0f), new Vector3(9.8f, 0f, 0f), new Vector3(0f, 0f, -3f), new Vector3(0f, 0f, -20f));
            m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, -1.5f), new Vector3(12f, 4f, 0.3f)));
            int slot = m.Special(SpecialKind.Cable, new Vector3(-2f, 0f, 8f));
            Until(m, GameplayEventType.SpecialWindup, 3f);
            m.Seconds(1.3f);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Arcs(m).Select(e => e.ActorId));
            CollectionAssert.AreEqual(new byte[] { 0, 1, 2 }, Arcs(m).Select(e => e.Param));
            CollectionAssert.AreEqual(new[] { 85, 85, 85, 100, 100, 100 }, Enumerable.Range(0, 6).Select(id => m.S(id).Health));
            Vector3 chest = Arcs(m)[0].Position + Arcs(m)[0].Direction;
            Assert.Less(Vector3.Distance(chest, Arcs(m)[1].Position), 0.01f, "Every arc begins where the last one ended.");
            Assert.AreEqual(1.1f, Arcs(m)[0].Position.y - m.Z(slot).Position.y, 0.01f);
        }

        [Test]
        public void WhoeverHasLeftBeforeItIsReadyGetsNothing()
        {
            MatchFixture m = Match(null, Vector3.zero);
            m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 8f));
            Until(m, GameplayEventType.SpecialWindup, 2f);
            m.Seconds(0.5f);
            m.Place(0, new Vector3(0f, 0f, -4f));
            m.Seconds(1f);
            Assert.IsEmpty(Arcs(m));
            Assert.AreEqual(100, m.S(0).Health);
        }

        [Test]
        public void APushTakesTheChargeAwayAndCounts()
        {
            MatchFixture m = Match(null, Vector3.zero);
            int slot = m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 1.6f));
            // Not yet: then it is a push like any other.
            m.Push(0, slot);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(slot).Mode);
            Assert.IsFalse(m.Sp(slot).Countered);
            Until(m, GameplayEventType.SpecialWindup, 3f);
            m.Seconds(0.3f);
            m.Place(0, m.Z(slot).Position + new Vector3(0f, 0f, -1.4f));
            m.Push(0, slot);
            Assert.AreEqual((ZombieMode.Stagger, SpecialPhase.Active, true), (m.Z(slot).Mode, m.Sp(slot).Phase, m.Sp(slot).Countered));
            m.Seconds(3f);
            Assert.IsEmpty(Arcs(m));
            Until(m, GameplayEventType.SpecialWindup, 3f);
        }

        [Test]
        public void ItsLastHitMakesItDischargeOnceMoreAtEverybodyAround()
        {
            MatchFixture m = Match(null, new Vector3(0f, 0f, -12f), new Vector3(2f, 0f, 8f), new Vector3(4.5f, 0f, 8f), new Vector3(-4f, 0f, 8f));
            int slot = m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 8f));
            m.Shoot(0, slot, HitZone.Body, 299);
            Assert.AreEqual((SpecialPhase.Active, 1), (m.Sp(slot).Phase, m.Z(slot).Health));
            m.Shoot(0, slot, HitZone.Head, 500);
            Assert.AreEqual((SpecialPhase.Dying, 1), (m.Sp(slot).Phase, m.Z(slot).Health));
            m.Ticks(1);
            GameplayEvent dying = m.Last(GameplayEventType.SpecialWindup);
            Assert.AreEqual((-1, slot, (byte)1, 0.6f), (dying.ActorId, dying.TargetId, dying.Param2, dying.Value));
            Assert.AreEqual(DamageResult.Ignored, m.Shoot(0, slot, HitZone.Head, 500), "Nothing hastens it.");
            Vector3 chest = m.Z(slot).Position + Vector3.up;
            Assert.AreEqual(-1, m.RealHorde.RaycastNearest(chest + Vector3.back * 5f, Vector3.forward, 10f, out _, out _), "Bullets go through it.");
            m.RealHorde.ApplyShove(m.Handle(slot), 0, Vector3.forward, 1.5f, 0.8f, false);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(slot).Mode);
            m.Seconds(0.5f);
            Assert.AreEqual(0, m.Count(GameplayEventType.SpecialKilled) + Arcs(m).Length);
            m.Seconds(0.15f);
            Assert.AreEqual(3f, m.Last(GameplayEventType.ShockBurst).Value);
            CollectionAssert.AreEqual(new[] { (1, (byte)0), (2, (byte)1) }, Arcs(m).Select(e => (e.ActorId, e.Param)), "It goes on from those who stand near it.");
            GameplayEvent killed = m.Last(GameplayEventType.SpecialKilled);
            Assert.AreEqual((0, slot, (byte)SpecialKind.Cable, (byte)1), (killed.ActorId, killed.TargetId, killed.Param, killed.Param2));
            Assert.AreEqual(1, m.Count(GameplayEventType.ZombieKilled));
            Assert.AreEqual(1, m.S(0).Stats.Kills);
            Assert.AreEqual(0, m.RealHorde.AliveCount);
        }

        [Test]
        public void NobodyIsHurtWhoStandsOffWhenItDies()
        {
            MatchFixture m = Match(null, new Vector3(0f, 0f, 3.2f));
            int slot = m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 0f));
            m.Shoot(0, slot, HitZone.Head, 500);
            m.Place(0, m.Z(slot).Position + new Vector3(0f, 0f, 3.1f));
            m.Seconds(0.7f);
            Assert.AreEqual(1, m.Count(GameplayEventType.SpecialKilled));
            Assert.AreEqual(100, m.S(0).Health);
        }

        [Test]
        public void ItPassesOverWhoeverLiesOnTheGround()
        {
            MatchFixture m = Match(null, Vector3.zero, new Vector3(3f, 0f, 0f), new Vector3(6f, 0f, 0f));
            m.Down(1);
            int health = m.S(1).Health;
            m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 8f));
            Until(m, GameplayEventType.SpecialWindup, 2f);
            m.Seconds(1.3f);
            CollectionAssert.AreEqual(new[] { 0 }, Arcs(m).Select(e => e.ActorId), "Nor does he lead it on to the next one.");
            Assert.LessOrEqual(health - m.S(1).Health, 5, "He only bleeds.");
        }

        [Test]
        public void BareFeetTakeTwiceAsMuch()
        {
            MatchFixture m = Match(null, Vector3.zero);
            m.Sim.Context.Cards.Give(0, CardId.C04);
            m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 8f));
            Until(m, GameplayEventType.ShockArc, 4f);
            Assert.AreEqual((70, 30), (m.S(0).Health, m.Last(GameplayEventType.ShockArc).Amount));
        }

        [TestCase(RouteMark.Rain, 15f)]
        [TestCase(RouteMark.Familiar, 10f)]
        public void RainCarriesTheCurrentFurther(RouteMark road, float range)
        {
            RunCarry carry = RunShortcut.To(7, 1, WeaponId.Rifle, new MatchConfig(), RunVariant.Usual, road);
            var m = new MatchFixture(new MatchSetup { Seed = 7, HumanPrimary = WeaponId.Rifle, Carry = carry }, true, f =>
            {
                f.Level.Gates = new GateDef[0];
                f.Level.RegionAnchors = new[] { new Vector3(0f, 0f, 5f) };
                f.Config.Specials.nights = new[] { new SpecialNight() };
                f.Config.Director.initialWanderers = 0;
                f.Config.Director.openingGraceSeconds = 100000f;
                f.Config.Run.stages[1].wayZombies = 0;
            });
            m.Seconds(m.Config.Run.rainFadeSeconds + 1f);
            for (int id = 1; id < 6; id++) m.Kill(id);
            m.Place(0, Vector3.zero);
            foreach (int i in Enumerable.Range(0, m.Sim.Specials.Capacity)) Assert.AreEqual(SpecialKind.None, m.Sim.Specials.Get(i).Kind);
            m.Log.Clear();
            int slot = m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 19f));
            Until(m, GameplayEventType.SpecialWindup, 6f);
            Assert.AreEqual(range, HordeData.FlatDistance(m.Z(slot).Position, m.S(0).Position), 0.5f);
        }

        [Test]
        public void ThePoweredLightsOfTheBossTakeTheCurrentAway()
        {
            BossStage stage = BossStage.WithHim(new Vector3(0f, 0f, 160f), unhurt: false);
            MatchFixture m = stage.M;
            for (int id = 2; id < 6; id++) m.Kill(id);
            Vector3 center = m.Level.Circles[0].Center;
            m.Place(0, center);
            m.Place(1, m.Level.Circles[0].SwitchPosition + new Vector3(0f, -1f, 0.6f));
            m.HoldInteract(1, InteractKind.ThrowSwitch, 0);
            for (int i = 0; i < 600 && m.Sim.Boss.Circle(0).Mode != CircleMode.Powered; i++) m.Ticks(1);
            Assert.AreEqual(CircleMode.Powered, m.Sim.Boss.Circle(0).Mode);
            m.Hold(1, CommandButtons.None);
            m.Place(1, center + new Vector3(1f, 0f, 0f));
            m.Log.Clear();
            m.Special(SpecialKind.Cable, center + new Vector3(0f, 0f, 8f));
            m.Seconds(3f);
            Assert.AreEqual(0, m.Count(GameplayEventType.SpecialWindup), "It has nobody to aim at.");
            m.Place(1, center + new Vector3(-12f, 0f, 0f));
            m.Place(0, center + new Vector3(-12f, 0f, 3f));
            m.Special(SpecialKind.Cable, center + new Vector3(-12f, 0f, -6f));
            m.Seconds(2f);
            Assert.Greater(Arcs(m).Length, 1, "Outside of them it works.");
        }

        [Test]
        public void ItHasToSeeHim()
        {
            MatchFixture m = Match(null, Vector3.zero);
            m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 3f), new Vector3(8f, 4f, 0.5f)));
            m.Special(SpecialKind.Cable, new Vector3(0f, 0f, 7f));
            m.Seconds(3f);
            Assert.AreEqual(0, m.Count(GameplayEventType.SpecialWindup));
            m.Place(0, new Vector3(6f, 0f, 7f));
            Until(m, GameplayEventType.SpecialWindup, 0.2f);
        }
    }
}
