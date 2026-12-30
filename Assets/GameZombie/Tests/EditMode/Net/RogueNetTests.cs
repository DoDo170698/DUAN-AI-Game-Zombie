using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>RT-09: cards, special zombies and dropped ammunition on other machines.</summary>
    public class RogueNetTests
    {
        private static readonly Schema[] Schemas =
        {
            WorldLayout.Match, WorldLayout.Survivor, WorldLayout.Zombie, WorldLayout.Gate, WorldLayout.Hand, WorldLayout.Team, WorldLayout.Special, WorldLayout.Drop,
            WorldLayout.Boss, WorldLayout.Circle, WorldLayout.Mark
        };

        private static NetFixture Match(bool crowd = false, NetSettings settings = null, bool invulnerable = true) =>
            new NetFixture(crowd: crowd, settings: settings, level: NetFixture.CreateRogueStreet(), invulnerable: invulnerable);

        /// <summary>Cards, special zombies and items on a client at a snapshot step.</summary>
        internal static void AssertSame(NetFixture.Truth truth, IMatchView view)
        {
            const float step = 0.018f;
            for (int id = 0; id < 6; id++)
            {
                HandState expected = truth.Hands[id], shown = view.Cards.Hand(id);
                Assert.AreEqual((expected.Owned, expected.Offer, expected.Turns, expected.RerollsLeft), (shown.Owned, shown.Offer, shown.Turns, shown.RerollsLeft));
                Assert.AreEqual(expected.LureLeft, shown.LureLeft, step);
                Assert.AreEqual(expected.LureCooldownLeft, shown.LureCooldownLeft, step);
                Assert.AreEqual(expected.BlockCooldownLeft, shown.BlockCooldownLeft, step);
                Assert.AreEqual(expected.WhistleCooldownLeft, shown.WhistleCooldownLeft, step);
                Assert.AreEqual(expected.LampLeft, shown.LampLeft, 0.11f);
            }
            TeamCardState team = truth.Team, shownTeam = view.Cards.Team;
            Assert.AreEqual((team.Owned, team.Offer, team.Turns, team.OpenedCabinets, team.Votes),
                (shownTeam.Owned, shownTeam.Offer, shownTeam.Turns, shownTeam.OpenedCabinets, shownTeam.Votes));
            Assert.AreEqual(team.VoteLeft, shownTeam.VoteLeft, step);

            var indexOf = new int[truth.Zombies.Length];
            for (int slot = 0; slot < indexOf.Length; slot++) indexOf[slot] = -1;
            for (int index = 0; index < truth.Specials.Length; index++)
            {
                SpecialState expected = truth.Specials[index], shown = view.Specials.Get(index);
                Assert.AreEqual(expected.Kind, shown.Kind);
                if (expected.Kind == SpecialKind.None) continue;
                indexOf[expected.Slot] = index;
                Assert.AreEqual((expected.Slot, expected.Generation, expected.Phase, expected.Revealed, expected.Countered, expected.Watchers),
                    (shown.Slot, shown.Generation, shown.Phase, shown.Revealed, shown.Countered, shown.Watchers));
                Assert.AreEqual(expected.PhaseLeft, shown.PhaseLeft, step);
                Assert.AreEqual(expected.PartHealth > 0, shown.PartHealth > 0);
                float percent = view.Config.Specials.Of(expected.Kind).partHealth * 0.01f + 1f;
                Assert.AreEqual(expected.PartHealth, shown.PartHealth, percent);
                Assert.AreEqual(expected.OtherPartHealth > 0, shown.OtherPartHealth > 0);
                Assert.AreEqual(expected.OtherPartHealth, shown.OtherPartHealth, percent);
            }
            for (int slot = 0; slot < indexOf.Length; slot++) Assert.AreEqual(indexOf[slot], view.Specials.IndexOf(slot));
            for (int id = 0; id < truth.Pickups.Length; id++)
            {
                PickupState expected = truth.Pickups[id], shown = view.Pickup(id);
                Assert.AreEqual((expected.Id, expected.Kind, expected.Available, expected.Gun.Id, expected.Gear, expected.Count), (shown.Id, shown.Kind, shown.Available, shown.Gun.Id, shown.Gear, shown.Count));
                Assert.Less(Vector3.Distance(expected.Position, shown.Position), 0.01f);
            }
        }

        // Packets --------------------------------------------------------------------------------------------------------

        /// <summary>Every field of every block, from nothing to the most its bits can hold and back.</summary>
        [Test]
        public void EveryFieldCarriesTheLargestValueOfItsWidth()
        {
            var data = new byte[1024];
            var writer = new BitWriter(data);
            foreach (Schema schema in Schemas)
            {
                int[] nothing = new int[schema.Count], most = schema.Fields.Select(field => field.Mask).ToArray();
                foreach (int[][] change in new[] { new[] { nothing, most }, new[] { most, nothing } })
                {
                    writer.Reset();
                    DeltaCodec.WriteEntity(writer, schema, change[0], change[1], 0);
                    var reader = new BitReader(data, writer.Bytes);
                    int[] read = change[0].ToArray();
                    DeltaCodec.ReadEntity(ref reader, schema, read, 0);
                    Assert.IsFalse(reader.Failed);
                    CollectionAssert.AreEqual(change[1], read);
                }
            }
        }

        /// <summary>
        /// Wider than today's rules need, so that the next slices bring no new widths: 127 types of events, 15 things to use
        /// or to hold, 7 kinds of special zombies. What this build does not know yet is refused, never guessed.
        /// </summary>
        [Test]
        public void TheWidenedFieldsCarryTheirLargestValue()
        {
            Assert.AreEqual(4, WorldLayout.Survivor.Fields[SurvivorField.Action].Full);
            Assert.AreEqual(3, WorldLayout.Special.Fields[SpecialField.Kind].Full);
            var layout = new WorldLayout(6, 1, 2, 150, 0, WorldLayout.MostCircles, karaoke: WorldLayout.MostKaraoke);
            var data = new byte[256];
            var writer = new BitWriter(data);
            for (int type = 0; type < 128; type++)
            {
                // What is thrown has a name, and a burst has a size.
                bool thrown = type == (int)GameplayEventType.GearThrown || type == (int)GameplayEventType.GearLanded;
                var sent = new GameplayEvent { Type = (GameplayEventType)type, Tick = 90, ActorId = 5, TargetId = 1, Param = thrown ? (byte)GearKind.Grenade : (byte)1, Value = type >= (int)GameplayEventType.GearThrown ? 2f : 0f };
                writer.Reset();
                EventCodec.Write(writer, sent, 100);
                Assert.AreEqual(type, new BitReader(data, writer.Bytes).Read(7));
                var reader = new BitReader(data, writer.Bytes);
                GameplayEvent received = EventCodec.Read(ref reader, 100, layout);
                Assert.AreEqual(type >= Enum.GetValues(typeof(GameplayEventType)).Length, reader.Failed, ((GameplayEventType)type).ToString());
                if (!reader.Failed) Assert.AreEqual(sent, received);
            }

            var packet = new InputPacket { NewestSnapshot = 1, NewestCommand = 200, SeenTick = 300, Count = 3 };
            packet.Commands[0] = new SurvivorCommand { Buttons = (CommandButtons)0x1FFF, InteractKind = (InteractKind)15, InteractTargetId = 510, Card = CardAction.Vote3, CardOffer = 15 };
            packet.Commands[1] = new SurvivorCommand { InteractKind = InteractKind.OpenCabinet, InteractTargetId = 1 };
            packet.Commands[2] = new SurvivorCommand { InteractKind = InteractKind.OpenCabinet, InteractTargetId = 1, Card = CardAction.Take1, CardOffer = 1 };
            int length = NetProtocol.Seal(data, packet.Write(data));
            Assert.IsTrue(NetProtocol.TryOpen(data, length, out PacketKind _, out BitReader input));
            var opened = new InputPacket();
            Assert.IsTrue(opened.Read(ref input));
            for (int i = 0; i < packet.Count; i++)
            {
                SurvivorCommand sent = packet.Commands[i], received = opened.Commands[i];
                Assert.AreEqual((sent.Buttons, sent.InteractKind, sent.InteractTargetId, sent.Card, sent.CardOffer),
                    (received.Buttons, received.InteractKind, received.InteractTargetId, received.Card, received.CardOffer));
            }
            SurvivorCommand clean = CommandSanitizer.Clean(opened.Commands[0], new SurvivorState(), 300);
            Assert.AreEqual((InteractKind.None, (CommandButtons)0x7FF | CommandButtons.Throw), (clean.InteractKind, clean.Buttons), "That somebody is at the keys is no business of a body.");
        }

        /// <summary>The sender stops writing events while the largest one still fits.</summary>
        [Test]
        public void TheLargestEventFitsTheRoomLeftForIt()
        {
            var writer = new BitWriter(new byte[256]);
            writer.WriteVar(255);
            writer.WriteVar(255);
            EventCodec.Write(writer, new GameplayEvent
            {
                Type = GameplayEventType.SpecialKilled, Tick = 1, ActorId = 5, TargetId = 149, Position = new Vector3(600f, 40f, -600f),
                Direction = new Vector3(600f, 40f, -600f), Amount = -2000, Param = 255, Param2 = 255, Value = 0.123f
            }, 256);
            Assert.LessOrEqual(writer.Bits + 2, EventSender.LargestEvent);
        }

        [Test]
        public void ValuesThatDoNotExistAreRefused()
        {
            NetFixture match = Match();
            match.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 30f));
            match.Ticks(3);
            WorldLayout layout = WorldLayout.Of(match.Level, 6, 150);
            var world = new int[layout.Length];
            var data = new byte[4096];
            bool Arrives(Action<int[]> change)
            {
                WorldQuantizer.Fill(match.Sim, layout, world);
                change(world);
                new SnapshotSender(layout, new NetSettings()).Write(data, match.Sim.Match.Tick, world, 1);
                var reader = new BitReader(data, data.Length);
                reader.Read(8);
                return new SnapshotReceiver(layout).Read(ref reader, out _);
            }

            Assert.IsTrue(Arrives(w => { }));
            Assert.IsFalse(Arrives(w => w[layout.HandAt(3) + HandField.Offer + OfferField.B] = 63));
            Assert.IsFalse(Arrives(w => w[layout.TeamAt + TeamField.Offer + OfferField.C] = RogueQuantizer.LastCard + 1));
            // Since the cable and the porter every value of these two means something. The next kind needs a wider field.
            Assert.AreEqual((RogueQuantizer.LastSpecial, RogueQuantizer.LastPhase), (WorldLayout.Special.Fields[SpecialField.Kind].Mask, WorldLayout.Special.Fields[SpecialField.Phase].Mask));
            Assert.IsFalse(Arrives(w => w[layout.SurvivorAt(2) + SurvivorField.Action] = 15));
            Assert.IsFalse(Arrives(w => w[layout.SurvivorAt(2) + SurvivorField.PrimaryId] = (int)WeaponIds.Last + 1));
            Assert.IsFalse(Arrives(w => w[layout.SurvivorAt(2) + SurvivorField.PistolId] = (int)WeaponId.Rifle));
            Assert.IsTrue(Arrives(w => w[layout.SurvivorAt(2) + SurvivorField.PistolId] = (int)WeaponId.Revolver));
            Assert.IsFalse(Arrives(w => w[layout.SurvivorAt(2) + SurvivorField.Throwable] = (int)GearKind.Vest), "Nobody throws a vest.");
            // Whoever holds a key on a mate, a gate or a switch that is not there would stop the guest that looks him up.
            void Holds(HoldAction action, int last)
            {
                bool At(int target) => Arrives(w => (w[layout.SurvivorAt(2) + SurvivorField.Action], w[layout.SurvivorAt(2) + SurvivorField.ActionTarget]) = ((int)action, target + 1));
                foreach (int target in new[] { -1, last + 1, 510 }) Assert.IsFalse(At(target), action + " " + target);
                if (last >= 0) Assert.IsTrue(At(last), action.ToString());
            }
            Holds(HoldAction.Revive, 5);
            Holds(HoldAction.HealSelf, 5);
            Holds(HoldAction.HealOther, 5);
            Holds(HoldAction.OpenGate, layout.Gates - 1);
            Holds(HoldAction.ThrowSwitch, layout.Circles - 1);
            // There is only one radio, whatever the number.
            Assert.IsTrue(Arrives(w => (w[layout.SurvivorAt(2) + SurvivorField.Action], w[layout.SurvivorAt(2) + SurvivorField.ActionTarget]) = ((int)HoldAction.CallRescue, 511)));
            // The sender itself uses the slot, so this one is checked without it.
            WorldQuantizer.Fill(match.Sim, layout, world);
            world[layout.SpecialAt(0) + SpecialField.Slot] = 200;
            Assert.IsFalse(RogueQuantizer.IsValid(world, layout));

            bool Reads(GameplayEvent e)
            {
                var writer = new BitWriter(data);
                EventCodec.Write(writer, e, 5);
                var reader = new BitReader(data, writer.Bytes);
                EventCodec.Read(ref reader, 5, layout);
                return !reader.Failed;
            }
            foreach (GameplayEvent wrong in new[]
                     {
                         new GameplayEvent { Type = GameplayEventType.CardTaken, Param = 40 }, new GameplayEvent { Type = GameplayEventType.TeamCardTaken, ActorId = -1, Param = (byte)(RogueQuantizer.LastCard + 1) },
                         new GameplayEvent { Type = GameplayEventType.CardTaken, ActorId = 6, Param = 1 }, new GameplayEvent { Type = GameplayEventType.CabinetOpened, TargetId = 2 },
                         new GameplayEvent { Type = GameplayEventType.SpecialWindup, TargetId = 3 }, new GameplayEvent { Type = GameplayEventType.SpecialKilled, TargetId = 3, Param = 8 },
                         new GameplayEvent { Type = GameplayEventType.SpecialKilled, TargetId = -1, Param = 1 }, new GameplayEvent { Type = GameplayEventType.HitBlocked, TargetId = 200 },
                         new GameplayEvent { Type = GameplayEventType.ShockArc, ActorId = 1, TargetId = -1 }, new GameplayEvent { Type = GameplayEventType.ShockArc, ActorId = -1, TargetId = 3 },
                         new GameplayEvent { Type = GameplayEventType.ShockArc, ActorId = 1, TargetId = 3, Param = 6 }, new GameplayEvent { Type = GameplayEventType.ShockBurst, ActorId = -1, TargetId = -1 },
                         new GameplayEvent { Type = GameplayEventType.PorterSweep, ActorId = -1, TargetId = -1 }, new GameplayEvent { Type = GameplayEventType.SurvivorThrown, ActorId = -1, TargetId = 3 },
                         new GameplayEvent { Type = GameplayEventType.GearThrown, Param = (byte)GearKind.Vest }, new GameplayEvent { Type = GameplayEventType.GearLanded, ActorId = -1, Param = (byte)GearKind.Grenade },
                         new GameplayEvent { Type = GameplayEventType.GearLanded, Param = (byte)GearKind.Molotov, Value = -1f }, new GameplayEvent { Type = GameplayEventType.Exploded, Param = (byte)GearKind.Molotov, Value = 5f },
                         new GameplayEvent { Type = GameplayEventType.Exploded, Param = (byte)GearKind.Grenade }, new GameplayEvent { Type = GameplayEventType.ZombieBurning, TargetId = -1, Value = 4f },
                         new GameplayEvent { Type = GameplayEventType.ZombieBurning, TargetId = 3 }
                     })
                Assert.IsFalse(Reads(wrong), wrong.Type.ToString());
            Assert.IsTrue(Reads(new GameplayEvent { Type = GameplayEventType.HitBlocked, ActorId = 2, TargetId = -1, Amount = 10 }));
            foreach (byte by in new byte[] { 5, 6 })
                Assert.AreEqual(by < 6, Reads(new GameplayEvent { Type = GameplayEventType.HitBlocked, ActorId = 2, TargetId = -1, Amount = 10, Param = 1, Param2 = by }), "Only somebody of the team takes a part of it.");
        }

        /// <summary>While nothing happens, all of this costs a few bytes in a packet.</summary>
        [Test]
        public void AQuietMatchPaysOneBitForEveryGroup()
        {
            NetFixture match = Match();
            WorldLayout layout = WorldLayout.Of(match.Level, 6, 150);
            var world = new int[layout.Length];
            WorldQuantizer.Fill(match.Sim, layout, world);
            var data = new byte[4096];
            var sender = new SnapshotSender(layout, new NetSettings());
            sender.Write(data, 1, world, 1);
            sender.OnAck(1, 0);
            sender.Write(data, 4, world, 1);
            int before = WorldLayout.Match.GroupEnds.Length + 6 * (WorldLayout.Survivor.GroupEnds.Length - 1) + 1 + 1;
            Assert.LessOrEqual(sender.LastSurvivorBits - before, 63);
        }

        [Test]
        public void OtherCardsSpecialsOrPlacesAreAnotherGame()
        {
            ulong usual = ConfigHash.Of(new MatchConfig(), NetFixture.CreateRogueStreet());
            Assert.AreEqual(usual, ConfigHash.Of(new MatchConfig(), NetFixture.CreateRogueStreet()));
            foreach (Action<MatchConfig, LevelData> change in new Action<MatchConfig, LevelData>[]
                     {
                         (c, l) => c.Cards.cards = c.Cards.cards.Skip(1).ToArray(), (c, l) => c.Cards.blockCooldown++, (c, l) => c.Roguelite.enabled = false, (c, l) => c.Roguelite.finds = !c.Roguelite.finds,
                         (c, l) => c.Roguelite.voteSeconds++, (c, l) => c.Specials.Mannequin.health++, (c, l) => c.Specials.nights = c.Specials.nights.Skip(1).ToArray(),
                         (c, l) => c.Roguelite.wayGear = c.Roguelite.wayGear.Skip(1).ToArray(), (c, l) => c.Gear.grenadeDamage++, (c, l) => c.Weapons[(int)WeaponId.Revolver].damage++,
                         (c, l) => l.AddFinds(FindKit.Way(3f, 3f)), (c, l) => l.Cabinets = l.Cabinets.Take(1).ToArray(), (c, l) => l.MannequinSpots = l.MannequinSpots.Skip(1).ToArray(), (c, l) => l.ObstacleGroups = 3
                     })
            {
                var config = new MatchConfig();
                LevelData level = NetFixture.CreateRogueStreet();
                change(config, level);
                Assert.AreNotEqual(usual, ConfigHash.Of(config, level));
            }

            var other = new MatchConfig();
            other.Specials.Mannequin.damage++;
            NetFixture match = Match();
            TestClient client = match.Connect(1, config: other);
            match.Seconds(1f);
            Assert.AreEqual((ClientState.Rejected, RejectCode.Config), (client.Net.State, client.Net.RejectCode));
        }

        // Matches --------------------------------------------------------------------------------------------------------

        /// <summary>A player on another machine swaps his gun, and one who comes later sees what lies there now.</summary>
        [Test]
        public void AGunTakenByAClientLiesThereForEverybody()
        {
            LevelData level = NetFixture.CreateRogueStreet();
            level.AddFinds(FindKit.Mat(1.5f, 0.4f), FindKit.Mat(1.9f, 0.4f));
            var match = new NetFixture(crowd: false, level: level, change: c =>
            {
                c.Roguelite.finds = true;
                c.Roguelite.matGuns = new[] { WeaponId.Smg, WeaponId.Axe };
                // The bots leave both to the player, also in the first moments, when nobody has joined yet.
                c.Bot.botPickupRange = 0.01f;
            });
            TestClient client = match.Connect(1, delay: 0.05f, predicts: true);
            match.Seconds(1f);
            Assert.AreEqual(ClientState.Playing, client.Net.State);
            int me = client.Net.SurvivorId;
            foreach (WeaponId gun in new[] { WeaponId.Smg, WeaponId.Axe })
            {
                int pickup = Enumerable.Range(level.FirstFind, 2).Single(i => match.Sim.Pickup(i).Kind == PickupKind.Gun && match.Sim.Pickup(i).Gun.Id == gun);
                WeaponId before = match.Sim.Survivor(me).Primary.Id;
                Assert.AreEqual(gun, client.View.Pickup(pickup).Gun.Id);
                client.Brain.Command.Buttons = CommandButtons.Interact;
                client.Brain.Command.InteractKind = InteractKind.Pickup;
                client.Brain.Command.InteractTargetId = pickup;
                match.Seconds(0.5f);
                client.Brain.Command.Buttons = CommandButtons.Fire;
                match.Seconds(1.5f);
                client.Brain.Command.Buttons = 0;
                match.Seconds(0.5f);
                Assert.AreEqual((gun, before), (match.Sim.Survivor(me).Primary.Id, match.Sim.Pickup(pickup).Gun.Id));
                Assert.AreEqual((gun, before), (client.View.Survivor(me).Primary.Id, client.View.Pickup(pickup).Gun.Id));
                Assert.AreEqual(match.Sim.Survivor(me).Primary.Magazine, client.View.Survivor(me).Primary.Magazine);
                Assert.AreEqual(match.Sim.Survivor(me).Primary.Reserve, client.View.Survivor(me).Primary.Reserve);
                Assert.IsTrue(client.Events.Any(e => e.Type == GameplayEventType.PickupTaken && e.ActorId == me && e.Param == (byte)PickupKind.Gun && e.Amount == (int)gun));
                Assert.IsTrue(client.Events.Any(e => e.Type == GameplayEventType.ShotFired && e.ActorId == me && e.Param == (byte)gun));
            }
            TestClient late = match.Connect(2, plays: false);
            match.Seconds(1f);
            CollectionAssert.AreEquivalent(new[] { WeaponId.Machete, WeaponId.Smg }, Enumerable.Range(level.FirstFind, 2).Select(i => late.View.Pickup(i).Gun.Id));
            for (int i = 0; i < level.Pickups.Count; i++) Assert.AreEqual(match.Sim.Pickup(i).Gun.Id, late.View.Pickup(i).Gun.Id);
            Assert.AreEqual(WeaponId.Axe, late.View.Survivor(me).Primary.Id);
        }

        /// <summary>Everything that can happen to cards, special zombies and drops, seen by a client at every snapshot step.</summary>
        [Test]
        public void CardsSpecialsAndDropsLookTheSameOnEveryMachine()
        {
            NetFixture match = Match(settings: new NetSettings { MaxPacketBytes = 4000 });
            CardSystem cards = match.Sim.Context.Cards;
            var voter = new ScriptedBrain { Human = true };
            match.Sim.SetBrain(0, voter);
            // Never votes, so the time runs down.
            match.Sim.SetBrain(5, new ScriptedBrain { Human = true });
            TestClient client = match.Connect(1, plays: false);
            var seen = new HashSet<string>();
            int compared = 0;
            for (int second = 0; second < 30; second++)
            {
                switch (second)
                {
                    case 1: cards.OpenCabinet(0, 1); break;
                    case 2:
                        match.Special(SpecialKind.Helmet, new Vector3(6f, 0f, 24f));
                        match.Special(SpecialKind.Speaker, new Vector3(-6f, 0f, 22f));
                        match.Special(SpecialKind.Mannequin, new Vector3(2f, 0f, -6f));
                        break;
                    case 3:
                        cards.Give(2, CardId.C01);
                        cards.Give(0, CardId.D5);
                        cards.HandOf(2).LureLeft = 4f;
                        cards.HandOf(2).LureCooldownLeft = 25f;
                        cards.HandOf(3).BlockCooldownLeft = 6f;
                        cards.HandOf(4).WhistleCooldownLeft = 9f;
                        break;
                    case 4: voter.Command = new SurvivorCommand { Card = CardAction.Vote1, CardOffer = match.Sim.Cards.Team.Offer.Number }; break;
                    case 6: cards.OpenCabinet(0, 0); break;
                }
                if (second >= 5 && second < 12) cards.DropAmmo(new Vector3(second * 3f - 20f, 0.2f, second));
                match.Seconds(1f, () =>
                {
                    if (client.View == null || client.View.Match.Tick % 3 != 0 || client.View.Match.Tick < 30) return;
                    AssertSame(match.History[(int)client.View.Match.Tick], client.View);
                    compared++;
                    for (int index = 0; index < client.View.Specials.Capacity; index++)
                        if (client.View.Specials.Get(index).Kind != SpecialKind.None) seen.Add(client.View.Specials.Get(index).Kind.ToString());
                    if (client.View.Cards.Team.Votes != 0) seen.Add("votes");
                    if (client.View.Cards.Team.VoteLeft >= 0f) seen.Add("countdown");
                    if (client.View.Cards.Team.Owned != 0u) seen.Add("team card");
                    if (client.View.Cards.Hand(2).LureLeft > 0f) seen.Add("lure");
                    for (int id = 0; id < client.View.PickupCount; id++)
                        if (client.View.Pickup(id).Kind == PickupKind.AmmoHalf && client.View.Pickup(id).Available) seen.Add("drop " + id);
                });
            }
            Assert.Greater(compared, 500);
            CollectionAssert.IsSupersetOf(seen, new[] { "Helmet", "Speaker", "Mannequin", "votes", "countdown", "team card", "lure", "drop 2", "drop 3", "drop 4", "drop 5" });
        }

        /// <summary>C16: how long the zombie in the light stays slow, on the machine of the one who holds the lamp.</summary>
        [Test]
        public void TheLampOfAPlayerShowsOnHisOwnMachine()
        {
            NetFixture match = Match();
            match.Sim.Context.Cards.Give(1, CardId.C16);
            TestClient client = match.Connect(1);
            for (int i = 0; i < 60 && client.View == null; i++) match.Ticks(1);
            match.Sim.Context.Cards.HandOf(1).LampLeft = match.Config.Cards.lampSlowSeconds;
            float most = 0f;
            match.Ticks(60, () => most = Mathf.Max(most, client.View.Cards.Hand(1).LampLeft));
            Assert.AreEqual(match.Config.Cards.lampSlowSeconds, most, 0.1f);
            Assert.AreEqual(match.Sim.Cards.Hand(1).LampLeft, client.View.Cards.Hand(1).LampLeft, 0.2f, "It runs down there too.");
            Assert.IsTrue(CardRules.Has(client.View, 1, CardId.C16));
        }

        /// <summary>
        /// The two baskets, the charge and the last discharge at every snapshot step, and every event about them once and with all that
        /// is in it. A charge and a brace are told before they are shown: whoever is far from the host needs that time to get away.
        /// </summary>
        [Test]
        public void TheCableAndThePorterLookTheSameOnFiveOtherMachines([Values(false, true)] bool badLines)
        {
            var match = new NetFixture(crowd: false, settings: new NetSettings { MaxPacketBytes = 4000 }, level: NetFixture.CreateRogueStreet(), invulnerable: false,
                change: c => (c.Director.openingGraceSeconds, c.Director.initialWanderers) = (1000f, 0));
            match.Sim.SetBrain(0, new ScriptedBrain { Human = true });
            TestClient[] clients = Enumerable.Range(1, 5).Select(peer => badLines ? match.Connect(peer, 0.02f * peer, 0.02f * peer, 0.01f * peer, 0.1f) : match.Connect(peer)).ToArray();
            match.Seconds(2f);
            Assert.IsTrue(clients.All(c => c.Net.State == ClientState.Playing));
            uint since = match.Sim.Match.Tick;
            var seen = new HashSet<string>();
            var early = new List<int>();
            foreach (TestClient client in clients)
                client.Net.GameplayEventRaised += e => { if (e.Type == GameplayEventType.SpecialWindup) early.Add((int)e.Tick - (int)client.View.Match.Tick); };
            void Watch(float seconds) => match.Seconds(seconds, () =>
            {
                // With packets missing a step may be shown that nobody has sent.
                if (badLines) return;
                foreach (TestClient client in clients.Where(c => c.View.Match.Tick % 3 == 0))
                {
                    AssertSame(match.History[(int)client.View.Match.Tick], client.View);
                    for (int index = 0; index < client.View.Specials.Capacity; index++)
                    {
                        SpecialState special = client.View.Specials.Get(index);
                        if (special.Kind == SpecialKind.None) continue;
                        seen.Add(special.Kind + " " + special.Phase);
                        if (special.Kind == SpecialKind.Porter && special.PartHealth > 0 != special.OtherPartHealth > 0) seen.Add("one basket");
                    }
                }
            });
            void Hit(int slot, HitZone zone) => match.Sim.Damage.DamageZombie(new ZombieHandle((ushort)slot, match.Sim.Zombies.Get(slot).Generation),
                new DamageInfo { Source = DamageSource.Survivor, SourceId = 2, Weapon = WeaponId.Rifle, Zone = zone, Amount = 1000, Direction = Vector3.forward });

            int cable = match.Special(SpecialKind.Cable, new Vector3(3f, 0f, 8f));
            Watch(3f);
            Hit(cable, HitZone.Body);
            Watch(1.5f);
            int porter = match.Special(SpecialKind.Porter, new Vector3(3.75f, 0f, 5f));
            for (int i = 0; i < 60 * 6 && !match.Events.Any(e => e.Type == GameplayEventType.PorterSweep); i++) match.Ticks(1);
            Watch(1f);
            for (int basket = 0; basket < 2; basket++)
            {
                ZombieState body = match.Sim.Zombies.Get(porter);
                Vector3 at = PorterBaskets.Center(body.Position, body.Yaw, match.Sim.Specials.Get(match.Sim.Specials.IndexOf(porter)), basket, match.Config.Specials), from = at + (at - body.Position).normalized * 3f;
                from.y = at.y;
                Assert.AreEqual(porter, match.Sim.Context.Horde.RaycastNearest(from, (at - from).normalized, 10f, out HitZone zone, out _));
                Hit(porter, zone);
                Watch(1f);
            }
            Hit(porter, HitZone.Body);
            Watch(2f);

            var kinds = new[]
            {
                GameplayEventType.SpecialWindup, GameplayEventType.ShockArc, GameplayEventType.ShockBurst, GameplayEventType.PorterSweep, GameplayEventType.SurvivorThrown,
                GameplayEventType.SpecialPartHit, GameplayEventType.SpecialPartBroken, GameplayEventType.SpecialKilled
            };
            foreach (GameplayEventType kind in kinds)
            {
                GameplayEvent[] sent = match.Events.Where(e => e.Type == kind && e.Tick > since).ToArray();
                Assert.IsNotEmpty(sent, kind.ToString());
                foreach (TestClient client in clients)
                {
                    GameplayEvent[] heard = client.Events.Where(e => e.Type == kind && e.Tick > since).ToArray();
                    CollectionAssert.AreEqual(sent.Select(e => (e.Tick, e.ActorId, e.TargetId, e.Amount, e.Param, e.Param2)), heard.Select(e => (e.Tick, e.ActorId, e.TargetId, e.Amount, e.Param, e.Param2)), kind.ToString());
                    for (int i = 0; i < sent.Length; i++)
                    {
                        Assert.Less(Vector3.Distance(sent[i].Position, heard[i].Position) + Vector3.Distance(sent[i].Direction, heard[i].Direction), 0.05f, kind.ToString());
                        Assert.AreEqual(sent[i].Value, heard[i].Value, 0.01f, kind.ToString());
                    }
                }
            }
            Assert.Greater(early.Min(), 0, "Told before it is shown.");
            if (!badLines) CollectionAssert.IsSupersetOf(seen, new[] { "Cable Active", "Cable Windup", "Cable Dying", "Porter Active", "Porter Windup", "Porter Broken", "one basket" });
        }

        /// <summary>The state itself brings everything; what happened before is not told again.</summary>
        [Test]
        public void WhoeverJoinsMidMatchSeesTheCardsAndTheHelmets()
        {
            NetFixture match = Match();
            for (int id = 0; id < 6; id++) match.Sim.Context.Cards.Give(id, id % 2 == 0 ? CardId.C07 : CardId.C15);
            match.Sim.Context.Cards.OpenCabinet(0, 0);
            match.Special(SpecialKind.Helmet, new Vector3(0f, 0f, 70f));
            int bare = match.Special(SpecialKind.Helmet, new Vector3(5f, 0f, 70f));
            match.Sim.Context.Cards.DropAmmo(new Vector3(3f, 0f, 3f));
            match.Ticks(2);
            match.Sim.Context.Horde.ApplyShove(new ZombieHandle((ushort)bare, match.Sim.Zombies.Get(bare).Generation), Vector3.forward, 1f, 0.5f);
            match.Seconds(4f);

            TestClient client = match.Connect(1, 0.05f, 0.075f, 0.02f, plays: false);
            for (int i = 0; i < 60 && client.View == null; i++) match.Ticks(1);
            int checks = 0;
            match.Ticks(30, () =>
            {
                uint tick = client.View.Match.Tick;
                if (tick % 3 != 0 || client.Net.Receiver.Get(client.Net.Receiver.Newest).Tick < tick) return;
                NetFixture.Truth truth = match.History[(int)tick];
                for (int id = 0; id < 6; id++) Assert.AreEqual(truth.Hands[id].Owned, client.View.Cards.Hand(id).Owned);
                Assert.AreEqual((truth.Team.Offer, truth.Team.OpenedCabinets), (client.View.Cards.Team.Offer, client.View.Cards.Team.OpenedCabinets));
                for (int index = 0; index < truth.Specials.Length; index++)
                    Assert.AreEqual((truth.Specials[index].Kind, truth.Specials[index].Phase), (client.View.Specials.Get(index).Kind, client.View.Specials.Get(index).Phase));
                checks++;
            });
            Assert.Greater(checks, 5);
            Assert.AreEqual(SpecialPhase.Broken, client.View.Specials.Get(client.View.Specials.IndexOf(bare)).Phase);
            Assert.IsTrue(client.View.Pickup(2).Available);
            Assert.IsFalse(client.Events.Any(e => e.Type == GameplayEventType.CabinetOpened || e.Type == GameplayEventType.SpecialSpawned), "Old news.");
        }

        [Test]
        public void APickOverABadLineCountsOnce()
        {
            NetFixture match = Match();
            TestClient client = match.Connect(1, 0.2f, 0.075f, 0.03f);
            match.Seconds(2f);
            int id = client.Net.SurvivorId;
            CardOffer offer = client.View.Cards.Hand(id).Offer;
            Assert.AreEqual(match.Sim.Cards.Hand(id).Offer, offer);
            Assert.Greater(offer.Number, 0);

            // Without a stop: the simulation answers to the press, whatever arrives twice or is held.
            client.Brain.Command = new SurvivorCommand { Card = CardAction.Take2, CardOffer = offer.Number };
            match.Ticks(1);
            client.Brain.Command = default;
            match.Seconds(2f);
            Assert.AreEqual(1, match.Events.Count(e => e.Type == GameplayEventType.CardTaken && e.ActorId == id));
            Assert.AreEqual(1, client.Events.Count(e => e.Type == GameplayEventType.CardTaken && e.ActorId == id && e.Param == (byte)offer.B));
            Assert.AreEqual(1u << (int)offer.B, client.View.Cards.Hand(id).Owned);
            Assert.AreEqual(0, client.View.Cards.Hand(id).Offer.Number);

            // The offer is gone, and so is whatever a changed client asks for.
            foreach (CardAction action in new[] { CardAction.Take1, CardAction.Reroll, CardAction.Vote3 })
            {
                client.Brain.Command = new SurvivorCommand { Card = action, CardOffer = offer.Number };
                match.Ticks(1);
                client.Brain.Command = default;
                match.Seconds(1f);
            }
            Assert.AreEqual(3, client.Events.Count(e => e.Type == GameplayEventType.CommandRejected && e.ActorId == id && e.Param == (byte)RejectReason.CardGone));
            Assert.AreEqual(1u << (int)offer.B, match.Sim.Cards.Hand(id).Owned);
        }

        [Test]
        public void PlayersOnTwoMachinesVoteAndSeeEachOthersVote()
        {
            NetFixture match = Match();
            TestClient first = match.Connect(1, 0.05f, 0.05f, 0.02f), second = match.Connect(2, 0.05f, 0.05f, 0.02f);
            match.Sim.Context.Cards.OpenCabinet(0, 0);
            match.Seconds(1f);
            CardOffer offer = second.View.Cards.Team.Offer;
            Assert.AreEqual(match.Sim.Cards.Team.Offer, offer);
            first.Brain.Command = new SurvivorCommand { Card = CardAction.Vote2, CardOffer = offer.Number };
            match.Seconds(1f);
            Assert.AreEqual(2, second.View.Cards.Team.VoteOf(first.Net.SurvivorId));
            Assert.Less(match.Sim.Cards.Team.VoteLeft, match.Config.Roguelite.voteSeconds - 0.5f);
            Assert.AreEqual(match.Sim.Cards.Team.VoteLeft, second.View.Cards.Team.VoteLeft, 0.35f);
            second.Brain.Command = new SurvivorCommand { Card = CardAction.Vote2, CardOffer = offer.Number };
            match.Seconds(1f);
            foreach (TestClient client in new[] { first, second })
            {
                Assert.AreEqual(1u << (int)offer.B, client.View.Cards.Team.Owned);
                Assert.AreEqual((byte)offer.B, client.Events.Single(e => e.Type == GameplayEventType.TeamCardTaken).Param);
            }
        }

        /// <summary>A command that is skipped to keep the queue short still brings its card.</summary>
        [Test]
        public void APickIsNotLostWhenTheQueueShrinks()
        {
            var brain = new RemoteBrain(new NetSettings());
            var context = new BrainContext(Match().Sim, 1, SimTime.TickSeconds);
            var packet = new InputPacket { Count = 1 };
            var picks = new List<int>();
            void Send(uint number)
            {
                packet.NewestCommand = number;
                packet.Commands[0] = number % 10 == 0 ? new SurvivorCommand { Card = CardAction.Take3, CardOffer = (byte)(number / 10 % 15 + 1) } : default;
                brain.Receive(packet);
            }
            for (uint number = 1; number <= 40; number++) Send(number);
            for (uint number = 41; number <= 2400; number++)
            {
                SurvivorCommand command = brain.Think(context);
                if (command.Card != CardAction.None) picks.Add(command.CardOffer);
                Send(number);
            }
            Assert.LessOrEqual(brain.Depth, 4);
            Assert.GreaterOrEqual(picks.Count, 2400 / 10 - 1);
            for (int i = 1; i < picks.Count; i++) Assert.AreEqual(picks[i - 1] % 15 + 1, picks[i]);
        }

        /// <summary>The client works out its own reloads and pushes with the cards it was told about, so the host has nothing to correct.</summary>
        [Test]
        public void OnesOwnReloadsAndPushesFollowTheCardsAtOnce()
        {
            NetFixture match = Match();
            TestClient client = match.Connect(1, 0f, 0.075f, 0.02f, predicts: true);
            match.Seconds(2f);
            int id = client.Net.SurvivorId;
            // The others stand next to the player, who takes their magazines. Without the card that forbids to reload early.
            for (int other = 0; other < 6; other++) if (other != id) match.Sim.SetBrain(other, new ScriptedBrain());
            foreach (CardId card in CardKit.Personal.Concat(CardKit.Team)) if (card != CardId.C14) match.Sim.Context.Cards.Give(id, card);
            match.Seconds(1f);
            int before = client.Net.Prediction.Corrections, reloads = 0;
            for (int round = 0; round < 8; round++)
            {
                client.Brain.Command = new SurvivorCommand { Yaw = 45f * round, Move = new Vector2(0f, round % 2 == 0 ? 0.2f : -0.2f), Buttons = CommandButtons.Fire };
                match.Seconds(0.5f);
                client.Brain.Command.Buttons = CommandButtons.Reload;
                match.Ticks(4);
                client.Brain.Command.Buttons = CommandButtons.None;
                match.Seconds(3f);
                client.Brain.Command.Buttons = CommandButtons.Shove;
                match.Ticks(4);
                client.Brain.Command.Buttons = CommandButtons.Sprint;
                match.Seconds(1f);
            }
            reloads = match.Events.Count(e => e.Type == GameplayEventType.ReloadFinished && e.ActorId == id);
            int fast = match.Events.Count(e => e.Type == GameplayEventType.ReloadStarted && e.ActorId == id && e.Value < match.Config.Weapons[(int)WeaponId.Rifle].reloadSeconds * 0.9f);
            Console.WriteLine("reloads " + reloads + " (" + fast + " fast), corrections " + (client.Net.Prediction.Corrections - before) + ", largest " + (client.Net.Prediction.LargestCorrection * 100f).ToString("0") + " cm");
            Assert.GreaterOrEqual(reloads, 6);
            Assert.AreEqual(reloads, client.Events.Count(e => e.Type == GameplayEventType.ReloadFinished && e.ActorId == id));
            Assert.Greater(fast, 0, "No card had anything to do with it.");
            Assert.LessOrEqual(client.Net.Prediction.Corrections - before, 4);
        }

        // The mannequin -------------------------------------------------------------------------------------------------

        /// <summary>One player far away and a mannequin behind that player's back. The others are dead.</summary>
        private static NetFixture Alone(float loss, float delay, out TestClient client, out int slot)
        {
            NetFixture match = Match(invulnerable: false);
            client = match.Connect(1, loss, delay, 0.02f, predicts: true);
            match.Seconds(1.5f);
            int self = client.Net.SurvivorId;
            for (int id = 0; id < 6; id++)
                for (int i = 0; i < 300 && id != self && match.Sim.Survivor(id).Life != LifeState.Dead; i++)
                    match.Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Zombie, Amount = 100 });
            Vector3 player = match.Sim.Survivor(self).Position;
            slot = match.Special(SpecialKind.Mannequin, player + Vector3.back * 7.5f, 0f);
            // A bullet wakes it, whatever the director thinks of the state of this team.
            match.Sim.Damage.DamageZombie(new ZombieHandle((ushort)slot, match.Sim.Zombies.Get(slot).Generation),
                new DamageInfo { Source = DamageSource.Survivor, SourceId = self, Weapon = WeaponId.Rifle, Amount = 1, Direction = Vector3.back });
            return match;
        }

        private static Vector3 Shown(TestClient client, int slot)
        {
            ZombieState zombie = client.View.Zombies.Get(slot);
            return Vector3.Lerp(zombie.PrevPosition, zombie.Position, client.Net.InterpolationAlpha);
        }

        /// <summary>
        /// The player turns round while it comes: from the first frame that shows it, it must not move on that screen, and the
        /// host must have it where the player sees it.
        /// </summary>
        [TestCase(0.03f)]
        [TestCase(0.075f)]
        [TestCase(0.15f)]
        public void AMannequinStandsStillForAPlayerFarAway(float delay)
        {
            NetFixture match = Alone(0f, delay, out TestClient client, out int slot);
            int self = client.Net.SurvivorId;
            Vector3 start = match.Sim.Zombies.Get(slot).Position;
            for (int i = 0; i < 300 && Vector3.Distance(match.Sim.Zombies.Get(slot).Position, start) < 3f; i++) match.Ticks(1);
            Assert.GreaterOrEqual(Vector3.Distance(match.Sim.Zombies.Get(slot).Position, start), 3f, "It never came.");

            client.Brain.Command.Yaw = 180f;
            Vector3? first = null;
            float slide = 0f, step = 0f, apart = 0f;
            Vector3 before = default;
            match.Seconds(2f, () =>
            {
                Vector3 now = Shown(client, slot);
                if (first == null)
                {
                    if (Mathf.Abs(Mathf.DeltaAngle(client.View.Survivor(self).Yaw, 180f)) > 1f) return;
                    first = before = now;
                }
                slide = Mathf.Max(slide, Vector3.Distance(first.Value, now));
                step = Mathf.Max(step, Vector3.Distance(before, now));
                before = now;
            });
            apart = Vector3.Distance(before, match.Sim.Zombies.Get(slot).Position);
            Console.WriteLine("one way " + delay + " s: slides " + (slide * 100f).ToString("0.0") + " cm while watched, largest step " + (step * 100f).ToString("0.0") + " cm, host and screen " + (apart * 100f).ToString("0.0") + " cm apart");
            Assert.AreNotEqual(LifeState.Dead, match.Sim.Survivor(self).Life);
            Assert.Less(slide, 0.02f);
            Assert.Less(apart, 0.15f);
            Assert.AreEqual(1 << self, client.View.Specials.Get(client.View.Specials.IndexOf(slot)).Watchers);
        }

        /// <summary>
        /// Half a minute of walking away from it, looking back now and then with the turns of a real hand: whenever it is in the
        /// picture, it stands, and in between it comes after the player.
        /// </summary>
        [TestCase(0f, 0.075f, 1ul)]
        [TestCase(0.05f, 0.075f, 2ul)]
        [TestCase(0.05f, 0.15f, 3ul)]
        [TestCase(0.2f, 0.1f, 4ul)]
        public void AMannequinNeverMovesInThePictureHoweverThePlayerLooksAround(float loss, float delay, ulong seed)
        {
            NetFixture match = Alone(loss, delay, out TestClient client, out int slot);
            int self = client.Net.SurvivorId, looks = 0, frames = 0, putBack = 0;
            var random = new SimRandom(seed, RandomStream.Bot);
            float yaw = 0f, left = 0.5f, worstStep = 0f, worstSlide = 0f, slide = 0f, walked = 0f;
            bool looking = false, visible = false;
            Vector3 before = Shown(client, slot), hostBefore = match.Sim.Zombies.Get(slot).Position;
            match.Seconds(30f, () =>
            {
                match.Sim.Context.Survivors[self].Health = 100;
                Vector3 host = match.Sim.Zombies.Get(slot).Position;
                if (Vector3.Distance(host, hostBefore) > 0.3f) putBack++;
                hostBefore = host;
                Vector3 now = Shown(client, slot), way = now - client.View.Survivor(self).Position;
                float there = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                if ((left -= SimTime.TickSeconds) <= 0f)
                {
                    looking = !looking;
                    left = looking ? random.Range(0.05f, 0.9f) : random.Range(0.1f, 1.6f);
                }
                yaw += Mathf.Clamp(Mathf.DeltaAngle(yaw, looking ? there : there + 180f), -12f, 12f);
                client.Brain.Command.Yaw = yaw;
                client.Brain.Command.Move = new Vector2(0f, looking ? -1f : 1f);
                client.Brain.Command.Buttons = looking ? CommandButtons.None : CommandButtons.Sprint;

                bool sees = Mathf.Abs(Mathf.DeltaAngle(client.View.Survivor(self).Yaw, there)) < 50f;
                float step = Vector3.Distance(before, now);
                before = now;
                walked += step;
                if (sees && visible)
                {
                    frames++;
                    worstStep = Mathf.Max(worstStep, step);
                    worstSlide = Mathf.Max(worstSlide, slide += step);
                }
                else slide = 0f;
                if (sees && !visible) looks++;
                visible = sees;
            });
            Console.WriteLine("loss " + loss + ", one way " + delay + " s: " + looks + " looks, " + frames + " frames, walked " + walked.ToString("0.0") + " m, worst step in the picture " +
                (worstStep * 100f).ToString("0.0") + " cm, worst slide of one look " + (worstSlide * 100f).ToString("0.0") + " cm, put back " + putBack + " times, now " +
                (Vector3.Distance(before, hostBefore) * 100f).ToString("0") + " cm from the host's");
            Assert.AreEqual(SpecialKind.Mannequin, match.Sim.Specials.Get(match.Sim.Specials.IndexOf(slot)).Kind);
            Assert.Greater(looks, 8);
            Assert.Greater(walked, 20f);
            Assert.Greater(putBack, 5, "It stood every time, so this test shows nothing.");
            Assert.Less(worstStep, 0.02f);
            Assert.Less(worstSlide, 0.05f);
        }

        /// <summary>What zombies do because of a card or a special one comes out the same when the host has a real crowd.</summary>
        [Test]
        public void AFullMatchWithEverythingStaysUnderThePacketLimit()
        {
            NetFixture match = Match(crowd: true);
            TestClient client = match.Connect(1, 0.1f, 0.075f, 0.03f);
            for (int i = 0; i < 20; i++)
            {
                if (i == 3) match.Sim.Context.Cards.OpenCabinet(0, 0);
                if (i == 8) match.Sim.Context.Cards.OpenCabinet(0, 1);
                match.Sim.Context.Cards.DropAmmo(new Vector3(i, 0f, i * 2f));
                match.Seconds(1f);
            }
            Assert.LessOrEqual(client.Down.Largest, match.Settings.MaxPacketBytes);
            Assert.LessOrEqual(client.Up.Largest, NetProtocol.MaxClientPacketBytes);
            Assert.AreEqual(match.Sim.Cards.Team.OpenedCabinets, client.View.Cards.Team.OpenedCabinets);
        }
    }
}
