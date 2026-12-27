using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Boss", fileName = "CFG_Boss")]
    public sealed class BossConfigAsset : ScriptableObject
    {
        [SerializeField] private BossConfig _values = new BossConfig();

        public BossConfig Values => _values;
    }
}
