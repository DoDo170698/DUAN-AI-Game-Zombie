using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>What the parts of the match audio share.</summary>
    internal sealed class AudioContext
    {
        public AudioPool Pool;
        public AudioMix Mix;
        public GameFeelConfig Feel;
        public IMatchView View;
        public Transform Listener;
        /// <summary>Knows which zombies are special. The others ask it before they use an ordinary sound.</summary>
        public SpecialAudio Special;
        public readonly BossFight Fight = new BossFight();
        /// <summary>Null in a scene that was built without.</summary>
        public LevelSound Level;
        /// <summary>The coach one can see. Null in a level without a rescue.</summary>
        public RescueBus Coach;
        /// <summary>A scene of "Cúp Điện".</summary>
        public bool Dark;
        /// <summary>The survivor heard from the inside, or -1 when bots play alone.</summary>
        public int PlayerId;
        private const float WetFrom = 0.3f, RainStepsBack = -4f;
        private readonly Delayed[] _delayed = new Delayed[32];

        private struct Delayed { public float Left; public AudioCue Cue; public Vector3 Position; public float Scale; public int Owner; }

        /// <summary>The last stand of this match is the boss, whether or not he has come yet. Its clock stands at zero then.</summary>
        public bool HasBoss => Fight.Begun || View.Config.Roguelite.enabled && View.Config.Boss.enabled && View.Level.Circles.Count > 0 && !RunRules.LeadsToSafeRoom(View);

        public bool IsOwn(int survivorId) => survivorId >= 0 && survivorId == PlayerId;

        /// <summary>From everywhere for the player's own sounds, from its place for everyone else's.</summary>
        public VoiceHandle PlayFor(int survivorId, AudioCue cue, Vector3 position, float ownScale = 1f, float otherScale = 1f) =>
            IsOwn(survivorId) ? Pool.Play2D(cue, ownScale, survivorId) : Pool.PlayAt(cue, position, otherScale, survivorId);

        /// <param name="first">The first of three in the order tile, metal, water.</param>
        /// <param name="wet">On the open road in the rain.</param>
        public AudioCue Step(AudioCue concrete, AudioCue first, AudioCue wet, Vector3 feet)
        {
            GroundKind ground = Level == null ? GroundKind.Concrete : Level.GroundAt(feet);
            if (ground == GroundKind.Concrete && View.Rain > WetFrom && (Level == null || Level.Map.ShelterAt(new Vector2(feet.x, feet.z)) == Shelter.Open)) return wet;
            return ground == GroundKind.Concrete ? concrete : first + (ground - GroundKind.Tile);
        }

        /// <summary>Dropped when too many are waiting; only decoration is delayed.</summary>
        public void PlayLater(float seconds, AudioCue cue, Vector3 position, int owner, float scale = 1f)
        {
            for (int i = 0; i < _delayed.Length; i++)
            {
                if (_delayed[i].Cue != AudioCue.None) continue;
                _delayed[i] = new Delayed { Left = seconds, Cue = cue, Position = position, Owner = owner, Scale = scale };
                return;
            }
        }

        /// <summary>Music steps back while something that matters is spoken. Called once when a line starts, and all the while for a person.</summary>
        public void MakeRoomForSpeech(float seconds, DuckCause cause = DuckCause.Speech)
        {
            Mix.Lower((int)cause, AudioBus.Music, -3.5f, 0.15f, seconds, 0.8f);
            QuietRain(cause, seconds);
        }

        /// <summary>Rain covers the band of whistles and voices. Nothing happens in a dry stage.</summary>
        public void QuietRain(DuckCause cause, float seconds)
        {
            if (View.Rain > 0f) Mix.Lower((int)cause, AudioBus.Ambience, RainStepsBack, 0.12f, seconds, 0.8f);
        }

        public void UpdateDelayed(float dt)
        {
            for (int i = 0; i < _delayed.Length; i++)
            {
                if (_delayed[i].Cue == AudioCue.None) continue;
                _delayed[i].Left -= dt;
                if (_delayed[i].Left > 0f) continue;
                Delayed due = _delayed[i];
                _delayed[i] = default;
                PlayFor(due.Owner, due.Cue, due.Position, due.Scale, due.Scale);
            }
        }
    }

    internal enum DuckCause { Danger, Horde, OwnShot, Downed, Screech, BossWave, Speech, Warning, Voice, Blast, Karaoke, Count }

    /// <summary>
    /// All sound of one match (08-audio-plan.md). Lives in the level scene and dies with it, so no loop can outlast a match.
    /// Reads the view and its events only.
    /// </summary>
    public sealed class MatchAudio : MonoBehaviour
    {
        private const float DownedLowPass = 1200f, OpenLowPass = 22000f, BossWaveRange = 10f, VoicePauseSeconds = 0.3f;
        /// <summary>Below this nobody understands what a teammate says.</summary>
        private const float SpeechLowPass = 3500f;

        private MatchRunner _runner;
        private AudioContext _context;
        private CombatAudio _combat;
        private GearAudio _gear;
        private SurvivorAudio _survivors;
        private ZombieAudio _zombies;
        private WorldAudio _world;
        private KaraokeAudio _karaoke;
        private CardAudio _cards;
        private BossAudio _boss;
        private readonly EventEcho _echo = new EventEcho();
        private AmbienceZones _ambience;
        private RainAudio _rain;
        /// <summary>Null where the street lamps burn.</summary>
        private BlackoutAudio _dark;
        private MusicDirector _music;
        private AudioLowPassFilter _lowPass;
        private BarkVoices _speech;
        private bool _personHeard;

        internal AudioPool Pool => _context.Pool;
        /// <summary>For films that get music of their own.</summary>
        internal bool NoMusic { get; set; }

        /// <summary>Hears along for whoever wants to read it. Null when nobody does.</summary>
        internal SoundCaptions Captions { get; set; }

        public void Begin(MatchRunner runner, AudioLibrary library, Transform listener, GameFeelConfig feel, int playerId)
        {
            _runner = runner;
            Transform voices = new GameObject("Voices").transform;
            voices.SetParent(transform, false);
            var mix = new AudioMix((int)DuckCause.Count);
            _context = new AudioContext
            {
                Mix = mix, Pool = new AudioPool(voices, library, mix), Feel = feel, Listener = listener, PlayerId = playerId, View = runner.View,
                Level = FindAnyObjectByType<LevelSound>(), Coach = FindAnyObjectByType<RescueBus>(), Dark = BlackoutView.IsDark(gameObject)
            };
            _context.Special = new SpecialAudio(_context);
            _cards = new CardAudio(_context);
            _boss = new BossAudio(_context);
            _combat = new CombatAudio(_context);
            _gear = new GearAudio(_context);
            _survivors = new SurvivorAudio(_context);
            _zombies = new ZombieAudio(_context);
            _world = new WorldAudio(_context);
            _karaoke = new KaraokeAudio(_context);
            _ambience = new AmbienceZones(_context, voices, library);
            _rain = new RainAudio(_context, voices, library);
            if (_context.Dark) _dark = new BlackoutAudio(_context);
            _music = new MusicDirector(_context, voices, library);
            if (!listener.TryGetComponent(out _lowPass)) _lowPass = listener.gameObject.AddComponent<AudioLowPassFilter>();
            _lowPass.cutoffFrequency = OpenLowPass;
            _lowPass.enabled = false;
            // Last on the listener, so that it sees what will be heard.
            if (!listener.TryGetComponent(out MasterLimiter _)) listener.gameObject.AddComponent<MasterLimiter>();
            runner.GameplayEventRaised += OnGameplayEvent;
        }

        /// <returns>What is being said, for the HUD. Null without lines.</returns>
        internal BarkVoices LetSpeak(VoiceBank lines, BarkConfig rules) =>
            _speech = lines == null || lines.Count == 0 || rules == null ? null : new BarkVoices(_context, lines, rules, transform);

        /// <summary>The player goes on in another body.</summary>
        public void Follow(int playerId) => _context.PlayerId = playerId;

        /// <summary>For the people who speak in a room, once per frame.</summary>
        /// <param name="persons">One bit for every survivor whose player speaks.</param>
        /// <param name="heard">Another one than the player of this machine can be understood.</param>
        internal void GiveWayTo(int persons, bool heard)
        {
            if (_speech != null) _speech.Persons = persons;
            _personHeard = heard;
            if (heard) _context.MakeRoomForSpeech(VoicePauseSeconds, DuckCause.Voice);
        }

        private void OnDestroy()
        {
            if (_runner != null) _runner.GameplayEventRaised -= OnGameplayEvent;
        }

        private void OnGameplayEvent(GameplayEvent e)
        {
            if (_echo.Heard(e)) return;
            _context.Fight.OnEvent(e);
            _combat.OnEvent(e);
            _gear.OnEvent(e);
            _survivors.OnEvent(e);
            _zombies.OnEvent(e);
            // After the others: a break changes what a zombie sounds like.
            _context.Special.OnEvent(e);
            _cards.OnEvent(e);
            _boss.OnEvent(e);
            _world.OnEvent(e);
            _music.OnEvent(e);
            _speech?.OnEvent(e);
            GameFeelConfig feel = _context.Feel;
            bool danger = e.Type == GameplayEventType.ZombieAttack && _context.IsOwn(e.TargetId) ||
                          e.Type == GameplayEventType.SpecialWindup &&
                              (_context.IsOwn(e.ActorId) || Vector3.Distance(e.Position, _context.Listener.position) < SpecialAudio.WarnedRange(e.Param)) ||
                          e.Type == GameplayEventType.BossWaveWindup && Vector3.Distance(e.Position, _context.Listener.position) < BossWaveRange ||
                          e.Type == GameplayEventType.SurvivorDowned || e.Type == GameplayEventType.SurvivorDied;
            if (e.Type == GameplayEventType.SpecialWindup || e.Type == GameplayEventType.GuardWhistleStarted || e.Type == GameplayEventType.BossWaveWindup)
                _context.QuietRain(DuckCause.Warning, Mathf.Max(1f, e.Value));
            if (e.Type == GameplayEventType.BossWaveWindup) _context.Mix.Lower((int)DuckCause.BossWave, AudioBus.Music, -5f, 0.05f, e.Value, 0.4f);
            if (danger) _context.Mix.Lower((int)DuckCause.Danger, AudioBus.Guns, feel.gunDuckingDb, 0.03f, feel.gunDuckingSeconds, 0.25f);
            else if (e.Type == GameplayEventType.HordeWarning)
            {
                _context.Mix.Lower((int)DuckCause.Horde, AudioBus.Music, -6f, 0.1f, 2.5f, 1f);
                _context.Mix.Lower((int)DuckCause.Horde, AudioBus.Ambience, -6f, 0.1f, 2.5f, 1f);
            }
            else if (e.Type == GameplayEventType.ShotFired && _context.IsOwn(e.ActorId) && !e.Silenced && e.Param != (byte)WeaponId.Crossbow)
                _context.Mix.Lower((int)DuckCause.OwnShot, AudioBus.Ambience, -3f, 0.02f, 0.2f, 0.6f);
            else if (e.Type == GameplayEventType.SpecialPartBroken && e.Param == (byte)SpecialKind.Speaker)
                _context.Mix.Lower((int)DuckCause.Screech, AudioBus.Music, -4f, 0.05f, 1f, 0.5f);
            else if (e.Type == GameplayEventType.MatchEnded || e.Type == GameplayEventType.StageEnded)
            {
                _survivors.StopLoops();
                _world.StopLoops();
                _karaoke.StopLoops();
                _zombies.StopLoops();
                _context.Special.StopLoops();
                _boss.StopLoops();
                _gear.StopLoops();
                _rain.StopLoops();
            }
        }

        private void LateUpdate()
        {
            _context.View = _runner.View;
            if (_context.View == null || AudioListener.pause) return;
            float dt = Mathf.Min(FrameClock.Seconds, 0.1f);
            bool running = !_runner.Paused && _context.View.Match.Phase != MatchPhase.Ended;
            if (running)
            {
                _context.Fight.Update(_context.View);
                _context.Special.Update(dt);
                _boss.Update();
                _cards.Update(dt);
                _combat.Update(dt);
                _gear.Update(dt);
                _survivors.Update(dt);
                _zombies.Update(dt);
                _world.Update(dt);
                _karaoke.Update();
                Muffle(dt);
            }
            if (NoMusic) _context.Mix.Lower((int)DuckCause.Voice, AudioBus.Music, -80f, 0.001f, 1f, 1f);
            _ambience.Update(dt);
            _rain.Update(dt);
            _dark?.Update(dt);
            _music.Update(dt);
            _speech?.Update(dt);
            _context.UpdateDelayed(dt);
            _context.Mix.Update(dt);
            _context.Pool.Update(dt);
            if (Captions == null) return;
            if (running) _context.Pool.Tell(Captions, _context.Listener.position);
            Captions.Update(dt);
        }

        /// <summary>Lying on the ground everything but voices and the interface is dull and further away.</summary>
        private void Muffle(float dt)
        {
            bool downed = _context.PlayerId >= 0 && _context.View.Survivor(_context.PlayerId).Life == LifeState.Downed;
            if (downed)
                for (var bus = AudioBus.Guns; bus < AudioBus.UI; bus++)
                    if (bus != AudioBus.Voices) _context.Mix.Lower((int)DuckCause.Downed, bus, -6f, 0.4f, 0.05f, 0.6f);
            float target = !downed ? OpenLowPass : _personHeard ? SpeechLowPass : DownedLowPass;
            float cutoff = Mathf.Exp(Mathf.MoveTowards(Mathf.Log(_lowPass.cutoffFrequency), Mathf.Log(target),
                dt * Mathf.Log(OpenLowPass / DownedLowPass) / (downed ? 0.4f : 0.6f)));
            _lowPass.cutoffFrequency = cutoff;
            bool wanted = cutoff < OpenLowPass * 0.98f;
            if (_lowPass.enabled != wanted) _lowPass.enabled = wanted;
        }
    }
}
