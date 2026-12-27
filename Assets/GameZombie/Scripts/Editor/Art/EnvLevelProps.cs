using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Host;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>Cover, gates, things to use, shop signs, clutter and stains.</summary>
    internal static partial class EnvLevelArt
    {
        private const float SignHeight = 3.35f, DecalDepth = 0.35f;

        private static readonly string[] Stalls =
        {
            "Stall_Vegetable", "Stall_Closed", "Stall_Meat", "Stall_Cloth", "Stall_Dry", "Stall_Closed", "Stall_Cloth", "Stall_Vegetable", "Stall_Closed", "Stall_Dry",
            "BanhMi_Cart", "Stall_Vegetable"
        };
        private static readonly string[] Tarps = { "TarpBlue", "TarpGreen", "TarpStripe", "TarpOrange" };
        // "Tạp Hóa Cô Mận" is over the door of a safe room and nowhere else: players learn that the red sign means safety.
        private static readonly string[] AlleySigns = { "Sign_Wide_VaiVoc", "Sign_Wide_CaPhe", "Sign_Wide_SuaXe", "Sign_Wide_ComTam", "Sign_Wide_HuTieu", "Sign_Wide_DienNuoc" };
        private static readonly string[] MarketSigns = { "Sign_Wide_VaiVoc", "Sign_Wide_NhaThuoc", "Sign_Wide_DienNuoc", "Sign_Wide_ComTam", "Sign_Wide_HuTieu" };
        private static readonly string[] TallSigns = { "Sign_Tall_Pho", "Sign_Tall_NhaTro", "Sign_Tall_HotToc", "Sign_Tall_GiatUi" };
        private static readonly string[] Clutter =
        {
            "Potted_Plant", "Trash_Bag", "Crate_Bottle", "Foam_Box", "Stool_Red", "Bucket_Set", "Cardboard_Box", "Potted_Plant", "Trash_Bag", "Sack_Rice", "Crate_Open", "Shrine",
            "Gas_Cylinder", "Stool_Blue"
        };

        private static void BuildObstacles(Transform boxes)
        {
            int stall = 0, crates = 0, bus = 0;
            List<Transform> found = boxes.GetComponentsInChildren<BoxCollider>().Select(box => box.transform).ToList();
            foreach (Transform box in found)
            {
                var foot = new Vector3(box.position.x, 0f, box.position.z);
                bool alongX = box.localScale.x >= box.localScale.z;
                Transform parent = Group(ZoneName(foot.x, foot.z), "Props");
                string name = box.name;
                if (name.StartsWith("Stall", StringComparison.Ordinal)) BuildStall(parent, foot, stall++);
                else if (name.StartsWith("Shelf", StringComparison.Ordinal)) Place(parent, "Shelf_Market", foot, 0f);
                else if (name.StartsWith("Column", StringComparison.Ordinal)) Place(parent, "Column_0p8m", foot, 0f, null, "PlasterCement");
                else if (name.StartsWith("Crates", StringComparison.Ordinal)) Place(parent, "Crate_Stack", foot, 90f * crates++);
                else if (name == "Tricycle") Place(parent, "Tricycle_Cargo", foot, 0f);
                else if (name == "Table" || name == "Radio Table") Place(parent, "Table_Wood", foot, alongX ? 0f : 90f);
                else if (name.StartsWith("Barrier", StringComparison.Ordinal)) Place(parent, "Barrier_Concrete_3m", foot, alongX ? 0f : 90f);
                else if (name.StartsWith("Bus", StringComparison.Ordinal))
                {
                    GameObject coach = Place(parent, "Bus_Coach", foot, bus == 0 ? 0f : 180f);
                    if (bus++ == 1) Swap(coach, "MetalBlue", "MetalGreen");
                }
            }
        }

        private static void BuildStall(Transform parent, Vector3 foot, int index)
        {
            string piece = Stalls[index % Stalls.Length];
            float yaw = index % 2 == 0 ? 0f : 180f;
            // The cart is smaller than the box it stands for.
            bool cart = piece == "BanhMi_Cart";
            GameObject stall = Place(parent, piece, foot + (cart ? new Vector3(yaw == 0f ? 0.19f : -0.19f, 0f, 0f) : Vector3.zero), yaw, cart ? new Vector3(1.17f, 1f, 1.3f) : Vector3.one);
            string tarp = Tarps[index * 7 % 4];
            if (piece == "Stall_Vegetable" || piece == "Stall_Closed") Swap(stall, "TarpBlue", tarp);
            if (piece == "Stall_Dry") Swap(stall, "TarpStripe", tarp);
            if (piece == "Stall_Cloth") Swap(stall, "TarpOrange", tarp);
            // Whoever sells here washes the goods and drops the leaves.
            if (piece == "Stall_Meat" || piece == "Stall_Vegetable") s_Spills.Add(foot + new Vector3(yaw == 0f ? 0.5f : -0.5f, 0f, yaw == 0f ? 1.15f : -1.15f));
            s_Dropped.Add(foot);
            if (piece == "Stall_Closed" || cart) return;

            GameObject canopy = Place(parent, "Canopy_Tarp_4m", foot, 0f);
            Swap(canopy, "TarpBlue", Tarps[(index * 3 + 2) % 4]);
            Vector3 bulb = foot + new Vector3(Range(-0.5f, 0.5f), 2.72f, Range(-0.3f, 0.3f));
            Place(parent, "Lamp_Bulb", bulb, Range(0f, 90f));
            Light(parent, "Bulb", LightType.Point, bulb + Vector3.down * 0.62f, Vector3.down, Warm, 4.5f, 8f);

            // Small goods around the counter, close enough not to look like something to walk around.
            float front = yaw == 0f ? 1f : -1f;
            string[] goods = piece == "Stall_Vegetable" ? new[] { "Basket_Tomato", "Basket_Greens", "Basket_Chayote" } : piece == "Stall_Meat" ? new[] { "Foam_Box", "Bucket_Set" }
                : new[] { "Cardboard_Box", "Crate_Open", "Sack_Rice" };
            for (int i = 0; i < goods.Length; i++)
                if (Chance(0.75f)) Place(parent, goods[i], foot + new Vector3(-0.85f + i * 0.75f, 0f, front * Range(0.82f, 0.95f)), Range(0f, 360f));
            if (Chance(0.6f)) Place(parent, Pick(new[] { "Stool_Red", "Stool_Blue", "Stool_Red" }), foot + new Vector3(Range(-0.8f, 0.8f), 0f, -front * 0.9f), Range(0f, 90f));
        }

        private static readonly List<Vector3> s_Spills = new List<Vector3>(), s_Dropped = new List<Vector3>();

        private static void BuildFurniture()
        {
            foreach (LevelFurniture.Item item in s_Plan.Furniture)
            {
                Transform parent = Group(item.Zone, "Props");
                if (item.Piece == "Motorbike_Fallen")
                {
                    GameObject bike = Place(parent, "Motorbike_Street", item.Position + Vector3.up * 0.3f, item.Yaw);
                    bike.transform.rotation *= Quaternion.Euler(80f, 0f, 0f);
                    bike.transform.position -= Quaternion.Euler(0f, item.Yaw, 0f) * Vector3.forward * 0.5f;
                    continue;
                }
                Place(parent, item.Piece, item.Position, item.Yaw);
                if (item.Piece == "Ticket_Booth")
                    Light(parent, "Booth", LightType.Point, item.Position + Vector3.up * 2.1f + Quaternion.Euler(0f, item.Yaw, 0f) * Vector3.forward * 1.5f, Vector3.down, Warm, 7f, 9f);
                Vector3 front = Quaternion.Euler(0f, item.Yaw, 0f) * Vector3.forward;
                if (item.Piece == "TV_CRT") Light(parent, "Television", LightType.Point, item.Position + Vector3.up * 0.8f + front * 0.45f, front, Screen, 2.4f, 7f);
                if (item.Piece == "Altar_Wall") Light(parent, "Altar", LightType.Point, item.Position + Vector3.up * 0.3f + front * 0.5f, front, Shrine, 1f, 4.5f);
                if (item.Piece == "Floodlight_Tripod") Light(parent, "Work Light", LightType.Spot, item.Position + Vector3.up * 2f + front * 0.35f, front + Vector3.down * 0.22f, Cold, 170f, 26f, 105f);
            }
            foreach ((Vector3 spot, float size) in s_Plan.Blood)
            {
                var host = new GameObject("DecalBlood");
                host.transform.SetParent(Group(ZoneName(spot.x, spot.z), "Props"), false);
                host.transform.SetPositionAndRotation(spot + Vector3.up * 0.15f, Quaternion.Euler(90f, Range(0f, 360f), 0f));
                var decal = host.AddComponent<DecalProjector>();
                decal.material = EnvKit.Material(EnvMaterials.Blood);
                decal.size = new Vector3(size, size, 0.4f);
                decal.pivot = new Vector3(0f, 0f, 0.2f);
                decal.drawDistance = 32f;
                decal.fadeScale = 0.8f;
            }
        }

        /// <summary>A sagging wire with a lamp at every joint.</summary>
        internal static void Bulbs(Transform parent, Vector3 from, Vector3 to, float sag, int count)
        {
            Vector3 At(float t) => Vector3.Lerp(from, to, t) + Vector3.down * (4f * sag * t * (1f - t));
            Mesh cylinder = Builtin(PrimitiveType.Cylinder);
            for (int i = 0; i <= count; i++)
            {
                Vector3 a = At(i / (count + 1f)), b = At((i + 1) / (count + 1f));
                var wire = new GameObject("Wire");
                wire.transform.SetParent(parent, false);
                wire.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, b - a));
                wire.transform.localScale = new Vector3(0.014f, Vector3.Distance(a, b) * 0.5f, 0.014f);
                wire.AddComponent<MeshFilter>().sharedMesh = cylinder;
                var renderer = wire.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = EnvKit.Material(EnvMaterials.Wire);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (i < count) Glowing(parent, "Bulb Glass", b + Vector3.down * 0.05f, new Vector3(0.075f, 0.1f, 0.075f), "GlowWarm");
            }
        }

        internal static void Glowing(Transform parent, string name, Vector3 position, Vector3 size, string material)
        {
            var glow = new GameObject(name);
            glow.transform.SetParent(parent, false);
            glow.transform.position = position;
            glow.transform.localScale = size;
            glow.AddComponent<MeshFilter>().sharedMesh = Builtin(PrimitiveType.Sphere);
            var renderer = glow.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = EnvKit.Material(material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Pools of rain: one below every street lamp, where it mirrors, one at every wet stall and a few anywhere.</summary>
        private static void BuildPuddles()
        {
            foreach (Zone zone in s_Zones.Where(zone => !zone.Indoors && zone.Kind != ZoneKind.Alcove))
            {
                var pools = new List<EnvMeshes.Patch>();
                void Pool(float x, float z, float size)
                {
                    size = Mathf.Min(size, Mathf.Min(zone.Size.x, zone.Size.z) * 0.6f);
                    // Half a diagonal, so that a turned square stays inside the walls.
                    float keep = size * 0.72f + Face;
                    int shape = s_Random.Next(4);
                    pools.Add(new EnvMeshes.Patch(new Vector3(Mathf.Clamp(x, zone.X0 + keep, zone.X1 - keep), 0f, Mathf.Clamp(z, zone.Z0 + keep, zone.Z1 - keep)), Vector2.one * size,
                        Range(0f, 360f), new Rect(shape % 2 * 0.5f, shape / 2 * 0.5f, 0.5f, 0.5f)));
                }
                foreach (LampSpot lamp in s_Plan.Lamps.Where(lamp => lamp.Zone == zone.Name))
                {
                    Vector3 below = new Vector3(lamp.X, 0f, lamp.Z) + Quaternion.Euler(0f, lamp.Yaw, 0f) * new Vector3(Range(-1f, 1f), 0f, lamp.Kind == LampKind.Flood ? 9f : 2.6f);
                    Pool(below.x, below.z, Range(1.9f, 2.9f));
                    if (lamp.Kind != LampKind.Wall) Pool(below.x + Range(-3f, 3f), below.z + Range(-3f, 3f), Range(1f, 1.6f));
                }
                for (int i = Mathf.RoundToInt(zone.Size.x * zone.Size.z / 170f); i > 0; i--) Pool(Range(zone.X0, zone.X1), Range(zone.Z0, zone.Z1), Range(1.1f, 2.2f));
                foreach (Vector3 spill in s_Spills)
                    if (zone.Contains(spill.x, spill.z)) Pool(spill.x + Range(-0.4f, 0.4f), spill.z, Range(1.1f, 1.7f));
                EnvMeshes.Patches(Group(zone.Name, "Ground"), "Puddles " + zone.Name, pools, zone.Kind == ZoneKind.Market ? EnvMaterials.PuddleFloor : EnvMaterials.Puddle, 0.006f);
            }
        }

        /// <summary>Leaves, paper and plastic: thick around the stalls, thin along the walls of the streets.</summary>
        private static void BuildLitter(List<Side> sides)
        {
            var scatter = new Dictionary<string, List<EnvMeshes.Patch>>();
            void Drop(string zone, float x, float z, float size)
            {
                if (!scatter.TryGetValue(zone, out List<EnvMeshes.Patch> list)) scatter[zone] = list = new List<EnvMeshes.Patch>();
                int kind = s_Random.Next(4);
                list.Add(new EnvMeshes.Patch(new Vector3(x, 0f, z), Vector2.one * size, Range(0f, 360f), new Rect(kind % 2 * 0.5f, kind / 2 * 0.5f, 0.5f, 0.5f)));
            }
            foreach (Vector3 foot in s_Dropped)
            {
                string place = ZoneName(foot.x, foot.z);
                foreach (float front in new[] { -1f, 1f })
                {
                    Drop(place, foot.x + Range(-1f, 1f), foot.z + front * Range(0.9f, 1.4f), Range(1.2f, 1.6f));
                    if (Chance(0.45f)) Drop(place, foot.x + front * Range(1.4f, 2.4f), foot.z + Range(-1.4f, 1.4f), Range(1.1f, 1.5f));
                }
            }
            foreach (Zone market in s_Zones.Where(zone => zone.Kind == ZoneKind.Market))
                for (int i = 0; i < 45; i++) Drop(market.Name, Range(market.X0 + 1.2f, market.X1 - 1.2f), Range(market.Z0 + 1.2f, market.Z1 - 1.2f), Range(1.1f, 1.6f));
            foreach (Side side in sides.Where(side => !side.Area.Indoors && side.Area.Kind != ZoneKind.Alcove))
                for (float along = side.From + Range(1f, 4f); along < side.To - 1f; along += Range(4f, 9f))
                {
                    Vector3 spot = side.At(along, 0f, Range(0.8f, 1f));
                    Drop(side.Zone, spot.x, spot.z, Range(1.1f, 1.4f));
                }
            foreach (Vector3 spot in s_Plan.Litter) Drop(ZoneName(spot.x, spot.z), spot.x, spot.z, 1.4f);
            foreach (KeyValuePair<string, List<EnvMeshes.Patch>> zone in scatter)
                EnvMeshes.Patches(Group(zone.Key, "Ground"), "Litter " + zone.Key, zone.Value, EnvMaterials.Litter, 0.009f);
        }

        /// <summary>The shutter boxes and the parapet stand out from the wall; a sign has to hang in front of them.</summary>
        private const float SignFront = 0.24f;

        private static bool IsHidden(Side side, float along) => s_Plan.HidesSigns.Any(high => Vector3.Distance(side.At(along, 0f), high.Spot) < high.Reach);

        private static Mesh Builtin(PrimitiveType type)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            Mesh mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        // ---- Streets

        private static void DressStreets(List<Side> sides)
        {
            int sign = 0, tall = 0;
            var talls = new List<(Side Side, float Along)>();
            var wides = new List<(Side Side, float Along)>();
            foreach ((Side side, float along, float width, string piece) in s_Fronts)
            {
                Transform parent = Group(side.Zone, "Street");
                bool clear = KeepClear(side, along), named = false;
                if (width > 3f)
                {
                    if (piece == "Facade_Shutter_4m" || piece == "Facade_Accordion_4m")
                    {
                        if (Chance(0.55f))
                        {
                            named = !IsHidden(side, along);
                            if (named) wides.Add((side, along));
                            if (named)
                                Place(parent, side.Area.Kind == ZoneKind.Market ? MarketSigns[sign++ % MarketSigns.Length] : AlleySigns[sign++ % AlleySigns.Length], side.At(along, SignHeight, SignFront), side.Yaw);
                        }
                        else if (!clear) Awning(parent, side, along);
                    }
                    else if (piece == "Facade_House_4m" || piece == "Facade_Louvre_4m")
                    {
                        if (Chance(0.5f)) Place(parent, "Aircon_Outdoor", side.At(along + Range(-1.4f, 1.4f), 3.15f), side.Yaw);
                    }
                    else
                    {
                        if (Chance(0.7f)) Place(parent, "Cable_Wall_2m", side.At(along + Range(-0.8f, 0.8f), Range(2.9f, 3.4f)), side.Yaw);
                        if (side.Area.Kind == ZoneKind.Alley && Chance(0.5f)) Place(parent, "Meter_Cluster", side.At(along + Range(-1f, 1f), 2.5f), side.Yaw);
                    }
                    if ((side.Area.Kind == ZoneKind.Alley || side.Area.Kind == ZoneKind.Cross) && !clear && Chance(0.3f) && !named)
                        talls.Add((side, along + width * 0.5f - 0.15f));
                    if (Chance(0.55f)) Stain(parent, Chance(0.5f) ? "DecalLeakA" : "DecalLeakB", side, along + Range(-1f, 1f), 2.9f, new Vector2(Range(1.6f, 2.6f), 2f));
                    if (Chance(0.5f)) Stain(parent, "DecalDampFoot", side, along, 0.55f, new Vector2(width, 1.1f));
                    if (piece.StartsWith("Wall_", StringComparison.Ordinal) && Chance(0.35f)) Stain(parent, "DecalStencil", side, along + Range(-0.8f, 0.8f), 1.6f, new Vector2(1.1f, 1.1f));
                }
                // Shallow things in the strip along the wall that no body's centre can enter.
                if (Chance(0.5f)) Foot(parent, side, along + Range(-0.35f, 0.35f) * width);
                if (width > 3f && Chance(0.22f)) Place(parent, "Debris_Paper", side.At(along, 0.004f, Range(0.9f, 1.5f)), Range(0f, 360f));
            }
            // A sign across the street next to one along the wall covers half of it.
            foreach ((Side side, float along) in talls)
                if (!wides.Any(wide => wide.Side == side && Mathf.Abs(wide.Along - along) < 2.6f))
                    Place(Group(side.Zone, "Street"), TallSigns[tall++ % TallSigns.Length], side.At(along, 3.3f), side.Yaw);
            foreach (Side side in sides.Where(side => side.Area.Indoors && side.Area.Kind != ZoneKind.Shop))
                for (float along = side.From + 0.7f; along < side.To - 0.6f; along += Range(1.3f, 2.4f))
                    if (Chance(0.6f) && !NearDoor(side, along)) Foot(Group(side.Zone, "Props"), side, along);
            BuildCables(sides);
        }

        private static bool NearDoor(Side side, float along) =>
            s_Plan.Openings.Any(gap => gap.AlongX == side.AlongX && Mathf.Abs(gap.Line - side.Line) < 0.1f && along > gap.From - 0.9f && along < gap.To + 0.9f);

        private static void Awning(Transform parent, Side side, float along)
        {
            if (Chance(0.6f)) Swap(Place(parent, "Awning_Tarp_3m", side.At(along, 3.05f), side.Yaw), "TarpStripe", Pick(Tarps));
            else Swap(Place(parent, "Awning_Tin_3m", side.At(along, 2.95f), side.Yaw), "TinGrey", Chance(0.5f) ? "TinRust" : "TinGrey");
        }

        private static void Foot(Transform parent, Side side, float along)
        {
            string piece = Pick(Clutter);
            Vector3 size = EnvKit.Get(piece).Size;
            if (LevelFurniture.Blocks(s_Plan, side.At(along, 0f, 0.35f), 0.55f)) return;
            float yaw = side.Yaw + Range(-14f, 14f);
            Place(parent, piece, side.At(along, 0f, size.z * 0.5f + 0.05f), yaw);
            if (piece.StartsWith("Stool", StringComparison.Ordinal)) Place(parent, "Stool_Red", side.At(along + 0.42f, 0f, 0.24f), Range(0f, 90f));
            if (piece == "Foam_Box" && Chance(0.5f)) Place(parent, "Fish_Tray", side.At(along, 0.345f, size.z * 0.5f + 0.05f), yaw);
            if (piece == "Trash_Bag" && Chance(0.6f)) Place(parent, "Trash_Bag", side.At(along + 0.45f, 0f, 0.28f), Range(0f, 360f), Vector3.one * Range(0.75f, 0.95f));
        }

        private static void Stain(Transform parent, string material, Side side, float along, float height, Vector2 size)
        {
            var host = new GameObject(material);
            host.transform.SetParent(parent, false);
            host.transform.SetPositionAndRotation(side.At(along, height, 0.1f), Quaternion.LookRotation(-side.Normal));
            var decal = host.AddComponent<DecalProjector>();
            decal.material = EnvKit.Material(material);
            decal.size = new Vector3(size.x, size.y, DecalDepth);
            decal.pivot = new Vector3(0f, 0f, DecalDepth * 0.5f);
            decal.drawDistance = 32f;
            decal.fadeScale = 0.8f;
            decal.startAngleFade = 60f;
            decal.endAngleFade = 85f;
        }

        private static bool High(Side side, float along) => along > side.From && along < side.To && HouseAt(side, along).Floors > 0;

        private static void BuildCables(List<Side> sides)
        {
            foreach (Side side in sides)
            {
                // Once per alley: the side that faces up the axis, four metres wide.
                Zone zone = s_Zones.First(z => z.Name == side.Zone);
                float across = side.AlongX ? zone.Size.z : zone.Size.x;
                if (side.Facing < 0 || across > 6.5f || side.Area.Kind == ZoneKind.Alcove || side.Area.Indoors) continue;
                Transform parent = Group(side.Zone, "Cables");
                Side opposite = sides.FirstOrDefault(other => other.Area == side.Area && other.AlongX == side.AlongX && other.Facing != side.Facing);
                float half = across * 0.5f - Face;
                for (float along = side.From + Range(1.5f, 4f); along < side.To - 1.5f; along += Range(4f, 7.5f))
                {
                    Vector3 middle = side.At(along, Range(5.2f, 7.4f), half);
                    float turn = Range(-24f, 24f), sag = Range(0.6f, 1f);
                    // A wire needs a wall at both ends; over a low wall it would end in the air.
                    if (!High(side, along) || opposite == null || !High(opposite, along)) continue;
                    Place(parent, across < 5f ? "Cable_Span_4m" : "Cable_Span_8m", middle, side.Yaw + 90f + turn, new Vector3(across < 5f ? 1f : across / 8f, sag, 1f));
                }
                for (float along = side.From + 6f; along < side.To - 4f; along += 11.6f)
                {
                    // From house to house along the fronts, not over the middle of the street.
                    Vector3 middle = side.At(along, 6.2f + Range(-0.2f, 0.2f), 0.5f + Range(0f, 0.3f));
                    if (High(side, along - 5.8f) && High(side, along + 5.8f)) Place(parent, "Cable_Span_12m", middle, side.AlongX ? 0f : 90f);
                }
            }
        }
    }
}
