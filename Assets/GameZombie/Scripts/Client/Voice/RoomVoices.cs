using GameZombie.Net;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Lets the people of a room hear each other: in a match from the heads of their survivors, otherwise from everywhere. It
    /// lives as long as the player stays in the room, through lobby, loading and matches.
    /// </summary>
    internal sealed class RoomVoices : MonoBehaviour
    {
        private readonly SpeechSource[] _mouths = new SpeechSource[RoomState.SeatCount];
        private GameShell _shell;
        private RoomSession _room;
        private VoiceLog _log;
        private AnimationCurve _falloff;
        private AudioClip _ones;

        public TeamVoices Team { get; private set; }

        /// <param name="log">Path of a table for measurements, or null.</param>
        public static RoomVoices Open(GameShell shell, RoomSession room, string log)
        {
            var voices = new GameObject("Room Voices").AddComponent<RoomVoices>();
            voices.transform.SetParent(shell.transform, false);
            voices.Begin(shell, room, log);
            return voices;
        }

        private void Begin(GameShell shell, RoomSession room, string log)
        {
            _shell = shell;
            _room = room;
            if (log != null) _log = new VoiceLog(log);
            Team = new TeamVoices(seat => room.Room.Seats[seat].Person);
            // Half as loud after a quarter of the way or so, like a voice in a street, and really silent where the zombies would not hear it either.
            _falloff = BarkVoices.Falloff(1f, (0f, 1f), (0.06f, 1f), (0.25f, 0.6f), (0.5f, 0.32f), (0.75f, 0.14f), (1f, 0f));
            room.Heard += Hear;
            shell.Settings.Changed += ApplySettings;
            AudioSettings.OnAudioConfigurationChanged += StartAnew;
            ApplySettings();
        }

        /// <summary>The player has left the room. Nobody is heard from here on.</summary>
        public void Close()
        {
            if (_room == null) return;
            Release();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Release()
        {
            if (_room == null) return;
            _room.Heard -= Hear;
            _room = null;
            _shell.Settings.Changed -= ApplySettings;
            AudioSettings.OnAudioConfigurationChanged -= StartAnew;
            _log?.Dispose();
        }

        private void OnDestroy()
        {
            Release();
            if (_ones != null) Destroy(_ones);
        }

        /// <summary>The player of this machine speaks.</summary>
        public void Say(in VoicePacket packet)
        {
            _log?.Said(_room.Seat, packet);
            _room.Say(packet);
        }

        private void Hear(in VoicePacket packet) => Team.Hear(packet, VoiceClock.Now);

        private void ApplySettings() => Team.Apply(_shell.Settings.Current);

        private void LateUpdate()
        {
            MatchSession match = _shell.Session;
            bool plays = match != null && match.Runner.View != null;
            _log?.Update();
            Team.Update(plays ? match.Runner.View : null, plays ? match.Eyes.transform.position : Vector3.zero, Time.unscaledDeltaTime, VoiceClock.Now);
            for (int seat = 0; seat < _mouths.Length; seat++)
            {
                TeamVoice voice = Team[seat];
                if (voice == null) continue;
                if (_mouths[seat] == null) _mouths[seat] = CreateMouth(seat);
                _mouths[seat].Play(voice);
                _log?.Heard(seat, voice);
            }
        }

        private SpeechSource CreateMouth(int seat)
        {
            if (_ones == null) _ones = CreateOnes();
            SpeechSource mouth = SpeechSource.Create(transform, "Mouth " + seat, _falloff);
            mouth.Use(_ones);
            return mouth;
        }

        /// <summary>Another output device: its rate may be a different one, and clips made by code do not outlive the change.</summary>
        private void StartAnew(bool deviceChanged)
        {
            if (_ones != null) Destroy(_ones);
            _ones = CreateOnes();
            foreach (SpeechSource mouth in _mouths) if (mouth != null) mouth.Use(_ones);
        }

        private static AudioClip CreateOnes()
        {
            int rate = AudioSettings.outputSampleRate;
            var ones = new float[rate];
            System.Array.Fill(ones, 1f);
            AudioClip clip = AudioClip.Create("Ones", rate, 1, rate, false);
            clip.SetData(ones, 0);
            return clip;
        }
    }
}
