using System;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>04-game-design.md section 9. Sizes are pixels at 1920x1080.</summary>
    [Serializable]
    public sealed class HudConfig
    {
        [field: SerializeField] public float hudSafeMargin { get; internal set; } = 48f;
        [field: SerializeField] public float hudMinFontSize { get; internal set; } = 20f;
        [field: SerializeField] public float damageArcRadius { get; internal set; } = 140f;
        [field: SerializeField] public int damageArcMax { get; internal set; } = 4;
        [field: SerializeField] public int noticeMaxLines { get; internal set; } = 4;
        [field: SerializeField] public float noticeSeconds { get; internal set; } = 4f;
        [field: SerializeField] public float hintSeconds { get; internal set; } = 6f;
        [field: SerializeField] public int healthWarnThreshold { get; internal set; } = 60;
        /// <summary>Percent of the magazine.</summary>
        [field: SerializeField] public float ammoWarnPercent { get; internal set; } = 25f;
    }
}
