using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Editor
{
    /// <summary>
    /// Thickens the streets when everything else stands: cables overhead, things along the walls, dirt on the ground, life in the rooms and
    /// behind the windows. Pictures only. Nothing here has a collider or takes part in the baked light, and it hangs under the level, not
    /// under the kept environment, so neither the way-finding nor the light of a scene has to be made again.
    /// GZ_DRESS=overhead,walls,ground,rooms,far or none switches the parts.
    /// </summary>
    internal static class LevelDress
    {
        internal static DressPart Parts = Read(Environment.GetEnvironmentVariable("GZ_DRESS"));

        private static DressPart Read(string words)
        {
            if (string.IsNullOrWhiteSpace(words)) return DressPart.All;
            DressPart parts = DressPart.None;
            foreach (string word in words.Split(','))
                parts |= Enum.TryParse(word.Trim(), true, out DressPart part) ? part : throw new InvalidOperationException("GZ_DRESS knows no part " + word);
            return parts;
        }

        /// <summary>The places of everything. Only arithmetic: the pictures outside the Editor come from the same call.</summary>
        internal static DressSheet Plan(DressSite site, string stage, DressPart parts, Action<DressPart, Exception> failed)
        {
            var sheet = new DressSheet();
            void Do(DressPart part, Action<DressSite, string, DressSheet> run)
            {
                if ((parts & part) == 0) return;
                try { run(site, stage, sheet); }
                catch (Exception problem) { failed(part, problem); }
            }
            Do(DressPart.Overhead, LevelDressWires.Run);
            Do(DressPart.Walls, LevelDressWalls.Run);
            Do(DressPart.Rooms, LevelDressWalls.Inside);
            // After the walls: the water runs from the pipes that hang there.
            Do(DressPart.Ground, LevelDressGround.Run);
            Do(DressPart.Far, LevelDressFar.Run);
            return sheet;
        }

        internal static void Add(Transform level, LevelPlan plan, Transform rogue, string path)
        {
            if (Parts == DressPart.None) return;
            // A street without its cables is still a street: a mistake here must not stop a build.
            try { Build(level, plan, rogue, System.IO.Path.GetFileNameWithoutExtension(path)); }
            catch (Exception problem) { Debug.LogError("LevelDress failed on " + path + ": " + problem); }
        }

        private static void Build(Transform level, LevelPlan plan, Transform rogue, string stage)
        {
            DressRelief.Read = Finest;
            LevelDressWalls.Size = name =>
            {
                EnvKit.Piece piece = EnvKit.Get(name);
                return (new Vector3(piece.min[0], piece.min[1], piece.min[2]), new Vector3(piece.max[0], piece.max[1], piece.max[2]));
            };
            var site = new DressSite(plan, Taken(level, rogue), Keep(level.GetComponent<LevelDefinition>(), plan));
            Pools(level, site.Pools);
            Vector3 rescue = level.GetComponent<LevelDefinition>().RescueZoneCenter;
            site.Gate(rescue.x + RescueBusTrack.GateWest, rescue.x + RescueBusTrack.GateEast, rescue.z + RescueBusTrack.Wall);
            // The team waits at this corner.
            if (stage == "Stage_P04_P02") site.Keep.Add((new Vector3(-5f, 0f, 27.8f), 0.6f));
            DressSheet sheet = Plan(site, stage, Parts, (part, problem) => Debug.LogError($"LevelDress {stage} {part}: {problem}"));
            Transform root = LevelBuilder.Child(level, "Dress");
            string asset = EnvKit.Generated + "/" + stage + "_Dress.asset";
            BuildPaths.EnsureFolder(EnvKit.Generated);
            AssetDatabase.DeleteAsset(asset);
            int triangles = 0;
            // Still water is a mirror, a little stronger than in nature: the night has little light to show in it. Old pools and new ones alike.
            foreach (string water in new[] { EnvMaterials.Puddle, EnvMaterials.PuddleFloor }) EnvKit.Material(water).SetColor("_BaseColor", Color.white);
            var looks = new Dictionary<string, Material>();
            foreach (string name in sheet.Meshes.Keys.Select(key => key.Material).Distinct())
            {
                // Without its pictures a material is missing; the rest of the street need not be.
                try { looks[name] = Look(name); }
                catch (Exception problem) { Debug.LogError($"LevelDress {stage} has no material {name}: {problem.Message}"); }
            }
            foreach (var pair in sheet.Meshes.Where(p => p.Value.Triangles.Count > 0 && looks.ContainsKey(p.Key.Material)).OrderBy(p => p.Key.Part).ThenBy(p => p.Key.Material, StringComparer.Ordinal).ThenBy(p => p.Key.Reach).ThenBy(p => p.Key.X).ThenBy(p => p.Key.Z))
            {
                // StreetLife knows water by this first word, and lays the mirror over it.
                string water = pair.Key.Material.StartsWith(EnvMaterials.Puddle, StringComparison.Ordinal) ? "Puddles " : "";
                string name = $"{water}Dress {pair.Key.Part} {pair.Key.Material} {pair.Key.Reach} {pair.Key.X} {pair.Key.Z}";
                Mesh mesh = Store(pair.Value, name, asset);
                triangles += pair.Value.Triangles.Count / 3;
                Show(root, name, mesh, looks[pair.Key.Material], pair.Key.Reach);
            }
            foreach (DressPiece piece in sheet.Pieces) Place(root, piece, asset);
            AssetDatabase.SaveAssets();
            Debug.Log($"LevelDress {stage}: {sheet.Meshes.Count} meshes, {triangles} triangles, {sheet.Pieces.Count} pieces of the kit");
        }

        /// <summary>The materials of the kit, and two of its own with the same keywords as those that the kit has: no new shader variant.</summary>
        private static Material Look(string name)
        {
            if (name == "DressGround")
            {
                EnvKit.Water(name, name);
                // Before every pool, old or new: two blended skins in one queue change places when the camera moves.
                EnvKit.Material(name).renderQueue--;
            }
            else if (name == "DressPaper") EnvKit.Cutout(name, name);
            else if (name == "DressWindow")
            {
                Material glow = EnvKit.Material("StreetGlow"), panes = EnvKit.LoadOrCreate("M_Env_" + name, glow.shader.name);
                panes.CopyPropertiesFromMaterial(glow);
                var rooms = BuildPaths.Load<Texture2D>(EnvKit.Surfaces + "T_Env_DressWindow_BC.png");
                panes.SetTexture("_BaseMap", rooms);
                panes.SetTexture("_EmissionMap", rooms);
                panes.SetColor("_BaseColor", Color.white * 0.25f);
                panes.SetColor("_EmissionColor", Color.white * 1.25f);
                // Without a flag that says so, the shader switches the glow off again when the file is read.
                panes.EnableKeyword("_EMISSION");
                panes.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                panes.enableInstancing = true;
                // Neutral ones: the relief of the shop signs has no business here.
                var mask = BuildPaths.Load<Texture2D>(EnvKit.Surfaces + "T_Env_DressPaper_MOS.png");
                panes.SetTexture("_BumpMap", BuildPaths.Load<Texture2D>(EnvKit.Surfaces + "T_Env_DressPaper_N.png"));
                panes.SetTexture("_MetallicGlossMap", mask);
                panes.SetTexture("_OcclusionMap", mask);
            }
            return EnvKit.Material(name);
        }

        private static Mesh Store(DressMesh shape, string name, string asset)
        {
            var mesh = new Mesh { name = name, indexFormat = shape.Points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(shape.Points);
            mesh.SetNormals(shape.Normals);
            mesh.SetUVs(0, shape.Uvs);
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            Keep(mesh, asset);
            return mesh;
        }

        private static void Show(Transform parent, string name, Mesh mesh, Material material, DressReach reach)
        {
            var host = new GameObject(name);
            host.transform.SetParent(parent, false);
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            Quiet(host);
            if (reach == DressReach.Always) return;
            var group = host.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.5f, new Renderer[] { renderer }) });
            group.RecalculateBounds();
            Hide(group, reach == DressReach.Small ? 32f : 60f);
        }

        /// <summary>Lit by the probes, no shadow, no part in the light map.</summary>
        private static void Quiet(GameObject host)
        {
            foreach (Transform part in host.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(part.gameObject, 0);
            foreach (MeshRenderer renderer in host.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.receiveGI = ReceiveGI.LightProbes;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Lets a group vanish at this distance on the level High, with a cross-fade.</summary>
        private static void Hide(LODGroup group, float metres)
        {
            const float lodBias = 2f, halfView = 0.577f;
            LOD[] levels = group.GetLODs();
            float size = group.size * Mathf.Abs(group.transform.lossyScale.x);
            levels[levels.Length - 1].screenRelativeTransitionHeight = Mathf.Clamp(size * lodBias / (2f * metres * halfView), 0.0005f, 0.95f);
            // The coarser levels keep their order below the finer ones.
            for (int i = levels.Length - 2; i >= 0; i--)
                levels[i].screenRelativeTransitionHeight = Mathf.Max(levels[i].screenRelativeTransitionHeight, levels[i + 1].screenRelativeTransitionHeight + 0.01f);
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
            group.SetLODs(levels);
        }

        private static void Place(Transform root, DressPiece piece, string asset)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(EnvKit.Prefab(piece.Piece), root);
            instance.name = piece.Piece;
            instance.transform.SetPositionAndRotation(piece.Position, Quaternion.Euler(0f, piece.Yaw, 0f) * Quaternion.Euler(piece.Lean, 0f, piece.Roll));
            instance.transform.localScale = piece.Scale;
            if (piece.HalfDepth > 0f)
                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
                    filter.sharedMesh = Flat(filter.sharedMesh, instance.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix, piece.HalfDepth, asset);
            Quiet(instance);
            if (Shades.TryGetValue(piece.Piece, out float shade))
                foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true)) renderer.sharedMaterials = renderer.sharedMaterials.Select(look => Dusty(look, shade, piece.Piece == "Gutter_2m" && look.name == "M_Env_Swatch")).ToArray();
            foreach (Collider solid in instance.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(solid);
        }

        /// <summary>What has stood in the street for weeks is not as bright as the same thing in the shop.</summary>
        internal static readonly Dictionary<string, float> Shades = new Dictionary<string, float>
        {
            ["Motorbike_Street"] = 0.62f, ["St_Motorbike_Blue"] = 0.66f, ["St_Motorbike_Black"] = 0.8f, ["St_Motorbike_White"] = 0.55f, ["St_Bicycle"] = 0.7f, ["Foam_Box"] = 0.72f, ["Stool_Red"] = 0.8f, ["Stool_Blue"] = 0.8f, ["Stool_Green"] = 0.8f, ["Gutter_2m"] = 0.76f
        };

        /// <summary>The same material under a coat of dust: darker, browner, less shine. The one of the kit stays as it is.</summary>
        private static Material Dusty(Material look, float shade, bool iron)
        {
            if (look == null || look.IsKeywordEnabled("_EMISSION")) return look;
            string name = $"{look.name}_{(iron ? "Iron" : "Dust")}{Mathf.RoundToInt(shade * 100f)}";
            if (s_Dusty.TryGetValue(name, out Material done) && done != null) return done;
            Material dusty = EnvKit.LoadOrCreate(name, look.shader.name);
            dusty.CopyPropertiesFromMaterial(look);
            // Rust that people walk on is brown, not red.
            dusty.SetColor("_BaseColor", look.GetColor("_BaseColor") * (iron ? new Color(shade * 0.72f, shade * 0.94f, shade, 1f) : new Color(shade, shade * 0.95f, shade * 0.87f, 1f)));
            dusty.SetFloat("_Smoothness", look.GetFloat("_Smoothness") * 0.6f);
            dusty.enableInstancing = true;
            return s_Dusty[name] = dusty;
        }

        private static readonly Dictionary<string, Material> s_Dusty = new Dictionary<string, Material>();

        /// <summary>Presses a thing flat from both sides: the middle stays as it is, handlebars, mirrors and pedals come in to half the depth asked for.</summary>
        internal static float Squeeze(float z, float widest, float half)
        {
            float core = half * 0.6f, far = Mathf.Abs(z);
            return far <= core || widest <= half ? z : Mathf.Sign(z) * (core + (far - core) * (half - core) / (widest - core));
        }

        /// <summary>The same mesh, pressed flat. One copy for the whole scene, however many stand there.</summary>
        private static Mesh Flat(Mesh mesh, Matrix4x4 toPiece, float half, string asset)
        {
            string name = "Dress " + mesh.name + " " + Mathf.RoundToInt(half * 200f);
            if (s_Flat.TryGetValue((asset, name), out Mesh done) && done != null) return done;
            using Mesh.MeshDataArray source = MeshUtility.AcquireReadOnlyMeshData(mesh);
            Mesh.MeshData data = source[0];
            int count = data.vertexCount;
            using var points = new NativeArray<Vector3>(count, Allocator.Temp);
            using var normals = new NativeArray<Vector3>(count, Allocator.Temp);
            using var tangents = new NativeArray<Vector4>(count, Allocator.Temp);
            using var uvs = new NativeArray<Vector2>(count, Allocator.Temp);
            data.GetVertices(points);
            data.GetNormals(normals);
            data.GetTangents(tangents);
            data.GetUVs(0, uvs);
            Matrix4x4 back = toPiece.inverse;
            Vector3[] places = points.Select(point => toPiece.MultiplyPoint3x4(point)).ToArray();
            float widest = places.Max(place => Mathf.Abs(place.z));
            var flat = new Mesh { name = name, indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            flat.SetVertices(places.Select(place => back.MultiplyPoint3x4(new Vector3(place.x, place.y, Squeeze(place.z, widest, half)))).ToArray());
            flat.SetNormals(normals.ToArray());
            flat.SetTangents(tangents.ToArray());
            flat.SetUVs(0, uvs.ToArray());
            flat.subMeshCount = data.subMeshCount;
            for (int i = 0; i < data.subMeshCount; i++)
            {
                using var part = new NativeArray<int>(data.GetSubMesh(i).indexCount, Allocator.Temp);
                data.GetIndices(part, i);
                flat.SetTriangles(part.ToArray(), i);
            }
            flat.RecalculateBounds();
            Keep(flat, asset);
            return s_Flat[(asset, name)] = flat;
        }

        private static readonly Dictionary<(string, string), Mesh> s_Flat = new Dictionary<(string, string), Mesh>();

        private static void Keep(Mesh mesh, string asset)
        {
            // Nothing reads these at run time: no second copy in the main memory of the player.
            var stored = new SerializedObject(mesh);
            if (stored.FindProperty("m_IsReadable") is SerializedProperty open) open.boolValue = false;
            stored.ApplyModifiedPropertiesWithoutUndo();
            if (AssetDatabase.LoadMainAssetAtPath(asset) == null) AssetDatabase.CreateAsset(mesh, asset);
            else AssetDatabase.AddObjectToAsset(mesh, asset);
        }

        // ---- What is there already ----

        private static List<DressTaken> Taken(Transform level, Transform rogue)
        {
            var found = new List<DressTaken>();
            Transform art = Array.Find(level.gameObject.scene.GetRootGameObjects(), root => root.name == EnvBake.ArtRoot).transform;
            foreach (Transform zone in art)
            foreach (Transform group in zone)
            foreach (Transform piece in group)
                if (PrefabUtility.IsAnyPrefabInstanceRoot(piece.gameObject)) Note(piece, group.name);
            // Words that the kit sprayed on a wall have no mesh. Their foot may stand behind a motorbike, the rest is to be read.
            foreach (DecalProjector words in art.GetComponentsInChildren<DecalProjector>(true).Where(decal => decal.name == "DecalStencil"))
            {
                Transform at = words.transform;
                Vector3 half = at.right * (words.size.x * 0.5f), centre = at.position;
                Vector3 min = Vector3.Min(centre - half, centre + half), max = Vector3.Max(centre - half, centre + half);
                (min.y, max.y) = (1.36f, centre.y + words.size.y * 0.5f);
                found.Add(new DressTaken { Piece = "Words", Kind = "Words", Min = min, Max = max, Origin = centre, Right = at.right, Up = at.up, Forward = -at.forward });
            }
            // What a match may put in the way, and the boxes of the level itself but its walls.
            foreach (BoxCollider box in rogue.GetComponentsInChildren<BoxCollider>(true)) Solid(box);
            foreach (Transform group in level.Find("Collision"))
                if (group.name != "Walls")
                    foreach (BoxCollider box in group.GetComponentsInChildren<BoxCollider>(true))
                        if (box.bounds.size.y > 0.2f) Solid(box);
            return found;

            void Note(Transform piece, string kind)
            {
                MeshRenderer[] shown = piece.GetComponentsInChildren<MeshRenderer>(true);
                if (shown.Length == 0) return;
                Bounds bounds = shown[0].bounds;
                foreach (MeshRenderer renderer in shown) bounds.Encapsulate(renderer.bounds);
                Matrix4x4 m = piece.localToWorldMatrix;
                found.Add(new DressTaken { Piece = piece.name, Kind = kind, Min = bounds.min, Max = bounds.max, Origin = piece.position, Right = m.GetColumn(0), Up = m.GetColumn(1), Forward = m.GetColumn(2),
                    Lit = kind != "Lamps" && Has("M_Env_Window"), Cold = Has("M_Env_" + EnvMaterials.WindowCold) });

                bool Has(string look) => shown.Any(renderer => renderer.sharedMaterials.Any(m => m != null && m.name.StartsWith(look, StringComparison.Ordinal)));
            }

            // Of a box that is switched off, bounds are empty: its corners tell.
            void Solid(BoxCollider box)
            {
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = box.transform.TransformPoint(box.center + Vector3.Scale(box.size, new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2 & 1) - 0.5f)));
                    min = Vector3.Min(min, corner);
                    max = Vector3.Max(max, corner);
                }
                if (max.y < 0.12f) return;
                Transform at = box.transform;
                found.Add(new DressTaken { Piece = at.name, Kind = "Solid", Min = min, Max = max, Origin = at.position, Right = at.right, Up = at.up, Forward = at.forward });
            }
        }

        /// <summary>The water of the kit: one square for every pool.</summary>
        private static void Pools(Transform level, List<(Vector3, float)> pools)
        {
            Transform art = Array.Find(level.gameObject.scene.GetRootGameObjects(), root => root.name == EnvBake.ArtRoot).transform;
            foreach (MeshFilter filter in art.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith("Puddles ", StringComparison.Ordinal) || filter.sharedMesh == null) continue;
                using Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
                using var points = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
                data[0].GetVertices(points);
                for (int i = 0; i + 3 < points.Length; i += 4) pools.Add((filter.transform.TransformPoint((points[i] + points[i + 2]) * 0.5f), Vector3.Distance(points[i], points[i + 1]) * 0.5f));
            }
        }

        private static List<(Vector3, float)> Keep(LevelDefinition level, LevelPlan plan)
        {
            var spots = new List<(Vector3, float)>();
            foreach (PickupState pickup in level.Pickups.Concat(level.JamBoxes)) spots.Add((pickup.Position, 0.6f));
            foreach (GateDef gate in level.Gates.Append(level.SafeDoor).Concat(level.OutOfFirst.Concat(level.IntoSecond).Concat(level.OutOfSecond).Select(door => door.Gate))) spots.Add((gate.SwitchPosition, 1.3f));
            foreach (CabinetDef cabinet in level.Cabinets) spots.Add((cabinet.Position, 1.2f));
            foreach (Vector3 card in level.RoadCards) spots.Add((card, 1.2f));
            foreach (SpawnPose post in level.HoldoutPoints) spots.Add((post.Position, 0.4f));
            spots.Add((level.BreakerPosition, 1.6f));
            spots.Add((level.RadioPosition, 1.6f));
            Common(plan, spots);
            return spots;
        }

        /// <summary>What the plan itself knows: the harness outside the Editor has nothing else.</summary>
        internal static void Common(LevelPlan plan, List<(Vector3, float)> spots)
        {
            foreach ((PickupKind _, Vector3 at) in plan.Pickups) spots.Add((at, 0.6f));
            foreach ((string _, Vector3 back, float _) in plan.Switches) spots.Add((back, 1.6f));
            foreach ((Vector3 spot, float reach) in plan.HidesSigns) spots.Add((spot, Mathf.Min(reach, 1.6f)));
            foreach ((Vector3 a, Vector3 b) in plan.HouseSpawns) { spots.Add((a, 0.4f)); spots.Add((b, 0.4f)); }
            // Where the six stand when a stage begins.
            foreach (float x in new[] { -5.7f, -3.7f, 3.7f, 5.7f }) spots.Add((new Vector3(x, 0f, 0.5f), 0.4f));
        }

        private static (Vector3[], int[]) Finest(string piece)
        {
            GameObject prefab = EnvKit.Prefab(piece);
            MeshFilter filter = prefab.GetComponentsInChildren<MeshFilter>(true)[0];
            Matrix4x4 toPiece = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            using Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            using var points = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
            data[0].GetVertices(points);
            var corners = new List<int>();
            for (int i = 0; i < data[0].subMeshCount; i++)
            {
                using var part = new NativeArray<int>(data[0].GetSubMesh(i).indexCount, Allocator.Temp);
                data[0].GetIndices(part, i);
                corners.AddRange(part);
            }
            return (points.Select(point => toPiece.MultiplyPoint3x4(point)).ToArray(), corners.ToArray());
        }
    }

    /// <summary>How far every spot of a wall module stands out in front of the face of the wall: plaster, pillars, shutters, sills.</summary>
    internal static class DressRelief
    {
        private const float Cell = 0.1f, Hole = -1f;
        internal static Func<string, (Vector3[] Points, int[] Triangles)> Read;
        private static readonly Dictionary<string, (float[,] Depth, float Left)> Maps = new Dictionary<string, (float[,], float)>();

        /// <summary>The depth that most cells between the skirting and the cornice have.</summary>
        internal static float Face(string piece)
        {
            if (!Maps.TryGetValue(piece, out var map)) Maps[piece] = map = Measure(piece);
            var votes = new Dictionary<int, int>();
            for (int i = 0; i < map.Depth.GetLength(0); i++)
            for (int j = 6; j < Mathf.Min(33, map.Depth.GetLength(1)); j++)
            {
                int step = Mathf.RoundToInt(map.Depth[i, j] * 100f);
                votes[step] = (votes.TryGetValue(step, out int count) ? count : 0) + 1;
            }
            return votes.OrderByDescending(vote => vote.Value).ThenBy(vote => vote.Key).First().Key * 0.01f;
        }

        /// <summary>Widens the span from least to most by all cells of the patch.</summary>
        internal static void Look(string piece, float from, float to, float low, float high, ref float least, ref float most)
        {
            if (from > to) (from, to) = (to, from);
            if (!Maps.TryGetValue(piece, out var map)) Maps[piece] = map = Measure(piece);
            int wide = map.Depth.GetLength(0), tall = map.Depth.GetLength(1);
            for (int i = Mathf.Max(0, Mathf.FloorToInt((from - map.Left) / Cell + 0.05f)); i < wide && map.Left + i * Cell < to - 0.005f; i++)
            for (int j = Mathf.Max(0, Mathf.FloorToInt(low / Cell + 0.05f)); j < tall && j * Cell < high - 0.005f; j++)
            {
                float depth = map.Depth[i, j];
                least = Mathf.Min(least, depth);
                most = Mathf.Max(most, depth);
            }
        }

        private static (float[,], float) Measure(string piece)
        {
            (Vector3[] points, int[] corners) = Read(piece);
            float left = points.Min(p => p.x), right = points.Max(p => p.x), top = points.Max(p => p.y);
            var depth = new float[Mathf.CeilToInt((right - left) / Cell - 0.01f), Mathf.CeilToInt(top / Cell - 0.01f)];
            for (int i = 0; i < depth.GetLength(0); i++)
            for (int j = 0; j < depth.GetLength(1); j++) depth[i, j] = Hole;
            for (int t = 0; t < corners.Length; t += 3)
            {
                Vector3 a = points[corners[t]], b = points[corners[t + 1]], c = points[corners[t + 2]];
                if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < 0.05f) continue;
                int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(Vector3.Distance(a, b), Vector3.Distance(a, c)) / 0.04f), 1, 120);
                for (int u = 0; u <= steps; u++)
                for (int v = 0; v <= steps - u; v++)
                {
                    Vector3 p = a + (b - a) * (u / (float)steps) + (c - a) * (v / (float)steps);
                    // On a line between two cells a point belongs to neither.
                    float x = (p.x - left) / Cell, y = p.y / Cell;
                    int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y);
                    if (i < 0 || j < 0 || i >= depth.GetLength(0) || j >= depth.GetLength(1)) continue;
                    depth[i, j] = Mathf.Max(depth[i, j], p.z - LevelBuilder.WallThickness * 0.5f);
                }
            }
            return (depth, left);
        }
    }
}
