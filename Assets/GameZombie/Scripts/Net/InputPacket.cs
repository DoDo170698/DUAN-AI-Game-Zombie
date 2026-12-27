using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>
    /// What a client sends all the time: which snapshots arrived, and its last few commands. A lost packet costs nothing as
    /// long as one of the next ones arrives.
    /// </summary>
    internal sealed class InputPacket
    {
        public const int MaxCommands = 15;
        private const int ButtonBits = 12;
        private static readonly Field Angle = new Field(16, 8, 12);

        public uint NewestSnapshot, EarlierSnapshots, NewestCommand;
        /// <summary>The step of the match on the player's screen at the newest command; the picture moves one step per command.</summary>
        public uint SeenTick;
        public int Count;
        /// <summary>Oldest first; the last one has the number NewestCommand.</summary>
        public readonly SurvivorCommand[] Commands = new SurvivorCommand[MaxCommands];

        public int Write(byte[] packet)
        {
            var writer = new BitWriter(packet);
            writer.Write((uint)PacketKind.Input, 8);
            writer.Write(NewestSnapshot, 32);
            writer.Write(EarlierSnapshots, 32);
            writer.Write(NewestCommand, 32);
            writer.Write(SeenTick, 32);
            writer.Write((uint)Count, 4);
            bool speaks = false, picks = false, says = false;
            for (int i = 0; i < Count; i++)
            {
                speaks |= Commands[i].Voice != 0;
                picks |= Commands[i].Card != CardAction.None;
                says |= Commands[i].Word != QuickWord.None;
            }
            // A silent player pays one bit per packet, and so does one who picks no card or no word.
            writer.Write(speaks);
            writer.Write(picks);
            writer.Write(says);
            var previous = new Packed();
            for (int i = 0; i < Count; i++)
            {
                Packed now = Pack(Commands[i]);
                WriteCommand(writer, previous, now);
                if (speaks)
                {
                    writer.Write(previous.Voice != now.Voice);
                    if (previous.Voice != now.Voice) writer.Write((uint)now.Voice, 8);
                }
                if (picks)
                {
                    writer.Write(now.Card != 0);
                    if (now.Card != 0)
                    {
                        writer.Write((uint)now.Card, 3);
                        writer.Write((uint)now.Offer, 4);
                    }
                }
                if (says) writer.Write((uint)now.Word, 4);
                previous = now;
            }
            return writer.Bytes;
        }

        public bool Read(ref BitReader reader)
        {
            NewestSnapshot = reader.Read(32);
            EarlierSnapshots = reader.Read(32);
            NewestCommand = reader.Read(32);
            SeenTick = reader.Read(32);
            Count = (int)reader.Read(4);
            bool speaks = reader.ReadBool(), picks = reader.ReadBool(), says = reader.ReadBool();
            var value = new Packed();
            for (int i = 0; i < Count; i++)
            {
                ReadCommand(ref reader, ref value);
                if (speaks && reader.ReadBool()) value.Voice = (int)reader.Read(8);
                bool card = picks && reader.ReadBool();
                value.Card = card ? (int)reader.Read(3) : 0;
                value.Offer = card ? (int)reader.Read(4) : 0;
                value.Word = says ? (int)reader.Read(4) : 0;
                Commands[i] = Unpack(value);
                uint before = (uint)(Count - 1 - i);
                Commands[i].Tick = SeenTick > before ? SeenTick - before : 0u;
            }
            return !reader.Failed && NewestCommand >= Count;
        }

        /// <summary>The command as the host will see it. A client that predicts its own body must use this one.</summary>
        public static SurvivorCommand Rounded(in SurvivorCommand command) => Unpack(Pack(command));

        private struct Packed { public int MoveX, MoveY, Yaw, Pitch, Buttons, Select, Kind, Target, Voice, Card, Offer, Word; }

        private static Packed Pack(in SurvivorCommand c) => new Packed
        {
            MoveX = Quantize.Signed(c.Move.x, 1f / 63f, 7), MoveY = Quantize.Signed(c.Move.y, 1f / 63f, 7),
            Yaw = Quantize.Angle(c.Yaw, 16), Pitch = Quantize.Pitch(c.Pitch), Buttons = (int)c.Buttons & ((1 << ButtonBits) - 1),
            Select = (int)c.SelectWeapon & 3, Kind = (int)c.InteractKind & 15, Target = Mathf.Clamp(c.InteractTargetId, -1, 510) + 1, Voice = c.Voice,
            Card = (int)c.Card & 7, Offer = c.Card != CardAction.None ? c.CardOffer & 15 : 0, Word = (int)c.Word & 15
        };

        private static SurvivorCommand Unpack(in Packed p) => new SurvivorCommand
        {
            Move = new Vector2(Quantize.Signed(p.MoveX, 1f / 63f, 7), Quantize.Signed(p.MoveY, 1f / 63f, 7)),
            Yaw = Quantize.Angle(p.Yaw, 16), Pitch = Quantize.Pitch(p.Pitch), Buttons = (CommandButtons)p.Buttons,
            SelectWeapon = (WeaponSlot)p.Select, InteractKind = (InteractKind)p.Kind, InteractTargetId = p.Target - 1, Voice = (byte)p.Voice,
            Card = (CardAction)p.Card, CardOffer = (byte)p.Offer, Word = (QuickWord)p.Word
        };

        private static void WriteCommand(BitWriter writer, in Packed old, in Packed now)
        {
            bool move = old.MoveX != now.MoveX || old.MoveY != now.MoveY, look = old.Yaw != now.Yaw || old.Pitch != now.Pitch;
            bool rest = old.Buttons != now.Buttons || old.Select != now.Select || old.Kind != now.Kind || old.Target != now.Target;
            writer.Write(move);
            if (move)
            {
                writer.Write((uint)now.MoveX, 7);
                writer.Write((uint)now.MoveY, 7);
            }
            writer.Write(look);
            if (look)
            {
                writer.Write(old.Yaw != now.Yaw);
                if (old.Yaw != now.Yaw) DeltaCodec.WriteValue(writer, Angle, old.Yaw, now.Yaw);
                writer.Write(old.Pitch != now.Pitch);
                if (old.Pitch != now.Pitch) DeltaCodec.WriteValue(writer, Angle, old.Pitch, now.Pitch);
            }
            writer.Write(rest);
            if (!rest) return;
            writer.Write((uint)now.Buttons, ButtonBits);
            writer.Write((uint)now.Select, 2);
            writer.Write((uint)now.Kind, 4);
            writer.Write((uint)now.Target, 9);
        }

        private static void ReadCommand(ref BitReader reader, ref Packed value)
        {
            if (reader.ReadBool())
            {
                value.MoveX = (int)reader.Read(7);
                value.MoveY = (int)reader.Read(7);
            }
            if (reader.ReadBool())
            {
                if (reader.ReadBool()) value.Yaw = DeltaCodec.ReadValue(ref reader, Angle, value.Yaw);
                if (reader.ReadBool()) value.Pitch = DeltaCodec.ReadValue(ref reader, Angle, value.Pitch);
            }
            if (!reader.ReadBool()) return;
            value.Buttons = (int)reader.Read(ButtonBits);
            value.Select = (int)reader.Read(2);
            value.Kind = (int)reader.Read(4);
            value.Target = (int)reader.Read(9);
        }
    }
}
