using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// What special zombies have besides a body: the helmets they lost, the light of the nearest speaker and the wave when one
    /// bursts, the current of the cable thief, the load of the porter; and the decoy of the team, which is built like a speaker.
    /// </summary>
    internal sealed class SpecialProps
    {
        private const float LightRange = 5f, LightStrength = 5f, WaveSeconds = 0.6f, WaveBright = 0.5f;
        // Middle of the helmet on a standing zombie; the lamps of the speaker, a little behind them so that its back is lit too.
        private static readonly Vector3 HelmetPlace = new Vector3(0f, 1.7f, 0.03f), LampPlace = new Vector3(0f, 1.3f, -0.75f);

        private readonly LooseHelmets _helmets;
        private readonly Light _light;
        private readonly Material _waveMaterial;
        private readonly Matrix4x4[] _wave = new Matrix4x4[1];
        private Vector3 _waveCenter;
        private float _waveLeft, _waveRadius;
        // Null in a project whose assets were not built since these came.
        private readonly ArcMesh _arcs;
        private readonly CableArcs _cable;
        private readonly LooseGoods _goods;
        private readonly PorterLoad _porter;
        private readonly DecoySpeaker _decoy;
        private Vector3 _decoyPlace;
        private DecoyMode _decoyMode;

        public SpecialProps(SpecialZombieArt art, Transform parent)
        {
            _helmets = new LooseHelmets(art.LooseHelmet, art.LooseHelmetMaterial);
            _waveMaterial = art.StunWave;
            _light = new GameObject("Speaker Light").AddComponent<Light>();
            _light.transform.SetParent(parent, false);
            _light.type = LightType.Point;
            _light.range = LightRange;
            _light.shadows = LightShadows.None;
            _light.enabled = false;
            _light.gameObject.AddComponent<UniversalAdditionalLightData>();
            if (art.Arc == null) return;
            _arcs = new ArcMesh(art.Arc);
            _cable = new CableArcs(parent);
            if (art.Decoy.Length > 0) _decoy = new DecoySpeaker(art.Decoy, art.DecoyMaterial, parent);
            if (!art.Porter.IsWired) return;
            _goods = new LooseGoods(art.Porter);
            _porter = new PorterLoad(art.Porter, _goods);
        }

        public int HelmetCount => _helmets.Count;
        internal LooseGoods Goods => _goods;
        internal PorterLoad Porter => _porter;
        internal CableArcs Cable => _cable;
        internal DecoySpeaker Decoy => _decoy;
        internal ArcMesh Arcs => _arcs;

        public void Release() => _arcs?.Release();

        // ---- What happens in the match

        public void Strike(ZombieAnimator animator, in GameplayEvent e) => _cable?.Strike(animator, e);
        public void Discharge(Vector3 feet, float radius) => _cable?.Burst(feet, radius);
        public void KnockBasket(int slot, int part, Vector3 direction) => _porter?.Knock(slot, part, direction);
        public void BreakBasket(int slot, int part, Vector3 direction) => _porter?.Break(slot, part, direction);
        /// <summary>Before the animator turns him into a corpse.</summary>
        public void DropLoad(int slot, Vector3 direction) => _porter?.Kill(slot, direction);

        /// <summary>The decoy of the team, for this frame. It is drawn with the next Update.</summary>
        public void ShowDecoy(Vector3 place, DecoyMode mode) => (_decoyPlace, _decoyMode) = (place, mode);

        public void KnockOffHelmet(ZombieAnimator animator, int slot, Vector3 direction)
        {
            if (!animator.IsShown(slot)) return;
            Quaternion turn = Quaternion.Euler(0f, animator.Yaw(slot), 0f);
            _helmets.Throw(animator.Position(slot) + turn * HelmetPlace, turn, direction);
        }

        public void Burst(Vector3 feet, float radius)
        {
            _waveCenter = feet + Vector3.up * 0.06f;
            _waveRadius = radius;
            _waveLeft = WaveSeconds;
        }

        /// <param name="quad">Flat, one metre wide.</param>
        public void DrawWave(Mesh quad, float bright, float dt)
        {
            if (_waveLeft <= 0f) return;
            float t = 1f - _waveLeft / WaveSeconds, size = 2f * _waveRadius * (1f - (1f - t) * (1f - t));
            _waveLeft -= dt;
            _wave[0] = Matrix4x4.TRS(_waveCenter, Quaternion.identity, new Vector3(Mathf.Max(0.1f, size), WaveBright * bright * (1f - t * t), Mathf.Max(0.1f, size)));
            var parameters = new RenderParams(_waveMaterial) { worldBounds = new Bounds(_waveCenter, Vector3.one * (2f * _waveRadius + 1f)), shadowCastingMode = ShadowCastingMode.Off };
            Graphics.RenderMeshInstanced(parameters, quad, 0, _wave, 1);
        }

        /// <param name="calm">"Reduce flashes".</param>
        public void Update(IMatchView view, ZombieAnimator animator, Vector3 eye, bool calm, float dt)
        {
            ISpecialView specials = view.Specials;
            _helmets.Step(dt);
            _helmets.Draw(eye);
            _arcs?.Begin(eye);
            _cable?.Update(view, animator, _arcs, eye, calm, dt);
            _porter?.Update(specials, animator, _arcs, eye, dt);
            _decoy?.Show(_decoyPlace, _decoyMode, _arcs, eye, calm, dt);
            _arcs?.Draw();
            _goods?.Step(dt);
            _goods?.Draw(eye);
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < specials.Capacity; i++)
            {
                ref readonly SpecialState special = ref specials.Get(i);
                if (special.Kind != SpecialKind.Speaker || special.Phase == SpecialPhase.Broken || !animator.IsShown(special.Slot)) continue;
                float distance = (animator.Position(special.Slot) - eye).sqrMagnitude;
                if (distance < best) (nearest, best) = (special.Slot, distance);
            }
            _light.enabled = nearest >= 0;
            if (nearest < 0) return;
            Vector3 lamps = animator.Lamps(nearest);
            float strongest = Mathf.Max(lamps.x, Mathf.Max(lamps.y, lamps.z), 0.01f);
            _light.transform.position = animator.Position(nearest) + Quaternion.Euler(0f, animator.Yaw(nearest), 0f) * LampPlace;
            // Never a pure colour: skin and cloth must stay readable in it.
            _light.color = Color.Lerp(Color.white, new Color(lamps.x, lamps.y, lamps.z) / strongest, 0.75f);
            _light.intensity = LightStrength * strongest;
        }
    }
}
