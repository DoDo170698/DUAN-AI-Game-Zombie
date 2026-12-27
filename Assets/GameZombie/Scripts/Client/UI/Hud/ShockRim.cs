using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The edge of the screen while a current goes through the player: a cold glow, and sparks that jump from one point of the
    /// frame to another. The red edge of a blow stays away meanwhile, so nobody mistakes one for the other.
    /// </summary>
    internal sealed class ShockRim : VisualElement
    {
        private const float CrackleSeconds = 0.05f;
        /// <summary>A bend is a corner of the big way of a spark; between two of them it trembles.</summary>
        private const int Sparks = 14, Bends = 5, PerBend = 4, Joints = (Bends - 1) * PerBend + 1, Twig = 5, Rings = 3;
        /// <summary>In heights of the screen: half as wide as the light around a spark, and as its hot middle.</summary>
        private const float Halo = 0.013f, Core = 0.0024f;
        private static readonly Color Cold = new Color(0.36f, 0.64f, 1f), Hot = new Color(0.86f, 0.95f, 1f);
        /// <summary>From the frame inwards: how far, in parts of the screen, and how strong.</summary>
        private static readonly Vector2[] Glow = { new Vector2(0f, 0.5f), new Vector2(0.04f, 0.17f), new Vector2(0.16f, 0f) };

        private readonly Vector2[] _path = new Vector2[Joints], _twig = new Vector2[Twig];
        private float _left, _crackle, _strength;
        private uint _shape;

        public ShockRim()
        {
            this.StretchToParentSize();
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <param name="shape">Any number; another one gives other sparks.</param>
        public void Shock(uint shape)
        {
            _left = ShockTremor.Seconds;
            _shape = shape * 97u;
            _crackle = 0f;
        }

        /// <param name="most">1, or less with "Giảm chớp sáng". The sparks then stay as they are until they are gone.</param>
        public void Refresh(float most, float dt)
        {
            if (_left <= 0f && _strength <= 0f) return;
            _left -= dt;
            _crackle += dt;
            if (_crackle >= CrackleSeconds && most >= 1f)
            {
                _crackle = 0f;
                _shape++;
            }
            _strength = Mathf.Clamp01(_left / ShockTremor.Seconds) * most;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_strength <= 0f) return;
            Rect frame = contentRect;
            DrawGlow(context.Allocate(4 * Rings, 24 * (Rings - 1)), frame);
            int sparks = Mathf.CeilToInt(Sparks * Mathf.Clamp01(_left / ShockTremor.Seconds + 0.15f));
            MeshWriteData mesh = context.Allocate(sparks * (Joints + Twig) * 6, sparks * (Joints + Twig - 2) * 24);
            int first = 0;
            for (int i = 0; i < sparks; i++)
            {
                Jump(i, frame);
                float bright = Mathf.Sqrt(_strength) * Mathf.Lerp(0.55f, 1f, Chance(i, 1));
                Ribbon(mesh, ref first, _path, Halo * frame.height, Palette.Fade(Cold, 0.45f * bright));
                Ribbon(mesh, ref first, _twig, Halo * 0.6f * frame.height, Palette.Fade(Cold, 0.3f * bright));
                Ribbon(mesh, ref first, _path, Core * frame.height, Palette.Fade(Hot, bright));
                Ribbon(mesh, ref first, _twig, Core * 0.7f * frame.height, Palette.Fade(Hot, 0.7f * bright));
            }
        }

        private void DrawGlow(MeshWriteData mesh, Rect frame)
        {
            for (int ring = 0; ring < Rings; ring++)
            for (int i = 0; i < 4; i++)
            {
                float inset = Glow[ring].x * frame.height;
                bool right = i == 1 || i == 2, bottom = i >= 2;
                mesh.SetNextVertex(At(new Vector2(right ? frame.xMax - inset : frame.xMin + inset, bottom ? frame.yMax - inset : frame.yMin + inset), Palette.Fade(Cold, Glow[ring].y * _strength)));
            }
            for (int ring = 0; ring < Rings - 1; ring++)
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                Quad(mesh, ring * 4 + i, ring * 4 + next, ring * 4 + 4 + next, ring * 4 + 4 + i);
            }
        }

        /// <summary>One spark: out of the frame, a little way along it and back, never straight. A twig of it ends in the air.</summary>
        private void Jump(int spark, Rect frame)
        {
            bool lies = spark % 4 < 2;
            float edge = lies ? frame.width : frame.height, length = Mathf.Lerp(0.13f, 0.36f, Chance(spark, 2)) * frame.height;
            float from = Chance(spark, 3) * (edge - length), deep = Mathf.Lerp(0.02f, 0.065f, Chance(spark, 4)) * frame.height;
            for (int i = 0; i < Joints; i++)
            {
                float t = i / (Joints - 1f), arch = 4f * t * (1f - t), loose = Mathf.Min(1f, arch * 2f);
                float along = from + length * (t + (Rough(spark, 100, i) * 0.11f + (Chance(spark, 10 + i) - 0.5f) * 0.05f) * loose);
                float inwards = deep * (arch + (Rough(spark, 200, i) * 0.9f + (Chance(spark, 40 + i) - 0.5f) * 0.42f) * loose);
                _path[i] = Place(spark, frame, along, Mathf.Max(0f, inwards));
            }
            int root = PerBend + (int)(Chance(spark, 5) * (Joints - 2 * PerBend));
            // Away from the frame, and on along it to the left or to the right.
            Vector2 ahead = Place(spark, frame, Chance(spark, 6) < 0.5f ? -0.8f : 0.8f, 1f) - Place(spark, frame, 0f, 0f), across = new Vector2(-ahead.y, ahead.x);
            for (int i = 0; i < Twig; i++)
                _twig[i] = _path[root] + (ahead * (i * 0.2f) + across * (i == 0 ? 0f : (Chance(spark, 70 + i) - 0.5f) * 0.28f)) * (deep * Mathf.Lerp(0.5f, 1.1f, Chance(spark, 7)));
        }

        /// <summary>A place on the side of the frame this spark belongs to: so far along it, so far away from it.</summary>
        private static Vector2 Place(int spark, Rect frame, float along, float inwards)
        {
            switch (spark % 4)
            {
                case 0: return new Vector2(frame.xMin + along, frame.yMin + inwards);
                case 1: return new Vector2(frame.xMin + along, frame.yMax - inwards);
                case 2: return new Vector2(frame.xMin + inwards, frame.yMin + along);
                default: return new Vector2(frame.xMax - inwards, frame.yMin + along);
            }
        }

        /// <summary>Between -0.5 and 0.5, straight from bend to bend.</summary>
        private float Rough(int spark, int what, int joint) =>
            Mathf.Lerp(Chance(spark, what + joint / PerBend), Chance(spark, what + joint / PerBend + 1), joint % PerBend / (float)PerBend) - 0.5f;

        /// <summary>Along the path, strong in the middle and nothing at both borders.</summary>
        private static void Ribbon(MeshWriteData mesh, ref int first, Vector2[] path, float half, Color color)
        {
            Color none = Palette.Fade(color, 0f);
            for (int i = 0; i < path.Length; i++)
            {
                Vector2 way = (path[Mathf.Min(i + 1, path.Length - 1)] - path[Mathf.Max(i - 1, 0)]).normalized, across = new Vector2(-way.y, way.x) * half;
                mesh.SetNextVertex(At(path[i] - across, none));
                mesh.SetNextVertex(At(path[i], color));
                mesh.SetNextVertex(At(path[i] + across, none));
            }
            for (int i = 0; i < path.Length - 1; i++)
            for (int row = 0; row < 2; row++)
            {
                int at = first + i * 3 + row;
                Quad(mesh, at, at + 3, at + 4, at + 1);
            }
            first += path.Length * 3;
        }

        private static Vertex At(Vector2 place, Color color) => new Vertex { position = new Vector3(place.x, place.y, Vertex.nearZ), tint = color };

        /// <summary>Corners in the order of a clock.</summary>
        private static void Quad(MeshWriteData mesh, int a, int b, int c, int d)
        {
            mesh.SetNextIndex((ushort)a);
            mesh.SetNextIndex((ushort)b);
            mesh.SetNextIndex((ushort)c);
            mesh.SetNextIndex((ushort)a);
            mesh.SetNextIndex((ushort)c);
            mesh.SetNextIndex((ushort)d);
        }

        /// <summary>From 0 to 1, always the same for the same spark of the same shape.</summary>
        private float Chance(int spark, int what)
        {
            unchecked
            {
                uint h = _shape * 2654435761u ^ (uint)spark * 73856093u ^ (uint)what * 19349663u;
                h = (h ^ h >> 13) * 1274126177u;
                h = (h ^ h >> 16) * 2246822519u;
                return (h >> 8) / 16777216f;
            }
        }
    }
}
