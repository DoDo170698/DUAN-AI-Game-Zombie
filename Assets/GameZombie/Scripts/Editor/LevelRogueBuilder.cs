using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GameZombie.Editor
{
    /// <summary>
    /// Adds to a level what a match may choose from: three groups of obstacles, more places for items, lockers beside the gates,
    /// shop mannequins, the rounds of the guard and the rings of the last fight. LevelRogueParts says what stands where. All of
    /// it hangs under one root, "Rogue". No static box, no lightmap and no input of EnvBake changes; probes light it all.
    /// </summary>
    public static class LevelRogueBuilder
    {
        internal const string RootName = "Rogue", MannequinFolder = ZombieAssetImport.Bodies + "/Special_Mannequin";
        private const string Art = EnvKit.Folder + "/Rogue", MannequinMaterial = "M_Env_Mannequin";
        internal const int GroupCount = 3;

        private static readonly Vector3 LockerSize = new Vector3(0.82f, 1.84f, 0.44f);
        private const float LockerFront = 0.21f, LockerHinge = 0.387f;

        // The last fight, on the square of the bus station. A ring is turned so that its switch stands where Switch says.
        internal const float RingRadius = 5f, SwitchDistance = 6.5f;

        public static void Build()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != BuildPaths.LevelScene) scene = EditorSceneManager.OpenScene(BuildPaths.LevelScene);
            var level = UnityEngine.Object.FindAnyObjectByType<LevelDefinition>();
            if (scene.GetRootGameObjects().Any(o => o.name == RootName)) throw new InvalidOperationException("Level_M1 already has its roguelite part. Run LevelBuilder.Build first.");
            // The back of a locker stands against the wall beside its gate, on the far side of it.
            var parts = new[] { (LevelRogueParts.P01, Vector3.zero), (LevelRogueParts.P02, Vector3.zero), (LevelRogueParts.P03, Vector3.zero) };
            GameObject root = Add(level, parts, new[] { (0, new Vector3(30.35f, 0f, 60.4f)), (1, new Vector3(39.02f, 0f, 118.4f)) });

            var problems = new List<string>(LevelRogueCheck.Overlaps(root.transform));
            for (int group = -1; group < GroupCount; group++) problems.AddRange(LevelRogueCheck.Problems(level, group).Concat(LevelRogueCheck.Arena(level, group)));
            // LevelRogueTests fails on the same list; a build goes on, so that there is something to look at.
            foreach (string problem in problems) Debug.LogError("Rogue problem " + problem);
            SceneKit.Save(scene, BuildPaths.LevelScene);
        }

        /// <summary>Puts the parts of all pieces of the open scene together. Everything is off until a match switches it on.</summary>
        internal static GameObject Add(LevelDefinition level, (LevelRogueParts Part, Vector3 Shift)[] parts, (int Gate, Vector3 Spot)[] lockers)
        {
            var root = new GameObject(RootName);
            level.ObstacleGroups = Enumerable.Range(0, GroupCount).Select(i => BuildGroup(root.transform, i, parts)).ToArray();
            level.MannequinSpots = parts.SelectMany(p => p.Part.Mannequins.Select(spot => { spot.Position += p.Shift; return spot; })).ToArray();
            level.GuardPaths = parts.SelectMany(p => p.Part.Rounds.Select(way => new GuardPath { A = way.A + p.Shift, B = way.B + p.Shift, C = way.C + p.Shift })).ToArray();
            GameObject[] statues = BuildMannequins(Child(root.transform, "Mannequins"), level);
            CabinetView[] cabinets = BuildLockers(Child(root.transform, "Lockers"), level, lockers);
            foreach ((LevelRogueParts part, Vector3 shift) in parts) AddPickups(level, part.Pickups, shift);
            Transform arena = null;
            foreach ((LevelRogueParts part, Vector3 shift) in parts)
                if (part.Rings.Length > 0) arena = BuildArena(Child(root.transform, "Arena"), level, part, shift);
            GameObject[] drops = BuildDrops(Child(root.transform, "Drops"));
            GameObject[] guns = BuildGuns(Child(root.transform, "Guns"));

            var view = root.AddComponent<LevelLayoutView>();
            BuildPaths.Assign(view, "_runner", UnityEngine.Object.FindAnyObjectByType<MatchRunner>());
            BuildPaths.Assign(view, "_statues", statues);
            BuildPaths.Assign(view, "_cabinets", cabinets);
            BuildPaths.Assign(view, "_drops", drops);
            BuildPaths.Assign(view, "_guns", guns);
            if (arena != null) BuildPaths.Assign(view, "_arena", arena.gameObject);
            EditorUtility.SetDirty(level);
            return root;
        }

        // --- obstacles

        private static GameObject BuildGroup(Transform root, int index, (LevelRogueParts Part, Vector3 Shift)[] parts)
        {
            Transform group = Child(root, "Obstacles_" + index);
            foreach ((LevelRogueParts part, Vector3 shift) in parts)
                foreach (LevelRogueParts.Item item in part.Groups[index]) BuildObstacle(group, item, shift);
            group.gameObject.SetActive(false);
            return group.gameObject;
        }

        internal static void BuildObstacle(Transform group, LevelRogueParts.Item item, Vector3 place)
        {
            EnvKit.Piece piece = EnvKit.Get(item.Piece);
            Quaternion roll = Quaternion.Euler(item.Roll, 0f, 0f);
            Bounds bounds = Turned(piece, roll);
            var host = new GameObject(item.Piece) { layer = GameLayers.World };
            host.transform.SetParent(group, false);
            host.transform.SetPositionAndRotation(new Vector3(item.X, 0f, item.Z) + place, Quaternion.Euler(0f, item.Yaw, 0f));

            // A rolled piece is put back over its place; an upright one keeps its pivot.
            Vector3 shift = item.Roll == 0f ? Vector3.zero : new Vector3(0f, -bounds.min.y, -bounds.center.z);
            GameObject art = KitArt(host.transform, item.Piece);
            art.transform.SetLocalPositionAndRotation(shift, roll);
            // The box below is made from the corners of the piece, and those are lower than anything of it. Only the picture comes down.
            if (item.Roll != 0f) StageTidy.Settle(art.transform);
            if (bounds.size.y < 0.35f) return;

            Vector3 center = bounds.center + shift, size = bounds.size;
            // Handles, mirrors and corners stick out of what really stops a body.
            size.x = Mathf.Max(0.3f, size.x - 0.06f);
            size.z = Mathf.Max(0.25f, size.z - 0.06f);
            float top = center.y + size.y * 0.5f;
            size.y = top;
            center.y = top * 0.5f;
            Solid(host, center, size);
        }

        internal static void Solid(GameObject host, Vector3 center, Vector3 size)
        {
            var box = host.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            var obstacle = host.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = center;
            obstacle.size = size;
            obstacle.carving = true;
            // It never moves, so the hole is there with the next update of the NavMesh.
            obstacle.carveOnlyStationary = false;
        }

        private static Bounds Turned(EnvKit.Piece piece, Quaternion turn)
        {
            var bounds = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = turn * new Vector3((i & 1) == 0 ? piece.min[0] : piece.max[0], (i & 2) == 0 ? piece.min[1] : piece.max[1], (i & 4) == 0 ? piece.min[2] : piece.max[2]);
                if (i == 0) bounds = new Bounds(corner, Vector3.zero);
                else bounds.Encapsulate(corner);
            }
            return bounds;
        }

        /// <summary>A piece of the kit that can be switched on and off: nothing static, light from the probes.</summary>
        internal static GameObject KitArt(Transform parent, string piece)
        {
            var art = (GameObject)PrefabUtility.InstantiatePrefab(EnvKit.Prefab(piece), parent);
            art.name = "Art";
            Dynamic(art);
            return art;
        }

        private static void Dynamic(GameObject art)
        {
            foreach (Transform part in art.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
            foreach (MeshRenderer renderer in art.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.receiveGI = ReceiveGI.LightProbes;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            }
        }

        // --- mannequins

        private static GameObject[] BuildMannequins(Transform parent, LevelDefinition level)
        {
            Material material = BuildMannequinMaterial();
            return level.MannequinSpots.Select((spot, i) =>
            {
                var statue = new GameObject("Mannequin " + i) { layer = GameLayers.World };
                statue.transform.SetParent(parent, false);
                statue.transform.SetPositionAndRotation(spot.Position, Quaternion.Euler(0f, spot.Yaw, 0f));
                MeshRenderer[] levels = BuildPaths.Load<GameObject>(Art + "/MS_Env_Mannequin_" + (char)('A' + spot.Pose) + ".fbx")
                    .GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal).ToArray();
                LOD[] lods = levels.Select((source, lod) =>
                {
                    var host = new GameObject("LOD" + lod) { layer = GameLayers.World };
                    host.transform.SetParent(statue.transform, false);
                    host.transform.SetLocalPositionAndRotation(source.transform.localPosition, source.transform.localRotation);
                    host.transform.localScale = source.transform.localScale;
                    host.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                    var renderer = host.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    return new LOD(lod == 0 && levels.Length > 1 ? 0.22f : 0.008f, new Renderer[] { renderer });
                }).ToArray();
                Dynamic(statue);
                var group = statue.AddComponent<LODGroup>();
                group.SetLODs(lods);
                group.RecalculateBounds();

                var body = statue.AddComponent<CapsuleCollider>();
                body.center = new Vector3(0f, 0.87f, 0f);
                body.height = 1.74f;
                body.radius = 0.24f;
                var obstacle = statue.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Capsule;
                obstacle.center = body.center;
                obstacle.height = body.height;
                obstacle.radius = body.radius;
                obstacle.carving = true;
                obstacle.carveOnlyStationary = false;
                statue.SetActive(false);
                return statue;
            }).ToArray();
        }

        /// <summary>
        /// The textures of the living one. Its own shader reads bones from the horde's buffers and cannot draw a still mesh,
        /// so this is URP Lit with the same inputs; that shader takes no metal from the map, but nearly nothing here has any.
        /// </summary>
        private static Material BuildMannequinMaterial()
        {
            Material material = EnvKit.LoadOrCreate(MannequinMaterial, "Universal Render Pipeline/Lit");
            Texture2D Map(string kind) => BuildPaths.Load<Texture2D>(MannequinFolder + "/T_Special_Mannequin_" + kind + ".png");
            Fill(material, Map("BC"), Map("N"), Map("MOS"));
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.4f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.SetOverrideTag("RenderType", "TransparentCutout");
            return material;
        }

        private static void Fill(Material material, Texture2D color, Texture2D normal, Texture2D mask)
        {
            material.enableInstancing = true;
            material.SetTexture("_BaseMap", color);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", normal);
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_OcclusionStrength", 1f);
            foreach (string keyword in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_OCCLUSIONMAP" }) material.EnableKeyword(keyword);
        }

        // --- lockers

        private static CabinetView[] BuildLockers(Transform parent, LevelDefinition level, (int Gate, Vector3 Spot)[] lockers)
        {
            Material paint = EnvKit.LoadOrCreate("M_Env_RogueLocker", "Universal Render Pipeline/Lit");
            Texture2D Map(string kind) => BuildPaths.Load<Texture2D>(Art + "/T_Env_RogueLocker_" + kind + ".png");
            Fill(paint, Map("BC"), Map("N"), Map("MOS"));

            // Where a hand goes: in front of the doors, at the height of the handles.
            level.Cabinets = lockers.Select((l, id) => new CabinetDef { Id = id, GateId = l.Gate, Position = l.Spot + new Vector3(0f, 1f, LockerFront + 0.25f) }).ToArray();
            return lockers.Select((l, id) =>
            {
                var locker = new GameObject("Locker " + (id + 1)) { layer = GameLayers.World };
                locker.transform.SetParent(parent, false);
                locker.transform.position = l.Spot;
                Solid(locker, new Vector3(0f, LockerSize.y * 0.5f, 0f), LockerSize);
                Part(locker.transform, "Body", Vector3.zero);
                // Front is +Z, so the left hand of whoever stands before it points to +X.
                Transform left = Part(locker.transform, "DoorL", new Vector3(LockerHinge, 0f, LockerFront)), right = Part(locker.transform, "DoorR", new Vector3(-LockerHinge, 0f, LockerFront));
                Transform lamp = Part(locker.transform, "Lamp", Vector3.zero);
                var renderer = lamp.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;

                var light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(locker.transform, false);
                light.type = LightType.Point;
                light.range = 2.6f;
                light.shadows = LightShadows.None;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.enabled = false;

                var view = locker.AddComponent<CabinetView>();
                BuildPaths.Assign(view, "_leftDoor", left);
                BuildPaths.Assign(view, "_rightDoor", right);
                BuildPaths.Assign(view, "_lamp", renderer);
                BuildPaths.Assign(view, "_lampOff", renderer.sharedMaterial);
                BuildPaths.Assign(view, "_lampOn", EnvKit.Material(EnvMaterials.LampOpen));
                BuildPaths.Assign(view, "_light", light);
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_waitingLight").vector3Value = new Vector3(0f, 1.9f, 0.7f);
                serialized.FindProperty("_openLight").vector3Value = new Vector3(0f, 1.5f, 0.3f);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                locker.SetActive(false);
                return view;
            }).ToArray();
        }

        private static Transform Part(Transform locker, string name, Vector3 position)
        {
            var source = BuildPaths.Load<GameObject>(Art + "/MS_Env_RogueLocker_" + name + ".fbx").GetComponentInChildren<MeshRenderer>(true);
            var part = new GameObject(name) { layer = GameLayers.World };
            part.transform.SetParent(locker, false);
            part.transform.localPosition = position;
            part.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials.Select(m => EnvKit.Material(m.name.Substring("M_Env_".Length))).ToArray();
            Dynamic(part);
            return part.transform;
        }

        // --- the last fight

        /// <summary>
        /// Arena/Ring 1..3, each with Frame (never changes), Glass (every bulb and the lamp of the switch; its material says the
        /// state), Lever (turns about its own X: 0 is on, <see cref="LeverOff"/> is off), Switch (what stops a body), Floor
        /// (centre, on the ground, for the decal) and Above (centre, at the height of the bulbs, for a light).
        /// </summary>
        private static Transform BuildArena(Transform parent, LevelDefinition level, LevelRogueParts part, Vector3 shift)
        {
            Material paint = EnvKit.LoadOrCreate("M_Env_BossRing", "Universal Render Pipeline/Lit");
            Texture2D Map(string kind) => BuildPaths.Load<Texture2D>(Art + "/T_Env_BossRing_" + kind + ".png");
            Fill(paint, Map("BC"), Map("N"), Map("MOS"));

            level.Circles = new CircleDef[part.Rings.Length];
            for (int id = 0; id < part.Rings.Length; id++)
            {
                (float x, float z, float switchX, float switchZ) = part.Rings[id];
                Vector3 center = new Vector3(x, 0f, z) + shift;
                Vector3 outward = (new Vector3(switchX, 0f, switchZ) + shift - center).normalized;
                Transform ring = Child(parent, "Ring " + (id + 1));
                ring.SetPositionAndRotation(center, Quaternion.LookRotation(outward));

                Transform frame = RingPart(ring, "Frame", paint, 0.16f), glass = RingPart(ring, "Glass", paint, 0.16f), lever = RingPart(ring, "Lever", paint, 0f);
                foreach (MeshRenderer bulb in glass.GetComponentsInChildren<MeshRenderer>()) bulb.shadowCastingMode = ShadowCastingMode.Off;
                lever.SetLocalPositionAndRotation(new Vector3(0f, 1.13f, SwitchDistance + 0.135f), Quaternion.Euler(LeverOff, 0f, 0f));
                Child(ring, "Floor");
                Child(ring, "Above").localPosition = new Vector3(0f, 2.8f, 0f);

                Transform post = Child(ring, "Switch");
                post.gameObject.layer = GameLayers.World;
                post.localPosition = new Vector3(0f, 0f, SwitchDistance);
                Solid(post.gameObject, new Vector3(0f, 0.8f, 0f), new Vector3(0.5f, 1.6f, 0.4f));
                level.Circles[id] = new CircleDef { Id = id, Center = center, SwitchPosition = center + outward * (SwitchDistance + 0.25f) + Vector3.up * 1.2f };
            }
            level.BossSpawn = part.BossDoor + shift;
            parent.gameObject.SetActive(false);
            return parent;
        }

        internal const float LeverOff = 115f;

        private static Transform RingPart(Transform ring, string name, Material material, float firstLevel)
        {
            Transform part = Child(ring, name);
            MeshRenderer[] levels = BuildPaths.Load<GameObject>(Art + "/MS_Env_BossRing_" + name + ".fbx").GetComponentsInChildren<MeshRenderer>(true).OrderBy(r => r.name, StringComparer.Ordinal).ToArray();
            var lods = new List<LOD>();
            for (int i = 0; i < levels.Length; i++)
            {
                Transform host = levels.Length == 1 ? part : Child(part, "LOD" + i);
                host.gameObject.AddComponent<MeshFilter>().sharedMesh = levels[i].GetComponent<MeshFilter>().sharedMesh;
                var renderer = host.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                lods.Add(new LOD(i < levels.Length - 1 ? firstLevel * 2f : 0.02f, new Renderer[] { renderer }));
            }
            Dynamic(part.gameObject);
            if (levels.Length == 1) return part;
            var group = part.gameObject.AddComponent<LODGroup>();
            group.SetLODs(lods.ToArray());
            group.RecalculateBounds();
            return part;
        }

        // --- things to pick up

        private static void AddPickups(LevelDefinition level, (PickupKind Kind, (string Piece, float X, float Z)[] On)[] more, Vector3 shift)
        {
            var objects = UnityEngine.Object.FindAnyObjectByType<LevelObjectsView>();
            var serialized = new SerializedObject(objects);
            SerializedProperty shown = serialized.FindProperty("_pickups");
            var all = new List<PickupState>(level.Pickups);
            var visuals = Enumerable.Range(0, shown.arraySize).Select(i => shown.GetArrayElementAtIndex(i).objectReferenceValue).ToList();
            foreach ((PickupKind kind, (string Piece, float X, float Z)[] on) in more)
            {
                int id = all.Count;
                float yaw = id * 137 % 60 - 30;
                Vector3 position = default;
                if (!on.Any(o => TryRest(o.Piece, new Vector3(o.X, 0f, o.Z) + shift, yaw, kind, out position)))
                {
                    Debug.LogError("Rogue problem: no flat place for " + kind + " " + id + ", size " + BoundsOf(PrefabBuilder.AmmoBox).size);
                    position = new Vector3(on[0].X, 0f, on[0].Z) + shift;
                }
                all.Add(new PickupState { Id = id, Kind = kind, Available = true, Position = position });
                GameObject visual = Pickup(objects.transform, kind == PickupKind.Medkit ? PrefabBuilder.Medkit : PrefabBuilder.AmmoBox, kind + " " + id);
                visual.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                visuals.Add(visual);
            }
            level.Pickups = all.ToArray();
            BuildPaths.Assign(objects, "_pickups", visuals.ToArray());
        }

        internal static GameObject Pickup(Transform parent, string prefab, string name)
        {
            var pickup = (GameObject)PrefabUtility.InstantiatePrefab(BuildPaths.Load<GameObject>(prefab), parent);
            pickup.name = name;
            pickup.SetActive(false);
            return pickup;
        }

        private static GameObject[] BuildDrops(Transform parent) => Enumerable.Range(0, LevelData.DropSlots).Select(i =>
        {
            GameObject drop = Pickup(parent, PrefabBuilder.AmmoBox, "Drop " + i);
            // Half a box, and a look at it says so.
            drop.transform.localScale = Vector3.one * 0.72f;
            return drop;
        }).ToArray();

        /// <summary>For each place one of every gun: whoever takes one leaves his own there.</summary>
        private static GameObject[] BuildGuns(Transform parent) => Enumerable.Range(0, LevelLayoutView.GunPlaces * ConfigValidator.WeaponCount).Select(i =>
        {
            var weapon = (WeaponId)(i % ConfigValidator.WeaponCount);
            GameObject gun = WeaponArtBuilder.BuildLyingGun(weapon, parent) ?? new GameObject("Weapon_" + weapon + " (no model)");
            gun.transform.SetParent(parent, false);
            gun.SetActive(false);
            return gun;
        }).ToArray();

        private static bool TryRest(string piece, Vector3 near, float yaw, PickupKind kind, out Vector3 best)
        {
            best = default;
            Transform art = SceneManager.GetActiveScene().GetRootGameObjects().Where(o => o.name != RootName)
                .SelectMany(o => o.GetComponentsInChildren<LODGroup>(true).Select(g => g.transform)).Where(t => t.name.StartsWith(piece, StringComparison.Ordinal))
                .OrderBy(t => Flat(t.position - near).magnitude).FirstOrDefault();
            if (art == null || Flat(art.position - near).magnitude > 1f) throw new InvalidOperationException("No " + piece + " near " + near);
            var filter = art.GetComponentInChildren<MeshFilter>();
            var probe = new GameObject("Probe").AddComponent<MeshCollider>();
            probe.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
            probe.transform.localScale = filter.transform.lossyScale;
            probe.sharedMesh = filter.sharedMesh;
            Physics.SyncTransforms();
            try
            {
                Bounds bounds = probe.bounds;
                Bounds box = BoundsOf(kind == PickupKind.Medkit ? PrefabBuilder.Medkit : PrefabBuilder.AmmoBox);
                float bestScore = float.MaxValue;
                var heights = new float[25];
                for (float x = bounds.min.x; x <= bounds.max.x; x += 0.04f)
                for (float z = bounds.min.z; z <= bounds.max.z; z += 0.04f)
                {
                    float high = 0f;
                    for (int i = 0; i < heights.Length; i++)
                    {
                        // The rim of the picture is lid and handle; what stands on the table is a little smaller.
                        Vector3 foot = Quaternion.Euler(0f, yaw, 0f) * new Vector3(Mathf.Lerp(box.min.x, box.max.x, 0.1f + i % 5 * 0.2f), 0f, Mathf.Lerp(box.min.z, box.max.z, 0.1f + i / 5 * 0.2f));
                        var ray = new Ray(new Vector3(x + foot.x, bounds.max.y + 0.5f, z + foot.z), Vector3.down);
                        heights[i] = probe.Raycast(ray, out RaycastHit hit, 5f) ? hit.point.y : 0f;
                        high = Mathf.Max(high, heights[i]);
                    }
                    // Slats and folds leave holes, but every quarter has to bear.
                    int held = heights.Count(h => high - h < 0.04f);
                    bool bears = new[] { 6, 8, 16, 18 }.All(i => high - heights[i] < 0.04f);
                    if (high < 0.3f || high > 1.45f || !bears || held < 15) continue;
                    // Best support first; among equals the middle of the table, away from the edge.
                    float score = (25 - held) * 0.04f + Flat(new Vector3(x, 0f, z) - bounds.center).magnitude * 0.2f;
                    if (score >= bestScore) continue;
                    bestScore = score;
                    best = new Vector3(x, high, z);
                }
                return bestScore < float.MaxValue;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe.gameObject);
            }
        }

        private static Bounds BoundsOf(string prefab)
        {
            Renderer[] renderers = BuildPaths.Load<GameObject>(prefab).GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        internal static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
