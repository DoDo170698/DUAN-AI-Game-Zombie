using System;
using GameZombie.Sim;

namespace GameZombie.Net
{
    /// <summary>One quantised value. Small and Medium are the sizes of a short difference, Full the size of the value itself.</summary>
    internal readonly struct Field
    {
        public readonly int Small, Medium, Full;
        public Field(int full, int small = 0, int medium = 0) { Full = full; Small = small; Medium = medium; }
        public int Mask => Full == 32 ? -1 : (1 << Full) - 1;
    }

    /// <summary>The fields of one kind of thing, in groups that tend to change together. A quiet group costs one bit.</summary>
    internal sealed class Schema
    {
        public readonly Field[] Fields;
        public readonly int[] GroupEnds;

        public Schema(params Field[][] groups)
        {
            GroupEnds = new int[groups.Length];
            int count = 0;
            for (int i = 0; i < groups.Length; i++) GroupEnds[i] = count += groups[i].Length;
            Fields = new Field[count];
            count = 0;
            foreach (Field[] group in groups)
            {
                group.CopyTo(Fields, count);
                count += group.Length;
            }
        }

        public int Count => Fields.Length;
    }

    internal static class MatchField { public const int Phase = 0, Result = 1, Reason = 2, PhaseEnd = 3, Holdout = 4, Kills = 5, Escaped = 6, Pacing = 7, Intensity = 8; }
    internal static class GateField { public const int Mode = 0, Progress = 1; }
    internal static class ZombieField
    {
        public const int X = 0, Z = 1, Yaw = 2, Speed = 3, Mode = 4, ModeStart = 5, Target = 6, Y = 7, Alive = 8, Generation = 9, Variant = 10;
    }
    internal static class SurvivorField
    {
        public const int X = 0, Y = 1, Z = 2, VelocityX = 3, VelocityY = 4, VelocityZ = 5, Yaw = 6, Pitch = 7,
            IsHuman = 8, Life = 9, Grounded = 10, Crouching = 11, Aiming = 12, Health = 13, Medkits = 14, Active = 15,
            PrimaryId = 16, PrimaryMagazine = 17, PrimaryReserve = 18, PrimaryReady = 19, PistolMagazine = 20, PistolReserve = 21, PistolReady = 22,
            Reloading = 23, ReloadEnd = 24, EquipEnd = 25, ShoveEnd = 26, InvulnerableEnd = 27, BleedoutEnd = 28,
            Ads = 29, Spread = 30, RecoilPitch = 31, RecoilYaw = 32,
            Action = 33, ActionTarget = 34, ActionProgress = 35, Reviver = 36,
            Kills = 37, Headshots = 38, TimesDowned = 39, Revives = 40, ShotsFired = 41, ShotsHit = 42, Outcome = 43, Noise = 44,
            Lured = 45, KillsWhileDowned = 46, Helmets = 47, WatchSeconds = 48, Speakers = 49, ZoneEntry = 50,
            PushX = 51, PushY = 52, PushZ = 53, PushEnd = 54,
            PistolId = 55, PrimaryRounds = 56, PrimaryRoundsLeft = 57, PrimarySilenced = 58, PistolRounds = 59, PistolRoundsLeft = 60, PistolSilenced = 61,
            Armor = 62, Throwable = 63, Throwables = 64, BoostEnd = 65;
    }
    /// <summary>Three cards, the number of the offer, and how many turns are open. The same in a hand and for the team.</summary>
    internal static class OfferField { public const int A = 0, B = 1, C = 2, Number = 3, Turns = 4; }
    internal static class HandField
    {
        public const int Owned = 0, Offer = 1, Rerolls = 6, LureEnd = 7, LureReady = 8, BlockReady = 9, WhistleReady = 10, SteadyEnd = 11, LidReady = 12, Hidden = 13, Lamp = 14;
    }
    internal static class TeamField { public const int Owned = 0, Offer = 1, Cabinets = 6, Votes = 7, VoteEnd = 8, Spree = 9, Horn = 10, HornEnd = 11, HornX = 12, HornY = 13, HornZ = 14, Stash = 15; }
    internal static class SpecialField
    {
        public const int Kind = 0, Slot = 1, Phase = 2, Revealed = 3, Countered = 4, PartHealth = 5, PhaseEnd = 6, Watchers = 7, OtherPartHealth = 8;
    }
    internal static class DropField { public const int X = 0, Y = 1, Z = 2; }
    internal static class BossField
    {
        public const int Act = 0, Stage = 1, Slot = 2, ActEnd = 3, ChorusEnd = 4, Hint = 5, Wave = 6, Speaker = 7, Louder = 8;
    }
    internal static class CircleField { public const int Mode = 0, End = 1; }
    internal static class MarkField { public const int Kind = 0, Called = 1, Slot = 2, Generation = 3, End = 4, X = 5, Y = 6, Z = 7; }

