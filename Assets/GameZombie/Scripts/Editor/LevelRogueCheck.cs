using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Editor
{
    /// <summary>
    /// Proves that Level_M1 can be played with each group of obstacles (RT-10). The builder and the edit mode test share it.
    /// Works on the open scene and leaves it as it was.
    /// </summary>
    public static class LevelRogueCheck
    {
        /// <summary>The narrowest way a group may leave, and the width a zombie or survivor needs.</summary>
        public const float FreeWidth = 1.6f;
        private const float GridStep = 0.2f, Slack = 0.02f, Reach = 1.2f, RingSpacing = 14f - 0.01f;

        /// <summary>What is wrong with one group; -1 is the level without any.</summary>
        public static List<string> Problems(LevelDefinition level, int group)
        {
            var problems = new List<string>();
            string name = group < 0 ? "No obstacles" : "Obstacles_" + group;
            Vector3 start = level.SurvivorSpawns[0].Position;
            List<(string Name, Vector3 Point)> route = Route(level);

            HashSet<Vector2Int> wideBefore = Wide(level, -1, start), wide = group < 0 ? wideBefore : Wide(level, group, start);
            foreach ((string what, Vector3 point) in route)
                if (group >= 0 && Touches(wideBefore, point) && !Touches(wide, point)) problems.Add(name + ": less than " + FreeWidth + " m is left on the way to " + what);

            using (new Baked(level, group))
            {
                foreach ((string what, Vector3 point) in route.Concat(Targets(level)))
                    if (PathLength(start, point) < 0f) problems.Add(name + ": no way to " + what + " at " + point);
            }
            return problems;
        }

        /// <summary>
        /// Walks a stage from the south room to its end through every set of doors a seed may choose, with the other doors
        /// shut, and looks for zombies and items that nobody can reach.
        /// </summary>
        public static List<string> Stage(LevelDefinition level, out string lengths, bool every = false)
        {
            var problems = new List<string>();
            float shortest = float.MaxValue, longest = 0f;
            int sets = level.OutOfFirst.Length == 0 ? 1 : 27;
            // Every set of doors without obstacles, then every group of obstacles with three sets that open each door once.
            var cases = Enumerable.Range(0, sets).Select(set => (Set: set, Group: -1)).ToList();
            for (int group = 0; group < level.ObstacleGroups.Length; group++)
                foreach (int set in every ? Enumerable.Range(0, sets) : sets == 1 ? new[] { 0 } : new[] { 0, 13, 26 }) cases.Add((set, group));
            // The vehicles of a jammed road come on top of any group; once with each is enough.
            var all = cases.Select(c => (c.Set, c.Group, Jammed: false)).ToList();
            if (level.Jam != null) all.AddRange(cases.Where(c => c.Set == 0 || c.Set == 13 || c.Set == 26).Select(c => (c.Set, c.Group, true)));
            foreach ((int set, int group, bool jammed) in all)
            {
                string name = "doors " + set % 3 + set / 3 % 3 + set / 9 + ", obstacles " + group + (jammed ? ", jammed" : "");
                int a = set % 3, b = set / 3 % 3, c = set / 9;
                var way = new List<Vector3> { level.SurvivorSpawns[0].Position };
                var shut = new List<GameObject>();
                void Take(DoorSpot[] spots, int open)
                {
                    way.AddRange(spots[open].Route.Select(node => node.Position));
                    for (int i = 0; i < spots.Length; i++) if (i != open && !spots[i].Shut.activeSelf) shut.Add(spots[i].Shut);
                }
                way.AddRange(level.Route.Select(node => node.Position));
                if (sets > 1)
                {
                    Take(level.OutOfFirst, a);
                    Take(level.IntoSecond, b);
                    Take(level.OutOfSecond, c);
                    way.Add(LevelRogueBuilder.Flat(level.SafeRoom.center));
                }
                else way.Add(level.RescueZoneCenter);
                if (jammed) shut.Add(level.Jam);
                foreach (GameObject door in shut) door.SetActive(true);
                using (new Baked(level, group))
                {
                    float length = 0f;
                    for (int i = 1; i < way.Count; i++)
                    {
                        float step = PathLength(way[i - 1], way[i], 0.5f);
                        if (step < 0f) problems.Add(name + ": no way from " + way[i - 1] + " to " + way[i]);
                        else length += step;
                    }
                    shortest = Mathf.Min(shortest, length);
                    longest = Mathf.Max(longest, length);
                    // The places do not depend on the doors, only the way to them does; three sets open every door once.
                    if (a == b && b == c)
                        foreach ((string what, Vector3 point) in Targets(level).Concat(jammed ? level.JamBoxes.Select((box, i) => ("jam box " + i, LevelRogueBuilder.Flat(box.Position))) : new (string, Vector3)[0]))
                            if (PathLength(way[0], point) < 0f) problems.Add(name + ": no way to " + what + " at " + point);
                }
                foreach (GameObject door in shut) door.SetActive(false);
            }
            lengths = "the way through is " + shortest.ToString("0") + " to " + longest.ToString("0") + " m";
            return problems;
        }

        /// <summary>What is wrong with the place of the last fight while one group of obstacles stands.</summary>
        public static List<string> Arena(LevelDefinition level, int group)
        {
            var problems = new List<string>();
            string name = (group < 0 ? "No obstacles" : "Obstacles_" + group) + ": ";
            if (level.Circles.Length != 3) problems.Add(name + "there are " + level.Circles.Length + " rings instead of 3");
            for (int a = 0; a < level.Circles.Length; a++)
                for (int b = a + 1; b < level.Circles.Length; b++)
                    if (Vector3.Distance(level.Circles[a].Center, level.Circles[b].Center) < RingSpacing) problems.Add(name + "rings " + a + " and " + b + " are too close");

            List<GameObject> changed = SwitchOn(level, group);
            foreach (CircleDef circle in level.Circles)
            {
                foreach (Collider inside in Physics.OverlapSphere(circle.Center + Vector3.up * 0.8f, LevelRogueBuilder.RingRadius, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                    if (inside.bounds.max.y > 0.05f) problems.Add(name + Path(inside.transform) + " stands in ring " + circle.Id);
                Vector3 hand = LevelRogueBuilder.Flat(circle.SwitchPosition), outward = (hand - circle.Center).normalized, stand = hand + outward * 0.6f;
                if (Physics.CheckCapsule(stand + Vector3.up * 0.45f, stand + Vector3.up * 1.4f, 0.35f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) problems.Add(name + "nobody can stand at switch " + circle.Id);
            }
            SwitchOff(level, changed);

            using (new Baked(level, group))
            {
                void Way(string what, Vector3 point)
                {
                    if (PathLength(level.RescueZoneCenter, point, 0.5f) < 0f) problems.Add(name + "no way from the rescue zone to " + what + " at " + point);
                }
                foreach (CircleDef circle in level.Circles)
                {
                    Way("ring " + circle.Id, circle.Center);
                    Vector3 hand = LevelRogueBuilder.Flat(circle.SwitchPosition);
                    Way("switch " + circle.Id, hand + (hand - circle.Center).normalized * 0.6f);
                }
                Way("the place where the boss comes in", level.BossSpawn);
                for (int i = 0; i < level.GuardPaths.Length; i++)
                {
                    GuardPath path = level.GuardPaths[i];
                    Way("guard path " + i + ", A", path.A);
                    Way("guard path " + i + ", B", path.B);
                    Way("guard path " + i + ", C", path.C);
                }
            }
            return problems;
        }

        /// <summary>Metres from the start along the route to the rescue zone, the way bots walk it.</summary>
        public static float RouteLength(LevelDefinition level, int group)
        {
            using (new Baked(level, group))
            {
                float length = 0f;
                List<(string Name, Vector3 Point)> route = Route(level);
                for (int i = 1; i < route.Count; i++) length += PathLength(route[i - 1].Point, route[i].Point);
                return length;
            }
        }

        /// <summary>Places where something new stands inside a solid box of the level.</summary>
        public static List<string> Overlaps(Transform root)
        {
            var problems = new List<string>();
            Physics.SyncTransforms();
            foreach (Collider mine in root.GetComponentsInChildren<Collider>(true))
            {
                Transform host = mine.transform;
                Vector3 center, half;
                if (mine is BoxCollider box) (center, half) = (box.center, box.size * 0.5f);
                else if (mine is CapsuleCollider capsule) (center, half) = (capsule.center, new Vector3(capsule.radius, capsule.height * 0.5f, capsule.radius));
                else continue;
                // Half a hand of contact is what leaning against something looks like.
                half = Vector3.Max(half - new Vector3(0.07f, 0.1f, 0.07f), Vector3.one * 0.02f);
                foreach (Collider other in Physics.OverlapBox(host.TransformPoint(center) + Vector3.up * 0.05f, half, host.rotation, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                    if (!other.transform.IsChildOf(root)) problems.Add(Path(host) + " stands in " + Path(other.transform) + " at " + host.position);
            }
            return problems;
        }

        /// <summary>Where a person stands to reach for something.</summary>
        public static Vector3 NearestGround(Vector3 point) =>
            NavMesh.SamplePosition(LevelRogueBuilder.Flat(point), out NavMeshHit hit, Reach, NavMesh.AllAreas) ? LevelRogueBuilder.Flat(hit.position) : LevelRogueBuilder.Flat(point);

        private static string Path(Transform t) => t.parent == null ? t.name : t.parent.name + "/" + t.name;

        private static List<(string Name, Vector3 Point)> Route(LevelDefinition level)
        {
            var route = new List<(string, Vector3)> { ("the start", level.SurvivorSpawns[0].Position) };
            route.AddRange(level.Route.Select((node, i) => ("route node " + i, node.Position)));
            route.Add(("the rescue zone", level.RescueZoneCenter));
            return route;
        }

        private static IEnumerable<(string Name, Vector3 Point)> Targets(LevelDefinition level)
        {
            for (int i = 0; i < level.ZombieSpawns.Length; i++) yield return ("zombie spawn " + i, level.ZombieSpawns[i].Position);
            foreach (PickupState pickup in level.Pickups) yield return (pickup.Kind + " " + pickup.Id, LevelRogueBuilder.Flat(pickup.Position));
            foreach (CabinetDef cabinet in level.Cabinets) yield return ("locker " + cabinet.Id, LevelRogueBuilder.Flat(cabinet.Position));
            for (int i = 0; i < level.HoldoutPoints.Length; i++) yield return ("holdout point " + i, level.HoldoutPoints[i].Position);
            foreach (KaraokeDef set in level.Karaoke) yield return ("karaoke " + set.Id, set.Stand);
            // From arm's length: the mannequin itself is in the way.
            for (int i = 0; i < level.MannequinSpots.Length; i++) yield return ("mannequin " + i, level.MannequinSpots[i].Position);
        }

        /// <summary>Everything of the roguelite part that is solid with this group: the group, the lockers, every mannequin.</summary>
        private static List<GameObject> SwitchOn(LevelDefinition level, int group)
        {
            // Shut gates are a matter of time, not of the way.
            foreach (Transform panel in level.GatePanels)
                foreach (Collider gate in panel.GetComponentsInChildren<Collider>(true)) gate.enabled = false;
            var changed = new List<GameObject>();
            void On(GameObject o)
            {
                if (o.activeSelf) return;
                o.SetActive(true);
                changed.Add(o);
            }
            if (group >= 0)
            {
                On(level.ObstacleGroups[group]);
                Transform root = level.ObstacleGroups[group].transform.parent;
                if (level.Circles.Length > 0) On(root.Find("Arena").gameObject);
                foreach (string kind in new[] { "Mannequins", "Lockers" })
                    foreach (Transform child in root.Find(kind)) On(child.gameObject);
            }
            Physics.SyncTransforms();
            return changed;
        }

        private static void SwitchOff(LevelDefinition level, List<GameObject> changed)
        {
            foreach (Transform panel in level.GatePanels)
                foreach (Collider gate in panel.GetComponentsInChildren<Collider>(true)) gate.enabled = true;
            foreach (GameObject o in changed) o.SetActive(false);
            Physics.SyncTransforms();
        }

        /// <summary>Every place a disc of that width can be rolled to from the start.</summary>
        private static HashSet<Vector2Int> Wide(LevelDefinition level, int group, Vector3 start)
        {
            List<GameObject> changed = SwitchOn(level, group);
            float radius = FreeWidth * 0.5f - Slack;
            var seen = new HashSet<Vector2Int>();
            var open = new Queue<Vector2Int>();
            void Visit(Vector2Int cell)
            {
                var point = new Vector3(cell.x * GridStep, 0f, cell.y * GridStep);
                if (point.x < -20f || point.x > 80f || point.z < -20f || point.z > 180f || seen.Contains(cell)) return;
                if (Physics.CheckCapsule(point + Vector3.up * (radius + 0.12f), point + Vector3.up * 1.05f, radius, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) return;
                seen.Add(cell);
                open.Enqueue(cell);
            }
            Visit(Cell(start));
            while (open.Count > 0)
            {
                Vector2Int cell = open.Dequeue();
                Visit(cell + Vector2Int.left);
                Visit(cell + Vector2Int.right);
                Visit(cell + Vector2Int.up);
                Visit(cell + Vector2Int.down);
            }
            SwitchOff(level, changed);
            return seen;
        }

        private static Vector2Int Cell(Vector3 point) => new Vector2Int(Mathf.RoundToInt(point.x / GridStep), Mathf.RoundToInt(point.z / GridStep));

        // Switches hang on walls, so the last step to them is narrower for everybody.
        private static bool Touches(HashSet<Vector2Int> cells, Vector3 point)
        {
            Vector2Int center = Cell(point);
            int reach = Mathf.CeilToInt(Reach / GridStep);
            for (int x = -reach; x <= reach; x++)
                for (int z = -reach; z <= reach; z++)
                    if (cells.Contains(center + new Vector2Int(x, z))) return true;
            return false;
        }

        /// <summary>-1 without a complete path.</summary>
        private static float PathLength(Vector3 from, Vector3 to, float reach = Reach)
        {
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(from, out NavMeshHit a, reach, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out NavMeshHit b, reach, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return -1f;
            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return length;
        }

        /// <summary>
        /// A NavMesh baked with the group in place, instead of the one of the scene. Obstacles carve only while a game runs;
        /// a bake with the same boxes gives the same holes.
        /// </summary>
        private sealed class Baked : System.IDisposable
        {
            private readonly NavMeshSurface[] _surfaces;
            private readonly NavMeshDataInstance _instance;
            private readonly NavMeshData _data;

            public Baked(LevelDefinition level, int group)
            {
                _surfaces = Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Exclude);
                foreach (NavMeshSurface surface in _surfaces) surface.RemoveData();
                List<GameObject> changed = SwitchOn(level, group);
                var sources = new List<NavMeshBuildSource>();
                // Wide enough for Level_M1, which starts at 0, and for a stage, which has its middle there.
                var bounds = new Bounds(new Vector3(15f, 2f, 72f), new Vector3(150f, 12f, 230f));
                NavMeshBuilder.CollectSources(bounds, GameLayers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
                // Nobody walks on top of things: only the ground, whose top is at zero, is walkable.
                for (int i = 0; i < sources.Count; i++)
                {
                    NavMeshBuildSource source = sources[i];
                    if (source.component is Collider c && c.bounds.max.y > 0.05f) source.area = 1;
                    sources[i] = source;
                }
                _data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources, bounds, Vector3.zero, Quaternion.identity);
                SwitchOff(level, changed);
                _instance = NavMesh.AddNavMeshData(_data);
            }

            public void Dispose()
            {
                _instance.Remove();
                Object.DestroyImmediate(_data);
                foreach (NavMeshSurface surface in _surfaces) surface.AddData();
            }
        }
    }
}
