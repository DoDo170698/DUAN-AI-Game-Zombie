using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Cards", fileName = "CFG_Cards")]
    public sealed class CardConfigAsset : ScriptableObject
    {
        [SerializeField] private CardConfig _values = new CardConfig();

        public CardConfig Values => _values;
    }
}
