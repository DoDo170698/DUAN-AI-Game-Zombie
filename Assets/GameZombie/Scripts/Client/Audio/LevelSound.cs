using System;
using GameZombie.Host;
using UnityEngine;

namespace GameZombie.Client
{
    public enum GroundKind : byte { Concrete, Tile, Metal, Water }

    /// <summary>What is overhead when it rains.</summary>
    public enum Shelter : byte { Open, Tin, Tarp, Inside }

    /// <summary>What the ground of a level sounds like and which part of town each area is, seen from above: x and z.</summary>
    [Serializable]
    public sealed class SoundMap
    {
        [Serializable]
        public struct Area
        {
            public Rect Place;
            public GroundKind Ground;
            public AudioCue Bed;
        }

        [Serializable]
        public struct Cover
        {
            public Rect Place;
            public Shelter Kind;
        }

        /// <summary>An ellipse on the ground.</summary>
        [Serializable]
        public struct Puddle
        {
            public Vector2 Middle, HalfSize;
            public float Yaw;

            public bool Contains(Vector2 spot)
            {
                Vector2 off = spot - Middle;
                float angle = Yaw * Mathf.Deg2Rad, cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                float x = (off.x * cos - off.y * sin) / HalfSize.x, z = (off.x * sin + off.y * cos) / HalfSize.y;
                return x * x + z * z < 1f;
            }
        }

        public Area[] Areas = new Area[0];
        public Puddle[] Puddles = new Puddle[0];
        /// <summary>Awnings, roofs and parasols.</summary>
        public Cover[] Covers = new Cover[0];

        public GroundKind GroundAt(Vector2 feet)
        {
            foreach (Puddle puddle in Puddles)
                if (puddle.Contains(feet)) return GroundKind.Water;
            int area = AreaAt(feet);
            return area < 0 ? GroundKind.Concrete : Areas[area].Ground;
        }

        /// <summary>None between the areas: whatever was heard goes on.</summary>
        public AudioCue BedAt(Vector2 ear)
        {
            int area = AreaAt(ear);
            return area < 0 ? AudioCue.None : Areas[area].Bed;
        }

        public Shelter ShelterAt(Vector2 spot)
        {
            if (BedAt(spot) == AudioCue.InteriorDark) return Shelter.Inside;
            Shelter found = Shelter.Open;
            foreach (Cover cover in Covers)
            {
                if (!cover.Place.Contains(spot)) continue;
                // Where they overlap tin drowns the rest.
                if (cover.Kind == Shelter.Tin) return Shelter.Tin;
                found = cover.Kind;
            }
            return found;
        }

        private int AreaAt(Vector2 spot)
        {
            for (int i = 0; i < Areas.Length; i++)
                if (Areas[i].Place.Contains(spot)) return i;
            return -1;
        }
    }

    /// <summary>One bed fades into another. Turning back half way goes on from where it is, so there is never a jump.</summary>
    internal sealed class BedFade
    {
        private readonly float[] _levels;
        private readonly float _seconds;

        public BedFade(int beds, float seconds)
        {
            _levels = new float[beds];
            _seconds = seconds;
        }

        /// <param name="level">How loud the wanted bed is in the end, 0 to 1.</param>
        public void Update(int wanted, float level, float dt)
        {
            for (int i = 0; i < _levels.Length; i++) _levels[i] = Mathf.MoveTowards(_levels[i], i == wanted ? level : 0f, dt / _seconds);
        }

        /// <summary>Equal power: the change of area has no dip.</summary>
        public float Volume(int bed) => Mathf.Sin(_levels[bed] * Mathf.PI * 0.5f);
    }

    /// <summary>The sound map of a scene, and what hums where in it. Built with the scene.</summary>
    public sealed class LevelSound : MonoBehaviour
    {
        [Serializable]
        public struct Hum
        {
            public Vector3 Position;
            public AudioCue Cue;
        }

        /// <summary>Feet higher than this stand on a thing, not on the ground.</summary>
        private const float OnThings = 0.25f;

        public SoundMap Map = new SoundMap();
        public Hum[] Hums = new Hum[0];
        /// <summary>Where water shoots out of a gutter when it rains.</summary>
        public Vector3[] Spouts = new Vector3[0];

        public GroundKind GroundAt(Vector3 feet)
        {
            if (feet.y <= OnThings) return Map.GroundAt(new Vector2(feet.x, feet.z));
            return Physics.Raycast(feet + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.6f, GameLayers.WorldMask) && SurfaceTag.Of(hit.collider) == SurfaceKind.Metal
                ? GroundKind.Metal : GroundKind.Concrete;
        }
    }
}
