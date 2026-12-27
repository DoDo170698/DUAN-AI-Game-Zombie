using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// How much of the picture is burnt out (250 of 255 and brighter), without the HUD. Build 2 had 0.1 to 0.3 % everywhere;
    /// the first flashlight had 10 to 15 % beside a wall.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const float MostBurnt = 3f, MostBurntFiring = 6f, MostBurntBody = 12f, EyeHeight = 1.65f;

        /// <summary>Percent of the whole picture, and percent of the part of it that was asked for.</summary>
        private float _burnt, _burntPart;

        private IEnumerator Burnt(Rect? part = null)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            Color32[] pixels = picture.GetPixels32();
            int width = picture.width, height = picture.height, hot = 0, all = 0, hotPart = 0, allPart = 0;
            Destroy(picture);
            Rect box = part ?? default;
            for (int y = 1; y < height; y += 3)
            {
                for (int x = 1; x < width; x += 3)
                {
                    Color32 c = pixels[y * width + x];
                    bool white = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f >= 250f;
                    all++;
                    if (white) hot++;
                    if (part == null || !box.Contains(new Vector2(x, y))) continue;
                    allPart++;
                    if (white) hotPart++;
                }
            }
            _burnt = 100f * hot / Mathf.Max(1, all);
            _burntPart = 100f * hotPart / Mathf.Max(1, allPart);
        }

        /// <summary>The body in the picture, from the bounds of what is drawn.</summary>
        private static Rect OnScreen(Camera camera, IEnumerable<Bounds> bounds)
        {
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            foreach (Bounds b in bounds)
            {
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1));
                    Vector3 at = camera.WorldToScreenPoint(corner);
                    if (at.z <= 0.05f) continue;
                    low = Vector2.Min(low, at);
                    high = Vector2.Max(high, at);
                }
            }
            low = Vector2.Max(low, Vector2.zero);
            high = Vector2.Min(high, new Vector2(Screen.width, Screen.height));
            return low.x < high.x && low.y < high.y ? Rect.MinMaxRect(low.x, low.y, high.x, high.y) : default;
        }

        private IEnumerator Glare()
        {
            yield return Fresh(AskedSeed, quietBots: true, noZombies: true);
            HideHud();
            for (int id = 1; id < 6; id++) SendAway(id);
            yield return AlongTheRoute();
            yield return CloseBodies();
            yield return WhileFiring();
        }

        // Walls -----------------------------------------------------------------------------------

        private readonly List<(Vector3 Feet, float Yaw, string Name)> _stations = new List<(Vector3, float, string)>();

        /// <summary>Every four metres of the way: in the middle, and with the shoulder at the wall on either side.</summary>
        private void FindStations()
        {
            _stations.Clear();
            var path = new NavMeshPath();
            for (int leg = 0; leg + 1 < View.Level.Route.Count; leg++)
            {
                if (!NavMesh.CalculatePath(View.Level.Route[leg].Position, View.Level.Route[leg + 1].Position, NavMesh.AllAreas, path) || path.corners.Length < 2) continue;
                float left = 1f;
                for (int i = 0; i + 1 < path.corners.Length; i++)
                {
                    Vector3 from = path.corners[i], to = path.corners[i + 1], way = to - from;
                    float length = way.magnitude, yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                    for (; left < length; left += 4f)
                    {
                        Vector3 middle = from + way * (left / length);
                        string name = "W" + (leg + 1).ToString("00") + "+" + Mathf.RoundToInt(left);
                        _stations.Add((middle, yaw, name));
                        foreach (int side in new[] { -1, 1 })
                        {
                            Vector3 aside = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * side;
                            if (!Physics.Raycast(middle + Vector3.up * EyeHeight, aside, out RaycastHit wall, 7f, GameLayers.WorldMask)) continue;
                            Vector3 wanted = wall.point - aside * 0.5f;
                            wanted.y = middle.y;
                            if (NavMesh.SamplePosition(wanted, out NavMeshHit feet, 0.45f, NavMesh.AllAreas) && Flat(feet.position, middle) > 0.6f) _stations.Add((feet.position, yaw, name + (side < 0 ? "-left" : "-right")));
                        }
                    }
                    left -= length;
                }
            }
        }

        private IEnumerator AlongTheRoute()
        {
            FindStations();
            Transform eyes = Session.Eyes.transform;
            Session.Eyes.enabled = false;
            foreach (WeaponViewModel gun in FindObjectsByType<WeaponViewModel>()) foreach (Renderer part in gun.GetComponentsInChildren<Renderer>()) part.enabled = false;
            Session.Eyes.GetComponent<Camera>().fieldOfView = 60f;
            var found = new List<(float Share, string Name, Vector3 Eye, Quaternion Turn)>();
            foreach ((Vector3 feet, float yaw, string name) in _stations)
            {
                foreach (int turn in new[] { 0, -40, 40 })
                {
                    Vector3 eye = feet + Vector3.up * EyeHeight;
                    Quaternion look = Quaternion.Euler(3f, yaw + turn, 0f);
                    eyes.SetPositionAndRotation(eye, look);
                    // The lamp gets used to a new distance within a third of a second.
                    yield return Seconds(0.4f);
                    yield return Burnt();
                    found.Add((_burnt, name + (turn == 0 ? "" : turn < 0 ? " to the left" : " to the right"), eye, look));
                }
            }
            found.Sort((a, b) => b.Share.CompareTo(a.Share));
            _here["looks"] = found.Count;
            _here["mean percent burnt"] = found.Average(f => f.Share);
            _here["worst"] = found.Take(20).Select(f => (object)new Map { ["percent"] = f.Share, ["at"] = f.Name, ["eye"] = f.Eye }).ToList();
            int over = found.Count(f => f.Share > MostBurnt);
            _here["looks over the limit"] = over;
            Check("AC-38", "the flashlight burns out at most " + MostBurnt + " % of the picture at " + found.Count + " looks along the whole route", over == 0, new object[] { over, found[0].Share, found[0].Name });
            for (int i = 0; i < Mathf.Min(8, found.Count); i++)
            {
                eyes.SetPositionAndRotation(found[i].Eye, found[i].Turn);
                yield return Shot("glare-wall-" + (i + 1), 0.6f);
            }
        }

        // People and zombies ----------------------------------------------------------------------

        private IEnumerator CloseBodies()
        {
            Camera camera = Session.Eyes.GetComponent<Camera>();
            _lens = camera.transform;
            FindRoom(View.Level.Route[Mathf.Max(0, View.Level.Route.Count - 2)].Position, 10f, 14f, out _room, out _roomYaw);
            for (int id = 0; id < 6; id++) SendAway(id);
            SurvivorView[] bodies = FindObjectsByType<SurvivorView>().OrderBy(b => b.SurvivorId).ToArray();
            var mates = new List<(float Share, string Name)>();
            var zombies = new List<(float Share, string Name)>();
            // Both at the light end of a street and in the dark: the yard and the first alley.
            foreach (float distance in new[] { 1f, 1.5f, 2.2f, 3f, 4.5f })
            {
                for (int id = 1; id < 6; id++)
                {
                    Place(id, Ahead(distance), _roomYaw + 180f);
                    LookFrom(Ahead(0f) + Vector3.up * EyeHeight, Ahead(distance) + Vector3.up * 1.35f);
                    yield return Seconds(0.45f);
                    Rect body = OnScreen(camera, bodies[id].GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).Select(r => r.bounds));
                    yield return Burnt(body);
                    mates.Add((_burntPart, "teammate " + id + " at " + distance + " m"));
                    if (id == 2 || id == 3) yield return Shot("glare-mate-" + id + "-" + Mathf.RoundToInt(distance * 10f), 0f);
                    SendAway(id);
                }
                for (int look = 0; look < 3; look++)
                {
                    NoZombies();
                    ZombieHandle zombie = NewZombie(Ahead(distance), _roomYaw + 180f, look);
                    LookFrom(Ahead(0f) + Vector3.up * EyeHeight, Ahead(distance) + Vector3.up * 1.35f);
                    yield return Seconds(0.45f);
                    Vector3 feet = Seen(zombie).Position;
                    yield return Burnt(OnScreen(camera, new[] { new Bounds(feet + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f)) }));
                    zombies.Add((_burntPart, "zombie " + look + " at " + distance + " m"));
                    if (look == 0) yield return Shot("glare-zombie-" + Mathf.RoundToInt(distance * 10f), 0f);
                }
                NoZombies();
            }
            Report("teammates", mates);
            Report("zombies", zombies);

            void Report(string what, List<(float Share, string Name)> list)
            {
                _here[what] = list.Select(m => (object)new Map { ["percent of the body"] = m.Share, ["who"] = m.Name }).ToList();
                (float share, string name) = list.OrderByDescending(m => m.Share).First();
                Check("AC-38", what + " in the flashlight keep their colours from 1 to 4.5 m (at most " + MostBurntBody + " % of the body burnt out)", share <= MostBurntBody, new object[] { share, name });
            }
        }

        // Shots -----------------------------------------------------------------------------------

        /// <summary>A burst along the walls, with the real eyes, hands and gun. Six pictures in a row catch flash and pause.</summary>
        private IEnumerator WhileFiring()
        {
            yield return Fresh(2, quietBots: true, noZombies: true);
            HideHud();
            for (int id = 1; id < 6; id++) Put(id, View.Level.SurvivorSpawns[id].Position);
            FindStations();
            List<(Vector3 Feet, float Yaw, string Name)> walls = _stations.Where(s => s.Name.EndsWith("left") || s.Name.EndsWith("right")).ToList();
            var worst = new List<(float Share, string Name)>();
            int step = Mathf.Max(1, walls.Count / 16);
            for (int i = 0; i < walls.Count; i += step)
            {
                Restore(0);
                Put(0, walls[i].Feet);
                yield return Face(walls[i].Yaw);
                _right = i / step % 2 == 0;
                yield return Seconds(0.4f);
                _left = true;
                float most = 0f;
                for (int frame = 0; frame < 8; frame++)
                {
                    yield return Burnt();
                    most = Mathf.Max(most, _burnt);
                }
                if (worst.Count < 6) yield return Shot("glare-firing-" + (worst.Count + 1), 0f);
                LetGo();
                worst.Add((most, walls[i].Name + (_right ? " aimed" : " from the hip")));
                yield return Seconds(0.2f);
            }
            worst.Sort((a, b) => b.Share.CompareTo(a.Share));
            _here["firing"] = worst.Select(w => (object)new Map { ["percent"] = w.Share, ["at"] = w.Name }).ToList();
            Check("AC-38", "firing beside a wall burns out at most " + MostBurntFiring + " % of the picture", worst.Count > 0 && worst[0].Share <= MostBurntFiring, worst.Count > 0 ? new object[] { worst[0].Share, worst[0].Name } : null);
        }

        // The key E among hurt teammates --------------------------------------------------------------

        /// <summary>
        /// Somebody stands at a switch, looks at it as roughly as people do and holds E while the bots stand and walk around.
        /// Whether the switch is worked, or a bot is bandaged with the only medkit instead.
        /// </summary>
        private IEnumerator CrowdedSwitches()
        {
            yield return Fresh(AskedSeed, noZombies: true);
            var random = new System.Random(5);
            float Gauss() => (float)(System.Math.Sqrt(-2.0 * System.Math.Log(1.0 - random.NextDouble())) * System.Math.Cos(2.0 * System.Math.PI * random.NextDouble()));
            var places = new List<(string Name, Vector3 Point, HoldAction Wanted)>();
            for (int i = 0; i < View.GateCount; i++) places.Add(("gate " + (i + 1), View.Level.Gates[i].SwitchPosition, HoldAction.OpenGate));
            places.Add(("radio", View.Level.RadioPosition, HoldAction.CallRescue));
            var rows = new List<object>();
            _here["places"] = rows;
            int tries = _args.Whole("-qa-tries", 20);
            foreach ((string name, Vector3 point, HoldAction wanted) in places)
            {
                foreach (int health in new[] { 100, 60 })
                {
                    int atOnce = 0, bandageFirst = 0, taken = 0, spent = 0, never = 0;
                    var seconds = new List<float>();
                    for (int attempt = 0; attempt < tries; attempt++)
                    {
                        for (int id = 0; id < 6; id++)
                        {
                            Restore(id);
                            Vector3 spot;
                            if (id == 0) StandBeside(point, 1f + 0.4f * (float)random.NextDouble(), out spot);
                            else spot = Somewhere(point, 6f, random);
                            Put(id, spot);
                            if (id > 0) Sim.Context.Survivors[id].Health = health;
                        }
                        // They come together around the player the way they always do.
                        yield return Advance(3f, stepsPerFrame: 30);
                        for (int id = 1; id < 6; id++)
                        {
                            Sim.Context.Survivors[id].Health = health;
                            Sim.Context.Survivors[id].Medkits = 0;
                        }
                        yield return FacePoint(point + new Vector3(Gauss(), Gauss(), Gauss()) * 0.12f);
                        HoldAction first = HoldAction.None, last = HoldAction.None;
                        bool changed = false;
                        uint from = View.Match.Tick;
                        Hold(Key.E);
                        yield return Frames(2);
                        yield return Advance(6f, () =>
                        {
                            HoldAction now = Me.Action;
                            if (now != HoldAction.None)
                            {
                                if (first == HoldAction.None) first = now;
                                else if (now != last && last == wanted) changed = true;
                                last = now;
                            }
                            return now == wanted && Me.ActionProgress > 0.85f || Me.Medkits == 0;
                        }, stepsPerFrame: 3);
                        bool worked = Me.Action == wanted && Me.ActionProgress > 0.85f;
                        if (first == wanted && worked && !changed) atOnce++;
                        if (first == HoldAction.HealOther) bandageFirst++;
                        if (changed) taken++;
                        if (Me.Medkits == 0) spent++;
                        if (worked) seconds.Add((View.Match.Tick - from) * SimTime.TickSeconds);
                        else never++;
                        LetGo();
                        yield return Frames(3);
                        yield return Advance(0.1f, stepsPerFrame: 3);
                    }
                    rows.Add(new Map
                    {
                        ["place"] = name, ["health of the bots"] = health, ["tries"] = tries, ["worked with the first press"] = atOnce, ["began with a bandage instead"] = bandageFirst,
                        ["taken away while holding"] = taken, ["medkit spent on a bot"] = spent, ["not worked within 6 s of holding"] = never, ["mean seconds"] = seconds.Count > 0 ? seconds.Average() : -1f
                    });
                    Debug.Log("QA crowd " + Json.Write(rows[rows.Count - 1]).Replace("\n", " "));
                    Write();
                }
            }
        }
    }
}
