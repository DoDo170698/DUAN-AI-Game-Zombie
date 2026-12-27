using UnityEngine;

namespace GameZombie.Client
{
    [CreateAssetMenu(menuName = "GameZombie/Config/GameFeel", fileName = "CFG_GameFeel")]
    public sealed class GameFeelConfigAsset : ScriptableObject
    {
        [SerializeField] private GameFeelConfig _values = new GameFeelConfig();

        public GameFeelConfig Values => _values;
    }
}
