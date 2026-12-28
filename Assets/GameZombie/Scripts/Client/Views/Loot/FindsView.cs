using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Guns and gear on the ground, and the mats under them. A place changes when somebody leaves his old gun there. They are made
    /// when they are needed: no scene has to know what the seed puts where.
    /// </summary>
    internal sealed class FindsView
    {
        private struct Place { public GameObject Thing; public byte Code; }

        private readonly LootArtAsset _art;
        private readonly Transform _parent;
        private readonly List<GameObject> _mats = new List<GameObject>();
        private Place[] _places = new Place[0];

        public FindsView(LootArtAsset art, Transform parent)
        {
            _art = art;
            _parent = parent;
        }

        /// <summary>For another match.</summary>
        public void Clear()
        {
            foreach (Place place in _places) Remove(place.Thing);
            foreach (GameObject mat in _mats) Remove(mat);
            _mats.Clear();
            _places = new Place[0];
        }

        public void Show(IMatchView view)
        {
            IReadOnlyList<FindSpot> spots = view.Level.Finds;
            if (_places.Length != spots.Count)
            {
                Clear();
                _places = new Place[spots.Count];
                SpreadMats(view, spots);
            }
            for (int i = 0; i < _places.Length; i++)
            {
                ref readonly PickupState pickup = ref view.Pickup(view.Level.FirstFind + i);
                byte code = pickup.Available ? FindCode.Of(pickup) : (byte)0;
                ref Place place = ref _places[i];
                if (code == place.Code) continue;
                place.Code = code;
                Remove(place.Thing);
                GameObject prefab = _art.Of(code);
                place.Thing = prefab == null ? null : Object.Instantiate(prefab, spots[i].Position + Vector3.up * MatThickness, Quaternion.Euler(0f, spots[i].Yaw + Askew(i), 0f), _parent);
            }
        }

        private void SpreadMats(IMatchView view, IReadOnlyList<FindSpot> spots)
        {
            Vector3 middle = Vector3.zero;
            float yaw = 0f;
            int together = 0;
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots[i].OnMat)
                {
                    if (together++ == 0) yaw = spots[i].Yaw;
                    middle += spots[i].Position;
                }
                else if (view.Pickup(view.Level.FirstFind + i).Available) Lay(_art.SmallMat, spots[i].Position, spots[i].Yaw);
            }
            if (together > 0) Lay(_art.Mat, middle / together, yaw, together / (float)LootArtAsset.MostOnMat);
        }

        private void Lay(GameObject mat, Vector3 position, float yaw, float width = 1f)
        {
            if (mat == null) return;
            GameObject laid = Object.Instantiate(mat, position, Quaternion.Euler(0f, yaw, 0f), _parent);
            laid.transform.localScale = new Vector3(width, 1f, 1f);
            _mats.Add(laid);
        }

        private const float MatThickness = 0.012f;

        /// <summary>Nobody lays things out with a ruler, and every machine shows the same.</summary>
        private static float Askew(int spot) => spot * 37 % 17 - 8;

        private static void Remove(GameObject thing)
        {
            if (thing != null) Object.Destroy(thing);
        }
    }
}
