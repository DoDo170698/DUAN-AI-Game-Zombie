using System;
using System.Linq;
using GameZombie.Host;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GameZombie.Editor
{
    /// <summary>
    /// The looks of things that belong to the match: gate leaves, marks on things to use, the ring of the rescue zone. They are
    /// made anew with every build of the scene and take no part in the baked light, so this file is not an input of EnvBake.
    /// </summary>
    internal static partial class EnvLevelArt
    {
        private static void DressObjects(LevelDefinition level, Transform objects)
        {
            BuildGates(level);
            BuildInteractables(objects);
        }

        private static void BuildGates(LevelDefinition level)
        {
            for (int i = 0; i < level.GatePanels.Length; i++)
            {
                Transform panel = level.GatePanels[i];
                foreach (MeshRenderer renderer in panel.GetComponentsInChildren<MeshRenderer>()) renderer.enabled = false;
                bool shop = level.Gates[i].Size.y < LevelBuilder.GateHeight, roller = shop && level.SafeRoom.size.x > 0f;
                GameObject leaf = roller ? Place(panel, "K01_RollerDoor_Leaf", LevelRogueBuilder.Flat(panel.position), 0f) : shop ? Place(panel, "Shutter_Kiosk", panel.position, 0f) : Place(panel, level.Gates[i].Size.x > 4.5f ? "Gate_Leaf_5m" : "Gate_Leaf_4m", panel.position - Vector3.up * level.Gates[i].Size.y * 0.5f, 0f);
                // The panel is stretched to the size of its gate; the art already has that size.
                Vector3 parent = panel.localScale;
                leaf.transform.localScale = new Vector3(1f / parent.x, 1f / parent.y, 1f / parent.z);
                if (shop && !roller)
                {
                    FitShutter(leaf.transform, LevelRogueBuilder.Flat(panel.position), 180f);
                    leaf.transform.localScale = Vector3.Scale(leaf.transform.localScale, new Vector3(1f / parent.x, 1f / parent.y, 1f / parent.z));
                }
                leaf.name = "Visual Art";
                foreach (MeshRenderer renderer in leaf.GetComponentsInChildren<MeshRenderer>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, 0);
                    renderer.receiveGI = ReceiveGI.LightProbes;
                }
            }
        }

        /// <summary>The roller shutter of a kiosk, pulled wide for the door of the shop. Foot is the middle of the threshold.</summary>
        internal static void FitShutter(Transform leaf, Vector3 foot, float yaw)
        {
            EnvKit.Piece piece = EnvKit.Get("Shutter_Kiosk");
            var size = new Vector3(piece.max[0] - piece.min[0], piece.max[1] - piece.min[1], piece.max[2] - piece.min[2]);
            var scale = new Vector3(K01TiemTapHoa.DoorWidth / size.x, LevelBuilder.DoorHeight / size.y, 0.12f / size.z);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            var middle = new Vector3((piece.max[0] + piece.min[0]) * 0.5f, piece.min[1], (piece.max[2] + piece.min[2]) * 0.5f);
            leaf.localScale = scale;
            leaf.SetPositionAndRotation(foot - turn * Vector3.Scale(middle, scale), turn);
        }

        private static void BuildInteractables(Transform objects)
        {
            // EnvMaterials gives the strips no part in the baked light, and URP takes that as "does not glow" at all.
            Material strip = EnvKit.Material(EnvMaterials.Interact);
            strip.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            strip.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(strip);
            foreach ((string name, Vector3 back, float yaw) in s_Plan.Switches)
            {
                StripMesh(objects.Find(name));
                Mark(objects.Find(name), back + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, -0.2f, 0.2f), yaw, new Vector3(0.22f, 0.035f, 0.02f));
            }
            for (int i = 0; i < s_Plan.Switches.Count; i++)
            {
                (string name, Vector3 back, float yaw) = s_Plan.Switches[i];
                // On the lid of the cabinet, between its two pipes: a collar and the glass of the lamp.
                Vector3 lid = back + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.25f, 0.1f);
                Shape(objects.Find(name), "Lamp Collar", PrimitiveType.Cylinder, lid + Vector3.up * 0.011f, new Vector3(0.075f, 0.011f, 0.075f), "MetalGrey");
                foreach ((string lamp, string glass, Color32 glow) in new[]
                             { ("Lamp Closed ", EnvMaterials.LampShut, new Color32(0xFF, 0x30, 0x1C, 0xFF)), ("Lamp Open ", EnvMaterials.LampOpen, new Color32(0x4C, 0xFF, 0x68, 0xFF)) })
                {
                    Transform bulb = objects.Find(lamp + (i + 1));
                    bulb.GetComponent<MeshFilter>().sharedMesh = Builtin(PrimitiveType.Sphere);
                    var renderer = bulb.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = EnvKit.Material(glass);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    bulb.position = lid + Vector3.up * 0.026f;
                    bulb.localScale = new Vector3(0.056f, 0.085f, 0.056f);
                    // Switched together with the lamp; reaches the wall and the lid, not the street.
                    Light halo = Light(bulb, "Halo", LightType.Point, lid + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.09f, 0.09f), Vector3.down, glow, 0.14f, 1.5f, live: true);
                    halo.lightmapBakeType = LightmapBakeType.Realtime;
                }
            }

            Transform radio = objects.Find("Radio");
            if (radio == null) return;
            StripMesh(radio);
            Mark(radio, new Vector3(radio.position.x + 0.158f, 0.845f, radio.position.z), 90f, new Vector3(0.24f, 0.03f, 0.015f));

            Transform zone = objects.Find("Rescue Zone");
            float radius = zone.localScale.x * 0.5f;
            zone.GetComponent<MeshFilter>().sharedMesh = EnvMeshes.Ring();
            zone.localScale = new Vector3(radius, 1.3f, radius);
            var ring = zone.GetComponent<MeshRenderer>();
            ring.sharedMaterial = EnvKit.Material(EnvMaterials.ZoneRing);
            // A line of light on the ground. Any stronger or higher and the team holds out inside a green fog.
            ring.sharedMaterial.SetFloat("_Strength", 0.2f);
            // Where the round wall turns away from the eye it would end in an upright line, so it fades out towards there.
            ring.sharedMaterial.SetFloat("_Rim", 2f);
            // A wall, not a cone full of haze.
            ring.sharedMaterial.SetFloat("_Volume", 0f);
            ring.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void StripMesh(Transform box)
        {
            Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(box.GetComponent<MeshFilter>());
            box.localScale = Vector3.one;
        }

        /// <summary>A strip in the colour reserved for things to use.</summary>
        private static void Mark(Transform parent, Vector3 position, float yaw, Vector3 size)
        {
            Shape(parent, "Mark", PrimitiveType.Cube, position, size, EnvMaterials.Interact, yaw);
        }

        internal static void Shape(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 size, string material, float yaw = 0f)
        {
            var strip = new GameObject(name) { layer = parent.gameObject.layer };
            strip.transform.SetParent(parent, false);
            strip.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            strip.transform.localScale = size;
            strip.AddComponent<MeshFilter>().sharedMesh = Builtin(shape);
            var renderer = strip.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = EnvKit.Material(material);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void HideBoxes(Transform boxes)
        {
            foreach (MeshRenderer renderer in boxes.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.transform.IsChildOf(s_Root)) continue;
                Object.DestroyImmediate(renderer.GetComponent<MeshFilter>());
                Object.DestroyImmediate(renderer);
            }
        }

        /// <summary>AC-38: no grey box, missing material or broken shader is left; the art brings no collider.</summary>
        private static void Verify(Transform boxes)
        {
            Collider extra = s_Root.GetComponentInChildren<Collider>(true);
            if (extra != null) throw new InvalidOperationException("The level art has a collider: " + extra.name);
            foreach (MeshRenderer renderer in boxes.GetComponentsInChildren<MeshRenderer>(true).Concat(s_Root.GetComponentsInChildren<MeshRenderer>(true)))
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null) throw new InvalidOperationException("Missing material on " + renderer.name);
                if (material.shader == null || !material.shader.isSupported) throw new InvalidOperationException("Broken shader on " + material.name);
                bool pickup = material.name.StartsWith("M_Pickup_", StringComparison.Ordinal);
                if (renderer.enabled && !material.name.StartsWith("M_Env_", StringComparison.Ordinal) && !pickup)
                    throw new InvalidOperationException("Placeholder material " + material.name + " is still visible on " + renderer.name);
            }
        }
    }
}
