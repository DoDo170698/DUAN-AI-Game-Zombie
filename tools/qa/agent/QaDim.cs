using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Qa
{
    /// <summary>
    /// The other side of the burn meter: a flashlight that goes down because of something close by must still show the zombie
    /// further on. The same zombie at 14 m, alone, with a teammate beside the line of sight, and with a wall at the shoulder.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const float FarZombie = 14f;

        /// <summary>Of the last picture: how bright a part of it is, 0 to 255, and how much of the picture is nearly black.</summary>
        private float _partLight, _black;

        private IEnumerator Light(Rect part)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            Color32[] pixels = picture.GetPixels32();
            int width = picture.width, height = picture.height, dark = 0, all = 0, count = 0;
            double sum = 0;
            Destroy(picture);
            for (int y = 1; y < height; y += 2)
            {
                for (int x = 1; x < width; x += 2)
                {
                    Color32 c = pixels[y * width + x];
                    float light = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    all++;
                    if (light <= 10f) dark++;
                    if (!part.Contains(new Vector2(x, y))) continue;
                    sum += light;
                    count++;
                }
            }
            _black = 100f * dark / Mathf.Max(1, all);
            _partLight = (float)(sum / System.Math.Max(1, count));
        }

        private IEnumerator Dimming()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            HideHud();
            for (int id = 0; id < 6; id++) SendAway(id);
            FindStations();
            Camera camera = Session.Eyes.GetComponent<Camera>();
            _lens = camera.transform;
            Session.Eyes.enabled = false;
            camera.fieldOfView = 60f;
            foreach (WeaponViewModel gun in FindObjectsByType<WeaponViewModel>()) foreach (Renderer part in gun.GetComponentsInChildren<Renderer>()) part.enabled = false;
            Flashlight torch = FindAnyObjectByType<Flashlight>();
            var lamp = (UnityEngine.Light)typeof(Flashlight).GetField("_own", Hidden).GetValue(torch);

            var rows = new List<(string Where, string Case, float Lamp, float Zombie, float Black)>();
            var pictures = new List<string>();
            bool Free(Vector3 feet, float yaw, out Vector3 target)
            {
                Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                target = feet + ahead * FarZombie;
                if (Physics.SphereCast(feet + Vector3.up * EyeHeight, 0.35f, ahead, out _, FarZombie + 1f, GameLayers.WorldMask)) return false;
                if (!NavMesh.SamplePosition(target, out NavMeshHit hit, 0.8f, NavMesh.AllAreas)) return false;
                target = hit.position;
                return true;
            }
            IEnumerator Take(string where, string what, Vector3 feet, Vector3 target, bool shoot)
            {
                LookFrom(feet + Vector3.up * EyeHeight, target + Vector3.up * 1.2f);
                yield return Seconds(0.6f);
                Rect body = OnScreen(camera, new[] { new Bounds(target + Vector3.up * 0.95f, new Vector3(0.3f, 1.3f, 0.3f)) });
                yield return Light(body);
                rows.Add((where, what, lamp.intensity, _partLight, _black));
                if (shoot) yield return Shot("dim-" + where + "-" + what.Replace(" ", "-"), 0f);
            }

            int used = 0;
            foreach ((Vector3 feet, float yaw, string name) in _stations.Where(s => !s.Name.EndsWith("left") && !s.Name.EndsWith("right")).ToList())
            {
                if (used >= 14) break;
                if (!Free(feet, yaw, out Vector3 target)) continue;
                bool shoot = used % 4 == 0;
                used++;
                NoZombies();
                NewZombie(target, yaw, used % 3);
                yield return Take(name, "alone", feet, target, shoot);
                foreach ((float distance, float angle) in new[] { (1.5f, 14f), (2.5f, 14f), (4f, 10f) })
                {
                    Vector3 spot = feet + Quaternion.Euler(0f, yaw + angle, 0f) * Vector3.forward * distance;
                    if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, 0.4f, NavMesh.AllAreas)) continue;
                    Place(1, hit.position, yaw);
                    yield return Take(name, "mate " + distance + " m", feet, target, shoot);
                    SendAway(1);
                }
                foreach ((Vector3 beside, float way, string other) in _stations.Where(s => s.Name == name + "-left" || s.Name == name + "-right").ToList())
                {
                    if (!Free(beside, way, out Vector3 along)) continue;
                    NoZombies();
                    NewZombie(along, way, used % 3);
                    yield return Take(name, "wall " + (other.EndsWith("left") ? "left" : "right"), beside, along, shoot);
                }
            }
            NoZombies();
            _here["rows"] = rows.Select(r => (object)new Map { ["where"] = r.Where, ["case"] = r.Case, ["lamp"] = r.Lamp, ["zombie at 14 m, 0-255"] = r.Zombie, ["percent of the picture nearly black"] = r.Black }).ToList();
            var summary = new List<object>();
            _here["cases"] = summary;
            foreach (IGrouping<string, (string Where, string Case, float Lamp, float Zombie, float Black)> g in rows.GroupBy(r => r.Case.StartsWith("wall") ? "wall at the shoulder" : r.Case))
            {
                List<float> share = g.Select(r => r.Zombie / Mathf.Max(1f, rows.First(a => a.Where == r.Where && a.Case == "alone").Zombie)).OrderBy(s => s).ToList();
                summary.Add(new Map
                {
                    ["case"] = g.Key, ["looks"] = g.Count(), ["mean lamp"] = g.Average(r => r.Lamp), ["mean brightness of the zombie"] = g.Average(r => r.Zombie),
                    ["brightness against alone, median"] = share[share.Count / 2], ["darkest"] = share[0], ["percent nearly black"] = g.Average(r => r.Black)
                });
            }
            float worst = rows.Where(r => r.Case.StartsWith("mate")).Select(r => r.Zombie / Mathf.Max(1f, rows.First(a => a.Where == r.Where && a.Case == "alone").Zombie)).DefaultIfEmpty(1f).Average();
            Check("feel", "a zombie at 14 m keeps half of its brightness while a teammate walks beside the beam", used > 0 && worst >= 0.5f, summary);
        }
    }
}
