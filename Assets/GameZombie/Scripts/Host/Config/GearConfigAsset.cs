using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Gear", fileName = "CFG_Gear")]
    public sealed class GearConfigAsset : ScriptableObject
    {
        [SerializeField] private GearConfig _values = new GearConfig();

        public GearConfig Values => _values;
    }
}
