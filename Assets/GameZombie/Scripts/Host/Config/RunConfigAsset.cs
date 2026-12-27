using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Host
{
    [CreateAssetMenu(menuName = "GameZombie/Config/Run", fileName = "CFG_Run")]
    public sealed class RunConfigAsset : ScriptableObject
    {
        [SerializeField] private RunConfig _values = new RunConfig();

        public RunConfig Values => _values;
    }
}
