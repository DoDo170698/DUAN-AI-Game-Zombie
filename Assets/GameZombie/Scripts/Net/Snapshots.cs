using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>The world as one packet left it on the client.</summary>
    internal sealed class Snapshot
    {
        /// <summary>Packets kept on both ends; a difference never reaches further back.</summary>
        public const int History = 64;
        public const int OffsetBits = 6, BodyBits = 3;

        public readonly int[] Values;
        /// <summary>False where the packet had no room for a zombie: its values are older than the tick.</summary>
        public readonly bool[] Fresh;
        public uint Sequence, Tick;
        /// <summary>The client's newest command this state contains; zero while a bot plays.</summary>
        public uint Command;
        /// <summary>The survivor the client plays: its own, or after a death the one of a bot.</summary>
        public int Body;
        public bool Acked;

        public Snapshot(WorldLayout layout)
        {
            Values = new int[layout.Length];
            Fresh = new bool[layout.Zombies];
        }

        public static Snapshot[] CreateHistory(WorldLayout layout)
        {
            var history = new Snapshot[History];
            for (int i = 0; i < History; i++) history[i] = new Snapshot(layout);
            return history;
        }
    }

    /// <summary>
    /// Host side, one per client. Every packet is the difference to the newest packet the client confirmed. Near and long
    /// neglected zombies go first when a packet has no room for all of them.
    /// </summary>
    internal sealed class SnapshotSender
    {
        private readonly WorldLayout _layout;
        private readonly NetSettings _settings;
        private readonly Snapshot[] _history;
        private readonly int[] _nothing;
        private readonly float[] _keys;
        private readonly int[] _order;
        private readonly byte[] _neglected;
        private readonly bool[] _chosen, _special;
        private readonly BitWriter _measure = new BitWriter(new byte[64]);
        private uint _sequence, _newestAcked;

        public readonly EventSender Events = new EventSender();
        /// <summary>For measurements.</summary>
        public int LastEventBits, LastSurvivorBits, LastZombieBits, LastDeferred;

        public SnapshotSender(WorldLayout layout, NetSettings settings)
        {
            _layout = layout;
            _settings = settings;
            _history = Snapshot.CreateHistory(layout);
            _nothing = new int[layout.Length];
            _keys = new float[layout.Zombies];
            _order = new int[layout.Zombies];
            _neglected = new byte[layout.Zombies];
            _chosen = new bool[layout.Zombies];
            _special = new bool[layout.Zombies];
        }

        internal Snapshot Sent(uint sequence) => _history[sequence % Snapshot.History];

        /// <summary>The share of the packets of one to three seconds ago that the client never confirmed, 0 to 1.</summary>
        public float Lost
        {
            get
            {
                int sent = 0, lost = 0;
                for (uint back = 20; back < 60 && back < _sequence; back++, sent++) if (!Sent(_sequence - back).Acked) lost++;
                return sent == 0 ? 0f : lost / (float)sent;
            }
        }

        /// <returns>Length without checksum.</returns>
        public int Write(byte[] packet, uint tick, int[] world, int survivorId, uint command = 0)
        {
            uint sequence = ++_sequence;
            Snapshot sent = Sent(sequence);
            bool hasBase = _newestAcked != 0 && sequence - _newestAcked < Snapshot.History;
            int[] known = hasBase ? Sent(_newestAcked).Values : _nothing;
            sent.Sequence = sequence;
            sent.Tick = tick;
            sent.Acked = false;

            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Snapshot, 8);
            writer.Write(sequence, 32);
            writer.Write(hasBase ? sequence - _newestAcked : 0u, Snapshot.OffsetBits);
            writer.Write(tick, 32);
            writer.Write(command, 32);
            writer.Write((uint)survivorId, Snapshot.BodyBits);
            int start = writer.Bits;
            Array.Copy(world, sent.Values, _layout.ZombieAt(0));
            foreach (Block block in _layout.Blocks)
                for (int i = 0; i < block.Count; i++) DeltaCodec.WriteEntity(writer, block.Schema, known, world, block.At(i));
            WritePickups(writer, known, world);
            LastSurvivorBits = writer.Bits - start;

            int end = (Math.Min(_settings.MaxPacketBytes, packet.Length) - NetProtocol.ChecksumBytes) * 8;
            start = writer.Bits;
            // Two bits for every zombie always have a place.
            Events.Write(writer, sequence, _newestAcked, tick, Math.Min(end - 2 * _layout.Zombies - 8, start + _settings.EventBytesPerPacket * 8));
            LastEventBits = writer.Bits - start;
            start = writer.Bits;
            WriteZombies(writer, known, world, sent, survivorId, end);
            LastZombieBits = writer.Bits - start;
            if (writer.Overflow) throw new InvalidOperationException("The packet limit is too small for this world.");
            return writer.Bytes;
        }

        private void WritePickups(BitWriter writer, int[] known, int[] world)
        {
            bool changed = false;
            for (int id = 0; id < _layout.Pickups; id++) changed |= known[_layout.PickupAt(id)] != world[_layout.PickupAt(id)];
            writer.Write(changed);
            if (!changed) return;
            for (int id = 0; id < _layout.FirstFind; id++) writer.Write(world[_layout.PickupAt(id)] != 0);
            for (int id = _layout.FirstFind; id < _layout.Pickups; id++)
            {
                int at = _layout.PickupAt(id);
                writer.Write(known[at] != world[at]);
                if (known[at] != world[at]) writer.Write((uint)world[at], FindNet.Bits);
            }
        }

        private void WriteZombies(BitWriter writer, int[] known, int[] world, Snapshot sent, int survivorId, int end)
        {
            int room = end - writer.Bits - 1 - 2 * _layout.Zombies, count = 0;
            int self = _layout.SurvivorAt(survivorId);
            Array.Clear(_special, 0, _special.Length);
            for (int i = 0; i < WorldLayout.MostSpecials; i++)
            {
                int at = _layout.SpecialAt(i);
                if (world[at + SpecialField.Kind] != 0) _special[world[at + SpecialField.Slot]] = true;
            }
            for (int slot = 0; slot < _layout.Zombies; slot++)
            {
                int at = _layout.ZombieAt(slot);
                _chosen[slot] = false;
                bool changed = false;
                for (int i = 0; i < WorldLayout.Zombie.Count; i++) changed |= known[at + i] != world[at + i];
                if (!changed)
                {
                    _neglected[slot] = 0;
                    continue;
                }
                float x = (world[at] - world[self + SurvivorField.X]) * 0.01f, z = (world[at + 1] - world[self + SurvivorField.Z]) * 0.01f;
                float weight = 10f / (10f + Mathf.Sqrt(x * x + z * z));
                bool alive = world[at + ZombieField.Alive] != 0;
                // A death is one bit and must match its event. What a special zombie does must match what is known about it,
                // and there are few. A new pose matters more than a step.
                if (!alive || _special[slot]) weight = 100f;
                else if (known[at + ZombieField.Mode] != world[at + ZombieField.Mode]) weight *= 3f;
                _keys[count] = -weight * (1 + _neglected[slot]);
                _order[count++] = slot;
            }
            Array.Sort(_keys, _order, 0, count);
            LastDeferred = 0;
            for (int i = 0; i < count; i++)
            {
                int slot = _order[i];
                _measure.Reset();
                WriteZombie(_measure, known, world, _layout.ZombieAt(slot));
                if (_measure.Bits <= room)
                {
                    room -= _measure.Bits;
                    _chosen[slot] = true;
                    _neglected[slot] = 0;
                    continue;
                }
                LastDeferred++;
                if (_neglected[slot] < 250) _neglected[slot]++;
            }

            bool deferred = LastDeferred > 0;
            writer.Write(deferred);
            for (int slot = 0; slot < _layout.Zombies; slot++)
            {
                int at = _layout.ZombieAt(slot);
                writer.Write(_chosen[slot]);
                sent.Fresh[slot] = _chosen[slot] || _neglected[slot] == 0;
                if (!_chosen[slot] && deferred) writer.Write(!sent.Fresh[slot]);
                Array.Copy(_chosen[slot] ? world : known, at, sent.Values, at, WorldLayout.Zombie.Count);
                if (_chosen[slot]) WriteZombie(writer, known, world, at);
            }
        }

        private void WriteZombie(BitWriter writer, int[] known, int[] world, int at)
        {
            bool alive = world[at + ZombieField.Alive] != 0;
            writer.Write(alive);
            if (!alive) return;
            bool same = known[at + ZombieField.Alive] != 0 && known[at + ZombieField.Generation] == world[at + ZombieField.Generation];
            writer.Write(same);
            if (same) DeltaCodec.WriteEntity(writer, WorldLayout.Zombie, known, world, at);
            else for (int i = 0; i < WorldLayout.Zombie.Count; i++) writer.Write((uint)world[at + i], WorldLayout.Zombie.Fields[i].Full);
        }

        /// <summary>Numbers come from the client, so packets that were never sent are ignored.</summary>
        public void OnAck(uint newest, uint earlier)
        {
            if (newest == 0 || newest > _sequence) return;
            for (int i = 0; i <= 32; i++)
            {
                if (i > 0 && (earlier & (1u << (i - 1))) == 0u) continue;
                if (newest <= i) break;
                uint sequence = newest - (uint)i;
                Snapshot sent = Sent(sequence);
                if (sent.Sequence != sequence || sent.Acked) continue;
                sent.Acked = true;
                Events.OnAcked(sequence);
                if (sequence > _newestAcked) _newestAcked = sequence;
            }
        }
    }

    /// <summary>Client side: rebuilds the worlds the host sent. A packet that cannot be read changes nothing.</summary>
    internal sealed class SnapshotReceiver
    {
        private readonly WorldLayout _layout;
        private readonly Snapshot[] _history;
        private Snapshot _scratch;

        public readonly EventReceiver Events;

        public SnapshotReceiver(WorldLayout layout)
        {
            _layout = layout;
            _history = Snapshot.CreateHistory(layout);
            _scratch = new Snapshot(layout);
            Events = new EventReceiver(layout);
        }

        public uint Newest { get; private set; }
        /// <summary>Bit i: packet Newest - 1 - i arrived too.</summary>
        public uint Earlier { get; private set; }

        /// <summary>Null when that packet never arrived or is too old.</summary>
        public Snapshot Get(uint sequence)
        {
            Snapshot snapshot = _history[sequence % Snapshot.History];
            return sequence != 0 && snapshot.Sequence == sequence ? snapshot : null;
        }

        public bool Read(ref BitReader reader, out Snapshot received)
        {
            received = null;
            uint sequence = reader.Read(32), offset = reader.Read(Snapshot.OffsetBits), tick = reader.Read(32), command = reader.Read(32);
            int body = (int)reader.Read(Snapshot.BodyBits);
            if (reader.Failed || body >= _layout.Survivors || sequence == 0 || Get(sequence) != null || sequence + Snapshot.History <= Newest || offset >= sequence && offset != 0) return false;
            Snapshot known = offset == 0 ? null : Get(sequence - offset);
            if (offset != 0 && known == null) return false;

            int[] values = _scratch.Values;
            if (known != null) Array.Copy(known.Values, values, values.Length);
            else Array.Clear(values, 0, values.Length);
            foreach (Block block in _layout.Blocks)
                for (int i = 0; i < block.Count; i++) DeltaCodec.ReadEntity(ref reader, block.Schema, values, block.At(i));
            if (reader.ReadBool())
            {
                for (int id = 0; id < _layout.FirstFind; id++) values[_layout.PickupAt(id)] = reader.ReadBool() ? 1 : 0;
                for (int id = _layout.FirstFind; id < _layout.Pickups; id++) if (reader.ReadBool()) values[_layout.PickupAt(id)] = (int)reader.Read(FindNet.Bits);
            }
            Events.Read(ref reader, tick);
            bool deferred = reader.ReadBool();
            for (int slot = 0; slot < _layout.Zombies; slot++)
            {
                bool sent = reader.ReadBool();
                _scratch.Fresh[slot] = sent || !deferred || !reader.ReadBool();
                if (sent) ReadZombie(ref reader, values, _layout.ZombieAt(slot));
            }
            if (reader.Failed || !IsValid(values)) return false;

            _scratch.Sequence = sequence;
            _scratch.Tick = tick;
            _scratch.Command = command;
            _scratch.Body = body;
            (_history[sequence % Snapshot.History], _scratch) = (_scratch, _history[sequence % Snapshot.History]);
            received = _history[sequence % Snapshot.History];
            if (sequence > Newest)
            {
                uint moved = sequence - Newest;
                Earlier = moved > 32 ? 0u : (moved == 32 ? 0u : Earlier << (int)moved) | (Newest != 0 ? 1u << (int)(moved - 1) : 0u);
                Newest = sequence;
            }
            else if (Newest - sequence <= 32) Earlier |= 1u << (int)(Newest - sequence - 1);
            Events.Accept();
            return true;
        }

        private static void ReadZombie(ref BitReader reader, int[] values, int at)
        {
            if (!reader.ReadBool()) Array.Clear(values, at, WorldLayout.Zombie.Count);
            else if (reader.ReadBool()) DeltaCodec.ReadEntity(ref reader, WorldLayout.Zombie, values, at);
            else for (int i = 0; i < WorldLayout.Zombie.Count; i++) values[at + i] = (int)reader.Read(WorldLayout.Zombie.Fields[i].Full);
        }

        /// <summary>Whether there is such a survivor, gate or circle. Of the radio, the breaker and the door there is only one, whatever the number.</summary>
        private bool HasTarget(HoldAction action, int target)
        {
            switch (action)
            {
                case HoldAction.Revive:
                case HoldAction.HealSelf:
                case HoldAction.HealOther: return target >= 0 && target < _layout.Survivors;
                case HoldAction.OpenGate: return target >= 0 && target < _layout.Gates;
                case HoldAction.ThrowSwitch: return target >= 0 && target < _layout.Circles;
                default: return true;
            }
        }

        /// <summary>Enumerations that have fewer members than their bits allow.</summary>
        private bool IsValid(int[] values)
        {
            bool valid = values[MatchField.Phase] <= (int)MatchPhase.SafeRoom && values[MatchField.Result] <= (int)MatchResult.StageCleared &&
                         values[MatchField.Reason] <= (int)LossReason.ZoneEmpty && values[MatchField.Pacing] <= (int)PacingPhase.Holdout;
            for (int id = 0; id < _layout.Survivors; id++)
            {
                int at = _layout.SurvivorAt(id);
                valid &= values[at + SurvivorField.Life] <= (int)LifeState.Dead && values[at + SurvivorField.PrimaryId] <= (int)WeaponIds.Last &&
                         ((WeaponId)values[at + SurvivorField.PistolId]).IsSidearm() && values[at + SurvivorField.Throwable] <= (int)GearKind.Firecracker &&
                         values[at + SurvivorField.Active] <= (int)WeaponSlot.Pistol && values[at + SurvivorField.Action] <= (int)HoldAction.CloseSafeDoor &&
                         values[at + SurvivorField.Reviver] <= _layout.Survivors &&
                         HasTarget((HoldAction)values[at + SurvivorField.Action], values[at + SurvivorField.ActionTarget] - 1);
            }
            for (int id = _layout.FirstFind; id < _layout.Pickups; id++) valid &= FindNet.IsValid(values[_layout.PickupAt(id)]);
            for (int id = 0; id < _layout.Gates; id++) valid &= values[_layout.GateAt(id)] <= (int)GateMode.Open;
            for (int slot = 0; slot < _layout.Zombies; slot++)
            {
                int at = _layout.ZombieAt(slot);
                valid &= values[at + ZombieField.Variant] <= 2 && values[at + ZombieField.Target] <= _layout.Survivors &&
                         (values[at + ZombieField.Alive] != 0) == (values[at + ZombieField.Mode] != 0);
            }
            return valid && RogueQuantizer.IsValid(values, _layout) && BossQuantizer.IsValid(values, _layout) && RunQuantizer.IsValid(values, _layout) && KaraokeQuantizer.IsValid(values, _layout);
        }
    }
}
