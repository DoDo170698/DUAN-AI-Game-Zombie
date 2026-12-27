using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Zombie", fileName = "CFG_Zombie")]
    public sealed class ZombieConfigAsset : ScriptableObject
    {
        [SerializeField] private ZombieConfig _values = new ZombieConfig();

        public ZombieConfig Values => _values;
    }
}
