using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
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
    /// behind the windows. Pictures, but for the boxes of what is too big to walk through, which cut their holes into the NavMesh when a match
    /// starts. Nothing takes part in the baked light, and it hangs under the level, not under the kept environment or among the boxes of the
    /// level, so neither the way-finding nor the light of a scene has to be made again.
    /// GZ_DRESS=overhead,walls,ground,rooms,far,hq or none switches the parts; hq is everything from the library of scanned things.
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

        /// <summary>The name of a stage without power ends like this. Nothing of the dressing shines there by itself.</summary>
        internal const string Unlit = "_Dark";
        internal static bool Dark(string stage) => stage.EndsWith(Unlit, StringComparison.Ordinal);

        /// <summary>The places of everything. Only arithmetic: the pictures outside the Editor come from the same call.</summary>
        internal static DressSheet Plan(DressSite site, string stage, DressPart parts, Action<DressPart, Exception> failed)
        {
            var sheet = new DressSheet { Dark = Dark(stage) };
            if (site.Zones.Any(LevelDressWalls.Singing)) site.Purse.Fill(HqPurse.Singing);
            void Do(DressPart part, Action<DressSite, string, DressSheet> run)
            {
                if ((parts & part) == 0) return;
                try { run(site, stage, sheet); }
                catch (Exception problem) { failed(part, problem); }
            }
            // The best things choose their places first.
            Do(DressPart.Hq, HqSwap.Run);
            Do(DressPart.Overhead, LevelDressWires.Run);
            if ((parts & DressPart.Hq) != 0) Do(DressPart.Walls, LevelDressWalls.Remember);
            Do(DressPart.Hq, LevelDressWalls.Bulk);
            Do(DressPart.Hq, LevelDressWalls.Park);
            Do(DressPart.Hq, LevelDressWalls.Library);
            Do(DressPart.Walls, LevelDressWalls.Run);
            Do(DressPart.Rooms, LevelDressWalls.Inside);
            // Weeds grow around what stands there.
            Do(DressPart.Hq, LevelDressWalls.Growth);
            // After the walls: the water runs from the pipes that hang there.
            Do(DressPart.Ground, LevelDressGround.Run);
            Do(DressPart.Far, LevelDressFar.Run);
            Do(DressPart.Hq, LevelDressDye.Run);
            Do(DressPart.Hq, LevelDressMelt.Run);
            for (int i = 0; sheet.Dark && i < sheet.Pieces.Count; i++)
            {
                DressPiece piece = sheet.Pieces[i];
                piece.Glow = 0f;
                sheet.Pieces[i] = piece;
            }
            return sheet;
        }

        internal static void Add(Transform level, LevelPlan plan, Transform rogue, string path)
        {
            // A street without its cables is still a street: a mistake here must not stop a build.
            try
            {
                // Also without any dressing: what the last build has hidden is in the kept environment.
                HqSwap.Restore(Art(level));
                if (Parts != DressPart.None) Build(level, plan, rogue, System.IO.Path.GetFileNameWithoutExtension(path));
            }
            catch (Exception problem) { Debug.LogError("LevelDress failed on " + path + ": " + problem); }
        }

        private static Transform Art(Transform level) => Array.Find(level.gameObject.scene.GetRootGameObjects(), root => root.name == EnvBake.ArtRoot).transform;

        private static void Build(Transform level, LevelPlan plan, Transform rogue, string stage)
        {
            DressRelief.Read = Finest;
            LevelDressWalls.Size = name =>
            {
                if (name.StartsWith(HqStock.Prefix, StringComparison.Ordinal)) return (HqStock.Get(name).Min, HqStock.Get(name).Max);
                EnvKit.Piece piece = EnvKit.Get(name);
                return (new Vector3(piece.min[0], piece.min[1], piece.min[2]), new Vector3(piece.max[0], piece.max[1], piece.max[2]));
            };
            var definition = level.GetComponent<LevelDefinition>();
            var site = new DressSite(plan, Taken(level, rogue), Keep(definition, plan));
            Pools(level, site.Pools);
            Ways(definition, site.Ways);
            Vector3 rescue = definition.RescueZoneCenter;
            site.Gate(rescue.x + RescueBusTrack.GateWest, rescue.x + RescueBusTrack.GateEast, rescue.z + RescueBusTrack.Wall);
            // The team waits at this corner of the first piece, whatever the second one is.
            if (stage.StartsWith("Stage_P04_", StringComparison.Ordinal)) site.Keep.Add((new Vector3(-5f, 0f, 27.8f), 0.6f));
            if ((Parts & DressPart.Hq) != 0)
            {
                HqKit.Offer();
                foreach (PickupState pickup in definition.Pickups.Concat(definition.JamBoxes)) site.Loot.Add(pickup.Position);
                HqSwap.Find(Art(level), rogue, site.Old);
            }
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
                Mesh mesh = Store(pair.Value, name, asset, pair.Key.Part == DressPart.Hq);
                triangles += pair.Value.Triangles.Count / 3;
                Show(root, name, mesh, looks[pair.Key.Material], pair.Key.Reach);
            }
            foreach (DressPiece piece in sheet.Pieces) Place(root, piece, asset);
            HqSwap.Show(root, site, sheet);
            Solids(root, sheet);
            AssetDatabase.SaveAssets();
            Debug.Log($"LevelDress {stage}: {sheet.Meshes.Count} meshes, {triangles} triangles, {sheet.Pieces.Count} pieces, {sheet.Solids.Count} boxes; library {site.Purse.Whole - site.Purse.Left} of {site.Purse.Whole} triangles");
            if (HqStock.Missing.Count > 0) Debug.LogWarning($"LevelDress {stage}: not in the object library, left out: " + string.Join(", ", HqStock.Missing));
        }

        /// <summary>The boxes of what is too big to walk through, made like those of the things that come with a match.</summary>
        private static void Solids(Transform root, DressSheet sheet)
        {
            if (sheet.Solids.Count == 0) return;
            const float roof = 3.2f;
            Transform kept = LevelBuilder.Child(root, "Solids");
            foreach (DressSolid solid in sheet.Solids)
            {
                Vector3 size = solid.Max - solid.Min;
                var host = new GameObject(solid.Name) { layer = GameLayers.World };
                host.transform.SetParent(kept, false);
                host.transform.position = new Vector3((solid.Min.x + solid.Max.x) * 0.5f, solid.Min.y, (solid.Min.z + solid.Max.z) * 0.5f);
                LevelRogueBuilder.Solid(host, new Vector3(0f, size.y * 0.5f, 0f), size);
                if (solid.Shade) Shade(host.transform, host.transform.position, Quaternion.identity, size);
                if (solid.Max.y > roof - 0.2f) continue;
                // Nobody waits on the roof of a car until the dead have gone: bullets and looks pass over it, people do not.
                var lid = new GameObject("Lid") { layer = GameLayers.GateBlocker };
                lid.transform.SetParent(host.transform, false);
                var box = lid.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, (size.y + roof - solid.Min.y) * 0.5f, 0f);
                box.size = new Vector3(size.x, roof - solid.Min.y - size.y, size.z);
            }
        }

        /// <summary>A box that only the lamps see: the shadow of many small things that throw none. One mesh for all of them.</summary>
        internal static void Shade(Transform parent, Vector3 foot, Quaternion turn, Vector3 size)
        {
            // Smaller than what stands there, so that its faces stay in the light.
            const float inside = 0.14f;
            var shade = new GameObject("Shade");
            shade.transform.SetParent(parent, false);
            float high = Mathf.Max(0.1f, size.y - inside);
            shade.transform.SetPositionAndRotation(foot + turn * new Vector3(0f, high * 0.5f, 0f), turn);
            shade.transform.localScale = new Vector3(Mathf.Max(0.1f, size.x - inside * 2f), high, Mathf.Max(0.1f, size.z - inside * 2f));
            shade.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var dark = shade.AddComponent<MeshRenderer>();
            dark.sharedMaterial = EnvKit.Material("Swatch");
            dark.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            dark.receiveGI = ReceiveGI.LightProbes;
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
            else if (name == "DressWindow") return LitPicture.Material(name, 1.25f);
            return EnvKit.Material(name);
        }

        private static Mesh Store(DressMesh shape, string name, string asset, bool small)
        {
            var mesh = new Mesh { name = name, indexFormat = shape.Points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(shape.Points);
            mesh.SetNormals(shape.Normals);
            mesh.SetUVs(0, shape.Uvs);
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (small && shape.Uvs.TrueForAll(uv => uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f)) mesh = Press(mesh);
            Keep(mesh, asset);
            return mesh;
        }

        /// <summary>A corner in 28 bytes instead of 48. Pictures of the library run from 0 to 1, so sixteen bits are finer than any of their pixels.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Corner
        {
            public Vector3 Place;
            public short Nx, Ny, Nz, Nw;
            public sbyte Tx, Ty, Tz, Tw;
            public ushort U, V;
        }

        /// <summary>The same mesh with small corners. It is a new one: Unity cannot change corners of the old kind into these.</summary>
        private static Mesh Press(Mesh mesh)
        {
            Vector3[] places = mesh.vertices, normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Vector2[] uvs = mesh.uv;
            var corners = new Corner[places.Length];
            static short Fine(float v) => (short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * short.MaxValue);
            static sbyte Rough(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * sbyte.MaxValue);
            for (int i = 0; i < corners.Length; i++)
                corners[i] = new Corner
                {
                    Place = places[i], Nx = Fine(normals[i].x), Ny = Fine(normals[i].y), Nz = Fine(normals[i].z), Tx = Rough(tangents[i].x), Ty = Rough(tangents[i].y), Tz = Rough(tangents[i].z), Tw = Rough(tangents[i].w),
                    U = (ushort)Mathf.RoundToInt(uvs[i].x * ushort.MaxValue), V = (ushort)Mathf.RoundToInt(uvs[i].y * ushort.MaxValue)
                };
            var thin = new Mesh { name = mesh.name, indexFormat = mesh.indexFormat };
            thin.SetVertexBufferParams(corners.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
                new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm16, 2));
            thin.SetVertexBufferData(corners, 0, 0, corners.Length);
            thin.SetTriangles(mesh.triangles, 0);
            // Corners set as raw data give a mesh no box of its own, and what has no box is never drawn.
            thin.bounds = mesh.bounds;
            UnityEngine.Object.DestroyImmediate(mesh);
            return thin;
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
            Hide(group, reach == DressReach.Small ? 32f : reach == DressReach.Middle ? 60f : 95f);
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
            GameObject instance = Copy(root, piece);
            if (piece.HalfDepth > 0f)
                foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
                    filter.sharedMesh = Flat(filter.sharedMesh, (piece.Across ? Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f)) : Matrix4x4.identity) * instance.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix, piece.HalfDepth, asset);
            Quiet(instance);
            if (piece.Casts)
                foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                    if (renderer.name != "Glass") renderer.shadowCastingMode = ShadowCastingMode.On;
            if (piece.Glow > 0f)
                foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true)) renderer.sharedMaterials = renderer.sharedMaterials.Select(look => Shining(look, piece.Glow)).ToArray();
            if (Shades.TryGetValue(piece.Piece, out float shade))
                foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true)) renderer.sharedMaterials = renderer.sharedMaterials.Select(look => Dusty(look, shade, piece.Piece == "Gutter_2m" && look.name == "M_Env_Swatch")).ToArray();
            foreach (Collider solid in instance.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(solid);
        }

        /// <summary>A copy of a piece in its place, without the finest levels if they cost too much there.</summary>
        internal static GameObject Copy(Transform parent, DressPiece piece)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(EnvKit.Prefab(piece.Piece), parent);
            instance.name = piece.Piece;
            instance.transform.SetPositionAndRotation(piece.Position, Quaternion.Euler(0f, piece.Yaw, 0f) * Quaternion.Euler(piece.Lean, 0f, piece.Roll));
            instance.transform.localScale = piece.Scale;
            if (piece.Dye != 0)
                foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true)) renderer.sharedMaterials = renderer.sharedMaterials.Select(look => HqKit.Dyed(look, piece.Dye)).ToArray();
            if (piece.Skip <= 0 || !instance.TryGetComponent(out LODGroup group)) return instance;
            LOD[] levels = group.GetLODs();
            int skip = Mathf.Min(piece.Skip, levels.Length - 1);
            foreach (Renderer renderer in levels.Take(skip).SelectMany(level => level.renderers)) renderer.gameObject.SetActive(false);
            group.SetLODs(levels.Skip(skip).ToArray());
            return instance;
        }

        /// <summary>Hangs the light into the paper lanterns again after their picture has changed. The streets need not be dressed again for that.</summary>
        public static void Lanterns()
        {
            s_Dusty.Clear();
            foreach (string paper in new[] { "HqHomeC", "HqHomeC_B" }) Shining(EnvKit.Material(paper), LevelDressWalls.LanternGlow);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The same material with a light behind it. The keywords are those of the signs of the kit.</summary>
        private static Material Shining(Material look, float strength)
        {
            string name = $"{look.name}_Lit{Mathf.RoundToInt(strength * 100f)}";
            if (s_Dusty.TryGetValue(name, out Material done) && done != null) return done;
            Material lit = EnvKit.LoadOrCreate(name, look.shader.name);
            lit.CopyPropertiesFromMaterial(look);
            // Paper with a bulb behind it has a picture of its light, see tools/blender/hq_lantern_glow.py.
            Texture picture = look.GetTexture("_BaseMap");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GetAssetPath(picture).Replace("_BC", "_E"));
            lit.SetTexture("_EmissionMap", light != null ? light : picture);
            // What comes through dyed paper has little blue left: red paper glows orange in the middle, not pink.
            EnvKit.Glow(lit, light != null ? new Color(1f, 0.84f, 0.54f) : new Color(1f, 0.86f, 0.7f), light != null ? strength * 2f : strength);
            lit.enableInstancing = true;
            return s_Dusty[name] = lit;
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
            if (AssetDatabase.LoadMainAssetAtPath(asset) == null) AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<DressMeshes>(), asset);
            AssetDatabase.AddObjectToAsset(mesh, asset);
        }

        // ---- What is there already ----

        private static List<DressTaken> Taken(Transform level, Transform rogue)
        {
            var found = new List<DressTaken>();
            Transform art = Art(level);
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
            foreach (Transform set in rogue)
                foreach (BoxCollider box in set.GetComponentsInChildren<BoxCollider>(true)) Solid(box, false, set.name);
            foreach (Transform group in level.Find("Collision"))
                if (group.name != "Walls")
                    foreach (BoxCollider box in group.GetComponentsInChildren<BoxCollider>(true))
                        if (box.bounds.size.y > 0.2f) Solid(box, true);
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
            void Solid(BoxCollider box, bool always, string group = null)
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
                found.Add(new DressTaken { Piece = at.name, Kind = "Solid", Min = min, Max = max, Origin = at.position, Right = at.right, Up = at.up, Forward = at.forward, Fixed = always, Group = group });
            }
        }

        /// <summary>The water of the kit: one square for every pool.</summary>
        private static void Pools(Transform level, List<(Vector3, float)> pools)
        {
            Transform art = Art(level);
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

        /// <summary>Where nothing solid may come. The preview outside the Editor reads the same list from the scene file.</summary>
        private static void Ways(LevelDefinition level, List<(Vector3, float)> spots)
        {
            foreach (SpawnPose start in level.SurvivorSpawns) spots.Add((start.Position, 1.2f));
            foreach (ZombieSpawnPoint spawn in level.ZombieSpawns) spots.Add((spawn.Position, 1f));
            foreach (RouteNode node in level.Route) spots.Add((node.Position, 0.9f));
            foreach (DoorSpot door in level.OutOfFirst.Concat(level.IntoSecond).Concat(level.OutOfSecond))
            {
                foreach (RouteNode node in door.Route) spots.Add((node.Position, 0.9f));
                spots.Add((new Vector3(door.Gate.Center.x, 0f, door.Gate.Center.z), 2.6f));
            }
            foreach (GateDef gate in level.Gates.Append(level.SafeDoor)) spots.Add((new Vector3(gate.Center.x, 0f, gate.Center.z), 2.6f));
            foreach (SpawnPose post in level.HoldoutPoints) spots.Add((post.Position, 1f));
            foreach (MannequinSpot spot in level.MannequinSpots) spots.Add((spot.Position, 0.8f));
            foreach (Vector3 anchor in level.RegionAnchors) spots.Add((anchor, 0.6f));
            // The last fight: its rings, their switches, where the big one comes in and where he walks, and the coach.
            foreach (CircleDef ring in level.Circles)
            {
                spots.Add((ring.Center, LevelRogueBuilder.RingRadius + 0.5f));
                spots.Add((ring.SwitchPosition, 1.6f));
            }
            foreach (GuardPath path in level.GuardPaths)
                foreach (Vector3 stop in new[] { path.A, path.B, path.C }) spots.Add((stop, 1.5f));
            if (level.Circles.Length == 0) return;
            spots.Add((level.BossSpawn, 3f));
            spots.Add((level.RescueZoneCenter, 4.5f));
            spots.Add((level.RescueZoneCenter + new Vector3(RescueBusTrack.Lane, 0f, RescueBusTrack.Face), 4.5f));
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
