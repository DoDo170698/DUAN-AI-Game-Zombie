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

namespace GameZombie.Editor
{
    /// <summary>
    /// The five pictures behind the loading screen, one for each piece of the way. All are built alike: the horde runs straight at
    /// the eye, one or two of the six fire past it from the rim of the picture, a hand lamp from behind the eye lights the faces, a
    /// cold lamp behind the first rows cuts them out. The lower left stays dark: the words stand there.
    /// </summary>
    public static partial class KeyArt
    {
        private const string StageRecord = Folder + "/Stages.json", StageSource = Scripts + "KeyArtStages.cs";
        private const float StageView = 60f, EyeHeight = 1.5f, LookUp = 0.05f, Apart = 0.7f, Behind = 2f;
        private const int Middle = 9;
        private static readonly Color Edge = new Color(0.55f, 0.74f, 1f), HandLamp = new Color(1f, 0.95f, 0.86f), Fire = new Color(1f, 0.55f, 0.2f), Tube = new Color(0.8f, 1f, 0.86f), Flood = new Color(0.82f, 0.91f, 1f), Headlamp = new Color(1f, 0.93f, 0.78f);

        private readonly struct Bulb
        {
            public readonly Vector3 Position, Direction;
            public readonly Color Color;
            public readonly float Intensity, Range, Angle;
            public readonly bool Shadows;

            public Bulb(float x, float y, float z, float dx, float dy, float dz, Color color, float intensity, float range, float angle, bool shadows) =>
                (Position, Direction, Color, Intensity, Range, Angle, Shadows) = (new Vector3(x, y, z), new Vector3(dx, dy, dz), color, intensity, range, angle, shadows);
        }

        private sealed class Shot
        {
            public string Name, Scene;
            /// <summary>x and z of the eye and of what it looks at.</summary>
            public Vector2 From, To;
            public float Fog;
            public Color Haze;
            public int Zombies, Seed;
            /// <summary>Where the rest of the crowd stands: x and z from, x and z to.</summary>
            public Rect[] Crowd;
            /// <summary>Which of the six; to the right, ahead, and how far he turns to the right of where the eye looks.</summary>
            public (int, float, float, float)[] People;
            public Stance[] Stances;
            public Bulb[] Lamps;
        }

        private static Rect Area(float left, float right, float near, float far) => Rect.MinMaxRect(left, near, right, far);

