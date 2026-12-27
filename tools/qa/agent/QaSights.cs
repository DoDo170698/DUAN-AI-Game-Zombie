using System.Collections;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>What a player sees of a standing zombie over and through the sights of every gun. Pictures only; a person judges them.</summary>
    public sealed partial class QaAgent
    {
        private IEnumerator Sights()
        {
            yield return AtMenu();
            WeaponId kept = Shell.Settings.Current.primaryWeapon;
            foreach (WeaponId gun in new[] { WeaponId.Rifle, WeaponId.Shotgun })
            {
                Shell.Settings.Edit(s => s.primaryWeapon = gun);
                yield return Fresh(1, quietBots: true, noZombies: true);
                FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 16f, 22f, out Vector3 room, out float yaw);
                yield return Sight(gun.ToString(), room, yaw);
                if (gun != WeaponId.Rifle) continue;
                yield return Tap(Key.Digit2);
                yield return Seconds(1f);
                yield return Sight("Pistol", room, yaw);
            }
            Shell.Settings.Edit(s => s.primaryWeapon = kept);
        }

        private IEnumerator Sight(string gun, Vector3 room, float yaw)
        {
            foreach (float distance in new[] { 6f, 15f })
            {
                SweepNow();
                Put(0, room);
                Vector3 wanted = room + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance;
                if (NavMesh.SamplePosition(wanted, out NavMeshHit hit, 2f, NavMesh.AllAreas)) wanted = hit.position;
                yield return FacePoint(wanted + Vector3.up * 1.25f);
                _noZombies = false;
                // With its back to the player, so that it keeps standing there for the picture.
                Sim.Context.Horde.TrySpawn(new SpawnRequest { Kind = SpawnKind.Initial, Position = wanted, Yaw = yaw, ChaseSpeed = 4.4f, Variant = 1 }, out _);
                yield return Shot("sight-" + gun + "-" + distance + "m-hip", 0.4f);
                _right = true;
                yield return Seconds(0.6f);
                yield return Shot("sight-" + gun + "-" + distance + "m-aimed", 0f);
                _left = true;
                yield return Seconds(0.1f);
                yield return Shot("sight-" + gun + "-" + distance + "m-firing", 0f);
                LetGo();
                yield return Seconds(0.5f);
                _noZombies = true;
            }
        }
    }
}
