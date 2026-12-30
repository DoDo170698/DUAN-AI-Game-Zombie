using System;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>
    /// "Cúp Điện" as one sees it, besides the light that was baked for it: eyes that shine in the beam of the lamp, and far
    /// away the blue flash of a transformer. Follows the match and never answers it.
    /// </summary>
    internal sealed class BlackoutView
    {
        /// <summary>Of the glow over the roofs, in metres: nearer than the thing itself, so that the haze leaves something of it.</summary>
        private const float Distance = 85f, Radius = 30f, Height = 3f;
        private const float Glow = 0.62f, Haze = 0.06f, Sky = 1.2f;
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure"), BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color Blue = new Color(0.4f, 0.66f, 1f);

        private readonly Material _material;
        private readonly ZombieRenderer _zombies;
        private readonly EyeShine _shine;
        private readonly MaterialPropertyBlock _color = new MaterialPropertyBlock();
        private Flashlight _flashlight;
        private Mesh _light;
        private Material _sky, _oldSky;
        private Color _hazeColor;
        private float _skyFull, _flash;
        private bool _begun;
        private int _stretch = -1;
        private FarTransformer.Blow _blow;

        /// <param name="glow">Adds its light to the picture, takes the colour of the corners, and its texture is full at <see cref="EyeShine.White"/>.</param>
        public BlackoutView(Material glow, ZombieRenderer zombies)
        {
            _material = glow;
            _zombies = zombies;
            _shine = new EyeShine(glow);
        }

        /// <summary>A scene without power has a look and a sound of its own. By its name: whoever opens it without a run gets them too.</summary>
        internal static bool IsDark(GameObject here) => here.scene.name != null && here.scene.name.EndsWith(RunDirector.Dark, StringComparison.Ordinal);

        public void Release()
        {
            _shine.Release();
            if (!_begun) return;
            RenderSettings.fogColor = _hazeColor;
            if (_sky != null)
            {
                RenderSettings.skybox = _oldSky;
                UnityEngine.Object.Destroy(_sky);
            }
            UnityEngine.Object.Destroy(_light);
        }

        /// <summary>Not in the constructor: until the level is there, the haze and the sky are those of the scene before.</summary>
        private void Begin()
        {
            _begun = true;
            _flashlight = UnityEngine.Object.FindAnyObjectByType<Flashlight>();
            _hazeColor = RenderSettings.fogColor;
            _oldSky = RenderSettings.skybox;
            // A copy: in the editor the asset itself would stay lit after the match.
            if (_oldSky != null && _oldSky.HasProperty(ExposureId))
            {
                _sky = new Material(_oldSky);
                _skyFull = _sky.GetFloat(ExposureId);
                RenderSettings.skybox = _sky;
            }
            _light = Disc();
        }

        /// <param name="calm">"Reduce flashes": no flash at all. One still hears the bang.</param>
        public void Draw(IMatchView view, bool calm)
        {
            Camera eyes = Camera.main;
            if (eyes == null) return;
            if (!_begun) Begin();
            Flash(view.Match, calm, eyes.transform.position);
            if (_zombies != null && _zombies.Animator != null && _flashlight != null) _shine.Draw(view, _zombies.Animator, eyes, _flashlight.Own);
        }

        /// <summary>Only the sky, the haze and a glow behind the houses: they stand black against it, and no room lights up from nowhere.</summary>
        private void Flash(in MatchState match, bool calm, Vector3 eye)
        {
            int stretch = FarTransformer.StretchAt(match.Elapsed);
            if (stretch != _stretch) (_stretch, _blow) = (stretch, FarTransformer.In(match.Seed, stretch));
            float flash = calm ? 0f : FarTransformer.Glow(match.Elapsed - _blow.At);
            if (flash != _flash)
            {
                _flash = flash;
                RenderSettings.fogColor = _hazeColor + Blue * (Haze * flash);
                if (_sky != null) _sky.SetFloat(ExposureId, _skyFull * (1f + Sky * flash));
            }
            if (flash <= 0f) return;
            Vector3 place = eye + _blow.Way * Distance;
            place.y = Height;
            float haze = Distance * RenderSettings.fogDensity, bright = Glow * flash / Mathf.Exp(-haze * haze);
            _color.SetColor(BaseColorId, new Color(Blue.r * bright, Blue.g * bright, Blue.b * bright, 1f));
            var parameters = new RenderParams(_material)
            {
                worldBounds = new Bounds(place, Vector3.one * (2f * Radius)), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                motionVectorMode = MotionVectorGenerationMode.Camera, matProps = _color
            };
            Graphics.RenderMesh(parameters, _light, 0, Matrix4x4.TRS(place, Quaternion.LookRotation(place - eye), Vector3.one * Radius));
        }

        /// <summary>One metre around the middle, bright there and black at the rim.</summary>
        private static Mesh Disc()
        {
            const int sides = 24;
            var vertices = new Vector3[1 + 2 * sides];
            var colors = new Color[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[9 * sides];
            colors[0] = Color.white;
            for (int side = 0; side < sides; side++)
            {
                float angle = side * 2f * Mathf.PI / sides;
                var way = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                int inner = 1 + side, outer = inner + sides, next = 1 + (side + 1) % sides, nextOuter = next + sides, t = side * 9;
                (vertices[inner], vertices[outer]) = (way * 0.42f, way);
                (colors[inner], colors[outer]) = (new Color(0.33f, 0.33f, 0.33f), Color.black);
                (triangles[t], triangles[t + 1], triangles[t + 2]) = (0, next, inner);
                (triangles[t + 3], triangles[t + 4], triangles[t + 5]) = (inner, next, outer);
                (triangles[t + 6], triangles[t + 7], triangles[t + 8]) = (next, nextOuter, outer);
            }
            for (int i = 0; i < uvs.Length; i++) uvs[i] = EyeShine.White;
            return new Mesh { name = "Far Glow", vertices = vertices, colors = colors, uv = uvs, triangles = triangles };
        }
    }
}
