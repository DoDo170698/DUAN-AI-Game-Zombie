using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// Tells the scene what it sounds like, from the plan it was built from and the pictures that hum. After EnvLevelArt.
    /// Blind alleys are left out: what was heard before their mouth goes on inside.
    /// </summary>
    internal static class LevelSoundBuilder
    {
        /// <summary>The picture of a puddle fades towards its edge.</summary>
        private const float WetShare = 0.75f, SpoutHeight = 0.2f;
        /// <summary>Every so many tin roofs one has a gutter.</summary>
        private const int RoofsPerSpout = 2;

        private static readonly (string Picture, Shelter Kind)[] CoverPictures =
        {
            ("Awning_Tin", Shelter.Tin), ("Roof_Tin", Shelter.Tin), ("Awning_Tarp", Shelter.Tarp), ("Canopy_Tarp", Shelter.Tarp),
            ("Umbrella_Market", Shelter.Tarp), ("St_Parasol", Shelter.Tarp)
        };

        public static void Add(Transform root, LevelPlan plan)
        {
            var sound = root.gameObject.AddComponent<LevelSound>();
            sound.Map.Areas = Areas(plan);
            // Baked pictures live beside the level, not in it.
            GameObject art = GameObject.Find(EnvBake.ArtRoot);
            MeshFilter[] pictures = art.GetComponentsInChildren<MeshFilter>();
            sound.Map.Puddles = pictures.Where(p => p.name.StartsWith("Puddles ", StringComparison.Ordinal)).SelectMany(p => Puddles(p.sharedMesh.vertices)).ToArray();
            sound.Hums = art.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Aircon_Outdoor", StringComparison.Ordinal)).Select(t => Hum(t.position, AudioCue.AirCon))
                .Concat(plan.Tubes.Select(tube => Hum(tube.Back, AudioCue.NeonBuzz)))
                .Concat(plan.Zones.Where(zone => zone.Kind == ZoneKind.Room).Select(zone => Hum(zone.Center + Vector3.up, AudioCue.Fan)))
                .ToArray();
            sound.Map.Covers = Covers(art.GetComponentsInChildren<Renderer>().Select(r => (r.name, r.bounds)));
            sound.Spouts = Spouts(sound.Map.Covers);
        }

        /// <summary>By their pictures: these things have no colliders, so nothing would be found by looking up.</summary>
        internal static SoundMap.Cover[] Covers(IEnumerable<(string Name, Bounds Bounds)> pictures) =>
            (from picture in pictures
                from cover in CoverPictures
                where picture.Name.StartsWith(cover.Picture, StringComparison.Ordinal)
                select new SoundMap.Cover
                {
                    Place = Rect.MinMaxRect(picture.Bounds.min.x, picture.Bounds.min.z, picture.Bounds.max.x, picture.Bounds.max.z), Kind = cover.Kind
                }).ToArray();

        internal static Vector3[] Spouts(SoundMap.Cover[] covers) => covers.Where(cover => cover.Kind == Shelter.Tin)
            .Where((_, i) => i % RoofsPerSpout == 0).Select(roof => new Vector3(roof.Place.xMax, SpoutHeight, roof.Place.yMax)).ToArray();

        internal static SoundMap.Area[] Areas(LevelPlan plan)
        {
            var areas = new List<SoundMap.Area>();
            foreach ((ILevelPiece piece, Vector3 shift) in plan.Pieces)
            {
                // Once more on its own: the areas of the whole plan do not say whose they are.
                var own = new LevelPlan(plan.Scene);
                own.Add(piece, shift);
                areas.AddRange(own.Zones.Select(zone => Describe(zone, BedOf(piece))));
            }
            return areas.ToArray();
        }

        private static AudioCue BedOf(ILevelPiece piece) =>
            piece is P02SanCho ? AudioCue.MarketNight : piece is P03BenXe ? AudioCue.StationNight : piece is P04XomTro ? AudioCue.BoardingNight
            : piece is P05PhoQuan ? AudioCue.FoodStreetNight : AudioCue.AlleyNight;

        private static SoundMap.Area Describe(Zone zone, AudioCue bed) => new SoundMap.Area
        {
            Place = Rect.MinMaxRect(zone.X0, zone.Z0, zone.X1, zone.Z1), Ground = zone.Indoors ? GroundKind.Tile : GroundKind.Concrete,
            Bed = zone.Indoors ? AudioCue.InteriorDark : bed
        };

        private static LevelSound.Hum Hum(Vector3 position, AudioCue cue) => new LevelSound.Hum { Position = position, Cue = cue };

        /// <summary>EnvMeshes.Patches writes four corners for each: near left, far left, far right, near right.</summary>
        internal static IEnumerable<SoundMap.Puddle> Puddles(Vector3[] corners)
        {
            for (int i = 0; i + 3 < corners.Length; i += 4)
            {
                Vector3 across = corners[i + 3] - corners[i], along = corners[i + 1] - corners[i], middle = (corners[i] + corners[i + 2]) * 0.5f;
                yield return new SoundMap.Puddle
                {
                    Middle = new Vector2(middle.x, middle.z), HalfSize = new Vector2(across.magnitude, along.magnitude) * (0.5f * WetShare),
                    Yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg
                };
            }
        }
    }
}
