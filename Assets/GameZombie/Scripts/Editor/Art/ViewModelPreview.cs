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

namespace GameZombie.Editor
{
    /// <summary>
    /// Pictures and numbers of the first-person guns without playing: at the hip, aimed, firing, through the reload, running
    /// and shoving, with a shock in the arms and thrown by a blow; of a blade through two blows. Run in batch mode with -executeMethod GameZombie.Editor.ViewModelPreview.Run (or RebuildAndRun, or
    /// BuildAllAndRun). Everything goes to .tmp/shots/fpv; measure.json holds the numbers (ViewModelReport).
    /// To compare poses in one start of the Editor, put files like .tmp/fpv/variants/Rifle-lower.json there, each with fields
    /// of ViewModelRig that replace those of the prefab: {"_hipPosition":{"x":0.28,"y":-0.17,"z":0.4},"_hipFieldOfView":44}
    /// </summary>
    public static class ViewModelPreview
    {
        private const string Folder = ".tmp/shots/fpv", Variants = ".tmp/fpv/variants";
        private const int Width = 1920, Height = 1080;
        private const float FrameSeconds = 1f / 60f;

        private struct Frame
        {
            public string Name;
            public ViewModelPose Pose;
            public float FieldOfView, Aim;
            public bool Flash;
        }

        [Serializable]
        private sealed class Reports { public List<ViewModelReport> reports = new List<ViewModelReport>(); }

        public static void BuildAllAndRun()
        {
            ProjectBuilder.BuildAll();
            Run();
        }

        public static void RebuildAndRun()
        {
            ConfigBuilder.CreateMissing();
            VfxArtBuilder.Build();
            PrefabBuilder.Build();
            AssetDatabase.SaveAssets();
            Run();
        }

        public static void Run()
        {
            Studio();
            InLevel();
        }

        /// <summary>In even light: all poses with their numbers, and the variants.</summary>
        public static void Studio()
        {
            Directory.CreateDirectory(Folder);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.36f, 0.42f);
            Light key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.6f;
            key.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            Camera eye = SceneKit.MainCamera();
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0.32f, 0.35f, 0.4f);
            Transform view = new GameObject("View").transform;

