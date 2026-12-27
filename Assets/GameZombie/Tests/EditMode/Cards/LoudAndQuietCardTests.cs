using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>GT-03. C02 to C06: what each card does, what it costs, and the limit it never passes.</summary>
    public class LoudAndQuietCardTests
    {
        private const byte Talk = 120, Scream = 255;
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = CardKit.Calm();

        private NoiseEvent[] Noises(NoiseKind kind) => _m.Horde.Heard.Where(n => n.Kind == kind).ToArray();

        private void Whistle(int id)
        {
            _m.Hold(id, CommandButtons.Whistle);
            _m.Ticks(1);
            _m.Release(id);
        }

        // C02 Bắt Nhịp --------------------------------------------------------------------------------------------------

        [TestCase(true)]
        [TestCase(false)]
        public void C02_TheVoiceSteadiesTheShotsOfTheOthers(bool byWhistle)
        {
            _m.Give(0, CardId.C02);
            Assert.IsFalse(CardRules.IsActiveNow(_m.Sim, 0, CardId.C02));
            if (byWhistle) Whistle(0);
            else
            {
                _m.Brains[0].Command.Voice = Talk;
                _m.Seconds(0.3f);
                _m.Brains[0].Command.Voice = 0;
            }
            // They stand five metres apart.
            Assert.Greater(_m.Hand(1).SteadyLeft, 2.7f);
            Assert.AreEqual((0f, 0f), (_m.Hand(0).SteadyLeft, _m.Hand(2).SteadyLeft), "Not himself, and nobody ten metres away.");
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.C02));

            float calm = _m.Config.Weapons[1].spreadStand;
            foreach (int id in new[] { 1, 2 }) _m.Hold(id, CommandButtons.Fire);
            _m.Seconds(1f);
            Assert.Greater(_m.S(1).Stats.ShotsFired, 5);
            Assert.AreEqual(calm, _m.S(1).SpreadDeg, 0.001f);
            Assert.Greater(_m.S(2).SpreadDeg, calm + 0.5f);
            foreach (int id in new[] { 1, 2 }) _m.Release(id);
            _m.Seconds(2.1f);
            _m.Hold(1, CommandButtons.Fire);
            _m.Seconds(1f);
            Assert.Greater(_m.S(1).SpreadDeg, calm + 0.5f, "The beat is over.");
        }

        [Test]
        public void C02_Price_TheVoiceCarriesHalfAsFarAgain()
        {
            _m.Give(0, CardId.C02);
            Whistle(0);
            Assert.AreEqual((42f, 42f), (Noises(NoiseKind.Voice).Single().Radius, _m.Last(GameplayEventType.WhistleBlown).Value));
            _m.Brains[0].Command.Voice = Talk;
            _m.Seconds(0.3f);
            Assert.AreEqual(24f, Noises(NoiseKind.Voice).Last().Radius);
            Whistle(1);
            Assert.AreEqual(28f, Noises(NoiseKind.Voice).Last().Radius, "Only the voice of the owner.");
        }

        [Test]
        public void C02_Limit_TheBeatNeverLastsLongerThanThreeSeconds()
        {
            _m.Give(0, CardId.C02);
            _m.Give(2, CardId.C02);
            _m.Brains[0].Command.Voice = _m.Brains[2].Command.Voice = Scream;
            for (int i = 0; i < 600; i++)
            {
                _m.Ticks(1);
                Assert.LessOrEqual(_m.Hand(1).SteadyLeft, 3f);
            }
        }

        // C03 Ném Vung --------------------------------------------------------------------------------------------------

        [Test]
        public void C03_HeldTheKeyThrowsALidThatRingsWhereItLands()
        {
            _m.Give(0, CardId.C03);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual((1, 0), (_m.Count(GameplayEventType.Shoved), _m.Count(GameplayEventType.LidThrown)), "The push comes at once.");
            _m.Seconds(0.45f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.LidThrown));
            _m.Seconds(0.1f);
            GameplayEvent thrown = _m.Last(GameplayEventType.LidThrown);
            Vector3 landing = _m.S(0).Position + Vector3.forward * 15f;
            Assert.Less(Vector3.Distance(landing, thrown.Position + thrown.Direction), 0.05f);
            Assert.AreEqual(0, _m.Count(GameplayEventType.LidRang));
            _m.Seconds(thrown.Value);
            Assert.Less(Vector3.Distance(landing, _m.Last(GameplayEventType.LidRang).Position), 0.05f);
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.C03));
            _m.Seconds(5f);
            Assert.IsFalse(CardRules.IsActiveNow(_m.Sim, 0, CardId.C03));
            NoiseEvent[] rings = Noises(NoiseKind.Other);
            Assert.AreEqual(6, rings.Length, "Twice a second for three seconds.");
            Assert.IsTrue(rings.All(n => n.Radius == 25f && n.SourceSurvivorId == -1 && Vector3.Distance(n.Position, landing) < 0.05f));
        }

        [Test]
        public void C03_ZombiesGoWhereItRings()
        {
            _m = CardKit.Field(WeaponId.Rifle, 0);
            _m.Give(0, CardId.C03);
            int near = _m.Spawn(new Vector3(8f, 0f, -30f), yaw: 0f), far = _m.Spawn(new Vector3(0f, 0f, 60f));
            _m.LookAt(0, _m.S(0).Position + new Vector3(0f, 0f, -10f));
            _m.Hold(0, CommandButtons.Shove);
            _m.Seconds(3f);
            Assert.AreEqual(ZombieMode.Investigate, _m.Z(near).Mode);
            Assert.Less(Vector3.Distance(_m.Z(near).LastKnownPosition, new Vector3(0f, 0f, -15f)), 0.1f);
            Assert.AreNotEqual(ZombieMode.Investigate, _m.Z(far).Mode, "Out of earshot.");
        }

        [Test]
        public void C03_AWallStopsIt()
        {
            _m.Give(0, CardId.C03);
            _m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 6f), new Vector3(10f, 4f, 1f)));
            _m.Hold(0, CommandButtons.Shove);
            _m.Seconds(0.6f);
            GameplayEvent thrown = _m.Last(GameplayEventType.LidThrown);
            Vector3 landing = thrown.Position + thrown.Direction;
            Assert.AreEqual((0f, 0f), (landing.x, Mathf.Round(landing.y * 100f) / 100f));
            Assert.That(landing.z, Is.InRange(5f, 5.4f));
            Assert.GreaterOrEqual(thrown.Value, 0.25f);
        }

        [Test]
        public void C03_Price_ForASecondNoShotLeavesTheGun()
        {
            _m.Give(0, CardId.C03);
            _m.Hold(0, CommandButtons.Shove);
            _m.Seconds(0.52f);
            Assert.AreEqual(1, _m.Count(GameplayEventType.LidThrown));
            _m.Hold(0, CommandButtons.Fire);
            _m.Seconds(0.9f);
            Assert.AreEqual(0, _m.S(0).Stats.ShotsFired);
            _m.Seconds(0.2f);
            Assert.Greater(_m.S(0).Stats.ShotsFired, 0);
        }

        [Test]
        public void C03_Limit_OnceInTwentyFiveSecondsAndOncePerPress()
        {
            _m.Give(0, CardId.C03);
            _m.Hold(0, CommandButtons.Shove);
            _m.Seconds(30f);
            Assert.AreEqual(1, _m.Count(GameplayEventType.LidThrown), "Holding on does not throw the next one.");
            _m.Release(0);
            _m.Hold(0, CommandButtons.Shove);
            _m.Seconds(0.6f);
            _m.Release(0);
            Assert.AreEqual(2, _m.Count(GameplayEventType.LidThrown));
            _m.Seconds(24f);
            _m.Hold(0, CommandButtons.Shove);
            _m.Seconds(0.6f);
            _m.Release(0);
            Assert.AreEqual(2, _m.Count(GameplayEventType.LidThrown), "Too early.");
            _m.Seconds(1f);
            _m.Hold(0, CommandButtons.Shove);
            _m.Seconds(0.3f);
            _m.Release(0);
            _m.Hold(0, CommandButtons.Shove);
            _m.Seconds(0.3f);
            _m.Release(0);
            Assert.AreEqual(2, _m.Count(GameplayEventType.LidThrown), "Two short presses are no long one.");
            _m.Hold(1, CommandButtons.Shove);
            _m.Seconds(1f);
            Assert.AreEqual(2, _m.Count(GameplayEventType.LidThrown), "Without the card the key only pushes.");
        }

        // C04 Chân Đất --------------------------------------------------------------------------------------------------

        private void WalkAndRun(int id)
        {
            _m.Brains[id].Command.Move = Vector2.up;
            _m.Seconds(2f);
            _m.Hold(id, CommandButtons.Sprint);
            _m.Seconds(2f);
        }

        [Test]
        public void C04_NoStepIsHeard()
        {
            WalkAndRun(1);
            Assert.Greater(Noises(NoiseKind.Footstep).Length, 5);
            _m = CardKit.Calm();
            _m.Give(1, CardId.C04);
            WalkAndRun(1);
            Assert.AreEqual(0, Noises(NoiseKind.Footstep).Length);
            _m.Release(1);
            _m.Hold(1, CommandButtons.Fire);
            _m.Ticks(1);
            Assert.AreEqual(45f, Noises(NoiseKind.Gunshot).Last().Radius, "Its gun is as loud as ever.");
        }

        /// <summary>Damage of every pellet of the next shot at a zombie in front.</summary>
        private int[] ShotAt(int slot)
        {
            _m.Release(0);
            _m.Log.Clear();
            _m.Hold(0, CommandButtons.Fire);
            for (int i = 0; i < 60 && _m.Count(GameplayEventType.ShotFired) == 0; i++) _m.Ticks(1);
            return _m.Log.Where(e => (e.Type == GameplayEventType.ZombieHit || e.Type == GameplayEventType.ZombieKilled) && e.TargetId == slot)
                .Select(e => e.Amount).ToArray();
        }

        private int Target(float distance, WeaponId weapon, bool aware)
        {
            _m = CardKit.Field(weapon, 0);
            foreach (WeaponConfig gun in _m.Config.Weapons) gun.spreadStand = gun.spreadBloomPerShot = 0f;
            _m.Config.Zombie.zombieHealth = 1000;
            _m.Give(0, CardId.C04);
            // It looks away.
            int slot = _m.Spawn(_m.S(0).Position + Vector3.forward * distance, yaw: 0f);
            // The step after that it knows where it is.
            _m.Ticks(2);
            if (aware) _m.Sim.Damage.DamageZombie(_m.Handle(slot), new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Amount = 1, Zone = HitZone.Body });
            return slot;
        }

        [Test]
        public void C04_TheFirstShotAtAZombieThatKnowsNothingCountsTwice()
        {
            int slot = Target(12f, WeaponId.Rifle, false);
            _m.Brains[0].Command.Pitch = 2f;
            CollectionAssert.AreEqual(new[] { 68 }, ShotAt(slot));
            CollectionAssert.AreEqual(new[] { 34 }, ShotAt(slot), "Now it knows.");
            slot = Target(12f, WeaponId.Rifle, true);
            _m.Brains[0].Command.Pitch = 2f;
            CollectionAssert.AreEqual(new[] { 34 }, ShotAt(slot));
        }

        [Test]
        public void C04_AllPelletsOfTheShotSurpriseIt()
        {
            int slot = Target(4f, WeaponId.Shotgun, false);
            _m.Brains[0].Command.Pitch = 8f;
            CollectionAssert.AreEqual(Enumerable.Repeat(36, 9), ShotAt(slot));
        }

        [Test]
        public void C04_Price_TheWaveOfTheBossHitsHarder()
        {
            _m.Give(0, CardId.C04);
            foreach (int id in new[] { 0, 1 })
                _m.Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.BossWave, SourceId = 3, Amount = 20, Direction = Vector3.back });
            Assert.AreEqual((70, 80), (_m.S(0).Health, _m.S(1).Health));
            _m.Hit(0, 20);
            Assert.AreEqual(50, _m.S(0).Health, "Any other blow is the usual one.");
        }

        [Test]
        public void C04_Limit_NoMoreThanThreeTimesAndNothingAgainstTheBoss()
        {
            CardConfig cards = _m.Config.Cards;
            foreach (WeaponConfig weapon in _m.Config.Weapons)
            foreach (HitZone zone in new[] { HitZone.Body, HitZone.Head, HitZone.Part })
            foreach (bool last in new[] { false, true })
                Assert.LessOrEqual(CardRules.DamageScale(cards, weapon, zone, last, true), 3f);
            Assert.AreEqual(2f, CardRules.DamageScale(cards, _m.Config.Weapons[1], HitZone.Head, true, true), "A head stays one head.");

            _m.Give(0, CardId.C04, CardId.C14);
            _m.Sim.Context.Survivors[0].Primary.Magazine = 3;
            int slot = _m.Horde.Add(_m.S(0).Position + Vector3.forward * 5f);
            _m.Horde.MakeSpecial(slot, SpecialKind.Showman);
            _m.Brains[0].Command.Pitch = 5f;
            CollectionAssert.AreEqual(new[] { 34 }, ShotAt(slot));
        }

        // C05 Bịt Nòng --------------------------------------------------------------------------------------------------

        [Test]
        public void C05_NobodyFarAwayHearsTheShots()
        {
            _m.Give(0, CardId.C05);
            foreach (int id in new[] { 0, 1 }) _m.Hold(id, CommandButtons.Fire);
            _m.Ticks(1);
            CollectionAssert.AreEquivalent(new[] { 15f, 45f }, Noises(NoiseKind.Gunshot).Select(n => n.Radius));
        }

        [Test]
        public void C05_Price_TheBulletsLoseTheirForceSooner()
        {
            WeaponConfig rifle = _m.Config.Weapons[1];
            Assert.AreEqual(25f, CardRules.FalloffStart(_m.Sim, 0, rifle));
            _m.Give(0, CardId.C05);
            Assert.AreEqual(12.5f, CardRules.FalloffStart(_m.Sim, 0, rifle));
            int At(float distance) => WeaponSystem.PelletDamage(rifle, HitZone.Body, distance, 1f, 1f, CardRules.FalloffStart(_m.Sim, 0, rifle));
            Assert.AreEqual((34, 34), (At(12f), WeaponSystem.PelletDamage(rifle, HitZone.Body, 24f, 1f)));
            Assert.Less(At(24f), 34);
            Assert.AreEqual(WeaponSystem.PelletDamage(rifle, HitZone.Body, 60f, 1f), At(60f), "The far end stays where it was.");

            _m.Brains[0].Command.Pitch = 0f;
            int slot = _m.Horde.Add(_m.S(0).Position + Vector3.forward * 16f);
            _m.Config.Weapons[1].spreadStand = 0f;
            _m.Brains[0].Command.Pitch = 2f;
            Assert.Less(ShotAt(slot).Single(), 34);
        }

        [Test]
        public void C05_Limit_AQuietGunGetsNoLouder()
        {
            _m.Give(0, CardId.C05);
            _m.Config.Weapons[1].noiseRadius = 9f;
            Assert.AreEqual(9f, CardRules.ShotNoise(_m.Sim, 0, _m.Config.Weapons[1]));
        }

        // C06 Nín Thở ---------------------------------------------------------------------------------------------------

        [Test]
        public void C06_WhoSitsStillIsForgotten()
        {
            _m = CardKit.Field(WeaponId.Rifle, 0);
            _m.Give(0, CardId.C06);
            // Slow enough to be on its way still.
            int slot = _m.Spawn(_m.S(0).Position + Vector3.forward * 14f, chaseSpeed: 1f, yaw: 180f);
            _m.Seconds(1.5f);
            Assert.AreEqual((ZombieMode.Chase, 0), (_m.Z(slot).Mode, _m.Z(slot).TargetSurvivorId));
            _m.Hold(0, CommandButtons.Crouch);
            _m.Seconds(1.9f);
            Assert.IsFalse(_m.Hand(0).Hidden);
            _m.Seconds(0.5f);
            Assert.IsTrue(_m.Hand(0).Hidden && CardRules.IsActiveNow(_m.Sim, 0, CardId.C06));
            Assert.AreEqual(-1, _m.Z(slot).TargetSurvivorId);
            _m.Seconds(3f);
            Assert.AreEqual(-1, _m.Z(slot).TargetSurvivorId, "And not seen again.");
            _m.Release(0);
            _m.Seconds(2f);
            Assert.IsFalse(_m.Hand(0).Hidden);
        }

        [Test]
        public void C06_Price_ThereIsNoWhistleAnyMore()
        {
            _m.Give(0, CardId.C06);
            _m.Hold(0, CommandButtons.Whistle);
            _m.Seconds(4f);
            Assert.AreEqual((0, 1), (_m.Count(GameplayEventType.WhistleBlown), _m.Rejections(RejectReason.HoldsBreath)));
            Assert.AreEqual((0f, 0), (_m.Hand(0).WhistleCooldownLeft, Noises(NoiseKind.Voice).Length));
            _m.Release(0);
            _m.Hold(0, CommandButtons.Whistle);
            _m.Ticks(1);
            Assert.AreEqual(2, _m.Rejections(RejectReason.HoldsBreath));
        }

        [Test]
        public void C06_Limit_OneThatStandsCloseIsNotFooled()
        {
            _m.Give(0, CardId.C06);
            _m.Hold(0, CommandButtons.Crouch);
            _m.Seconds(2.1f);
            Vector3 here = _m.S(0).Position;
            Assert.IsTrue(CardRules.IsHiddenFrom(_m.Sim, 0, here + Vector3.right * 4.1f));
            Assert.IsFalse(CardRules.IsHiddenFrom(_m.Sim, 0, here + Vector3.right * 3.9f));

            _m = CardKit.Field(WeaponId.Rifle, 0);
            _m.Give(0, CardId.C06);
            _m.Hold(0, CommandButtons.Crouch);
            _m.Seconds(2.5f);
            int slot = _m.Spawn(_m.S(0).Position + Vector3.forward * 3f, yaw: 180f);
            _m.Seconds(1f);
            Assert.AreEqual(0, _m.Z(slot).TargetSurvivorId);
        }

        [Test]
        public void C06_WhoWasThrownCanHoldHisBreathAgain()
        {
            _m.Give(0, CardId.C06);
            _m.Hold(0, CommandButtons.Crouch);
            var push = new PushSystem(_m.Sim.Context);
            // Counting down in steps of a tick seldom ends at exactly nothing, so throws of many lengths.
            for (int i = 0; i < 12; i++)
            {
                _m.Place(0, Vector3.zero);
                _m.Seconds(2.2f);
                Assert.IsTrue(_m.Hand(0).Hidden, "Before throw " + i);
                Assert.IsTrue(push.Apply(0, Vector3.right * 10f, 0.2f + i * 0.0217f));
                _m.Ticks(2);
                Assert.IsFalse(_m.Hand(0).Hidden, "Nobody sits still in the air.");
                _m.Seconds(1f);
                Assert.AreEqual(0f, _m.S(0).PushLeft, "What is over leaves nothing behind.");
            }
        }

        [TestCase(CommandButtons.Fire)]
        [TestCase(CommandButtons.Shove)]
        [TestCase(CommandButtons.None)]
        public void C06_Limit_AnythingButSittingStillGivesHimAway(CommandButtons button)
        {
            _m.Give(0, CardId.C06);
            _m.Hold(0, CommandButtons.Crouch);
            _m.Seconds(2.1f);
            Assert.IsTrue(_m.Hand(0).Hidden);
            _m.Hold(0, CommandButtons.Crouch | button);
            if (button == CommandButtons.None) _m.Brains[0].Command.Move = Vector2.up;
            _m.Ticks(3);
            Assert.IsFalse(_m.Hand(0).Hidden);
            _m.Hold(0, CommandButtons.Crouch);
            _m.Brains[0].Command.Move = Vector2.zero;
            _m.Seconds(1.9f);
            Assert.IsFalse(_m.Hand(0).Hidden, "It starts from the beginning.");
            _m.Seconds(0.3f);
            Assert.IsTrue(_m.Hand(0).Hidden);
            _m.Hold(1, CommandButtons.Crouch);
            _m.Seconds(3f);
            Assert.IsFalse(_m.Hand(1).Hidden, "Without the card it is only sitting.");
        }
    }
}
