using GameZombie.Host;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>In the order of HornMode in the cards of the team.</summary>
    internal enum DecoyMode : byte { None, Ready, Playing, Spent }

    /// <summary>
    /// The loudspeaker on wheels the team may leave as a decoy. It waits with one steady lamp, dances with all of them while it
    /// plays, and stays there dark. Rings on the ground say that it calls, without covering whoever comes for it.
    /// </summary>
    internal sealed class DecoySpeaker
    {
        /// <summary>On the front of the box, see ZombieSpecialBuilder.Decoy: the cones and the lamps around them, and how high it stands.</summary>
        internal static readonly Vector3 Low = new Vector3(0f, 0.33f, 0.34f), High = new Vector3(0f, 0.71f, 0.34f);
        private const float LightRange = 6f, LightStrength = 6f, RingRadius = 4.5f, RingSeconds = 1f, ShadowDistance = 25f, WallDistance = 3f;
        private static readonly Color Steady = new Color(0.25f, 0.9f, 0.45f);

        private readonly Mesh[] _lods;
        private readonly Material _material;
        private readonly Light _light;
        private readonly SpecialDraw.Instance[] _one = new SpecialDraw.Instance[1];
        private Vector3 _asked, _place;
        private Quaternion _turn;
        private float _clock;
        private bool _stands;

        public DecoySpeaker(Mesh[] lods, Material material, Transform parent)
        {
            _lods = lods;
            _material = material;
            _light = new GameObject("Decoy Light").AddComponent<Light>();
            _light.transform.SetParent(parent, false);
            _light.type = LightType.Point;
            _light.range = LightRange;
            _light.shadows = LightShadows.None;
            _light.enabled = false;
            _light.gameObject.AddComponent<UniversalAdditionalLightData>();
        }

        internal Quaternion Turn => _turn;
        internal bool IsLit => _light.enabled;

        public void Show(Vector3 place, DecoyMode mode, ArcMesh arcs, Vector3 eye, bool calm, float dt)
        {
            if (mode == DecoyMode.None)
            {
                _light.enabled = _stands = false;
                return;
            }
            if (!_stands || (place - _asked).sqrMagnitude > 0.01f)
            {
                (_asked, _turn, _stands) = (place, AwayFromWalls(place), true);
                // The match says where one can walk, which is a little above the ground.
                _place = Physics.Raycast(place + Vector3.up * 0.4f, Vector3.down, out RaycastHit ground, 1f, GameLayers.WorldMask) ? ground.point : place;
                _clock = 0f;
            }
            _clock += dt;
            bool plays = mode == DecoyMode.Playing;
            Vector3 lamps = mode == DecoyMode.Spent ? Vector3.zero : plays ? SpecialZombieArt.Lamps(_clock, calm ? 1f : 0f) : new Vector3(Steady.r, Steady.g, Steady.b) * 0.35f;
            // It jumps on every beat, by no more than its wheels give.
            float beat = Mathf.Repeat(_clock * 2f, 1f), hop = plays ? 0.022f * Mathf.Exp(-7f * beat) * Mathf.Sin(beat * 18f) : 0f;
            Matrix4x4 before = _one[0].objectToWorld;
            Matrix4x4 now = Matrix4x4.TRS(_place + Vector3.up * Mathf.Max(0f, hop), _turn * Quaternion.Euler(hop * 60f, 0f, 0f), Vector3.one);
            _one[0] = new SpecialDraw.Instance { objectToWorld = now, prevObjectToWorld = _clock > dt ? before : now };
            float far = Vector3.Distance(_place, eye);
            SpecialDraw.Solid(_lods[Mathf.Min(_lods.Length - 1, far < 8f ? 0 : far < 20f ? 1 : 2)], _material, new Bounds(_place + Vector3.up * 0.6f, Vector3.one * 2f), _one, 1, far < ShadowDistance);

            float strongest = Mathf.Max(lamps.x, Mathf.Max(lamps.y, lamps.z));
            _light.enabled = strongest > 0f;
            if (strongest <= 0f) return;
            var pure = new Color(lamps.x / strongest, lamps.y / strongest, lamps.z / strongest);
            _light.transform.position = now.MultiplyPoint3x4(High + Vector3.forward * 0.55f);
            _light.color = Color.Lerp(Color.white, pure, 0.75f);
            _light.intensity = LightStrength * strongest * (plays ? 1f : 0.6f);
            Glow(arcs, now.MultiplyPoint3x4(High), 0.3f, pure * (1.1f * strongest));
            if (!plays) return;
            Glow(arcs, now.MultiplyPoint3x4(Low), 0.36f, new Color(lamps.y, lamps.z, lamps.x) * 1.1f);
            // Two rings under way at any time, faint: they say where the noise is, not where it hurts.
            for (int i = 0; i < 2; i++)
            {
                float t = Mathf.Repeat(_clock / (2f * RingSeconds) + i * 0.5f, 1f);
                Color warm = new Color(1f, 0.72f, 0.3f, 0f) * ((calm ? 0.25f : 0.5f) * (1f - t) * Mathf.Min(1f, t * 8f));
                arcs.Ring(_place + Vector3.up * 0.06f, Mathf.Lerp(0.6f, RingRadius, t), 0.22f, warm);
            }
        }

        private static void Glow(ArcMesh arcs, Vector3 at, float radius, Color color) => arcs.Spot(at, radius, new Color(color.r, color.g, color.b, 0.15f));

        /// <summary>With its back to the nearest wall, so whoever looks for it sees the lamps.</summary>
        internal static Quaternion AwayFromWalls(Vector3 place)
        {
            float nearest = WallDistance;
            Vector3 front = Vector3.back;
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (!Physics.Raycast(place + Vector3.up * 0.6f, way, out RaycastHit hit, nearest, GameLayers.WorldMask)) continue;
                nearest = hit.distance;
                front = hit.normal;
            }
            front.y = 0f;
            return Quaternion.LookRotation(front.sqrMagnitude > 0.01f ? front.normalized : Vector3.back);
        }
    }
}
