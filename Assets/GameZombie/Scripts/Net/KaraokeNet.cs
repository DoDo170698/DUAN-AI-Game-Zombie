using GameZombie.Sim;

namespace GameZombie.Net
{
    /// <summary>The loudspeakers of the karaoke as small integers. Where they are both ends know from the level.</summary>
    internal static class KaraokeQuantizer
    {
        public static void Fill(IMatchView view, WorldLayout layout, uint tick, int[] target)
        {
            for (int id = 0; id < layout.Karaoke; id++)
            {
                ref readonly KaraokeState speaker = ref view.Karaoke.Speaker(id);
                int at = layout.KaraokeAt(id);
                target[at + KaraokeField.Mode] = (int)speaker.Mode;
                target[at + KaraokeField.End] = Quantize.EndTick(speaker.Left, tick);
            }
        }

        public static bool IsValid(int[] values, WorldLayout layout)
        {
            bool valid = true;
            for (int id = 0; id < layout.Karaoke; id++) valid &= values[layout.KaraokeAt(id) + KaraokeField.Mode] <= (int)KaraokeMode.Broken;
            return valid;
        }
    }

    /// <summary>The loudspeakers as the client shows them.</summary>
    internal sealed class RemoteKaraoke : IKaraokeView
    {
        private readonly KaraokeState[] _speakers;

        public RemoteKaraoke(int speakers) => _speakers = new KaraokeState[speakers];

        public int Count => _speakers.Length;
        public ref readonly KaraokeState Speaker(int id) => ref _speakers[id];

        public void Show(int[] values, WorldLayout layout, uint tick)
        {
            for (int id = 0; id < _speakers.Length; id++)
            {
                int at = layout.KaraokeAt(id);
                _speakers[id] = new KaraokeState { Mode = (KaraokeMode)values[at + KaraokeField.Mode], Left = Quantize.SecondsLeft(values[at + KaraokeField.End], tick) };
            }
        }
    }
}
