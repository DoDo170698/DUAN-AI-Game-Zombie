using System;
using System.Linq;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// The prefab of the rescue coach: the double gate it comes through, the road and the houses behind it, the coach with its lamps.
    /// Made of pieces of the kit, and laid over the finished levels when a match starts, so neither their light nor their floor to
    /// walk on changes. Metres from the middle of the rescue zone; the yard ends at z = 10 and its floor there is the last one.
    /// </summary>
    public static class RescueBusBuilder
    {
        public const string Prefab = BuildPaths.Prefabs + "/PF_RescueBus.prefab";
        private const string Ground = BuildPaths.Meshes + "/MS_RescueRoad.asset";
        /// <summary>Of the headlights, in degrees: down, and to the left, where the team stands and waits.</summary>
        private const float Slope = 3.5f, Toe = 12f, Cone = 96f;
        private const float Wall = RescueBusTrack.Wall;

        [MenuItem("GameZombie/Build Rescue Coach")]
        public static void Build()
        {
            Paint();
            var root = new GameObject("PF_RescueBus");
            try
            {
                Transform gate = Child(root.transform, "Gate"), road = Child(root.transform, "Road"), coach = Child(root.transform, "Coach");
                (Transform west, Transform east) = BuildGate(gate);
                BuildRoad(road);
                Transform body = BuildCoach(coach, out Transform[] lenses, out GameObject brakeLamps, out Light headlight, out Light brakeLight);
                // Nothing of this is there when the levels are baked, and all of it may move.
                foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, 0);
                    renderer.receiveGI = ReceiveGI.LightProbes;
                }
                road.gameObject.SetActive(false);
                coach.gameObject.SetActive(false);

                var bus = root.AddComponent<RescueBus>();
                BuildPaths.Assign(bus, "_coach", coach);
                BuildPaths.Assign(bus, "_body", body);
                BuildPaths.Assign(bus, "_westLeaf", west);
                BuildPaths.Assign(bus, "_eastLeaf", east);
                BuildPaths.Assign(bus, "_road", road.gameObject);
                BuildPaths.Assign(bus, "_brakeLamps", brakeLamps);
                BuildPaths.Assign(bus, "_headlight", headlight);
                BuildPaths.Assign(bus, "_brakeLight", brakeLight);
                BuildPaths.Assign(bus, "_lenses", lenses.Cast<Object>().ToArray());
                BuildPaths.EnsureFolder(BuildPaths.Prefabs);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally { Object.DestroyImmediate(root); }
        }

        // The colours of the coach. Both dead ones in the yard are blue, so this one is pale. No keyword that the kit does not have.
        private const string Body = "CoachPaint", Glass = "CoachGlass";

        private static void Paint()
        {
            Material paint = EnvKit.LoadOrCreate("M_Env_" + Body, "Universal Render Pipeline/Lit");
            paint.CopyPropertiesFromMaterial(EnvKit.Material("MetalGrey"));
            // The grey of the picture is 0.4: this makes it a dirty white.
            paint.SetColor("_BaseColor", new Color(1.75f, 1.68f, 1.52f));
            EditorUtility.SetDirty(paint);
            Material glass = EnvKit.LoadOrCreate("M_Env_" + Glass, "Universal Render Pipeline/Lit");
            glass.CopyPropertiesFromMaterial(EnvKit.Material(EnvMaterials.WindowWarm));
            // The lamps inside are on, so one sees from the far end of the yard that somebody is there. That is what CoachWindows shows;
            // this is the glass round the corners beside the windscreen, which catches just a little of it.
            EnvKit.Glow(glass, EnvLevelArt.Warm, 0.008f);
            EditorUtility.SetDirty(glass);
        }

        /// <summary>Eight metres wide. West is the way in; before the rest stands a barrier, because one cannot walk through there.</summary>
        private static (Transform West, Transform East) BuildGate(Transform gate)
        {
            // A post of the level stands at the west end already. Posts on their side are a beam: it carries what stands on the wall.
            var slim = new Vector3(0.9f, 1f, 0.9f);
            Put(gate, "Wall_End", new Vector3(RescueBusTrack.GateEast, 0f, Wall), Quaternion.identity, slim);
            foreach (float x in new[] { RescueBusTrack.GateEast, RescueBusTrack.GateEast - 4f }) Put(gate, "Wall_End", new Vector3(x, 3.79f, Wall), Quaternion.Euler(0f, 0f, 90f), slim);
            // Turns about its post, into the lot. In the plane where the wall was, so the marks of bullets lie on it.
            Transform west = Child(gate, "West Leaf");
            west.localPosition = new Vector3(RescueBusTrack.GateWest + 0.2f, 0f, 9.88f);
            Put(west, "Gate_Leaf_4m", new Vector3(1.9f, 0f, 0f), Quaternion.identity, new Vector3(0.95f, 1.17f, 1f));
            // Runs behind the wall. Longer than its half, so that nobody looks through between the two.
            Transform east = Child(gate, "East Leaf");
            east.localPosition = new Vector3(RescueBus.EastShut, 0f, Wall + 0.32f);
            Put(east, "Gate_Leaf_4m", Vector3.zero, Quaternion.identity, new Vector3(1.05f, 1.17f, 1f));
            foreach (float x in new[] { -6.9f, -5.1f }) Put(gate, "Fence_Steel", new Vector3(x, 0f, 9.98f), Quaternion.identity, new Vector3(0.94f, 1f, 1f));
            return (west, east);
        }

        /// <summary>What one can see through the open gate, from any place in the yard, and no more.</summary>
        private static void BuildRoad(Transform road)
        {
            const float west = -46f, east = 14f, far = 38f;
            var ground = Child(road, "Ground").gameObject;
            ground.AddComponent<MeshFilter>().sharedMesh = Floor(west, east, Wall, far);
            var floor = ground.AddComponent<MeshRenderer>();
            floor.sharedMaterial = EnvKit.Material("AsphaltWet");
            floor.shadowCastingMode = ShadowCastingMode.Off;
            // The walls of the lot. The west one stands back to back with the wall of the alley there.
            foreach (float z in new[] { 12.2f, 16.2f, 20.2f }) Put(road, "Wall_Brick_4m", new Vector3(-12.12f, 0f, z), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            foreach (float z in new[] { 12.6f, 16.6f }) Put(road, "Wall_Brick_4m", new Vector3(-3.7f, 0f, z), Quaternion.Euler(0f, -90f, 0f), Vector3.one);
            Put(road, "Wall_End", new Vector3(-3.8f, 0f, 18.7f), Quaternion.identity, Vector3.one);
            // Across the street.
            string[] fronts = { "Wall_Plain_4m", "Facade_Shutter_4m", "Wall_Detail_4m", "Facade_Shutter_4m", "Wall_Plain_4m", "Facade_House_4m", "Facade_Shutter_4m", "Wall_Plain_4m", "Wall_Detail_4m" };
            for (int i = 0; i < fronts.Length; i++)
            {
                Quaternion south = Quaternion.Euler(0f, 180f, 0f);
                var foot = new Vector3(-22f + i * 4f, 0f, far);
                Put(road, fronts[i], foot, south, Vector3.one);
                GameObject storey = Put(road, "Upper_Window_4m", foot + Vector3.up * 4f, south, Vector3.one);
                // Not everybody has left.
                if (i == 1 || i == 4) EnvLevelArt.Swap(storey, "GlassDark", i == 1 ? EnvMaterials.WindowWarm : EnvMaterials.WindowCold);
                Put(road, "Upper_Parapet_4m", foot + Vector3.up * 7.2f, south, Vector3.one);
            }
        }

        private static Transform BuildCoach(Transform coach, out Transform[] lenses, out GameObject brakeLamps, out Light headlight, out Light brakeLight)
        {
            Transform body = Child(coach, "Body");
            // The nose of the mesh points along its x.
            GameObject bus = Put(body, "Bus_Coach", Vector3.zero, Quaternion.Euler(0f, -90f, 0f), Vector3.one);
            EnvLevelArt.Swap(bus, "MetalBlue", Body);
            EnvLevelArt.Swap(bus, "GlassDark", Glass);
            CoachWindows.Add(body);

            Quaternion down = Quaternion.Euler(Slope, 0f, 0f);
            lenses = Array.ConvertAll(new[] { -0.92f, 0.92f }, x =>
            {
                Transform lens = Child(body, "Headlamp");
                lens.localPosition = new Vector3(x, 0.82f, RescueBusTrack.Nose + 0.03f);
                lens.localRotation = down;
                EnvLevelArt.Shape(lens, "Lens", PrimitiveType.Cube, lens.position, new Vector3(0.26f, 0.2f, 0.08f), "GlowWarm");
                return lens;
            });
            // One lamp for both: a second would cost as much again and look the same from three metres on.
            headlight = EnvLevelArt.Light(body, "Headlight", LightType.Spot, new Vector3(0f, 0.85f, RescueBusTrack.Nose + 0.18f), Quaternion.Euler(Slope, -Toe, 0f) * Vector3.forward, EnvLevelArt.Warm, 220f, 30f, Cone, live: true, shadows: true);
            brakeLight = EnvLevelArt.Light(body, "Brake Light", LightType.Point, new Vector3(0f, 1.1f, -RescueBusTrack.Tail - 0.6f), Vector3.forward, new Color32(0xFF, 0x30, 0x1C, 0xFF), 0f, 9f, live: true);
            foreach (Light light in new[] { headlight, brakeLight }) light.lightmapBakeType = LightmapBakeType.Realtime;
            Transform lamps = Child(body, "Brake Lamps");
            foreach (float x in new[] { -1f, 1f }) EnvLevelArt.Shape(lamps, "Lamp", PrimitiveType.Cube, new Vector3(x, 0.95f, -RescueBusTrack.Tail - 0.02f), new Vector3(0.24f, 0.32f, 0.08f), EnvMaterials.LampShut);
            brakeLamps = lamps.gameObject;
            return body;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static GameObject Put(Transform parent, string piece, Vector3 position, Quaternion turn, Vector3 scale)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(EnvKit.Prefab(piece), parent);
            instance.name = piece;
            instance.transform.localPosition = position;
            instance.transform.localRotation = turn;
            instance.transform.localScale = scale;
            return instance;
        }

        private static Mesh Floor(float x0, float x1, float z0, float z1)
        {
            float tile = EnvKit.MetresPerTile("AsphaltWet");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Ground);
            bool made = mesh == null;
            if (made) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "MS_RescueRoad";
            mesh.vertices = new[] { new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0) };
            mesh.uv = Array.ConvertAll(mesh.vertices, p => new Vector2(p.x, p.z) / tile);
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            BuildPaths.EnsureFolder(BuildPaths.Meshes);
            if (made) AssetDatabase.CreateAsset(mesh, Ground);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
