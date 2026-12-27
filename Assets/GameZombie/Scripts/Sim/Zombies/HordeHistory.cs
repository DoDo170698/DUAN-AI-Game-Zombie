using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Where the zombies stood in the last quarter second. A shot of a player on another machine is tested against the picture
    /// that player had; the limit keeps a slow or lying client from hitting what has long moved on.
    /// </summary>
    internal sealed class HordeHistory
    {
        /// <summary>250 ms.</summary>
        public const int MaxTicks = 15;
        /// <summary>Longer than a shot may look back, for the looks at a mannequin.</summary>
        private const int Steps = SurvivorRuntime.OldestPicture + 2;

        private readonly Vector3[] _positions = new Vector3[Steps * HordeData.Capacity];
        private readonly float[] _yaws = new float[Steps * HordeData.Capacity];
        /// <summary>Generation plus one; zero for an empty slot.</summary>
        private readonly int[] _owners = new int[Steps * HordeData.Capacity];
        private uint _newest;

        /// <summary>The number comes from a client. Zero, the future and the present all mean the present.</summary>
        public static int TicksBack(uint seenTick, uint currentTick)
        {
            // The state before this step is the newest anybody can have seen.
            if (seenTick == 0 || currentTick == 0 || seenTick >= currentTick - 1u) return 0;
            uint back = currentTick - 1u - seenTick;
            return back > MaxTicks ? MaxTicks : (int)back;
        }

        public void Record(uint tick, ZombieState[] states)
        {
            _newest = tick;
            int at = (int)(tick % Steps) * HordeData.Capacity;
            for (int slot = 0; slot < HordeData.Capacity; slot++)
            {
                _positions[at + slot] = states[slot].Position;
                _yaws[at + slot] = states[slot].Yaw;
                _owners[at + slot] = states[slot].Mode == ZombieMode.Inactive ? 0 : states[slot].Generation + 1;
            }
        }

        /// <summary>A zombie that did not exist yet stands where it is now.</summary>
        public Vector3 Position(int slot, int ticksBack, in ZombieState now)
        {
            int at = Find(slot, ticksBack, now);
            return at >= 0 ? _positions[at] : now.Position;
        }

        /// <summary>From that step on it has never moved.</summary>
        public void Hold(int slot, int ticksBack, Vector3 position)
        {
            for (int back = 0; back <= ticksBack && back <= _newest; back++)
                _positions[(int)((_newest - (uint)back) % Steps) * HordeData.Capacity + slot] = position;
        }

        public float Yaw(int slot, int ticksBack, in ZombieState now)
        {
            int at = Find(slot, ticksBack, now);
            return at >= 0 ? _yaws[at] : now.Yaw;
        }

        private int Find(int slot, int ticksBack, in ZombieState now)
        {
            if (ticksBack > _newest) return -1;
            int at = (int)((_newest - (uint)ticksBack) % Steps) * HordeData.Capacity + slot;
            return _owners[at] == now.Generation + 1 ? at : -1;
        }
    }
}
