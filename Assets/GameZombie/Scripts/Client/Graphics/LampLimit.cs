using System;
using System.Collections.Generic;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Keeps lamps near the eyes from burning out what stands beside them. A ray straight ahead measures the end of an alley
    /// and never meets the wall next to the shoulder, which gets most of the light.
    /// </summary>
    internal static class LampLimit
    {
        /// <summary>A thin upright thing one walks through: no ray ever meets it, and half a metre from the lamp it is a white bar.</summary>
        internal struct Post
        {
            public Vector3 Foot;
            public float Height;
        }

        /// <summary>What is thin, tall and has no box in the level. By name: the renderers of the level know nothing else about themselves.</summary>
        private static readonly string[] s_PostNames = { "Umbrella_Market", "Radio_Field" };

        private const float Reach = 8f;
        /// <summary>Of the ways next to the middle: a street lamp may not slip through between them.</summary>
        private const float Width = 0.12f;
        /// <summary>Slopes against straight ahead, to both sides, up and down.</summary>
        private static readonly Vector2[] s_Ways =
        {
            new Vector2(-0.2f, 0f), new Vector2(0.2f, 0f), new Vector2(-0.42f, 0f), new Vector2(0.42f, 0f), new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0.35f), new Vector2(0f, -0.35f)
        };
        private static readonly Vector3[] s_Around = { Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

        /// <summary>
        /// The intensity, at most <paramref name="most"/>, at which none of the surfaces in the cone gets more than this much
        /// light. As in the shader: intensity x cone x cosine / square of the distance.
        /// </summary>
        public static float Strongest(Vector3 eye, Vector3 lamp, Quaternion turn, float outerAngle, float innerAngle, float light, float most)
        {
            float outer = Mathf.Cos(outerAngle * 0.5f * Mathf.Deg2Rad), inner = Mathf.Cos(innerAngle * 0.5f * Mathf.Deg2Rad);
            Vector3 ahead = turn * Vector3.forward;
            for (int i = 0; i < s_Ways.Length; i++)
            {
                Vector3 along = turn * new Vector3(s_Ways[i].x, s_Ways[i].y, 1f);
                RaycastHit hit;
                // The first two are next to the bright middle of the beam.
                if (!(i < 2 ? Physics.SphereCast(eye, Width, along, out hit, Reach, GameLayers.WorldMask)
                        : Physics.Raycast(eye, along, out hit, Reach, GameLayers.WorldMask))) continue;
                Vector3 path = hit.point - lamp;
                float distance = Mathf.Max(path.magnitude, 0.25f);
                float cone = Mathf.Clamp01((Vector3.Dot(path, ahead) / distance - outer) / Mathf.Max(inner - outer, 0.001f));
                float share = cone * cone * Mathf.Max(-Vector3.Dot(path, hit.normal) / distance, 0.1f);
                if (share > 0.01f) most = Mathf.Min(most, light * distance * distance / share);
            }
            return most;
        }

        /// <summary>
        /// The same for everybody standing in the cone. Teammates always walk close by and wear lighter clothes than zombies,
        /// so they get less. The closer somebody stands, the more of the picture he fills, and the less light it takes to see him.
        /// </summary>
        public static float Bodies(IMatchView view, int carrier, Vector3 lamp, Vector3 ahead, float outerAngle, float innerAngle, float most)
        {
            const float zombieLight = 1f, zombieNear = 0.4f, zombieFloor = 0.1f, mateLight = 0.5f, mateNear = 0.3f, mateFloor = 0.08f;
            float outer = Mathf.Cos(outerAngle * 0.5f * Mathf.Deg2Rad), scale = 1f / Mathf.Max(Mathf.Cos(innerAngle * 0.5f * Mathf.Deg2Rad) - outer, 0.001f);
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode != ZombieMode.Inactive) most = Mathf.Min(most, Body(zombie.Position, 1.7f, lamp, ahead, outer, scale, zombieLight, zombieFloor, zombieNear));
            }
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState mate = ref view.Survivor(id);
                if (id != carrier && mate.Life != LifeState.Dead)
                    most = Mathf.Min(most, Body(mate.Position, mate.Life == LifeState.Downed ? 0.6f : 1.7f, lamp, ahead, outer, scale, mateLight, mateFloor, mateNear));
            }
            return most;
        }

        /// <summary>
        /// The same for the posts. They get more than a body: they are thin, and the whole view darkens for them.
        /// </summary>
        public static float Posts(Post[] posts, Vector3 lamp, Vector3 ahead, float outerAngle, float innerAngle, float most)
        {
            const float postLight = 1.4f, postFloor = 0.1f;
            float outer = Mathf.Cos(outerAngle * 0.5f * Mathf.Deg2Rad), scale = 1f / Mathf.Max(Mathf.Cos(innerAngle * 0.5f * Mathf.Deg2Rad) - outer, 0.001f);
            for (int i = 0; i < posts.Length; i++) most = Mathf.Min(most, Body(posts[i].Foot, posts[i].Height, lamp, ahead, outer, scale, postLight, postFloor));
            return most;
        }

        /// <summary>All posts of the open level.</summary>
        public static Post[] FindPosts()
        {
            var posts = new List<Post>();
            foreach (MeshRenderer renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            {
                Transform piece = renderer.transform;
                if (Array.IndexOf(s_PostNames, piece.name) < 0) piece = piece.parent;
                if (piece == null || Array.IndexOf(s_PostNames, piece.name) < 0) continue;
                Bounds bounds = renderer.bounds;
                var foot = new Vector3(piece.position.x, bounds.min.y, piece.position.z);
                // Every level of detail is a renderer of its own.
                if (!posts.Exists(post => (post.Foot - foot).sqrMagnitude < 0.04f)) posts.Add(new Post { Foot = foot, Height = bounds.size.y });
            }
            return posts.ToArray();
        }

        /// <summary>How closely somebody stands who comes for the eyes: 0 from four metres on, 1 at arm's length. Only who may be in the picture.</summary>
        public static float Crowding(IMatchView view, Vector3 eye, Vector3 ahead)
        {
            const float arm = 1.3f, away = 4f;
            float nearest = away * away;
            ahead = new Vector3(ahead.x, 0f, ahead.z).normalized;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                Vector3 way = zombie.Position - eye;
                if (Mathf.Abs(way.y) > 2.5f) continue;
                way.y = 0f;
                float square = way.sqrMagnitude;
                if (square < nearest && Vector3.Dot(way, ahead) > -0.3f) nearest = square;
            }
            return Mathf.InverseLerp(away, arm, Mathf.Sqrt(nearest));
        }

        /// <summary>
        /// What the point of the body nearest to the middle of the beam allows. near: the share of the light that is left at arm's
        /// length; all of it from three metres on.
        /// </summary>
        private static float Body(Vector3 foot, float height, Vector3 lamp, Vector3 ahead, float outer, float scale, float light, float floor, float near = 1f)
        {
            Vector3 way = foot - lamp;
            float level = Mathf.Sqrt(way.x * way.x + way.z * way.z), slope = ahead.y / Mathf.Max(Mathf.Sqrt(ahead.x * ahead.x + ahead.z * ahead.z), 0.05f);
            way.y = Mathf.Clamp(slope * level, way.y + 0.2f, way.y + height);
            float square = Mathf.Max(way.sqrMagnitude, 0.04f);
            light *= Mathf.Lerp(near, 1f, (Mathf.Sqrt(square) - 0.8f) / 2.2f);
            float cone = Mathf.Min((Vector3.Dot(way, ahead) / Mathf.Sqrt(square) - outer) * scale, 1f);
            return cone < 0.1f ? float.MaxValue : Mathf.Max(floor, light * square / (cone * cone));
        }

        /// <summary>The same for a lamp that shines to all sides.</summary>
        public static float Around(Vector3 lamp, float light, float most)
        {
            foreach (Vector3 way in s_Around)
                if (Physics.Raycast(lamp, way, out RaycastHit hit, 3f, GameLayers.WorldMask))
                    most = Mathf.Min(most, light * Mathf.Max(hit.distance * hit.distance, 0.06f));
            return most;
        }
    }
}
