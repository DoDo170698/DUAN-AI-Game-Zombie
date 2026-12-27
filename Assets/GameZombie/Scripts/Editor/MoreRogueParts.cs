using GameZombie.Sim;
using UnityEngine;
using Item = GameZombie.Editor.LevelRogueParts.Item;

namespace GameZombie.Editor
{
    /// <summary>
    /// What a match may choose from in P04 and P05 of the later stages. In the first five these pieces have nothing of their
    /// own, and get nothing: a match there stays the match it was.
    /// </summary>
    internal static class MoreRogueParts
    {
        public static readonly LevelRogueParts P04 = new LevelRogueParts
        {
            Groups = new[]
            {
                new[] { new Item("Tricycle_Cargo", -2.4f, 36f), new Item("BanhMi_Cart", 12.65f, 20.4f, 90f), new Item("Crate_Stack", 6f, 57f, 12f) },
                new[] { new Item("Fence_Steel", -3f, 23.4f), new Item("Fence_Steel", -1.1f, 23.55f, 6f), new Item("Sandbag_Wall_2m", 1.8f, 47.2f), new Item("Sandbag_Wall_2m", -4.5f, 57f) },
                new[] { new Item("Motorbike_Street", 0.6f, 15.2f, 30f, 80f), new Item("Crate_Stack", -1.2f, 45.8f, -8f), new Item("Crate_Stack", 12.7f, 48.4f, 5f) }
            },
            Rounds = new[] { new GuardPath { A = new Vector3(-1f, 0f, 12f), B = new Vector3(1.8f, 0f, 33f), C = new Vector3(-1f, 0f, 50f) } }
        };

        public static readonly LevelRogueParts P05 = new LevelRogueParts
        {
            Groups = new[]
            {
                new[] { new Item("BanhMi_Cart", -12.6f, 29.4f, 20f), new Item("Tricycle_Cargo", 3.4f, 27f, 8f) },
                new[] { new Item("Fence_Steel", -5.8f, 20.6f), new Item("Fence_Steel", -3.9f, 20.75f, 6f), new Item("Sandbag_Wall_2m", 3.4f, 45.6f) },
                new[] { new Item("Motorbike_Street", -8f, 29.4f, 15f, 80f), new Item("Crate_Stack", -2.8f, 25f, 10f), new Item("Motorbike_Street", 9.6f, 43.4f, 100f, 80f) }
            },
            Rounds = new[]
            {
                new GuardPath { A = new Vector3(-12.4f, 0f, 13.6f), B = new Vector3(-7.6f, 0f, 27f), C = new Vector3(-3f, 0f, 16f) },
                new GuardPath { A = new Vector3(0.6f, 0f, 30.4f), B = new Vector3(10.4f, 0f, 33.4f), C = new Vector3(5.6f, 0f, 46f) }
            }
        };
    }
}
