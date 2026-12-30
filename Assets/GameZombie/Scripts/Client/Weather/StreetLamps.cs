using System;
using System.Collections.Generic;
using GameZombie.Host;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GameZombie.Client
{
    /// <summary>
    /// The lamps that shine only through the lightmaps, for what no lightmap can hold: their gleam on a wet road, their light in
    /// the air. Found once for every level, with how far each of them shines before a wall stops it; then the nearest go to the
    /// shaders for every camera (GZ_Lamps.hlsl).
    /// </summary>
    internal static class StreetLamps
    {
        /// <summary>These four stand in GZ_Lamps.hlsl as well.</summary>
        internal const int Most = 24;
        private const int Tile = 48, Across = 16, Down = 8;
        /// <summary>Directions around a lamp in which a house may stand. The walls that stop walkers are four metres high, the houses higher.</summary>
        private const int Around = 96;
        private const float WallTop = 3.4f, Sight = 60f, Fade = 5f, Brightest = 700f;
        private static readonly int AtId = Shader.PropertyToID("_GzLampAt"), TintId = Shader.PropertyToID("_GzLampTint"), WayId = Shader.PropertyToID("_GzLampWay"), ConeId = Shader.PropertyToID("_GzLampCone"),
            CountId = Shader.PropertyToID("_GzLamps"), ReachId = Shader.PropertyToID("_GzLampReach");

        private struct Lamp
        {
            public Vector3 At, Way;
            public Vector3 Tint;
            public float Range, Edge, Sharp;
        }

        private static readonly Vector4[] s_At = new Vector4[Most], s_Tint = new Vector4[Most], s_Way = new Vector4[Most], s_Cone = new Vector4[Most];
        private static readonly Plane[] s_Sight = new Plane[6];
        private static Lamp[] s_Lamps = Array.Empty<Lamp>();
        private static float[] s_Far = Array.Empty<float>();
        private static int[] s_Order = Array.Empty<int>();
        private static Texture2D s_Reach;
        /// <summary>The same picture for the processor, in the format of the texture.</summary>
        private static ushort[] s_Walls = Array.Empty<ushort>();
        private static Scene s_Scene;
        private static bool s_Known;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Forget()
        {
            s_Known = false;
            s_Lamps = Array.Empty<Lamp>();
            Count = 0;
            Shader.SetGlobalFloat(CountId, 0f);
        }

        /// <summary>How many lamps the shaders know about this time. They stand in rows, the nearest first.</summary>
        internal static int Count { get; private set; }
        /// <summary>Which lamp of the level stands in a row, and the other way round; -1 if it is in none.</summary>
        internal static int LampOf(int row) => s_Order[row];
        internal static int RowOf(int lamp)
        {
            for (int i = 0; i < Count; i++) if (s_Order[i] == lamp) return i;
            return -1;
        }

        internal static void Aim(int lamp, out Vector3 at, out Vector3 way, out float angle, out float range)
        {
            ref Lamp one = ref s_Lamps[lamp];
            bool spot = one.Edge > -1f;
            // One that shines all around hangs over the people.
            (at, way, angle, range) = (one.At, spot ? one.Way : Vector3.down, spot ? 2f * Mathf.Acos(one.Edge) * Mathf.Rad2Deg + 4f : 180f, one.Range);
        }

        /// <summary>What a lamp gives here, as GzLampFalls and GzLampSees reckon it, for one that faces it.</summary>
        internal static float Light(int lamp, Vector3 place)
        {
            ref Lamp one = ref s_Lamps[lamp];
            Vector3 way = place - one.At;
            float square = way.sqrMagnitude, reach = square / (one.Range * one.Range);
            if (reach >= 1f || square < 0.01f) return 0f;
            float far = Mathf.Sqrt(square), soft = 1f - reach * reach, edge = Mathf.Clamp01((Vector3.Dot(way, one.Way) / far - one.Edge) * one.Sharp);
            if (edge <= 0f || far > Wall(lamp, way)) return 0f;
            return (one.Tint.x * 0.3f + one.Tint.y * 0.6f + one.Tint.z * 0.1f) * soft * soft * edge * edge / square;
        }

        /// <summary>Hands the shaders the lamps that matter to this camera, the nearest first. 0 lamps switches all of it off.</summary>
        internal static void Use(Camera camera, int most)
        {
            if (!s_Known || s_Scene != SceneManager.GetActiveScene()) Find();
            most = Mathf.Min(most, Most);
            int seen = 0;
            if (most > 0 && s_Lamps.Length > 0)
            {
                Vector3 eye = camera.transform.position;
                GeometryUtility.CalculateFrustumPlanes(camera, s_Sight);
                for (int i = 0; i < s_Lamps.Length; i++)
                {
                    float far = Vector3.Distance(s_Lamps[i].At, eye);
                    if (far > Sight || !Seen(s_Lamps[i].At, s_Lamps[i].Range)) continue;
                    s_Far[seen] = far;
                    s_Order[seen++] = i;
                }
                Array.Sort(s_Far, s_Order, 0, seen);
            }
            // Whoever is about to lose his place has faded out before.
            float limit = seen > most ? s_Far[most] : Sight;
            int count = Count = Mathf.Min(seen, most);
            for (int i = 0; i < count; i++)
            {
                ref Lamp lamp = ref s_Lamps[s_Order[i]];
                float fade = Mathf.Clamp01((limit - s_Far[i]) / Fade);
                s_At[i] = new Vector4(lamp.At.x, lamp.At.y, lamp.At.z, lamp.Range);
                s_Tint[i] = lamp.Tint * fade;
                s_Way[i] = lamp.Way;
                s_Cone[i] = new Vector4(lamp.Edge, lamp.Sharp, s_Order[i], 0f);
            }
            Shader.SetGlobalFloat(CountId, count);
            if (count == 0) return;
            Shader.SetGlobalVectorArray(AtId, s_At);
            Shader.SetGlobalVectorArray(TintId, s_Tint);
            Shader.SetGlobalVectorArray(WayId, s_Way);
            Shader.SetGlobalVectorArray(ConeId, s_Cone);
            Shader.SetGlobalTexture(ReachId, s_Reach);
        }

        private static bool Seen(Vector3 at, float reach)
        {
            foreach (Plane plane in s_Sight) if (plane.GetDistanceToPoint(at) < -reach) return false;
            return true;
        }

        private static void Find()
        {
            s_Known = true;
            s_Scene = SceneManager.GetActiveScene();
            var lamps = new List<Lamp>();
            foreach (Light light in Object.FindObjectsByType<Light>())
            {
                LightBakingOutput baked = light.bakingOutput;
                // Those that also shine in real time get their gleam from URP.
                if (!light.enabled || light.type != LightType.Spot && light.type != LightType.Point || !baked.isBaked || baked.lightmapBakeType != LightmapBakeType.Baked) continue;
                Color tint = light.color.linear * Mathf.Min(light.intensity, Brightest);
                float edge = Mathf.Cos(light.spotAngle * 0.5f * Mathf.Deg2Rad), core = Mathf.Cos(light.innerSpotAngle * 0.5f * Mathf.Deg2Rad);
                bool spot = light.type == LightType.Spot;
                lamps.Add(new Lamp
                {
                    At = light.transform.position, Way = light.transform.forward, Tint = new Vector3(tint.r, tint.g, tint.b), Range = light.range,
                    Edge = spot ? edge : -2f, Sharp = spot ? 1f / Mathf.Max(core - edge, 0.001f) : 1f
                });
            }
            // The strongest, if there are more than the picture holds.
            lamps.Sort((a, b) => b.Tint.sqrMagnitude.CompareTo(a.Tint.sqrMagnitude));
            if (lamps.Count > Across * Down) lamps.RemoveRange(Across * Down, lamps.Count - Across * Down);
            s_Lamps = lamps.ToArray();
            s_Far = new float[s_Lamps.Length];
            s_Order = new int[s_Lamps.Length];
            if (s_Lamps.Length > 0) Measure();
        }

        /// <summary>One small picture for each lamp: how far it is to the next wall in every direction, straight down in the middle.</summary>
        private static void Measure()
        {
            const int rays = Tile * Tile + Around;
            var ways = new Vector3[Tile * Tile];
            for (int y = 0; y < Tile; y++) for (int x = 0; x < Tile; x++) ways[y * Tile + x] = Way((x + 0.5f) / Tile * 2f - 1f, (y + 0.5f) / Tile * 2f - 1f);
            var commands = new NativeArray<RaycastCommand>(s_Lamps.Length * rays, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var hits = new NativeArray<RaycastHit>(commands.Length, Allocator.TempJob);
            var query = new QueryParameters(GameLayers.WorldMask, false, QueryTriggerInteraction.Ignore, false);
            int n = 0;
            foreach (Lamp lamp in s_Lamps)
            {
                foreach (Vector3 way in ways) commands[n++] = new RaycastCommand(lamp.At, way, query, lamp.Range);
                var low = new Vector3(lamp.At.x, Mathf.Min(lamp.At.y, WallTop), lamp.At.z);
                for (int i = 0; i < Around; i++)
                {
                    float turn = (i + 0.5f) / Around * 2f * Mathf.PI;
                    commands[n++] = new RaycastCommand(low, new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), query, lamp.Range);
                }
            }
            RaycastCommand.ScheduleBatch(commands, hits, 512).Complete();

            ushort[] picture = s_Walls = new ushort[Tile * Across * Tile * Down];
            for (int i = 0; i < s_Lamps.Length; i++)
            {
                int first = i * rays;
                for (int ray = 0; ray < ways.Length; ray++)
                {
                    Vector3 way = ways[ray];
                    float reach = Reach(hits[first + ray], way, s_Lamps[i].Range);
                    // A ray that goes over the wall meets the house on it.
                    float level = Mathf.Sqrt(way.x * way.x + way.z * way.z);
                    if (level > 0.02f)
                    {
                        float turn = Mathf.Atan2(way.z, way.x) / (2f * Mathf.PI);
                        int around = Mathf.FloorToInt((turn - Mathf.Floor(turn)) * Around) % Around;
                        reach = Mathf.Min(reach, Reach(hits[first + ways.Length + around], new Vector3(way.x, 0f, way.z) / level, s_Lamps[i].Range) / level);
                    }
                    int x = i % Across * Tile + ray % Tile, y = i / Across * Tile + ray / Tile;
                    picture[y * Tile * Across + x] = Mathf.FloatToHalf(Mathf.Min(reach, 200f));
                }
            }
            commands.Dispose();
            hits.Dispose();
            if (s_Reach == null) s_Reach = new Texture2D(Tile * Across, Tile * Down, GraphicsFormat.R16_SFloat, TextureCreationFlags.None) { name = "Lamp Reach", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            s_Reach.SetPixelData(picture, 0);
            s_Reach.Apply(false);
        }

        /// <summary>A little farther than the wall, more where the light only grazes it: a wall must not darken itself. The ground stops nothing.</summary>
        private static float Reach(RaycastHit hit, Vector3 way, float range)
        {
            if (hit.normal.sqrMagnitude < 0.5f || hit.normal.y > 0.7f && hit.point.y < 0.4f) return range * 2f;
            return hit.distance + 0.25f + hit.distance * 0.08f / Mathf.Max(0.12f, -Vector3.Dot(hit.normal, way));
        }

        /// <summary>Metres from a lamp to the wall in this direction.</summary>
        private static float Wall(int lamp, Vector3 way)
        {
            way /= Mathf.Abs(way.x) + Mathf.Abs(way.y) + Mathf.Abs(way.z);
            float u = way.x, v = way.z;
            if (way.y > 0f) (u, v) = ((1f - Mathf.Abs(v)) * (u < 0f ? -1f : 1f), (1f - Mathf.Abs(u)) * (v < 0f ? -1f : 1f));
            int x = Mathf.Min((int)((u * 0.5f + 0.5f) * Tile), Tile - 1), y = Mathf.Min((int)((v * 0.5f + 0.5f) * Tile), Tile - 1);
            return Mathf.HalfToFloat(s_Walls[(lamp / Across * Tile + y) * Tile * Across + lamp % Across * Tile + x]);
        }

        /// <summary>From a place in the picture, -1 to 1, to a direction: an octahedron unfolded, its lower half in the middle.</summary>
        private static Vector3 Way(float u, float v)
        {
            float down = 1f - Mathf.Abs(u) - Mathf.Abs(v);
            if (down < 0f) (u, v) = ((1f - Mathf.Abs(v)) * (u < 0f ? -1f : 1f), (1f - Mathf.Abs(u)) * (v < 0f ? -1f : 1f));
            return new Vector3(u, -down, v).normalized;
        }
    }
}
