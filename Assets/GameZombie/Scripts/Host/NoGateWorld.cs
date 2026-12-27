using System;
using GameZombie.Sim;

namespace GameZombie.Host
{
    /// <summary>For levels without gates.</summary>
    internal sealed class NoGateWorld : IGateWorld
    {
        public void Apply(in GateState gate) => throw new NotSupportedException("This level has a gate but no gate world.");
    }
}
