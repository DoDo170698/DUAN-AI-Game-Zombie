using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Weapon", fileName = "CFG_Weapon")]
    public sealed class WeaponConfigAsset : ScriptableObject
    {
        [SerializeField] private WeaponConfig _values = new WeaponConfig();

        public WeaponConfig Values => _values;

        /// <summary>An unsaved asset holding the design values of one weapon.</summary>
        public static WeaponConfigAsset CreateDefault(WeaponId weapon)
        {
            var asset = CreateInstance<WeaponConfigAsset>();
            asset._values = WeaponConfig.CreateDefault(weapon);
            return asset;
        }
    }
}
