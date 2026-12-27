using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// Lamps, reflections and probes. Most lamps are baked; the few that zombies and players cast shadows in, or that must
    /// glitter in the puddles, are Mixed: their direct light is real time, their bounce is baked.
    /// </summary>
    internal static partial class EnvLevelArt
    {
        internal static readonly Color Sodium = new Color32(0xFF, 0xBE, 0x7A, 0xFF), Tube = new Color32(0xCF, 0xE8, 0xDC, 0xFF), Warm = new Color32(0xFF, 0xC9, 0x8A, 0xFF),
            Cold = new Color32(0xC4, 0xDD, 0xEE, 0xFF), Pink = new Color32(0xE0, 0x45, 0x7B, 0xFF), Shrine = new Color32(0xFF, 0x52, 0x33, 0xFF), Screen = new Color32(0x8F, 0xB8, 0xFF, 0xFF);

        private static void BuildLamps()
        {
            foreach (LampSpot spot in s_Plan.Lamps) BuildLamp(spot);
            foreach (LevelPlan.Tube tube in s_Plan.Tubes) BuildTube(tube.Zone, tube.Back, tube.Yaw, tube.Strength);
            foreach (LevelPlan.Thing shrine in s_Plan.Shrines)
            {
                Transform parent = Group(shrine.Zone, "Props");
                Place(parent, "Shrine", shrine.Position, shrine.Yaw);
                Light(parent, "Shrine", LightType.Point, shrine.Position + Vector3.up * 0.45f + Quaternion.Euler(0f, shrine.Yaw, 0f) * Vector3.forward * 0.35f, Vector3.down, Shrine, 0.55f, 3.5f);
            }
            foreach (LevelPlan.Thing thing in s_Plan.Things) Place(Group(thing.Zone, "Props"), thing.Piece, thing.Position, thing.Yaw);
            Probes(s_Plan.Probes.center, s_Plan.Probes.size);
        }

        private static LevelPlan SquarePlan(float width, float depth)
        {
            var plan = new LevelPlan(BuildPaths.PerfScene) { Probes = new Bounds(new Vector3(0f, 3.4f, 0f), new Vector3(54f, 8.8f, 40f)) };
            plan.Area("C", ZoneKind.Market, -width * 0.5f, width * 0.5f, -depth * 0.5f, depth * 0.5f);
            plan.Lamp("C", LampKind.Pole, -12, -18, 0);
            plan.Lamp("C", LampKind.Pole, 12, -18, 0, live: true);
            plan.Lamp("C", LampKind.Pole, -25, 0, 90);
            plan.Lamp("C", LampKind.Pole, 25, 0, -90);
            plan.Lamp("C", LampKind.Pole, -8, 18, 180, live: true, shadows: true);
            plan.Lamp("C", LampKind.Pole, 12, 18, 180);
            return plan;
        }

        private static void BuildSquareLamps(float width, float depth)
        {
            foreach (LampSpot spot in s_Plan.Lamps) BuildLamp(spot);
            Probes(s_Plan.Probes.center, s_Plan.Probes.size);
            Reflection("C", new Bounds(new Vector3(0f, 4f, 0f), new Vector3(width, 8f, depth)), new Vector3(0f, 2.4f, -2f), 512);
        }

        private static void BuildLamp(LampSpot spot)
        {
            Transform parent = Group(spot.Zone, "Lamps");
            Quaternion turn = Quaternion.Euler(0f, spot.Yaw, 0f);
            var axis = new Vector3(spot.X, 0f, spot.Z);
            // With nothing but a garden wall behind it, the arm would hang in the air.
            bool low = spot.Kind == LampKind.Wall && s_Plan.ZoneAt(axis + turn * Vector3.back) is Zone behind && !behind.Indoors;
            float height = low ? 3.6f : spot.Kind == LampKind.Wall ? 4.9f : 6.7f;
            // A post without a collider must not look like cover: it stands in the wall and only its face shows.
            if (spot.Kind != LampKind.Wall) Place(parent, "Pole_Electric", axis + turn * Vector3.back * 0.02f, spot.Yaw);
            Vector3 arm = axis + turn * new Vector3(0f, 0f, Face) + Vector3.up * height;
            Place(parent, "Lamp_Street", arm, spot.Yaw);
            Vector3 bulb = arm + turn * new Vector3(0f, 0.24f, 1.35f);
            if (spot.Kind == LampKind.Flood)
            {
                Vector3 aim = (turn * new Vector3(0f, 0f, 1f) + Vector3.down * 0.62f).normalized;
                Light(parent, "Flood", LightType.Spot, bulb, aim, Cold, 620f, 46f, 118f, spot.Live, spot.Shadows);
                EnvMeshes.Cone(parent, bulb, Quaternion.FromToRotation(Vector3.down, aim), 2.2f, 5f, EnvMaterials.ConeCold);
                return;
            }
            Light(parent, "Sodium", LightType.Spot, bulb, (Vector3.down + turn * Vector3.forward * 0.22f).normalized, Sodium, spot.Kind == LampKind.Wall ? 90f : 230f,
                spot.Kind == LampKind.Wall ? 16f : 24f, 144f, spot.Live, spot.Shadows);
            EnvMeshes.Cone(parent, bulb, Quaternion.identity, spot.Kind == LampKind.Wall ? 1.7f : 2.6f, height * 0.93f, EnvMaterials.ConeSodium);
        }

        private static void BuildTube(string zone, Vector3 back, float yaw, float strength)
        {
            Transform parent = Group(zone, "Lamps");
            Place(parent, "Lamp_Tube", back, yaw, new Vector3(1.3f, 1f, 1f));
            Light(parent, "Tube", LightType.Point, back + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.25f, Vector3.down, Tube, strength, 13f);
        }

        internal static Light Light(Transform parent, string name, LightType type, Vector3 position, Vector3 direction, Color color, float intensity, float range, float angle = 0f,
            bool live = false, bool shadows = false)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > 0.95f ? Vector3.forward : Vector3.up));
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            if (type == LightType.Spot)
            {
                light.spotAngle = angle;
                light.innerSpotAngle = angle * 0.45f;
            }
            light.lightmapBakeType = live ? LightmapBakeType.Mixed : LightmapBakeType.Baked;
            // A baked lamp needs shadows switched on for walls to stop it in the bake.
            light.shadows = !live || shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowRadius = 0.08f;
            light.shadowNearPlane = 0.3f;
            light.bounceIntensity = 1f;
            var extra = light.gameObject.AddComponent<UniversalAdditionalLightData>();
            extra.softShadowQuality = SoftShadowQuality.Low;
            // The property refuses to work outside play mode.
            var fields = new SerializedObject(extra);
            fields.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return light;
        }

        /// <summary>A shut door that only the bake sees; EnvBake switches it on. The real leaf moves and belongs to the match.</summary>
        internal static void BakeOnlyDoor(Transform parent, Vector3 center, Vector3 size)
        {
            GameObject door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(door.GetComponent<Collider>());
            door.name = EnvBake.BakeOnly;
            door.transform.SetParent(parent, false);
            door.transform.position = center;
            door.transform.localScale = size;
            var renderer = door.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = EnvKit.Material("MetalGrey");
            renderer.receiveGI = ReceiveGI.LightProbes;
            GameObjectUtility.SetStaticEditorFlags(door, StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            door.SetActive(false);
        }

        // ---- Reflections and probes

        private static void BuildReflections()
        {
            foreach (Zone zone in s_Zones)
            {
                if (zone.Kind == ZoneKind.Alcove) continue;
                float top = zone.Indoors ? 3.4f : 9f;
                // Long zones get several probes, so that a puddle mirrors the lamp above it and not one 30 m away.
                bool alongX = zone.Size.x > zone.Size.z;
                float length = Mathf.Max(zone.Size.x, zone.Size.z), width = Mathf.Min(zone.Size.x, zone.Size.z);
                int count = zone.Indoors || length < width * 1.2f && length < 20f ? 1 : zone.Kind == ZoneKind.Market || zone.Kind == ZoneKind.Yard ? 3 : Mathf.Max(1, Mathf.RoundToInt(length / 11f));
                for (int i = 0; i < count; i++)
                {
                    Vector3 center = zone.Center + Vector3.up * top * 0.5f, size = zone.Size + Vector3.up * top;
                    float step = length / count, offset = (i + 0.5f) * step - length * 0.5f;
                    if (alongX) { center.x += offset; size.x = step; }
                    else { center.z += offset; size.z = step; }
                    Vector3 eye = new Vector3(center.x, 1.9f, center.z);
                    // Not inside a stall, a column or a parked bus.
                    for (int tries = 0; tries < 8 && Physics.CheckSphere(eye, 0.7f, ~0, QueryTriggerInteraction.Ignore); tries++) eye += new Vector3(0.9f, 0f, 1.3f);
                    Reflection(zone.Name, new Bounds(center, size), eye, zone.Kind == ZoneKind.Market || zone.Kind == ZoneKind.Yard ? 512 : 256);
                }
            }
        }

        private static void Reflection(string zone, Bounds box, Vector3 eye, int resolution)
        {
            var probe = new GameObject("Reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(Group(zone, "Lamps"), false);
            probe.transform.position = eye;
            probe.mode = ReflectionProbeMode.Baked;
            probe.resolution = resolution;
            probe.hdr = true;
            probe.boxProjection = true;
            // The night is dim; without this the puddles read as dark stains.
            probe.intensity = 1.6f;
            probe.blendDistance = 1f;
            probe.size = box.size + new Vector3(1f, 0.4f, 1f);
            probe.center = box.center - eye;
            probe.nearClipPlane = 0.1f;
            probe.farClipPlane = 90f;
        }

        private static void Probes(Vector3 center, Vector3 size)
        {
            var volume = new GameObject("Adaptive Probe Volume").AddComponent<ProbeVolume>();
            volume.transform.SetParent(s_Root, false);
            volume.transform.position = center;
            volume.mode = ProbeVolume.Mode.Local;
            volume.size = size;
        }
    }
}
