using System.Collections.Generic;
using GameZombie.Host;
using UnityEngine;

namespace GameZombie.Client
{
    public enum SurfaceKind : byte { Concrete, Metal, Wood, Soft }

    /// <summary>What a world collider is made of, for bullet marks. Put it on the collider or on a parent; without it the names decide.</summary>
    public sealed class SurfaceTag : MonoBehaviour
    {
        [SerializeField] private SurfaceKind _kind;
        public SurfaceKind Kind { get => _kind; set => _kind = value; }

        private static readonly string[] Metal = { "gate", "metal", "steel", "shutter", "pole", "lamp", "aircon", "gas", "door", "tin", "roof", "car", "van", "bike", "radio", "switch", "rail" };
        private static readonly string[] Wood = { "wood", "stall", "table", "chair", "crate", "shelf", "pallet", "bench", "bamboo" };
        private static readonly string[] Soft = { "trash", "cardboard", "tarp", "cloth", "sack", "awning", "mattress" };

        /// <summary>Every world collider of the loaded scenes, looked up once so that a shot costs no string work.</summary>
        public static Dictionary<Collider, SurfaceKind> ReadLevel()
        {
            var kinds = new Dictionary<Collider, SurfaceKind>();
            foreach (Collider collider in FindObjectsByType<Collider>(FindObjectsInactive.Include))
                if (collider.gameObject.layer == GameLayers.World) kinds[collider] = Of(collider);
            return kinds;
        }

        internal static SurfaceKind Of(Collider collider)
        {
            var tag = collider.GetComponentInParent<SurfaceTag>(true);
            if (tag != null) return tag.Kind;
            string name = collider.name.ToLowerInvariant();
            return Has(name, Metal) ? SurfaceKind.Metal : Has(name, Wood) ? SurfaceKind.Wood : Has(name, Soft) ? SurfaceKind.Soft : SurfaceKind.Concrete;
        }

        private static bool Has(string name, string[] words)
        {
            foreach (string word in words)
                if (name.Contains(word)) return true;
            return false;
        }
    }
}
