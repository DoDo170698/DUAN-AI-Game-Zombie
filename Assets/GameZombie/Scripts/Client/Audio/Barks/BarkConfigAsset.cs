using UnityEngine;

namespace GameZombie.Client
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Barks", fileName = "CFG_Barks")]
    public sealed class BarkConfigAsset : ScriptableObject
    {
        [SerializeField] private BarkConfig _values = new BarkConfig();

        public BarkConfig Values => _values;
    }
}
