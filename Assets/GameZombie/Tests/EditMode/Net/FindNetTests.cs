using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Guns on the ground, gear and what somebody carries, on the machines of the others.</summary>
    public class FindNetTests
    {
        private static readonly MatchConfig Config = new MatchConfig();

        private static PickupState Gun(WeaponId id, int magazine, int reserve) =>
            new PickupState { Kind = PickupKind.Gun, Available = true, Gun = new WeaponState { Id = id, Magazine = magazine, Reserve = reserve } };

        private static PickupState Sent(in PickupState pickup, PickupState known = default)
        {
            int value = FindNet.Pack(pickup, Config);
            Assert.That(value, Is.InRange(0, (1 << FindNet.Bits) - 1));
            Assert.IsTrue(FindNet.IsValid(value));
            FindNet.Unpack(value, ref known, Config);
            return known;
        }

        // One byte --------------------------------------------------------------------------------------------------------

        [Test]
        public void EveryGunArrivesFullWhenItIsFullAndEmptyWhenItIsEmpty()
        {
            foreach (WeaponConfig gun in Config.Weapons)
            {
                int spare = gun.reserveMax < 0 ? -1 : 0;
                PickupState full = Sent(Gun(gun.id, gun.magazineSize, gun.reserveMax));
                Assert.AreEqual((PickupKind.Gun, true, gun.id, gun.magazineSize, gun.reserveMax), (full.Kind, full.Available, full.Gun.Id, full.Gun.Magazine, full.Gun.Reserve));
                PickupState empty = Sent(Gun(gun.id, 0, spare));
                Assert.AreEqual((true, gun.id, 0, spare), (empty.Available, empty.Gun.Id, empty.Gun.Magazine, empty.Gun.Reserve));
            }
        }

        [Test]
        public void WhatIsLeftInAGunIsShownToASeventh()
        {
            WeaponConfig rifle = Config.Weapons[(int)WeaponId.Rifle];
            int most = rifle.magazineSize + rifle.reserveMax;
            for (int rounds = 1; rounds <= most; rounds++)
            {
                PickupState shown = Sent(Gun(WeaponId.Rifle, Mathf.Min(rounds, rifle.magazineSize), Mathf.Max(0, rounds - rifle.magazineSize)));
                Assert.That(shown.Gun.Magazine + shown.Gun.Reserve, Is.InRange(rounds, rounds + most / 7), "Never less than there is, and never empty.");
            }
        }

        [Test]
        public void EveryKindOfGearArrivesWithItsNumber()
        {
            foreach (GearKind gear in Enum.GetValues(typeof(GearKind)).Cast<GearKind>().Where(g => g != GearKind.None))
            for (int count = 1; count <= 3; count++)
            {
                PickupState shown = Sent(new PickupState { Kind = PickupKind.Gear, Gear = gear, Count = count, Available = true }, Gun(WeaponId.Axe, 1, -1));
                Assert.AreEqual((PickupKind.Gear, true, gear, count), (shown.Kind, shown.Available, shown.Gear, shown.Count));
            }
        }

        [Test]
        public void AGunThatIsKnownFromTheSeedStaysExact()
        {
            Assert.AreEqual((17, 71), Rounds(Sent(Gun(WeaponId.Rifle, 17, 71), Gun(WeaponId.Rifle, 17, 71))));
            Assert.AreNotEqual((30, 180), Rounds(Sent(Gun(WeaponId.Rifle, 17, 71), Gun(WeaponId.Rifle, 30, 180))), "Somebody has left another one there.");
            Assert.AreEqual(WeaponId.Smg, Sent(Gun(WeaponId.Smg, 40, 100), Gun(WeaponId.Rifle, 30, 180)).Gun.Id);
        }

        private static (int Magazine, int Reserve) Rounds(in PickupState pickup) => (pickup.Gun.Magazine, pickup.Gun.Reserve);

        [Test]
        public void WhatIsTakenIsGoneAndNothingElseIsSaidAboutIt()
        {
            PickupState taken = Gun(WeaponId.Lmg, 100, 200);
            taken.Available = false;
            Assert.AreEqual(0, FindNet.Pack(taken, Config));
            PickupState shown = Sent(taken, Gun(WeaponId.Lmg, 100, 200));
            Assert.AreEqual((false, WeaponId.Lmg), (shown.Available, shown.Gun.Id));
        }

        [Test]
        public void NumbersThatMeanNothingAreRefused()
        {
            for (int value = 0; value < 1 << FindNet.Bits; value++)
            {
                int code = value & 31;
                bool means = code >= 1 && code <= WeaponIds.Count || code >= FindCode.FirstGear && code <= FindCode.Last;
                Assert.AreEqual(value == 0 || means, FindNet.IsValid(value), value.ToString());
            }

            LevelData level = NetFixture.CreateRogueStreet();
            level.AddFinds(FindKit.Mat(0f, 3f));
            var match = new NetFixture(crowd: false, level: level);
            match.Ticks(3);
            WorldLayout layout = WorldLayout.Of(level, 6, 150);
            bool Arrives(int find)
            {
                var world = new int[layout.Length];
                var data = new byte[4096];
                WorldQuantizer.Fill(match.Sim, layout, world);
                world[layout.PickupAt(level.FirstFind)] = find;
                new SnapshotSender(layout, new NetSettings()).Write(data, match.Sim.Match.Tick, world, 1);
                var reader = new BitReader(data, data.Length);
                reader.Read(8);
                return new SnapshotReceiver(layout).Read(ref reader, out _);
            }
            Assert.AreEqual((true, true), (Arrives(FindCode.Of(WeaponId.Revolver)), Arrives(FindCode.Of(GearKind.Silencer) | 1 << 5)));
            Assert.AreEqual((false, false), (Arrives(WeaponIds.Count + 1), Arrives(FindCode.Last + 1)));
        }

        // Matches ---------------------------------------------------------------------------------------------------------

        private static NetFixture Match(Action<MatchConfig> change = null, bool crowd = false)
        {
            LevelData level = NetFixture.CreateRogueStreet();
            level.AddFinds(FindKit.Mat(0f, -12f), FindKit.Mat(2f, -12f), FindKit.Way(4f, 12f), FindKit.Way(6f, 12f), FindKit.Way(8f, 12f), FindKit.Way(-8f, 14f));
            return new NetFixture(crowd: crowd, level: level, settings: new NetSettings { MaxPacketBytes = 4000 }, change: c =>
            {
                c.Roguelite.finds = true;
                change?.Invoke(c);
            });
        }

        /// <summary>Survivors and items at every snapshot the client shows.</summary>
        private static int Compare(NetFixture match, TestClient client)
        {
            if (client.View == null || client.View.Match.Tick % 3 != 0 || client.View.Match.Tick < 30) return 0;
            NetFixture.Truth truth = match.History[(int)client.View.Match.Tick];
            for (int id = 0; id < 6; id++) NetTests.AssertSame(truth.Survivors[id], client.View.Survivor(id));
            RogueNetTests.AssertSame(truth, client.View);
            return 1;
        }

        [Test]
        public void EverythingSomebodyCarriesLooksTheSameOnEveryMachine()
        {
            NetFixture match = Match();
            TestClient client = match.Connect(1, plays: false);
            int compared = 0;
            var gear = new[] { GearKind.Grenade, GearKind.Molotov, GearKind.Firecracker };
            for (int step = 0; step < 12; step++)
            {
                for (int id = 0; id < 6; id++)
                {
                    ref SurvivorState s = ref match.Sim.Context.Survivors[id];
                    int turn = step + id;
                    (s.Armor, s.BoostLeft, s.Throwables, s.Throwable) = (turn * 17 % 101, turn % 3 * 9.5f, turn % 3, turn % 3 == 0 ? GearKind.None : gear[turn % gear.Length]);
                    s.Primary = new WeaponState { Id = (WeaponId)(1 + turn % 11), Magazine = 1, Reserve = 5, Rounds = (RoundKind)(turn % 4), RoundsLeft = turn % 4 * 20, Silenced = turn % 2 == 0 };
                    s.Pistol = new WeaponState { Id = turn % 2 == 0 ? WeaponId.Revolver : WeaponId.Pistol, Magazine = 3, Reserve = -1, Rounds = (RoundKind)((turn + 1) % 4), RoundsLeft = (turn + 1) % 4 * 5, Silenced = turn % 3 == 0 };
                }
                match.Seconds(1f, () => compared += Compare(match, client));
            }
            Assert.Greater(compared, 200);
        }

        [Test]
        public void AMinuteOfBotsAndFindsLooksTheSameOnEveryMachine()
        {
            NetFixture match = Match(c => c.Bot.botPickupRange = 25f, true);
            for (int id = 0; id < 6; id++) match.Sim.SetBrain(id, null);
            TestClient client = match.Connect(1, plays: false);
            int compared = 0;
            match.Seconds(60f, () => compared += Compare(match, client));
            Assert.Greater(compared, 1000);
            Assert.Greater(match.Events.Count(e => e.Type == GameplayEventType.PickupTaken && e.Param == (byte)PickupKind.Gun), 1, "Otherwise there was nothing to see.");
        }

        [Test]
        public void WhoeverComesLateSeesWhatLiesThereNow()
        {
            NetFixture match = Match();
            int first = match.Level.FirstFind;
            ref PickupState Place(int i) => ref match.Sim.Context.Pickups[first + i];
            match.Ticks(3);
            Place(0).Available = false;
            (Place(1).Kind, Place(1).Gun, Place(1).Available) = (PickupKind.Gun, new WeaponState { Id = WeaponId.Machete, Magazine = 1, Reserve = -1 }, true);
            (Place(2).Kind, Place(2).Gear, Place(2).Count, Place(2).Available) = (PickupKind.Gear, GearKind.Molotov, 2, true);
            (Place(3).Kind, Place(3).Gun, Place(3).Available) = (PickupKind.Gun, new WeaponState { Id = WeaponId.Sniper, Magazine = 0, Reserve = 0 }, true);
            TestClient late = match.Connect(1, 0.05f, 0.075f, 0.02f, plays: false);
            match.Seconds(1.5f);
            PickupState Shown(int i) => late.View.Pickup(first + i);
            Assert.IsFalse(Shown(0).Available);
            Assert.AreEqual((PickupKind.Gun, WeaponId.Machete, true), (Shown(1).Kind, Shown(1).Gun.Id, Shown(1).Available));
            Assert.AreEqual((PickupKind.Gear, GearKind.Molotov, 2, true), (Shown(2).Kind, Shown(2).Gear, Shown(2).Count, Shown(2).Available));
            Assert.AreEqual((PickupKind.Gun, WeaponId.Sniper, 0, 0, true), (Shown(3).Kind, Shown(3).Gun.Id, Shown(3).Gun.Magazine, Shown(3).Gun.Reserve, Shown(3).Available));
            for (int i = 4; i < 6; i++) Assert.AreEqual((Place(i).Kind, Place(i).Gun, Place(i).Gear, Place(i).Count), (Shown(i).Kind, Shown(i).Gun, Shown(i).Gear, Shown(i).Count), "Nobody has touched it, and the seed says it all.");
        }

        [Test]
        public void AThrowOfAGuestIsSeenByEverybodyOnce([Values(GearKind.Grenade, GearKind.Molotov, GearKind.Firecracker)] GearKind kind)
        {
            NetFixture match = Match();
            TestClient guest = match.Connect(1, 0.1f, 0.075f, 0.02f, predicts: true), other = match.Connect(2, 0.1f, 0.075f, 0.02f, plays: false);
            match.Seconds(1.5f);
            int me = guest.Net.SurvivorId;
            (match.Sim.Context.Survivors[me].Throwable, match.Sim.Context.Survivors[me].Throwables) = (kind, 2);
            match.Seconds(0.5f);
            Assert.AreEqual((kind, 2), (guest.View.Survivor(me).Throwable, guest.View.Survivor(me).Throwables));
            guest.Brain.Command.Buttons = CommandButtons.Throw;
            match.Seconds(1f);
            Assert.IsFalse(match.Events.Any(e => e.Type == GameplayEventType.GearThrown), "His hand is still up.");
            guest.Brain.Command.Buttons = CommandButtons.None;
            match.Seconds(4f);
            Assert.AreEqual((1, 1), (match.Sim.Survivor(me).Throwables, guest.View.Survivor(me).Throwables));
            var types = new List<GameplayEventType> { GameplayEventType.GearThrown, GameplayEventType.GearLanded };
            if (kind == GearKind.Grenade) types.Add(GameplayEventType.Exploded);
            foreach (GameplayEventType type in types)
            {
                GameplayEvent told = match.Events.Single(e => e.Type == type && e.ActorId == me);
                foreach (TestClient client in new[] { guest, other })
                {
                    GameplayEvent heard = client.Events.Single(e => e.Type == type && e.ActorId == me);
                    Assert.AreEqual((told.Tick, told.Param, (byte)kind), (heard.Tick, heard.Param, heard.Param));
                    Assert.Less(Vector3.Distance(told.Position, heard.Position), 0.05f, type.ToString());
                    Assert.Less(Vector3.Distance(told.Direction, heard.Direction), 0.1f, type.ToString());
                    Assert.AreEqual(told.Value, heard.Value, 0.05f, type.ToString());
                }
            }
        }

        /// <summary>The hands need a moment after a throw. A guest who holds the trigger must not see shots that the host never lets off.</summary>
        [Test]
        public void AGuestSeesNoShotsThatNeverHappenedAfterHisThrow([Values(0.02f, 0.075f, 0.15f)] float delay, [Values(0f, 0.1f)] float pause)
        {
            NetFixture match = Match();
            TestClient guest = match.Connect(1, 0f, delay, 0.01f, predicts: true);
            match.Seconds(1.5f);
            int me = guest.Net.SurvivorId;
            for (int other = 0; other < 6; other++) if (other != me) match.Sim.SetBrain(other, new ScriptedBrain());
            ref SurvivorState s = ref match.Sim.Context.Survivors[me];
            s.Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 30, Reserve = 100 };
            (s.Active, s.Throwable, s.Throwables) = (WeaponSlot.Primary, GearKind.Grenade, 1);
            match.Seconds(1f);
            guest.Brain.Command.Buttons = CommandButtons.Throw;
            match.Seconds(0.5f);
            guest.Brain.Command.Buttons = CommandButtons.None;
            match.Seconds(pause);
            guest.Brain.Command.Buttons = CommandButtons.Fire;
            match.Seconds(1.5f);
            guest.Brain.Command.Buttons = CommandButtons.None;
            match.Seconds(1f);
            int Shots(IEnumerable<GameplayEvent> events) => events.Count(e => e.Type == GameplayEventType.ShotFired && e.ActorId == me);
            Assert.AreEqual(1, match.Events.Count(e => e.Type == GameplayEventType.GearThrown));
            Assert.Greater(Shots(match.Events), 5);
            Assert.AreEqual(Shots(match.Events), Shots(guest.Events));
        }

        [Test]
        public void OnesOwnStepsWithAHeavyGunAndADrinkNeedNoCorrection()
        {
            NetFixture match = Match();
            TestClient guest = match.Connect(1, 0f, 0.075f, 0.02f, predicts: true);
            match.Seconds(1.5f);
            int me = guest.Net.SurvivorId;
            // Nobody runs into him.
            for (int other = 0; other < 6; other++) if (other != me) match.Sim.SetBrain(other, new ScriptedBrain());
            ref SurvivorState s = ref match.Sim.Context.Survivors[me];
            s.Primary = new WeaponState { Id = WeaponId.Lmg, Magazine = 100, Reserve = 100, Rounds = RoundKind.Pierce, RoundsLeft = 60 };
            (s.Active, s.BoostLeft) = (WeaponSlot.Primary, 5f);
            match.Seconds(1f);
            int before = guest.Net.Prediction.Corrections;
            guest.Brain.Command = new SurvivorCommand { Move = Vector2.down, Buttons = CommandButtons.Fire };
            match.Seconds(3f);
            guest.Brain.Command.Buttons = CommandButtons.None;
            match.Seconds(4f);
            Assert.AreEqual(0f, match.Sim.Survivor(me).BoostLeft);
            Assert.Less(match.Sim.Survivor(me).Primary.RoundsLeft, 60);
            Assert.AreEqual(match.Sim.Survivor(me).Primary.Magazine, guest.View.Survivor(me).Primary.Magazine);
            Assert.LessOrEqual(guest.Net.Prediction.Corrections - before, 1);
        }
    }
}
