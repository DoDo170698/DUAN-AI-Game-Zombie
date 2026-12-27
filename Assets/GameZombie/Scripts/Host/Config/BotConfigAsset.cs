using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Bot", fileName = "CFG_Bot")]
    public sealed class BotConfigAsset : ScriptableObject
    {
        [SerializeField] private BotConfig _values = new BotConfig();

        public BotConfig Values => _values;
    }
}
