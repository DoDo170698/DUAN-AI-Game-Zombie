using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// Pictures of how zombies stand, shuffle, crowd, strike, stagger and fall: a sheet per group with every pose at three moments from the
    /// front and the side, and twenty of them around the eye in the light of a stage, posed by the animator of the game, before and while some
    /// of them are shot. For batch mode, but it needs a graphics device. GZ_SHOTS is the folder (default .tmp/shots/poses), GZ_STAGE the scene (default Stage_P01_P02).
    /// </summary>
    public static class ZombiePoseShots
    {
        private const float CellWidth = 1.7f, CellHeight = 2.25f, PixelsPerMetre = 170f, Frame = 1f / 60f;
        /// <summary>The frame of the crowd in which six of them are shot; the pictures after it show what that does.</summary>
        private const int Struck = 185;

        private static readonly (string Name, ZombieMotion First, int Count)[] Sheets =
        {
            ("stand", ZombieMotion.StandArms, 5), ("walk", ZombieMotion.WalkArms, 5), ("hurry", ZombieMotion.HurryArms, 5), ("crowd", ZombieMotion.CrowdReachLeft, 7),
            ("circle", ZombieMotion.CircleLeft, 8), ("strike", ZombieMotion.AttackRight, 1), ("strike-old", ZombieMotion.Attack, 1), ("run", ZombieMotion.Run, 5),
            ("fall", ZombieMotion.FallBack, 6), ("stagger", ZombieMotion.StaggerBack, 4), ("lunge", ZombieMotion.AttackLunge, 1), ("old", ZombieMotion.Idle, 4)
        };

        // Where the crowd stands in a stage: the eye, and what it looks at. The first under open sky, the second below a street lamp.
        private static readonly (string Name, Vector3 Eye, Vector3 Target)[] Places =
        {
            ("start", new Vector3(0f, 1.65f, 0.8f), new Vector3(0f, 1.25f, 5f)), ("lamp", new Vector3(-19f, 1.65f, 131f), new Vector3(-14f, 1.25f, 131.8f))
        };

        public static void Capture()
        {
            ZombieArtBuilder.Build();
            string folder = Environment.GetEnvironmentVariable("GZ_SHOTS");
            if (string.IsNullOrEmpty(folder)) folder = Path.Combine(Directory.GetCurrentDirectory(), ".tmp", "shots", "poses");
            Directory.CreateDirectory(folder);
            ZombieAnimationAsset[] bodies = Array.ConvertAll(ZombieAnimBaker.BodyNames, body => BuildPaths.Load<ZombieAnimationAsset>(ZombieAnimBaker.AssetPath(body)));
            foreach ((string name, ZombieMotion first, int count) in Sheets) Sheet(Path.Combine(folder, "sheet-" + name + ".png"), first, count, bodies);
            foreach ((string name, Vector3 eye, Vector3 target) in Places) Crowd(folder, name, eye, target, bodies);
        }

        // ---- Sheets

        private static void Sheet(string path, ZombieMotion first, int count, ZombieAnimationAsset[] bodies)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Whoever falls is as long as he was high.
            float width = first == ZombieMotion.FallBack ? CellWidth * 2.2f : CellWidth;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.38f, 0.42f);
            Shine(new Vector3(42f, 32f, 0f), 1.5f, new Color(1f, 0.95f, 0.88f));
            Shine(new Vector3(12f, -65f, 0f), 0.6f, new Color(0.7f, 0.82f, 1f));
            ZombieHeadwear[] hats = { ZombieHeadwear.None, ZombieHeadwear.NonLa, ZombieHeadwear.BucketHat, ZombieHeadwear.Mask };
            for (int row = 0; row < count; row++)
            {
                var motion = (ZombieMotion)((int)first + row);
                ZombieAnimationAsset body = bodies[row % bodies.Length];
                ZombieClip clip = body.Clips[(int)motion];
                float floor = (count - 1 - row) * CellHeight;
                for (int moment = 0; moment < 3; moment++)
                {
                    float time = clip.ContactTime > 0f ? clip.ContactTime * (0.5f + 0.5f * moment) : clip.Seconds * (0.1f + 0.33f * moment);
                    Vector3 place(int bone, Vector3 rest) => At(body, clip, time, bone, rest);
                    for (int side = 0; side < 2; side++)
                    {
                        var stand = new GameObject(motion + " " + moment);
                        Dress(stand.transform, row % bodies.Length, row % 3, hats[row % hats.Length], body, place, Color.white);
                        // Towards the lens, then to the right.
                        stand.transform.SetPositionAndRotation(new Vector3((moment * 2 + side + 0.5f) * width, floor, 0f), Quaternion.Euler(0f, side == 0 ? 180f : 90f, 0f));
                    }
                }
                Write(motion + "  " + clip.Seconds.ToString("0.0") + " s", new Vector3(0.06f, floor + CellHeight - 0.12f, -1f));
                Slab(new Vector3(3f * width, floor - 0.02f, 0f), new Vector3(6f * width, 0.03f, 1f), new Color(0.16f, 0.17f, 0.19f));
            }
            Camera camera = new GameObject("Eye").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = count * CellHeight * 0.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.3f, 0.32f, 0.35f);
            camera.transform.position = new Vector3(3f * width, count * CellHeight * 0.5f - 0.04f, -10f);
            Shoot(camera, Mathf.RoundToInt(6f * width * PixelsPerMetre), Mathf.RoundToInt(count * CellHeight * PixelsPerMetre), path, 6);
        }

        /// <summary>A point of the body at a moment of a clip, between two frames as on the graphics card.</summary>
        private static Vector3 At(ZombieAnimationAsset body, in ZombieClip clip, float time, int bone, Vector3 rest)
        {
            float frame = time * clip.FramesPerSecond;
            frame = clip.Loop ? Mathf.Repeat(frame, clip.Count) : Mathf.Clamp(frame, 0f, clip.Count - 1);
            int low = Mathf.Min((int)frame, clip.Count - 1), high = clip.Loop ? (low + 1) % clip.Count : Mathf.Min(low + 1, clip.Count - 1);
            return Vector3.Lerp(Row(body, clip.Start + low, bone, rest), Row(body, clip.Start + high, bone, rest), frame - low);
        }

        private static Vector3 Row(ZombieAnimationAsset body, int frame, int bone, Vector3 rest)
        {
            int row = (frame * body.BoneCount + bone) * 3;
            var point = new Vector4(rest.x, rest.y, rest.z, 1f);
            return new Vector3(Vector4.Dot(body.Rows[row], point), Vector4.Dot(body.Rows[row + 1], point), Vector4.Dot(body.Rows[row + 2], point));
        }

        // ---- Crowd

        private static void Crowd(string folder, string name, Vector3 eye, Vector3 target, ZombieAnimationAsset[] bodies)
        {
            string stage = Environment.GetEnvironmentVariable("GZ_STAGE") ?? "Stage_P01_P02";
            SceneKit.OpenForPicture(BuildPaths.Scenes + "/" + stage + ".unity");
            var level = Object.FindAnyObjectByType<LevelDefinition>();
            foreach (DoorSpot[] doors in new[] { level.OutOfFirst, level.IntoSecond, level.OutOfSecond })
                for (int i = 0; i < doors.Length; i++) doors[i].Shut.SetActive(i != 1);
            Camera camera = Camera.main;
            camera.farClipPlane = 250f;
            foreach (Transform child in camera.transform) child.gameObject.SetActive(false);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));

            Vector3 way = target - eye;
            var crowd = new Crowding(BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig(), new Vector3(eye.x, 0f, eye.z), Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
            var animator = new ZombieAnimator(bodies, bodies.Length, new GameFeelConfig(), Crowding.Count, 1);
            int frame = 0;
            foreach (int until in new[] { 150, Struck, Struck + 4, Struck + 9 })
            {
                for (; frame < until; frame++)
                {
                    crowd.Step(Frame);
                    animator.Update(crowd, 1f, Frame);
                }
                var all = new GameObject("Crowd");
                var said = new System.Text.StringBuilder();
                for (int slot = 0; slot < Crowding.Count; slot++)
                {
                    int one = slot;
                    var stand = new GameObject("Zombie " + slot);
                    stand.transform.SetParent(all.transform, false);
                    stand.transform.position = animator.Position(slot);
                    Quaternion turn = Quaternion.Euler(0f, animator.Yaw(slot), 0f), back = Quaternion.Inverse(turn);
                    stand.transform.rotation = turn;
                    Vector4 tint = animator.Looks[slot].Tint;
                    Dress(stand.transform, animator.Asset(slot), animator.Outfit(slot), animator.Headwear(slot), bodies[animator.Asset(slot)],
                        (bone, rest) => back * (animator.OnBone(one, bone, rest) - animator.Position(one)), new Color(tint.x, tint.y, tint.z));
                    said.Append(' ').Append(slot).Append(':').Append(animator.Motion(slot));
                }
                Shoot(camera, 1600, 900, Path.Combine(folder, "crowd-" + name + "-" + until + ".png"), 24);
                Debug.Log("Crowd " + name + " " + until + said);
                Object.DestroyImmediate(all);
                if (until == Struck) Volley(animator, crowd, way);
            }
        }

        /// <summary>One bullet for each of these: which of them, how far beside its axis and how high it goes in.</summary>
        private static readonly (int Slot, float Aside, float Height, WeaponId Weapon, HitZone Zone)[] Bullets =
        {
            (0, -0.18f, 1.4f, WeaponId.Rifle, HitZone.Body), (3, 0f, 1.62f, WeaponId.Pistol, HitZone.Head), (4, 0.18f, 1.4f, WeaponId.Rifle, HitZone.Body),
            (5, 0.1f, 0.5f, WeaponId.Rifle, HitZone.Body), (7, 0.1f, 1.3f, WeaponId.Machete, HitZone.Body), (9, -0.1f, 1.3f, WeaponId.Smg, HitZone.Body)
        };

        private static void Volley(ZombieAnimator animator, Crowding crowd, Vector3 way)
        {
            foreach ((int slot, float aside, float height, WeaponId weapon, HitZone zone) in Bullets)
                animator.Hit(new GameplayEvent
                {
                    Type = GameplayEventType.ZombieHit, TargetId = slot, Direction = way.normalized, Amount = crowd.Config.Weapons[(int)weapon].damage, Param = (byte)zone, Param2 = (byte)weapon,
                    Position = crowd.Get(slot).Position + Quaternion.Euler(0f, crowd.Get(slot).Yaw, 0f) * new Vector3(aside, height, 0.1f)
                });
        }

        /// <summary>One prey where the eye is and twenty zombies before it in four rows, as far apart as the match keeps them.</summary>
        private sealed class Crowding : IMatchView, IZombieHordeView
        {
            public const int Count = 20;
            private static readonly (float Far, float Wide, int Of)[] Rows = { (1.05f, 116f, 3), (1.75f, 118f, 5), (2.45f, 104f, 6), (3.25f, 88f, 6) };
            private readonly ZombieState[] _horde = new ZombieState[Count];
            private readonly MatchState _match = new MatchState { Phase = MatchPhase.Advancing };
            private readonly SurvivorState _prey;
            private readonly PickupState _pickup = default;
            private readonly GateState _gate = default;

            public Crowding(MatchConfig config, Vector3 prey, float yaw)
            {
                Config = config;
                _prey = new SurvivorState { Health = 100, ReviverId = -1, Position = prey, PrevPosition = prey };
                var random = new System.Random(5);
                int slot = 0;
                foreach ((float far, float wide, int of) in Rows)
                for (int i = 0; i < of; i++, slot++)
                {
                    float turn = yaw + wide * ((i + 0.5f) / of - 0.5f) + (float)random.NextDouble() * 8f - 4f;
                    Vector3 at = prey + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * (far + (float)random.NextDouble() * 0.24f - 0.12f);
                    // Two of the first row strike, the last row still comes on, everybody else waits.
                    _horde[slot] = new ZombieState
                    {
                        Generation = 1, Variant = (byte)(slot % 5 == 0 ? 0 : slot % 5 == 1 ? 2 : 1), Position = at, PrevPosition = at, Yaw = turn + 180f, Health = 60, TargetSurvivorId = 0,
                        Mode = slot == 1 || slot == 2 ? ZombieMode.Attack : slot % 3 == 0 ? ZombieMode.WaitTurn : ZombieMode.Chase, ModeTime = slot == 2 ? 0.2f : 0f
                    };
                }
            }

            public void Step(float dt)
            {
                for (int i = 0; i < Count; i++)
                {
                    ref ZombieState z = ref _horde[i];
                    z.PrevPosition = z.Position;
                    z.ModeTime += dt;
                    if (z.Mode == ZombieMode.Attack && z.ModeTime > Config.Zombie.attackWindupSeconds) z.Mode = ZombieMode.Chase;
                    else if ((i == 1 || i == 2) && z.ModeTime > Config.Zombie.attackIntervalSeconds) (z.Mode, z.ModeTime) = (ZombieMode.Attack, 0f);
                }
            }

            public MatchConfig Config { get; }
            public ref readonly MatchState Match => ref _match;
            public int SurvivorCount => 1;
            public ref readonly SurvivorState Survivor(int id) => ref _prey;
            public IZombieHordeView Zombies => this;
            public int PickupCount => 0;
            public ref readonly PickupState Pickup(int id) => ref _pickup;
            public int GateCount => 0;
            public ref readonly GateState Gate(int id) => ref _gate;
            public PacingPhase Pacing => PacingPhase.Peak;
            public float TeamIntensity => 1f;
            public LevelData Level => null;
            public int Capacity => Count;
            public int AliveCount => Count;
            public ref readonly ZombieState Get(int slot) => ref _horde[slot];
        }

        // ---- What stands there

        /// <summary>The material of the game reads its poses from a buffer that only the game fills, so these are plain meshes in plain clothes.</summary>
        private static void Dress(Transform stand, int body, int outfit, ZombieHeadwear worn, ZombieAnimationAsset asset, Func<int, Vector3, Vector3> place, Color tint)
        {
            string name = ZombieAnimBaker.BodyNames[body], stem = ZombieAssetImport.Bodies + "/" + name + "/T_" + name;
            Texture2D clothes = outfit > 0 ? AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_BC_" + "ABC"[outfit] + ".png") : null;
            Piece(stand, asset.Lods[0], Skin(clothes != null ? clothes : BuildPaths.Load<Texture2D>(stem + "_BC.png"), BuildPaths.Load<Texture2D>(stem + "_N.png")), place, tint * new Color(0.78f, 0.82f, 0.76f));
            if (worn == ZombieHeadwear.None) return;
            bool onHead = ZombieHeadwears.MeshOf(worn) < ZombieHeadwears.HeadPieces;
            stem = onHead ? ZombieHeadwearBuilder.Folder + "/T_Zombie_Headwear_" : ZombieHeadwearBuilder.CarriedMaps;
            Mesh piece = asset.Headwear[ZombieHeadwears.MeshOf(worn) * ZombieHeadwears.LodCount];
            if (piece == null) return;
            Piece(stand, piece, Skin(BuildPaths.Load<Texture2D>(stem + "BC.png"), BuildPaths.Load<Texture2D>(stem + "N.png")), place, Color.white);
        }

        private static void Piece(Transform stand, Mesh source, Material skin, Func<int, Vector3, Vector3> place, Color colour)
        {
            var bones = new List<Vector4>();
            var weights = new List<Vector4>();
            source.GetUVs(2, bones);
            source.GetUVs(3, weights);
            Vector3[] points = source.vertices, normals = source.normals;
            Vector4[] tangents = source.tangents;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 at = Vector3.zero, normal = Vector3.zero, tangent = Vector3.zero;
                for (int k = 0; k < 4; k++)
                {
                    float weight = weights[i][k];
                    if (weight <= 0f) continue;
                    Vector3 moved = place((int)bones[i][k], points[i]);
                    at += weight * moved;
                    normal += weight * (place((int)bones[i][k], points[i] + normals[i]) - moved);
                    tangent += weight * (place((int)bones[i][k], points[i] + (Vector3)tangents[i]) - moved);
                }
                tangent.Normalize();
                (points[i], normals[i], tangents[i]) = (at, normal.normalized, new Vector4(tangent.x, tangent.y, tangent.z, tangents[i].w));
            }
            var mesh = new Mesh { name = source.name, indexFormat = source.indexFormat, vertices = points, normals = normals, tangents = tangents, uv = source.uv, triangles = source.triangles };
            mesh.RecalculateBounds();
            var piece = new GameObject(source.name);
            piece.transform.SetParent(stand, false);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = skin;
            var own = new MaterialPropertyBlock();
            own.SetColor("_BaseColor", colour);
            renderer.SetPropertyBlock(own);
        }

        private static readonly Dictionary<Texture2D, Material> s_Skins = new Dictionary<Texture2D, Material>();

        private static Material Skin(Texture2D colours, Texture2D bumps)
        {
            if (s_Skins.TryGetValue(colours, out Material skin) && skin != null) return skin;
            skin = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontUnloadUnusedAsset };
            skin.SetTexture("_BaseMap", colours);
            skin.SetTexture("_BumpMap", bumps);
            skin.EnableKeyword("_NORMALMAP");
            skin.SetFloat("_Smoothness", 0.25f);
            skin.SetFloat("_AlphaClip", 1f);
            skin.SetFloat("_Cutoff", 0.4f);
            skin.SetFloat("_Cull", (float)CullMode.Off);
            skin.EnableKeyword("_ALPHATEST_ON");
            skin.renderQueue = (int)RenderQueue.AlphaTest;
            return s_Skins[colours] = skin;
        }

        private static void Slab(Vector3 centre, Vector3 size, Color colour)
        {
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.transform.position = centre;
            slab.transform.localScale = size;
            slab.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
        }

        private static void Shine(Vector3 turn, float strength, Color colour)
        {
            Light light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(turn);
            light.intensity = strength;
            light.color = colour;
        }

        private static void Write(string text, Vector3 at)
        {
            var words = new GameObject("Text").AddComponent<TextMesh>();
            words.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            words.GetComponent<MeshRenderer>().sharedMaterial = words.font.material;
            words.text = text;
            words.anchor = TextAnchor.MiddleLeft;
            words.fontSize = 48;
            words.characterSize = 0.03f;
            words.transform.position = at;
        }

        private static void Shoot(Camera camera, int width, int height, string path, int frames)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            // Probe streaming and the temporal upscaler need several frames to settle.
            for (int i = 0; i < frames; i++) RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            File.WriteAllBytes(path, picture.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(target);
            Debug.Log("Shot " + path);
        }
    }
}
