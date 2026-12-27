using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Specials", fileName = "CFG_Specials")]
    public sealed class SpecialConfigAsset : ScriptableObject
    {
        [SerializeField] private SpecialConfig _values = new SpecialConfig();

        public SpecialConfig Values => _values;
    }
}
