using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// How much of the view the gun and the arms take while somebody looks over the sights, and how bright the arms are beside the
    /// torch and in the flash of a shot. Every moment is frozen and taken several times: as it is, without the arms, without gun
    /// and arms, and without the lamps that belong to the hands and to the muzzle. tools/qa/aimed.py compares the pictures.
    /// </summary>
    public sealed partial class QaAgent
    {
        private IEnumerator Aimed()
        {
            yield return AtMenu();
            WeaponId kept = Shell.Settings.Current.primaryWeapon;
            var list = new List<object>();
            _here["moments"] = list;
            foreach (WeaponId gun in new[] { WeaponId.Rifle, WeaponId.Shotgun })
            {
                Shell.Settings.Edit(s => s.primaryWeapon = gun);
                yield return Fresh(1, quietBots: true, noZombies: true);
                HideHud();
                for (int id = 1; id < 6; id++) SendAway(id);
                foreach ((string place, Vector3 feet, Vector3 at) in Stands())
                {
                    Restore(_me);
                    Put(_me, feet);
                    yield return FacePoint(at);
                    yield return AimedAt(gun + "-" + place, list);
                    if (gun != WeaponId.Rifle || place != "station") continue;
                    yield return Tap(Key.Digit2);
                    yield return Seconds(1f);
                    yield return AimedAt("Pistol-" + place, list);
                    yield return Tap(Key.Digit1);
                    yield return Seconds(1f);
                }
            }
            Shell.Settings.Edit(s => s.primaryWeapon = kept);
        }

        /// <summary>Where the bus comes, both ways; the yard of the market; the first alley. Always along the longest free view.</summary>
        private IEnumerable<(string Place, Vector3 Feet, Vector3 At)> Stands()
        {
            var places = new (string Name, Vector3 At)[]
            {
                ("station", View.Level.RescueZoneCenter), ("radio", View.Level.RadioPosition), ("yard", View.Level.Route[Mathf.Max(0, View.Level.Route.Count - 2)].Position),
                ("alley", View.Level.SurvivorSpawns[0].Position)
            };
            foreach ((string name, Vector3 at) in places)
            {
                if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 4f, NavMesh.AllAreas)) continue;
                Vector3 eye = hit.position + Vector3.up * EyeHeight;
                float best = 0f, yaw = 0f;
                for (int turn = 0; turn < 24; turn++)
                {
                    Vector3 way = Quaternion.Euler(0f, turn * 15f, 0f) * Vector3.forward;
                    float free = Physics.SphereCast(eye, 0.4f, way, out RaycastHit wall, 60f, Host.GameLayers.WorldMask, QueryTriggerInteraction.Ignore) ? wall.distance : 60f;
                    if (free <= best) continue;
                    best = free;
                    yaw = turn * 15f;
                }
                yield return (name, hit.position, eye + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 20f);
            }
        }

        private IEnumerator AimedAt(string name, List<object> list)
        {
            _right = true;
            yield return Seconds(0.9f);
            yield return Frozen("aimed-" + name, list);
            // The brightest moment is right after a shot has left the gun.
            int from = _events.Count;
            _left = true;
            yield return Until(() => Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me) > 0, 4f, "a shot");
            yield return Frozen("aimed-" + name + "-shot", list);
            LetGo();
            yield return Seconds(0.5f);
        }

        private IEnumerator Frozen(string name, List<object> list)
        {
            Time.timeScale = 0f;
            Runner.Paused = true;
            yield return Frames(3);
            ViewModelRig rig = FindObjectsByType<ViewModelRig>().First(r => r._arms != null && r.GetComponentsInChildren<Renderer>().Any(part => part.enabled && part.gameObject.activeInHierarchy));
            Renderer[] all = rig.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray(), arms = all.Where(r => r.transform.IsChildOf(rig._arms)).ToArray();
            Light[] lamps = FindObjectsByType<Light>().Where(l => l.name == "Flashlight Hands" || l.name == "Muzzle Light").ToArray();
            list.Add(new Map
            {
                ["name"] = name, ["gun"] = all.Except(arms).Select(r => r.name).ToList(), ["arms"] = arms.Select(r => r.name).ToList(), ["ads"] = Me.AdsProgress,
                ["lamps"] = lamps.Select(l => l.name + " " + (l.enabled ? l.intensity.ToString("0.###") : "off")).ToList()
            });
            yield return Shot(name + "-1-all", 0.1f);
            foreach (Renderer part in arms) part.enabled = false;
            yield return Shot(name + "-2-no-arms", 0.1f);
            foreach (Renderer part in all) part.enabled = false;
            yield return Shot(name + "-3-nothing", 0.1f);
            foreach (Renderer part in all) part.enabled = true;
            foreach (string lamp in new[] { "Flashlight Hands", "Muzzle Light" })
            {
                // Their intensity is written anew in every picture, their reach is not.
                Light[] these = lamps.Where(l => l.name == lamp && l.enabled).ToArray();
                if (these.Length == 0) continue;
                float[] reach = these.Select(l => l.range).ToArray();
                foreach (Light light in these) light.range = 0.01f;
                yield return Shot(name + (lamp == "Muzzle Light" ? "-5-no-muzzle-light" : "-4-no-hand-lamp"), 0.1f);
                for (int i = 0; i < these.Length; i++) these[i].range = reach[i];
            }
            Runner.Paused = false;
            Time.timeScale = 1f;
        }
    }
}
