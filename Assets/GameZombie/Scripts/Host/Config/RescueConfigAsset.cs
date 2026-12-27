using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Rescue", fileName = "CFG_Rescue")]
    public sealed class RescueConfigAsset : ScriptableObject
    {
        [SerializeField] private RescueConfig _values = new RescueConfig();

        public RescueConfig Values => _values;
    }
}
