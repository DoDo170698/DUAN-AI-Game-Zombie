using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// Finds the places where guns and gear may lie: a mat for everybody's first gun near the start, and places along the walls of
    /// every area. It looks at the finished level with everything in it that a seed may switch on, so nothing lies inside a cart,
    /// and at what has no collider too, so nothing sticks out of a basket.
    /// What lies there follows from the seed (MatchLayout). Pictures only: no collider and no light changes.
    /// </summary>
    internal static class LootPlacer
    {
        internal const int LeastOnMat = 6, WantedPerArea = 12, LeastPerArea = 8;
        /// <summary>Bots go so far for their first gun, and nobody wants to walk for it.</summary>
        private const float MatReach = 9.5f;
        private const float Grid = 0.5f, Apart = 5.5f, FromOthers = 2.2f, FromWay = 15f, WallAhead = 0.42f, Eyes = 1.5f;
        private static readonly Vector3 s_room = new Vector3(0.31f, 0.16f, 0.56f);
        /// <summary>Half of what a gun covers itself, without the room around it.</summary>
        private static readonly Vector2 s_gun = new Vector2(0.16f, 0.45f);

        public static void Place(LevelDefinition level)
        {
            GameObject[] hidden = level.ObstacleGroups.Append(level.Jam).Where(thing => thing != null && !thing.activeSelf).ToArray();
            foreach (GameObject thing in hidden) thing.SetActive(true);
            Physics.SyncTransforms();
            try
            {
                level.Finds = new FindSpot[0];
                LevelData data = level.ToLevelData();
                Vector3 start = data.SurvivorSpawns.Aggregate(Vector3.zero, (sum, spawn) => sum + spawn.Position) / data.SurvivorSpawns.Count;
                var clutter = new Clutter();
                List<FindSpot> mat = Mat(level, data, start, clutter), way = Way(level, data, start, mat, clutter);
                level.Finds = mat.Concat(way).ToArray();
            }
            finally
            {
                foreach (GameObject thing in hidden) thing.SetActive(false);
                Physics.SyncTransforms();
            }
            EditorUtility.SetDirty(level);
        }

        // --------------------------------------------------------------------------------------------- the mat

        private static List<FindSpot> Mat(LevelDefinition level, LevelData data, Vector3 start, Clutter clutter)
        {
            for (int guns = LootArtAsset.MostOnMat; guns >= LeastOnMat; guns--)
            {
                var half = new Vector3(guns * LootArtAsset.EachOnMat * 0.5f, 0.2f, LootArtAsset.MatDepth * 0.5f);
                float best = float.MaxValue;
                Vector3 place = default;
                float turned = 0f;
                for (float x = -MatReach; x <= MatReach; x += 0.25f)
                for (float z = -MatReach; z <= MatReach; z += 0.25f)
                for (int turn = 0; turn < 2; turn++)
                {
                    Vector3 middle = new Vector3(start.x + x, 0f, start.z + z);
                    float distance = new Vector2(x, z).magnitude;
                    if (distance > MatReach) continue;
                    Quaternion lies = Quaternion.Euler(0f, turn * 90f, 0f);
                    if (Physics.CheckBox(middle + Vector3.up * 0.3f, half + new Vector3(0.03f, 0f, 0.03f), lies, GameLayers.WorldMask)) continue;
                    if (level.SurvivorSpawns.Any(spawn => Inside(middle, lies, half, spawn.Position, 0.55f)) || !IsWalkedTo(start, middle, lies, half)) continue;
                    if (Others(level).Any(other => Inside(middle, lies, half, other, 0.5f)) || clutter.Stands(middle, lies, new Vector2(half.x, half.z))) continue;
                    // Beside a wall rather than in the way, and near.
                    float wall = Mathf.Min(ToWall(middle, lies * Vector3.forward, half.z), ToWall(middle, lies * Vector3.back, half.z));
                    float score = distance + Mathf.Min(wall, 3f) * 1.6f + ToRoute(data, middle) * -0.35f;
                    if (score >= best) continue;
                    (best, place, turned) = (score, middle, turn * 90f);
                }
                if (best == float.MaxValue) continue;
                Quaternion around = Quaternion.Euler(0f, turned, 0f);
                return Enumerable.Range(0, guns).Select(i => new FindSpot
                {
                    Position = place + around * new Vector3((i - (guns - 1) * 0.5f) * LootArtAsset.EachOnMat, 0f, 0f), Yaw = turned, OnMat = true
                }).ToList();
            }
            Debug.LogError("Loot problem: no room for the mat near the start of " + level.gameObject.scene.name);
            return new List<FindSpot>();
        }

        private static bool Inside(Vector3 middle, Quaternion lies, Vector3 half, Vector3 point, float more)
        {
            Vector3 local = Quaternion.Inverse(lies) * (point - middle);
            return Mathf.Abs(local.x) < half.x + more && Mathf.Abs(local.z) < half.z + more;
        }

        /// <summary>One can stand before the middle and before both ends, on at least one long side.</summary>
        private static bool IsWalkedTo(Vector3 start, Vector3 middle, Quaternion lies, Vector3 half)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                bool all = true;
                for (int end = -1; end <= 1 && all; end++)
                    all = NavMesh.SamplePosition(middle + lies * new Vector3(end * (half.x - 0.3f), 0f, side * (half.z + 0.25f)), out NavMeshHit hit, 0.3f, NavMesh.AllAreas) && Reaches(start, hit.position, MatReach * 1.6f);
                if (all) return true;
            }
            return false;
        }

        private static float ToWall(Vector3 middle, Vector3 way, float from) =>
            Physics.Raycast(middle + Vector3.up * 0.5f, way, out RaycastHit hit, 4f, GameLayers.WorldMask) ? hit.distance - from : 4f;

        // ----------------------------------------------------------------------------------------- along the way

        private static List<FindSpot> Way(LevelDefinition level, LevelData data, Vector3 start, List<FindSpot> mat, Clutter clutter)
        {
            Dictionary<int, List<FindSpot>> open = new Dictionary<int, List<FindSpot>>(), narrow = new Dictionary<int, List<FindSpot>>();
            Bounds ground = Ground();
            Vector3[] others = Others(level).Concat(mat.Select(spot => spot.Position)).ToArray();
            for (float x = Mathf.Floor(ground.min.x); x <= ground.max.x; x += Grid)
            for (float z = Mathf.Floor(ground.min.z); z <= ground.max.z; z += Grid)
            {
                if (!NavMesh.SamplePosition(new Vector3(x, 0.05f, z), out NavMeshHit hit, 0.15f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y) > 0.25f) continue;
                if (!NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas) || edge.distance < 0.02f || edge.distance > 0.45f) continue;
                Vector3 out_ = Vector3.ProjectOnPlane(hit.position - edge.position, Vector3.up).normalized;
                if (out_ == Vector3.zero) continue;
                // Close to the wall, but reached by a hand from the walkable ground.
                Vector3 place = new Vector3(edge.position.x, 0f, edge.position.z) + out_ * 0.08f;
                Quaternion lies = Quaternion.LookRotation(Vector3.Cross(Vector3.up, out_));
                if (Physics.CheckBox(place + Vector3.up * 0.25f, s_room, lies, GameLayers.WorldMask)) continue;
                // A wall, a stall or a car behind it: not the edge of nothing.
                if (!Physics.Raycast(place + Vector3.up * 0.4f, -out_, 0.6f + WallAhead, GameLayers.WorldMask)) continue;
                if (!Physics.Raycast(place + Vector3.up, Vector3.down, out RaycastHit floor, 1.5f, GameLayers.WorldMask) || Mathf.Abs(floor.point.y) > 0.25f) continue;
                place.y = floor.point.y;
                if (Flat(place - start) < 7f || ToRoute(data, place) > FromWay || others.Any(other => Flat(place - other) < FromOthers)) continue;
                if (level.SafeRoom.size != Vector3.zero && Within(level.SafeRoom, place, 1.2f)) continue;
                if (level.Circles.Any(ring => Mathf.Abs(Flat(place - ring.Center) - LevelRogueBuilder.RingRadius) < 1.2f)) continue;
                int region = MatchLayout.RegionOf(data, place);
                Dictionary<int, List<FindSpot>> places = clutter.Stands(place, lies, s_gun) ? narrow : open;
                if (!places.TryGetValue(region, out List<FindSpot> list)) places[region] = list = new List<FindSpot>();
                list.Add(new FindSpot { Position = place, Yaw = lies.eulerAngles.y });
            }

            var chosen = new List<FindSpot>();
            foreach (int region in open.Keys.Union(narrow.Keys).OrderBy(region => region))
            {
                var here = new List<FindSpot>();
                if (open.TryGetValue(region, out List<FindSpot> free)) Spread(data, start, free, here, WantedPerArea);
                // Rather a gun between two sacks than none.
                if (here.Count < LeastPerArea && narrow.TryGetValue(region, out free)) Spread(data, start, free, here, LeastPerArea);
                chosen.AddRange(here);
            }
            int areas = data.Gates.Count + (level.SafeRoom.size == Vector3.zero ? 1 : 0);
            for (int region = 0; region < areas; region++)
            {
                int count = chosen.Count(spot => MatchLayout.RegionOf(data, spot.Position) == region);
                if (count < LeastPerArea) Debug.LogError("Loot problem: only " + count + " places in area " + region + " of " + level.gameObject.scene.name);
            }
            Debug.Log("Loot in " + level.gameObject.scene.name + ": " + mat.Count + " on the mat, " + string.Join(" + ", Enumerable.Range(0, areas).Select(region => chosen.Count(spot => MatchLayout.RegionOf(data, spot.Position) == region))) + " along the way.");
            return chosen;
        }

        /// <summary>The first one near the middle of the way through an area, then always the one farthest from all others.</summary>
        private static void Spread(LevelData data, Vector3 start, List<FindSpot> left, List<FindSpot> here, int most)
        {
            while (here.Count < most)
            {
                left.RemoveAll(spot => here.Any(taken => Flat(spot.Position - taken.Position) < Apart));
                if (left.Count == 0) return;
                FindSpot next = (here.Count == 0 ? left.OrderBy(spot => ToRoute(data, spot.Position))
                    : left.OrderByDescending(spot => here.Min(taken => Flat(spot.Position - taken.Position)) - ToRoute(data, spot.Position) * 0.6f)).ThenBy(spot => spot.Position.x + spot.Position.z * 1000f).First();
                left.Remove(next);
                if (Reaches(start, next.Position, 400f) && IsSeen(data, next.Position)) here.Add(next);
            }
        }

        /// <summary>Whoever goes the way comes past a place from which it can be seen.</summary>
        private static bool IsSeen(LevelData data, Vector3 place) =>
            data.Route.Any(node => Flat(node.Position - place) < 26f && !Physics.Linecast(new Vector3(node.Position.x, Eyes, node.Position.z), place + Vector3.up * 0.3f, GameLayers.WorldMask))
            || ToRoute(data, place) < 6f;

        private static Bounds Ground()
        {
            Vector3[] corners = NavMesh.CalculateTriangulation().vertices;
            var bounds = new Bounds(corners[0], Vector3.zero);
            foreach (Vector3 corner in corners) bounds.Encapsulate(corner);
            return bounds;
        }

        /// <summary>What has a prompt of its own.</summary>
        private static IEnumerable<Vector3> Others(LevelDefinition level) =>
            level.Pickups.Concat(level.JamBoxes).Select(pickup => pickup.Position)
                .Concat(level.Gates.Concat(level.OutOfFirst.Select(door => door.Gate)).Select(gate => gate.SwitchPosition))
                .Concat(level.Cabinets.Select(cabinet => cabinet.Position)).Concat(level.Circles.Select(ring => ring.SwitchPosition)).Concat(level.RoadCards)
                .Append(level.RadioPosition).Append(level.BreakerPosition).Where(point => point != Vector3.zero);

        private static float ToRoute(LevelData data, Vector3 place)
        {
            float nearest = float.MaxValue;
            Vector3 before = data.SurvivorSpawns[0].Position;
            foreach (RouteNode node in data.Route)
            {
                Vector3 way = node.Position - before;
                // Doors of a stage may stand elsewhere, so a leg says where people go only as long as it is short.
                float t = way.sqrMagnitude < 0.01f || way.magnitude > 45f ? 1f : Mathf.Clamp01(Vector3.Dot(place - before, way) / way.sqrMagnitude);
                nearest = Mathf.Min(nearest, Flat(place - (before + way * t)));
                before = node.Position;
            }
            return nearest;
        }

        private static bool Reaches(Vector3 from, Vector3 to, float longest)
        {
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(from, out NavMeshHit start, 1f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out NavMeshHit end, 0.6f, NavMesh.AllAreas)) return false;
            if (!NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++) length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            return length <= longest;
        }

        private static bool Within(Bounds room, Vector3 place, float more) =>
            Mathf.Abs(place.x - room.center.x) < room.extents.x + more && Mathf.Abs(place.z - room.center.z) < room.extents.z + more;

        private static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;

        // ------------------------------------------------------------------------------------------- what stands about

        /// <summary>
        /// Baskets, sacks and bags have no collider, and yet nobody wants to see a gun stick out of one. Every model of the open scene,
        /// marked in squares of a hand's breadth: at which heights something of it is there, from a little under the ground to the chest.
        /// </summary>
        private sealed class Clutter
        {
            private const float Square = 0.1f, Bottom = -0.3f, Layer = 0.025f, Step = 0.08f;
            private const int Layers = 64;
            /// <summary>From where a thing is more than a paper on the ground, up to the height of a knee.</summary>
            private const float Lowest = 0.05f, Highest = 0.55f;
            private readonly Dictionary<Vector2Int, ulong> _heights = new Dictionary<Vector2Int, ulong>();

            public Clutter()
            {
                var smaller = new HashSet<Renderer>(UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude)
                    .SelectMany(group => group.GetLODs().Skip(1)).SelectMany(level => level.renderers));
                foreach (MeshRenderer model in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                {
                    if (!model.enabled || smaller.Contains(model) || !model.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) continue;
                    if (model.bounds.min.y > Bottom + Layers * Layer || model.bounds.max.y < Bottom) continue;
                    // Light in the haze, glass and stains are nothing to bump into.
                    if (model.sharedMaterials.All(material => material == null || material.renderQueue > (int)RenderQueue.GeometryLast)) continue;
                    Mark(filter.sharedMesh, model.localToWorldMatrix);
                }
            }

            /// <summary>Whether anything rises from the ground there.</summary>
            /// <param name="half">Half the size along the sides of the place.</param>
            public bool Stands(Vector3 middle, Quaternion lies, Vector2 half)
            {
                ulong rising = Between(middle.y + Lowest, middle.y + Highest);
                for (float x = -half.x; x <= half.x + 0.001f; x += Square * 0.5f)
                for (float z = -half.y; z <= half.y + 0.001f; z += Square * 0.5f)
                    if (_heights.TryGetValue(At(middle + lies * new Vector3(x, 0f, z)), out ulong here) && (here & rising) != 0) return true;
                return false;
            }

            private void Mark(Mesh mesh, Matrix4x4 place)
            {
                using Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(mesh);
                using var corners = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
                data[0].GetVertices(corners);
                Vector3[] world = corners.Select(corner => place.MultiplyPoint3x4(corner)).ToArray();
                for (int part = 0; part < data[0].subMeshCount; part++)
                {
                    SubMeshDescriptor shape = data[0].GetSubMesh(part);
                    if (shape.topology != MeshTopology.Triangles) continue;
                    using var indices = new NativeArray<int>(shape.indexCount, Allocator.Temp);
                    data[0].GetIndices(indices, part);
                    for (int i = 0; i + 2 < indices.Length; i += 3) Mark(world[indices[i]], world[indices[i + 1]], world[indices[i + 2]]);
                }
            }

            private void Mark(Vector3 a, Vector3 b, Vector3 c)
            {
                if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > Bottom + Layers * Layer || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < Bottom) return;
                int steps = Mathf.CeilToInt(Mathf.Max((b - a).magnitude, Mathf.Max((c - a).magnitude, (c - b).magnitude)) / Step);
                for (int i = 0; i <= steps; i++)
                for (int k = 0; k <= steps - i; k++)
                {
                    Vector3 point = steps == 0 ? a : a + (b - a) * (i / (float)steps) + (c - a) * (k / (float)steps);
                    ulong height = Between(point.y, point.y);
                    if (height == 0) continue;
                    Vector2Int square = At(point);
                    _heights.TryGetValue(square, out ulong here);
                    _heights[square] = here | height;
                }
            }

            private static Vector2Int At(Vector3 point) => new Vector2Int(Mathf.FloorToInt(point.x / Square), Mathf.FloorToInt(point.z / Square));

            /// <summary>One bit for every layer from the lower height to the upper one.</summary>
            private static ulong Between(float low, float high)
            {
                int from = Mathf.FloorToInt((low - Bottom) / Layer), to = Mathf.FloorToInt((high - Bottom) / Layer);
                ulong bits = 0;
                for (int layer = Mathf.Max(0, from); layer <= Mathf.Min(Layers - 1, to); layer++) bits |= 1UL << layer;
                return bits;
            }
        }
    }
}