        private static readonly Shot[] s_Shots =
        {
            new Shot
            {
                // The alley is as wide as three of them.
                Name = "P01_HemGap", Scene = StageLayout.P01P02, From = new Vector2(0.1f, 27f), To = new Vector2(0f, 42f), Fog = 0.034f, Haze = new Color(0.15f, 0.14f, 0.13f),
                Zombies = 24, Seed = 101,
                Crowd = new[] { Area(-1.7f, 1.7f, 36f, 41.8f), Area(-1.7f, 1.7f, 43f, 50f) },
                People = new[] { (1, -1.2f, 1.55f, 12f) }, Stances = new[] { new Stance(WeaponId.Rifle, fires: true) },
                Lamps = new[] { new Bulb(0f, 3f, 49f, 0f, -0.12f, -1f, new Color(1f, 0.8f, 0.52f), 240f, 24f, 110f, true), new Bulb(6f, 2.6f, 40f, -1f, -0.15f, 0f, new Color(1f, 0.7f, 0.38f), 120f, 12f, 90f, true) }
            },
            new Shot
            {
                // Out of the lane between the stalls and around them.
                Name = "P02_SanCho", Scene = StageLayout.P01P02, From = new Vector2(-1.75f, 71.4f), To = new Vector2(-1.75f, 103.4f), Fog = 0.022f, Haze = new Color(0.11f, 0.15f, 0.15f),
                Zombies = 32, Seed = 102,
                Crowd = new[] { Area(-4.5f, 1.2f, 80f, 98f), Area(-13f, 9f, 80f, 100f) },
                People = new[] { (2, -1.35f, 1.5f, 10f), (4, 1.5f, 1.45f, -10f) }, Stances = new[] { new Stance(WeaponId.Shotgun, fires: true), new Stance(WeaponId.Smg, aims: true) },
                Lamps = new[] { new Bulb(-1f, 3.2f, 104f, 0f, -0.1f, -1f, Tube, 300f, 36f, 120f, true), new Bulb(-14f, 3.2f, 96f, 0.6f, -0.25f, -1f, Tube, 120f, 22f, 90f, false) }
            },
            new Shot
            {
                // Lamplight out of a rented room on one flank; the end of the yard is cold.
                Name = "P04_XomTro", Scene = StageLayout.P04P02, From = new Vector2(0f, 14.6f), To = new Vector2(0f, 40.2f), Fog = 0.03f, Haze = new Color(0.1f, 0.13f, 0.18f),
                Zombies = 28, Seed = 104,
                Crowd = new[] { Area(-3.5f, 3.5f, 25f, 47f) },
                People = new[] { (5, -1.5f, 1.75f, 14f) }, Stances = new[] { new Stance(WeaponId.Rifle, fires: true, crouches: true) },
                Lamps = new[] { new Bulb(-6.5f, 2.1f, 18.1f, 1f, -0.12f, 0f, new Color(1f, 0.72f, 0.42f), 90f, 12f, 80f, true), new Bulb(0f, 3.3f, 51f, 0f, -0.1f, -1f, new Color(0.55f, 0.72f, 1f), 220f, 34f, 110f, true) }
            },
            new Shot
            {
                // The tube on the noodle cart, and the pink light of the next street.
                Name = "P05_PhoQuan", Scene = StageLayout.P01P05, From = new Vector2(-8.3f, 74.2f), To = new Vector2(-7.6f, 102.2f), Fog = 0.024f, Haze = new Color(0.15f, 0.13f, 0.16f),
                Zombies = 32, Seed = 105,
                Crowd = new[] { Area(-14f, -2f, 84f, 101f), Area(-1f, 6f, 89f, 101f) },
                People = new[] { (5, -1.4f, 1.5f, 12f), (1, 1.55f, 1.4f, -12f) }, Stances = new[] { new Stance(WeaponId.Smg, fires: true), new Stance(WeaponId.Pistol, aims: true) },
                Lamps = new[] { new Bulb(-4.2f, 2.4f, 80.5f, 0f, -1f, 0f, new Color(0.85f, 0.95f, 1f), 45f, 5f, 130f, false), new Bulb(4f, 3.2f, 97f, -1f, -0.12f, -0.25f, new Color(1f, 0.55f, 0.5f), 220f, 24f, 110f, true) }
            },
            new Shot
            {
                // Through the gap of the first row: they stand in every lane behind the motorbikes, under tubes and tin.
                Name = "P06_BaiGiuXe", Scene = MoreStages.SceneOf(new RoutePair(RoutePiece.P06, RoutePiece.P02)), From = new Vector2(3.4f, 10.9f), To = new Vector2(-0.6f, 33f), Fog = 0.026f, Haze = new Color(0.11f, 0.14f, 0.16f),
                Zombies = 32, Seed = 106,
                Crowd = new[] { Area(-7f, 9f, 15.4f, 17.4f), Area(-8f, 9f, 21.2f, 23.4f), Area(-7f, 8f, 27.4f, 29.6f) },
                People = new[] { (3, -1f, 1.5f, 10f), (2, 1.05f, 1.6f, -10f) }, Stances = new[] { new Stance(WeaponId.Smg, fires: true), new Stance(WeaponId.Shotgun, aims: true) },
                Lamps = new[] { new Bulb(-0.6f, 2.5f, 31f, 0.1f, -0.12f, -1f, Tube, 260f, 30f, 120f, true), new Bulb(-10f, 2.6f, 22f, 1f, -0.15f, -0.25f, new Color(1f, 0.78f, 0.5f), 120f, 20f, 100f, false) }
            },
            new Shot
            {
                // The corridor between the singing rooms, three metres wide: pink from its far end, gold and blue out of the open doors.
                Name = "P07_HanhLang", Scene = MoreStages.SceneOf(new RoutePair(RoutePiece.P02, RoutePiece.P07)), From = new Vector2(-3.55f, 83.7f), To = new Vector2(-3.65f, 97.5f), Fog = 0.036f, Haze = new Color(0.16f, 0.1f, 0.16f),
                Zombies = 26, Seed = 107,
                Crowd = new[] { Area(-5f, -2.3f, 89f, 97.6f), Area(-4.9f, 1f, 98.4f, 101f) },
                People = new[] { (3, -1.1f, 1.6f, 11f) }, Stances = new[] { new Stance(WeaponId.Shotgun, fires: true) },
                Lamps = new[]
                {
                    new Bulb(-3.6f, 2.4f, 100.6f, 0f, -0.12f, -1f, new Color(1f, 0.4f, 0.66f), 230f, 24f, 110f, true), new Bulb(-1.5f, 2.1f, 95f, -1f, -0.12f, -0.15f, new Color(1f, 0.78f, 0.42f), 110f, 10f, 90f, true),
                    new Bulb(-5.9f, 2.1f, 86.2f, 1f, -0.12f, 0.2f, new Color(0.4f, 0.82f, 1f), 70f, 8f, 90f, false)
                }
            },
            new Shot
            {
                // Past the barricade, the coach on the left. Against the two flood lights of the yard.
                Name = "P03_BenXe", Scene = StageLayout.P03, From = new Vector2(2.2f, 63.8f), To = new Vector2(-0.6f, 80f), Fog = 0.02f, Haze = new Color(0.13f, 0.155f, 0.2f),
                Zombies = 32, Seed = 103,
                Crowd = new[] { Area(-5f, 5f, 67.5f, 77.5f), Area(-11f, 11f, 68f, 77.5f) },
                People = new[] { (1, -1.3f, 1.5f, 10f), (2, -2.3f, 3f, 24f) }, Stances = new[] { new Stance(WeaponId.Rifle, fires: true), new Stance(WeaponId.Shotgun, aims: true, crouches: true) },
                Lamps = new[]
                {
                    new Bulb(-5.6f, 2f, 78.6f, 0f, -0.08f, -1f, Flood, 260f, 34f, 100f, true), new Bulb(6.2f, 2f, 78.6f, 0f, -0.08f, -1f, Flood, 260f, 34f, 100f, true),
                    new Bulb(-10.7f, 1f, 72.3f, 1f, -0.04f, -0.45f, Headlamp, 140f, 26f, 45f, true), new Bulb(-10.7f, 1f, 73.7f, 1f, -0.04f, -0.45f, Headlamp, 140f, 26f, 45f, false)
                }
            }
        };

