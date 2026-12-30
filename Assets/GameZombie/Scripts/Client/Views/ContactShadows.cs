using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>
    /// A soft dark patch on the ground under every zombie, corpse and survivor near the camera. Without it they seem to float
    /// wherever only baked lamps shine. One instanced call for all.
    /// </summary>
    internal sealed class ContactShadows
    {
        /// <summary>Where a body touches the ground.</summary>
        public struct Mark { public Vector3 Center; public float Yaw, Width, Length, Strength; }

        private const float Reach = 35f, FadeFrom = 24f, Dark = 0.8f, InMoonlight = 0.85f;
        /// <summary>Where the lamps throw real shadows the patch only darkens what lies right under the body.</summary>
        private const float BesideCasts = 0.62f;
        private const float Standing = 0.95f, LyingWidth = 1.2f, LyingLength = 2.2f, Above = 0.015f;
        /// <summary>Bodies per frame that look up at the moon; it does not move and they are not fast.</summary>
        private const int LooksPerFrame = 6;

        private readonly Matrix4x4[] _at;
        private readonly float[] _light;
        private readonly Material _material;
        private readonly Mesh _quad;
        private SurvivorView[] _survivors;
        private int _nextLook;

        public ContactShadows(Material material, int zombies)
        {
            _material = material;
            _survivors = Object.FindObjectsByType<SurvivorView>();
            _at = new Matrix4x4[zombies + _survivors.Length + 1];
            _light = new float[_at.Length];
            System.Array.Fill(_light, 1f);
            _quad = new Mesh
            {
                name = "Contact Shadow", vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
        }

        public int Count { get; private set; }
        /// <summary>Flat, one metre wide, for anybody who draws on the ground.</summary>
        public Mesh Quad => _quad;

        public void Release() => Object.Destroy(_quad);

        /// <summary>lying: 0 on its feet, 1 on the ground. forward: which way from the feet a lying body stretches.</summary>
        public static Mark MarkOf(Vector3 feet, float yaw, float speed, float lying, float forward, float strength)
        {
            float run = Mathf.Clamp01(speed / 5f) * (1f - lying);
            Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return new Mark
            {
                Center = feet + ahead * (0.85f * forward * lying), Yaw = yaw, Strength = strength,
                Width = Mathf.Lerp(Standing, LyingWidth, lying), Length = Mathf.Lerp(Standing * (1f + 0.45f * run), LyingLength, lying)
            };
        }

        /// <param name="cart">What the showman pulls behind him, if he is there.</param>
        public void Draw(IMatchView view, ZombieAnimator animator, Vector3 eye, int layer, BossCart cart = null)
        {
            Light moon = RenderSettings.sun;
            Vector3 toMoon = moon != null && moon.isActiveAndEnabled ? -moon.transform.forward : Vector3.zero;
            Count = 0;
            int zombies = animator.SlotCount;
            for (int slot = 0; slot < zombies; slot++)
                if (animator.IsShown(slot)) Add(slot, animator.GroundMark(slot), eye, toMoon);
            for (int i = 0; i < _survivors.Length; i++)
            {
                SurvivorView survivor = _survivors[i];
                Vector3 feet = survivor.transform.position;
                // Whoever the camera looks through has no body to stand on it.
                if (!survivor.isActiveAndEnabled || (new Vector2(feet.x - eye.x, feet.z - eye.z)).sqrMagnitude < 0.2f) continue;
                ref readonly SurvivorState state = ref view.Survivor(survivor.SurvivorId);
                Add(zombies + i, MarkOf(feet, survivor.transform.eulerAngles.y, state.Velocity.magnitude, state.Life == LifeState.Healthy ? 0f : 1f, 0f, 1f), eye, toMoon);
            }
            if (cart != null && cart.IsShown) Add(_at.Length - 1, new Mark { Center = cart.Place, Yaw = cart.Turn.eulerAngles.y, Width = 2.7f, Length = 2.2f, Strength = 1f }, eye, toMoon);
            _nextLook = (_nextLook + LooksPerFrame) % _at.Length;
            if (Count == 0) return;
            var parameters = new RenderParams(_material) { worldBounds = new Bounds(eye, Vector3.one * (Reach * 2f + 6f)), layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, motionVectorMode = MotionVectorGenerationMode.Camera };
            Graphics.RenderMeshInstanced(parameters, _quad, 0, _at, Count);
        }

        private void Add(int id, in Mark mark, Vector3 eye, Vector3 toMoon)
        {
            float distance = Vector3.Distance(mark.Center, eye);
            if (distance >= Reach) return;
            // Real moonlight throws a real shadow, and the patch steps back.
            int turn = id - _nextLook;
            if (toMoon != Vector3.zero && turn >= 0 && turn < LooksPerFrame)
                _light[id] = Physics.Raycast(mark.Center + Vector3.up * 0.3f, toMoon, 60f, GameLayers.WorldMask) ? 1f : InMoonlight;
            float strength = Dark * (LampCasts.Wanted ? BesideCasts : 1f) * mark.Strength * _light[id] * Mathf.Clamp01((Reach - distance) / (Reach - FadeFrom));
            if (strength < 0.01f) return;
            _at[Count++] = Matrix4x4.TRS(mark.Center + Vector3.up * Above, Quaternion.Euler(0f, mark.Yaw, 0f), new Vector3(mark.Width, strength, mark.Length));
        }
    }
}
