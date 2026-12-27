using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Gánh: the two baskets, the sweep that throws people about, and what is left of it without its load.</summary>
    public class PorterTests
    {
        private static MatchFixture Match(params Vector3[] places)
        {
            MatchFixture m = SpecialKit.Match(null, Enumerable.Range(0, places.Length).ToArray());
            for (int id = 0; id < places.Length; id++) m.Place(id, places[id]);
            m.Ticks(1);
            return m;
        }

        private static void Until(MatchFixture m, GameplayEventType type, float seconds)
        {
            int before = m.Count(type);
            for (int i = 0; i < seconds * 60f && m.Count(type) == before; i++) m.Ticks(1);
            Assert.AreEqual(before + 1, m.Count(type), type + " within " + seconds + " s");
        }

        private static Vector3 Basket(MatchFixture m, int slot, int basket) => PorterBaskets.Center(m.Z(slot).Position, m.Z(slot).Yaw, m.Sp(slot), basket, m.Config.Specials);

        /// <summary>One bullet along a real line, as the guns do it.</summary>
        private static HitZone Fire(MatchFixture m, int by, Vector3 from, Vector3 at, int amount)
        {
            Vector3 dir = (at - from).normalized;
            int slot = m.RealHorde.RaycastNearest(from, dir, 60f, out HitZone zone, out float distance);
            if (slot >= 0) m.Sim.Damage.DamageZombie(m.Handle(slot), new DamageInfo
            {
                Source = DamageSource.Survivor, SourceId = by, Weapon = WeaponId.Rifle, Zone = zone, Amount = amount, Point = from + dir * distance, Direction = dir
            });
            return zone;
        }

        private static void Unload(MatchFixture m, int slot)
        {
            for (int basket = 0; basket < 2; basket++)
            {
                Vector3 at = Basket(m, slot, basket);
                Assert.AreEqual(HitZone.Part, Fire(m, 0, at + (at - m.Z(slot).Position).normalized * 3f, at, 1000));
            }
            m.Ticks(1);
        }

        [Test]
        public void EachBasketIsShotOffByItselfAndOnlyBothMakeItDropThePole()
        {
            MatchFixture m = Match(new Vector3(0f, 0f, -10f));
            int slot = m.Special(SpecialKind.Porter, new Vector3(0f, 0f, 8f));
            Assert.AreEqual((900, 200, 200, 2.6f), (m.Z(slot).Health, m.Sp(slot).PartHealth, m.Sp(slot).OtherPartHealth, m.RealHorde.Mind(slot).ChaseSpeed));
            Vector3 eye = m.S(0).Position + Vector3.up * 1.65f;
            for (int basket = 1; basket >= 0; basket--)
            {
                Assert.AreEqual(HitZone.Part, Fire(m, 0, eye, Basket(m, slot, basket), 150));
                m.Ticks(1);
                GameplayEvent hit = m.Last(GameplayEventType.SpecialPartHit);
                Assert.AreEqual((0, slot, 150, (byte)basket), (hit.ActorId, hit.TargetId, hit.Amount, hit.Param2));
                Assert.AreEqual(50, basket == 0 ? m.Sp(slot).PartHealth : m.Sp(slot).OtherPartHealth);
                Assert.AreEqual(basket == 0 ? 0 : 200, basket == 0 ? m.Sp(slot).OtherPartHealth : m.Sp(slot).PartHealth);
                Fire(m, 0, eye, Basket(m, slot, basket), 150);
                m.Ticks(1);
                GameplayEvent broken = m.Last(GameplayEventType.SpecialPartBroken);
                Assert.AreEqual((slot, (byte)SpecialKind.Porter, (byte)basket), (broken.TargetId, broken.Param, broken.Param2));
                Assert.Less(Vector3.Distance(broken.Position, Basket(m, slot, basket)), 0.2f);
                Assert.AreEqual((basket == 0, basket == 0), (m.Sp(slot).Phase == SpecialPhase.Broken, m.Sp(slot).Countered));
            }
            Assert.AreEqual(900, m.Z(slot).Health, "Not a scratch on the body.");
            Assert.AreEqual(2, m.Count(GameplayEventType.SpecialPartBroken));
        }

        /// <summary>special_porter_carry.json: the two middles while it walks, and at the end of the brace, when the pole points ahead.</summary>
        [Test]
        public void TheBasketsAreWhereTheModelShowsThem()
        {
            var config = new SpecialConfig();
            void At(SpecialState porter, int basket, Vector3 model) => Assert.Less(Vector3.Distance(model, PorterBaskets.Center(Vector3.zero, 0f, porter, basket, config)), 0.015f);
            var walks = new SpecialState { Kind = SpecialKind.Porter, Phase = SpecialPhase.Active, PartHealth = 200, OtherPartHealth = 200 };
            At(walks, 0, new Vector3(0.756f, 0.62f, 1.1f));
            At(walks, 1, new Vector3(-0.563f, 0.62f, -0.784f));
            SpecialState braces = walks;
            (braces.Phase, braces.PhaseLeft) = (SpecialPhase.Windup, 0.1f);
            At(braces, 0, new Vector3(0.196f, 0.5f, 1.424f));
            At(braces, 1, new Vector3(-0.004f, 0.5f, -0.868f));
            braces.PhaseLeft = config.Porter.windupSeconds;
            At(braces, 0, new Vector3(0.756f, 0.62f, 1.1f));
        }

        /// <summary>There are places from which the one behind is hidden, but somebody else can always see it.</summary>
        [Test]
        public void ABasketThatIsGoneIsNoLongerInTheWay()
        {
            MatchFixture m = Match(new Vector3(0f, 0f, -10f));
            int slot = m.Special(SpecialKind.Porter, new Vector3(0f, 0f, 8f));
            Vector3 front = Basket(m, slot, 0), rear = Basket(m, slot, 1), eye = front + (front - rear).normalized * 4f;
            SpecialState porter = m.Sp(slot);
            Assert.IsTrue(PorterBaskets.IsOpenTo(eye, m.Z(slot).Position, m.Z(slot).Yaw, porter, 0, m.Config));
            Assert.IsFalse(PorterBaskets.IsOpenTo(eye, m.Z(slot).Position, m.Z(slot).Yaw, porter, 1, m.Config));
            Assert.AreEqual(HitZone.Part, Fire(m, 0, eye, rear, 1000));
            Assert.AreEqual((0, 200), (m.Sp(slot).PartHealth, m.Sp(slot).OtherPartHealth), "The one that was hit, not the one that was meant.");
            Assert.AreEqual(HitZone.Body, Fire(m, 0, eye, rear, 100));
            Assert.AreEqual(850, m.Z(slot).Health);
        }

        [Test]
        public void TheLoadHalvesWhatHitsTheBodyAndKeepsItOnItsFeet()
        {
            MatchFixture m = Match(new Vector3(0f, 0f, -20f), new Vector3(0f, 0f, 6.4f));
            m.Sim.Context.Debug.Invulnerable = true;
            int slot = m.Special(SpecialKind.Porter, new Vector3(0f, 0f, 8f));
            m.Shoot(0, slot, HitZone.Body, 100);
            m.Shoot(0, slot, HitZone.Head, 101);
            Assert.AreEqual(900 - 50 - 50, m.Z(slot).Health);
            m.Push(1, slot);
            Assert.AreNotEqual(ZombieMode.Stagger, m.Z(slot).Mode);
            Unload(m, slot);
            m.Shoot(0, slot, HitZone.Body, 100);
            Assert.AreEqual(700, m.Z(slot).Health);
            m.Seconds(1f);
            m.Place(1, m.Z(slot).Position + new Vector3(0f, 0f, -1.4f));
            m.Push(1, slot);
            Assert.AreEqual(ZombieMode.Stagger, m.Z(slot).Mode);
        }

        [Test]
        public void ItBracesSweepsEverybodyAroundAwayAndNeedsFourSecondsForTheNextOne()
        {
            MatchFixture m = Match(Vector3.zero, new Vector3(4f, 0f, 0f), new Vector3(0f, 0f, -3f));
            int slot = m.Special(SpecialKind.Porter, new Vector3(0f, 0f, 6f));
            Until(m, GameplayEventType.SpecialWindup, 4f);
            GameplayEvent brace = m.Last(GameplayEventType.SpecialWindup);
            Assert.AreEqual((slot, (byte)SpecialKind.Porter, 0.7f), (brace.TargetId, brace.Param, brace.Value));
            Assert.AreEqual(SpecialPhase.Windup, m.Sp(slot).Phase);
            float yaw = m.Z(slot).Yaw;
            Vector3 stands = m.Z(slot).Position, first = m.S(0).Position;
            m.Place(1, stands + new Vector3(-1.5f, 0f, 1.5f));
            Vector3 second = m.S(1).Position;
            m.Seconds(0.6f);
            Assert.AreEqual((100, 100), (m.S(0).Health, m.S(1).Health));
            m.Seconds(0.15f);
            Assert.AreEqual((85, 85, 100), (m.S(0).Health, m.S(1).Health, m.S(2).Health));
            Assert.AreEqual((2, 2.6f), (m.Last(GameplayEventType.PorterSweep).Amount, m.Last(GameplayEventType.PorterSweep).Value));
            Assert.Less(HordeData.FlatDistance(stands, m.Z(slot).Position), 0.05f, "It keeps its feet where they are.");
            Assert.AreEqual(yaw, m.Z(slot).Yaw, 0.5f);
            Assert.AreEqual(2, m.Count(GameplayEventType.SurvivorThrown));
            Assert.AreEqual(3f, m.Last(GameplayEventType.SurvivorThrown).Value, 0.05f);
            m.Seconds(0.4f);
            Assert.AreEqual(3f, HordeData.FlatDistance(first, m.S(0).Position), 0.2f);
            Assert.AreEqual(3f, HordeData.FlatDistance(second, m.S(1).Position), 0.2f);
            Assert.Greater(Vector3.Dot(m.S(1).Position - second, second - stands), 0f, "Away from it.");
            m.Place(0, m.Z(slot).Position + new Vector3(0f, 0f, -1f));
            Until(m, GameplayEventType.SpecialWindup, 4f);
            Assert.AreEqual(4f, SimTime.ToSeconds(m.Last(GameplayEventType.SpecialWindup).Tick - brace.Tick), 0.05f);
        }

        [Test]
        public void WhoeverStepsBackInTimeIsNotHit()
        {
            MatchFixture m = Match(Vector3.zero);
            int slot = m.Special(SpecialKind.Porter, new Vector3(0f, 0f, 3f));
            Until(m, GameplayEventType.SpecialWindup, 2f);
            m.Brains[0].Command.Move = new Vector2(0f, -1f);
            m.LookAt(0, m.Z(slot).Position);
            m.Seconds(0.75f);
            Assert.AreEqual((100, 0), (m.S(0).Health, m.Last(GameplayEventType.PorterSweep).Amount));
        }

        [Test]
        public void ThePoleGoesThroughNoWallAndOverWhoeverLiesOnTheGround()
        {
            MatchFixture m = Match(new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 2f), new Vector3(-1.2f, 0f, 2f));
            m.Down(2);
            m.World.Walls.Add(new Bounds(new Vector3(1.2f, 2f, 2f), new Vector3(0.2f, 4f, 3f)));
            Vector3 lies = m.S(2).Position;
            int slot = m.Special(SpecialKind.Porter, new Vector3(0f, 0f, 2.4f));
            Until(m, GameplayEventType.PorterSweep, 2f);
            Assert.AreEqual(1, m.Last(GameplayEventType.PorterSweep).Amount);
            Assert.AreEqual((85, 100), (m.S(0).Health, m.S(1).Health));
            Assert.AreEqual(lies, m.S(2).Position);
            Assert.AreEqual(0, m.Last(GameplayEventType.SurvivorThrown).ActorId);
            Assert.AreEqual(slot, m.Last(GameplayEventType.SurvivorThrown).TargetId);
        }

        [Test]
        public void WithoutItsBasketsItIsASlowOrdinaryZombie()
        {
            MatchFixture m = Match(Vector3.zero);
            int slot = m.Special(SpecialKind.Porter, new Vector3(0f, 0f, 10f));
            Unload(m, slot);
            Assert.AreEqual(SpecialPhase.Broken, m.Sp(slot).Phase);
            float fastest = 0f;
            for (int i = 0; i < 60 * 8; i++)
            {
                Vector3 before = m.Z(slot).Position;
                m.Ticks(1);
                fastest = Mathf.Max(fastest, HordeData.FlatDistance(before, m.Z(slot).Position) * 60f);
            }
            Assert.AreEqual(2.6f, fastest, 0.1f);
            Assert.AreEqual(0, m.Count(GameplayEventType.SpecialWindup) + m.Count(GameplayEventType.PorterSweep));
            Assert.AreEqual(m.Config.Zombie.attackDamage, m.Log.First(e => e.Type == GameplayEventType.SurvivorDamaged).Amount);
            m.Shoot(0, slot, HitZone.Head, 2000);
            m.Ticks(1);
            Assert.AreEqual(((byte)SpecialKind.Porter, (byte)1), (m.Last(GameplayEventType.SpecialKilled).Param, m.Last(GameplayEventType.SpecialKilled).Param2));
        }

        [Test]
        public void ShotDeadWithABasketLeftItDoesNotCount()
        {
            MatchFixture m = Match(new Vector3(0f, 0f, -20f));
            int slot = m.Special(SpecialKind.Porter, new Vector3(0f, 0f, 8f));
            m.Shoot(0, slot, HitZone.Head, 1798);
            Assert.AreEqual(1, m.Z(slot).Health);
            m.Shoot(0, slot, HitZone.Body, 1);
            m.Ticks(1);
            Assert.AreEqual((slot, (byte)0), (m.Last(GameplayEventType.SpecialKilled).TargetId, m.Last(GameplayEventType.SpecialKilled).Param2));
        }
    }
}
