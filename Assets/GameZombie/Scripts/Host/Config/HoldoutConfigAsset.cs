using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Holdout", fileName = "CFG_Holdout")]
    public sealed class HoldoutConfigAsset : ScriptableObject
    {
        [SerializeField] private HoldoutConfig _values = new HoldoutConfig();

        public HoldoutConfig Values => _values;
    }
}
