using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Where a song of the karaoke plays, and for how long: that room is full of them for a while.</summary>
    internal sealed partial class MarkerLayer
    {
        private const float OverBox = 0.6f;

        private readonly Marker[] _songs = new Marker[2];

        private void CreateKaraoke()
        {
            for (int i = 0; i < _songs.Length; i++)
            {
                Add(_songs[i] = new Marker(44f));
                UiKit.Show(_songs[i], false);
            }
        }

        private void RefreshKaraoke(HudContext hud, float quiet)
        {
            int shown = 0;
            for (int id = 0; id < hud.View.Karaoke.Count && shown < _songs.Length; id++)
            {
                KaraokeState set = hud.View.Karaoke.Speaker(id);
                if (set.Mode != KaraokeMode.Playing) continue;
                Vector3 at = hud.View.Level.Karaoke[id].Speaker + Vector3.up * OverBox;
                Marker song = _songs[shown++];
                UiKit.Show(song, true);
                song.Count(Icon.Loud, Palette.Warn, Palette.Warn, set.Left / hud.View.Config.Gear.karaokeSeconds, Mathf.CeilToInt(set.Left), hud.Metres(at));
                Put(song, hud, at, quiet);
            }
            for (int i = shown; i < _songs.Length; i++) UiKit.Show(_songs[i], false);
        }
    }
}
