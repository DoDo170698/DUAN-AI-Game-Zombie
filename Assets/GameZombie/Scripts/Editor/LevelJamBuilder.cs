using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;
using Item = GameZombie.Editor.LevelRogueParts.Item;

namespace GameZombie.Editor
{
    /// <summary>
    /// The road "Kẹt Xe" (04-game-design.md of the roguelite run, section 1.5): six vehicles more in a stage, three in each piece,
    /// and a box of ammunition on one of them. They stay off until a match on such a road switches them on, hang under the
    /// roguelite part and are lit by the probes, so no stage has to be baked again.
    /// </summary>
    internal static class LevelJamBuilder
    {
        internal const string RootName = "Traffic Jam";
        internal const int Vehicles = 6;

        /// <summary>In the metres of the piece, like LevelRogueParts. The box stands on the load of the first one, a cargo tricycle.</summary>
        private static readonly Dictionary<Type, Item[]> Parts = new Dictionary<Type, Item[]>
        {
            // One in every alley, along its wall: 2.5 m stay open. Nothing before the crank of a gate, at 58.
            [typeof(P01HemGap)] = new[] { new Item("Tricycle_Cargo", 8.3f, 44.6f, 90f), new Item("BanhMi_Cart", 25.6f, 46.5f, 90f), new Item("St_HuTieu_Cart", -14.3f, 50.4f, 90f) },
            // The coach that never left closes the south side of the market to a lane between it and the stalls.
            [typeof(P02SanCho)] = new[] { new Item("Tricycle_Cargo", 47.3f, 103f, 90f), new Item("Bus_Coach", 16f, 65f), new Item("St_HuTieu_Cart", 35.8f, 82f, 90f) },
            [typeof(P04XomTro)] = new[] { new Item("Tricycle_Cargo", 2f, 43f), new Item("St_HuTieu_Cart", -15.3f, 26f, 90f), new Item("BanhMi_Cart", 15.4f, 31.5f, -90f) },
            [typeof(P05PhoQuan)] = new[] { new Item("Tricycle_Cargo", 7.3f, 38f), new Item("Bus_Coach", 13.2f, 3.5f), new Item("St_HuTieu_Cart", -9.2f, 12.4f) },
            [typeof(P06BaiGiuXe)] = new[] { new Item("Tricycle_Cargo", -10f, 21f), new Item("Bus_Coach", 11.5f, 57.4f), new Item("St_HuTieu_Cart", -6.5f, 42.2f, 180f) },
            // Guests who tried to ride out through the lobby, and a noodle cart that never came further than the back alley.
            [typeof(P07KaraokeNgoNho)] = new[] { new Item("Tricycle_Cargo", 6.6f, 3.6f, 14f), new Item("Motorbike_Street", -6.2f, 12.9f, 70f), new Item("St_HuTieu_Cart", -4.6f, 57.4f, 8f) }
        };

        public static void Add(LevelDefinition level, Transform rogue, LevelPlan plan)
        {
            Transform jam = LevelBuilder.Child(rogue, RootName);
            Transform objects = UnityEngine.Object.FindAnyObjectByType<LevelObjectsView>().transform;
            var boxes = new List<PickupState>();
            foreach ((Item[] vehicles, Vector3 shift) in On(plan))
            {
                foreach (Item vehicle in vehicles) LevelRogueBuilder.BuildObstacle(jam, vehicle, shift);
                boxes.Add(new PickupState { Id = level.Pickups.Length + boxes.Count, Kind = PickupKind.AmmoBox, Available = true, Position = BoxOn(vehicles[0]) + shift });
            }
            jam.gameObject.SetActive(false);
            level.Jam = jam.gameObject;
            level.JamBoxes = boxes.ToArray();
            var visuals = boxes.Select((box, i) =>
            {
                GameObject visual = LevelRogueBuilder.Pickup(objects, PrefabBuilder.AmmoBox, "Jam Box " + i);
                visual.transform.SetPositionAndRotation(box.Position, Quaternion.Euler(0f, i * 71f - 20f, 0f));
                return (UnityEngine.Object)visual;
            }).ToArray();
            BuildPaths.Assign(objects.GetComponent<LevelObjectsView>(), "_jamBoxes", visuals);
            EditorUtility.SetDirty(level);
        }

        /// <summary>What stands in the pieces of a stage, with their shifts.</summary>
        internal static IEnumerable<(Item[] Vehicles, Vector3 Shift)> On(LevelPlan plan) =>
            from part in plan.Pieces where Parts.ContainsKey(part.Piece.GetType()) select (Parts[part.Piece.GetType()], part.Shift);

        /// <summary>The sacks on a cargo tricycle end this high, this far from its middle.</summary>
        internal const float LoadHeight = 1.06f, LoadForward = 0.75f;

        private static Vector3 BoxOn(Item vehicle) =>
            new Vector3(vehicle.X, LoadHeight, vehicle.Z) + new Vector3(Mathf.Cos(vehicle.Yaw * Mathf.Deg2Rad), 0f, -Mathf.Sin(vehicle.Yaw * Mathf.Deg2Rad)) * LoadForward;
    }
}