    internal static class KaraokeField { public const int Mode = 0, End = 1; }
    internal static class RunField { public const int Door = 0, Outside = 1, Road = 2, Votes = 3, VoteEnd = 4, SafeEnd = 5; }

    /// <summary>A row of equal things that are sent field by field.</summary>
    internal readonly struct Block
    {
        public readonly Schema Schema;
        public readonly int Start, Count;

        public Block(Schema schema, int start, int count)
        {
            Schema = schema;
            Start = start;
            Count = count;
        }

        public int At(int index) => Start + index * Schema.Count;
    }

    /// <summary>Where every value of the replicated world sits in one flat array. Both ends build it from the same level.</summary>
    internal sealed class WorldLayout
    {
        public static readonly Schema Match = new Schema(
            new[] { new Field(3), new Field(2), new Field(2), new Field(16), new Field(16) },
            new[] { new Field(16, 4, 8), new Field(3), new Field(3), new Field(7, 3) });
        public static readonly Schema Gate = new Schema(new[] { new Field(2), new Field(8, 5) });
        public static readonly Schema Zombie = new Schema(
            new[] { new Field(17, 5, 8), new Field(17, 5, 8), new Field(8, 4), new Field(7, 3) },
            new[] { new Field(3), new Field(16), new Field(3) },
            new[] { new Field(13, 5), new Field(1), new Field(16), new Field(2) });
        public static readonly Schema Survivor = new Schema(
            new[]
            {
                new Field(17, 5, 8), new Field(13, 5), new Field(17, 5, 8), new Field(12, 6, 9), new Field(12, 6, 9), new Field(12, 6, 9),
                new Field(16, 8, 12), new Field(16, 8, 12)
            },
            new[] { new Field(1), new Field(2), new Field(1), new Field(1), new Field(1), new Field(8, 5), new Field(3), new Field(2) },
            new[]
            {
                new Field(4), new Field(8, 3), new Field(10, 5), new Field(16, 5, 8), new Field(8, 3), new Field(10, 5), new Field(16, 5, 8)
            },
            new[] { new Field(1), new Field(16, 5, 8), new Field(16, 5, 8), new Field(16, 5, 8), new Field(16, 5, 8), new Field(16, 5, 8) },
            new[] { new Field(7, 4), new Field(8, 4), new Field(9, 5), new Field(9, 5) },
            new[] { new Field(4), new Field(9), new Field(8, 5), new Field(3) },
            new[]
            {
                new Field(16, 3, 8), new Field(16, 3, 8), new Field(8, 3), new Field(8, 3), new Field(16, 3, 8), new Field(16, 3, 8), new Field(2),
                new Field(20, 6, 10)
            },
            // For the titles after the match.
            new[] { new Field(16, 3, 8), new Field(8, 3), new Field(8, 3), new Field(12, 3), new Field(4), new Field(20) },
            new[] { new Field(12), new Field(12), new Field(12), new Field(16) },
            // What was found on the way.
            new[]
            {
                new Field(4), new Field(2), new Field(7, 2), new Field(1), new Field(2), new Field(7, 2), new Field(1), new Field(7, 5), new Field(4), new Field(2), new Field(16)
            });
        public static readonly Schema Hand = new Schema(
            new[] { new Field(32), new Field(6), new Field(6), new Field(6), new Field(4), new Field(3), new Field(1) },
            new[] { new Field(16), new Field(16), new Field(16), new Field(16) },
            new[] { new Field(16), new Field(16), new Field(1), new Field(6) });
        public static readonly Schema Team = new Schema(
            new[] { new Field(32), new Field(6), new Field(6), new Field(6), new Field(4), new Field(3), new Field(2) },
            new[] { new Field(12), new Field(16) },
            new[] { new Field(16), new Field(2), new Field(16), new Field(17), new Field(13), new Field(17), new Field(24) });
        public static readonly Schema Special = new Schema(
            new[] { new Field(3), new Field(8), new Field(3), new Field(1), new Field(1) },
            new[] { new Field(7), new Field(16), new Field(6), new Field(7) });
        public static readonly Schema Drop = new Schema(new[] { new Field(17), new Field(13), new Field(17) });
        public static readonly Schema Boss = new Schema(
            new[] { new Field(3), new Field(2), new Field(8), new Field(16), new Field(16), new Field(2), new Field(8) },
            new[] { new Field(11, 5, 8), new Field(3) });
        public static readonly Schema Circle = new Schema(new[] { new Field(2), new Field(16) });
        public static readonly Schema Mark = new Schema(
            new[] { new Field(2), new Field(1), new Field(8), new Field(16), new Field(16), new Field(17), new Field(13), new Field(17) });

