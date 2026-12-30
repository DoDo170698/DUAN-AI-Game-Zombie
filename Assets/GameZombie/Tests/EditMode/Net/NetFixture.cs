using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>A line that loses, delays, reorders and repeats packets, the same way for the same seed.</summary>
    internal sealed class LossyLink
    {
        private struct Flight { public byte[] Data; public float At; }

        private readonly List<Flight> _flights = new List<Flight>();
        private SimRandom _random;
        public float Loss, Delay, Jitter, Repeat, Damage;
        public bool Cut;
        /// <summary>Takes the seen step out of the input packets, as if the host did not make up for the delay.</summary>
        public bool ForgetsTime;
        /// <summary>Somebody writes other things into a packet and seals it again. Gets the bytes without the checksum.</summary>
        public Action<byte[], int> Forge;
        public int Packets, Bytes, Largest;

        public LossyLink(ulong seed) => _random = new SimRandom(seed, RandomStream.Bot);

        public void Send(byte[] packet, int length, float now)
        {
            if (ForgetsTime && packet[0] == (byte)PacketKind.Input)
            {
                for (int i = 13; i < 17; i++) packet[i] = 0;
                NetProtocol.Seal(packet, length - NetProtocol.ChecksumBytes);
            }
            Packets++;
            Bytes += length;
            Largest = Math.Max(Largest, length);
            for (int copies = _random.Value01() < Repeat ? 2 : 1; copies > 0; copies--)
            {
                if (Cut || _random.Value01() < Loss) continue;
                byte[] data = packet.Take(length).ToArray();
                if (Damage > 0f && _random.Value01() < Damage) data[_random.Range(0, length)] ^= (byte)(1 << _random.Range(0, 8));
                if (Forge != null)
                {
                    Forge(data, length - NetProtocol.ChecksumBytes);
                    NetProtocol.Seal(data, length - NetProtocol.ChecksumBytes);
                }
                _flights.Add(new Flight { Data = data, At = now + Delay + Jitter * _random.Value01() });
            }
        }

        public void Deliver(float now, Action<byte[], int> receive)
        {
            foreach (Flight flight in _flights.Where(f => f.At <= now).OrderBy(f => f.At).ToArray())
            {
                _flights.Remove(flight);
                receive(flight.Data, flight.Data.Length);
            }
        }
    }

    /// <summary>One end of a line in memory. Packets arrive at the next poll of the other end.</summary>
    internal sealed class Wire : ITransport
    {
        private readonly Queue<(int Peer, byte[] Data)> _in = new Queue<(int, byte[])>();
        public Func<int, Wire> Other;
        /// <summary>The number this end has at the other one.</summary>
        public int Number;
        public bool Cut;
        public int LargestAnswer;
        public readonly List<int> Dropped = new List<int>();

        public event ReceivePacket Received;
        public event Action<int> Disconnected { add { } remove { } }

        public void Send(int peer, byte[] packet, int length)
        {
            Wire to = Other(peer);
            if (Cut || to == null || to.Cut) return;
            LargestAnswer = Math.Max(LargestAnswer, length);
            to._in.Enqueue((Number, packet.Take(length).ToArray()));
        }

        public void Poll(float dt)
        {
            for (int left = _in.Count; left > 0; left--)
            {
                (int peer, byte[] data) = _in.Dequeue();
                if (!Dropped.Contains(peer)) Received?.Invoke(peer, data, data.Length);
            }
        }

        public void Drop(int peer) => Dropped.Add(peer);
        public void Dispose() { }
    }

    /// <summary>One client with its line. Peers are numbered from 1.</summary>
    internal sealed class TestClient
    {
        public NetClient Net;
        public LossyLink Up, Down;
        public ScriptedBrain Brain;
        /// <summary>The client's own copy of the level, for its prediction.</summary>
        public FlatWorld World;
        public readonly List<GameplayEvent> Events = new List<GameplayEvent>();
        public IMatchView View => Net.View;
    }

    /// <summary>A bot match on a flat street with the host's end and any number of clients, all in one clock.</summary>
    internal sealed class NetFixture
    {
        public sealed class Truth
        {
            public SurvivorState[] Survivors; public ZombieState[] Zombies; public MatchState Match;
            public HandState[] Hands; public TeamCardState Team; public SpecialState[] Specials; public PickupState[] Pickups;
            public BossState Boss; public CircleState[] Circles; public MarkState[] Marks;
        }

        public readonly MatchConfig Config = new MatchConfig();
        public readonly LevelData Level;
        public readonly MatchSimulation Sim;
        public readonly NetHost Host;
        /// <summary>What the host sends: the match, with a boss and marks that a test can set.</summary>
        public readonly StagedView View;
        /// <summary>Before every step.</summary>
        public Action BeforeTick;
        public readonly NetSettings Settings;
        public readonly Dictionary<int, TestClient> Clients = new Dictionary<int, TestClient>();
        public readonly List<GameplayEvent> Events = new List<GameplayEvent>();
        /// <summary>What the host had after every step.</summary>
        public readonly List<Truth> History = new List<Truth> { null };
        public bool KeepHistory = true;
        public float Now;

        public NetFixture(ulong seed = 1, bool crowd = true, NetSettings settings = null, LevelData level = null, int localSurvivor = 0, bool invulnerable = true,
            Action<MatchConfig> change = null)
        {
            change?.Invoke(Config);
            Settings = settings ?? new NetSettings();
            Level = level ?? CreateStreet();
            FlatWorld world = CreateWorld();
            var setup = new MatchSetup { Seed = seed, AutoPlay = true, Debug = new DebugOptions { HoldZombieCount = crowd, Invulnerable = invulnerable, InfiniteReserve = crowd } };
            Sim = new MatchSimulation(setup, Config, Level, world, world, world, Enumerable.Range(0, 6).Select(i => (ISurvivorMotor)new FakeMotor(world)).ToArray());
            View = new StagedView(Sim);
            Host = new NetHost(View, Sim.SetBrain, (peer, packet, length) => Clients[peer].Down.Send(packet, length, Now), localSurvivor, Settings);
        }

        private FlatWorld CreateWorld()
        {
            var world = new FlatWorld();
            foreach (GateDef gate in Level.Gates) world.GateBlockers[gate.Id] = new Bounds(gate.Center, new Vector3(400f, gate.Size.y, gate.Size.z));
            return world;
        }

        public static LevelData CreateStreet() => new LevelData
        {
            SurvivorSpawns = Enumerable.Range(0, 6).Select(i => new SpawnPose { Position = new Vector3(i * 1.5f, 0f, 0f) }).ToArray(),
            ZombieSpawns = Enumerable.Range(0, 24).Select(i => new ZombieSpawnPoint
            {
                Position = new Vector3(40f * Mathf.Cos(i * Mathf.PI / 12f), 0f, 40f * Mathf.Sin(i * Mathf.PI / 12f)), Group = (byte)(i / 4)
            }).ToArray(),
            Route = new[] { new RouteNode { Position = new Vector3(0f, 0f, 10f) }, new RouteNode { Position = new Vector3(5f, 0f, 90f), Interact = InteractKind.OpenGate } },
            HoldoutPoints = new SpawnPose[0],
            Gates = new[] { new GateDef { Id = 0, SwitchPosition = new Vector3(5f, 1.2f, 91f), Center = new Vector3(0f, 2f, 92f), Size = new Vector3(200f, 4f, 1f) } },
            RegionAnchors = new[] { new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, 110f) },
            Pickups = new[]
            {
                new PickupState { Id = 0, Kind = PickupKind.Medkit, Position = new Vector3(-30f, 0f, 0f), Available = true },
                new PickupState { Id = 1, Kind = PickupKind.AmmoBox, Position = new Vector3(-30f, 0f, 10f), Available = true }
            },
            RadioPosition = new Vector3(20f, 1f, 140f), RescueZoneCenter = new Vector3(0f, 0f, 140f)
        };

        /// <summary>The same street with cabinets, places for dropped ammunition and mannequins.</summary>
        public static LevelData CreateRogueStreet()
        {
            LevelData level = CreateStreet();
            level.Cabinets = new[]
            {
                new CabinetDef { Id = 0, GateId = 0, Position = new Vector3(8f, 1f, 91f) }, new CabinetDef { Id = 1, GateId = 0, Position = new Vector3(-8f, 1f, 91f) }
            };
            level.Pickups = level.Pickups.Concat(Enumerable.Range(level.Pickups.Count, LevelData.DropSlots).Select(id => new PickupState { Id = id, Kind = PickupKind.AmmoHalf })).ToArray();
            level.MannequinSpots = Enumerable.Range(0, 4).Select(i => new MannequinSpot { Position = new Vector3(-20f + i, 0f, 60f), Yaw = 90f * i, Pose = (byte)i }).ToArray();
            return level;
        }

        /// <summary>The rogue street with the three circles of the last stand.</summary>
        public static LevelData CreateBossStreet()
        {
            LevelData level = CreateRogueStreet();
            level.Circles = Enumerable.Range(0, 3).Select(i => new CircleDef { Id = i, Center = new Vector3(i * 15f - 15f, 0f, 20f), SwitchPosition = new Vector3(i * 15f - 15f, 1f, 27f) }).ToArray();
            level.BossSpawn = new Vector3(0f, 0f, 30f);
            return level;
        }

        /// <summary>Puts a special zombie into the match. Only without a crowd, which leaves no place free.</summary>
        public int Special(SpecialKind kind, Vector3 position, float yaw = 180f)
        {
            NUnit.Framework.Assert.IsTrue(Sim.Context.Horde.TrySpawn(new SpawnRequest
            {
                Position = position, ChaseSpeed = 1f, Yaw = yaw, Kind = kind == SpecialKind.Mannequin ? SpawnKind.Initial : SpawnKind.Group, Special = kind
            }, out ZombieHandle handle));
            return handle.Slot;
        }

        public TestClient Connect(int peer, float loss = 0f, float delay = 0f, float jitter = 0f, float repeat = 0f, ulong ticket = 0, bool plays = true, MatchConfig config = null, bool predicts = false, ISurvivorBrain brain = null)
        {
            var client = new TestClient
            {
                Up = new LossyLink((ulong)peer * 2) { Loss = loss, Delay = delay, Jitter = jitter, Repeat = repeat },
                Down = new LossyLink((ulong)peer * 2 + 1) { Loss = loss, Delay = delay, Jitter = jitter, Repeat = repeat }
            };
            client.Net = new NetClient(config ?? Config, Level, (packet, length) => client.Up.Send(packet, length, Now), ticket, settings: Settings);
            client.Net.GameplayEventRaised += client.Events.Add;
            if (predicts) client.Net.PredictSelf(client.World = CreateWorld(), id => new FakeMotor(client.World));
            if (brain != null) client.Net.SetLocalBrain(brain);
            else if (plays) client.Net.SetLocalBrain(client.Brain = new ScriptedBrain { Human = true });
            Clients[peer] = client;
            return client;
        }

        public void Ticks(int count, Action afterEach = null)
        {
            for (int i = 0; i < count; i++)
            {
                Now += SimTime.TickSeconds;
                foreach (KeyValuePair<int, TestClient> pair in Clients) pair.Value.Up.Deliver(Now, (data, length) => Host.Receive(pair.Key, data, length));
                BeforeTick?.Invoke();
                Sim.Tick();
                foreach (GameplayEvent e in Sim.Events)
                {
                    Host.OnGameplayEvent(e);
                    if (KeepHistory) Events.Add(e);
                }
                if (KeepHistory && Sim.Match.Tick == History.Count) History.Add(Copy());
                Host.AfterTick();
                foreach (TestClient client in Clients.Values)
                {
                    client.Down.Deliver(Now, client.Net.Receive);
                    client.Net.Update(SimTime.TickSeconds);
                    if (client.World == null || client.View == null) continue;
                    for (int gate = 0; gate < client.View.GateCount; gate++)
                        if (GateRules.LetsWalk(client.View, gate)) client.World.GateBlockers.Remove(gate);
                }
                afterEach?.Invoke();
            }
        }

        public void Seconds(float seconds, Action afterEach = null) => Ticks(Mathf.RoundToInt(seconds * SimTime.TicksPerSecond), afterEach);

        private Truth Copy()
        {
            var truth = new Truth
            {
                Match = Sim.Match, Survivors = new SurvivorState[6], Zombies = new ZombieState[Sim.Zombies.Capacity], Hands = new HandState[6],
                Team = Sim.Cards.Team, Specials = new SpecialState[Sim.Specials.Capacity], Pickups = new PickupState[Sim.PickupCount],
                Boss = View.Boss.State, Circles = View.Circles.ToArray(), Marks = View.MarkStates.ToArray()
            };
            for (int i = 0; i < 6; i++) truth.Survivors[i] = Sim.Survivor(i);
            for (int i = 0; i < 6; i++) truth.Hands[i] = Sim.Cards.Hand(i);
            for (int i = 0; i < truth.Zombies.Length; i++) truth.Zombies[i] = Sim.Zombies.Get(i);
            for (int i = 0; i < truth.Specials.Length; i++) truth.Specials[i] = Sim.Specials.Get(i);
            for (int i = 0; i < truth.Pickups.Length; i++) truth.Pickups[i] = Sim.Pickup(i);
            return truth;
        }
    }

    /// <summary>A match with a boss, circles and marks that a test sets, whatever the rules of the match do with them.</summary>
    internal sealed class StagedView : IMatchView, IBossView, IMarkView
    {
        private readonly MatchSimulation _sim;
        private bool _staged;
        private BossState _boss;
        public readonly CircleState[] Circles;
        public readonly MarkState[] MarkStates = new MarkState[6];

        public StagedView(MatchSimulation sim)
        {
            _sim = sim;
            Circles = new CircleState[sim.Level.Circles.Count];
        }

        public BossState Stage { set { _boss = value; _staged = true; } get => _boss; }
        public IBossView Boss => _staged ? this : ((IMatchView)_sim).Boss;
        public IMarkView Marks => _staged ? this : ((IMatchView)_sim).Marks;
        ref readonly BossState IBossView.State => ref _boss;
        int IBossView.CircleCount => Circles.Length;
        ref readonly CircleState IBossView.Circle(int id) => ref Circles[id];
        ref readonly MarkState IMarkView.Of(int survivorId) => ref MarkStates[survivorId];

        public ref readonly MatchState Match => ref _sim.Match;
        public int SurvivorCount => _sim.SurvivorCount;
        public ref readonly SurvivorState Survivor(int id) => ref _sim.Survivor(id);
        public IZombieHordeView Zombies => _sim.Zombies;
        public int PickupCount => _sim.PickupCount;
        public ref readonly PickupState Pickup(int id) => ref _sim.Pickup(id);
        public int GateCount => _sim.GateCount;
        public ref readonly GateState Gate(int id) => ref _sim.Gate(id);
        public PacingPhase Pacing => _sim.Pacing;
        public float TeamIntensity => _sim.TeamIntensity;
        public LevelData Level => _sim.Level;
        public MatchConfig Config => _sim.Config;
        public ICardView Cards => _sim.Cards;
        public ISpecialView Specials => _sim.Specials;
        public IKaraokeView Karaoke => _sim.Karaoke;
    }

    /// <summary>How far a client's picture is from what the host had at the same step.</summary>
    internal sealed class PictureError
    {
        // Longest gap between two snapshots of these lines, and more than anything walks or is pushed in a step.
        private const int JumpWindow = 6;
        private const float JumpDistance = 0.6f;

        public double Sum; public int Count, Missing, Seen, Held, PutBack; public float Worst, WorstSurvivor;
        public double Mean => Sum / Math.Max(1, Count);
        private uint _lastTick;

        public void Compare(NetFixture match, TestClient client)
        {
            if (client.View == null) return;
            uint tick = client.View.Match.Tick;
            if (tick == _lastTick) Held++;
            _lastTick = tick;
            if (tick == 0 || tick >= match.History.Count) return;
            NetFixture.Truth truth = match.History[(int)tick];
            for (int id = 0; id < 6; id++)
                WorstSurvivor = Math.Max(WorstSurvivor, Vector3.Distance(truth.Survivors[id].Position, client.View.Survivor(id).Position));
            for (int slot = 0; slot < truth.Zombies.Length; slot++)
            {
                ref readonly ZombieState shown = ref client.View.Zombies.Get(slot);
                if (truth.Zombies[slot].Mode == ZombieMode.Inactive) continue;
                Seen++;
                if (shown.Mode == ZombieMode.Inactive || shown.Generation != truth.Zombies[slot].Generation)
                {
                    Missing++;
                    continue;
                }
                float error = Vector3.Distance(truth.Zombies[slot].Position, shown.Position);
                Sum += error;
                Count++;
                // Between two snapshots such a jump looks like a very fast walk, whatever the line is like.
                if (error > JumpDistance && WasPutBack(match, tick, slot))
                {
                    PutBack++;
                    continue;
                }
                Worst = Math.Max(Worst, error);
            }
        }

        /// <summary>
        /// The host puts a mannequin back to where the player who turned to it still saw it. That is the only thing in a match that jumps.
        /// </summary>
        private static bool WasPutBack(NetFixture match, uint tick, int slot)
        {
            bool mannequin = false;
            foreach (SpecialState special in match.History[(int)tick].Specials) mannequin |= special.Kind == SpecialKind.Mannequin && special.Slot == slot;
            for (int t = Math.Max(2, (int)tick - JumpWindow); mannequin && t <= Math.Min(match.History.Count - 1, (int)tick + JumpWindow); t++)
                if (Vector3.Distance(match.History[t - 1].Zombies[slot].Position, match.History[t].Zombies[slot].Position) > JumpDistance) return true;
            return false;
        }

        public override string ToString() => "mean " + (Mean * 100).ToString("0.0") + " cm, worst " + (Worst * 100).ToString("0") + " cm, survivors worst " +
            (WorstSurvivor * 100).ToString("0") + " cm, not shown " + (100.0 * Missing / Math.Max(1, Seen)).ToString("0.00") + " %, held steps " + Held + ", put back " + PutBack;
    }
}
