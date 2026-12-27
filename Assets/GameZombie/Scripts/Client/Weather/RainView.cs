using System;
using System.Collections.Generic;
using GameZombie.Host;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>What the rain needs. Written by VfxArtBuilder.</summary>
    [Serializable]
    public sealed class RainArt
    {
        public Material Rain, WetGround;
    }

    /// <summary>
    /// "Mưa Lớn" as one sees it: falling rain, wet ground, water off the roofs, thicker haze, now and then lightning far away.
    /// Follows one number of the match and never answers it. Made for a rainy stage only: it takes the renderer with the bigger
    /// decal buffers, and gives it back at the end.
    /// </summary>
    internal sealed class RainView
    {
        private const int Streaks = 7000, Splashes = 1100, LowStreaks = 2600, LowSplashes = 250;
        private const float WetSeconds = 16f, MoreHaze = 0.55f, HeldSeconds = 3f;
        private const float LeastPause = 28f, MostPause = 75f, FlashSeconds = 0.55f;
        /// <summary>Places in the renderer list of every tier, written by RenderSetupBuilder.</summary>
        internal const int DryRenderer = 0, RainRenderer = 1;
        private static readonly int WeatherId = Shader.PropertyToID("_GzWeather"), ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly Color Lightning = new Color(0.55f, 0.66f, 0.9f);

        private readonly RainArt _art;
        private readonly UniversalAdditionalCameraData _camera;
        private readonly RoofMap _roofs;
        private readonly Mesh _screen;
        private readonly Material _sky, _oldSky;
        private readonly float _haze, _skyFull;
        private readonly Color _hazeColor;
        private readonly System.Random _random = new System.Random(3);
        private Mesh _rain;
        private List<Vector3> _edges = new List<Vector3>();
        private bool _low;
        private float _falling, _wet, _held, _nextFlash = 20f, _flash = -1f;

        public RainView(RainArt art, LevelDefinition level, Camera camera)
        {
            _camera = camera.GetUniversalAdditionalCameraData();
            _camera.SetRenderer(RainRenderer);
            _art = art;
            _haze = RenderSettings.fogDensity;
            _hazeColor = RenderSettings.fogColor;
            _oldSky = RenderSettings.skybox;
            // A copy: in the editor the asset itself would stay lit after the match.
            if (_oldSky != null && _oldSky.HasProperty(ExposureId))
            {
                _sky = new Material(_oldSky);
                _skyFull = _sky.GetFloat(ExposureId);
                RenderSettings.skybox = _sky;
            }
            _screen = new Mesh { name = "Wet Ground", vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 3f), new Vector3(3f, -1f) }, triangles = new[] { 0, 1, 2 }, bounds = Everywhere };
            _low = QualitySettings.GetQualityLevel() == (int)GraphicsTier.Low;
            _roofs = new RoofMap(level, art.Rain);
            _roofs.EdgesFound += edges =>
            {
                _edges = edges;
                Build();
            };
            Build();
        }

        private static Bounds Everywhere => new Bounds(Vector3.zero, Vector3.one * 2000f);

        /// <summary>How hard it rains now and how wet the street is: for the sound of the rain, and for tests.</summary>
        public float Falling => _falling;
        public float Wet => _wet;
        /// <summary>Lightning far away. The thunder may follow a few seconds later.</summary>
        public event Action Struck;

        public void Release()
        {
            Shader.SetGlobalVector(WeatherId, Vector4.zero);
            if (_camera != null) _camera.SetRenderer(DryRenderer);
            RenderSettings.fogDensity = _haze;
            RenderSettings.fogColor = _hazeColor;
            if (_sky != null)
            {
                RenderSettings.skybox = _oldSky;
                UnityEngine.Object.Destroy(_sky);
            }
            _roofs.Release();
            UnityEngine.Object.Destroy(_screen);
            UnityEngine.Object.Destroy(_rain);
        }

        /// <summary>For whoever joins while it has been raining for a while.</summary>
        public void Jump() => _wet = 1f;

        /// <param name="falling">0 dry, 1 pours. From the state of the match.</param>
        public void Draw(Vector3 eye, float falling, bool calm, float dt)
        {
            _falling = falling;
            _wet = Mathf.MoveTowards(_wet, 1f, dt * _falling / WetSeconds);
            bool low = QualitySettings.GetQualityLevel() == (int)GraphicsTier.Low;
            if (low != _low)
            {
                _low = low;
                Build();
            }
            _held = Mathf.MoveTowards(_held, _roofs.IsOpen(eye) ? _falling : 0f, dt / HeldSeconds);
            Shader.SetGlobalVector(WeatherId, new Vector4(_wet, _falling, _held, _low ? 0f : 1f));
            _roofs.Use();
            Flash(calm, dt);

            var ground = new RenderParams(_art.WetGround) { worldBounds = new Bounds(eye, Vector3.one * 200f), shadowCastingMode = ShadowCastingMode.Off, motionVectorMode = MotionVectorGenerationMode.Camera };
            Graphics.RenderMesh(ground, _screen, 0, Matrix4x4.identity);
            var rain = new RenderParams(_art.Rain) { worldBounds = ground.worldBounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, motionVectorMode = MotionVectorGenerationMode.Camera };
            Graphics.RenderMesh(rain, _rain, 0, Matrix4x4.identity);
        }

        /// <summary>Only the sky and the haze flare up: roofs stand black against them, and no room lights up from nowhere.</summary>
        private void Flash(bool calm, float dt)
        {
            if (_flash < 0f)
            {
                _nextFlash -= dt * _falling;
                // "Reduce flashes": none at all.
                if (_nextFlash <= 0f && !calm)
                {
                    _flash = 0f;
                    _nextFlash = Mathf.Lerp(LeastPause, MostPause, (float)_random.NextDouble());
                    Struck?.Invoke();
                }
            }
            else
            {
                _flash += dt;
                if (_flash > FlashSeconds || calm) _flash = -1f;
            }
            Haze(_flash < 0f ? 0f : Glow(_flash));
        }

        /// <summary>One weak flash and a stronger one: two in half a second, then nothing for half a minute.</summary>
        internal static float Glow(float seconds) =>
            0.45f * Mathf.Exp(-22f * seconds) + (seconds < 0.16f ? 0f : Mathf.Exp(-9f * (seconds - 0.16f))) * Mathf.Clamp01((FlashSeconds - seconds) / 0.15f);

        private void Haze(float flash)
        {
            RenderSettings.fogDensity = _haze * (1f + MoreHaze * _falling);
            RenderSettings.fogColor = _hazeColor + Lightning * (0.22f * flash);
            if (_sky != null) _sky.SetFloat(ExposureId, _skyFull * Mathf.Lerp(1f, 0.55f, _falling) + 3f * flash);
        }

        /// <summary>One mesh for all that falls. Four corners for each drop; the shader finds its place.</summary>
        private void Build()
        {
            int streaks = _low ? LowStreaks : Streaks, splashes = _low ? LowSplashes : Splashes, runs = _low ? _edges.Count / 3 : _edges.Count, all = streaks + splashes + runs;
            var random = new System.Random(19);
            float Next() => (float)random.NextDouble();
            var places = new Vector3[all * 4];
            var corners = new Vector4[all * 4];
            var triangles = new int[all * 6];
            for (int i = 0; i < all; i++)
            {
                int kind = i < streaks ? 0 : i < streaks + splashes ? 1 : 2, v = i * 4, t = i * 6;
                Vector3 place = kind == 2 ? _edges[i - streaks - splashes] : new Vector3(Next(), Next(), Next());
                float luck = Next();
                for (int c = 0; c < 4; c++)
                {
                    places[v + c] = place;
                    corners[v + c] = new Vector4((c & 1) * 2 - 1, (c & 2) - 1, kind, luck);
                }
                (triangles[t], triangles[t + 1], triangles[t + 2], triangles[t + 3], triangles[t + 4], triangles[t + 5]) = (v, v + 2, v + 1, v + 1, v + 2, v + 3);
            }
            if (_rain == null) _rain = new Mesh { name = "Rain", indexFormat = IndexFormat.UInt32 };
            _rain.Clear();
            _rain.vertices = places;
            _rain.SetUVs(0, corners);
            _rain.SetTriangles(triangles, 0, false);
            _rain.bounds = Everywhere;
        }
    }
}
