using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Survivor", fileName = "CFG_Survivor")]
    public sealed class SurvivorConfigAsset : ScriptableObject
    {
        [SerializeField] private SurvivorConfig _values = new SurvivorConfig();

        public SurvivorConfig Values => _values;
    }
}
