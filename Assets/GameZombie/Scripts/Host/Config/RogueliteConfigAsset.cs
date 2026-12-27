using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Roguelite", fileName = "CFG_Roguelite")]
    public sealed class RogueliteConfigAsset : ScriptableObject
    {
        [SerializeField] private RogueliteConfig _values = new RogueliteConfig();

        public RogueliteConfig Values => _values;
    }
}
