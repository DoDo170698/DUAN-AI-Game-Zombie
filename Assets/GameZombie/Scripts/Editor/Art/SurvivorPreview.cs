using System;
using System.Collections.Generic;
using System.IO;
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
    /// Pictures of the survivors in every state without playing. Run in batch mode with -executeMethod
    /// GameZombie.Editor.SurvivorPreview.Run; pictures go to .tmp/shots/G6b/preview.
    /// </summary>
    public static class SurvivorPreview
    {
        private const string Folder = ".tmp/shots/G6b/preview";
        private const int Width = 400, Height = 520, Columns = 8;
        private const float Step = 1f / 60f;

        /// <summary>A move with this name strikes one second and 1.6 seconds after it began.</summary>
        private const string Blows = "blows";

        private delegate void Change(ref SurvivorState s, float t);

        public static void RebuildAndRun()
        {
            PrefabBuilder.Build();
            AssetDatabase.SaveAssets();
            Run();
            InLevel();
        }

        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            MatchConfig config = BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.5f);
            Light key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.5f;
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(48f, 150f, 0f);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.localScale = new Vector3(20f, 0.1f, 20f);
            floor.transform.position = new Vector3(0f, -0.05f, 0f);
            Camera eye = SceneKit.MainCamera();
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0.3f, 0.33f, 0.38f);
            eye.fieldOfView = 34f;

            var moves = new List<(string Name, float Seconds, WeaponId Weapon, Change Change)>();
            foreach (WeaponId weapon in new[] { WeaponId.Rifle, WeaponId.Shotgun, WeaponId.Pistol, WeaponId.Smg })
            {
                moves.Add(("low", 1f, weapon, (ref SurvivorState s, float t) => { }));
                moves.Add(("ready", 0.4f, weapon, (ref SurvivorState s, float t) => s.Aiming = true));
                moves.Add(("aim", 0.5f, weapon, (ref SurvivorState s, float t) => { s.Aiming = true; s.AdsProgress = 1f; }));
                moves.Add(("up", 0.5f, weapon, (ref SurvivorState s, float t) => { s.Aiming = true; s.AdsProgress = 1f; s.Pitch = -40f; }));
                moves.Add(("down", 0.5f, weapon, (ref SurvivorState s, float t) => { s.Aiming = true; s.AdsProgress = 1f; s.Pitch = 35f; }));
                moves.Add(("reload", 0.75f, weapon, (ref SurvivorState s, float t) =>
                {
                    s.Aiming = true;
                    s.Reloading = true;
                    s.ReloadLeft = weapon == WeaponId.Shotgun ? config.Weapons[(int)weapon].reloadPerShellSeconds * 0.5f : config.Weapons[(int)weapon].reloadSeconds * 0.65f;
                }));
                moves.Add(("walk", 1.2f, weapon, (ref SurvivorState s, float t) => { s.Velocity = Vector3.forward * 4f; s.Aiming = true; }));
                moves.Add(("sprint", 1.31f, weapon, (ref SurvivorState s, float t) => s.Velocity = Vector3.forward * 6f));
            }
            moves.Add(("low", 1f, WeaponId.Machete, (ref SurvivorState s, float t) => { }));
            moves.Add(("ready", 0.4f, WeaponId.Machete, (ref SurvivorState s, float t) => s.Aiming = true));
            moves.Add(("walk", 1.2f, WeaponId.Machete, (ref SurvivorState s, float t) => s.Velocity = Vector3.forward * 4f));
            moves.Add(("sprint", 1.31f, WeaponId.Machete, (ref SurvivorState s, float t) => s.Velocity = Vector3.forward * 6f));
            foreach (float after in new[] { 0.034f, 0.067f, 0.1f, 0.4f, 0.65f, 0.67f, 0.7f, 0.9f })
                moves.Add((Blows, 1f + after, WeaponId.Machete, (ref SurvivorState s, float t) => { }));
            moves.Add(("left", 1.2f, WeaponId.Rifle, (ref SurvivorState s, float t) => { s.Velocity = Vector3.left * 3f; s.Aiming = true; }));
            moves.Add(("back", 1.2f, WeaponId.Rifle, (ref SurvivorState s, float t) => { s.Velocity = Vector3.back * 3f; s.Aiming = true; }));
            moves.Add(("crouch", 0.6f, WeaponId.Rifle, (ref SurvivorState s, float t) => { s.Crouching = true; s.Aiming = true; }));
            moves.Add(("crouchwalk", 1.1f, WeaponId.Rifle, (ref SurvivorState s, float t) => { s.Crouching = true; s.Velocity = Vector3.forward * 2f; }));
            moves.Add(("revive", 1.5f, WeaponId.Rifle, (ref SurvivorState s, float t) => s.Action = HoldAction.Revive));
            moves.Add(("heal", 1f, WeaponId.Shotgun, (ref SurvivorState s, float t) => s.Action = HoldAction.HealSelf));
            moves.Add(("air", 0.5f, WeaponId.Rifle, (ref SurvivorState s, float t) => s.Grounded = false));
            moves.Add(("turned", 0.3f, WeaponId.Rifle, (ref SurvivorState s, float t) => { s.Yaw = 45f; s.Aiming = true; }));
            moves.Add(("falling", 0.7f, WeaponId.Rifle, Downed));
            moves.Add(("falling", 1.2f, WeaponId.Rifle, Downed));
            moves.Add(("downed", 4f, WeaponId.Rifle, Downed));
            moves.Add(("downed up", 4f, WeaponId.Rifle, (ref SurvivorState s, float t) => { Downed(ref s, t); s.Pitch = -25f; }));
            moves.Add(("dead", 4f, WeaponId.Rifle, (ref SurvivorState s, float t) => s.Life = LifeState.Dead));
            moves.Add(("rising", 3.4f, WeaponId.Rifle, (ref SurvivorState s, float t) => { if (t < 3f) Downed(ref s, t); }));
            moves.Add(("rising", 3.8f, WeaponId.Rifle, (ref SurvivorState s, float t) => { if (t < 3f) Downed(ref s, t); }));
            moves.Add(("low", 1f, WeaponId.Shotgun, (ref SurvivorState s, float t) => { }));

            foreach (string person in SurvivorArtBuilder.Present)
            {
                int rows = (moves.Count + Columns - 1) / Columns;
                foreach ((string side, Vector3 from) in new[] { ("front", new Vector3(-1.9f, 1.5f, 2.9f)), ("side", new Vector3(3.5f, 1.3f, 0.2f)) })
                {
                    var sheet = new Texture2D(Width * Columns, Height * rows, TextureFormat.RGB24, false);
                    for (int i = 0; i < moves.Count; i++)
                    {
                        (string name, float seconds, WeaponId weapon, Change change) = moves[i];
                        SurvivorBody body = Pose(person, weapon, seconds, change, config, name == Blows);
                        eye.transform.position = from;
                        eye.transform.LookAt(new Vector3(0f, 0.85f, 0f));
                        Shoot(eye, sheet, i % Columns * Width, (rows - 1 - i / Columns) * Height);
                        UnityEngine.Object.DestroyImmediate(body.gameObject);
                    }
                    File.WriteAllBytes(Folder + "/" + person + "_" + side + ".png", sheet.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(sheet);
                }
            }
            Debug.Log("Survivor pictures written.");
        }

        /// <summary>The team in the light of the level: near, at 6 m and at 20 m from the first spawn. Leaves the scene unsaved.</summary>
        public static void InLevel()
        {
            Directory.CreateDirectory(Folder);
            MatchConfig config = BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig();
            SceneKit.OpenForPicture(BuildPaths.LevelScene);
            var level = UnityEngine.Object.FindAnyObjectByType<LevelDefinition>();
            Camera eye = Camera.main;
            foreach (Transform child in eye.transform) child.gameObject.SetActive(false);
            SpawnPose start = level.SurvivorSpawns[0];
            Quaternion ahead = Quaternion.Euler(0f, start.Yaw, 0f);
            string[] people = SurvivorArtBuilder.Present;
            Change[] changes =
            {
                (ref SurvivorState s, float t) => { }, (ref SurvivorState s, float t) => { s.Aiming = true; s.AdsProgress = 1f; }, Downed,
                (ref SurvivorState s, float t) => s.Action = HoldAction.Revive, (ref SurvivorState s, float t) => { s.Velocity = Vector3.forward * 6f; }, (ref SurvivorState s, float t) => { s.Active = WeaponSlot.Pistol; s.Aiming = true; }
            };
            foreach ((string name, float distance) in new[] { ("near", 3f), ("middle", 6f), ("far", 20f) })
            {
                var bodies = new List<GameObject>();
                for (int i = 0; i < changes.Length; i++)
                {
                    SurvivorBody body = Pose(people[i % people.Length], i == 1 ? WeaponId.Shotgun : WeaponId.Rifle, 4f, changes[i], config);
                    Vector3 place = start.Position + ahead * new Vector3((i - 2.5f) * Mathf.Max(0.75f, distance * 0.16f), 0f, distance);
                    if (Physics.Raycast(place + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 4f, GameLayers.WorldMask)) place = ground.point;
                    body.transform.SetPositionAndRotation(place, ahead * Quaternion.Euler(0f, 150f, 0f));
                    bodies.Add(body.gameObject);
                }
                eye.transform.SetPositionAndRotation(start.Position + Vector3.up * 1.62f, ahead * Quaternion.Euler(distance < 4f ? 14f : 4f, 0f, 0f));
                eye.fieldOfView = 60f;
                var picture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                Shoot(eye, picture, 0, 0, 1920, 1080);
                File.WriteAllBytes(Folder + "/level_" + name + ".png", picture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(picture);
                foreach (GameObject body in bodies) UnityEngine.Object.DestroyImmediate(body);
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Debug.Log("Pictures of the team in the level written.");
        }

        private static void Downed(ref SurvivorState s, float t)
        {
            s.Life = LifeState.Downed;
            s.Active = WeaponSlot.Pistol;
        }

        private static SurvivorBody Pose(string person, WeaponId weapon, float seconds, Change change, MatchConfig config, bool strikes = false)
        {
            int blows = 0;
            var body = UnityEngine.Object.Instantiate(BuildPaths.Load<GameObject>(SurvivorArtBuilder.PrefabPath(person))).GetComponent<SurvivorBody>();
            foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            LampCasts.Enter(body.transform);
            for (float t = 0f; t < seconds; t += Step)
            {
                var s = new SurvivorState
                {
                    Grounded = true, Active = weapon == WeaponId.Pistol ? WeaponSlot.Pistol : WeaponSlot.Primary,
                    Primary = new WeaponState { Id = weapon == WeaponId.Pistol ? WeaponId.Rifle : weapon, Magazine = 5 }, Pistol = new WeaponState { Id = WeaponId.Pistol, Magazine = 5 }
                };
                change(ref s, t);
                if (strikes && t >= 1f + 0.6f * blows)
                {
                    blows++;
                    body.OnGameplayEvent(new GameplayEvent { Type = GameplayEventType.ShotFired, Param = (byte)weapon }, 0);
                }
                body.Animate(s, config, Vector3.zero, Step);
            }
            return body;
        }

        private static void Shoot(Camera eye, Texture2D sheet, int x, int y, int width = Width, int height = Height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            eye.targetTexture = target;
            for (int i = 0; i < 3; i++) eye.Render();
            RenderTexture.active = target;
            sheet.ReadPixels(new Rect(0, 0, width, height), x, y);
            sheet.Apply();
            RenderTexture.active = null;
            eye.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