            MatchConfig config = BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig();
            GameFeelConfig feel = BuildPaths.Load<GameFeelConfigAsset>(ConfigBuilder.FeelAsset).Values;
            var measure = new ViewModelMeasure();
            var all = new Reports();
            foreach (WeaponId weapon in Weapons())
            {
                ViewModelRig rig = Take(weapon, view);
                List<Frame> frames = Frames(rig, weapon, config, feel);
                Shoot(eye, rig, weapon, view, frames, Folder + "/" + weapon);
                WeaponConfig stats = config.Weapons[(int)weapon];
                foreach (Frame frame in frames) all.reports.Add(Report(measure, rig, weapon, frame, view, stats, feel));
                UnityEngine.Object.DestroyImmediate(rig.gameObject);
            }
            if (Directory.Exists(Variants))
                foreach (string file in Directory.GetFiles(Variants, "*.json"))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    var weapon = (WeaponId)Enum.Parse(typeof(WeaponId), name.Split('-')[0]);
                    ViewModelRig rig = Take(weapon, view);
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(file), rig);
                    List<Frame> frames = Frames(rig, weapon, config, feel);
                    Shoot(eye, rig, weapon, view, frames, Folder + "/variant-" + name);
                    foreach (Frame frame in frames)
                    {
                        ViewModelReport report = Report(measure, rig, weapon, frame, view, config.Weapons[(int)weapon], feel);
                        report.weapon = name;
                        all.reports.Add(report);
                    }
                    UnityEngine.Object.DestroyImmediate(rig.gameObject);
                }
            File.WriteAllText(Folder + "/measure.json", JsonUtility.ToJson(all, true));
            Debug.Log("View model pictures and numbers written.");
        }

        /// <summary>In the light of the level, with people standing at 6 and at 15 m. Leaves the scene unsaved.</summary>
        public static void InLevel()
        {
            Directory.CreateDirectory(Folder);
            MatchConfig config = BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig();
            GameFeelConfig feel = BuildPaths.Load<GameFeelConfigAsset>(ConfigBuilder.FeelAsset).Values;
            EditorSceneManager.OpenScene(BuildPaths.LevelScene, OpenSceneMode.Single);
            SpawnPose start = UnityEngine.Object.FindAnyObjectByType<LevelDefinition>().SurvivorSpawns[0];
            Camera eye = Camera.main;
            foreach (Transform child in eye.transform) child.gameObject.SetActive(false);
            Transform view = new GameObject("View").transform;
            Quaternion ahead = Quaternion.Euler(0f, start.Yaw, 0f);
            Vector3 mark = Vector3.zero;
            foreach ((float side, float distance) in new[] { (-1.1f, 6f), (0f, 15f) })
            {
                var body = UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(SurvivorArtBuilder.PrefabPath(SurvivorArtBuilder.Present[0]))).GetComponent<SurvivorBody>();
                foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                Vector3 place = start.Position + ahead * new Vector3(side, 0f, distance);
                if (Physics.Raycast(place + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 4f, GameLayers.WorldMask)) place = ground.point;
                var state = new SurvivorState { Grounded = true, Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 5 }, Pistol = new WeaponState { Id = WeaponId.Pistol, Magazine = 5 } };
                for (int i = 0; i < 30; i++) body.Animate(state, config, Vector3.zero, FrameSeconds);
                body.transform.SetPositionAndRotation(place, ahead * Quaternion.Euler(0f, 160f, 0f));
                mark = place + Vector3.up * 1.3f;
            }
            Vector3 eyes = start.Position + Vector3.up * 1.62f;
            view.SetPositionAndRotation(eyes, Quaternion.LookRotation(mark - eyes));
            foreach (WeaponId weapon in Weapons())
            {
                ViewModelRig rig = Take(weapon, view);
                foreach (Frame frame in Frames(rig, weapon, config, feel))
                {
                    if (frame.Name.StartsWith("reload") && frame.Name != "reload 2") continue;
                    Texture2D picture = Picture(eye, rig, weapon, view, frame, Width, Height, light: true);
                    File.WriteAllBytes(Folder + "/level-" + weapon + "-" + frame.Name.Replace(' ', '-') + ".png", picture.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(picture);
                }
                UnityEngine.Object.DestroyImmediate(rig.gameObject);
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Debug.Log("View model pictures in the level written.");
        }

        // ---------------------------------------------------------------------------------------------- poses

        /// <summary>All, or those named in GZ_WEAPONS: "Sniper,Axe".</summary>
        private static IEnumerable<WeaponId> Weapons()
        {
            string wanted = Environment.GetEnvironmentVariable("GZ_WEAPONS");
            return ((WeaponId[])Enum.GetValues(typeof(WeaponId))).Where(WeaponArtBuilder.HasModel).Where(weapon => string.IsNullOrEmpty(wanted) || wanted.Split(',').Contains(weapon.ToString()));
        }

        private static ViewModelRig Take(WeaponId weapon, Transform view)
        {
            view.localScale = Vector3.one;
            var gun = (GameObject)PrefabUtility.InstantiatePrefab(BuildPaths.Load<GameObject>(PrefabBuilder.ViewModels[(int)weapon]), view);
            // All pictures are taken in one frame, and skinning normally happens once per frame.
            gun.GetComponentInChildren<SkinnedMeshRenderer>().forceMatrixRecalculationPerRender = true;
            return gun.GetComponent<ViewModelRig>();
        }

        /// <summary>The same poses as WeaponViewModel shows, at fixed moments.</summary>
        private static List<Frame> Frames(ViewModelRig rig, WeaponId weapon, MatchConfig config, GameFeelConfig feel)
        {
            WeaponConfig stats = config.Weapons[(int)weapon];
            float wide = config.Survivor.baseFieldOfView, narrow = feel.adsFieldOfView;
            var frames = new List<Frame>();
            void Add(string name, ViewModelPose pose, float aim = 0f, bool flash = false) =>
                frames.Add(new Frame { Name = name, Pose = pose, Aim = aim, FieldOfView = aim > 0.5f ? narrow : wide, Flash = flash });

            if (rig.OneHanded)
            {
                Blows(rig, (name, pose) => Add(name, pose));
                Reeling(rig, (name, pose) => Add(name, pose));
                return frames;
            }
            Add("hip", ViewModelMeasure.HipPose(rig));
            Add("aim", ViewModelMeasure.AimPose(rig), 1f);

            foreach (float aim in new[] { 0f, 1f })
            {
                var kick = new WeaponViewModel.Spring();
                var turn = new WeaponViewModel.Spring();
                WeaponViewModel.Throw(rig, feel.weaponKickback, aim, new Vector3(0.6f, 0.6f, 0.6f), ref kick, ref turn);
                for (int i = 0; i < 6; i++) WeaponViewModel.StepKick(ref kick, ref turn, FrameSeconds / 3f);
                ViewModelPose pose = ViewModelMeasure.Shot(rig, kick, turn, stats.recoilPitch * stats.recoilAdsMultiplier * 0.75f, rig.Magnification(narrow, 1f));
                if (aim < 0.5f)
                {
                    pose = ViewModelMeasure.HipPose(rig);
                    pose.Position += kick.Value;
                    pose.Rotation *= Quaternion.Euler(turn.Value);
                }
                Add(aim < 0.5f ? "hip fire" : "aim fire", pose, aim, flash: true);
            }

            float[] moments = rig.ShellByShell ? new[] { 0.1f, 0.35f, 0.6f, 0.82f } : new[] { 0.12f, 0.3f, 0.52f, 0.74f };
            for (int i = 0; i < moments.Length; i++) Add("reload " + (i + 1), ViewModelMeasure.ReloadPose(rig, stats, moments[i]));

            Add("run", Running(rig));
            ViewModelPose push = ViewModelMeasure.HipPose(rig);
            WeaponViewModel.Push(ref push, 0.3f, 1f);
            Add("shove", push);
            Reeling(rig, (name, pose) => Add(name, pose));
            return frames;
        }

        /// <summary>A shock, and thrown back and to the right: in the air and right after it.</summary>
        private static void Reeling(ViewModelRig rig, Action<string, ViewModelPose> add)
        {
            var shock = new ShockTremor();
            shock.Start();
            shock.Step(0.06f);
            ViewModelPose clenched = ViewModelMeasure.HipPose(rig);
            shock.Clench(ref clenched, 1f);
            add("shock", clenched);
            foreach ((string name, Vector3 way) in new[] { ("back", Vector3.back), ("right", Vector3.right) })
            {
                var stagger = new Stagger();
                stagger.Throw(way, 3f);
                foreach (float seconds in new[] { 0.16f, 0.28f })
                {
                    stagger.Step(seconds);
                    ViewModelPose pose = ViewModelMeasure.HipPose(rig);
                    stagger.Fling(ref pose, 0f, 0f, 1f);
                    add("thrown " + name + (seconds < 0.2f ? " 160 ms" : " 440 ms"), pose);
                }
            }
        }

        private static ViewModelPose Running(ViewModelRig rig)
        {
            ViewModelPose run = ViewModelMeasure.HipPose(rig);
            run.Position += rig.RunShift;
            run.Rotation *= rig.RunTurn;
            return run;
        }

        /// <summary>Two blows as fast as the weapon allows, and the way home.</summary>
        private static void Blows(ViewModelRig rig, Action<string, ViewModelPose> add)
        {
            const int between = 36, home = 66;
            var cut = new BladeSwing();
            ViewModelPose Next()
            {
                ViewModelPose pose = ViewModelMeasure.HipPose(rig);
                cut.Step(FrameSeconds);
                WeaponViewModel.Swing(rig, ref cut, ref pose);
                return pose;
            }
            add("hip", Next());
            add("run", Running(rig));
            for (int blow = 1; blow <= 2; blow++)
            {
                cut.Start();
                for (int picture = 1; picture <= (blow == 1 ? between : home); picture++)
                {
                    ViewModelPose pose = Next();
                    if (picture <= 8 || picture % 12 == 0) add("cut " + blow + " " + picture * 1000 / 60 + " ms", pose);
                }
            }
        }

        private static ViewModelReport Report(ViewModelMeasure measure, ViewModelRig rig, WeaponId weapon, in Frame frame, Transform view, WeaponConfig stats, GameFeelConfig feel)
        {
            ViewModelReport report = measure.Measure(rig, frame.Pose, view, frame.FieldOfView, frame.Aim);
            report.weapon = weapon.ToString();
            report.pose = frame.Name;
            if (frame.Name == "aim fire") report.hiddenSeconds = measure.HiddenSeconds(rig, stats, feel, view, out _);
            return report;
        }

        // ------------------------------------------------------------------------------------------- pictures

        /// <summary>One sheet with every pose and four close looks at the hands; hip and aim also at full size.</summary>
        private static void Shoot(Camera eye, ViewModelRig rig, WeaponId weapon, Transform view, List<Frame> frames, string path)
        {
            const int width = Width / 2, height = Height / 2, columns = 4;
            int rows = (frames.Count + 4 + columns - 1) / columns;
            var sheet = new Texture2D(width * columns, height * rows, TextureFormat.RGB24, false);
            void Paste(Texture2D picture, int cell)
            {
                sheet.SetPixels32(cell % columns * width, (rows - 1 - cell / columns) * height, width, height, picture.GetPixels32());
                UnityEngine.Object.DestroyImmediate(picture);
            }
            for (int i = 0; i < frames.Count; i++) Paste(Picture(eye, rig, weapon, view, frames[i], width, height, light: false), i);
            for (int i = 0; i < 2; i++)
            {
                Texture2D large = Picture(eye, rig, weapon, view, frames[i], Width, Height, light: false);
                File.WriteAllBytes(path + "-" + frames[i].Name + ".png", large.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(large);
            }
            // The hands from the left, the right, above and below, at true proportions.
            Quaternion[] sides = { Quaternion.Euler(8f, 90f, 0f), Quaternion.Euler(8f, -90f, 0f), Quaternion.Euler(75f, 0f, 0f), Quaternion.Euler(-50f, 60f, 0f) };
            WeaponViewModel.Draw(rig, frames[0].Pose, view, 1f);
            Vector3 middle = view.TransformPoint(rig.HipPosition + new Vector3(0f, 0.03f, 0.16f));
            for (int i = 0; i < sides.Length; i++)
                Paste(Render(eye, middle - sides[i] * Vector3.forward * 0.25f, sides[i], 48f, width, height), frames.Count + i);
            sheet.Apply();
            File.WriteAllBytes(path + ".png", sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
        }

        private static Texture2D Picture(Camera eye, ViewModelRig rig, WeaponId weapon, Transform view, in Frame frame, int width, int height, bool light)
        {
            WeaponViewModel.Draw(rig, frame.Pose, view, rig.Magnification(frame.FieldOfView, frame.Aim));
            eye.transform.SetPositionAndRotation(view.position, view.rotation);
            eye.fieldOfView = frame.FieldOfView;
            GameObject flash = frame.Flash ? Flash(eye, rig, weapon, frame.Aim, light) : null;
            Texture2D picture = Render(eye, view.position, view.rotation, frame.FieldOfView, width, height);
            if (flash != null) UnityEngine.Object.DestroyImmediate(flash);
            return picture;
        }

        /// <summary>The largest flash of CombatVfx in its first frame.</summary>
        private static GameObject Flash(Camera eye, ViewModelRig rig, WeaponId weapon, float aim, bool light)
        {
            weapon = weapon.Like() == WeaponId.Smg ? WeaponId.Rifle : weapon.Like();
            var root = new GameObject("Flash");
            var shape = new GameObject("Shape");
            shape.transform.SetParent(root.transform, false);
            int mesh = aim > 0.5f ? CombatVfxArt.SideFlash : (int)weapon * CombatVfxArt.FlashShapes;
            shape.AddComponent<MeshFilter>().sharedMesh = BuildPaths.Load<Mesh>(WeaponAssetImport.Vfx + "/MS_Vfx_Flash_" + mesh + ".asset");
            var body = shape.AddComponent<MeshRenderer>();
            body.sharedMaterial = BuildPaths.Load<Material>(WeaponAssetImport.Vfx + "/M_Vfx_Flash.mat");
            var color = new MaterialPropertyBlock();
            color.SetColor("_BaseColor", CombatVfx.FlashColor(0.6f, aim));
            body.SetPropertyBlock(color);
            (Vector3 place, float width) = CombatVfx.OwnFlash(eye, weapon, rig.Muzzle.position, aim);
            shape.transform.SetPositionAndRotation(place, rig.Muzzle.rotation * Quaternion.Euler(0f, 0f, aim > 0.5f ? 4f : 20f));
            shape.transform.localScale = Vector3.one * width;
            if (!light) return root;
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            var beam = new GameObject("Beam").AddComponent<Light>();
            lamp.transform.SetParent(root.transform, false);
            beam.transform.SetParent(root.transform, false);
            CombatVfx.SetUp(lamp);
            CombatVfx.SetUpBeam(beam);
            CombatVfx.PlaceOwnLights(lamp, beam, eye.transform.position, eye.transform.forward, 100f);
            return root;
        }

        private static Texture2D Render(Camera eye, Vector3 position, Quaternion rotation, float fieldOfView, int width, int height)
        {
            eye.transform.SetPositionAndRotation(position, rotation);
            eye.fieldOfView = fieldOfView;
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            eye.targetTexture = target;
            // The first frame of a new view has no history and no loaded mip levels yet.
            for (int i = 0; i < 6; i++) eye.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            eye.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(target);
            return picture;
        }
    }
}
