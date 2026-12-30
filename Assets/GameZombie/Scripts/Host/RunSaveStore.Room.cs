using System;
using System.Text;
using GameZombie.Sim;

namespace GameZombie.Host
{
    /// <summary>The same run without a file: every guest of a room has one, so that the next host can begin the stage once more.</summary>
    public sealed partial class RunSaveStore
    {
        /// <summary>Null before the first stage. A run has nothing else then than the numbers everybody in the room knows.</summary>
        public static byte[] Pack(RunCarry run, ulong contentHash) => run?.Team == null ? null : Encoding.UTF8.GetBytes(Write(run, Name(contentHash), false));

        /// <summary>It comes from another machine, so whatever is wrong with it, the answer is that there is no run.</summary>
        public static RunCarry Unpack(byte[] packed, ulong contentHash, MatchConfig config)
        {
            if (packed == null || packed.Length > LargestFile) return null;
            try
            {
                return Read(Encoding.UTF8.GetString(packed), Name(contentHash), config);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
