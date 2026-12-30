using System;
using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    internal enum EventDelivery : byte { Never, Once, Reliable }

    /// <summary>Packet form of a gameplay event.</summary>
    internal static class EventCodec
    {
        private const int TypeBits = 7;
        internal static readonly int TypeCount = Enum.GetValues(typeof(GameplayEventType)).Length;

        /// <summary>
        /// Shots, impacts and hits are many and only decorate the picture, so a lost one stays lost. Spawns and deferrals
        /// have no listener on the client: a zombie shows up through the world state.
        /// </summary>
        public static EventDelivery DeliveryOf(GameplayEventType type)
        {
            switch (type)
            {
                case GameplayEventType.ZombieSpawned:
                case GameplayEventType.ZombieRemoved:
                case GameplayEventType.SpawnDeferred: return EventDelivery.Never;
                case GameplayEventType.ShotFired:
                case GameplayEventType.BulletImpact:
                case GameplayEventType.ZombieHit:
                case GameplayEventType.ZombieBurning:
                case GameplayEventType.SpecialPartHit:
                case GameplayEventType.ZombieAlerted: return EventDelivery.Once;
                default: return EventDelivery.Reliable;
            }
        }

        public static void Write(BitWriter writer, in GameplayEvent e, uint snapshotTick)
        {
            writer.Write((uint)e.Type, TypeBits);
            writer.WriteVar(snapshotTick - e.Tick);
            writer.Write((uint)(Mathf.Clamp(e.ActorId, -1, 254) + 1), 8);
            writer.Write(e.TargetId != 0);
            if (e.TargetId != 0) writer.Write((uint)(Mathf.Clamp(e.TargetId, -1, 254) + 1), 8);
            WriteVector(writer, e.Position);
            bool unit = Mathf.Abs(e.Direction.x) <= 1.001f && Mathf.Abs(e.Direction.y) <= 1.001f && Mathf.Abs(e.Direction.z) <= 1.001f;
            bool any = e.Direction.x != 0f || e.Direction.y != 0f || e.Direction.z != 0f;
            writer.Write(any);
            if (any)
            {
                writer.Write(unit);
                if (unit)
                {
                    WriteUnit(writer, e.Direction.x);
                    WriteUnit(writer, e.Direction.y);
                    WriteUnit(writer, e.Direction.z);
                }
                else WriteVector(writer, e.Direction);
            }
            writer.Write(e.Amount != 0);
            if (e.Amount != 0) writer.WriteVar((uint)((e.Amount << 1) ^ (e.Amount >> 31)));
            WriteByte(writer, e.Param);
            WriteByte(writer, e.Param2);
            writer.Write(e.Value != 0f);
            if (e.Value != 0f) writer.Write((uint)BitConverter.SingleToInt32Bits(e.Value), 32);
        }

        public static GameplayEvent Read(ref BitReader reader, uint snapshotTick, WorldLayout layout)
        {
            var e = new GameplayEvent();
            uint type = reader.Read(TypeBits);
            if (type >= TypeCount) reader.Fail();
            e.Type = (GameplayEventType)type;
            e.Tick = snapshotTick - reader.ReadVar();
            e.ActorId = (int)reader.Read(8) - 1;
            if (reader.ReadBool()) e.TargetId = (int)reader.Read(8) - 1;
            e.Position = ReadVector(ref reader);
            if (reader.ReadBool())
                e.Direction = reader.ReadBool() ? new Vector3(ReadUnit(ref reader), ReadUnit(ref reader), ReadUnit(ref reader)) : ReadVector(ref reader);
            if (reader.ReadBool())
            {
                uint folded = reader.ReadVar();
                e.Amount = (int)(folded >> 1) ^ -(int)(folded & 1u);
            }
            if (reader.ReadBool()) e.Param = (byte)reader.Read(8);
            if (reader.ReadBool()) e.Param2 = (byte)reader.Read(8);
            if (reader.ReadBool()) e.Value = BitConverter.Int32BitsToSingle((int)reader.Read(32));
            if (!IsKnown(e, layout) || float.IsNaN(e.Value) || float.IsInfinity(e.Value)) reader.Fail();
            return e;
        }

        /// <summary>Listeners index their arrays with these numbers.</summary>
        private static bool IsKnown(in GameplayEvent e, WorldLayout layout)
        {
            if (e.Type >= GameplayEventType.ZombieHit && e.Type <= GameplayEventType.ZombieAttack)
                return e.TargetId >= 0 && e.TargetId < layout.Zombies && e.ActorId < Mathf.Max(layout.Survivors, layout.Zombies);
            if (e.Type < GameplayEventType.CabinetOpened) return e.ActorId < Mathf.Max(layout.Survivors, layout.Zombies);
            if (e.ActorId >= layout.Survivors || e.TargetId >= layout.Zombies) return false;
            switch (e.Type)
            {
                case GameplayEventType.CabinetOpened: return e.TargetId >= 0 && e.TargetId < WorldLayout.MostCabinets;
                case GameplayEventType.CardTaken:
                case GameplayEventType.TeamCardTaken: return e.Param <= RogueQuantizer.LastCard;
                case GameplayEventType.CardTurnGranted:
                case GameplayEventType.WhistleBlown:
                case GameplayEventType.LureStarted: return true;
                case GameplayEventType.HitBlocked: return e.Param == 0 || e.Param2 < layout.Survivors;
                case GameplayEventType.SwitchThrown:
                case GameplayEventType.SwitchBurnt: return e.TargetId >= 0 && e.TargetId < layout.Circles;
                case GameplayEventType.GuardAlerted:
                case GameplayEventType.GuardWhistleStarted:
                case GameplayEventType.GuardWhistleEnded: return e.TargetId >= 0;
                case GameplayEventType.MarkPlaced: return e.ActorId >= 0 && e.Param > 0 && e.Param <= (int)MarkKind.Place;
                case GameplayEventType.LidThrown:
                case GameplayEventType.LidRang: return true;
                case GameplayEventType.SurvivorReturned: return e.ActorId >= 0 && e.Param <= RogueQuantizer.LastCard;
                case GameplayEventType.BellRung: return e.Param < 3 && e.Param2 <= 3 && e.Value >= 0f;
                case GameplayEventType.HornStarted: return e.ActorId >= 0 && e.Value >= 0f;
                case GameplayEventType.StashTaken: return e.ActorId >= 0 && e.TargetId >= 0 && e.TargetId < layout.Pickups;
                case GameplayEventType.BodyTaken: return e.ActorId >= 0 && e.TargetId >= 0 && e.TargetId < layout.Survivors;
                case GameplayEventType.ShockArc: return e.ActorId >= 0 && e.TargetId >= 0 && e.Param < layout.Survivors;
                case GameplayEventType.SurvivorThrown: return e.ActorId >= 0 && e.TargetId >= 0;
                case GameplayEventType.ShockBurst:
                case GameplayEventType.PorterSweep: return e.TargetId >= 0;
                case GameplayEventType.QuickWordSaid: return e.ActorId >= 0 && QuickWords.Exists((QuickWord)e.Param);
                case GameplayEventType.GearThrown:
                case GameplayEventType.GearLanded: return e.ActorId >= 0 && GearRules.IsThrown((GearKind)e.Param) && e.Value >= 0f;
                case GameplayEventType.Exploded: return e.ActorId >= 0 && e.Param <= (byte)GearKind.Grenade && e.Value > 0f;
                case GameplayEventType.ZombieBurning: return e.ActorId >= 0 && e.TargetId >= 0 && e.Value > 0f;
                case GameplayEventType.KaraokeStarted: return e.ActorId >= 0 && e.TargetId >= 0 && e.TargetId < layout.Karaoke && e.Value > 0f;
            }
            if (e.Type >= GameplayEventType.StageHoldStarted) return true;
            return e.Type >= GameplayEventType.BossArrived ? e.Param <= BossConfig.Stages : e.TargetId >= 0 && e.Param > 0 && e.Param <= RogueQuantizer.LastSpecial;
        }

        private static void WriteByte(BitWriter writer, byte value)
        {
            writer.Write(value != 0);
            if (value != 0) writer.Write(value, 8);
        }

        private static void WriteVector(BitWriter writer, Vector3 v)
        {
            bool any = v.x != 0f || v.y != 0f || v.z != 0f;
            writer.Write(any);
            if (!any) return;
            writer.Write((uint)Quantize.Xz(v.x), 17);
            writer.Write((uint)Quantize.Y(v.y), 13);
            writer.Write((uint)Quantize.Xz(v.z), 17);
        }

        private static Vector3 ReadVector(ref BitReader reader) => reader.ReadBool()
            ? new Vector3(Quantize.Xz((int)reader.Read(17)), Quantize.Y((int)reader.Read(13)), Quantize.Xz((int)reader.Read(17)))
            : Vector3.zero;

        private static void WriteUnit(BitWriter writer, float value) => writer.Write((uint)Quantize.Signed(value, 1f / 511f, 10), 10);
        private static float ReadUnit(ref BitReader reader) => Quantize.Signed((int)reader.Read(10), 1f / 511f, 10);
    }

    /// <summary>
    /// Events on their way to one client. A reliable event goes out in two packets in a row and again when both are lost;
    /// it names the reliable event before it, so the client can keep the order without waiting for decoration.
    /// </summary>
    internal sealed class EventSender
    {
        private struct Entry
        {
            public GameplayEvent Event; public uint Sequence, Previous; public bool Reliable;
            public int Sends; public uint First, Last;
        }

        /// <summary>In bits, for one that uses every field.</summary>
        internal const int LargestEvent = 232;
        private const uint LostAfterPackets = 3, RepeatAfterPackets = 20, OldTicks = 15;
        private readonly List<Entry> _entries = new List<Entry>(256);
        private uint _sequence, _lastReliable;

        public int Waiting => _entries.Count;

        public void Add(in GameplayEvent e)
        {
            EventDelivery delivery = EventCodec.DeliveryOf(e.Type);
            if (delivery == EventDelivery.Never) return;
            var entry = new Entry { Event = e, Sequence = ++_sequence, Previous = _lastReliable, Reliable = delivery == EventDelivery.Reliable };
            if (entry.Reliable) _lastReliable = entry.Sequence;
            _entries.Add(entry);
        }

        public void Write(BitWriter writer, uint packet, uint newestAcked, uint tick, int endBits)
        {
            writer.WriteVar(_sequence);
            Write(writer, packet, newestAcked, tick, endBits, true);
            Write(writer, packet, newestAcked, tick, endBits, false);
            writer.Write(false);
        }

        private void Write(BitWriter writer, uint packet, uint newestAcked, uint tick, int endBits, bool reliable)
        {
            int kept = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                bool keep = true;
                if (entry.Reliable == reliable)
                {
                    bool old = !reliable && tick - entry.Event.Tick > OldTicks;
                    if (!old && IsDue(entry, packet, newestAcked) && writer.Bits + LargestEvent <= endBits)
                    {
                        writer.Write(true);
                        writer.WriteVar(_sequence - entry.Sequence);
                        writer.Write(reliable);
                        if (reliable) writer.WriteVar(entry.Sequence - entry.Previous);
                        EventCodec.Write(writer, entry.Event, tick);
                        if (entry.Sends++ == 0) entry.First = packet;
                        else if (entry.Sends > 2) entry.First = entry.Last;
                        entry.Last = packet;
                        keep = reliable;
                    }
                    keep &= !old;
                }
                if (keep) _entries[kept++] = entry;
            }
            _entries.RemoveRange(kept, _entries.Count - kept);
        }

        private static bool IsDue(in Entry entry, uint packet, uint newestAcked) =>
            entry.Sends < 2 || newestAcked >= entry.Last + LostAfterPackets || packet - entry.Last >= RepeatAfterPackets;

        public void OnAcked(uint packet)
        {
            int kept = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                if (entry.Sends > 0 && (entry.First == packet || entry.Last == packet)) continue;
                _entries[kept++] = entry;
            }
            _entries.RemoveRange(kept, _entries.Count - kept);
        }
    }

    /// <summary>Puts received events back in order and hands them out when the picture reaches their tick.</summary>
    internal sealed class EventReceiver
    {
        private struct Entry { public GameplayEvent Event; public uint Sequence, Previous; public bool Reliable, Told; }

        private const uint LateTicks = 15;
        /// <summary>More than any match has on its way. A host that sends the future, or an order without a beginning, fills no more than this.</summary>
        internal const int MostPending = 4096;
        private readonly List<Entry> _pending = new List<Entry>(256), _incoming = new List<Entry>(64);
        private readonly WorldLayout _layout;
        private uint _lastReliable;

        public EventReceiver(WorldLayout layout) => _layout = layout;
        internal int Waiting => _pending.Count;

        /// <summary>Reads without keeping anything; <see cref="Accept"/> follows once the whole packet is known to be good.</summary>
        public void Read(ref BitReader reader, uint tick)
        {
            _incoming.Clear();
            uint newest = reader.ReadVar();
            while (reader.ReadBool() && !reader.Failed)
            {
                var entry = new Entry { Sequence = newest - reader.ReadVar(), Reliable = reader.ReadBool() };
                if (entry.Reliable) entry.Previous = entry.Sequence - reader.ReadVar();
                entry.Event = EventCodec.Read(ref reader, tick, _layout);
                _incoming.Add(entry);
            }
        }

        public void Accept()
        {
            foreach (Entry entry in _incoming)
            {
                if (_pending.Count >= MostPending) return;
                if (entry.Reliable && entry.Sequence <= _lastReliable) continue;
                int at = _pending.Count;
                while (at > 0 && _pending[at - 1].Sequence > entry.Sequence) at--;
                if (at > 0 && _pending[at - 1].Sequence == entry.Sequence) continue;
                _pending.Insert(at, entry);
            }
        }

        /// <summary>Whoever hears it has to act, so it does not wait for the picture. All others keep their order.</summary>
        internal static bool IsUrgent(in GameplayEvent e) => e.Type == GameplayEventType.BossWaveWindup ||
            e.Type == GameplayEventType.SpecialWindup && (e.Param == (byte)SpecialKind.Cable || e.Param == (byte)SpecialKind.Porter);

        public void Release(uint tick, List<GameplayEvent> into)
        {
            int kept = 0;
            for (int i = 0; i < _pending.Count; i++)
            {
                Entry entry = _pending[i];
                if (!entry.Told && IsUrgent(entry.Event))
                {
                    entry.Told = true;
                    into.Add(entry.Event);
                }
                if (entry.Event.Tick <= tick)
                {
                    if (!entry.Reliable)
                    {
                        if (tick - entry.Event.Tick <= LateTicks) into.Add(entry.Event);
                        continue;
                    }
                    if (entry.Previous == _lastReliable)
                    {
                        _lastReliable = entry.Sequence;
                        if (!entry.Told) into.Add(entry.Event);
                        continue;
                    }
                }
                _pending[kept++] = entry;
            }
            _pending.RemoveRange(kept, _pending.Count - kept);
        }
    }
}
