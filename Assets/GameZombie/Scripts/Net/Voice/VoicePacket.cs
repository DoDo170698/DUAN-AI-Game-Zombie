using System;

namespace GameZombie.Net
{
    /// <summary>Near: from the mouth of a body in the match. Radio: one of the two is dead. Room: there is no match, all are together.</summary>
    public enum VoiceManner : byte { Near, Radio, Room }

    public delegate void HandleVoice(in VoicePacket packet);

    /// <summary>
    /// 40 ms of somebody's voice. Only whole bytes, so the host passes a packet on without unpacking it. A guest fills in the
    /// seat, the host checks it and decides the body and the manner.
    /// </summary>
    public struct VoicePacket
    {
        public const int HeaderBytes = 8, MostBytes = HeaderBytes + VoiceFormat.MostDataBytes + NetProtocol.ChecksumBytes;
        /// <summary>Three bits for the clock, three for the codec.</summary>
        private const int FormatLimit = 64;

        /// <summary>Who speaks, and the survivor whose mouth it is: another one while a dead player goes on as a bot.</summary>
        public int Seat, Body;
        public VoiceManner Manner;
        /// <summary>0 to 7, another one whenever the microphone was closed: Time has nothing to do with the last one then.</summary>
        public byte Clock;
        public byte Codec;
        /// <summary>One more with every packet of a speaker, also after a pause.</summary>
        public ushort Number;
        /// <summary>When the sound begins, in blocks of 20 ms. It counts through the pauses.</summary>
        public ushort Time;
        /// <summary>As in SurvivorCommand.Voice. It says how far the voice carries.</summary>
        public byte Loudness;
        /// <summary>What the codec wrote, from At in an array that is used again after the call.</summary>
        public byte[] Data;
        public int At, Length;

        /// <returns>Length without checksum.</returns>
        internal int Write(byte[] packet)
        {
            packet[0] = (byte)PacketKind.Voice;
            packet[1] = (byte)(Seat | Body << 3 | (int)Manner << 6);
            packet[2] = (byte)(Clock | Codec << 3);
            packet[3] = (byte)Number;
            packet[4] = (byte)(Number >> 8);
            packet[5] = (byte)Time;
            packet[6] = (byte)(Time >> 8);
            packet[7] = Loudness;
            if (Data != packet) Buffer.BlockCopy(Data, At, packet, HeaderBytes, Length);
            return HeaderBytes + Length;
        }

        /// <param name="packet">Its checksum is right already.</param>
        internal static bool TryRead(byte[] packet, int length, out VoicePacket voice)
        {
            voice = default;
            int content = length - NetProtocol.ChecksumBytes;
            if (content <= HeaderBytes || content > HeaderBytes + VoiceFormat.MostDataBytes || packet[2] >= FormatLimit) return false;
            voice = new VoicePacket
            {
                Seat = packet[1] & 7, Body = packet[1] >> 3 & 7, Manner = (VoiceManner)(packet[1] >> 6), Clock = (byte)(packet[2] & 7), Codec = (byte)(packet[2] >> 3),
                Number = (ushort)(packet[3] | packet[4] << 8), Time = (ushort)(packet[5] | packet[6] << 8), Loudness = packet[7],
                Data = packet, At = HeaderBytes, Length = content - HeaderBytes
            };
            return voice.Seat < RoomState.SeatCount && voice.Body < RoomState.SeatCount && voice.Manner <= VoiceManner.Room;
        }

        /// <summary>For the length limit, before anything is known to be right.</summary>
        internal static bool IsVoice(byte[] packet, int length) => length > 0 && packet[0] == (byte)PacketKind.Voice;
    }

    /// <summary>How far a voice carries. It grows at once and shrinks slowly, so whoever hears the start of a sentence also hears its end.</summary>
    public struct VoiceReach
    {
        private const float LossPerSecond = 8f;
        public float Metres { get; private set; }

        public void Follow(float metres, float dt) => Metres = Math.Max(metres, Metres - LossPerSecond * dt);
    }
}
