#if QA_RUN
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Somebody who stretches his hands past the muzzle while the gun fires: the lamp of the flash stands a hand's breadth from his skin, and
    /// 5.3 showed a white arm. Then the horde at rest at three places of the level: a cure against white arms may not make the horde darker, so
    /// the same picture is measured in both versions. Run it with "-gz-quality high" in the old build and in the new one and compare.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const float MostBurntArm = 3f;

        private IEnumerator HandsAtTheMuzzle()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            HideHud();
            for (int id = 0; id < View.SurvivorCount; id++) if (id != _me) SendAway(id);
            FindRoom(View.Level.Route[Mathf.Max(0, View.Level.Route.Count - 2)].Position, 10f, 14f, out _room, out _roomYaw);
            Camera eyes = Session.Eyes.GetComponent<Camera>();
            var rows = new List<(float Part, float Whole, string Name)>();
            foreach (float side in new[] { -0.5f, 0.5f })
            {
                for (int look = 0; look < 3; look++)
                {
                    NoZombies();
                    Restore(_me);
                    Put(_me, Ahead(0f));
                    yield return Face(_roomYaw);
                    ZombieHandle zombie = NewZombie(Ahead(1f, side), _roomYaw + 180f, look, Me.Position);
                    // Until he reaches out.
                    yield return Seconds(0.6f);
                    string name = "reach-" + (side < 0f ? "left-" : "right-") + look;
                    float part = -1f, whole = 0f;
                    int fired = _events.Count;
                    _left = true;
                    for (int frame = 0; frame < 30; frame++)
                    {
                        Restore(_me);
                        yield return new WaitForEndOfFrame();
                        Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
                        Rect box = OnScreen(eyes, new[] { new Bounds(Seen(zombie).Position + Vector3.up * 0.95f, new Vector3(1.5f, 1.9f, 1.5f)) });
                        (float all, float here) = White(picture, box);
                        if (here > part)
                        {
                            (part, whole) = (here, all);
                            if (_shots != null) File.WriteAllBytes(Path.Combine(_shots, name + ".png"), picture.EncodeToPNG());
                        }
                        Destroy(picture);
                    }
                    LetGo();
                    rows.Add((part, whole, name + ", " + Count(GameplayEventType.ShotFired, fired) + " shots"));
                }
            }
            NoZombies();
            rows.Sort((a, b) => b.Part.CompareTo(a.Part));
            _here["hands at the muzzle"] = rows.Select(r => (object)new Map { ["who"] = r.Name, ["percent of him burnt out"] = r.Part, ["percent of the picture"] = r.Whole }).ToList();
            Check("AC-38", "the hands of a zombie beside the muzzle do not burn out while the gun fires (at most " + MostBurntArm + " % of him)", rows.Count > 0 && rows[0].Part <= MostBurntArm, new object[] { rows[0].Part, rows[0].Name });

            // The horde at rest, frozen, from the same places in every version.
            SendAway(_me);
            Runner.Paused = true;
            TakeTheCamera();
            var light = new List<object>();
            var points = View.Level.Route;
            foreach (float share in new[] { 0.15f, 0.5f, 0.85f })
            {
                NoZombies();
                if (!FindRoom(points[Mathf.Clamp(Mathf.RoundToInt(share * (points.Count - 1)), 0, points.Count - 1)].Position, 8f, 14f, out _room, out _roomYaw)) continue;
                var crowd = new List<ZombieHandle>();
                for (int i = 0; i < 12; i++) crowd.Add(NewZombie(Ahead(4f + i / 6 * 1.6f, (i % 6 - 2.5f) * 0.9f), _roomYaw + 180f, i));
                Runner.StepTicks(2);
                LookFrom(Ahead(0f) + Vector3.up * 1.6f, Ahead(4f) + Vector3.up * 1.1f);
                yield return Seconds(1f);
                float sum = 0f;
                int count = 0;
                foreach (ZombieHandle zombie in crowd)
                {
                    Rect box = OnScreen(eyes, new[] { new Bounds(Seen(zombie).Position + Vector3.up * 0.95f, new Vector3(0.3f, 1.3f, 0.3f)) });
                    yield return Light(box);
                    if (_partLight <= 0f) continue;
                    sum += _partLight;
                    count++;
                }
                light.Add(new Map { ["at"] = _room.ToString(), ["zombies"] = count, ["mean brightness, 0-255"] = sum / Mathf.Max(1, count), ["percent of the picture nearly black"] = _black });
                yield return Shot("reach-horde-" + Mathf.RoundToInt(share * 100f), 0f);
            }
            _here["horde at rest"] = light;
            NoZombies();
            GiveTheCameraBack();
            Runner.Paused = false;
        }

        /// <summary>Percent of all the picture and of a part of it that is burnt out, 250 of 255 and brighter.</summary>
        private static (float All, float Part) White(Texture2D picture, Rect box)
        {
            Color32[] pixels = picture.GetPixels32();
            int width = picture.width, height = picture.height, hot = 0, all = 0, hotPart = 0, allPart = 0;
            for (int y = 1; y < height; y += 3)
            {
                for (int x = 1; x < width; x += 3)
                {
                    Color32 c = pixels[y * width + x];
                    bool white = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f >= 250f, inside = box.Contains(new Vector2(x, y));
                    all++;
                    if (white) hot++;
                    if (inside) allPart++;
                    if (inside && white) hotPart++;
                }
            }
            return (100f * hot / Mathf.Max(1, all), 100f * hotPart / Mathf.Max(1, allPart));
        }
    }
}
#endif
