using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RT-04. For every card: what it does, what it costs, and the limit it never passes.</summary>
    public class CardRuleTests
    {
        private MatchFixture _m;
        [SetUp] public void SetUp() => _m = CardKit.Calm();

        private DamageResult Strike(int id, float fromYaw, int amount = 10) => _m.Sim.Damage.DamageSurvivor(id, new DamageInfo
        {
            Source = DamageSource.Zombie, SourceId = 3, Amount = amount, Direction = -SurvivorGeometry.Forward(_m.S(id).Yaw + fromYaw, 0f)
        });

        // C07 Lung Tựa Lưng ----------------------------------------------------------------------------------------------

        [Test]
        public void C07_ATeammateAtTheBackStopsOneBlowFromBehind()
        {
            _m.Give(0, CardId.C07);
            _m.Place(1, _m.S(0).Position + Vector3.back * 1.5f);
            _m.Ticks(1);
            Assert.AreEqual(1, CardRules.BlockerBehind(_m.Sim, 0));
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.C07));
            Assert.AreEqual(DamageResult.Ignored, Strike(0, 180f));
            _m.Ticks(1);
            Assert.AreEqual(100, _m.S(0).Health);
            GameplayEvent blocked = _m.Last(GameplayEventType.HitBlocked);
            Assert.AreEqual((0, 3, 10), (blocked.ActorId, blocked.TargetId, blocked.Amount));
            Assert.AreEqual(0, _m.Count(GameplayEventType.SurvivorDamaged));
        }

        [Test]
        public void C07_Price_NothingAloneFromTheFrontOrWithoutTheCard()
        {
            _m.Give(0, CardId.C07);
            Strike(0, 180f);
            Assert.AreEqual(90, _m.S(0).Health, "Alone.");
            Assert.IsFalse(CardRules.IsActiveNow(_m.Sim, 0, CardId.C07));
            _m.Place(1, _m.S(0).Position + Vector3.back * 1.5f);
            Strike(0, 0f);
            Assert.AreEqual(80, _m.S(0).Health, "From the front.");
            _m.Place(1, _m.S(0).Position + Vector3.forward * 1.5f);
            Strike(0, 180f);
            Assert.AreEqual(70, _m.S(0).Health, "The teammate stands in front.");
            _m.Place(1, _m.S(0).Position + Vector3.back * 2.1f);
            Strike(0, 180f);
            Assert.AreEqual(60, _m.S(0).Health, "Too far.");
            _m.Place(1, _m.S(0).Position + Vector3.back * 1.5f);
            _m.Down(1);
            Strike(0, 180f);
            Assert.AreEqual(50, _m.S(0).Health, "A downed one covers nobody.");
            _m.Place(3, _m.S(2).Position + Vector3.back);
            Strike(2, 180f);
            Assert.AreEqual(90, _m.S(2).Health, "The card belongs to survivor 0.");
        }

        [Test]
        public void C07_Limit_OneBlowInSixSeconds()
        {
            _m.Give(0, CardId.C07);
            _m.Place(1, _m.S(0).Position + Vector3.back * 1.5f);
            _m.Ticks(1);
            Strike(0, 180f);
            Strike(0, 180f);
            Assert.AreEqual(90, _m.S(0).Health);
            Assert.IsFalse(CardRules.IsActiveNow(_m.Sim, 0, CardId.C07));
            _m.Seconds(5.9f);
            Strike(0, 180f);
            Assert.AreEqual(80, _m.S(0).Health);
            _m.Seconds(0.2f);
            Strike(0, 180f);
            Assert.AreEqual(80, _m.S(0).Health);
        }

        // C08 Chuyền Băng ------------------------------------------------------------------------------------------------

        private float ReloadSeconds(int id = 0)
        {
            _m.Sim.Context.Survivors[id].Primary.Magazine = 0;
            _m.Hold(id, CommandButtons.Reload);
            int ticks = 0;
            do
            {
                _m.Ticks(1);
                ticks++;
            } while (_m.S(id).Reloading && ticks < 1000);
            _m.Release(id);
            // The step that starts a reload does not count towards it.
            return SimTime.ToSeconds((uint)ticks - 1u);
        }

        [Test]
        public void C08_ReloadingNextToATeammateTakesSixtyPercent()
        {
            Assert.AreEqual(2.2f, ReloadSeconds(), 0.02f);
            _m.Give(0, CardId.C08);
            Assert.AreEqual(2.2f, ReloadSeconds(), 0.02f, "Five metres apart.");
            _m.Place(1, _m.S(0).Position + Vector3.right * 2.9f);
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.C08));
            Assert.AreEqual(2.2f * 0.6f, ReloadSeconds(), 0.02f);
            Assert.AreEqual(2.2f * 0.6f, _m.Last(GameplayEventType.ReloadStarted).Value, 0.001f);
        }

        [Test]
        public void C08_Price_TheTeammateGivesFiveRoundsWhenTheMagazineIsIn()
        {
            _m.Give(0, CardId.C08);
            _m.Place(1, _m.S(0).Position + Vector3.right * 2f);
            _m.Place(2, _m.S(0).Position + Vector3.left * 2.5f);
            _m.Sim.Context.Survivors[0].Primary.Magazine = 0;
            int mine = _m.Reserve(0), theirs = _m.Reserve(1);
            _m.Hold(0, CommandButtons.Reload);
            _m.Seconds(1f);
            Assert.AreEqual(theirs, _m.Reserve(1), "Not before it is in.");
            _m.Brains[0].Command.SelectWeapon = WeaponSlot.Pistol;
            _m.Seconds(1f);
            Assert.AreEqual(theirs, _m.Reserve(1), "A stopped reload is free.");
            _m.Brains[0].Command.SelectWeapon = WeaponSlot.Primary;
            _m.Release(0);
            _m.Seconds(1f);
            ReloadSeconds();
            Assert.AreEqual((theirs - 5, mine - 30), (_m.Reserve(1), _m.Reserve(0)));
            Assert.AreEqual(180, _m.Reserve(2), "Only the nearest one pays.");

            _m.Sim.Context.Survivors[1].Primary.Reserve = 3;
            ReloadSeconds();
            Assert.AreEqual(0, _m.Reserve(1), "Whoever has less gives what is left.");
            Assert.AreEqual(2.2f * 0.6f, ReloadSeconds(), 0.02f);
            Assert.AreEqual((0, 175), (_m.Reserve(1), _m.Reserve(2)), "With nothing to give the next one steps in.");
        }

        [Test]
        public void C08_Price_ShellsArePaidOneByOne()
        {
            _m = CardKit.Calm(WeaponId.Shotgun);
            _m.Give(0, CardId.C08);
            _m.Place(1, _m.S(0).Position + Vector3.right * 2f);
            _m.Sim.Context.Survivors[0].Primary.Magazine = 0;
            int theirs = _m.Reserve(1);
            _m.Hold(0, CommandButtons.Reload);
            _m.Seconds((0.4f + 2f * 0.45f) * 0.6f + 0.05f);
            Assert.AreEqual((2, theirs - 2), (_m.S(0).Primary.Magazine, _m.Reserve(1)));
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            _m.Release(0);
            Assert.IsFalse(_m.S(0).Reloading);
            Assert.AreEqual(theirs - 2, _m.Reserve(1), "Whoever stops after two shells owes two.");

            float seconds = ReloadSeconds();
            Assert.AreEqual((0.4f + 8f * 0.45f) * 0.6f, seconds, 0.05f);
            Assert.AreEqual((8, theirs - 7), (_m.S(0).Primary.Magazine, _m.Reserve(1)), "Five at most for a full magazine.");
        }

        [Test]
        public void C08_Limit_NeverBelowHalfTheTime()
        {
            _m.Give(0, CardId.C08, CardId.D5);
            _m.Place(1, _m.S(0).Position + Vector3.right * 2f);
            _m.Down(5);
            Assert.AreEqual(0.5f, CardRules.ReloadScale(_m.Sim, 0, out int donor));
            Assert.AreEqual(1, donor);
            Assert.AreEqual(1.1f, ReloadSeconds(), 0.02f);
        }

        // C12 Cứ Để Tôi (who the specials go for is tested with them) --------------------------------------------------------

        private int KillAt(int id, Vector3 place, SpecialKind kind)
        {
            int slot = _m.Horde.Add(place);
            if (kind != SpecialKind.None) _m.Horde.MakeSpecial(slot, kind);
            _m.Sim.Damage.DamageZombie(new ZombieHandle((ushort)slot, _m.Horde.Get(slot).Generation),
                new DamageInfo { Source = DamageSource.Survivor, SourceId = id, Amount = 1000 });
            return slot;
        }

        private PickupState[] Drops() => Enumerable.Range(0, _m.Sim.PickupCount).Select(i => _m.Sim.Pickup(i))
            .Where(p => p.Kind == PickupKind.AmmoHalf && p.Available).ToArray();

        private void WithDropSlots() => _m = CardKit.Calm(change: f => f.Level.Pickups = f.Level.Pickups.Concat(
            Enumerable.Range(2, LevelData.DropSlots).Select(i => new PickupState { Id = i, Kind = PickupKind.AmmoHalf })).ToArray());

        [Test]
        public void C12_ASpecialZombieLeavesHalfABox()
        {
            WithDropSlots();
            _m.Give(0, CardId.C12);
            var place = new Vector3(3f, 0f, 9f);
            KillAt(0, place, SpecialKind.None);
            KillAt(1, place, SpecialKind.Helmet);
            Assert.IsEmpty(Drops(), "Neither for an ordinary one nor for somebody without the card.");
            KillAt(0, place, SpecialKind.Helmet);
            PickupState drop = Drops().Single();
            Assert.AreEqual(place, drop.Position);

            _m.Sim.Context.Survivors[0].Primary.Reserve = 0;
            _m.Place(0, place);
            _m.HoldInteract(0, InteractKind.Pickup, drop.Id);
            _m.Ticks(1);
            Assert.AreEqual(45, _m.Reserve(0));
            Assert.IsEmpty(Drops());
        }

        [Test]
        public void C12_Limit_FourPlacesAndTheOldestMoves()
        {
            WithDropSlots();
            _m.Give(0, CardId.C12);
            for (int i = 0; i < 5; i++)
            {
                _m.Ticks(1);
                KillAt(0, new Vector3(i, 0f, 9f), SpecialKind.Helmet);
            }
            CollectionAssert.AreEquivalent(new[] { 1f, 2f, 3f, 4f }, Drops().Select(p => p.Position.x));

            // A level without places for them gets none.
            _m = CardKit.Calm();
            _m.Give(0, CardId.C12);
            KillAt(0, Vector3.zero, SpecialKind.Helmet);
            Assert.IsEmpty(Drops());
        }

        // C13 Thợ Khóa ---------------------------------------------------------------------------------------------------

        [Test]
        public void C13_SwitchesNeedHalfASecond()
        {
            _m.Give(0, CardId.C13);
            _m.Place(0, _m.Level.Gates[0].SwitchPosition + new Vector3(0f, -1.2f, -1f));
            _m.HoldInteract(0, InteractKind.OpenGate, 0);
            _m.Seconds(0.45f);
            Assert.AreEqual(GateMode.Closed, _m.Sim.Gate(0).Mode);
            _m.Seconds(0.1f);
            Assert.AreEqual(GateMode.Opening, _m.Sim.Gate(0).Mode);
            _m.Release(0);

            _m.Place(0, _m.Level.RadioPosition + new Vector3(0f, -1f, -1f));
            _m.HoldInteract(0, InteractKind.CallRescue, 0);
            _m.Seconds(0.55f);
            Assert.AreEqual(MatchPhase.Holdout, _m.Sim.Match.Phase);

            // Without the card it takes its time.
            _m.Place(1, _m.Level.Gates[1].SwitchPosition + new Vector3(0f, -1.2f, -1f));
            _m.HoldInteract(1, InteractKind.OpenGate, 1);
            _m.Seconds(1.4f);
            Assert.AreEqual(GateMode.Closed, _m.Sim.Gate(1).Mode);
        }

        [Test]
        public void C13_Price_EveryPressIsHeardTwentyMetresAway()
        {
            _m.Give(0, CardId.C13);
            foreach (int id in new[] { 0, 1 }) _m.Place(id, _m.Level.Gates[id].SwitchPosition + new Vector3(0f, -1.2f, -1f));
            _m.Seconds(1f);
            _m.Horde.Heard.Clear();
            _m.HoldInteract(1, InteractKind.OpenGate, 1);
            _m.Ticks(3);
            Assert.IsEmpty(_m.Horde.Heard, "Quiet without the card.");
            for (int press = 0; press < 2; press++)
            {
                _m.HoldInteract(0, InteractKind.OpenGate, 0);
                _m.Ticks(3);
                _m.Release(0);
            }
            Assert.AreEqual(2, _m.Horde.Heard.Count);
            foreach (NoiseEvent noise in _m.Horde.Heard)
                Assert.AreEqual((NoiseKind.Gate, 20f, 0, _m.S(0).Position), (noise.Kind, noise.Radius, noise.SourceSurvivorId, noise.Position));
        }

        [Test]
        public void C13_Limit_NothingElseGetsFaster()
        {
            foreach (HoldAction action in new[] { HoldAction.Revive, HoldAction.HealSelf, HoldAction.HealOther })
            {
                float before = CardRules.HoldSeconds(_m.Sim, 0, action);
                _m.Give(0, CardId.C13);
                Assert.AreEqual(before, CardRules.HoldSeconds(_m.Sim, 0, action));
            }
            _m.Config.Rescue.gateHoldSeconds = 0.2f;
            Assert.AreEqual(0.2f, CardRules.HoldSeconds(_m.Sim, 0, HoldAction.OpenGate), "And never slower.");
        }

        // C14 Năm Viên Cuối ----------------------------------------------------------------------------------------------

        private int DamageOfOneShot(WeaponId weapon, int magazine, bool atHead = false)
        {
            _m = CardKit.Calm(weapon);
            _m.Give(0, CardId.C14);
            WeaponConfig w = _m.Config.Weapons[(int)weapon];
            w.spreadStand = w.spreadMove = w.spreadAds = w.spreadAir = w.spreadBloomPerShot = 0f;
            Vector3 feet = _m.S(0).Position + Vector3.back * 5f;
            int slot = _m.Horde.Add(feet);
            Vector3 aim = feet + Vector3.up * (atHead ? 1.64f : 1f) - SurvivorGeometry.EyePosition(_m.S(0), _m.Config.Survivor);
            _m.Brains[0].Command.Yaw = 180f;
            _m.Brains[0].Command.Pitch = -Mathf.Asin(aim.normalized.y) * Mathf.Rad2Deg;
            _m.Sim.Context.Survivors[0].Primary.Magazine = magazine;
            _m.Hold(0, CommandButtons.Fire);
            _m.Ticks(1);
            GameplayEvent[] hits = _m.Log.Where(e => (e.Type == GameplayEventType.ZombieHit || e.Type == GameplayEventType.ZombieKilled) && e.TargetId == slot).ToArray();
            Assert.IsTrue(hits.All(e => e.Param == (byte)(atHead ? HitZone.Head : HitZone.Body)));
            Assert.AreEqual(atHead ? _m.S(0).Stats.Kills : 0, _m.S(0).Stats.Headshots, "It is still no head shot.");
            return hits[0].Amount;
        }

        [Test]
        public void C14_TheLastRoundsHitTheBodyLikeAHead()
        {
            Assert.AreEqual(34, DamageOfOneShot(WeaponId.Rifle, 6));
            Assert.AreEqual(102, DamageOfOneShot(WeaponId.Rifle, 5));
            Assert.AreEqual(102, DamageOfOneShot(WeaponId.Rifle, 1));
            Assert.AreEqual(18, DamageOfOneShot(WeaponId.Shotgun, 3));
            Assert.AreEqual(27, DamageOfOneShot(WeaponId.Shotgun, 2));
        }

        [Test]
        public void C14_Price_OnlyAnEmptyMagazineCanBeChanged()
        {
            _m.Give(0, CardId.C14);
            _m.Sim.Context.Survivors[0].Primary.Magazine = 1;
            _m.Hold(0, CommandButtons.Reload);
            _m.Ticks(2);
            Assert.IsFalse(_m.S(0).Reloading);
            Assert.AreEqual(1, _m.Rejections(RejectReason.WrongState));
            Assert.IsFalse(CardRules.MayReload(_m.Sim, 0));
            _m.Release(0);
            _m.Sim.Context.Survivors[0].Primary.Magazine = 0;
            Assert.IsTrue(CardRules.MayReload(_m.Sim, 0));
            _m.Hold(0, CommandButtons.Reload);
            _m.Seconds(2.3f);
            Assert.AreEqual(30, _m.S(0).Primary.Magazine);

            // A shotgun goes on shell by shell until it is full.
            _m = CardKit.Calm(WeaponId.Shotgun);
            _m.Give(0, CardId.C14);
            ReloadSeconds();
            Assert.AreEqual(8, _m.S(0).Primary.Magazine);
        }

        [Test]
        public void C14_Limit_AHeadHitStaysOneHeadHit()
        {
            Assert.AreEqual(102, DamageOfOneShot(WeaponId.Rifle, 6, atHead: true));
            Assert.AreEqual(102, DamageOfOneShot(WeaponId.Rifle, 5, atHead: true));
            foreach (WeaponConfig weapon in _m.Config.Weapons)
            foreach (HitZone zone in new[] { HitZone.Body, HitZone.Head, HitZone.Part })
            foreach (bool last in new[] { false, true })
                Assert.LessOrEqual(WeaponSystem.PelletDamage(weapon, zone, 1f, 1f, CardRules.DamageScale(_m.Config.Cards, weapon, zone, last, false)),
                    weapon.damage * weapon.headMultiplier + 0.5f);
            Assert.AreEqual(1f, CardRules.DamageScale(_m.Config.Cards, _m.Config.Weapons[1], HitZone.Part, true, false), "Something it carries is no body.");
        }

        [Test]
        public void C14_ThePistolGainsNothingAndPaysNothing()
        {
            _m.Give(0, CardId.C14);
            ref SurvivorState s = ref _m.Sim.Context.Survivors[0];
            s.Primary.Magazine = s.Pistol.Magazine = 3;
            Assert.IsTrue(CardRules.BodyCountsAsHead(_m.Sim, 0));
            s.Active = WeaponSlot.Pistol;
            Assert.IsFalse(CardRules.BodyCountsAsHead(_m.Sim, 0));
            _m.Hold(0, CommandButtons.Reload);
            _m.Ticks(2);
            Assert.IsTrue(_m.S(0).Reloading);
        }

        [Test]
        public void ABladeHasNoRoundsForTheCardsAboutRounds()
        {
            foreach (WeaponId weapon in new[] { WeaponId.Smg, WeaponId.Machete })
            {
                _m = CardKit.Calm(weapon);
                _m.Give(0, CardId.C08, CardId.C14);
                _m.Place(1, _m.S(0).Position + Vector3.right * 2f);
                // Somebody beside it has rounds to give, whatever the players begin with.
                _m.Sim.Context.Survivors[1].Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 30, Reserve = 90 };
                ref SurvivorState s = ref _m.Sim.Context.Survivors[0];
                s.Primary.Magazine = 1;
                bool gun = weapon != WeaponId.Machete;
                Assert.AreEqual((gun, gun, gun), (CardRules.IsActiveNow(_m.Sim, 0, CardId.C08), CardRules.IsActiveNow(_m.Sim, 0, CardId.C14), CardRules.BodyCountsAsHead(_m.Sim, 0)), weapon.ToString());
                Assert.AreEqual(!gun, CardRules.MayReload(_m.Sim, 0), "The price is no rule for a blade either.");
                s.Active = WeaponSlot.Pistol;
                Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.C08), "The pistol beside it can be reloaded.");
            }
        }

        // C15 Đô-mi-nô ---------------------------------------------------------------------------------------------------

        [Test]
        public void C15_AShoveKnocksTheNextOnesToo()
        {
            int slot = _m.Horde.Add(_m.S(0).Position + Vector3.forward);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual((1, 0, false), (_m.Horde.ShoveCount[slot], _m.Horde.LastShover, _m.Horde.LastDomino));
            _m.Release(0);
            _m.Seconds(1f);
            _m.Horde.Add(_m.S(0).Position + Vector3.forward);
            _m.Give(0, CardId.C15);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.IsTrue(_m.Horde.LastDomino);
        }

        [Test]
        public void C15_Price_TheNextShoveTakesLonger()
        {
            _m.Give(0, CardId.C15);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual(1.6f, _m.S(0).ShoveCooldown, 0.001f);
            _m.Release(0);
            _m.Seconds(1.5f);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual((1, 1), (_m.Count(GameplayEventType.Shoved), _m.Rejections(RejectReason.Busy)));
            _m.Release(0);
            _m.Seconds(0.1f);
            _m.Hold(0, CommandButtons.Shove);
            _m.Ticks(1);
            Assert.AreEqual(2, _m.Count(GameplayEventType.Shoved));
        }

        [Test]
        public void C15_Limit_NeverFasterThanSixTenths()
        {
            _m.Give(0, CardId.C15);
            _m.Config.Cards.dominoShoveCooldown = 0.1f;
            Assert.AreEqual(0.6f, CardRules.ShoveCooldown(_m.Sim, 0));
        }

        // Đ1 Chung Mâm ---------------------------------------------------------------------------------------------------

        [Test]
        public void D1_OneMedkitHelpsEverybodyAround()
        {
            _m.Give(0, CardId.D1);
            _m.Place(1, _m.S(0).Position + Vector3.right * 3.9f);
            _m.Place(2, _m.S(0).Position + Vector3.back * 4.1f);
            _m.Place(3, _m.S(0).Position + Vector3.forward * 2f);
            for (int id = 0; id < 4; id++) _m.Hit(id, 70);
            _m.Down(3);
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.D1));
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(3.1f);
            Assert.AreEqual((70, 55, 30, 0), (_m.S(0).Health, _m.S(1).Health, _m.S(2).Health, _m.S(3).Health));
            Assert.AreEqual((0, 1), (_m.S(0).Medkits, _m.S(1).Medkits));
            Assert.AreEqual(2, _m.Count(GameplayEventType.Healed));

            // On a teammate: that one gets the larger part, the user stands next to it.
            _m.HoldInteract(1, InteractKind.HealOther, 0);
            _m.Place(1, _m.S(0).Position + Vector3.right);
            _m.Release(0);
            _m.HoldInteract(1, InteractKind.HealOther, 0);
            _m.Seconds(3.1f);
            Assert.AreEqual((100, 80), (_m.S(0).Health, _m.S(1).Health));
        }

        [Test]
        public void D1_Price_FortyInsteadOfSixty()
        {
            foreach (bool card in new[] { false, true })
            {
                _m = CardKit.Calm();
                if (card) _m.Give(0, CardId.D1);
                _m.Hit(4, 90);
                _m.Hold(4, CommandButtons.UseMedkit);
                _m.Seconds(3.1f);
                Assert.AreEqual(card ? 50 : 70, _m.S(4).Health);
            }
        }

        [Test]
        public void D1_Limit_FullIsFullAndTheHealthyMayStillHelp()
        {
            _m.Give(0, CardId.D1);
            _m.Place(1, _m.S(0).Position + Vector3.right);
            _m.Hit(1, 12);
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(3.1f);
            Assert.AreEqual((100, 100, 0), (_m.S(0).Health, _m.S(1).Health, _m.S(0).Medkits));
            _m.Release(0);
            _m.Sim.Context.Survivors[0].Medkits = 1;
            _m.Hold(0, CommandButtons.UseMedkit);
            _m.Seconds(3.1f);
            Assert.AreEqual((1, 1), (_m.S(0).Medkits, _m.Rejections(RejectReason.HealthFull)), "Nobody needs it now.");
        }

        // Đ2 Góp Đạn -----------------------------------------------------------------------------------------------------

        private void TakeAmmo(int id)
        {
            _m.HoldInteract(id, InteractKind.Pickup, MatchFixture.AmmoBox);
            _m.Ticks(1);
        }

        private void EmptyAround(params (int id, float metres)[] places)
        {
            Vector3 box = _m.Level.Pickups[MatchFixture.AmmoBox].Position;
            for (int id = 0; id < 6; id++) _m.Sim.Context.Survivors[id].Primary.Reserve = 0;
            foreach ((int id, float metres) in places) _m.Place(id, box + Vector3.right * metres);
        }

        [Test]
        public void D2_ABoxIsSharedWithTheTwoNearest()
        {
            _m.Give(0, CardId.D2);
            int shotgun = Enumerable.Range(1, 5).First(id => _m.S(id).Primary.Id == WeaponId.Shotgun);
            int[] rifles = Enumerable.Range(1, 5).Where(id => _m.S(id).Primary.Id == WeaponId.Rifle).ToArray();
            EmptyAround((0, 0f), (shotgun, 5f), (rifles[0], 4f), (rifles[1], 6f));
            TakeAmmo(0);
            Assert.AreEqual((45, 32, 8, 0), (_m.Reserve(0), _m.Reserve(rifles[0]), _m.Reserve(shotgun), _m.Reserve(rifles[1])), "Shells for the shotgun.");
            Assert.AreEqual(3, _m.Count(GameplayEventType.PickupTaken));
            CollectionAssert.AreEquivalent(new[] { 45, 32, 8 }, _m.Log.Where(e => e.Type == GameplayEventType.PickupTaken).Select(e => e.Amount));
        }

        [Test]
        public void D2_Price_HalfABoxAlone()
        {
            _m.Give(0, CardId.D2);
            EmptyAround((0, 0f), (1, 10.5f));
            TakeAmmo(0);
            Assert.AreEqual((45, 0), (_m.Reserve(0), _m.Reserve(1)));
            Assert.IsFalse(_m.Sim.Pickup(MatchFixture.AmmoBox).Available);
        }

        [Test]
        public void D2_Limit_NobodyCarriesMoreThanTheMaximum()
        {
            _m.Give(0, CardId.D2);
            int[] rifles = Enumerable.Range(1, 5).Where(id => _m.S(id).Primary.Id == WeaponId.Rifle).ToArray();
            EmptyAround((0, 0f), (rifles[0], 2f), (rifles[1], 3f), (rifles[2], 4f));
            _m.Sim.Context.Survivors[rifles[0]].Primary.Reserve = 180;
            _m.Sim.Context.Survivors[rifles[1]].Primary.Reserve = 170;
            TakeAmmo(0);
            Assert.AreEqual((180, 180, 32), (_m.Reserve(rifles[0]), _m.Reserve(rifles[1]), _m.Reserve(rifles[2])), "A full one leaves the share to the next.");
            Assert.AreEqual(10, _m.Log.Single(e => e.Type == GameplayEventType.PickupTaken && e.ActorId == rifles[1]).Amount);
        }

        // Đ5 Không Ai Ở Lại ----------------------------------------------------------------------------------------------

        [Test]
        public void D5_WhileSomeoneIsDownHelpAndReloadsAreFaster()
        {
            _m.Give(0, CardId.D5);
            Assert.AreEqual(2.2f, ReloadSeconds(), 0.02f, "Nobody is down.");
            _m.Down(1);
            Assert.IsTrue(CardRules.IsActiveNow(_m.Sim, 0, CardId.D5));
            Assert.AreEqual(2.2f / 1.5f, ReloadSeconds(), 0.02f);
            _m.Place(0, _m.S(1).Position + Vector3.back);
            _m.HoldInteract(0, InteractKind.Revive, 1);
            _m.Seconds(2.4f);
            Assert.AreEqual(LifeState.Downed, _m.S(1).Life);
            _m.Seconds(0.2f);
            Assert.AreEqual(LifeState.Healthy, _m.S(1).Life);
        }

        [Test]
        public void D5_Price_LessTimeForTheNextOneWhoGoesDown()
        {
            _m.Down(1);
            _m.Give(0, CardId.D5);
            _m.Down(2);
            Assert.AreEqual((40f, 25f), (_m.S(1).BleedoutLeft, _m.S(2).BleedoutLeft), "Whoever is down already keeps the old clock.");
            _m.Sim.Context.Survivors[2].Life = LifeState.Healthy;
            _m.Sim.Context.Survivors[2].Health = 35;
            _m.Down(2);
            Assert.AreEqual(20f, _m.S(2).BleedoutLeft, "The minimum still counts.");
        }

        [Test]
        public void D5_Limit_HelpTakesAtLeastTwoSeconds()
        {
            _m.Give(0, CardId.D5);
            _m.Config.Cards.rescueReviveSeconds = 0.5f;
            Assert.AreEqual(2f, CardRules.HoldSeconds(_m.Sim, 0, HoldAction.Revive));
        }

        // All together ---------------------------------------------------------------------------------------------------

        [Test]
        public void NoCombinationOfCardsPassesTheLimits()
        {
            CardId[] all = CardKit.Personal.Concat(CardKit.Team).Concat(CardKit.Later).ToArray();
            _m.Place(1, _m.S(0).Position + Vector3.back);
            _m.Down(5);
            _m.Sim.Context.Survivors[0].Primary.Magazine = 1;
            for (int set = 0; set < 1 << all.Length; set++)
            {
                ref HandState hand = ref _m.Sim.Context.Cards.HandOf(0);
                hand.Owned = 0u;
                for (int i = 0; i < all.Length; i++) if ((set >> i & 1) != 0) hand.Owned |= CardKit.Bit(all[i]);
                Assert.GreaterOrEqual(CardRules.HoldSeconds(_m.Sim, 0, HoldAction.Revive), 2f);
                Assert.GreaterOrEqual(CardRules.ReloadScale(_m.Sim, 0, out _), 0.5f);
                Assert.GreaterOrEqual(CardRules.ShoveCooldown(_m.Sim, 0), 0.6f);
                foreach (HitZone zone in new[] { HitZone.Body, HitZone.Head, HitZone.Part })
                    Assert.LessOrEqual(CardRules.DamageScale(_m.Config.Cards, _m.Config.Weapons[1], zone, CardRules.BodyCountsAsHead(_m.Sim, 0),
                        CardRules.Has(_m.Sim, 0, CardId.C04)), 3f);
            }
        }

        [Test]
        public void WithoutCardsEveryAnswerIsThePlainRule()
        {
            _m.Place(1, _m.S(0).Position + Vector3.back);
            _m.Down(5);
            _m.Sim.Context.Survivors[0].Primary.Magazine = 1;
            Assert.AreEqual((1f, -1), (CardRules.ReloadScale(_m.Sim, 0, out int donor), donor));
            Assert.IsTrue(CardRules.MayReload(_m.Sim, 0));
            Assert.IsFalse(CardRules.BodyCountsAsHead(_m.Sim, 0));
            Assert.AreEqual((4f, 1.5f, 2f, 3f), (CardRules.HoldSeconds(_m.Sim, 0, HoldAction.Revive), CardRules.HoldSeconds(_m.Sim, 0, HoldAction.OpenGate),
                CardRules.HoldSeconds(_m.Sim, 0, HoldAction.CallRescue), CardRules.HoldSeconds(_m.Sim, 0, HoldAction.HealSelf)));
            Assert.AreEqual((1f, 40f, -1), (CardRules.ShoveCooldown(_m.Sim, 0), CardRules.BleedoutSeconds(_m.Sim), CardRules.BlockerBehind(_m.Sim, 0)));
            foreach (CardId card in CardKit.Personal.Concat(CardKit.Team).Concat(CardKit.Later)) Assert.IsFalse(CardRules.IsActiveNow(_m.Sim, 0, card));
            Assert.AreEqual((45f, 25f, 28f), (CardRules.ShotNoise(_m.Sim, 0, _m.Config.Weapons[1]), CardRules.FalloffStart(_m.Sim, 0, _m.Config.Weapons[1]),
                CardRules.VoiceRadius(_m.Sim, 0, VoiceLoudness.Shout)));
            Assert.IsTrue(CardRules.MayWhistle(_m.Sim, 0));
        }
    }
}
