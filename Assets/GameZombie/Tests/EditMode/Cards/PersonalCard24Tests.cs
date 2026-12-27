using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GameZombie.Tests
{
    /// <summary>C09, C10, C11 and C16: what each card does, what it costs, the limit it never passes, and what bots do with it.</summary>
    public class PersonalCard24Tests
    {
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = CardKit.Calm();

        private ref SurvivorState Body(int id) => ref _m.Sim.Context.Survivors[id];

        private DamageResult Strike(int id, int amount, DamageSource source = DamageSource.Zombie) =>
            _m.Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = source, SourceId = 3, Amount = amount, Direction = Vector3.back });

        [Test]
        public void TheFourAreOffUntilTheMatchSwitchesThemOn()
        {
            var cards = new CardConfig();
            foreach (CardId card in new[] { CardId.C09, CardId.C10, CardId.C11, CardId.C16 })
            {
                Assert.IsFalse(cards.Find(card).enabled || cards.Find(card).team, card.ToString());
                Assert.IsFalse(CardRules.IsActiveNow(_m.Sim, 0, card), card + ": nobody owns it.");
            }
        }

        // C09 Đỡ Hộ -----------------------------------------------------------------------------------------------------

        [Test]
        public void C09_HalfOfTheBlowGoesToTheOwnerAndHeCanShoveAtOnce()
        {
            _m.Give(0, CardId.C09);
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.C09), "Exactly five metres.");
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            _m.Release(0);
            Assert.Greater(_m.S(0).ShoveCooldown, 0.5f);
            Assert.AreEqual(DamageResult.Applied, Strike(1, 15));
            Assert.AreEqual((93, 92), (_m.S(0).Health, _m.S(1).Health), "The odd point stays with the one who was hit.");
            Assert.AreEqual(0f, _m.S(0).ShoveCooldown);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual((2, 0), (_m.Count(GameplayEventType.Shoved), _m.Rejections(RejectReason.Busy)));
            GameplayEvent covered = _m.Last(GameplayEventType.HitBlocked);
            Assert.AreEqual((1, 3, 7, 1, 0), (covered.ActorId, covered.TargetId, covered.Amount, (int)covered.Param, (int)covered.Param2));
            Assert.AreEqual(2, _m.Count(GameplayEventType.SurvivorDamaged), "Both feel it.");
            Assert.Less(Vector3.Distance(Vector3.left, _m.Log.Last(e => e.Type == GameplayEventType.SurvivorDamaged && e.TargetId == 0).Direction), 0.01f, "It comes from where the other one stands.");
        }

        [Test]
        public void C09_OnlyForTheNearestOneOnHisFeetWithinFiveMetres()
        {
            _m.Place(1, _m.S(0).Position + Vector3.right * 3f);
            _m.Place(2, _m.S(0).Position + Vector3.left * 4f);
            _m.Give(0, CardId.C09);
            Strike(2, 10);
            Assert.AreEqual((100, 90), (_m.S(0).Health, _m.S(2).Health), "Somebody else is nearer.");
            Body(1).Life = LifeState.Downed;
            Body(1).Health = 0;
            Body(1).BleedoutLeft = 30f;
            Strike(2, 10);
            Assert.AreEqual((95, 85), (_m.S(0).Health, _m.S(2).Health));
            Strike(1, 10);
            Assert.AreEqual(95, _m.S(0).Health, "Who lies on the ground loses time, not health.");
            _m.Place(2, _m.S(0).Position + Vector3.left * 5.1f);
            Strike(2, 10);
            Assert.AreEqual((95, 75), (_m.S(0).Health, _m.S(2).Health), "Too far.");
            Strike(0, 10);
            Assert.AreEqual(85, _m.S(0).Health, "His own blows are his own.");
        }

        [Test]
        public void C09_Price_HeCanGoDownFromIt()
        {
            _m.Give(0, CardId.C09);
            Body(0).Health = 7;
            Assert.AreEqual(DamageResult.Applied, Strike(1, 15));
            Assert.AreEqual((LifeState.Downed, 92), (_m.S(0).Life, _m.S(1).Health));
            Strike(1, 10);
            Assert.AreEqual(82, _m.S(1).Health, "On the ground he covers nobody.");
        }

        [Test]
        public void C09_Limit_ABlowIsSharedOnceAndNeverGetsLarger()
        {
            _m.Place(1, _m.S(0).Position + Vector3.right * 2f);
            _m.Place(2, _m.S(0).Position + Vector3.left * 3f);
            _m.Give(0, CardId.C09);
            _m.Give(1, CardId.C09);
            _m.Give(2, CardId.C09);
            Strike(1, 41);
            Assert.AreEqual((80, 79, 100), (_m.S(0).Health, _m.S(1).Health, _m.S(2).Health), "What he takes over is not taken from him in turn.");
            Strike(0, 40);
            Assert.AreEqual((60, 59, 100), (_m.S(0).Health, _m.S(1).Health, _m.S(2).Health), "Two would help him: the nearer one does.");
        }

        [Test]
        public void C09_NobodyWhoCannotBeHurtMakesABlowVanish()
        {
            _m.Give(0, CardId.C09);
            Body(0).InvulnerableLeft = 1f;
            Strike(1, 20);
            Assert.AreEqual((100, 80), (_m.S(0).Health, _m.S(1).Health));
        }

        [TestCase(DamageSource.BossWave, 10)]
        [TestCase(DamageSource.Debug, 0)]
        public void C09_CountsForEverythingAnEnemyDoes(DamageSource source, int taken)
        {
            _m.Give(0, CardId.C09);
            Strike(1, 20, source);
            Assert.AreEqual((100 - taken, 80 + taken), (_m.S(0).Health, _m.S(1).Health));
        }

        [TestCase(false, 40, true)]
        [TestCase(false, 39, false)]
        [TestCase(true, 5, true)]
        public void C09_ABotThatHasNotMuchLeftLooksAfterItself(bool human, int health, bool covers)
        {
            _m.Humans(human ? 0 : 5);
            _m.Give(0, CardId.C09);
            Body(0).Health = health;
            Assert.AreEqual(covers, CardRules.IsActiveNow(_m.Sim, 0, CardId.C09));
            Strike(1, 4);
            Assert.AreEqual((covers ? health - 2 : health, covers ? 98 : 96), (_m.S(0).Health, _m.S(1).Health));
        }

        // C10 Máu Nóng --------------------------------------------------------------------------------------------------

        /// <summary>What is left of five rounds after one shot at a zombie five metres behind him.</summary>
        private int RoundsLeft(WeaponId weapon, int health, bool atHead, bool pistol = false, bool card = true)
        {
            _m = CardKit.Calm(weapon);
            if (card) _m.Give(0, CardId.C10);
            foreach (WeaponConfig w in _m.Config.Weapons) w.spreadStand = w.spreadMove = w.spreadAds = w.spreadAir = w.spreadBloomPerShot = 0f;
            Vector3 feet = _m.S(0).Position + Vector3.back * 5f;
            _m.Horde.Add(feet);
            Vector3 aim = feet + Vector3.up * (atHead ? 1.64f : 1f) - SurvivorGeometry.EyePosition(_m.S(0), _m.Config.Survivor);
            _m.Brains[0].Command.Yaw = 180f;
            _m.Brains[0].Command.Pitch = -Mathf.Asin(aim.normalized.y) * Mathf.Rad2Deg;
            ref SurvivorState s = ref Body(0);
            s.Health = health;
            s.Primary.Magazine = s.Pistol.Magazine = 5;
            if (pistol) s.Active = WeaponSlot.Pistol;
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            Assert.AreEqual(1, _m.S(0).Stats.ShotsFired);
            return pistol ? _m.S(0).Pistol.Magazine : _m.S(0).Primary.Magazine;
        }

        [Test]
        public void C10_BelowThirtyAHeadShotCostsNoRound([Values(WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Smg)] WeaponId weapon)
        {
            Assert.AreEqual(5, RoundsLeft(weapon, 29, atHead: true));
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.C10));
            Assert.AreEqual(4, RoundsLeft(weapon, 29, atHead: false), "The body.");
            Assert.AreEqual(4, RoundsLeft(weapon, 30, atHead: true), "Not hurt enough.");
            Assert.IsFalse(CardRules.IsActiveNow(_m.Sim, 0, CardId.C10));
            Assert.AreEqual(4, RoundsLeft(weapon, 29, atHead: true, card: false));
        }

        [Test]
        public void C10_Limit_APistolGainsNothingAndAFewPelletsAreNoHeadShot()
        {
            Assert.AreEqual(4, RoundsLeft(WeaponId.Rifle, 29, atHead: true, pistol: true));
            _m = CardKit.Calm(WeaponId.Shotgun);
            _m.Give(0, CardId.C10);
            Body(0).Health = 20;
            WeaponConfig shotgun = _m.Config.Weapons[(int)WeaponId.Shotgun], rifle = _m.Config.Weapons[(int)WeaponId.Rifle];
            Assert.AreEqual((false, true), (CardRules.KeepsRound(_m.Sim, 0, shotgun, 3), CardRules.KeepsRound(_m.Sim, 0, shotgun, 4)));
            Assert.AreEqual((false, true), (CardRules.KeepsRound(_m.Sim, 0, rifle, 0), CardRules.KeepsRound(_m.Sim, 0, rifle, 1)));
        }

        /// <summary>The helmet stops it, so it was no hit in the head.</summary>
        [Test]
        public void C10_Limit_AHelmetIsNoHead()
        {
            _m = SpecialKit.Match(m => m.Config.Weapons[(int)WeaponId.Rifle].spreadStand = 0f, 0);
            _m.Give(0, CardId.C10);
            Body(0).Health = 10;
            int slot = _m.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 6f));
            Vector3 aim = _m.Z(slot).Position + Vector3.up * 1.64f - SurvivorGeometry.EyePosition(_m.S(0), _m.Config.Survivor);
            _m.LookAt(0, _m.Z(slot).Position);
            _m.Brains[0].Command.Pitch = -Mathf.Asin(aim.normalized.y) * Mathf.Rad2Deg;
            int before = _m.S(0).Primary.Magazine;
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            Assert.AreEqual((1, 0), (_m.Count(GameplayEventType.SpecialPartHit), _m.Count(GameplayEventType.ZombieHit)));
            Assert.AreEqual(before - 1, _m.S(0).Primary.Magazine);
        }

        [Test]
        public void C10_Price_NothingHealsHimAboveSixty()
        {
            _m.Give(0, CardId.C10);
            Body(0).Health = 20;
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(3.1f);
            Assert.AreEqual((60, 0), (_m.S(0).Health, _m.S(0).Medkits));
            _m.Release(0);
            Body(0).Medkits = 1;
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(3.1f);
            Assert.AreEqual((60, 1), (_m.S(0).Health, _m.S(0).Medkits), "Nothing to heal.");
            Assert.AreEqual(1, _m.Rejections(RejectReason.HealthFull));
            Assert.IsFalse(InteractionRules.CanTreat(_m.Sim, 1, 0, out _), "Nor by somebody else.");
            _m.Release(0);
            _m.Give(1, CardId.D1);
            _m.Place(1, _m.S(0).Position + Vector3.right * 2f);
            Body(0).Health = 50;
            Body(1).Health = 50;
            _m.Hold(1, CommandButtons.UseMedkit);
            _m.Seconds(3.1f);
            Assert.AreEqual((60, 90), (_m.S(0).Health, _m.S(1).Health), "Nor by a shared medkit.");
            Body(0).Health = 85;
            _m.Ticks(5);
            Assert.AreEqual(85, _m.S(0).Health, "What he has he keeps.");
        }

        [Test]
        public void C10_Price_TheSafeRoomStopsAtSixtyToo()
        {
            var config = new MatchConfig();
            config.Run.safeHealth = config.Run.returnHealth = 80;
            RunCarry carry = RunCarry.Begin(7);
            carry.Team = RunCarryTests.Fresh();
            for (int id = 0; id < 4; id++) (carry.Team[id].Health, carry.Team[id].Cards) = (10, id % 2 == 0 ? CardKit.Bit(CardId.C10) : 0u);
            carry.Team[2].Dead = carry.Team[3].Dead = true;
            RunRules.Rest(carry, config);
            Assert.AreEqual((60, 80, 60, 80), (carry.Team[0].Health, carry.Team[1].Health, carry.Team[2].Health, carry.Team[3].Health));
        }

        // C11 Chưa Xong Đâu ---------------------------------------------------------------------------------------------

        private void KillOne(int by)
        {
            int slot = _m.Horde.Add(new Vector3(0f, 0f, -20f));
            Assert.AreEqual(DamageResult.Killed, _m.Sim.Damage.DamageZombie(new ZombieHandle((ushort)slot, _m.Horde.Get(slot).Generation),
                new DamageInfo { Source = DamageSource.Survivor, SourceId = by, Amount = 1000, Zone = HitZone.Body, Weapon = WeaponId.Rifle }));
        }

        [Test]
        public void C11_OnTheGroundHeKeepsHisGunAndEveryKillBuysTime()
        {
            _m.Give(0, CardId.C11);
            _m.Down(0);
            _m.Down(2);
            Assert.AreEqual((WeaponSlot.Primary, WeaponSlot.Pistol), (_m.S(0).Active, _m.S(2).Active));
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.C11));
            Body(0).BleedoutLeft = Body(2).BleedoutLeft = 20f;
            KillOne(0);
            KillOne(0);
            KillOne(2);
            Assert.AreEqual((23f, 20f), (_m.S(0).BleedoutLeft, _m.S(2).BleedoutLeft));
            Assert.AreEqual((2, 1), (_m.S(0).Stats.KillsWhileDowned, _m.S(2).Stats.KillsWhileDowned));

            int before = _m.S(0).Primary.Magazine;
            _m.Hold(0, CommandButtons.Fire);
            _m.Seconds(0.5f);
            _m.Release(0);
            Assert.Less(_m.S(0).Primary.Magazine, before);
            foreach (WeaponSlot slot in new[] { WeaponSlot.Pistol, WeaponSlot.Primary })
            {
                _m.Brains[0].Command.SelectWeapon = slot;
                _m.Seconds(0.8f);
                Assert.AreEqual(slot, _m.S(0).Active);
            }
            Assert.AreEqual(0, _m.Rejections(RejectReason.WrongState));
        }

        [Test]
        public void C11_Limit_NeverMoreThanFortySeconds()
        {
            _m.Give(0, CardId.C11);
            _m.Down(0);
            Body(0).BleedoutLeft = 39.5f;
            KillOne(0);
            Assert.AreEqual(40f, _m.S(0).BleedoutLeft);
            KillOne(0);
            Assert.AreEqual(40f, _m.S(0).BleedoutLeft);
            Assert.AreEqual(0f, _m.S(1).BleedoutLeft, "Nobody on his feet has a clock.");
        }

        [Test]
        public void C11_Limit_AnEmptyGunOrABladeGivesWayToThePistol()
        {
            _m.Give(0, CardId.C11);
            Body(0).Primary.Magazine = Body(0).Primary.Reserve = 0;
            _m.Down(0);
            Assert.AreEqual(WeaponSlot.Pistol, _m.S(0).Active);

            _m.Give(1, CardId.C11);
            Body(1).Primary = new WeaponState { Id = WeaponId.Machete, Magazine = 1 };
            _m.Down(1);
            Assert.AreEqual(WeaponSlot.Pistol, _m.S(1).Active);
            _m.Brains[1].Command.SelectWeapon = WeaponSlot.Primary;
            _m.Seconds(0.5f);
            Assert.AreEqual((WeaponSlot.Pistol, 1), (_m.S(1).Active, _m.Rejections(RejectReason.WrongState)));
        }

        [TestCase(false, false, 4f)]
        [TestCase(true, false, 6f)]
        [TestCase(true, true, 3.75f)]
        [TestCase(false, true, 2.5f)]
        public void C11_Price_HelpTakesHalfAsLongAgain(bool card, bool teamCard, float seconds)
        {
            if (card) _m.Give(1, CardId.C11);
            if (teamCard) _m.Give(0, CardId.D5);
            _m.Down(1);
            _m.Place(0, _m.S(1).Position + Vector3.back);
            _m.HoldInteract(0, InteractKind.Revive, 1);
            _m.Seconds(seconds - 0.1f);
            Assert.AreEqual(LifeState.Downed, _m.S(1).Life);
            _m.Seconds(0.2f);
            Assert.AreEqual((LifeState.Healthy, WeaponSlot.Primary), (_m.S(1).Life, _m.S(1).Active));
            // The card of the one who helps does not count.
            _m = CardKit.Calm();
            _m.Give(0, CardId.C11);
            Assert.AreEqual(4f, CardRules.ReviveSeconds(_m.Sim, 0, 1));
        }

        [Test]
        public void C11_ABotOnTheGroundGoesOnShootingWithItsGun()
        {
            _m = SpecialKit.Match(m => m.Config.Zombie.zombieHealth = 100000, 0, 1);
            _m.Sim.SetBrain(1, null);
            _m.Give(1, CardId.C11);
            _m.Place(1, Vector3.zero);
            _m.Place(0, new Vector3(0f, 0f, -30f));
            _m.Down(1);
            _m.Spawn(new Vector3(0f, 0f, 9f), 0.01f, 180f, SpawnKind.Horde, Vector3.zero);
            _m.Seconds(3f);
            Assert.AreEqual(WeaponSlot.Primary, _m.S(1).Active);
            GameplayEvent[] shots = _m.Log.Where(e => e.Type == GameplayEventType.ShotFired && e.ActorId == 1).ToArray();
            Assert.Greater(shots.Length, 3);
            Assert.IsTrue(shots.All(e => e.Param == (byte)WeaponId.Rifle));
            Body(1).Primary.Magazine = Body(1).Primary.Reserve = 0;
            _m.Seconds(1.5f);
            Assert.AreEqual((LifeState.Downed, WeaponSlot.Pistol), (_m.S(1).Life, _m.S(1).Active), "Nothing left in it.");
        }

        // C16 Đèn Soi ---------------------------------------------------------------------------------------------------

        /// <summary>A special zombie ten metres ahead that comes nearer, and survivor 0 who looks at it.</summary>
        private int Ahead(SpecialKind kind = SpecialKind.Helmet, float distance = 12f, bool card = true, System.Action<MatchFixture> change = null)
        {
            _m = SpecialKit.Match(change, 0);
            if (card) _m.Give(0, CardId.C16);
            _m.LookAt(0, Vector3.forward * 10f);
            return _m.Special(kind, new Vector3(0f, 0f, distance), 180f, Vector3.zero);
        }

        private float Lit(int slot) => _m.RealHorde.Mind(slot).LitLeft;

        [Test]
        public void C16_ALampThatStaysOnItSlowsItDown()
        {
            float Walked(bool card)
            {
                int slot = Ahead(card: card);
                _m.Hold(0, CommandButtons.Aim);
                _m.Seconds(1.4f);
                Assert.AreEqual((0f, 0f), (Lit(slot), _m.Hand(0).LampLeft));
                _m.Seconds(0.2f);
                Assert.AreEqual(card, Lit(slot) > 2.8f);
                Assert.AreEqual(card, _m.Hand(0).LampLeft > 2.8f);
                Vector3 from = _m.Z(slot).Position;
                _m.Seconds(0.5f);
                return HordeData.FlatDistance(from, _m.Z(slot).Position);
            }
            float free = Walked(false), slowed = Walked(true);
            Assert.Greater(free, 0.3f);
            Assert.AreEqual(0.6f, slowed / free, 0.05f);
            _m.Release(0);
            _m.Seconds(3f);
            Assert.AreEqual(0f, _m.Hand(0).LampLeft, "Three seconds, not for ever.");
        }

        [Test]
        public void C16_Limit_OnlyASpecialZombieInPlainSight()
        {
            int slot = Ahead();
            _m.Seconds(2f);
            Assert.AreEqual(0f, Lit(slot), "The lamp is not lit.");

            slot = Ahead();
            _m.LookAt(0, new Vector3(3f, 0f, 10f));
            _m.Hold(0, CommandButtons.Aim);
            _m.Seconds(2f);
            Assert.AreEqual(0f, Lit(slot), "Beside the beam.");

            slot = Ahead(change: m => m.World.Walls.Add(new Bounds(new Vector3(0f, 2f, 6f), new Vector3(10f, 4f, 1f))));
            _m.Hold(0, CommandButtons.Aim);
            _m.Seconds(2f);
            Assert.AreEqual(0f, Lit(slot), "Behind a wall.");

            slot = Ahead(SpecialKind.Mannequin);
            _m.Hold(0, CommandButtons.Aim);
            _m.Seconds(1f);
            Assert.AreEqual((SpecialPhase.Dormant, 0f), (_m.Sp(slot).Phase, _m.Hand(0).LampLeft));

            _m = SpecialKit.Match(null, 0);
            _m.Give(0, CardId.C16);
            slot = _m.Spawn(new Vector3(0f, 0f, 14f), 1f, 180f, SpawnKind.Group, Vector3.zero);
            _m.LookAt(0, Vector3.forward * 10f);
            _m.Hold(0, CommandButtons.Aim);
            _m.Seconds(2f);
            Assert.AreEqual((0f, 0f), (Lit(slot), _m.Hand(0).LampLeft), "An ordinary one does not mind.");
        }

        /// <summary>A light that slips off for a moment loses that moment and not everything.</summary>
        [Test]
        public void C16_ALittleShakeDoesNotStartItOver()
        {
            int slot = Ahead();
            _m.Hold(0, CommandButtons.Aim);
            _m.Seconds(1f);
            _m.LookAt(0, new Vector3(5f, 0f, 10f));
            _m.Seconds(0.2f);
            _m.LookAt(0, Vector3.forward * 10f);
            _m.Seconds(0.6f);
            Assert.AreEqual(0f, Lit(slot));
            _m.Seconds(0.3f);
            Assert.Greater(Lit(slot), 0f);
        }

        [TestCase(false, false)]
        [TestCase(true, true)]
        public void C16_Price_TheySeeALampFromFortyMetres(bool aiming, bool seen)
        {
            _m = SpecialKit.Match(null, 0);
            _m.Give(0, CardId.C16);
            _m.LookAt(0, Vector3.forward * 10f);
            int near = _m.Spawn(new Vector3(0f, 0f, 38f), yaw: 180f), far = _m.Spawn(new Vector3(2f, 0f, 43f), yaw: 180f);
            if (aiming) _m.Hold(0, CommandButtons.Aim);
            _m.Seconds(1f);
            Assert.AreEqual((seen ? 0 : -1, -1), (_m.Z(near).TargetSurvivorId, _m.Z(far).TargetSurvivorId));
        }

        [Test]
        public void C16_WithALampThatIsLitNobodyHides()
        {
            _m.Give(0, CardId.C06, CardId.C16);
            _m.Hold(0, CommandButtons.Crouch);
            _m.Seconds(3f);
            Assert.IsTrue(_m.Hand(0).Hidden);
            _m.Hold(0, CommandButtons.Crouch | CommandButtons.Aim);
            _m.Seconds(3f);
            Assert.IsFalse(_m.Hand(0).Hidden);
        }

        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void C16_ABotLightsWhatAPlayerHasMarked(bool card, bool marked)
        {
            _m = SpecialKit.Match(m =>
            {
                // Nobody shoots, so nothing but the lamp makes anybody aim.
                m.Config.Bot.botFireRangeRifle = 1f;
                m.Config.Specials.Helmet.health = 100000;
            }, 0, 1);
            _m.Sim.SetBrain(1, null);
            if (card) _m.Give(1, CardId.C16);
            _m.Place(0, Vector3.zero);
            _m.Place(1, new Vector3(2f, 0f, 0f));
            int slot = _m.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 18f));
            _m.LookAt(0, _m.Z(slot).Position);
            if (marked)
            {
                _m.Hold(0, CommandButtons.Mark);
                _m.Ticks(1);
                _m.Release(0);
                Assert.AreEqual(1, _m.Count(GameplayEventType.MarkPlaced));
            }
            _m.Seconds(3f);
            Assert.AreEqual(card && marked, Lit(slot) > 0f);
            Assert.AreEqual(0, _m.Log.Count(e => e.Type == GameplayEventType.ShotFired && e.ActorId == 1));
        }

        // All together ---------------------------------------------------------------------------------------------------

        [Test]
        public void NoneOfThemBreaksTheCommonLimits()
        {
            CardId[] all = { CardId.C08, CardId.C14, CardId.C15, CardId.D5, CardId.C09, CardId.C10, CardId.C11, CardId.C16 };
            _m.Place(1, _m.S(0).Position + Vector3.back);
            _m.Down(5);
            Body(0).Primary.Magazine = 1;
            Body(0).Health = 10;
            Body(0).ActionTargetId = 5;
            for (int set = 0; set < 1 << all.Length; set++)
            {
                uint owned = 0u;
                for (int i = 0; i < all.Length; i++) if ((set >> i & 1) != 0) owned |= CardKit.Bit(all[i]);
                _m.Sim.Context.Cards.HandOf(0).Owned = _m.Sim.Context.Cards.HandOf(5).Owned = owned;
                Assert.GreaterOrEqual(CardRules.HoldSeconds(_m.Sim, 0, HoldAction.Revive), 2f);
                Assert.GreaterOrEqual(CardRules.ReloadScale(_m.Sim, 0, out _), 0.5f);
                Assert.GreaterOrEqual(CardRules.ShoveCooldown(_m.Sim, 0), 0.6f);
                Assert.That(CardRules.MostHealth(_m.Sim, 0), Is.InRange(60, 100));
            }
        }

        [Test]
        public void TheFourAllocateNothing()
        {
            _m = SpecialKit.Match(null, 0, 1);
            _m.Give(0, CardId.C09, CardId.C10, CardId.C11, CardId.C16);
            _m.Give(1, CardId.C09, CardId.C16);
            _m.Place(1, _m.S(0).Position + Vector3.right * 2f);
            _m.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 12f));
            _m.LookAt(0, Vector3.forward * 10f);
            _m.Hold(0, CommandButtons.Aim);
            _m.Seconds(1f);
            void Work()
            {
                for (int i = 0; i < 60; i++)
                {
                    _m.Sim.Tick();
                    Body(0).Health = Body(1).Health = 100;
                    Strike(1, 2);
                }
            }
            Work();
            Assert.That(Work, Is.Not.AllocatingGCMemory());
        }
    }
}
