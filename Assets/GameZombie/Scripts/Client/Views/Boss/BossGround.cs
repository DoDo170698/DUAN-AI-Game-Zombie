using System.Collections.Generic;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>
    /// What the last stand writes on the ground: the fan the wave will sweep and the state of the three circles. Both follow the
    /// state of the match, not its events, so whoever joins late reads the same. Every state has a shape of its own and is
    /// told apart without colour.
    /// </summary>
    internal sealed class BossGround
    {
        private const float Above = 0.035f, SweepSeconds = 0.32f, Margin = 1.12f;
        private static readonly int StateId = Shader.PropertyToID("_State"), ShapeId = Shader.PropertyToID("_Shape");

        private readonly BossArt _art;
        private readonly Mesh _quad;
        private readonly MaterialPropertyBlock _fan = new MaterialPropertyBlock();
        private readonly Matrix4x4[] _circles;
        private Vector3 _sweepFrom, _sweepWay;
        private float _sweepLeft, _clock;

        public BossGround(BossArt art, Mesh quad, int circles)
        {
            _art = art;
            _quad = quad;
            _circles = new Matrix4x4[Mathf.Max(1, circles)];
        }

        /// <summary>The blow lands.</summary>
        public void Sweep(Vector3 feet, Vector3 way) => (_sweepFrom, _sweepWay, _sweepLeft) = (feet, way, SweepSeconds);

        public int Draw(in BossState boss, IBossView view, IReadOnlyList<CircleDef> places, BossConfig config, Vector3 feet, float bright, float dt)
        {
            _clock += dt;
            int calls = 0;
            if (boss.Act == BossAct.WaveWindup)
            {
                DrawFan(feet, boss.WaveDirection, config, 1f - Mathf.Clamp01(boss.ActLeft / config.waveWarningSeconds), 0f, 1f);
                calls++;
            }
            if (_sweepLeft > 0f)
            {
                float t = 1f - _sweepLeft / SweepSeconds;
                _sweepLeft -= dt;
                DrawFan(_sweepFrom, _sweepWay, config, t, 1f, bright);
                calls++;
            }
            int count = Mathf.Min(view.CircleCount, Mathf.Min(places.Count, _circles.Length));
            if (count == 0) return calls;
            float size = config.circleRadius * 2f * Margin;
            Vector3 middle = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                ref readonly CircleState circle = ref view.Circle(i);
                float left = LeftOf(circle, config);
                var at = Matrix4x4.TRS(places[i].Center + Vector3.up * Above, Quaternion.identity, new Vector3(size, 1f, size));
                // The quad is flat, so the rows of its height are free: state, share of time left, whether the team is sent here.
                at.m01 = (int)circle.Mode;
                at.m21 = left;
                at.m11 = boss.HintCircle == i && circle.Mode == CircleMode.Ready ? 2f : 1f;
                _circles[i] = at;
                middle += places[i].Center / count;
            }
            var parameters = new RenderParams(_art.Circle) { worldBounds = new Bounds(middle, new Vector3(90f, 4f, 90f)), shadowCastingMode = ShadowCastingMode.Off, motionVectorMode = MotionVectorGenerationMode.Camera };
            Graphics.RenderMeshInstanced(parameters, _quad, 0, _circles, count);
            return calls + 1;
        }

        internal static float LeftOf(in CircleState circle, BossConfig config)
        {
            float whole = circle.Mode == CircleMode.Powered ? config.circlePoweredSeconds : circle.Mode == CircleMode.Cooling ? config.circleCooldownSeconds : 0f;
            return whole > 0f ? Mathf.Clamp01(circle.Left / whole) : 1f;
        }

        private void DrawFan(Vector3 feet, Vector3 way, BossConfig config, float progress, float landed, float bright)
        {
            way.y = 0f;
            if (way.sqrMagnitude < 0.01f) way = Vector3.forward;
            float size = config.waveRange * 2f * Margin;
            _fan.SetVector(StateId, new Vector4(progress, landed, bright, 0f));
            _fan.SetVector(ShapeId, new Vector4(config.waveRange, config.waveAngle * 0.5f * Mathf.Deg2Rad, 0f, 0f));
            var parameters = new RenderParams(_art.Fan) { matProps = _fan, worldBounds = new Bounds(feet, new Vector3(size, 2f, size)), shadowCastingMode = ShadowCastingMode.Off, motionVectorMode = MotionVectorGenerationMode.Camera };
            Graphics.RenderMesh(parameters, _quad, 0, Matrix4x4.TRS(feet + Vector3.up * (Above + 0.01f), Quaternion.LookRotation(way), new Vector3(size, 1f, size)));
        }
    }
}