        public static string PictureOf(string shot) => Folder + "/T_Loading_" + shot + ".png";

        /// <summary>
        /// Renders what is stale and leaves the rest alone. "-shots P03_BenXe,P02_SanCho" on the command line renders just those, stale
        /// or not. Needs the baked stages and a graphics device.
        /// </summary>
        [MenuItem("GameZombie/Render Loading Pictures")]
        public static void BuildStages()
        {
            BuildPaths.EnsureFolder(Folder);
            s_Frames.Clear();
            string[] arguments = Environment.GetCommandLineArgs();
            int asked = Array.IndexOf(arguments, "-shots");
            string[] only = asked >= 0 && asked + 1 < arguments.Length ? arguments[asked + 1].Split(',') : null;
            Stamps before = File.Exists(StageRecord) ? JsonUtility.FromJson<Stamps>(File.ReadAllText(StageRecord)) : new Stamps();
            foreach (Shot shot in s_Shots)
            {
                if (only != null && !only.Contains(shot.Name)) continue;
                if (!File.Exists(shot.Scene))
                {
                    Debug.LogWarning($"Loading picture {shot.Name}: there is no {shot.Scene} yet.");
                    continue;
                }
                string inputs = Inputs(shot.Scene, Sources.Append(StageSource).ToArray()) + shot.Name;
                if (only == null && File.Exists(PictureOf(shot.Name)) && before.made.Contains(inputs)) continue;
                Render(shot);
                before.made.RemoveAll(made => made.EndsWith(shot.Name, StringComparison.Ordinal));
                before.made.Add(inputs);
                // After each: a crash in the last one must not cost the first four.
                File.WriteAllText(StageRecord, JsonUtility.ToJson(before));
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (File.Exists(StageRecord)) AssetDatabase.ImportAsset(StageRecord);
        }

        [Serializable]
        private sealed class Stamps { public List<string> made = new List<string>(); }

        private static void Render(Shot shot)
        {
            var random = new System.Random(shot.Seed);
            // Somebody else runs ahead in every picture.
            s_Dressed = shot.Seed;
            Camera eye = Open(shot.Scene);
            // What stands in the yard differs from run to run; the picture shows the bare place.
            foreach (LevelDefinition level in UnityEngine.Object.FindObjectsByType<LevelDefinition>())
                foreach (GameObject group in level.ObstacleGroups) if (group != null) group.SetActive(false);
            Physics.SyncTransforms();
            Vector3 from = new Vector3(shot.From.x, EyeHeight, shot.From.y), way = new Vector3(shot.To.x - shot.From.x, 0f, shot.To.y - shot.From.y).normalized;
            Quaternion ahead = Quaternion.LookRotation(way);
            Stage(eye, from, from + way + Vector3.up * LookUp, StageView, shot.Fog, shot.Haze);
            var horde = new Horde(shot.Name, random, eye.transform, shot.Seed);
            List<Vector3> feet = horde.Feet;
            Vector3 Place(float right, float forward, float height = 0f) => horde.Place(right, forward, height);
            Survivors(shot.People.Select(one => (Place(one.Item2, one.Item3).x, Place(one.Item2, one.Item3).z, ahead.eulerAngles.y + one.Item4)).ToArray(), shot.Stances, shot.People.Select(one => one.Item1).ToArray());

            horde.Front();
            int front = feet.Count;
            // Between five and twelve metres, more of them on the right, each beside the others as the eye sees them.
            for (int tries = 0; tries < 2000 && feet.Count < front + Middle; tries++)
            {
                float forward = Range(random, 5.4f, 12f), aside = Range(random, -0.5f, 0.75f);
                if (feet.Skip(front).Any(other => { Vector3 at = Quaternion.Inverse(ahead) * (other - from); return Mathf.Abs(at.x / at.z - aside) < 0.05f; })) continue;
                horde.Stand(Place(aside * forward, forward), Apart, true, 12f);
            }
            int middle = feet.Count - front;
            float whole = shot.Crowd.Sum(area => area.width * area.height);
            for (int tries = 0; tries < 3000 && feet.Count < shot.Zombies; tries++)
            {
                float at = Range(random, 0f, whole);
                int i = 0;
                for (; i < shot.Crowd.Length - 1 && at > shot.Crowd[i].width * shot.Crowd[i].height; i++) at -= shot.Crowd[i].width * shot.Crowd[i].height;
                Rect area = shot.Crowd[i];
                horde.Stand(new Vector3(Range(random, area.xMin, area.xMax), 0f, Range(random, area.yMin, area.yMax)), Apart, false, 14f);
            }

            foreach (Bulb lamp in shot.Lamps) Lamp(lamp.Position, lamp.Direction, lamp.Color, lamp.Intensity, lamp.Range, lamp.Angle, lamp.Shadows);
            // The hand lamp: from behind the eye, so that the first one is not white while the third row is black. Narrow, and a little to
            // the right: it passes between those who fire and leaves the lower left alone.
            float back = Physics.SphereCast(from, 0.15f, -way, out RaycastHit wall, Behind, GameLayers.WorldMask) ? wall.distance : Behind;
            Vector3 hand = Place(0.25f, -back, 1.65f);
            Lamp(hand, Place(0.55f, 6f, 1.35f) - hand, HandLamp, 42f, 26f, 46f, true);
            // A second one held high, over the heads of the first row on the faces behind them.
            Vector3 high = Place(0.6f, 0.6f, 2.5f);
            Lamp(high, Place(0.9f, 8.5f, 1.35f) - high, HandLamp, 34f, 22f, 40f, false);
            // The cold edge on heads and shoulders, from behind the first rows. Under the roof, if there is one.
            Vector3 rim = Place(-0.5f, 8.2f, 2f);
            rim.y = Physics.Raycast(rim, Vector3.up, out RaycastHit roof, 1.9f, GameLayers.WorldMask) ? roof.point.y - 0.2f : 3.7f;
            Lamp(rim, Place(0.4f, 2.6f, 1.3f) - rim, Edge, 110f, 13f, 76f, true);
            // What the shot throws on the nearest: warmer than the lamp in the hand, and only that far.
            for (int i = 0; i < shot.People.Length; i++)
            {
                if (!shot.Stances[i].Fires) continue;
                (int _, float right, float forward, float turn) = shot.People[i];
                Vector3 muzzle = Place(right, forward, shot.Stances[i].Crouches ? 1.05f : 1.5f) + ahead * Quaternion.Euler(0f, turn, 0f) * new Vector3(0.1f, 0f, 1.05f);
                Lamp(muzzle, Place(0.25f, 3f, 1.25f) - muzzle, Fire, 9f, 5f, 130f, false);
            }

            if (Physics.CheckSphere(from, 0.2f, GameLayers.WorldMask)) Debug.LogWarning($"Loading picture {shot.Name}: the eye is inside something.");
            foreach ((int _, float right, float forward, float _) in shot.People)
                if (Physics.CheckCapsule(Place(right, forward, 0.5f), Place(right, forward, 1.6f), 0.2f, GameLayers.WorldMask)) Debug.LogWarning($"Loading picture {shot.Name}: somebody stands in something at {right}, {forward}.");
            foreach (Bulb lamp in shot.Lamps)
                if (Physics.CheckSphere(lamp.Position, 0.1f, GameLayers.WorldMask)) Debug.LogWarning($"Loading picture {shot.Name}: the lamp at {lamp.Position} is inside something.");
            Shoot(eye, PictureOf(shot.Name));
            Debug.Log($"Loading picture {shot.Name}: {feet.Count} of {shot.Zombies} zombies, {front} in front, {middle} up to twelve metres.");
        }
    }
}
