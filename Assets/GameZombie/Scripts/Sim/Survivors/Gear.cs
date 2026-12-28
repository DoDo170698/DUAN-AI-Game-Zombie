using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What lies about besides guns, medkits and ammunition. Sent as a number: new ones go to the end.</summary>
    public enum GearKind : byte { None, FireRounds, BlastRounds, PierceRounds, Grenade, Molotov, Firecracker, Vest, Drink, Silencer }

    /// <summary>What a gun fires until the tin is empty. The numbers are those of <see cref="GearKind"/>.</summary>
    public enum RoundKind : byte { Plain, Fire, Blast, Pierce }

    /// <summary>What lies in a place for finds, as one small number: 0 for nothing, then the guns, from 16 on the gear.</summary>
    public static class FindCode
    {
        public const int FirstGear = 16, Last = FirstGear - 1 + (int)GearKind.Silencer;

        public static byte Of(WeaponId gun) => (byte)((int)gun + 1);
        public static byte Of(GearKind gear) => (byte)(FirstGear - 1 + (int)gear);
        public static byte Of(in PickupState pickup) => pickup.Kind == PickupKind.Gear ? Of(pickup.Gear) : Of(pickup.Gun.Id);
        public static bool IsGear(int code) => code >= FirstGear;
        public static WeaponId Gun(int code) => (WeaponId)(code - 1);
        public static GearKind Gear(int code) => (GearKind)(code - FirstGear + 1);
        public static bool IsValid(int code) => code >= 0 && code <= WeaponIds.Count || code >= FirstGear && code <= Last;
    }

    /// <summary>Who has a use for what. The simulation, the bots and the HUD ask the same questions.</summary>
    public static class GearRules
    {
        public static bool IsThrown(GearKind gear) => gear >= GearKind.Grenade && gear <= GearKind.Firecracker;
        public static bool IsRounds(GearKind gear) => gear >= GearKind.FireRounds && gear <= GearKind.PierceRounds;
        public static RoundKind RoundsOf(GearKind gear) => IsRounds(gear) ? (RoundKind)gear : RoundKind.Plain;

        /// <summary>Enough for two magazines, whatever the gun.</summary>
        public static int RoundsInTin(MatchConfig config, WeaponId gun) =>
            Mathf.Clamp(config.Weapons[(int)gun].magazineSize * config.Gear.tinMagazines, config.Gear.tinLeast, config.Gear.tinMost);

        /// <summary>The gun that gets a tin or a silencer: the big one, or the sidearm when that one has no use for it. None when neither has.</summary>
        public static WeaponSlot GunFor(MatchConfig config, in SurvivorState s, GearKind gear) =>
            Fits(config, s.Primary, gear) ? WeaponSlot.Primary : Fits(config, s.Pistol, gear) ? WeaponSlot.Pistol : WeaponSlot.None;

        private static bool Fits(MatchConfig config, in WeaponState gun, GearKind gear)
        {
            WeaponConfig numbers = config.Weapons[(int)gun.Id];
            // Blades, shells and arrows take neither.
            if (numbers.IsMelee || numbers.blastRadius > 0f || gun.Id == WeaponId.Crossbow) return false;
            return gear == GearKind.Silencer ? !gun.Silenced : gun.Rounds != RoundsOf(gear) || gun.RoundsLeft < RoundsInTin(config, gun.Id);
        }

        /// <summary>False when it would be wasted on this survivor.</summary>
        public static bool Helps(IMatchView view, int id, GearKind gear)
        {
            ref readonly SurvivorState s = ref view.Survivor(id);
            if (IsThrown(gear)) return s.Throwables == 0 || s.Throwable != gear || s.Throwables < view.Config.Gear.throwMost;
            switch (gear)
            {
                case GearKind.Vest: return s.Armor < view.Config.Gear.vestPoints;
                case GearKind.Drink: return s.Health < CardRules.MostHealth(view, id) || s.BoostLeft < view.Config.Gear.drinkSeconds * 0.5f;
                case GearKind.None: return false;
                default: return GunFor(view.Config, s, gear) != WeaponSlot.None;
            }
        }
    }

    /// <summary>The way of something thrown: in an arc, off the walls, to the ground. The hand, the bots and the line on the screen share it.</summary>
    public static class ThrowPath
    {
        public const int MostPoints = 64;
        private const float StepSeconds = 0.05f, LongestDrop = 12f, Bounce = 0.3f, Clear = 0.06f;
        /// <summary>Steeper than this a surface is a wall.</summary>
        private const float FloorNormal = 0.6f;
        private const float HandDrop = 0.15f, HandAhead = 0.35f;

        public static Vector3 Hand(in SurvivorState s, float yaw, SurvivorConfig config) =>
            SurvivorGeometry.EyePosition(s, config) + Vector3.down * HandDrop + SurvivorGeometry.Forward(yaw, 0f) * HandAhead;

        public static Vector3 Velocity(float yaw, float pitch, GearConfig gear) =>
            SurvivorGeometry.Forward(yaw, pitch) * gear.throwSpeed + Vector3.up * gear.throwLift;

        /// <param name="points">Gets the corners of the way, when it is not null.</param>
        /// <returns>How many points there are.</returns>
        public static int Trace(IWorldQuery world, Vector3 from, Vector3 velocity, float gravity, Vector3[] points, out Vector3 landing, out float seconds)
        {
            Vector3 at = from;
            int count = 0;
            if (points != null) points[count++] = at;
            seconds = 0f;
            for (int step = 1; step < MostPoints; step++)
            {
                Vector3 move = velocity * StepSeconds + Vector3.down * (0.5f * gravity * StepSeconds * StepSeconds);
                float length = move.magnitude;
                velocity += Vector3.down * (gravity * StepSeconds);
                seconds += StepSeconds;
                WorldHit wall = default;
                bool hit = length > 1e-4f && world.Raycast(at, move / length, length + Clear, out wall);
                if (!hit) at += move;
                else
                {
                    at = wall.Point + wall.Normal * Clear;
                    if (wall.Normal.y >= FloorNormal)
                    {
                        if (points != null) points[count++] = wall.Point;
                        landing = wall.Point;
                        return count;
                    }
                    velocity = Vector3.Reflect(velocity, wall.Normal) * Bounce;
                }
                if (points != null) points[count++] = at;
            }
            landing = world.Raycast(at, Vector3.down, LongestDrop, out WorldHit ground) ? ground.Point : at;
            return count;
        }
    }
}
