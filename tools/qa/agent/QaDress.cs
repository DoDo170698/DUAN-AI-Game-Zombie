#if QA_PAIRS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// 5.5 puts motorbikes, racks of water, stools and shrines along the walls of every street, and none of them has a collider ("Level/Dress").
    /// So two things have to be looked at: does it stand (nothing floats, nothing is sunk), and does anybody walk through it where a player sees it?
    /// "dress" looks at every stage and takes pictures; "trips" counts it while six bots play whole runs (<see cref="DressWatch"/>).
    /// </summary>
    public sealed partial class QaAgent
    {
        /// <summary>Everything of the dress between knee and head, seen from above in squares of five centimetres.</summary>
        private sealed class DressMap
        {
            private const float Cell = 0.05f, West = -45f, South = -15f, Low = 0.25f, High = 1.7f;
            private const int Wide = 1800, Deep = 3400;
            private readonly byte[] _what = new byte[Wide * Deep];
            public readonly List<string> Names = new List<string> { "" };
            /// <summary>The things of the kit one by one. What was made by code lies in large meshes and has no names.</summary>
            public readonly List<(string Name, Bounds Box)> Things = new List<(string, Bounds)>();
            public int Meshes, Closed;

            public DressMap(Transform dress)
            {
                foreach (Transform thing in dress)
                {
                    if (thing.name.StartsWith("Dress ", StringComparison.Ordinal))
                    {
                        // Dress <part> <material> <reach> <x> <z>
                        string[] words = thing.name.Split(' ');
                        if (words[1] == "Ground" || words[1] == "Far" || words[2] == "DressGround" || words[2] == "DressPaper") continue;
                        Mesh mesh = thing.GetComponent<MeshFilter>().sharedMesh;
                        Meshes++;
                        if (mesh.isReadable) Fill(words[1] + " by code", mesh, thing.localToWorldMatrix);
                        else Closed++;
                        continue;
                    }
                    LODGroup group = thing.GetComponentInChildren<LODGroup>(true);
                    Renderer[] shown = group != null ? group.GetLODs()[0].renderers : thing.GetComponentsInChildren<Renderer>(true);
                    shown = shown.Where(r => r != null).ToArray();
                    if (shown.Length == 0) continue;
                    Bounds box = shown[0].bounds;
                    foreach (Renderer part in shown)
                    {
                        box.Encapsulate(part.bounds);
                        Mesh mesh = part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                        if (mesh == null || part.bounds.min.y > High || part.bounds.max.y < Low) continue;
                        if (mesh.isReadable) Fill(thing.name, mesh, part.localToWorldMatrix);
                        else FillBox(thing.name, mesh.bounds, part.localToWorldMatrix, thing);
                    }
                    Things.Add((thing.name, box));
                }
            }

            private void Mark(Vector3 at, byte who)
            {
                if (at.y < Low || at.y > High) return;
                int x = (int)((at.x - West) / Cell), z = (int)((at.z - South) / Cell);
                if (x >= 0 && z >= 0 && x < Wide && z < Deep) _what[z * Wide + x] = who;
            }

            private byte Named(string name)
            {
                int at = Names.IndexOf(name);
                if (at < 0 && Names.Count < 250)
                {
                    at = Names.Count;
                    Names.Add(name);
                }
                return (byte)Mathf.Max(at, 1);
            }

            private void Fill(string name, Mesh mesh, Matrix4x4 place)
            {
                byte who = Named(name);
                Vector3[] points = mesh.vertices;
                for (int i = 0; i < points.Length; i++) points[i] = place.MultiplyPoint3x4(points[i]);
                int[] corners = mesh.triangles;
                for (int i = 0; i < corners.Length; i += 3)
                {
                    Vector3 a = points[corners[i]], b = points[corners[i + 1]] - a, c = points[corners[i + 2]] - a;
                    if (Mathf.Max(a.y, Mathf.Max(a.y + b.y, a.y + c.y)) < Low || Mathf.Min(a.y, Mathf.Min(a.y + b.y, a.y + c.y)) > High) continue;
                    int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(b.sqrMagnitude, Mathf.Max(c.sqrMagnitude, (b - c).sqrMagnitude))) / 0.04f), 1, 60);
                    for (int u = 0; u <= steps; u++)
                    for (int v = 0; v <= steps - u; v++) Mark(a + b * (u / (float)steps) + c * (v / (float)steps), who);
                }
            }

            /// <summary>A mesh that only the graphics card has: its box, turned the way the thing stands.</summary>
            private void FillBox(string name, Bounds box, Matrix4x4 place, Transform thing)
            {
                byte who = Named(name);
                Matrix4x4 turn = Matrix4x4.TRS(thing.position, Quaternion.Euler(0f, thing.eulerAngles.y, 0f), Vector3.one), toTurn = turn.inverse * place;
                Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = toTurn.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                    (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
                }
                float y = Mathf.Clamp((Low + High) * 0.5f, low.y, high.y);
                for (float x = low.x; x <= high.x; x += 0.04f)
                for (float z = low.z; z <= high.z; z += 0.04f)
                {
                    Vector3 at = turn.MultiplyPoint3x4(new Vector3(x, 0f, z));
                    at.y = Mathf.Clamp(y + thing.position.y, Low, High);
                    Mark(at, who);
                }
            }

            /// <summary>What stands exactly here, 0 for nothing.</summary>
            public int At(Vector3 feet)
            {
                int x = (int)((feet.x - West) / Cell), z = (int)((feet.z - South) / Cell);
                return x >= 0 && z >= 0 && x < Wide && z < Deep ? _what[z * Wide + x] : 0;
            }

            /// <summary>Something within the shoulders of a body.</summary>
            public bool Touches(Vector3 feet)
            {
                int x = (int)((feet.x - West) / Cell), z = (int)((feet.z - South) / Cell);
                for (int i = -4; i <= 4; i++)
                for (int j = -4; j <= 4; j++)
                    if (i * i + j * j <= 16 && x + i >= 0 && z + j >= 0 && x + i < Wide && z + j < Deep && _what[(z + j) * Wide + x + i] != 0) return true;
                return false;
            }
        }

        private static DressMap DressHere()
        {
            LevelDefinition level = FindAnyObjectByType<LevelDefinition>();
            Transform dress = level == null ? null : level.transform.Find("Dress");
            return dress == null ? null : new DressMap(dress);
        }

        /// <summary>Five times a second of match time: who has his middle or his shoulders in something that stands along a wall.</summary>
        private sealed class DressWatch
        {
            private const int Every = 12;
            private readonly QaAgent _agent;
            private readonly DressMap _map;
            // Bots, zombies that hunt or search, zombies that stand about.
            private readonly int[] _all = new int[3], _middle = new int[3], _shoulders = new int[3];
            private readonly float[] _since = Enumerable.Repeat(-1f, 6).ToArray();
            private readonly int[] _in = new int[6];
            private readonly Vector3[] _spot = new Vector3[6];
            private readonly Dictionary<string, int> _things = new Dictionary<string, int>();
            private readonly List<(float Seconds, float From, string Who, string What, Vector3 At)> _stood = new List<(float, float, string, string, Vector3)>();
            private int _ticks;

            public DressWatch(QaAgent agent, DressMap map) => (_agent, _map) = (agent, map);

            public void Step()
            {
                if (_map == null || ++_ticks % Every != 0) return;
                IMatchView view = _agent.View;
                float now = view.Match.Elapsed;
                for (int id = 0; id < view.SurvivorCount; id++)
                {
                    SurvivorState body = view.Survivor(id);
                    int what = body.Life == LifeState.Dead ? 0 : Look(0, body.Position);
                    if (what != 0 && _since[id] < 0f) (_since[id], _in[id], _spot[id]) = (now, what, body.Position);
                    else if (what == 0) Leaves(id, now);
                }
                IZombieHordeView horde = view.Zombies;
                for (int slot = 0; slot < horde.Capacity; slot++)
                {
                    ZombieState zombie = horde.Get(slot);
                    if (zombie.Mode != ZombieMode.Inactive) Look(zombie.Mode == ZombieMode.Idle || zombie.Mode == ZombieMode.Wander ? 2 : 1, zombie.Position);
                }
            }

            private int Look(int kind, Vector3 feet)
            {
                _all[kind]++;
                if (!_map.Touches(feet)) return 0;
                _shoulders[kind]++;
                int what = _map.At(feet);
                if (what == 0) return 0;
                _middle[kind]++;
                string name = _map.Names[what];
                _things[name] = _things.TryGetValue(name, out int count) ? count + 1 : 1;
                return what;
            }

            private void Leaves(int id, float now)
            {
                if (_since[id] < 0f) return;
                if (now - _since[id] >= 3f) _stood.Add((now - _since[id], _since[id], UiText.Character(id), _map.Names[_in[id]], _spot[id]));
                _since[id] = -1f;
            }

            /// <summary>Adds what was seen in one stage to the numbers of the whole evening.</summary>
            public void Finish(string stage, DressTally into)
            {
                if (_map == null) return;
                for (int id = 0; id < _since.Length; id++) Leaves(id, _agent.View.Match.Elapsed);
                into.Stages++;
                for (int kind = 0; kind < 3; kind++)
                {
                    into.All[kind] += _all[kind];
                    into.Middle[kind] += _middle[kind];
                    into.Shoulders[kind] += _shoulders[kind];
                }
                foreach (KeyValuePair<string, int> thing in _things) into.Things[thing.Key] = into.Things.TryGetValue(thing.Key, out int count) ? count + thing.Value : thing.Value;
                foreach ((float seconds, float from, string who, string what, Vector3 at) in _stood)
                    into.Stood.Add((seconds, from, stage + " " + who + " in " + what + " at " + at + " from second " + from.ToString("0") + " for " + seconds.ToString("0.0") + " s"));
            }
        }

        private sealed class DressTally
        {
            public int Stages;
            public readonly int[] All = new int[3], Middle = new int[3], Shoulders = new int[3];
            public readonly Dictionary<string, int> Things = new Dictionary<string, int>();
            public readonly List<(float Seconds, float From, string Says)> Stood = new List<(float, float, string)>();

            private string Share(int[] part, int kind) => (100f * part[kind] / Mathf.Max(1, All[kind])).ToString("0.00") + " %";

            public Map Numbers() => new Map
            {
                ["stages"] = Stages,
                ["bots, middle and shoulders"] = Share(Middle, 0) + " / " + Share(Shoulders, 0),
                ["hunting zombies, middle and shoulders"] = Share(Middle, 1) + " / " + Share(Shoulders, 1),
                ["idle zombies, middle and shoulders"] = Share(Middle, 2) + " / " + Share(Shoulders, 2),
                ["looks"] = All.ToArray(),
                ["in what"] = Things.OrderByDescending(t => t.Value).Take(10).ToDictionary(t => t.Key, t => (object)t.Value),
                ["bots that stood in something for three seconds"] = Stood.OrderByDescending(s => s.Seconds).Take(25).Select(s => s.Says).ToList()
            };
        }

        private readonly DressTally _dressTally = new DressTally();

        private void JudgeTheDress()
        {
            if (_dressTally.Stages == 0) return;
            _here["things along the walls"] = _dressTally.Numbers();
            float hunting = 100f * _dressTally.Middle[1] / Mathf.Max(1, _dressTally.All[1]);
            Check("dress", "zombies that hunt do not run through what stands along the walls (their middle is in it for at most half a percent of the time)", hunting <= 0.5f, hunting);
            List<string> atTheStart = _dressTally.Stood.Where(s => s.From < 60f && s.Seconds >= 5f).Select(s => s.Says).ToList();
            Check("dress", "nobody of the team waits in the middle of a thing beside the first door", atTheStart.Count == 0, atTheStart.Take(12).ToList());
        }

        // Every stage, looked at --------------------------------------------------------------------------------------------------

        /// <summary>
        /// All stages of a run at one time of the evening: does everything of the kit stand on the ground or on something else, and the fullest
        /// corners in pictures (S-dress-*): a human has to look at them. Then the first half minute of six bots beside the first door.
        /// </summary>
        private IEnumerator DressedStreets()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            var scenes = new SortedDictionary<string, RunCarry>(StringComparer.Ordinal);
            for (ulong run = 1; run <= 600; run++)
                for (int stage = 0; stage < Stages; stage++)
                    for (int choices = 0; choices < 1 << stage; choices++)
                    {
                        var carry = new RunCarry { RunSeed = run, Stage = (byte)stage, Choices = (byte)choices };
                        StagePlan plan = RunStage.Of(carry).Plan(Shell.Config.Run);
                        string scene = RunDirector.SceneFor(plan);
                        if (plan.Mark == RouteMark.Rain || scenes.ContainsKey(scene)) continue;
                        scenes[scene] = carry;
                    }
            string only = _args.Text("-qa-only");
            var rows = new List<object>();
            foreach (KeyValuePair<string, RunCarry> scene in scenes)
            {
                if (only != null && !scene.Key.Contains(only)) continue;
                yield return PlayStage(scene.Value, 1, quietBots: true, noZombies: true, safe: true);
                DressMap map = DressHere();
                if (map == null)
                {
                    Check("dress", scene.Key + " has its dress", false);
                    continue;
                }
                List<string> loose = Loose(map, out List<string> sunk);
                rows.Add(new Map { ["stage"] = scene.Key, ["things of the kit"] = map.Things.Count, ["meshes"] = map.Meshes, ["meshes that cannot be read"] = map.Closed, ["loose"] = loose.Take(12).ToList(), ["sunk"] = sunk.Take(12).ToList() });
                Check("dress", scene.Key + ": what stands along the walls stands, nothing floats and nothing is sunk", map.Things.Count > 0 && loose.Count == 0 && sunk.Count == 0, new Map { ["loose"] = loose.Count, ["sunk"] = sunk.Count, ["what"] = loose.Concat(sunk).Take(12).ToList() });
                yield return PicturesOfTheDress(scene.Key.Substring("Stage_".Length), map);

                // The same stage with bots that do as they like.
                yield return PlayStage(scene.Value, 1, quietBots: false, noZombies: true, safe: true);
                var watch = new DressWatch(this, map);
                Runner.TickCompleted += watch.Step;
                yield return Advance(24f);
                TakeTheCamera();
                foreach (float side in new[] { -1f, 1f })
                {
                    LookFrom(new Vector3(side * 0.6f, 1.65f, 4.6f), new Vector3(side * 3.9f, 0.75f, 0.4f));
                    yield return Shot("S-dress-" + scene.Key.Substring("Stage_".Length) + "-door-" + (side < 0f ? "west" : "east"), 0.4f);
                }
                GiveTheCameraBack();
                yield return Advance(21f);
                watch.Finish(scene.Key, _dressTally);
            }
            _here["dress"] = rows;
            JudgeTheDress();
        }

        /// <summary>Things of the kit below head height that have nothing under them, and those that are deeper in the ground than a hand is wide.</summary>
        private static List<string> Loose(DressMap map, out List<string> sunk)
        {
            var loose = new List<string>();
            sunk = new List<string>();
            foreach ((string name, Bounds box) in map.Things)
            {
                if (box.min.y > 2.4f) continue;
                float ground = Physics.Raycast(new Vector3(box.center.x, Mathf.Max(box.min.y, 0f) + 0.4f, box.center.z), Vector3.down, out RaycastHit hit, 3f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
                string says = name + " at " + box.center.ToString("0.0") + ", " + ((box.min.y - ground) * 100f).ToString("0") + " cm over the ground";
                if (box.min.y < ground - 0.08f && box.max.y - box.min.y > 0.15f) sunk.Add(says);
                if (box.min.y <= ground + 0.05f) continue;
                Bounds near = box;
                near.Expand(0.05f);
                bool carried = map.Things.Any(other => other.Box != box && other.Box.min.y < box.min.y - 0.01f && other.Box.Intersects(near));
                // Two things of the kit hang on a nail: the clock and the calendar. Everything else has to stand on something.
                if (!carried && name.StartsWith("K01_Cl", StringComparison.Ordinal) | name.StartsWith("K01_Cal", StringComparison.Ordinal))
                    carried = Physics.CheckBox(box.center, box.extents + Vector3.one * 0.15f, Quaternion.identity, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
                if (!carried) loose.Add(says);
            }
            return loose;
        }

        /// <summary>The four fullest corners from the middle of the street, and two looks along it: straight on, and up to the cables.</summary>
        private IEnumerator PicturesOfTheDress(string stage, DressMap map)
        {
            List<Bounds> large = map.Things.Where(t => t.Box.min.y < 0.6f && t.Box.size.y > 0.35f).Select(t => t.Box).ToList();
            var corners = new List<Vector3>();
            foreach (Bounds box in large.OrderByDescending(b => large.Count(o => Flat(o.center, b.center) < 2.6f)))
            {
                if (corners.Count == 4) break;
                if (corners.All(c => Flat(c, box.center) > 14f)) corners.Add(box.center);
            }
            TakeTheCamera();
            for (int i = 0; i < corners.Count; i++)
            {
                // Away from the wall: where the way out is longest.
                float longest = 0f;
                Vector3 away = Vector3.forward, from = new Vector3(corners[i].x, 1.5f, corners[i].z);
                for (int angle = 0; angle < 360; angle += 15)
                {
                    Vector3 to = Facing(angle);
                    float free = Physics.Raycast(from, to, out RaycastHit hit, 4.6f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) ? hit.distance : 4.6f;
                    // A little to the side of straight is better than straight: things show their depth.
                    if (angle % 90 != 0) free += 0.2f;
                    if (free > longest) (longest, away) = (free, to);
                }
                Vector3 eye = from + away * Mathf.Clamp(longest - 0.5f, 1.2f, 3.8f);
                eye.y = 1.65f;
                LookFrom(eye, new Vector3(corners[i].x, 0.6f, corners[i].z));
                yield return Shot("S-dress-" + stage + "-" + (i + 1), 0.5f);
            }
            float most = 0f;
            foreach (RouteNode node in View.Level.Route)
            {
                if (!FindRoom(node.Position, 4f, 26f, out Vector3 spot, out float yaw)) continue;
                float free = Free(spot, yaw, 26f, GateMask());
                if (free > most) (most, _room, _roomYaw) = (free, spot, yaw);
            }
            LookFrom(Ahead(0f) + Vector3.up * 1.65f, Ahead(12f) + Vector3.up * 1.3f);
            yield return Shot("S-dress-" + stage + "-along", 0.5f);
            LookFrom(Ahead(0f) + Vector3.up * 1.65f, Ahead(8f) + Vector3.up * 5.4f);
            yield return Shot("S-dress-" + stage + "-above", 0.5f);
            GiveTheCameraBack();
        }
    }
}
#endif
