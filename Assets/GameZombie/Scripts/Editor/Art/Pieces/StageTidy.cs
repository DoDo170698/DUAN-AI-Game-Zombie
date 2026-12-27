using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Panel = GameZombie.Editor.SignSight.Panel;

namespace GameZombie.Editor
{
    /// <summary>
    /// The last look at a stage before its light is baked: signs that hide each other are moved, the sign of the safe room gets
    /// room, and what lies in the street touches the ground. Pictures only, and no dice: everything the match can feel, and
    /// everything the dice chose before, stays as it was. Level_M1 does not come through here, so its light stays good.
    /// </summary>
    internal static class StageTidy
    {
        /// <summary>Marks an environment that has been through this; one that was kept with its light must not change again.</summary>
        private const string Done = "Tidied";
        private const string Fallen = "Motorbike_Fallen", Bike = "Motorbike_Street", Balcony = "Upper_Balcony_4m", Window = "Upper_Window_4m";
        /// <summary>From the middle of a wall to the front of its plaster and pillars.</summary>
        private const float WallFront = 0.3f;
        /// <summary>How far the lowest point may be from the ground.</summary>
        private const float GroundTolerance = 0.01f;

        private static readonly string[] Solids = { "Aircon_Outdoor", "Lamp_Street", "Pole_Electric" };

        public static void Run(Transform level, LevelPlan plan)
        {
            Transform art = Art();
            if (art.Find(Done) != null) return;
            new GameObject(Done).transform.SetParent(art, false);
            List<Bounds> walls = Walls(level);
            LayDown(art, plan, walls);
            ClearSafeSign(art);
            HangSigns(art, walls);
        }

        /// <summary>What is still wrong in the open scene. Empty for a stage that was built with Run.</summary>
        public static List<string> Problems(Transform level)
        {
            Transform art = Art();
            List<Bounds> walls = Walls(level);
            var problems = new List<string>();
            List<Panel> panels = Panels(art).Select(p => p.Panel).ToList();
            for (int a = 0; a < panels.Count; a++)
                for (int b = a + 1; b < panels.Count; b++)
                {
                    string problem = SignSight.Problem(panels[a], panels[b], sign => SignSight.Street(sign, walls));
                    if (problem != null) problems.Add(problem + " near " + panels[a].Middle.ToString("0.0"));
                }
            problems.AddRange(OverSafeSign(art).Select(balcony => "A balcony hangs over the safe sign at " + balcony.position.ToString("0.0")));
            foreach (Transform bike in Pieces(art, "Props").Where(IsLying))
            {
                Bounds bounds = Extent(bike);
                if (Mathf.Abs(bounds.min.y) > GroundTolerance) problems.Add("The motorbike at " + bike.position.ToString("0.0") + " has its lowest point at " + bounds.min.y.ToString("0.000") + " m");
                if (Push(bounds, walls).magnitude > 0.01f) problems.Add("The motorbike at " + bike.position.ToString("0.0") + " lies in a wall");
            }
            return problems;
        }

        private static Transform Art() => GameObject.Find(EnvBake.ArtRoot).transform;

        /// <summary>The instances in every group of this name, zone by zone.</summary>
        private static IEnumerable<Transform> Pieces(Transform art, string group = null) =>
            from Transform zone in art from Transform kind in zone where @group == null || kind.name == @group from Transform piece in kind select piece;

        /// <summary>Walls and the sheets of tin, without what hangs over a door.</summary>
        private static List<Bounds> Walls(Transform level) => level.Find("Collision").GetComponentsInChildren<BoxCollider>()
            .Where(box => box.name.StartsWith("Wall ", StringComparison.Ordinal) || box.name.StartsWith("Baffle ", StringComparison.Ordinal))
            // Not the bounds of the collider: those are only right after the next physics step.
            .Select(box => new Bounds(box.transform.TransformPoint(box.center), Vector3.Scale(box.transform.lossyScale, box.size))).Where(box => box.min.y < 1f).ToList();

        // ---- Signs

        private static Panel Measure(Transform piece, bool loose)
        {
            EnvKit.Piece kit = EnvKit.Get(piece.name);
            var min = new Vector3(kit.min[0], kit.min[1], kit.min[2]);
            return new Panel
            {
                Name = piece.name, Middle = piece.TransformPoint(min + kit.Size * 0.5f), Right = piece.right, Up = piece.up, Front = piece.forward,
                Half = Vector3.Scale(kit.Size, piece.lossyScale) * 0.5f, Loose = loose
            };
        }

        private static bool IsPanel(string name) => name.StartsWith("Sign_", StringComparison.Ordinal) || name.StartsWith("Awning_", StringComparison.Ordinal)
            || name.StartsWith("St_Sign_", StringComparison.Ordinal) && !name.EndsWith("_Light", StringComparison.Ordinal);

        /// <summary>Only what the dice hung up is in a group "Street".</summary>
        private static List<(Transform Piece, Panel Panel)> Panels(Transform art) =>
            Pieces(art).Where(piece => IsPanel(piece.name)).Select(piece => (piece, Measure(piece, piece.parent.name == "Street"))).ToList();

