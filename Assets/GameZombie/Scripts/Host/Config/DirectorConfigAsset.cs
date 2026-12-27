using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Director", fileName = "CFG_Director")]
    public sealed class DirectorConfigAsset : ScriptableObject
    {
        [SerializeField] private DirectorConfig _values = new DirectorConfig();

        public DirectorConfig Values => _values;
    }
}
