using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// The pictures of <see cref="P07KaraokeNgoNho"/>. Rooms, neon, furniture and lamps stand where EnvKit_Karaoke.json says, so that
    /// tools/blender/karaoke_preview.py shows the same house before Unity bakes it (karaoke_layout.py is where to move a thing). What
    /// the level art put up inside the house and on its front goes away first.
    /// </summary>
    internal static class KaraokeArt
    {
        /// <summary>The front of the house: half its width, its height, and how far a storey may reach under it.</summary>
        private const float HalfFront = 12f, FrontTop = 11f, BodyDepth = 5f;
        /// <summary>What Unity calls the intensity of a rectangle, for one unit of radiance in the file.</summary>
        private const float Radiance = 1f;
        private const float DecalDepth = 0.35f;

        public static void Dress(LevelPlan p)
        {
            KrKit.Sheet sheet = KrKit.Read();
            // Two empty objects in each room, which LevelKaraokeBuilder of the match reads by name.
            for (int n = 0; n < P07KaraokeNgoNho.Sets.Length; n++) Marks(p, n + 1, P07KaraokeNgoNho.Sets[n]);
            if (sheet == null)
            {
                Debug.LogWarning("Karaoke: " + KrKit.Manifest + " is not there. The house keeps the bare walls of the kit.");
                return;
            }
            Clear(p);
            var missing = new SortedSet<string>(StringComparer.Ordinal);
            foreach (KrKit.Spot spot in sheet.places) Put(p, spot, missing);
            foreach (KrKit.Lamp lamp in sheet.lamps) Lamp(p, lamp);
            foreach (KrKit.Mark mark in sheet.marks) Stain(p, mark);
            // The storeys above the front, as deep as a house in this alley.
            EnvMeshes.Mass(EnvLevelArt.Group("G0", "Upper"), "Karaoke body", new List<Bounds>
            {
                new Bounds(p.At(0f, (LevelBuilder.WallHeight + FrontTop) * 0.5f - 0.35f, P07KaraokeNgoNho.South + BodyDepth * 0.5f), new Vector3(HalfFront * 2f - 0.04f, FrontTop - LevelBuilder.WallHeight - 0.7f, BodyDepth))
            });
            if (missing.Count > 0) Debug.LogWarning($"Karaoke: {missing.Count} things are not in the library yet and were left out: {string.Join(", ", missing)}");
        }

        private static void Marks(LevelPlan p, int number, P07KaraokeNgoNho.SingingSet set)
        {
            Transform parent = EnvLevelArt.Group("R" + number, "Props");
            Mark("KaraokeSwitch_", set.Switch, Quaternion.Euler(0f, set.Yaw, 0f));
            Mark("KaraokeLoudspeaker_", set.Speaker, Quaternion.identity);

            void Mark(string name, Vector3 place, Quaternion turn)
            {
                Transform mark = new GameObject(name + number).transform;
                mark.SetParent(parent, false);
                mark.SetPositionAndRotation(p.At(place.x, place.y, place.z), turn);
            }
        }

        /// <summary>Takes away the walls, floors, ceilings and door frames that the level art gives every house, and its shop fronts where the neon hangs.</summary>
        private static void Clear(LevelPlan p)
        {
            foreach ((string name, _, _, _, _) in P07KaraokeNgoNho.Rooms)
            {
                Empty(EnvLevelArt.Group(name, "Walls"), _ => true);
                Empty(EnvLevelArt.Group(name, "Ground"), _ => true);
            }
            float south = p.At(0f, P07KaraokeNgoNho.South).z, north = p.At(0f, P07KaraokeNgoNho.North).z, middle = p.At(0f, 0f).x;
            // The two doors into the back alley keep the frames of the kit, like the wall they are in.
            Empty(EnvLevelArt.Group("Openings", "Frames"), t => t.position.z > south - 0.5f && t.position.z < north - 0.5f && Mathf.Abs(t.position.x - middle) < HalfFront + 0.5f);
            // A module that reaches past the front stays: the front stands before it. An upper one could have a balcony.
            Empty(EnvLevelArt.Group("G0", "Walls"), t => OnFront(t) && Mathf.Abs(t.position.x - middle) + Half(t) < HalfFront + 0.1f);
            Empty(EnvLevelArt.Group("G0", "Upper"), t => OnFront(t) && t.position.y < FrontTop - 0.7f && Mathf.Abs(t.position.x - middle) - Half(t) < HalfFront - 0.1f && t.name.StartsWith("Upper_", StringComparison.Ordinal));

            bool OnFront(Transform t) => Mathf.Abs(t.position.z - south) < 0.6f;
            float Half(Transform t) => (t.name.EndsWith("_2m", StringComparison.Ordinal) ? 1f : t.name.EndsWith("_1m", StringComparison.Ordinal) ? 0.5f : 2f) * Mathf.Abs(t.localScale.x);
        }

        private static void Empty(Transform group, Func<Transform, bool> which)
        {
            foreach (Transform child in group.Cast<Transform>().Where(which).ToArray()) Object.DestroyImmediate(child.gameObject);
        }

        private static void Put(LevelPlan p, KrKit.Spot spot, ISet<string> missing)
        {
            string kind = spot.piece.StartsWith("Kr_Shell_", StringComparison.Ordinal) ? "Walls" : spot.piece.StartsWith("Kr_Trim_", StringComparison.Ordinal) ? "Trims" : "Props";
            Transform parent = EnvLevelArt.Group(spot.zone, kind);
            Quaternion turn = Quaternion.Euler(spot.tilt, spot.yaw, spot.roll);
            var scale = new Vector3(spot.scale[0], spot.scale[1], spot.scale[2]);
            // The cooler of the shop comes with a pane and a light; a piece of another set is not in that list and stands for itself.
            (string Name, Vector3 Offset)[] parts = EnvKit.Parts(spot.piece).DefaultIfEmpty((spot.piece, Vector3.zero)).ToArray();
            foreach ((string name, Vector3 offset) in parts)
            {
                if (!KrKit.Has(name))
                {
                    missing.Add(name);
                    continue;
                }
                GameObject thing = EnvLevelArt.Place(parent, name, p.At(spot.x, spot.y, spot.z) + turn * Vector3.Scale(offset, scale), spot.yaw, scale);
                thing.transform.rotation = turn;
                foreach (string swap in spot.swap)
                {
                    int arrow = swap.IndexOf('>');
                    string from = swap.Substring(0, arrow);
                    // The burnt room blackens a whole list of surfaces, and not every thing in it has them all.
                    if (thing.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.sharedMaterials.Any(m => m != null && m.name == "M_Env_" + from))) EnvLevelArt.Swap(thing, from, swap.Substring(arrow + 1));
                }
            }
        }

        private static void Lamp(LevelPlan p, KrKit.Lamp lamp)
        {
            Transform parent = EnvLevelArt.Group(lamp.zone, "Lamps");
            Quaternion turn = Quaternion.Euler(lamp.pitch, lamp.yaw, 0f);
            LightType type = lamp.kind == "rect" ? LightType.Rectangle : lamp.kind == "spot" ? LightType.Spot : LightType.Point;
            Light light = EnvLevelArt.Light(parent, "Karaoke " + lamp.kind, type, p.At(lamp.x, lamp.y, lamp.z), turn * Vector3.forward, EnvKit.Parse(lamp.colour), lamp.value * (type == LightType.Rectangle ? Radiance : 1f),
                lamp.reach, lamp.angle, lamp.live);
            if (type != LightType.Rectangle) return;
            light.transform.rotation = turn;
            light.areaSize = new Vector2(lamp.w, lamp.h);
        }

        private static void Stain(LevelPlan p, KrKit.Mark mark)
        {
            var host = new GameObject(mark.material);
            host.transform.SetParent(EnvLevelArt.Group(mark.zone, "Props"), false);
            Quaternion turn = Quaternion.Euler(mark.pitch, mark.yaw, 0f) * Quaternion.Euler(0f, 0f, mark.turn);
            host.transform.SetPositionAndRotation(p.At(mark.x, mark.y, mark.z) - turn * Vector3.forward * 0.1f, turn);
            var decal = host.AddComponent<DecalProjector>();
            decal.material = EnvKit.Material(mark.material);
            decal.size = new Vector3(mark.w, mark.h, DecalDepth);
            decal.pivot = new Vector3(0f, 0f, DecalDepth * 0.5f);
            decal.drawDistance = 24f;
            decal.fadeScale = 0.8f;
            decal.startAngleFade = 60f;
            decal.endAngleFade = 85f;
        }
    }
}
