using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Tech", fileName = "CFG_Tech")]
    public sealed class TechConfigAsset : ScriptableObject
    {
        [SerializeField] private TechConfig _values = new TechConfig();

        public TechConfig Values => _values;
    }
}
