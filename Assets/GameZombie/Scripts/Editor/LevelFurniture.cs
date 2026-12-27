using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Furniture and wreckage, all of it against a wall. Heavy pieces get one plain box, so that bodies and bullets stop where
    /// the eye expects; LevelBuilder.Validate still proves every route afterwards. The pieces of the map say what stands where.
    /// </summary>
    internal static class LevelFurniture
    {
        internal readonly struct Item
        {
            public readonly string Zone, Piece;
            public readonly Vector3 Position;
            public readonly float Yaw;
            /// <summary>Width, height, depth of the box as seen from the front; zero for things one walks through.</summary>
            public readonly Vector3 Solid;
            /// <summary>Metres from the pivot back to the middle of the box.</summary>
            public readonly float Back;

            public Item(string zone, string piece, float x, float z, float yaw, Vector3 solid = default, float back = 0f, float y = 0f)
            {
                Zone = zone;
                Piece = piece;
                Position = new Vector3(x, y, z);
                Yaw = yaw;
                Solid = solid;
                Back = back;
            }

            public Item Moved(Vector3 by) => new Item(Zone, Piece, Position.x + by.x, Position.z + by.z, Yaw, Solid, Back, Position.y);
        }

        internal static readonly Vector3 Tv = new Vector3(1.2f, 1f, 0.45f), Wardrobe = new Vector3(1.28f, 2f, 0.59f), Bed = new Vector3(1.63f, 0.5f, 2.05f), Kitchen = new Vector3(2f, 0.85f, 0.6f),
            Fridge = new Vector3(0.58f, 1.3f, 0.6f), Sofa = new Vector3(1.8f, 0.8f, 0.75f), Bench = new Vector3(2.19f, 0.8f, 0.6f), Booth = new Vector3(2.1f, 2.5f, 1.7f),
            ShelterBack = new Vector3(6.1f, 0.95f, 0.15f), Sandbags = new Vector3(2.08f, 1.05f, 0.7f), Mast = new Vector3(0.35f, 2f, 0.35f), Generator = new Vector3(0.8f, 0.6f, 0.6f),
            Barricade = new Vector3(3f, 1.3f, 1.2f), Heap = new Vector3(1.8f, 0.7f, 0.9f), Fallen = new Vector3(1.8f, 0.5f, 1.2f), Parked = new Vector3(1.8f, 1.1f, 0.6f), Fence = new Vector3(1.85f, 1.05f, 0.4f);

        /// <summary>The boxes. The pictures come with the rest of the level art.</summary>
        public static void Build(Transform collision, LevelPlan plan)
        {
            foreach (Item item in plan.Furniture)
            {
                if (item.Solid == Vector3.zero) continue;
                bool turned = Mathf.Abs(Mathf.Sin(item.Yaw * Mathf.Deg2Rad)) > 0.7f;
                Vector3 center = item.Position + Quaternion.Euler(0f, item.Yaw, 0f) * Vector3.back * item.Back + Vector3.up * item.Solid.y * 0.5f;
                SceneKit.Box(Zone(collision, item.Zone), "Prop " + item.Piece, center, turned ? new Vector3(item.Solid.z, item.Solid.y, item.Solid.x) : item.Solid, "M_Stall", obstacle: true);
            }
        }

        private static Transform Zone(Transform collision, string name)
        {
            Transform zone = collision.Find(name);
            if (zone != null) return zone;
            zone = new GameObject(name).transform;
            zone.SetParent(collision, false);
            return zone;
        }

        /// <summary>Would something of this size at this spot stand in the furniture?</summary>
        internal static bool Blocks(LevelPlan plan, Vector3 spot, float reach)
        {
            foreach (Item item in plan.Furniture)
            {
                Vector3 local = Quaternion.Euler(0f, -item.Yaw, 0f) * (spot - item.Position);
                Vector3 size = item.Solid != Vector3.zero ? item.Solid : item.Position.y > 0f ? Vector3.zero : new Vector3(1f, 0f, 0.8f);
                if (item.Piece == "Shelter_Waiting") size.z = 2.3f;
                if (size != Vector3.zero && Mathf.Abs(local.x) < size.x * 0.5f + reach && Mathf.Abs(local.z) < size.z * 0.5f + reach) return true;
            }
            return false;
        }
    }
}
