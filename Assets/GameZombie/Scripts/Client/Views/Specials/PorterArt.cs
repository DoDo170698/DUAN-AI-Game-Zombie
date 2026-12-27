using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What a porter carries, whole and in pieces, in the order of the meshes in <see cref="PorterArt"/>.</summary>
    internal enum Good : byte { Shard, Rim, Cabbage, Gourd, Tomato, Bananas, Pole, FrontWreck, BackWreck, Front, Back, Count }

    /// <summary>Written by ZombieSpecialBuilder into SpecialZombies.asset.</summary>
    [Serializable]
    public sealed class PorterArt
    {
        public const int Lods = 3;

        /// <summary>In the order of Good: the files in Special_Porter are called MS_Special_Porter_ and this.</summary>
        internal static readonly string[] Names =
        {
            "Piece_Shard", "Piece_Rim", "Piece_Cabbage", "Piece_Gourd", "Piece_Tomato", "Piece_Bananas", "Pole", "Basket_Front_Broken", "Basket_Back_Broken", "Basket_Front", "Basket_Back"
        };

        [Tooltip("In the order of Good, from fine to coarse.")]
        public Mesh[] Goods = Array.Empty<Mesh>();
        public Material Material;

        internal bool IsWired => Material != null && Goods.Length == (int)Good.Count * Lods && Array.TrueForAll(Goods, mesh => mesh != null);
        internal Mesh MeshOf(Good good, float distance) => Goods[(int)good * Lods + (distance < 7f ? 0 : distance < 16f ? 1 : 2)];
    }
}
