using System;
using System.Collections.Generic;
using GameZombie.Host;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>What the street needs to look alive. Written by VfxArtBuilder.</summary>
    [Serializable]
    public sealed class StreetArt
    {
        public Material Life, Beam, PuddleMirror;
    }

    /// <summary>
    /// Moths, steam, paper and sparks around things of the level, the haze in the beams of the flashlights, and the puddles
    /// that mirror the lamps. All of it is found once at the start and moves on the graphics card. Nothing here knows the match
    /// or changes it.
    /// </summary>
    [DefaultExecutionOrder(30)]
    internal sealed class StreetLife : MonoBehaviour
    {
        private const int MothsPerLamp = 8, PuffsPerPot = 7, SparksPerBox = 14, PapersPerLamp = 2, MostLamps = 60;
        private const float PuddleSight = 28f, BeamLength = 9f, BeamRadius = 2.3f, OwnBeamRadius = 3f, HeadlightRadius = 2.7f, HeadlightHaze = 0.08f;
        private const string Lamp = "Light Cone", Puddles = "Puddles ";
        private static readonly int SparksId = Shader.PropertyToID("_GzSparks"), StrengthId = Shader.PropertyToID("_Strength");
        /// <summary>By name, like the posts of the flashlight: the renderers of the level know nothing else about themselves. How high the pot is.</summary>
        private static readonly (string Name, float Height)[] s_Pots = { ("St_HuTieu_Cart", 1.15f), ("St_Coal_Stove", 0.45f), ("St_Grill", 0.75f), ("BanhMi_Cart", 1.2f) };
        private static readonly string[] s_Boxes = { "Meter_Cluster", "St_Meter_Row" };

        private readonly struct Puddle
        {
            public readonly Mesh Mesh;
            public readonly Matrix4x4 Place;
            public readonly Bounds Bounds;
            public Puddle(Mesh mesh, Matrix4x4 place, Bounds bounds) => (Mesh, Place, Bounds) = (mesh, place, bounds);
        }

        private readonly List<Puddle> _puddles = new List<Puddle>();
        private readonly Plane[] _sight = new Plane[6];
        private StreetArt _art;
        private Flashlight _flashlight;
        private Mesh _life, _beam;
        private MaterialPropertyBlock _strength;
        private Volume _volume;
        private VolumeProfile _profile;

        /// <summary>"Reduce flashes".</summary>
        public bool Calm { get; set; }
        /// <summary>Of the rescue coach, each looking along its beam. Null while there is none.</summary>
        public Transform[] Headlights { get; set; }
        /// <summary>Wanted by the player. Below High there is none.</summary>
        public bool MotionBlur { get; set; }

        public static StreetLife Create(GameObject owner, StreetArt art)
        {
            var life = owner.AddComponent<StreetLife>();
            life._art = art;
            return life;
        }

        private void Start()
        {
            _flashlight = FindAnyObjectByType<Flashlight>();
            _strength = new MaterialPropertyBlock();
            _beam = Hull();
            Look();
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.name = "Motion";
            var blur = _profile.Add<MotionBlur>();
            blur.mode.Override(MotionBlurMode.CameraAndObjects);
            blur.quality.Override(MotionBlurQuality.Low);
            // A hint of it: who turns quickly must still see what comes from the side.
            blur.intensity.Override(0.22f);
            blur.clamp.Override(0.018f);
            _volume = new GameObject("Motion Blur").AddComponent<Volume>();
            _volume.transform.SetParent(transform, false);
            _volume.isGlobal = true;
            _volume.sharedProfile = _profile;
            _volume.enabled = false;
        }

        private void OnDestroy()
        {
            StreetMirrorFeature.PuddlesInSight = false;
            Destroy(_life);
            Destroy(_beam);
            if (_profile == null) return;
            foreach (VolumeComponent part in _profile.components) Destroy(part);
            Destroy(_profile);
        }

        /// <summary>Walks once over the level.</summary>
        private void Look()
        {
            List<Vector3> lamps = new List<Vector3>(), pots = new List<Vector3>(), boxes = new List<Vector3>();
            void Add(List<Vector3> places, Vector3 place)
            {
                // Every level of detail is a renderer of its own.
                if (!places.Exists(other => (other - place).sqrMagnitude < 0.04f)) places.Add(place);
            }
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>())
            {
                Transform piece = renderer.transform;
                if (piece.name == Lamp) Add(lamps, piece.position);
                else if (piece.name.StartsWith(Puddles, StringComparison.Ordinal) && renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                    _puddles.Add(new Puddle(filter.sharedMesh, piece.localToWorldMatrix, renderer.bounds));
                else
                {
                    for (int up = 0; up < 2 && piece != null; up++, piece = piece.parent)
                    {
                        int pot = Array.FindIndex(s_Pots, known => known.Name == piece.name);
                        if (pot >= 0) Add(pots, piece.position + Vector3.up * s_Pots[pot].Height);
                        if (Array.IndexOf(s_Boxes, piece.name) >= 0) Add(boxes, renderer.bounds.center);
                    }
                }
            }
            Build(lamps, pots, boxes);
        }

        private void Build(List<Vector3> lamps, List<Vector3> pots, List<Vector3> boxes)
        {
            // The same order on every start, whatever order Unity finds things in.
            foreach (List<Vector3> places in new[] { lamps, pots, boxes }) places.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
            var random = new System.Random(23);
            float Next() => (float)random.NextDouble();
            var vertices = new List<Vector3>();
            var corners = new List<Vector4>();
            var triangles = new List<int>();
            void Quad(Vector3 place, int kind)
            {
                int first = vertices.Count;
                float luck = Next();
                for (int c = 0; c < 4; c++)
                {
                    vertices.Add(place);
                    corners.Add(new Vector4((c & 1) * 2 - 1, (c & 2) - 1, kind, luck));
                }
                triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
            for (int i = 0; i < Mathf.Min(lamps.Count, MostLamps); i++)
            {
                for (int moth = 0; moth < MothsPerLamp; moth++) Quad(lamps[i], 0);
                for (int paper = 0; paper < PapersPerLamp; paper++)
                {
                    // On the street: a ray, because a kerb or a table may stand there.
                    Vector3 from = lamps[i] + new Vector3(Next() * 7f - 3.5f, -0.5f, Next() * 7f - 3.5f);
                    if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 9f, GameLayers.WorldMask) && hit.normal.y > 0.95f && hit.point.y < 0.3f) Quad(hit.point, 2);
                }
            }
            foreach (Vector3 pot in pots) for (int i = 0; i < PuffsPerPot; i++) Quad(pot, 1);
            // One box in three is broken.
            for (int box = 0; box < boxes.Count; box += 3) for (int i = 0; i < SparksPerBox; i++) Quad(boxes[box], 3);
            if (triangles.Count == 0) return;
            _life = new Mesh { name = "Street Life", indexFormat = IndexFormat.UInt32 };
            _life.SetVertices(vertices);
            _life.SetUVs(0, corners);
            _life.SetTriangles(triangles, 0);
            Bounds all = _life.bounds;
            all.Expand(8f);
            _life.bounds = all;
        }

        private void LateUpdate()
        {
            int level = QualitySettings.GetQualityLevel();
            _volume.enabled = MotionBlur && level >= (int)GraphicsTier.High;
            Camera eyes = Camera.main;
            if (eyes == null) return;
            Shader.SetGlobalFloat(SparksId, Calm ? 0f : 1f);
            if (_life != null) Graphics.RenderMesh(Unlit(_art.Life, _life.bounds), _life, 0, Matrix4x4.identity);
            if (level > (int)GraphicsTier.Low && _flashlight != null) Beams();
            Mirror(eyes, level);
        }

        private static RenderParams Unlit(Material material, Bounds bounds) => new RenderParams(material)
            { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, motionVectorMode = MotionVectorGenerationMode.Camera };

        private void Mirror(Camera eyes, int level)
        {
            bool any = false;
            if (level >= (int)GraphicsTier.High && _puddles.Count > 0)
            {
                GeometryUtility.CalculateFrustumPlanes(eyes, _sight);
                Vector3 eye = eyes.transform.position;
                foreach (Puddle puddle in _puddles)
                {
                    if (puddle.Bounds.SqrDistance(eye) > PuddleSight * PuddleSight || !GeometryUtility.TestPlanesAABB(_sight, puddle.Bounds)) continue;
                    any = true;
                    Graphics.RenderMesh(Unlit(_art.PuddleMirror, puddle.Bounds), puddle.Mesh, 0, puddle.Place);
                }
            }
            StreetMirrorFeature.PuddlesInSight = any;
        }

        /// <summary>
        /// The haze in the beams. The player's own is only a drift of mist: he looks along it, and any more would lie over the
        /// zombies he has to see.
        /// </summary>
        private void Beams()
        {
            Light own = _flashlight.Own;
            if (own != null && own.isActiveAndEnabled) Beam(own.transform, OwnBeamRadius, 0.007f * Mathf.Clamp01(own.intensity / 40f));
            foreach (Light light in _flashlight.Team)
                if (light != null && light.isActiveAndEnabled) Beam(light.transform, BeamRadius, 0.05f * Mathf.Clamp01(light.intensity / 25f));
            if (Headlights == null) return;
            foreach (Transform lens in Headlights) Beam(lens, HeadlightRadius, HeadlightHaze);
        }

        private void Beam(Transform lamp, float radius, float strength)
        {
            if (strength < 0.0005f) return;
            Matrix4x4 place = Matrix4x4.TRS(lamp.position, lamp.rotation * Quaternion.Euler(-90f, 0f, 0f), new Vector3(radius, BeamLength, radius));
            _strength.SetFloat(StrengthId, strength);
            RenderParams parameters = Unlit(_art.Beam, new Bounds(lamp.position + lamp.forward * (BeamLength * 0.5f), Vector3.one * (BeamLength + 2f * radius)));
            parameters.matProps = _strength;
            Graphics.RenderMesh(parameters, _beam, 0, place);
        }

        /// <summary>The hull that GZ_LightCone wants: from the lamp at the origin one metre down.</summary>
        private static Mesh Hull()
        {
            const int sides = 20;
            var vertices = new Vector3[(sides + 1) * 2];
            var normals = new Vector3[vertices.Length];
            var colors = new Color[vertices.Length];
            var triangles = new int[sides * 6];
            for (int side = 0; side <= sides; side++)
            {
                float angle = side * 2f * Mathf.PI / sides;
                var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // A little outside of the round cone that the shader reckons with.
                (vertices[side], vertices[side + sides + 1]) = (way * 0.06f, way * 1.02f + Vector3.down);
                normals[side] = normals[side + sides + 1] = way;
                (colors[side], colors[side + sides + 1]) = (Color.white, new Color(1f, 1f, 1f, 0f));
                if (side == sides) break;
                int t = side * 6, below = side + sides + 1;
                (triangles[t], triangles[t + 1], triangles[t + 2], triangles[t + 3], triangles[t + 4], triangles[t + 5]) = (side, below, side + 1, side + 1, below, below + 1);
            }
            return new Mesh { name = "Beam", vertices = vertices, normals = normals, colors = colors, triangles = triangles };
        }
    }
}
