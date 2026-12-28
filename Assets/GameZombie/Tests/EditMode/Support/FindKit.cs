using System;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Places where guns and gear can lie, and short names for what the tests about them do all the time.</summary>
    internal static class FindKit
    {
        public static FindSpot Mat(float x, float z) => new FindSpot { Position = new Vector3(x, 0f, z), OnMat = true };
        public static FindSpot Way(float x, float z) => new FindSpot { Position = new Vector3(x, 0f, z) };

        /// <summary>They come after everything else that can be picked up.</summary>
        public static void AddFinds(this LevelData level, params FindSpot[] spots)
        {
            int first = level.Pickups.Count;
            level.Pickups = level.Pickups.Concat(spots.Select((spot, i) => new PickupState { Id = first + i, Kind = PickupKind.Gun, Position = spot.Position, Available = true })).ToArray();
            level.Finds = spots;
        }

        /// <summary>An endless floor with real zombies and four places far behind the start. Nothing lies there until a test lays it down.</summary>
        public static MatchFixture Match(Action<MatchFixture> change = null, params int[] present) => SpecialKit.Match(m =>
        {
            m.Level.AddFinds(Mat(0f, -40f), Mat(3f, -40f), Way(6f, -40f), Way(9f, -40f));
            change?.Invoke(m);
        }, present);

        /// <summary>A gun as full as it comes from the mat.</summary>
        public static WeaponState Loaded(this MatchFixture m, WeaponId gun) =>
            new WeaponState { Id = gun, Magazine = m.Config.Weapons[(int)gun].magazineSize, Reserve = m.Config.Weapons[(int)gun].reserveStart };

        /// <returns>The id of the pickup.</returns>
        public static int Lay(this MatchFixture m, int place, WeaponId gun)
        {
            ref PickupState pickup = ref m.Sim.Context.Pickups[m.Level.FirstFind + place];
            (pickup.Kind, pickup.Gun, pickup.Available) = (PickupKind.Gun, m.Loaded(gun), true);
            return pickup.Id;
        }

        public static int Lay(this MatchFixture m, int place, GearKind gear, int count = 1)
        {
            ref PickupState pickup = ref m.Sim.Context.Pickups[m.Level.FirstFind + place];
            (pickup.Kind, pickup.Gear, pickup.Count, pickup.Available) = (PickupKind.Gear, gear, count, true);
            return pickup.Id;
        }

        /// <summary>Goes there and presses once.</summary>
        public static void Take(this MatchFixture m, int id, int pickup)
        {
            m.Place(id, m.Sim.Pickup(pickup).Position + Vector3.right * 0.5f);
            m.Release(id);
            m.HoldInteract(id, InteractKind.Pickup, pickup);
            m.Ticks(1);
            m.Release(id);
        }

        /// <summary>Puts it straight into the hand.</summary>
        public static void Arm(this MatchFixture m, int id, GearKind thrown, int count = 1)
        {
            ref SurvivorState s = ref m.Sim.Context.Survivors[id];
            (s.Throwable, s.Throwables) = (thrown, count);
        }

        /// <summary>Raises the hand for a moment and lets go.</summary>
        public static void Throw(this MatchFixture m, int id)
        {
            m.Hold(id, CommandButtons.Throw);
            m.Ticks(5);
            m.Release(id);
        }

        /// <summary>A full gun into the hands, ready to shoot.</summary>
        public static ref WeaponState Equip(this MatchFixture m, int id, WeaponId gun)
        {
            ref SurvivorState s = ref m.Sim.Context.Survivors[id];
            ref WeaponState slot = ref s.Primary;
            if (gun.IsSidearm()) slot = ref s.Pistol;
            slot = m.Loaded(gun);
            s.Active = gun.IsSidearm() ? WeaponSlot.Pistol : WeaponSlot.Primary;
            return ref slot;
        }

        /// <summary>Every shot goes exactly where the eye looks.</summary>
        public static void Steady(this MatchFixture m)
        {
            foreach (WeaponConfig gun in m.Config.Weapons)
            {
                gun.spreadStand = gun.spreadMove = gun.spreadAds = gun.spreadAir = gun.spreadBloomPerShot = 0f;
                gun.recoilPitch = gun.recoilYawRange = 0f;
            }
        }

        public static void AimAt(this MatchFixture m, int id, Vector3 point)
        {
            Vector3 angles = Quaternion.LookRotation(point - SurvivorGeometry.EyePosition(m.S(id), m.Config.Survivor)).eulerAngles;
            (m.Brains[id].Command.Yaw, m.Brains[id].Command.Pitch) = (angles.y, Mathf.DeltaAngle(0f, angles.x));
        }

        /// <summary>One shot, and the pause every gun needs after it.</summary>
        public static void PullTrigger(this MatchFixture m, int id)
        {
            m.Hold(id, CommandButtons.Fire);
            m.Ticks(1);
            m.Release(id);
            m.Seconds(60f / m.Config.Weapons[(int)m.S(id).Held.Id].roundsPerMinute);
        }
    }
}
