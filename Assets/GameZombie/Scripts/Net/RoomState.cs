using System;
using System.Collections.Generic;
using GameZombie.Sim;

namespace GameZombie.Net
{
    public enum RoomPhase : byte { Lobby, Match }
    /// <summary>
    /// Away: the line of a player broke and a bot plays for them; the seat waits. Idle: the player is there but has not
    /// touched anything for a while, and a bot plays until the next key.
    /// </summary>
    public enum SeatHolder : byte { Bot, Person, Away, Idle }

    public struct RoomSeat
    {
        public SeatHolder Holder;
        /// <summary>Null for a bot.</summary>
        public string Name;
        /// <summary>Who it is, as long as the room is open: the host gives everybody a number of his own, and the same one again after a break. 0 for a bot.</summary>
        public ushort Person;
        public WeaponId Weapon;
        public bool Ready;
        /// <summary>Starts a run with the second card of his job. The room takes the player's word for it: nobody gets stronger by it.</summary>
        public bool SecondCard;
        /// <summary>A person who has not touched anything for so long that a bot is about to take over.</summary>
        public bool Leaving;
        /// <summary>The line of somebody ends here, whoever moves the survivor.</summary>
        public bool IsPresent => Holder == SeatHolder.Person || Holder == SeatHolder.Idle;
    }

    /// <summary>Who sits where. The number of a seat is the number of the survivor. In the lobby everybody may change to the seat of a bot, the host too.</summary>
    public sealed class RoomState
    {
        public const int SeatCount = 6;

        public RoomPhase Phase;
        /// <summary>Counts the matches of the room; a new number is a new match.</summary>
        public byte Round;
        /// <summary>What the match of this round is a stage of.</summary>
        public RunStage Run;
        /// <summary>What the host wants to play next, for everybody to read in the lobby: a run of this kind, or a match on its own.</summary>
        public bool NextIsRun;
        public RunVariant Next = RunVariant.Usual;
        public int HostSeat;
        public readonly RoomSeat[] Seats = new RoomSeat[SeatCount];

        public string HostName => Seats[HostSeat].Name ?? PlayerName.Default;
        /// <summary>Players who are there, without bots and broken lines.</summary>
        public int People
        {
            get
            {
                int count = 0;
                foreach (RoomSeat seat in Seats) if (seat.IsPresent) count++;
                return count;
            }
        }

        internal bool Has(string name) => name != null && Array.Exists(Seats, seat => seat.Name == name);

        public void CopyFrom(RoomState other)
        {
            Phase = other.Phase;
            Round = other.Round;
            Run = other.Run;
            NextIsRun = other.NextIsRun;
            Next = other.Next;
            HostSeat = other.HostSeat;
            other.Seats.CopyTo(Seats, 0);
        }

        internal void Write(BitWriter writer)
        {
            writer.Write((uint)Phase, 1);
            writer.Write(Round, 8);
            writer.Write(Run.Exists);
            if (Run.Exists)
            {
                writer.Write64(Run.Seed);
                writer.Write(Run.Stage, 3);
                writer.Write(Run.Choices, 8);
                Write(writer, Run.Variant);
            }
            else writer.Write(Run.Variant.LongWarnings);
            writer.Write(NextIsRun);
            Write(writer, Next);
            writer.Write((uint)HostSeat, 3);
            foreach (RoomSeat seat in Seats)
            {
                writer.Write((uint)seat.Holder, 2);
                writer.Write(seat.Leaving);
                writer.Write(seat.Weapon == WeaponId.Shotgun);
                writer.Write(seat.Ready);
                writer.Write(seat.SecondCard);
                if (seat.Holder == SeatHolder.Bot) continue;
                PlayerName.Write(writer, seat.Name);
                writer.Write(seat.Person, 16);
            }
        }