        public static readonly Schema Run = new Schema(
            new[] { new Field(1), new Field(6), new Field(2) },
            new[] { new Field(12), new Field(16), new Field(16) });

        public static readonly Schema KaraokeSet = new Schema(new[] { new Field(2), new Field(16) });

        /// <summary>Places for special zombies, and cabinets, circles and karaoke sets in a level.</summary>
        public const int MostSpecials = 8, MostCabinets = 2, MostCircles = 3, MostKaraoke = 8;

        public readonly int Survivors, Gates, Pickups, Zombies, Drops, Circles, Karaoke, Length;
        /// <summary>From this pickup on they are places for finds, and more than there or gone is sent of them.</summary>
        public readonly int FirstFind;
        /// <summary>Everything that is sent field by field, in the order of the packet.</summary>
        public readonly Block[] Blocks;
        private readonly Block _survivors, _gates, _hands, _team, _specials, _drops, _boss, _circles, _marks, _run, _karaoke;
        private readonly int _pickupStart, _zombieStart;

        /// <param name="drops">How many of the pickups are places for what zombies drop. Only those move.</param>
        /// <param name="circles">A level without them has no boss either, and nothing about one is sent.</param>
        /// <param name="finds">How many of the pickups, the last ones, are places for finds.</param>
        public WorldLayout(int survivors, int gates, int pickups, int zombies, int drops = 0, int circles = 0, int finds = 0, int karaoke = 0)
        {
            if (survivors < 1 || survivors > 6 || gates < 0 || gates > 15 || pickups < 0 || pickups > 255 || zombies < 0 || zombies > 254 || drops + finds > pickups || finds < 0 || circles < 0 || circles > MostCircles ||
                karaoke < 0 || karaoke > MostKaraoke)
                throw new ArgumentOutOfRangeException(nameof(survivors), "The world does not fit the packet format.");
            Survivors = survivors;
            Gates = gates;
            Pickups = pickups;
            Zombies = zombies;
            Drops = drops;
            Circles = circles;
            Karaoke = karaoke;
            FirstFind = pickups - finds;
            int length = 0;
            Block Add(Schema schema, int count)
            {
                var block = new Block(schema, length, count);
                length += count * schema.Count;
                return block;
            }
            Blocks = new[]
            {
                Add(Match, 1), _survivors = Add(Survivor, survivors), _gates = Add(Gate, gates), _hands = Add(Hand, survivors), _team = Add(Team, 1),
                _specials = Add(Special, MostSpecials), _drops = Add(Drop, drops), _boss = Add(Boss, circles > 0 ? 1 : 0), _circles = Add(Circle, circles), _marks = Add(Mark, survivors), _run = Add(Run, 1), _karaoke = Add(KaraokeSet, karaoke)
            };
            _pickupStart = length;
            _zombieStart = _pickupStart + pickups;
            Length = _zombieStart + zombies * Zombie.Count;
        }

