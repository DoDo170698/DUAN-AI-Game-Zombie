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
            foreach (WeaponId gun in new[] { WeaponId.Rifle, WeaponId.Shotgun })
            {
                _gun = gun;
                yield return Fresh(1, quietBots: true, noZombies: true);
                FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 16f, 22f, out Vector3 room, out float yaw);
                yield return Sight(gun.ToString(), room, yaw);
                if (gun != WeaponId.Rifle) continue;
                yield return Tap(Key.Digit2);
                yield return Seconds(1f);
                yield return Sight("Pistol", room, yaw);
            }
            _gun = WeaponId.Rifle;
        }

#if QA_SIGHTCLICK
        /// <summary>Since 0.6.1 one click aims and the next one ends it. Real clicks: the button is up again long before anything is checked.</summary>
        private IEnumerator SightClick()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            _gun = WeaponId.Rifle;
            yield return Fresh(1, quietBots: true, noZombies: true);
            Sim.Context.Debug.Invulnerable = true;
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 12f, 20f, out Vector3 room, out float yaw);
            Put(_me, room);
            yield return Face(yaw);
            string aim = Shell.Devices.Keys[KeyAction.Aim];
            bool AtTheEye() => Session.SightsUp && Me.Aiming && Me.AdsProgress > 0.99f;
            bool AtTheHip() => !Session.SightsUp && !Me.Aiming && Me.AdsProgress < 0.01f;

            yield return Shot("click-0-hip", 0.6f);
            yield return RawTap(aim);
            yield return Seconds(1f);
            Check("click", "one click brings the gun to the eye, and it stays there", AtTheEye(), Me.AdsProgress);
            yield return Shot("click-1-aimed", 0f);
            yield return RawTap(aim);
            yield return Seconds(0.6f);
            Check("click", "the next click takes it down", AtTheHip(), Me.AdsProgress);
            yield return Shot("click-2-hip", 0f);

            yield return RawTap(aim);
            _left = true;
            yield return Seconds(0.3f);
            _left = false;
            yield return Tap(Key.R);
            yield return Seconds(0.4f);
            bool lowered = Me.Reloading && !Me.Aiming;
            yield return Seconds(View.Config.Weapons[(int)Me.Held.Id].reloadSeconds + 0.5f);
            Check("click", "after a reload the gun comes back to the eye", lowered && !Me.Reloading && AtTheEye(), lowered);
            Hold(Key.W, Key.LeftShift);
            yield return Seconds(0.5f);
            float speed = new Vector2(Me.Velocity.x, Me.Velocity.z).magnitude;
            LetGo();
            yield return Seconds(0.3f);
            Check("click", "whoever runs does not aim any more", AtTheHip() && speed > View.Config.Survivor.walkSpeed, speed);

            yield return RawTap(aim);
            yield return Seconds(0.5f);
            bool before = AtTheEye();
            yield return Tap(Key.Digit2);
            yield return Seconds(0.8f);
            Check("click", "the other gun begins at the hip", before && Me.Active == WeaponSlot.Pistol && AtTheHip(), before);
            yield return RawTap(aim);
            yield return Seconds(0.5f);
            before = AtTheEye();
            yield return Tap(Key.Escape);
            yield return Until(() => Shell.Menu.Count > 0, 3f, "the pause");
            yield return Shot("click-3-pause", 0.3f);
            yield return Tap(Key.Escape);
            yield return Until(() => Shell.Menu.Count == 0, 3f, "the match again");
            yield return Seconds(0.5f);
            Check("click", "a menu ends it", before && AtTheHip(), before);
        }
#endif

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
