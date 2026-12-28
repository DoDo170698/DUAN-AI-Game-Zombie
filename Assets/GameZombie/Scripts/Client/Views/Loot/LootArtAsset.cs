using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// One prefab for everything that can lie on the ground, made by LootArtBuilder. The root stands on the ground; the only
    /// child, Visual, is turned the way the thing lies there.
    /// </summary>
    [CreateAssetMenu(menuName = "GameZombie/Art/Loot", fileName = "ART_Loot")]
    public sealed class LootArtAsset : ScriptableObject
    {
        /// <summary>The mat by the start is made for so many guns side by side, each with so much room.</summary>
        public const int MostOnMat = 8;
        public const float EachOnMat = 0.4f, MatDepth = 1.35f;

        public const string GlowName = "Glow";

        [Tooltip("By FindCode. Empty where no thing has that number.")]
        [SerializeField] internal GameObject[] _things = new GameObject[0];
        [SerializeField] internal GameObject _mat, _smallMat;
        [Tooltip("In flight: the arrow of the crossbow and the shell of the launcher, along +Z.")]
        [SerializeField] internal GameObject _arrow, _shell;

        public GameObject Of(int code) => code > 0 && code < _things.Length ? _things[code] : null;
        public GameObject Of(GearKind gear) => gear == GearKind.None ? null : Of(FindCode.Of(gear));
        public GameObject Mat => _mat;
        public GameObject SmallMat => _smallMat;
        public GameObject Arrow => _arrow;
        public GameObject Shell => _shell;

        /// <summary>The bare thing around its own middle, upright, for a hand or for the air. Null when there is no model.</summary>
        public Transform Loose(GearKind gear, Transform parent, int layer)
        {
            GameObject prefab = Of(gear);
            if (prefab == null) return null;
            var root = new GameObject(gear.ToString()) { layer = layer }.transform;
            GameObject thing = Instantiate(prefab, root);
            Transform visual = thing.transform.GetChild(0);
            // Sticks and strings were modelled along +Z, bottles stand.
            visual.localPosition = Vector3.zero;
            visual.localRotation = gear == GearKind.Grenade || gear == GearKind.Firecracker ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
            // Measured while it still hangs on nothing: a hand has another size and turn.
            Bounds bounds = default;
            foreach (MeshRenderer part in thing.GetComponentsInChildren<MeshRenderer>(true))
            {
                part.gameObject.layer = layer;
                // The rim that says "take me" is for things on the ground.
                if (part.name.StartsWith(GlowName)) part.enabled = false;
                if (bounds.size == Vector3.zero) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);
            }
            // One size is enough for something that small.
            foreach (LODGroup levels in thing.GetComponentsInChildren<LODGroup>(true)) levels.ForceLOD(0);
            visual.localPosition = -bounds.center;
            root.SetParent(parent, false);
            return root;
        }
    }
}