        /// <summary>The same on both ends, because both have the level.</summary>
        public static WorldLayout Of(LevelData level, int survivors, int zombies)
        {
            if (level.Cabinets.Count > MostCabinets) throw new ArgumentException("The packet format has room for " + MostCabinets + " cabinets.", nameof(level));
            if (level.Circles.Count > MostCircles) throw new ArgumentException("The packet format has room for " + MostCircles + " circles.", nameof(level));
            if (level.Karaoke.Count > MostKaraoke) throw new ArgumentException("The packet format has room for " + MostKaraoke + " karaoke sets.", nameof(level));
            int drops = 0;
            for (int id = 0; id < level.Pickups.Count; id++) if (level.Pickups[id].Kind == PickupKind.AmmoHalf) drops++;
            return new WorldLayout(survivors, level.Gates.Count, level.Pickups.Count, zombies, drops, level.Circles.Count, level.Finds.Count, level.Karaoke.Count);
        }

        public int SurvivorAt(int id) => _survivors.At(id);
        public int GateAt(int id) => _gates.At(id);
        public int HandAt(int id) => _hands.At(id);
        public int TeamAt => _team.Start;
        public int SpecialAt(int index) => _specials.At(index);
        public int DropAt(int index) => _drops.At(index);
        public bool HasBoss => Circles > 0;
        public int BossAt => _boss.Start;
        public int CircleAt(int id) => _circles.At(id);
        public int MarkAt(int survivorId) => _marks.At(survivorId);
        public int RunAt => _run.Start;
        public int KaraokeAt(int id) => _karaoke.At(id);
        public int PickupAt(int id) => _pickupStart + id;
        public int ZombieAt(int slot) => _zombieStart + slot * Zombie.Count;
    }

    /// <summary>Differences between two quantised worlds.</summary>
    internal static class DeltaCodec
    {
        public static void WriteEntity(BitWriter writer, Schema schema, int[] known, int[] now, int at)
        {
            int field = 0;
            foreach (int end in schema.GroupEnds)
            {
                bool changed = false;
                for (int i = field; i < end; i++) changed |= known[at + i] != now[at + i];
                writer.Write(changed);
                if (changed)
                    for (int i = field; i < end; i++)
                    {
                        bool different = known[at + i] != now[at + i];
                        writer.Write(different);
                        if (different) WriteValue(writer, schema.Fields[i], known[at + i], now[at + i]);
                    }
                field = end;
            }
        }

        /// <summary>The target already holds the known values.</summary>
        public static void ReadEntity(ref BitReader reader, Schema schema, int[] target, int at)
        {
            int field = 0;
            foreach (int end in schema.GroupEnds)
            {
                if (reader.ReadBool())
                    for (int i = field; i < end; i++)
                        if (reader.ReadBool()) target[at + i] = ReadValue(ref reader, schema.Fields[i], target[at + i]);
                field = end;
            }
        }

        public static void WriteValue(BitWriter writer, in Field field, int known, int now)
        {
            if (field.Small > 0)
            {
                // Wraps around, so an angle passing 360 degrees is still a short difference. It is never zero here.
                int difference = ((now - known) & field.Mask) << (32 - field.Full) >> (32 - field.Full);
                uint folded = (uint)((difference << 1) ^ (difference >> 31)) - 1u;
                if (folded < 1u << field.Small)
                {
                    writer.Write(0u, 1);
                    writer.Write(folded, field.Small);
                    return;
                }
                writer.Write(1u, 1);
                if (field.Medium > 0)
                {
                    bool medium = folded < 1u << field.Medium;
                    writer.Write(!medium);
                    if (medium)
                    {
                        writer.Write(folded, field.Medium);
                        return;
                    }
                }
            }
            writer.Write((uint)now, field.Full);
        }

        public static int ReadValue(ref BitReader reader, in Field field, int known)
        {
            if (field.Small > 0)
            {
                if (!reader.ReadBool()) return Apply(field, known, reader.Read(field.Small));
                if (field.Medium > 0 && !reader.ReadBool()) return Apply(field, known, reader.Read(field.Medium));
            }
            return (int)reader.Read(field.Full);
        }

        private static int Apply(in Field field, int known, uint folded)
        {
            folded++;
            int difference = (int)(folded >> 1) ^ -(int)(folded & 1u);
            return (known + difference) & field.Mask;
        }
    }
}
