using UnityEngine;

namespace GameZombie.Client
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Hud", fileName = "CFG_Hud")]
    public sealed class HudConfigAsset : ScriptableObject
    {
        [SerializeField] private HudConfig _values = new HudConfig();

        public HudConfig Values => _values;
    }
}