        private static void HangSigns(Transform art, List<Bounds> walls)
        {
            List<(Transform Piece, Panel Panel)> all = Panels(art);
            List<Panel> solids = Pieces(art).Where(piece => Solids.Contains(piece.name)).Select(piece => Measure(piece, false)).ToList();
            Dictionary<Panel, Vector3?> moves = SignSight.Solve(all.Select(p => p.Panel).ToList(), sign => SignSight.Street(sign, walls),
                moved => SignSight.Hangs(moved, walls) && !solids.Any(solid => SignSight.Touch(moved, solid, 0.05f)));
            int gone = 0;
            foreach ((Transform piece, Panel panel) in all)
            {
                if (!moves.TryGetValue(panel, out Vector3? place)) continue;
                if (place.HasValue) piece.position += place.Value - panel.Middle;
                else
                {
                    Object.DestroyImmediate(piece.gameObject);
                    gone++;
                }
            }
            Debug.Log("Signs and awnings: " + all.Count + ", moved " + (moves.Count - gone) + ", taken down " + gone + ".");
        }

        private static List<Transform> OverSafeSign(Transform art)
        {
            Transform safe = Pieces(art).FirstOrDefault(piece => piece.name == SignSight.SafeSign);
            if (safe == null) return new List<Transform>();
            Panel sign = Measure(safe, false);
            // The storey right above it; higher ones leave it alone.
            return Pieces(art, "Upper").Where(piece => piece.name == Balcony && piece.position.y < LevelBuilder.WallHeight + 1f && SignSight.Crowds(sign, Measure(piece, false))).ToList();
        }

        /// <summary>A window with the same plaster and the same light behind it takes the place of each balcony.</summary>
        private static void ClearSafeSign(Transform art)
        {
            foreach (Transform balcony in OverSafeSign(art))
            {
                GameObject window = EnvLevelArt.Place(balcony.parent, Window, balcony.position, balcony.eulerAngles.y, balcony.localScale, Wears(balcony, "PlasterOchre"));
                EnvLevelArt.Swap(window, "GlassDark", Wears(balcony, "GlassDark"));
                Object.DestroyImmediate(balcony.gameObject);
            }
        }

        /// <summary>The short name of the material that an instance has in this slot of its prefab.</summary>
        private static string Wears(Transform instance, string slot)
        {
            Renderer[] now = instance.GetComponentsInChildren<Renderer>(true), before = EnvKit.Prefab(instance.name).GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < before.Length; r++)
            {
                int index = Array.FindIndex(before[r].sharedMaterials, material => material.name == "M_Env_" + slot);
                if (index >= 0) return now[r].sharedMaterials[index].name.Substring("M_Env_".Length);
            }
            throw new InvalidOperationException(instance.name + " has no slot " + slot);
        }

        // ---- What lies in the street

        private static bool IsLying(Transform piece) => piece.name == Bike && piece.up.y < 0.5f;

        private static void LayDown(Transform art, LevelPlan plan, List<Bounds> walls)
        {
            List<Transform> lying = Pieces(art, "Props").Where(IsLying).ToList();
            foreach (LevelFurniture.Item item in plan.Furniture.Where(item => item.Piece == Fallen))
            {
                Transform bike = lying.OrderBy(piece => (piece.position - item.Position).sqrMagnitude).First();
                lying.Remove(bike);
                bike.SetPositionAndRotation(item.Position, Quaternion.Euler(0f, item.Yaw, 0f) * Lying(bike));
                Bounds bounds = Extent(bike);
                // Its middle over the middle of its box, its lowest point on the ground, and as far from the wall as it is wide.
                Vector3 shift = item.Position - bounds.center;
                shift.y = item.Position.y - bounds.min.y;
                bounds.center += shift;
                bike.position += shift + Push(bounds, walls);
            }
        }

        /// <summary>Lets something that was tipped over sink until it touches the ground of its parent.</summary>
        internal static void Settle(Transform piece) => piece.position += Vector3.up * (piece.parent.position.y - Extent(piece).min.y);

        /// <summary>The turn that lays a piece on its side as its weight would, with its length still along x.</summary>
        internal static Quaternion Lying(Transform piece)
        {
            Vector3 up = SignSight.Rest(Points(piece).Select(point => piece.InverseTransformPoint(point)).ToArray());
            Vector3 along = Vector3.ProjectOnPlane(Vector3.right, up).normalized;
            return Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(along, up), up));
        }

        /// <summary>The way out of every wall that the box reaches into, straight off its face.</summary>
        private static Vector3 Push(Bounds box, List<Bounds> walls)
        {
            Vector3 push = Vector3.zero;
            foreach (Bounds wall in walls)
            {
                bool alongX = wall.size.x > wall.size.z;
                int across = alongX ? 2 : 0, along = alongX ? 0 : 2;
                if (box.max[along] < wall.min[along] || box.min[along] > wall.max[along]) continue;
                float apart = box.center[across] - wall.center[across], missing = box.extents[across] + WallFront - Mathf.Abs(apart);
                if (missing > Mathf.Abs(push[across])) push[across] = missing * Mathf.Sign(apart);
            }
            return push;
        }

        /// <summary>The box around the real points: that of the renderer is the turned box of the mesh, and larger.</summary>
        internal static Bounds Extent(Transform piece)
        {
            Vector3[] points = Points(piece);
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (Vector3 point in points) bounds.Encapsulate(point);
            return bounds;
        }

        /// <summary>The points of the finest mesh, in the world.</summary>
        private static Vector3[] Points(Transform piece)
        {
            MeshFilter filter = piece.GetComponentsInChildren<MeshFilter>(true)[0];
            // The kit is imported without a copy of its points for the game; the Editor may read them all the same.
            using Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            using var points = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
            data[0].GetVertices(points);
            return points.Select(point => filter.transform.TransformPoint(point)).ToArray();
        }
    }
}