        internal bool Read(ref BitReader reader)
        {
            Phase = (RoomPhase)reader.Read(1);
            Round = (byte)reader.Read(8);
            Run = reader.ReadBool() ? new RunStage(reader.Read64(), (byte)reader.Read(3), (byte)reader.Read(8), ReadVariant(ref reader)) : RunStage.Alone(reader.ReadBool());
            if (Run.Choices >> Run.Stage != 0) reader.Fail();
            NextIsRun = reader.ReadBool();
            Next = ReadVariant(ref reader);
            HostSeat = (int)reader.Read(3);
            if (HostSeat >= SeatCount) reader.Fail();
            for (int i = 0; i < SeatCount; i++)
            {
                var seat = new RoomSeat { Holder = (SeatHolder)reader.Read(2), Leaving = reader.ReadBool(), Weapon = reader.ReadBool() ? WeaponId.Shotgun : WeaponId.Rifle, Ready = reader.ReadBool(), SecondCard = reader.ReadBool() };
                if (seat.Leaving && seat.Holder != SeatHolder.Person) reader.Fail();
                if (seat.Holder != SeatHolder.Bot) (seat.Name, seat.Person) = (PlayerName.Read(ref reader), (ushort)reader.Read(16));
                Seats[i] = seat;
            }
            return !reader.Failed;
        }

        private static void Write(BitWriter writer, RunVariant variant)
        {
            writer.Write(variant.Difficulty, 2);
            writer.Write(variant.CardPool, 32);
            writer.Write(variant.LongWarnings);
        }

        private static RunVariant ReadVariant(ref BitReader reader)
        {
            var variant = new RunVariant((byte)reader.Read(2), reader.Read(32), reader.ReadBool());
            if (variant.Difficulty >= RunVariant.Difficulties) reader.Fail();
            return variant;
        }
    }

    public enum RoomNewsKind : byte { Joined, Left, LostLine, CameBack, Difficulty, WentIdle, Returned, Moved }

    public readonly struct RoomNews
    {
        public readonly RoomNewsKind Kind;
        public readonly int Seat;
        public readonly string Name;
        /// <summary>Of the next run, which the host has just chosen.</summary>
        public readonly byte Difficulty;
        private RoomNews(RoomNewsKind kind, int seat, string name, byte difficulty = 0) => (Kind, Seat, Name, Difficulty) = (kind, seat, name, difficulty);

        /// <summary>What happened between two states of a room. Nobody needs news about themselves.</summary>
        public static void Compare(RoomState before, RoomState after, int ownSeat, List<RoomNews> news)
        {
            news.Clear();
            bool chose = !before.NextIsRun || before.Next.Difficulty != after.Next.Difficulty;
            if (ownSeat != after.HostSeat && after.Phase == RoomPhase.Lobby && after.NextIsRun && chose)
                news.Add(new RoomNews(RoomNewsKind.Difficulty, after.HostSeat, after.HostName, after.Next.Difficulty));
            for (int id = 0; id < RoomState.SeatCount; id++)
            {
                RoomSeat old = before.Seats[id], now = after.Seats[id];
                if (id == ownSeat) continue;
                bool other = old.Name != now.Name;
                // Names are unique in a room: who is in another seat now has only moved.
                if (old.Holder != SeatHolder.Bot && other && !after.Has(old.Name)) news.Add(new RoomNews(RoomNewsKind.Left, id, old.Name));
                if (now.IsPresent && other && before.Has(now.Name)) news.Add(new RoomNews(RoomNewsKind.Moved, id, now.Name));
                else if (now.IsPresent && other) news.Add(new RoomNews(RoomNewsKind.Joined, id, now.Name));
                else if (now.IsPresent && old.Holder == SeatHolder.Away) news.Add(new RoomNews(RoomNewsKind.CameBack, id, now.Name));
                else if (now.Holder == SeatHolder.Away && old.IsPresent) news.Add(new RoomNews(RoomNewsKind.LostLine, id, now.Name));
                // In the lobby nobody plays, so nobody is idle.
                else if (after.Phase == RoomPhase.Match && now.IsPresent && now.Holder != old.Holder) news.Add(new RoomNews(now.Holder == SeatHolder.Idle ? RoomNewsKind.WentIdle : RoomNewsKind.Returned, id, now.Name));
            }
        }
    }
}
