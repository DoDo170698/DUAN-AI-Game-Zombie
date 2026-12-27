using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// The torches of the guards: a shell of light for each, seen from afar, and one real lamp for the nearest. The beams over
    /// powered circles are drawn in the same call.
    /// </summary>
    internal sealed class GuardLamp
    {
        private const int MostGuards = 4;
        private const float Reach = 28f, BeamLength = 9f, BeamRadius = 1.7f, Strength = 55f, LampHeight = 6.4f, IntoGround = 2.5f;
        /// <summary>Shells inside each other over a powered circle: together they look like one body of light, not like a tent.</summary>
        private const int Shells = 3;

        private readonly BossArt _art;
        private readonly Light _light;
        private readonly Matrix4x4[] _beams;
        private int _count;

        public GuardLamp(BossArt art, Transform parent, int circles)
        {
            _art = art;
            _beams = new Matrix4x4[MostGuards + circles * Shells];
            _light = new GameObject("Guard Torch").AddComponent<Light>();
            _light.transform.SetParent(parent, false);
            _light.type = LightType.Spot;
            _light.spotAngle = 36f;
            _light.innerSpotAngle = 13f;
            _light.range = 20f;
            _light.color = new Color(1f, 0.93f, 0.78f);
            _light.shadows = LightShadows.None;
            _light.enabled = false;
            _light.gameObject.AddComponent<UniversalAdditionalLightData>();
        }

        public int Draw(IMatchView view, ZombieAnimator animator, Vector3 eye)
        {
            _count = 0;
            ISpecialView specials = view.Specials;
            float best = Reach * Reach;
            bool lit = false;
            for (int i = 0; i < specials.Capacity; i++)
            {
                ref readonly SpecialState special = ref specials.Get(i);
                if (special.Kind != SpecialKind.Guard || !animator.IsShown(special.Slot) || _count >= MostGuards) continue;
                animator.Torch(special.Slot, out Vector3 from, out Quaternion turn);
                // The shell hangs down from its lamp.
                _beams[_count++] = Matrix4x4.TRS(from, turn * Quaternion.Euler(-90f, 0f, 0f), new Vector3(BeamRadius, BeamLength, BeamRadius));
                float distance = (from - eye).sqrMagnitude;
                if (distance >= best) continue;
                (best, lit) = (distance, true);
                _light.transform.SetPositionAndRotation(from, turn);
            }
            _light.enabled = lit;
            // Fades in, so that nobody sees it switch on.
            if (lit) _light.intensity = Strength * Mathf.Clamp01((Reach - Mathf.Sqrt(best)) / 5f);

            IBossView boss = view.Boss;
            int circles = Mathf.Min(boss.CircleCount, Mathf.Min(view.Level.Circles.Count, (_beams.Length - _count) / Shells));
            for (int i = 0; i < circles; i++)
            {
                if (boss.Circle(i).Mode != CircleMode.Powered) continue;
                for (int shell = 0; shell < Shells; shell++)
                {
                    // They end below the ground: a shell is dark at its foot, and here the foot is what one must see.
                    float radius = view.Config.Boss.circleRadius * IntoGround * (1f - 0.3f * shell);
                    _beams[_count++] = Matrix4x4.TRS(view.Level.Circles[i].Center + Vector3.up * LampHeight, Quaternion.identity, new Vector3(radius, LampHeight * IntoGround, radius));
                }
            }
            if (_count == 0) return 0;
            var parameters = new RenderParams(_art.BeamMaterial) { worldBounds = new Bounds(eye, Vector3.one * 160f), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, motionVectorMode = MotionVectorGenerationMode.Camera };
            Graphics.RenderMeshInstanced(parameters, _art.Beam, 0, _beams, _count);
            return 1;
        }
    }
}
