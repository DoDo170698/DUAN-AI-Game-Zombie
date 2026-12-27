using System;
using System.Linq;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>
    /// An endless floor without gates, card offers or a director: only what the test puts there. And short names for what the
    /// tests of special zombies do all the time.
    /// </summary>
    internal static class SpecialKit
    {
        /// <summary>Only the listed survivors are alive; survivor 0 is the human.</summary>
        public static MatchFixture Match(Action<MatchFixture> change = null, params int[] present) => Match(change, 1, present);

        public static MatchFixture Match(Action<MatchFixture> change, ulong seed, int[] present)
        {
            var match = new MatchFixture(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle }, true, m =>
            {
                m.Level.Gates = new GateDef[0];
                m.Level.RegionAnchors = new[] { new Vector3(0f, 0f, 5f) };
                m.Config.Roguelite.enabled = false;
                change?.Invoke(m);
            });
            for (int id = 0; id < 6; id++) if (!present.Contains(id)) match.Kill(id);
            match.Ticks(1);
            match.Log.Clear();
            return match;
        }

        public static int Special(this MatchFixture m, SpecialKind kind, Vector3 position, float yaw = 180f, Vector3? clue = null)
        {
            Assert.IsTrue(m.RealHorde.TrySpawn(new SpawnRequest
            {
                Position = position, ChaseSpeed = 1f, Yaw = yaw, Kind = kind == SpecialKind.Mannequin || kind == SpecialKind.Guard ? SpawnKind.Initial : SpawnKind.Group,
                HasClue = clue.HasValue, Clue = clue ?? Vector3.zero, Special = kind
            }, out ZombieHandle handle));
            return handle.Slot;
        }

        public static SpecialState Sp(this MatchFixture m, int slot) => m.Sim.Specials.Get(m.Sim.Specials.IndexOf(slot));

        /// <summary>One bullet that hits what the test says.</summary>
        public static DamageResult Shoot(this MatchFixture m, int by, int slot, HitZone zone, int amount) =>
            m.Sim.Damage.DamageZombie(m.Handle(slot), new DamageInfo
            {
                Source = DamageSource.Survivor, SourceId = by, Weapon = WeaponId.Rifle, Zone = zone, Amount = amount,
                Point = m.Z(slot).Position + Vector3.up, Direction = (m.Z(slot).Position - m.S(by).Position).normalized
            });

        /// <summary>Turns a survivor to a point and keeps it there.</summary>
        public static void LookAt(this MatchFixture m, int id, Vector3 point)
        {
            Vector3 way = point - m.S(id).Position;
            m.Brains[id].Command.Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        public static void LookAwayFrom(this MatchFixture m, int id, Vector3 point)
        {
            m.LookAt(id, point);
            m.Brains[id].Command.Yaw += 180f;
        }

        public static void Push(this MatchFixture m, int id, int slot)
        {
            m.LookAt(id, m.Z(slot).Position);
            m.Hold(id, CommandButtons.Shove);
            m.Ticks(1);
            m.Release(id);
        }
    }
}
