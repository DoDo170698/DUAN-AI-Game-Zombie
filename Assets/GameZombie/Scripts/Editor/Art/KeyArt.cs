using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Editor
{
    /// <summary>
    /// Pictures behind the menu and the loading screen: the baked level with the real bodies, staged for one shot. The scene
    /// is never saved. Run after EnvBake; bodies that are not in the project are left out.
    /// </summary>
    public static partial class KeyArt
    {
        public const string Folder = BuildPaths.Root + "/UI/Backdrops";
        public const string Menu = Folder + "/T_Backdrop_Menu.png", Loading = Folder + "/T_Backdrop_Loading.png";
        private const string Record = Folder + "/Backdrops.json", Scripts = BuildPaths.Root + "/Scripts/Editor/Art/";
        private static readonly string[] Sources = { Scripts + "KeyArt.cs", Scripts + "KeyArtCast.cs", Scripts + "ZombieStyles.cs" };
        private const int Width = 2560, Height = 1440;

        [Serializable]
        private sealed class Stamp { public string inputs; }

        [MenuItem("GameZombie/Render Backdrops")]
        public static void Build()
        {
            BuildPaths.EnsureFolder(Folder);
            var random = new System.Random(612);
            s_Dressed = 0;
            s_Frames.Clear();

            Camera eye = Open(BuildPaths.LevelScene);
            Stage(eye, new Vector3(26.1f, 1.3f, 39.4f), new Vector3(27.3f, 1.75f, 60f), 40f, 0.034f, new Color(0.24f, 0.225f, 0.2f));
            // Right half of the picture, backs to the camera, shoulder to shoulder in two loose ranks.
            Survivors(new[] { (27.05f, 45.7f, 4f), (27.8f, 44.7f, -6f), (28.5f, 45.5f, -9f), (27.4f, 47.2f, 6f), (28.1f, 46.7f, -2f), (28.65f, 47.9f, -12f) });
            // The horde comes out of the light at the gate, and one has come up behind them and sees who is looking.
            var horde = new Horde("Menu", random, eye.transform, 0);
            horde.Front();
            for (int row = 0; row < 5; row++)
            for (int i = 0; i < 4; i++)
                horde.Stand(new Vector3(25.7f + i * 0.85f + Range(random, -0.2f, 0.2f), 0f, 53.4f + row * 1.15f + Range(random, -0.35f, 0.35f)), 0.5f, false, 20f);
            Lamp(new Vector3(27f, 2.9f, 59.4f), new Vector3(0f, -0.12f, -1f), new Color(1f, 0.86f, 0.66f), 260f, 24f, 120f, true);
            // A thin edge on shoulders and guns.
            Lamp(new Vector3(28.6f, 4.2f, 50f), new Vector3(-0.15f, -0.7f, -1f), new Color(0.62f, 0.78f, 1f), 60f, 11f, 80f, false);
            // On the face of the nearest, not as far as the backs of the six; and past their heads on those who come.
            Vector3 hand = horde.Place(0.35f, -0.9f, 1.75f);
            Lamp(hand, horde.Feet[0] + Vector3.up * 1.4f - hand, HandLamp, 24f, 6f, 36f, true);
            Lamp(new Vector3(26.5f, 2.6f, 44f), new Vector3(0.45f, -1.15f, 6.6f), HandLamp, 55f, 16f, 32f, false);
            Shoot(eye, Menu);

            eye = Open(BuildPaths.LevelScene);
            Stage(eye, new Vector3(28.4f, 1.45f, 61.2f), new Vector3(28.2f, 2.1f, 80f), 52f, 0.026f, new Color(0.13f, 0.155f, 0.2f));
            horde = new Horde("Loading", random, eye.transform, 1);
            horde.Front();
            for (int tries = 0; tries < 400 && horde.Feet.Count < 46; tries++)
            {
                float ahead = Range(random, 5f, 27f), aside = Range(random, -13f, 13f);
                // The middle belongs to the text: nobody near it, only a far crowd.
                if (ahead < 17f && Mathf.Abs(aside) < 1.5f + ahead * 0.17f || Mathf.Abs(aside) > ahead * 0.85f) continue;
                horde.Stand(new Vector3(28.4f + aside, 0f, 61.2f + ahead), 0.6f, false, 20f);
            }
            // Two lamps for each side, so that the middle stays dark: one held high, over the heads of the first on the faces behind them,
            // and one behind their shoulders.
            foreach (float side in new[] { -1f, 1f })
            {
                hand = horde.Place(0.3f * side, -0.6f, 2.35f);
                Lamp(hand, horde.Place(1.7f * side, 2.9f, 1.4f) - hand, HandLamp, 18f, 9f, 44f, true);
                Vector3 behind = horde.Place(0.9f * side, 5.4f, 2.5f);
                Lamp(behind, horde.Place(1.6f * side, 2.4f, 1.3f) - behind, Edge, 40f, 8f, 70f, false);
            }
            Shoot(eye, Loading);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            File.WriteAllText(Record, JsonUtility.ToJson(new Stamp { inputs = Inputs(BuildPaths.LevelScene, Sources) }));
            AssetDatabase.ImportAsset(Record);
            Debug.Log("Backdrops rendered: " + People().Length + " survivors, " + (Bodies().Length > 0 ? "zombies" : "no zombies") + ".");
        }

        /// <summary>True when the light of the level, the staging or the cast has changed since the pictures were made.</summary>
        public static bool IsStale() =>
            !File.Exists(Menu) || !File.Exists(Loading) || !File.Exists(Record) || JsonUtility.FromJson<Stamp>(File.ReadAllText(Record)).inputs != Inputs(BuildPaths.LevelScene, Sources);

        private static string Inputs(string scene, params string[] sources)
        {
            var text = new StringBuilder();
            foreach (string source in sources) text.Append(File.ReadAllText(source).Replace("\r\n", "\n"));
            string light = scene.Replace(".unity", "_Lighting.json");
            if (File.Exists(light)) text.Append(File.ReadAllText(light));
            foreach (string path in People().Concat(Bodies())) text.Append(path).Append(AssetDatabase.GetAssetDependencyHash(path));
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-", "").ToLowerInvariant();
        }

        private static float Range(System.Random random, float from, float to) => from + (float)random.NextDouble() * (to - from);

        // ---- Stage

        private static Camera Open(string scene)
        {
            SceneKit.OpenForPicture(scene);
            Camera eye = Camera.main;
            foreach (Transform child in eye.transform) child.gameObject.SetActive(false);
            foreach (SurvivorView view in UnityEngine.Object.FindObjectsByType<SurvivorView>(FindObjectsInactive.Exclude)) view.gameObject.SetActive(false);
            // The scene file holds both lamps of every switch; the match shows one.
            foreach (string lamp in new[] { "Lamp Open 1", "Lamp Open 2" })
            {
                GameObject open = GameObject.Find(lamp);
                if (open != null) open.SetActive(false);
            }
            // Shown only while the rescue is on its way.
            GameObject zone = GameObject.Find("Rescue Zone");
            if (zone != null) zone.SetActive(false);
            Physics.SyncTransforms();
            return eye;
        }

        private static void Stage(Camera eye, Vector3 from, Vector3 to, float fieldOfView, float fog, Color haze)
        {
            eye.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            eye.fieldOfView = fieldOfView;
            RenderSettings.fogDensity = fog;
            RenderSettings.fogColor = haze;
        }

        private static void Lamp(Vector3 position, Vector3 direction, Color color, float intensity, float range, float angle, bool shadows)
        {
            var lamp = new GameObject("Key Art Lamp").AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.range = range;
            lamp.spotAngle = angle;
            lamp.innerSpotAngle = angle * 0.4f;
            lamp.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        // ---- Survivors

        private static string[] People() => AssetDatabase.FindAssets("PF_Body_ t:Prefab", new[] { BuildPaths.Prefabs }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal).ToArray();

        /// <summary>What one of the six is doing.</summary>
        private readonly struct Stance
        {
            public readonly WeaponId Weapon;
            public readonly bool Aims, Crouches, Reloads, Fires;
            /// <summary>Metres per second to his right and ahead of him.</summary>
            public readonly Vector2 Walk;

            public Stance(WeaponId weapon, bool aims = false, bool crouches = false, bool reloads = false, bool fires = false, float aside = 0f, float ahead = 0f) =>
                (Weapon, Aims, Crouches, Reloads, Fires, Walk) = (weapon, aims || fires, crouches, reloads, fires, new Vector2(aside, ahead));
        }

        private static readonly Stance[] s_Waiting =
        {
            new Stance(WeaponId.Rifle, aims: true), new Stance(WeaponId.Rifle, crouches: true), new Stance(WeaponId.Shotgun, aims: true),
            new Stance(WeaponId.Pistol), new Stance(WeaponId.Rifle, aims: true), new Stance(WeaponId.Shotgun)
        };

        /// <summary>"who": which of the six stands at each place; without it they stand in order.</summary>
        private static void Survivors((float, float, float)[] places, Stance[] stances = null, int[] who = null)
        {
            string[] people = People();
            MatchConfig config = BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig();
            for (int i = 0; i < places.Length && (who != null || i < people.Length); i++)
            {
                (float x, float z, float yaw) = places[i];
                var body = UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(people[(who != null ? who[i] : i) % people.Length])).GetComponent<SurvivorBody>();
                if (body == null) continue;
                Stance stance = (stances ?? s_Waiting)[i];
                bool pistol = stance.Weapon == WeaponId.Pistol;
                // Everybody at another moment of his step.
                int frames = 48 + i * 22;
                for (int f = 0; f < frames; f++)
                {
                    if (f == frames - 2 && stance.Fires) body.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.ShotFired, Param = (byte)stance.Weapon }, 0);
                    body.Animate(new SurvivorState
                    {
                        Grounded = true, Active = pistol ? WeaponSlot.Pistol : WeaponSlot.Primary, Aiming = stance.Aims, AdsProgress = stance.Aims ? 1f : 0f, Crouching = stance.Crouches,
                        Velocity = new Vector3(stance.Walk.x, 0f, stance.Walk.y),
                        // The new magazine is just on its way in.
                        Reloading = stance.Reloads, ReloadLeft = stance.Reloads ? config.Weapons[(int)stance.Weapon].reloadSeconds * 0.5f : 0f,
                        Primary = new WeaponState { Id = pistol ? WeaponId.Rifle : stance.Weapon, Magazine = 5 }, Pistol = new WeaponState { Id = WeaponId.Pistol, Magazine = 5 }
                    }, config, Vector3.zero, 1f / 60f);
                }
                Fresh(body.gameObject);
                body.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
                if (stance.Fires) MuzzleFlash(body.Muzzle, stance.Weapon, i);
            }
        }

        /// <summary>As CombatVfx shows it in its first frame, with the light it throws.</summary>
        private static void MuzzleFlash(Transform muzzle, WeaponId weapon, int turn)
        {
            const string vfx = BuildPaths.Root + "/Art/VFX/";
            weapon = weapon.Like();
            int kind = (int)(weapon == WeaponId.Smg ? WeaponId.Rifle : weapon) * CombatVfxArt.FlashShapes + turn % CombatVfxArt.FlashShapes;
            var flash = new GameObject("Key Art Flash");
            flash.transform.SetPositionAndRotation(muzzle.position, muzzle.rotation * Quaternion.Euler(0f, 0f, 70f * turn));
            flash.transform.localScale = Vector3.one * (weapon == WeaponId.Shotgun ? 0.36f : 0.26f);
            flash.AddComponent<MeshFilter>().sharedMesh = BuildPaths.Load<Mesh>(vfx + "MS_Vfx_Flash_" + kind + ".asset");
            var body = flash.AddComponent<MeshRenderer>();
            body.sharedMaterial = BuildPaths.Load<Material>(vfx + "M_Vfx_Flash.mat");
            body.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", CombatVfx.FlashColor(1f, 0f));
            body.SetPropertyBlock(block);
            var lamp = new GameObject("Key Art Muzzle Light").AddComponent<Light>();
            lamp.transform.position = muzzle.position + muzzle.forward * 0.25f;
            CombatVfx.SetUp(lamp);
        }

        // ---- Zombies

        private static string[] Bodies() => AssetDatabase.IsValidFolder(ZombieAssetImport.Bodies)
            ? AssetDatabase.FindAssets("MS_ t:Model", new[] { ZombieAssetImport.Bodies }).Select(AssetDatabase.GUIDToAssetPath).Where(path => !path.Contains("/Special_") && !path.Contains("/Headwear/")).OrderBy(path => path, StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();

        /// <summary>Puts the zombies of one picture on the ground, where there is room for them.</summary>
        private sealed class Horde
        {
            public readonly List<Vector3> Feet = new List<Vector3>();
            private readonly string _picture;
            private readonly System.Random _random;
            private readonly Cast _cast;
            private readonly Vector3 _eye;
            private readonly Quaternion _ahead;
            private readonly int _firstBody;

            public Horde(string picture, System.Random random, Transform eye, int firstBody)
            {
                (_picture, _random, _cast, _eye, _firstBody) = (picture, random, new Cast(random, eye.position), eye.position, firstBody);
                _ahead = Quaternion.Euler(0f, eye.eulerAngles.y, 0f);
            }

            /// <summary>Metres to the right of the eye and ahead of it, above the ground.</summary>
            public Vector3 Place(float right, float forward, float height = 0f) => new Vector3(_eye.x, height, _eye.z) + _ahead * new Vector3(right, 0f, forward);

            /// <summary>Those whose places were chosen by hand. Where something stands in the way they move a little.</summary>
            public void Front()
            {
                foreach (Actor actor in Fronts[_picture])
                {
                    int tries = 0;
                    while (tries < 60 && !Stand(Place(actor.Right + Range(_random, -0.015f, 0.015f) * tries, actor.Ahead + Range(_random, -0.015f, 0.015f) * tries), 0.5f, true, 0f, actor)) tries++;
                    if (tries == 60) Debug.LogWarning($"Picture {_picture}: no room for the one at {actor.Right}, {actor.Ahead}.");
                }
            }

            /// <param name="astray">So many degrees may he look past the eye.</param>
            public bool Stand(Vector3 foot, float apart, bool seen, float astray, Actor? actor = null)
            {
                if (Feet.Exists(other => (other - foot).sqrMagnitude < apart * apart)) return false;
                if (Physics.CheckCapsule(foot + Vector3.up * 0.5f, foot + Vector3.up * 1.6f, 0.3f, GameLayers.WorldMask)) return false;
                if (seen && Physics.Linecast(_eye, foot + Vector3.up * 1.4f, GameLayers.WorldMask)) return false;
                Vector3 toEye = _eye - foot;
                float yaw = Mathf.Atan2(toEye.x, toEye.z) * Mathf.Rad2Deg + (actor?.Past ?? Range(_random, -astray, astray));
                // Every one another body, as long as there are enough of them.
                Zombie(actor != null ? _cast.Chosen(foot, actor.Value) : _cast.Any(foot), Feet.Count + _firstBody, foot, yaw, actor != null ? 1f : Range(_random, 0.95f, 1.05f));
                Feet.Add(foot);
                return true;
            }
        }

        private static readonly Dictionary<string, Material> s_Skins = new Dictionary<string, Material>();

        private static void Zombie(RigPose pose, int which, Vector3 foot, float yaw, float scale)
        {
            string[] bodies = Bodies();
            if (bodies.Length == 0) return;
            string path = bodies[which % bodies.Length];
            GameObject body = UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(path));
            var rig = new ZombieRig(body, ZombieRig.Rocketbox);
            float ankle = rig.Position(BodyJoint.LeftFoot).y, toe = rig.Position(BodyJoint.LeftToes).y;
            rig.Apply(pose);
            // Whoever runs or bends his knees may float or sink a little; the lower foot belongs on the ground.
            float low = Mathf.Min(Mathf.Min(rig.Position(BodyJoint.LeftFoot).y, rig.Position(BodyJoint.RightFoot).y) - ankle, Mathf.Min(rig.Position(BodyJoint.LeftToes).y, rig.Position(BodyJoint.RightToes).y) - toe);
            Material skin = Skin(path, s_Dressed++ % 3);
            // The files hold every level of detail; the picture wants the first. Without the groups: they would choose one of those
            // switched off below, and whoever stands more than ten metres away would not be there.
            foreach (LODGroup group in body.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(group);
            foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.Contains("LOD") && !renderer.name.EndsWith("LOD0", StringComparison.Ordinal)) renderer.enabled = false;
                renderer.sharedMaterials = Enumerable.Repeat(skin, renderer.sharedMaterials.Length).ToArray();
            }
            Fresh(body);
            body.transform.SetPositionAndRotation(foot + Vector3.down * (low * scale), Quaternion.Euler(0f, yaw, 0f));
            body.transform.localScale *= scale;
        }

        private static int s_Dressed;

        /// <summary>The game's own zombie material reads its poses from a buffer, so a posed body needs an ordinary one.</summary>
        private static Material Skin(string model, int outfit)
        {
            string key = model + outfit;
            if (s_Skins.TryGetValue(key, out Material skin) && skin != null) return skin;
            string stem = Path.GetDirectoryName(model).Replace('\\', '/') + "/T_" + Path.GetFileNameWithoutExtension(model).Substring(3);
            skin = new Material(BuildPaths.Load<Shader>("Assets/GameZombie/Art/Shaders/Weapons/GZ_BodyLit.shader"));
            skin.SetTexture("_BaseMap", (outfit > 0 ? AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_BC_" + "ABC"[outfit] + ".png") : null) ?? AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_BC.png"));
            skin.SetColor("_BaseColor", new Color(0.62f, 0.66f, 0.6f));
            skin.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(stem + "_N.png"));
            skin.EnableKeyword("_NORMALMAP");
            skin.SetFloat("_Smoothness", 0.25f);
            skin.SetFloat("_AlphaClip", 1f);
            skin.SetFloat("_Cutoff", 0.4f);
            skin.SetFloat("_Cull", (float)CullMode.Off);
            skin.EnableKeyword("_ALPHATEST_ON");
            skin.renderQueue = (int)RenderQueue.AlphaTest;
            s_Skins[key] = skin;
            return skin;
        }

        /// <summary>Outside play mode a skinned mesh keeps its old shape unless told otherwise. The lamps of the level have to know of it too.</summary>
        private static void Fresh(GameObject body)
        {
            LampCasts.Enter(body.transform);
            foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.forceMatrixRecalculationPerRender = true;
                skin.updateWhenOffscreen = true;
            }
        }

        // ---- Picture

        private static void Shoot(Camera eye, string path)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            eye.targetTexture = target;
            // Probe streaming and the temporal upscaler need several frames to settle.
            for (int i = 0; i < 32; i++) RenderPipeline.SubmitRenderRequest(eye, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            File.WriteAllBytes(path, picture.EncodeToPNG());
            RenderTexture.active = null;
            eye.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(picture);
            UnityEngine.Object.DestroyImmediate(target);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096;
            TextureImporterPlatformSettings windows = importer.GetPlatformTextureSettings("Standalone");
            windows.overridden = true;
            windows.maxTextureSize = 4096;
            windows.format = TextureImporterFormat.BC7;
            importer.SetPlatformTextureSettings(windows);
            importer.SaveAndReimport();
        }
    }
}
