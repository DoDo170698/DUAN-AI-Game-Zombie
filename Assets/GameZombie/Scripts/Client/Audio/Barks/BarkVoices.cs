using System.Collections.Generic;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>How much of what the team says is heard. In the order of the settings row.</summary>
    public enum TeamTalk { Full, Important, Off }

    /// <summary>A line to be read.</summary>
    internal struct Subtitle
    {
        /// <summary>Another number is another line.</summary>
        public uint Serial;
        public Speaker Speaker;
        public string Text;
        /// <summary>How much of it has been said, from 0 to 1.</summary>
        public float Share;
        public bool IsUp;
    }

    /// <summary>
    /// Says aloud what BarkDirector decides, with one mouth for the team and one for the ward, the radio and the boss, and
    /// tells the HUD what to write below. The settings of the player only count here: they change nothing for the others in
    /// a room. This has nothing to do with the microphone.
    /// </summary>
    internal sealed class BarkVoices
    {
        private const float CutSeconds = 0.06f, LateSeconds = 0.2f, TalkOverSeconds = 0.15f;
        /// <summary>A subtitle stays a little longer than the voice, and never less than this.</summary>
        private const float LingerSeconds = 0.6f, ReadSeconds = 1.5f;
        internal const float HeadHeight = 1.6f;
        private const float RadioHeight = 1f, BossHeight = 2f, PostHeight = 5f;
        private const float VoiceReach = 50f, LoudspeakerReach = 120f;

        private enum Stage { Silent, Cutting, Loading, Speaking }

        private sealed class Mouth
        {
            public readonly AudioSource Source;
            private readonly AudioHighPassFilter _noBass;
            private readonly AudioLowPassFilter _noTreble;
            public Utterance Said;
            public Stage Stage;
            /// <summary>The settings let it through.</summary>
            public bool Wanted;
            /// <summary>Seconds. The clock of the match stands still in the end, but people finish what they say.</summary>
            public float Age, Length;
            public float Level, Fade = 1f, TalkedOver = 1f;
            public Vector3 Place;

            public Mouth(Transform parent, string name)
            {
                Source = AudioPool.CreateSource(parent, name);
                Source.priority = 8;
                Source.spread = 40f;
                _noBass = Source.gameObject.AddComponent<AudioHighPassFilter>();
                _noTreble = Source.gameObject.AddComponent<AudioLowPassFilter>();
                _noBass.cutoffFrequency = 400f;
                _noTreble.cutoffFrequency = 3000f;
                OverRadio(false);
            }

            public void OverRadio(bool on) => _noBass.enabled = _noTreble.enabled = on;
        }

        private readonly AudioContext _audio;
        private readonly VoiceBank _bank;
        private readonly BarkConfig _config;
        private readonly BarkDirector _director;
        private readonly QuickVoices _words;
        private readonly Mouth _team, _others;
        private readonly AnimationCurve _nearby, _loud;
        private readonly Vector3[] _posts;
        private readonly float _talkedOver;
        private float _volume = 1f;
        private TeamTalk _talk;
        private bool _ownTalk = true, _written = true;

        public BarkVoices(AudioContext audio, VoiceBank bank, BarkConfig config, Transform parent)
        {
            _audio = audio;
            _bank = bank;
            _config = config;
            BarkScript script = bank.CreateScript();
            _words = new QuickVoices(audio, bank, script, config, parent);
            _director = new BarkDirector(script, config) { Sees = (eye, at) => !Physics.Linecast(eye, at, GameLayers.WorldMask) };
            _team = new Mouth(parent, "Team");
            _others = new Mouth(parent, "Loudspeakers");
            // At clearRange the voice is as loud as over the radio, so nobody hears the change.
            _nearby = Falloff(VoiceReach, (0f, 1f), (4f, 1f), (10f, 0.75f), (20f, 0.55f), (30f, 0.42f), (40f, 0.2f), (VoiceReach, 0f));
            _loud = Falloff(LoudspeakerReach, (0f, 1f), (14f, 1f), (30f, 0.6f), (60f, 0.32f), (90f, 0.14f), (LoudspeakerReach, 0f));
            _posts = FindPosts(audio.View.Level);
            _talkedOver = Mathf.Pow(10f, config.talkedOverDb / 20f);
        }

        /// <summary>What a player says goes before what a character says by himself.</summary>
        public Subtitle Team => _words.Line.IsUp ? _words.Line : Read(_team);
        public Subtitle Others => Read(_others);
        /// <summary>One bit for every survivor whose player speaks himself at this moment. His character does not talk at the same time.</summary>
        public int Persons { get; set; }

        public void Apply(GameSettings settings)
        {
            float volume = settings.speechVolume / 100f;
            _volume = volume * volume;
            _talk = settings.teamTalk;
            _ownTalk = settings.ownTalk;
            _written = settings.subtitles;
        }

        public void OnEvent(in GameplayEvent e)
        {
            _director.OnEvent(e, _audio.View);
            _words.OnEvent(e, _written, _ownTalk);
        }

        /// <summary>Also after the end of the match: whoever has begun finishes.</summary>
        public void Update(float dt)
        {
            _director.Update(_audio.View);
            _words.Update(dt, _volume * _audio.Mix.Gain(AudioBus.Speech));
            Take(_team, _director.Team, dt);
            Take(_others, _director.Others, dt);
            Speak(_team, _others, dt);
            Speak(_others, _team, dt);
        }

        /// <summary>A new line. What the mouth was saying fades first.</summary>
        private void Take(Mouth mouth, in Utterance said, float dt)
        {
            mouth.Age += dt;
            if (said.Serial == 0 || said.Serial == mouth.Said.Serial) return;
            uint now = _audio.View.Match.Tick;
            mouth.Said = said;
            mouth.Age = now > said.Start ? SimTime.ToSeconds(now - said.Start) : 0f;
            mouth.Length = _bank[said.Line].Seconds;
            mouth.Wanted = IsWanted(said) && mouth.Age < mouth.Length;
            if (mouth.Stage == Stage.Speaking) mouth.Stage = Stage.Cutting;
            else if (mouth.Stage != Stage.Cutting) mouth.Stage = mouth.Wanted ? Stage.Loading : Stage.Silent;
        }

        private bool IsWanted(in Utterance said)
        {
            if (said.Speaker > Speaker.S6) return true;
            if (SpeaksHimself(said.Speaker)) return false;
            if (_talk == TeamTalk.Off || _talk == TeamTalk.Important && said.Priority < BarkConfig.Important) return false;
            return _ownTalk || !_audio.IsOwn((int)said.Speaker);
        }

        private bool SpeaksHimself(Speaker who) => who <= Speaker.S6 && ((Persons | _words.Speaking) >> (int)who & 1) != 0;

        private void Speak(Mouth mouth, Mouth other, float dt)
        {
            if (mouth.Stage == Stage.Cutting)
            {
                mouth.Fade -= dt / CutSeconds;
                if (mouth.Fade <= 0f)
                {
                    mouth.Source.Stop();
                    mouth.Stage = mouth.Wanted ? Stage.Loading : Stage.Silent;
                }
            }
            if (mouth.Stage == Stage.Loading) Begin(mouth);
            if (mouth.Stage != Stage.Speaking && mouth.Stage != Stage.Cutting) return;
            if (!mouth.Source.isPlaying) mouth.Stage = Stage.Silent;
            else if (mouth.Stage == Stage.Speaking && mouth.Said.Speaker <= Speaker.S6 && (SpeaksHimself(mouth.Said.Speaker) || _audio.View.Survivor((int)mouth.Said.Speaker).Life == LifeState.Dead))
            {
                mouth.Wanted = false;
                mouth.Stage = Stage.Cutting;
            }
            // While it is cut off the mouth already knows the next speaker, but the sound is still the last one's.
            if (mouth.Stage == Stage.Speaking) mouth.Source.transform.position = mouth.Place = PlaceOf(mouth);
            bool under = other.Stage == Stage.Speaking && other.Said.Priority >= BarkConfig.Urgent && other.Said.Priority > mouth.Said.Priority;
            mouth.TalkedOver = Mathf.MoveTowards(mouth.TalkedOver, under ? _talkedOver : 1f, dt / TalkOverSeconds);
            mouth.Source.volume = mouth.Level * Mathf.Max(0f, mouth.Fade) * mouth.TalkedOver * _volume * _audio.Mix.Gain(AudioBus.Speech);
        }

        private void Begin(Mouth mouth)
        {
            AudioClip clip = _bank[mouth.Said.Line].Clip;
            if (clip == null || clip.loadState == AudioDataLoadState.Failed || mouth.Age >= mouth.Length)
            {
                mouth.Stage = Stage.Silent;
                return;
            }
            // The clips wait in memory, unless their import settings leave them on the disk; then this takes a frame or two.
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            if (clip.loadState != AudioDataLoadState.Loaded) return;
            Settle(mouth);
            mouth.Fade = 1f;
            mouth.Stage = Stage.Speaking;
            mouth.Source.clip = clip;
            mouth.Source.Play();
            if (mouth.Age > LateSeconds) mouth.Source.time = Mathf.Min(mouth.Age, clip.length - 0.01f);
            if (mouth.Said.Priority >= BarkConfig.Important && _volume > 0f) _audio.MakeRoomForSpeech(mouth.Length - mouth.Age);
        }

        /// <summary>
        /// Where the voice comes from: the player hears himself without a direction, somebody far away and the radio over
        /// his own radio, and everybody else from where he stands.
        /// </summary>
        private void Settle(Mouth mouth)
        {
            Speaker who = mouth.Said.Speaker;
            bool own = who <= Speaker.S6 && _audio.IsOwn((int)who), loudspeaker = who == Speaker.Ward || who == Speaker.Showman;
            if (who == Speaker.Ward) mouth.Place = NearestPost();
            mouth.Place = PlaceOf(mouth);
            bool far = !own && !loudspeaker && Vector3.Distance(mouth.Place, _audio.Listener.position) > _config.clearRange;
            mouth.Level = own ? _config.ownVolume : loudspeaker ? _config.speakerVolume : far ? _config.radioVolume : _config.mateVolume;
            // The voice of the radio was recorded as one.
            mouth.OverRadio(far && who != Speaker.Radio);
            mouth.Source.spatialBlend = own || far ? 0f : 1f;
            mouth.Source.maxDistance = loudspeaker ? LoudspeakerReach : VoiceReach;
            mouth.Source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, loudspeaker ? _loud : _nearby);
        }

        /// <summary>A body can move while it speaks. The boss stays where he was last when there is nothing left of him.</summary>
        private Vector3 PlaceOf(Mouth mouth)
        {
            IMatchView view = _audio.View;
            switch (mouth.Said.Speaker)
            {
                case Speaker.Ward: return mouth.Place;
                case Speaker.Radio: return view.Level.RadioPosition + Vector3.up * RadioHeight;
                case Speaker.Showman:
                    return view.Boss.State.Act == BossAct.None ? mouth.Place : view.Zombies.Get(view.Boss.State.Slot).Position + Vector3.up * BossHeight;
                default: return view.Survivor((int)mouth.Said.Speaker).Position + Vector3.up * HeadHeight;
            }
        }

        private Vector3 NearestPost()
        {
            Vector3 nearest = _posts[0];
            foreach (Vector3 post in _posts)
                if ((post - _audio.Listener.position).sqrMagnitude < (nearest - _audio.Listener.position).sqrMagnitude) nearest = post;
            return nearest;
        }

        /// <summary>The loudspeakers of the ward hang on the lamp posts. A level without any has one above each of its areas.</summary>
        private static Vector3[] FindPosts(LevelData level)
        {
            var posts = new List<Vector3>();
            foreach (Light lamp in Object.FindObjectsByType<Light>())
                if (lamp.type == LightType.Spot && lamp.transform.position.y > PostHeight) posts.Add(lamp.transform.position);
            if (posts.Count == 0) foreach (Vector3 area in level.RegionAnchors) posts.Add(area + Vector3.up * PostHeight);
            if (posts.Count == 0) posts.Add(level.RadioPosition + Vector3.up * PostHeight);
            return posts.ToArray();
        }

        internal static AnimationCurve Falloff(float reach, params (float Metres, float Volume)[] points)
        {
            var curve = new AnimationCurve(System.Array.ConvertAll(points, point => new Keyframe(point.Metres / reach, point.Volume)));
            for (int i = 0; i < points.Length; i++) curve.SmoothTangents(i, 0f);
            return curve;
        }

        private Subtitle Read(Mouth mouth) => new Subtitle
        {
            Serial = mouth.Said.Serial, Speaker = mouth.Said.Speaker, Text = _bank[mouth.Said.Line].Words, Share = mouth.Length > 0f ? Mathf.Clamp01(mouth.Age / mouth.Length) : 0f,
            IsUp = _written && mouth.Wanted && _bank[mouth.Said.Line].Words.Length > 0 && mouth.Age < Mathf.Max(ReadSeconds, mouth.Length + LingerSeconds)
        };
    }
}
