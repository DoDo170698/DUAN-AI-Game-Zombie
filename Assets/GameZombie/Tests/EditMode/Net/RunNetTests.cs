using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>A run of a whole room: one host and its guests, each of whom loads every stage on his own.</summary>
    public partial class RunNetTests
    {
        private const float Frame = SimTime.TickSeconds;
        private static readonly Vector3 Radio = new Vector3(20f, 0f, 139.9f), Room = new Vector3(0f, 0f, 140f);

        /// <summary>A machine that does what RoomFlow and MatchSession do.</summary>
        private sealed class Guest
        {
            public Wire Wire; public RoomClient Room; public ScriptedBrain Brain = new ScriptedBrain { Human = true };
            public float LoadSeconds = 0.5f, Left; public int Round = -1, Loads;
            public readonly List<GameplayEvent> Events = new List<GameplayEvent>();
            public NetClient Net => Room.Match;
            public IMatchView View => Room.Match?.View;
        }

        private sealed class Party
        {
            public readonly MatchConfig Config = new MatchConfig();
            public readonly Wire Wire = new Wire();
            public readonly RoomHost Host;
            public readonly List<Guest> Guests = new List<Guest>();
            public readonly ScriptedBrain Me = new ScriptedBrain { Human = true };
            public readonly List<GameplayEvent> Events = new List<GameplayEvent>();
            public MatchSimulation Sim;
            public FakeMotor[] Motors;
            /// <summary>Where somebody is kept, by survivor.</summary>
            public readonly Dictionary<int, Vector3> Pinned = new Dictionary<int, Vector3>();
            public Action BeforeTick;
            public DebugOptions Debug = new DebugOptions { Invulnerable = true };
            private readonly Dictionary<int, Wire> _wires = new Dictionary<int, Wire>();
            private readonly float _delay, _loss;
            private RunCarry _next;
            private float _load, _over;
            private int _number = 1;

            public Party(float delay = 0.05f, float loss = 0.02f, NetSettings settings = null)
            {
                (_delay, _loss) = (delay, loss);
                Config.Run.enabled = true;
                // Nobody fights on the way here, and nothing is said to be left there.
                foreach (StageNumbers stage in Config.Run.stages) stage.wayZombies = 0;
                Wire.Other = peer => _wires.TryGetValue(peer, out Wire wire) ? wire : null;
                Host = new RoomHost(new PoorLine(Wire, delay, loss, delay * 0.2f, 99), 7ul, Config.Bot, "Lan", WeaponId.Rifle, settings);
            }

            public Guest Enter(string name, float loadSeconds = 0.5f, ulong ticket = 0ul)
            {
                var guest = new Guest { LoadSeconds = loadSeconds, Wire = new Wire { Other = _ => Wire, Number = _number } };
                _wires[_number++] = guest.Wire;
                guest.Room = new RoomClient(Line(guest), 7ul, name, WeaponId.Rifle, ticket);
                Guests.Add(guest);
                return guest;
            }

            private readonly Dictionary<Guest, PoorLine> _lines = new Dictionary<Guest, PoorLine>();
            private PoorLine Line(Guest guest) => _lines[guest] = new PoorLine(guest.Wire, _delay, _loss, _delay * 0.2f, guest.Wire.Number);

            private LevelData Level(RunStage stage) => stage.Stage + 1 < Config.Run.stages.Count ? NetFixture.CreateRogueStreet() : NetFixture.CreateBossStreet();

            private static FlatWorld World(LevelData level)
            {
                var world = new FlatWorld();
                foreach (GateDef gate in level.Gates) world.GateBlockers[gate.Id] = new Bounds(gate.Center, gate.Size);
                return world;
            }

            /// <summary>Calls everybody into the stage and loads it here.</summary>
            public void Start(RunCarry carry)
            {
                Host.StartMatch(RunStage.Of(carry));
                Sim = null;
                _next = carry;
                _load = 1f;
                _over = 0f;
                Pinned.Clear();
            }

            private void Open()
            {
                LevelData level = Level(RunStage.Of(_next));
                FlatWorld world = World(level);
                Motors = Enumerable.Range(0, 6).Select(i => new FakeMotor(world)).ToArray();
                Sim = new MatchSimulation(new MatchSetup { Seed = 1, Carry = _next, AutoPlay = true, Debug = Debug }, Config, level, world, world, world, Motors);
                Sim.SetBrain(0, Me);
                Host.OpenMatch(Sim, Sim.SetBrain, Me);
            }

            public void Run(float seconds, Action afterEach = null)
            {
                for (int i = 0; i < seconds / Frame; i++) Step(afterEach);
            }

            public void Until(Func<bool> done, float most, Action afterEach = null)
            {
                for (int i = 0; !done(); i++)
                {
                    Assert.Less(i * Frame, most, "It takes too long.");
                    Step(afterEach);
                }
            }

            private void Step(Action afterEach)
            {
                Host.Update(Frame);
                if (Sim == null && _next != null && (_load -= Frame) <= 0f) Open();
                if (Sim != null && Host.Holds) Host.AfterTick();
                else if (Sim != null)
                {
                    foreach (KeyValuePair<int, Vector3> pin in Pinned) Place(pin.Key, pin.Value);
                    BeforeTick?.Invoke();
                    Sim.Tick();
                    foreach (GameplayEvent e in Sim.Events)
                    {
                        Host.OnGameplayEvent(e);
                        Events.Add(e);
                    }
                    Host.AfterTick();
                    if (Sim.Match.Result == MatchResult.StageCleared && (_over += Frame) > 1f) Start(Sim.Carry);
                }
                foreach (Guest guest in Guests) Step(guest);
                afterEach?.Invoke();
            }

            private void Step(Guest guest)
            {
                guest.Room.Update(Frame);
                RoomState room = guest.Room.Room;
                if (guest.Room.State != RoomClientState.Inside || room.Phase != RoomPhase.Match) return;
                if (guest.Round != room.Round)
                {
                    guest.Round = room.Round;
                    guest.Left = guest.LoadSeconds;
                    guest.Room.Match = null;
                }
                if (guest.Room.Match == null && (guest.Left -= Frame) <= 0f)
                {
                    guest.Loads++;
                    LevelData level = Level(room.Run);
                    FlatWorld world = World(level);
                    guest.Room.Match = new NetClient(Config, level, (packet, length) => _lines[guest].Send(0, packet, length), guest.Room.Ticket, round: room.Round, stage: room.Run);
                    guest.Room.Match.PredictSelf(world, id => new FakeMotor(world));
                    guest.Room.Match.GameplayEventRaised += guest.Events.Add;
                    guest.Brain.Command = default;
                    guest.Room.Match.SetLocalBrain(guest.Brain);
                }
                guest.Room.Match?.Update(Frame);
            }

            public void Place(int id, Vector3 position)
            {
                Motors[id].Teleport(position);
                ref SurvivorState s = ref Sim.Context.Survivors[id];
                s.Position = s.PrevPosition = position;
                s.Velocity = Vector3.zero;
            }

            public void Down(int id)
            {
                Sim.Context.Debug.Invulnerable = false;
                Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Zombie, Amount = 200 });
                Sim.Context.Debug.Invulnerable = true;
                Assert.AreEqual(LifeState.Downed, Sim.Survivor(id).Life);
            }

            public void Kill(int id)
            {
                Sim.Context.Debug.Invulnerable = false;
                for (int i = 0; i < 200 && Sim.Survivor(id).Life != LifeState.Dead; i++)
                    Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Zombie, Amount = Sim.Survivor(id).Life == LifeState.Healthy ? 200 : 1 });
                Sim.Context.Debug.Invulnerable = true;
            }

            /// <summary>The largest packet of the host since the last time.</summary>
            public int Largest()
            {
                int largest = Wire.LargestAnswer;
                Wire.LargestAnswer = 0;
                return largest;
            }

            public bool AllSee(Func<IMatchView, bool> what) => Guests.All(guest => guest.View != null && guest.Net.Begun && what(guest.View));
        }

        private static SurvivorCommand Hold(InteractKind kind, int target = 0) =>
            new SurvivorCommand { Buttons = CommandButtons.Interact, InteractKind = kind, InteractTargetId = target };

        /// <summary>From the start of a stage to its safe room. One guest throws the breaker, the other shuts the door.</summary>
        private static void PlayStage(Party party, Guest breaker, Guest door)
        {
            party.Until(() => party.Sim != null && !party.Host.Holds && breaker.Net != null && breaker.Net.Begun, 10f);
            for (int id = 0; id < 6; id++) party.Pinned[id] = Radio + new Vector3(0.6f * (id % 3 - 1f), 0f, -0.3f - 0.6f * (id / 3));
            party.Run(0.5f);
            breaker.Brain.Command = Hold(InteractKind.HoldBreaker);
            party.Until(() => party.Sim.Match.Phase == MatchPhase.Holdout, 5f);
            breaker.Brain.Command = default;
            party.Run(5f);
            Assert.IsTrue(party.AllSee(view => view.Match.Phase == MatchPhase.Holdout && view.Run.State.DoorProgress == 0f));
            party.Until(() => RunRules.DoorIsOpen(party.Sim), 120f);
            party.Run(0.5f);
            Assert.IsTrue(party.AllSee(view => RunRules.DoorIsOpen(view) && view.Run.State.Outside == 63));
            for (int id = 0; id < 6; id++) party.Pinned[id] = Room + new Vector3((id % 3 - 1f) * 0.6f, 0f, 0.8f - 0.6f * (id / 3));
            party.Run(0.5f);
            Assert.IsTrue(party.AllSee(view => view.Run.State.Outside == 0));
            door.Brain.Command = Hold(InteractKind.CloseSafeDoor);
            party.Until(() => party.Sim.Match.Phase == MatchPhase.SafeRoom, 5f);
            door.Brain.Command = default;
        }

        /// <summary>Everybody takes all cards and then road B, with nothing but commands.</summary>
        private static void Leave(Party party, int stage)
        {
            for (int id = 0; id < 6; id++) party.Pinned[id] = Room + new Vector3(1f + (id % 3 - 1f) * 0.6f, 0f, 1.7f - 0.6f * (id / 3));
            party.Run(0.5f);
            RunViewState host = ((IMatchView)party.Sim).Run.State;
            Assert.IsTrue(party.AllSee(view => view.Run.State.OfferA.Equals(host.OfferA) && view.Run.State.OfferB.Equals(host.OfferB) && host.OfferA.Mark != host.OfferB.Mark));
            int frame = 0;
            bool everySawVotes = false;
            party.Until(() => party.Sim != null && !party.Host.Holds && ((IMatchView)party.Sim).Run.State.Stage == stage, 60f, () =>
            {
                frame++;
                if (party.Sim == null) return;
                party.Me.Command = Choose(party.Sim, 0, frame);
                foreach (Guest guest in party.Guests)
                    if (guest.View != null) guest.Brain.Command = Choose(guest.View, guest.Net.SurvivorId, frame);
                everySawVotes |= party.AllSee(view => view.Run.State.Votes != 0);
            });
            Assert.IsTrue(everySawVotes);
            Assert.Less(frame * Frame, 40f, "Nobody had to wait for the clock.");
            party.Until(() => party.AllSee(view => view.Run.State.Stage == stage), 10f);
            foreach (Guest guest in party.Guests) guest.Brain.Command = default;
        }

        private static SurvivorCommand Choose(IMatchView view, int id, int frame)
        {
            if (view.Match.Phase != MatchPhase.SafeRoom || frame % 30 < 15) return default;
            HandState hand = view.Cards.Hand(id);
            if (hand.Turns > 0) return new SurvivorCommand { Card = CardAction.Take1, CardOffer = hand.Offer.Number };
            if (view.Cards.Team.Turns > 0 && view.Cards.Team.VoteOf(id) == 0) return new SurvivorCommand { Card = CardAction.Vote1, CardOffer = view.Cards.Team.Offer.Number };
            return (view.Run.State.Votes >> 2 * id & 3) == 0 ? Hold(InteractKind.TakeRoad, 1) : default;
        }

        private static void AssertSame(Party party)
        {
            IMatchView host = party.Sim;
            foreach (Guest guest in party.Guests)
            {
                IMatchView view = guest.View;
                Assert.AreEqual((host.Match.Seed, host.Run.State.Seed, host.Run.State.Stage, host.Run.State.Plan, host.Match.Phase, host.Match.Result),
                    (view.Match.Seed, view.Run.State.Seed, view.Run.State.Stage, view.Run.State.Plan, view.Match.Phase, view.Match.Result));
                Assert.AreEqual((host.Cards.Team.Owned, host.Match.ZombiesKilled), (view.Cards.Team.Owned, view.Match.ZombiesKilled));
                for (int id = 0; id < 6; id++)
                {
                    SurvivorState a = host.Survivor(id), b = view.Survivor(id);
                    Assert.AreEqual((a.IsHuman, a.Life, a.Health, a.Medkits, a.Primary.Id, a.Primary.Magazine, a.Primary.Reserve, a.Stats.Kills),
                        (b.IsHuman, b.Life, b.Health, b.Medkits, b.Primary.Id, b.Primary.Magazine, b.Primary.Reserve, b.Stats.Kills), "Survivor " + id);
                    Assert.AreEqual((host.Cards.Hand(id).Owned, host.Cards.Hand(id).Turns), (view.Cards.Hand(id).Owned, view.Cards.Hand(id).Turns));
                    Assert.Less(Vector3.Distance(a.Position, b.Position), 0.1f, "Survivor " + id);
                }
                Assert.AreEqual(MatchLayout.Of(host).ObstacleGroup, MatchLayout.Of(view).ObstacleGroup);
                CollectionAssert.AreEqual(MatchLayout.Of(host).LiveMannequins, MatchLayout.Of(view).LiveMannequins, "Which kinds a stage shows follows from the run as well.");
            }
        }

        [Test]
        public void SixMachinesPlayTwoStagesOnABadLineAndOneComesBack()
        {
            var party = new Party();
            foreach (string name in new[] { "Mai", "Hùng", "Vinh", "Tú" }) party.Enter(name);
            Guest slow = party.Enter("Sơn", loadSeconds: 3f), gone = party.Guests[2];
            party.Until(() => party.Host.State.People == 6, 3f);
            party.Start(RunCarry.Begin(7));

            party.Until(() => party.Sim != null, 3f);
            party.Run(1f);
            Assert.AreEqual((true, 0u), (party.Host.Holds, party.Sim.Match.Tick), "Nobody starts without the slow one.");
            Assert.IsFalse(party.Guests[0].Net.Begun);
            party.Until(() => !party.Host.Holds, 4f);
            Assert.AreEqual(1, slow.Loads);
            party.Run(1f);
            Assert.IsTrue(party.AllSee(view => view.Match.Tick > 20u));
            Assert.Less(party.Guests.Max(guest => guest.Net.ViewDelay), 0.25f, "Standing still says nothing about the line.");
            int seat = gone.Room.Seat;
            Assert.IsTrue(party.Sim.Survivor(seat).IsHuman);

            ulong ticket = gone.Room.Ticket;
            gone.Room.Dispose();
            party.Guests.Remove(gone);
            party.Run(0.5f);
            Assert.AreEqual((SeatHolder.Bot, false), (party.Host.State.Seats[seat].Holder, party.Sim.Survivor(seat).IsHuman));

            party.Largest();
            PlayStage(party, party.Guests[0], party.Guests[1]);
            Console.WriteLine("stage: largest packet " + party.Largest() + " B");
            party.Run(2f);
            Console.WriteLine("the door shuts, safe room: largest packet " + party.Largest() + " B");
            AssertSame(party);
            Leave(party, 1);
            Console.WriteLine("cards, votes and the change of the stage: largest packet " + party.Largest() + " B");
            Assert.AreEqual(1, party.Host.State.Run.Choices, "Everybody wanted road B.");
            Assert.AreEqual(party.Guests.Count, party.Guests.Count(guest => guest.Events.Any(e => e.Type == GameplayEventType.StageEnded)));

            Guest back = party.Enter("Vinh", ticket: ticket);
            party.Until(() => back.Net != null && back.Net.Begun && party.Sim.Survivor(seat).IsHuman, 5f);
            Assert.AreEqual((seat, 1, 1), (back.Net.SurvivorId, (int)back.View.Run.State.Stage, back.Loads), "Straight into the stage that is on.");
            PlayStage(party, back, party.Guests[3]);
            Leave(party, 2);
            for (int id = 0; id < 6; id++) party.Pinned[id] = new Vector3(id * 1.5f, 0f, 0f);
            party.Run(1.5f);
            // Shots of the bots are on their way in any one step.
            foreach (int id in Enumerable.Range(0, 6)) party.Sim.SetBrain(id, party.Sim.Survivor(id).IsHuman ? party.Sim.Context.Runtime[id].Brain : new ScriptedBrain());
            party.Run(1.5f);
            Assert.IsTrue(party.Guests.All(guest => guest.Net.State == ClientState.Playing));
            AssertSame(party);
            Assert.LessOrEqual(party.Largest(), 1200);
        }

        [Test]
        public void WhoLoadsTooLongFindsABotAndComesLater()
        {
            var party = new Party(settings: new NetSettings { GatherSeconds = 2f });
            party.Enter("Mai");
            Guest slow = party.Enter("Sơn", loadSeconds: 6f);
            party.Until(() => party.Host.State.People == 3, 3f);
            party.Start(RunCarry.Begin(7));
            party.Until(() => party.Sim != null && !party.Host.Holds, 4f);
            Assert.IsNull(slow.Net);
            party.Run(1f);
            Assert.IsFalse(party.Sim.Survivor(slow.Room.Seat).IsHuman);
            Assert.Greater(party.Sim.Match.Tick, 30u);
            party.Until(() => party.Sim.Survivor(slow.Room.Seat).IsHuman, 5f);
            Assert.AreEqual(1, slow.Loads);
        }

        [Test]
        public void TheHostLeavesInTheMiddleAndEverybodyKnows()
        {
            var party = new Party();
            party.Enter("Mai");
            Guest loading = party.Enter("Sơn", loadSeconds: 60f);
            party.Until(() => party.Host.State.People == 3, 3f);
            party.Start(RunCarry.Begin(7));
            party.Run(3f);
            party.Host.Dispose();
            party.Sim = null;
            party.Run(0.3f);
            Assert.IsTrue(party.Guests.All(guest => guest.Room.State == RoomClientState.Closed));
            Assert.IsNull(loading.Net);
        }

        [Test]
        public void ADeadGuestGoesOnAsABotAndMakesRoomForANewcomer()
        {
            var party = new Party();
            Guest guest = party.Enter("Mai");
            party.Until(() => party.Host.State.People == 2, 3f);
            party.Start(RunCarry.Begin(7));
            party.Until(() => guest.Net != null && guest.Net.Begun, 5f);
            for (int id = 0; id < 6; id++) party.Pinned[id] = new Vector3(id * 3f, 0f, 0f);
            party.Run(1f);
            int peer = guest.Wire.Number, seat = guest.Room.Seat;
            Assert.AreEqual(1, seat);
            party.Kill(seat);
            guest.Brain.Command = Hold(InteractKind.TakeBody);
            party.Run(10f);
            Assert.AreEqual((seat, seat), (guest.Net.BodyId, party.Host.Match.BodyOf(peer)), "Not yet.");
            Assert.AreEqual(5f, guest.Net.TakeBodyIn, 0.5f);
            party.Run(6f);
            Assert.AreEqual(2, party.Host.Match.BodyOf(peer), "The nearest one.");
            Assert.AreEqual((seat, 2), (guest.Net.SurvivorId, guest.Net.BodyId));
            Assert.AreEqual((false, true), (party.Sim.Survivor(seat).IsHuman, party.Sim.Survivor(2).IsHuman));
            Assert.AreEqual(1, guest.Events.Count(e => e.Type == GameplayEventType.BodyTaken));

            party.Pinned.Remove(2);
            guest.Brain.Command = new SurvivorCommand { Move = new Vector2(0f, 1f) };
            party.Run(1f);
            Assert.IsTrue(guest.Net.Prediction.Active);
            Assert.Greater(party.Sim.Survivor(2).Position.z, 1.5f, "He walks in it.");
            Assert.Less(Vector3.Distance(guest.View.Survivor(2).Position, party.Sim.Survivor(2).Position), 1f);

            Guest other = party.Enter("Sơn");
            party.Until(() => party.Sim.Survivor(2).IsHuman && other.Net != null && other.Net.Begun && party.Host.Match.BodyOf(other.Wire.Number) == 2 && party.Host.Match.BodyOf(peer) == seat, 5f);
            party.Run(0.5f);
            Assert.AreEqual((seat, 2), (guest.Net.BodyId, other.Net.BodyId), "His own body again, dead as it is.");
            guest.Brain.Command = Hold(InteractKind.TakeBody);
            party.Run(1f);
            Assert.AreEqual(3, guest.Net.BodyId, "He has been dead long enough.");
            guest.Room.Dispose();
            party.Guests.Remove(guest);
            party.Run(0.5f);
            Assert.AreEqual((false, false, true), (party.Sim.Survivor(seat).IsHuman, party.Sim.Survivor(3).IsHuman, party.Sim.Survivor(2).IsHuman));
        }

        /// <summary>Nothing about the rain is sent.</summary>
        [Test]
        public void ItRainsOnEveryMachine()
        {
            var party = new Party();
            party.Enter("Mai");
            party.Until(() => party.Host.State.People == 2, 3f);
            party.Start(RunShortcut.To(7, 1, WeaponId.Rifle, party.Config, RunVariant.Usual, RouteMark.Rain));
            party.Until(() => party.AllSee(view => true), 5f);
            bool rising = false;
            party.Run(8f, () =>
            {
                float here = ((IMatchView)party.Sim).Rain, there = party.Guests[0].View.Rain;
                Assert.AreEqual(here, there, 0.1f);
                rising |= there > 0f && there < 1f;
            });
            Assert.IsTrue(rising);
            Assert.AreEqual((1f, 1f), (((IMatchView)party.Sim).Rain, party.Guests[0].View.Rain));
        }

        /// <summary>The real boss with his chorus, five guests, and the horde at the cap of the last stage.</summary>
        [Test]
        public void TheLastStageKeepsToThePacketBudget()
        {
            var party = new Party { Debug = new DebugOptions { Invulnerable = true, HoldZombieCount = true, InfiniteReserve = true } };
            party.Config.Director.hardMaxAlive = 90;
            party.Config.Boss.enabled = true;
            foreach (string name in new[] { "Mai", "Hùng", "Vinh", "Tú", "Sơn" }) party.Enter(name);
            party.Until(() => party.Host.State.People == 6, 3f);
            party.Start(new RunCarry { RunSeed = 7, Stage = 3, Team = RunCarryTests.Fresh() });
            party.Until(() => party.AllSee(view => true), 5f);
            party.Pinned[1] = Radio;
            party.Run(0.5f);
            party.Guests[0].Brain.Command = Hold(InteractKind.CallRescue);
            party.Until(() => party.Sim.Match.Phase == MatchPhase.Holdout, 6f);
            party.Pinned.Clear();
            for (int id = 0; id < 6; id++) party.Place(id, new Vector3(id * 2f - 5f, 0f, 12f));
            // The horde is kept full; the boss needs a place in it.
            party.BeforeTick = () =>
            {
                IZombieHordeCombat horde = party.Sim.Context.Horde;
                int slot = Enumerable.Range(0, horde.Capacity).First(i => horde.Specials.IndexOf(i) >= 0 && horde.Specials.Get(horde.Specials.IndexOf(i)).Kind == SpecialKind.Mannequin);
                horde.Despawn(new ZombieHandle((ushort)slot, horde.Get(slot).Generation));
            };
            party.Until(() => ((IMatchView)party.Sim).Boss.State.Act != BossAct.None, 30f);
            party.BeforeTick = null;
            party.Largest();
            var sizes = new List<int>();
            float t = 0f;
            party.Run(60f, () =>
            {
                t += Frame;
                foreach (Guest guest in party.Guests)
                    guest.Brain.Command = new SurvivorCommand { Yaw = 200f * Mathf.Sin(t + guest.Room.Seat), Move = new Vector2(Mathf.Sin(t), Mathf.Cos(t)), Buttons = (CommandButtons)((int)(t * 4f) % 2) | ((int)t % 3 == 0 ? CommandButtons.Mark : 0) };
                int size = party.Largest();
                if (size > 0) sizes.Add(size);
            });
            sizes.Sort();
            Console.WriteLine("boss, " + party.Sim.Zombies.AliveCount + " zombies: median " + sizes[sizes.Count / 2] + " B, largest " + sizes[sizes.Count - 1] + " B, waves " + party.Events.Count(e => e.Type == GameplayEventType.BossWave));
            Assert.AreNotEqual(BossAct.None, ((IMatchView)party.Sim).Boss.State.Act);
            Assert.IsTrue(party.AllSee(view => view.Boss.State.Act != BossAct.None && view.Run.State.Stage == 3));
            Assert.LessOrEqual(sizes[sizes.Count - 1], 1200);
        }

        [Test]
        public void ARunThatCannotBeIsRefused()
        {
            var data = new byte[256];
            bool Reads(RunStage run)
            {
                var writer = new BitWriter(data);
                new RoomState { Phase = RoomPhase.Match, Round = 3, Run = run }.Write(writer);
                var reader = new BitReader(data, writer.Bytes);
                var read = new RoomState();
                return read.Read(ref reader) && read.Run.Equals(run);
            }
            Assert.IsTrue(Reads(default) && Reads(new RunStage(ulong.MaxValue, 3, 5)));
            Assert.IsTrue(Reads(RunStage.Alone(true)) && Reads(new RunStage(7, 1, 1, RunVariant.Usual.With(true))));
            Assert.IsFalse(Reads(new RunStage(7, 1, 2)), "A road nobody has come to yet.");
            var config = new MatchConfig();
            Assert.IsFalse(new RunStage(7, 7, 0).IsValid(config));
            Assert.Throws<ArgumentException>(() => new NetClient(config, NetFixture.CreateStreet(), (packet, length) => { }, stage: new RunStage(7, 7, 0)));

            WorldLayout layout = WorldLayout.Of(NetFixture.CreateStreet(), 6, 150);
            var values = new int[layout.Length];
            Assert.IsTrue(RunQuantizer.IsValid(values, layout));
            values[layout.RunAt + RunField.Votes] = 0b10_01_10;
            Assert.IsTrue(RunQuantizer.IsValid(values, layout));
            values[layout.RunAt + RunField.Votes] = 0b11_00;
            Assert.IsFalse(RunQuantizer.IsValid(values, layout));
            values[layout.RunAt + RunField.Votes] = 0;
            values[layout.RunAt + RunField.Road] = 3;
            Assert.IsFalse(RunQuantizer.IsValid(values, layout));
        }
    }
}
