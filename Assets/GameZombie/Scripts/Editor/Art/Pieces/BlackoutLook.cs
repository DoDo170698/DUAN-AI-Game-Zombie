using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// A stage in a night without power, for the road "Cúp Điện". It is built like its lit twin, stone by stone, and then whatever
    /// hangs on the mains goes out: street lamps, tubes, bulbs, signs, windows. What is left are the moon, lanterns and candles, the
    /// boxes with a battery over the doors, one generator in every piece and the headlight of a motorbike that nobody switched off.
    /// This file is an input of the baked light of the dark scenes and of no other; what the small things look like is in
    /// <see cref="BlackoutThings"/>.
    /// </summary>
    internal static class BlackoutLook
    {
        /// <summary>Marks an environment that has been through this; one that was kept with its light must not change again.</summary>
        private const string Done = "Blackout";

        // Eyes get used to the dark. Without the lamps of the town the moon is all that shapes a street, and in its shade there is only
        // the sky: both are stronger than in the lit scenes, or half of every alley would be black.
        private const float Moonlight = 0.85f, Skylight = 5f;
        /// <summary>A pale haze far behind: whoever comes near stands dark before it. At 25 m it still lets 85 % through.</summary>
        private static readonly Color Haze = new Color(0.125f, 0.165f, 0.225f);
        private const float HazeDensity = 0.0155f;

        internal static readonly Color Fire = new Color32(0xFF, 0xA5, 0x4E, 0xFF), Battery = new Color32(0xDC, 0xEA, 0xFF, 0xFF), Beam = new Color32(0xFF, 0xEE, 0xD0, 0xFF);

        internal enum Kind
        {
            /// <summary>Three on a saucer; the place is what they stand on.</summary>
            Candles,
            /// <summary>A storm lantern on a table.</summary>
            Lantern,
            /// <summary>The same on a wire; the place is its flame, Reach the way up to what it hangs from.</summary>
            Hanging,
            /// <summary>The same on a nail; the place is on the wall, at the height of the flame.</summary>
            OnWall,
            /// <summary>Two heads and a battery that takes over when the power is gone; the place is on the wall.</summary>
            Battery,
            /// <summary>"LỐI RA", green, on the wall.</summary>
            Exit
        }

        /// <summary>One thing that still burns. The strength is that of a point light at a metre.</summary>
        internal readonly struct Flame
        {
            public readonly Kind Kind;
            public readonly string Zone;
            public readonly Vector3 Place;
            public readonly float Yaw, Strength, Range, Reach;

            public Flame(Kind kind, string zone, Vector3 place, float yaw, float strength, float range, float reach) =>
                (Kind, Zone, Place, Yaw, Strength, Range, Reach) = (kind, zone, place, yaw, strength, range, reach);

            public Vector3 Front => Ahead(Yaw);

            /// <summary>Where its light comes from: a little away from what it stands on or hangs at, or it would burn a white hole there.</summary>
            public Vector3 Source
            {
                get
                {
                    switch (Kind)
                    {
                        case Kind.Candles: return Place + Vector3.up * 0.38f + Front * 0.12f;
                        case Kind.Lantern: return Place + Vector3.up * 0.5f;
                        case Kind.Hanging: return Place + Vector3.down * 0.1f;
                        case Kind.OnWall: return Place + Front * 0.65f;
                        case Kind.Battery: return Place + Front * 0.9f + Vector3.down * 0.25f;
                        default: return Place + Front * 0.45f;
                    }
                }
            }
        }

        /// <summary>A generator, and the lamp on a mast that somebody plugged in.</summary>
        internal readonly struct Generator
        {
            /// <summary>The picture of the box it stands on, or of the one that gives way to it: nothing solid is added.</summary>
            public readonly string Solid;
            public readonly Vector3 Place;
            /// <summary>Where the lamp points.</summary>
            public readonly float Aim;
            public Generator(string solid, Vector3 place, float aim) => (Solid, Place, Aim) = (solid, place, aim);
        }

        /// <summary>Every piece of a pair in <see cref="Sim.RunBlackout.Pairs"/> needs its lines in here.</summary>
        internal static List<Flame> Flames(StageLayout stage)
        {
            LevelPlan plan = stage.Level;
            var flames = new List<Flame>();
            foreach ((ILevelPiece piece, Vector3 shift) in plan.Pieces)
                stage.Ask(shift, p =>
                {
                    void Add(Kind kind, float x, float y, float z, float yaw, float strength, float range, float reach = 0f) =>
                        flames.Add(new Flame(kind, p.ZoneAt(p.At(x, z)).Name, p.At(x, y, z), yaw, strength, range, reach));
                    switch (piece)
                    {
                        case K01TiemTapHoa _: Shop(Add, shift.z < 0f); break;
                        case StageJoint _: Joint(Add, shift.z > StageLayout.SecondSouth); break;
                        case P01HemGap _: Alley(Add); break;
                        case P02SanCho _: Market(Add); break;
                        case P04XomTro _: Rooms(Add); break;
                        case P06BaiGiuXe _: Parking(Add); break;
                        default: Debug.LogWarning("BlackoutLook knows nothing that burns in " + piece.GetType().Name + "."); break;
                    }
                    return 0;
                });

            void Stand(Kind kind, string zone, Vector3 place, float yaw, float strength, float range) => flames.Add(new Flame(kind, zone, place, yaw, strength, range, 0f));
            // Where people light candles anyway.
            foreach (LevelFurniture.Item altar in plan.Furniture.Where(item => item.Piece == "Altar_Wall"))
                Stand(Kind.Candles, altar.Zone, altar.Position + Vector3.up * 0.02f + Ahead(altar.Yaw) * 0.3f, altar.Yaw, 1.5f, 6f);
            foreach (LevelPlan.Thing shrine in plan.Shrines)
                Stand(Kind.Candles, shrine.Zone, shrine.Position + Ahead(shrine.Yaw) * 0.42f, shrine.Yaw, 0.9f, 4.5f);
            // One lantern on every table, at the end where nothing lies.
            foreach (LevelPlan.Box table in plan.Boxes.Where(box => box.Name == "Table"))
            {
                Vector3 along = table.Size.x > table.Size.z ? Vector3.left : Vector3.back;
                Stand(Kind.Lantern, table.Zone, table.Center + Vector3.up * table.Size.y * 0.5f + along * 0.72f, 0f, 2.4f, 8f);
            }
            // The tenants have no table. They have a stool.
            foreach (LevelPlan.Thing stool in plan.Things.Where(thing => thing.Piece == "Stool_Red" && thing.Zone[0] == 'Q'))
                Stand(Kind.Candles, stool.Zone, stool.Position + Vector3.up * 0.276f, 0f, 1.5f, 6.5f);
            return flames;
        }

        private delegate void Lighter(Kind kind, float x, float y, float z, float yaw, float strength, float range, float reach = 0f);

        /// <summary>The safe room, and both have to look the same. The two boards with the roads lie in the light of the lantern over the counter.</summary>
        private static void Shop(Lighter add, bool first)
        {
            add(Kind.Hanging, -2.55f, 2.35f, 6f, 90f, 3f, 9f, 0.9f);
            add(Kind.Hanging, 1.2f, 2.4f, 3.6f, 0f, 2f, 8f, 0.85f);
            add(Kind.Candles, -5.05f, 0f, 10.4f, 90f, 1f, 4.5f);
            add(Kind.Candles, 3.2f, 1.3f, 5.3f, 90f, 1.4f, 6f);
            add(Kind.Battery, 1.42f, 2.66f, K01TiemTapHoa.Depth - 0.15f, 180f, 2.2f, 8f);
            // Over the way out, so that the first steps of the stage are not taken in the dark.
            if (first) add(Kind.Battery, 1.45f, 2.9f, K01TiemTapHoa.Depth + 0.15f, 0f, 2.6f, 9f);
        }

        /// <summary>The boxes over the doors show from afar where they are. The last street has the lamps of its own generator.</summary>
        private static void Joint(Lighter add, bool last)
        {
            if (last)
            {
                // Beside the door, below the red sign: its light climbs up the letters.
                add(Kind.Battery, 1.55f, 2.45f, StageJoint.Depth - 0.15f, 180f, 3f, 9f);
                return;
            }
            foreach (float x in StageJoint.Doors) add(Kind.Battery, x, 3.35f, StageJoint.Depth - 0.15f, 180f, 2.2f, 9f);
            add(Kind.Candles, -10.9f, 1.19f, 7.15f, 180f, 1.3f, 6.5f);
        }

        private static void Alley(Lighter add)
        {
            // Beside the doors of the three houses: a hint that one can go in.
            add(Kind.OnWall, 5.15f, 2.15f, 23.7f, 90f, 1.8f, 7.5f);
            add(Kind.OnWall, 8.85f, 2.15f, 28.3f, -90f, 1.8f, 7.5f);
            add(Kind.OnWall, 28.85f, 2.15f, 47.7f, -90f, 1.8f, 7.5f);
            // Where the alleys part, and in the ends that lead nowhere.
            add(Kind.OnWall, 5.15f, 2.15f, 36.4f, 90f, 1.8f, 7.5f);
            add(Kind.OnWall, 2.2f, 2.15f, 46.15f, 0f, 1.6f, 7.5f);
            add(Kind.OnWall, -9f, 2.15f, 49.85f, 180f, 1.6f, 7.5f);
            add(Kind.OnWall, 8.85f, 2.15f, 56f, -90f, 1.6f, 7.5f);
            add(Kind.OnWall, -4f, 2.15f, 7.85f, 180f, 1.6f, 7.5f);
            add(Kind.OnWall, 23f, 2.15f, 7.85f, 180f, 1.6f, 7.5f);
            add(Kind.Hanging, 2.6f, 2.35f, 40f, 90f, 1.6f, 7.5f, 0.85f);
        }

        private static void Market(Lighter add)
        {
            // A public hall: the way out has a sign and a battery, front and back.
            add(Kind.Exit, 29f, 2.75f, 95.85f, 180f, 0.4f, 3f);
            add(Kind.Battery, 30.6f, 2.7f, 95.85f, 180f, 2.6f, 10f);
            add(Kind.Battery, 31f, 2.78f, 112.15f, 0f, 2.4f, 9f);
            add(Kind.Exit, 43.3f, 2.7f, 95.85f, 180f, 0.4f, 3f);
            add(Kind.OnWall, 44.15f, 2.15f, 103f, 90f, 1.8f, 7.5f);
            add(Kind.Lantern, 35.5f, 0.86f, 106f, -90f, 2.4f, 8f);
            // Some stalls have a lantern under the tarpaulin: 5, 10, 15 and 19 of the 24. Those are open.
            add(Kind.Hanging, 38f, 2.05f, 68f, 0f, 2.2f, 8.5f, 0.6f);
            add(Kind.Hanging, 31.5f, 2.05f, 75f, 0f, 2.2f, 8.5f, 0.6f);
            add(Kind.Hanging, 25f, 2.05f, 82f, 0f, 2.2f, 8.5f, 0.6f);
            add(Kind.Hanging, 12f, 2.05f, 89f, 0f, 2.2f, 8.5f, 0.6f);
        }

        private static void Rooms(Lighter add)
        {
            // Three of the six doors along the yard, the first one where the team comes in.
            add(Kind.OnWall, 3.85f, 2.15f, 10.1f, -90f, 1.8f, 7.5f);
            add(Kind.OnWall, -3.85f, 2.15f, 34.9f, 90f, 1.8f, 7.5f);
            add(Kind.OnWall, 3.85f, 2.15f, 39.2f, -90f, 1.8f, 7.5f);
            add(Kind.OnWall, -2.7f, 2.15f, 0.15f, 0f, 1.6f, 7.5f);
            // The alleys behind the rooms are 44 m long.
            add(Kind.OnWall, -12.15f, 2.15f, 40f, -90f, 1.6f, 7.5f);
            add(Kind.OnWall, -15.85f, 2.15f, 20f, 90f, 1.6f, 7.5f);
            add(Kind.OnWall, 12.15f, 2.15f, 18.6f, 90f, 1.6f, 7.5f);
            add(Kind.OnWall, 15.85f, 2.15f, 38f, -90f, 1.6f, 7.5f);
            add(Kind.OnWall, -6f, 2.15f, 59.85f, 180f, 1.6f, 7.5f);
        }

        private static void Parking(Lighter add)
        {
            add(Kind.Hanging, -10.6f, 1.95f, 9.05f, 0f, 2.2f, 8.5f, 0.5f);
            add(Kind.OnWall, -14.85f, 2.15f, 27.1f, 90f, 1.6f, 7.5f);
            add(Kind.OnWall, 14.85f, 2.15f, 39.4f, -90f, 1.6f, 7.5f);
            add(Kind.OnWall, 2.7f, 2.15f, 0.15f, 0f, 1.6f, 7.5f);
            // From the beam of each roof, over the gap that people take.
            add(Kind.Hanging, -2f, 2.3f, 19.2f, 0f, 1.7f, 7.5f, 0.3f);
            add(Kind.Hanging, -1.3f, 2.3f, 31.6f, 0f, 1.7f, 7.5f, 0.3f);
            add(Kind.Hanging, 3.8f, 2.3f, 37.8f, 0f, 1.7f, 7.5f, 0.3f);
        }

        /// <summary>The corner of each piece where somebody started an engine: on the bed of a cargo tricycle, or where a heap of rubbish lies in the lit scene.</summary>
        internal static List<Generator> Generators(StageLayout stage)
        {
            var corners = new List<Generator>();
            foreach ((ILevelPiece piece, Vector3 shift) in stage.Level.Pieces)
                stage.Ask(shift, p =>
                {
                    if (piece is P01HemGap) corners.Add(new Generator(Tricycle, p.At(18f, 41.2f), -115f));
                    else if (piece is P02SanCho) corners.Add(new Generator(Heap, p.At(6f, 94.9f), 110f));
                    else if (piece is P04XomTro) corners.Add(new Generator(Tricycle, p.At(2.4f, 21f), -20f));
                    else if (piece is P06BaiGiuXe) corners.Add(new Generator(Heap, p.At(14.2f, 50.6f), -115f));
                    return 0;
                });
            return corners;
        }

        private const string Tricycle = "Tricycle_Cargo", Heap = "Trash_Pile", Bike = "Motorbike_Street", Portable = "Generator_Portable";

        /// <summary>The motorbike that still runs, in the street that every pair has in its middle.</summary>
        internal static LevelFurniture.Item Running(StageLayout stage) => stage.Level.Furniture.First(item => item.Zone == "J1" && item.Piece == Bike);

        internal static Vector3 Ahead(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        // ---- In the scene

        /// <summary>
        /// After everything else that is lit and before the small things on top (LevelDress looks after its own lamps). The environment
        /// changes once, before its light is baked; what a build makes anew loses its glow every time.
        /// </summary>
        public static void Run(Transform root, StageLayout stage)
        {
            BlackoutThings.Build();
            s_Off.Clear();
            GameObject[] scene = root.gameObject.scene.GetRootGameObjects();
            Transform art = Array.Find(scene, thing => thing.name == EnvBake.ArtRoot).transform;
            // The sign over the way into the alley hangs lower in this pair, dark or not.
            if (stage.First is P02SanCho && stage.Second is P01HemGap) AlleySign.Lower(stage.Second.Sign);
            if (art.Find(Done) == null)
            {
                new GameObject(Done).transform.SetParent(art, false);
                SwitchOff(art);
                foreach (Flame flame in Flames(stage)) LightUp(flame);
                foreach (Generator generator in Generators(stage)) Start(art, generator);
                Idle(art, Running(stage));
                Windows(art);
                foreach (ReflectionProbe probe in art.GetComponentsInChildren<ReflectionProbe>(true)) probe.resolution = Mathf.Max(128, probe.resolution / 2);
                Night(Array.Find(scene, thing => thing.name == LightingBuilder.Moon).GetComponent<Light>());
            }
            foreach (GameObject thing in scene) PutOut(thing);
            Hum(root, art);
        }

        /// <summary>These have an engine or a fire of their own.</summary>
        private static readonly string[] Own = { "Work Light", "Stove", "Embers" };

        private static void SwitchOff(Transform art)
        {
            Light[] mains = art.GetComponentsInChildren<Light>(true).Where(light => !Own.Contains(light.name)).ToArray();
            Transform[] cones = art.GetComponentsInChildren<Transform>(true).Where(thing => thing.name == "Light Cone").ToArray();
            // One of them may have gone with the thing it hung on.
            foreach (Component gone in mains.Concat<Component>(cones))
                if (gone != null) Object.DestroyImmediate(gone.gameObject);
            Debug.Log("Power cut: " + mains.Length + " lamps out.");
        }

        private static void Night(Light moon)
        {
            moon.intensity = Moonlight;
            RenderSettings.ambientIntensity = Skylight;
            RenderSettings.fogColor = Haze;
            RenderSettings.fogDensity = HazeDensity;
        }

        private static void LightUp(Flame flame)
        {
            Transform parent = EnvLevelArt.Group(flame.Zone, "Lamps");
            BlackoutThings.Show(parent, flame);
            Color colour = flame.Kind == Kind.Battery ? Battery : flame.Kind == Kind.Exit ? BlackoutThings.ExitGreen : Fire;
            EnvLevelArt.Light(parent, flame.Kind.ToString(), LightType.Point, flame.Source, Vector3.down, colour, flame.Strength, flame.Range);
        }

        private static void Start(Transform art, Generator corner)
        {
            Transform solid = art.GetComponentsInChildren<Transform>().Where(piece => piece.name == corner.Solid).OrderBy(piece => (piece.position - corner.Place).sqrMagnitude).FirstOrDefault();
            if (solid == null || (solid.position - corner.Place).magnitude > 1f)
            {
                Debug.LogWarning("There is no " + corner.Solid + " for the generator at " + corner.Place.ToString("0.0") + ".");
                return;
            }
            Transform parent = solid.parent;
            // On the bed the engine sits over the axle, with its canister; on the ground it has the place of the heap.
            bool bed = corner.Solid == Tricycle;
            Vector3 On(float x, float z) => solid.TransformPoint(new Vector3(x, bed ? 0.575f : 0f, z));
            EnvLevelArt.Place(parent, Portable, On(bed ? 0.62f : -0.2f, bed ? -0.2f : 0f), solid.eulerAngles.y);
            Vector3 foot = On(bed ? -0.06f : 0.72f, bed ? 0.42f : 0.1f), head = new Vector3(foot.x, BlackoutThings.MastHeight, foot.z), front = Ahead(corner.Aim);
            Vector3 aim = (front + Vector3.down * 0.3f).normalized;
            BlackoutThings.Mast(parent, foot, corner.Aim);
            EnvLevelArt.Light(parent, "Work Light", LightType.Spot, head + front * 0.3f, aim, EnvLevelArt.Cold, 130f, 26f, 110f);
            EnvMeshes.Cone(parent, head + front * 0.12f, Quaternion.FromToRotation(Vector3.down, aim), 2f, 4.5f, EnvMaterials.ConeCold);
            if (!bed) Object.DestroyImmediate(solid.gameObject);
        }

        /// <summary>Its beam runs down the street. The one lamp of these stages that is real time: whoever walks through it throws a shadow.</summary>
        private static void Idle(Transform art, LevelFurniture.Item place)
        {
            Transform bike = art.GetComponentsInChildren<Transform>().Where(piece => piece.name == Bike).OrderBy(piece => (piece.position - place.Position).sqrMagnitude).First();
            Vector3 ahead = bike.right, nose = bike.position + ahead * 0.58f + Vector3.up * 0.97f, aim = (ahead + Vector3.down * 0.07f).normalized;
            BlackoutThings.Headlamp(bike.parent, nose, bike.position - ahead * 0.9f + Vector3.up * 0.79f, bike.eulerAngles.y);
            EnvLevelArt.Light(bike.parent, "Headlight", LightType.Spot, nose + ahead * 0.1f, aim, Beam, 110f, 26f, 56f, live: true, shadows: true);
            EnvMeshes.Cone(bike.parent, nose, Quaternion.FromToRotation(Vector3.down, aim), 1.5f, 5.5f, BlackoutThings.BeamCone);
        }

        /// <summary>Behind one in five of the windows that are lit in the other scene somebody has a candle, and behind a few at eye level.</summary>
        private static void Windows(Transform art)
        {
            Material candle = EnvKit.LoadOrCreate("M_Env_" + CandleWindow, "Universal Render Pipeline/Lit"), dark = EnvKit.Material("GlassDark");
            candle.enableInstancing = true;
            candle.SetColor("_BaseColor", new Color(0.06f, 0.05f, 0.04f));
            EnvKit.Glow(candle, new Color32(0xFF, 0x93, 0x3A, 0xFF), 0.7f);
            int lit = 0, houses = 0;
            foreach (Transform piece in art.GetComponentsInChildren<Transform>(true).Where(piece => PrefabUtility.IsAnyPrefabInstanceRoot(piece.gameObject))
                         .OrderBy(piece => piece.position.z).ThenBy(piece => piece.position.x).ThenBy(piece => piece.position.y).ToArray())
            {
                MeshRenderer[] levels = piece.GetComponentsInChildren<MeshRenderer>(true);
                bool upper = levels.Any(level => level.sharedMaterials.Any(IsLitWindow));
                bool shines = upper ? lit++ % 5 == 2 : piece.name == "Facade_House_4m" && houses++ % 6 == 3;
                if (!upper && !shines) continue;
                foreach (MeshRenderer level in levels)
                    level.sharedMaterials = level.sharedMaterials.Select(worn => upper && IsLitWindow(worn) ? shines ? candle : dark : !upper && worn == dark ? candle : worn).ToArray();
            }
        }

        /// <summary>Not called a window: the dress would hang a picture of a lit room behind it.</summary>
        private const string CandleWindow = "BlackoutCandle";
        private static bool IsLitWindow(Material worn) => worn.name == "M_Env_" + EnvMaterials.WindowWarm || worn.name == "M_Env_" + EnvMaterials.WindowCold;

        // ---- What a glowing thing looks like without power

        /// <summary>The materials of the kit that glow because of the mains. Marks on things to use and the lamps of the switches are not among them: those have to be found.</summary>
        private static readonly string[] Mains = { "GlowFlood", "GlowRed", "GlowSodium", "GlowWarm", EnvMaterials.GlowCold, "K01Glow", "Signs", "StreetGlow", "TVStatic", "TubeLight" };
        /// <summary>Pieces that glow by themselves.</summary>
        private static readonly string[] Burning = { Portable, "Floodlight_Tripod", "St_Coal_Stove_Ember", "St_Grill_Ember", "K01_Breaker_Lamp" };
        /// <summary>Here the red bulbs give way to real candles.</summary>
        private static readonly string[] Altars = { "Shrine", "Altar_Wall" };

        private static void PutOut(GameObject thing)
        {
            foreach (MeshRenderer renderer in thing.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] worn = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < worn.Length; i++)
                {
                    string look = worn[i] == null ? "" : worn[i].name.Replace("M_Env_", "");
                    if (!Mains.Contains(look) || Is(renderer.transform, Burning)) continue;
                    worn[i] = look == "TVStatic" ? EnvKit.Material("GlassDark") : look == "GlowRed" && Is(renderer.transform, Altars) ? EnvKit.Material(BlackoutThings.Ember) : Off(worn[i]);
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = worn;
            }
        }

        /// <summary>A detail level is a child of its piece.</summary>
        private static bool Is(Transform part, string[] pieces) => pieces.Contains(part.name) || part.parent != null && pieces.Contains(part.parent.name);

        private static readonly Dictionary<Material, Material> s_Off = new Dictionary<Material, Material>();

        /// <summary>The same material without its glow.</summary>
        private static Material Off(Material lit)
        {
            if (s_Off.TryGetValue(lit, out Material off)) return off;
            s_Off[lit] = off = EnvKit.LoadOrCreate(lit.name + "_Off", lit.shader.name);
            off.CopyPropertiesFromMaterial(lit);
            off.enableInstancing = true;
            off.DisableKeyword("_EMISSION");
            off.SetColor("_EmissionColor", Color.black);
            off.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            // A lamp that glows has no colour of its own in the kit. The glass of one that is off is grey.
            if (lit.GetTexture("_BaseMap") == null)
            {
                off.SetColor("_BaseColor", new Color(0.42f, 0.41f, 0.38f));
                off.SetFloat("_Smoothness", 0.85f);
            }
            return off;
        }

        /// <summary>The hum of lamps and fridges is left out by the game; the engines are the only machines that still run.</summary>
        private static void Hum(Transform root, Transform art)
        {
            var sound = root.GetComponent<LevelSound>();
            sound.Hums = sound.Hums.Where(hum => hum.Cue != AudioCue.GeneratorHum).Concat(art.GetComponentsInChildren<Transform>().Where(piece => piece.name == Portable)
                .Select(engine => new LevelSound.Hum { Position = engine.position + Vector3.up * 0.4f, Cue = AudioCue.GeneratorHum })).ToArray();
        }

        // ---- The bake

        /// <summary>
        /// That of the lit scenes with half as many texels to a metre: few lamps, soft shadows, and a third of the download. The sky is
        /// most of the light here, so it gets more rays.
        /// </summary>
        public static LightingSettings Settings(bool draft)
        {
            string name = draft ? "LS_BlackoutDraft" : "LS_Blackout", path = BuildPaths.Root + "/Art/Volumes/" + name + ".lighting";
            LightingSettings night = EnvBakeSettings.Settings(draft);
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (settings == null)
            {
                settings = new LightingSettings();
                AssetDatabase.CreateAsset(settings, path);
            }
            EditorUtility.CopySerialized(night, settings);
            settings.name = name;
            settings.lightmapResolution = night.lightmapResolution * 0.5f;
            settings.environmentSampleCount = night.environmentSampleCount * 2;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}
