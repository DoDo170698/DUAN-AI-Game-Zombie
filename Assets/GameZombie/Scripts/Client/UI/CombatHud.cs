using System;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameZombie.Client
{
    /// <summary>
    /// The HUD of a match (04-ui-spec.md section 3). Reads the match view and its events and writes nothing back.
    /// Who is being watched comes from the session.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CombatHud : MonoBehaviour
    {
        // 21:9 and wider windows keep the blocks near the picture: 2.4 x 1080, the aspect of spawnViewAspect.
        private const float WidestArea = 2592f;
        private const int CountdownSeconds = 10;

        [SerializeField] private MatchRunner _runner;
        [SerializeField] private Camera _camera;
        [SerializeField] private GameFeelConfigAsset _feelAsset;
        [SerializeField] private HudConfigAsset _hudAsset;

        private readonly HudContext _context = new HudContext();
        private VisualElement _root;
        private DamageVignette _vignette;
        private ShockRim _shockRim;
        private MarkerLayer _markers;
        private HealthPanel _health;
        private AmmoPanel _ammo;
        private GearPanel _gear;
        private TeamPanel _team;
        private VoicePanel _voice;
        private ObjectivePanel _objective;
        private BossPanel _boss;
        private CombatOverlay _overlay;
        private PromptPanel _prompt;
        private RouteBoards _roads;
        private HintPanel _hints;
        private AlertPanel _alerts;
        private LinePanel _line;
        private AwayPanel _away;
        private SubtitlePanel _subtitles;
        private SoundCaptionPanel _captions;
        private CardRowPanel _cards;
        private CardBoard _board;
        private QuickWheel _wheel;
        private VisualElement _spectating;
        private int _tipKeys;
        private Label _spectatingText, _spectatingTip;
        private int _playerId = -1, _spectatedShown = -1, _tick, _takeBodyShown = -1;
        private float _nextReject;
        private bool _english;

        /// <summary>Interface sounds the HUD asks for.</summary>
        internal event Action<UiSound> Sounded;
        /// <summary>The team has dealt with a kind of special zombie the right way.</summary>
        internal event Action<SpecialKind> SpecialLearned;
        /// <summary>One bit per SpecialKind that needs no hint any more.</summary>
        internal int LearnedSpecials { get => _hints.Rogue.Learned; set => _hints.Rogue.Learned = value; }
        /// <summary>The cards on offer. The session drives it with the player's keys; null shows none.</summary>
        internal CardBoardLogic Board { get; set; }
        /// <summary>The wheel of words, driven like the board. Null shows none.</summary>
        internal QuickWheelLogic Words { get; set; }
        /// <summary>Replaces the match in pictures of states that are hard to reach. Null in every real match.</summary>
        internal IMatchView Staged { get; set; }
        internal HudContext Context => _context;
        internal int PlayerId => _playerId;
        /// <summary>The microphone of this machine. Null shows none.</summary>
        internal PlayerVoice Voice { get; set; }
        /// <summary>The people in the room. Null when the player is alone.</summary>
        internal TeamVoices Mates { get; set; }
        /// <summary>Who speaks in a picture, like Staged: near by and over the radio.</summary>
        internal (int Near, int Radio)? StagedMates { get; set; }
        /// <summary>What the characters say. Null shows no subtitles.</summary>
        internal BarkVoices Speech { get; set; }
        /// <summary>Lines for a picture, like Staged: of the team and of the others.</summary>
        internal (Subtitle Team, Subtitle Others)? StagedSpeech { get; set; }
        /// <summary>What special zombies and the boss sound like, in words. Null shows none.</summary>
        internal SoundCaptions Captions { get; set; }
        internal Hint? CurrentHint => _hints.Current;
        internal VisualElement Root => _root;
        internal bool ReduceFlashes { get; set; }
        internal bool Visible { get; set; } = true;
        /// <summary>Seconds until the dead player may go on as a bot, 0 when he may, below zero when he never can.</summary>
        internal int TakeBodyIn { get; set; } = -1;
        /// <summary>The menu of a shared match stands where the team list is.</summary>
        internal bool BehindMenu { get; set; }

        public void Follow(int survivorId)
        {
            _playerId = survivorId;
            Watch(survivorId, false, 0f);
        }

        internal void Watch(int watchedId, bool spectating, float deadFor)
        {
            _context.WatchedId = watchedId;
            _context.Spectating = spectating;
            _context.DeadFor = deadFor;
        }

        private void OnEnable()
        {
            _runner.GameplayEventRaised += OnGameplayEvent;
            _context.Feel = _feelAsset.Values;
            _context.Hud = _hudAsset.Values;
            _context.Camera = _camera;
            _root = GetComponent<UIDocument>().rootVisualElement;
            UiKit.Prepare(_root);
            _root.style.alignItems = Align.Center;
            _hints = new HintPanel();
            _hints.VoiceExplained += () => Voice?.Explained();
            Build();
        }

        /// <summary>Also when the player changes the language: panels read some of their texts only here, and forget what they have shown.</summary>
        private void Build()
        {
            _english = UiText.English;
            VisualElement document = _root;
            document.Clear();
            _spectatedShown = _takeBodyShown = -1;
            document.Add(_vignette = new DamageVignette(_context.Feel));
            document.Add(_shockRim = new ShockRim());
            VisualElement area = UiKit.Block(document);
            area.style.width = Length.Percent(100f);
            area.style.maxWidth = WidestArea;
            area.style.height = Length.Percent(100f);
            area.Add(_markers = new MarkerLayer());
            float margin = _context.Hud.hudSafeMargin;
            VisualElement safe = UiKit.At(UiKit.Block(area), margin, margin, margin, margin);
            safe.Add(_health = new HealthPanel());
            safe.Add(_ammo = new AmmoPanel());
            safe.Add(_gear = new GearPanel());
            safe.Add(_team = new TeamPanel());
            safe.Add(_voice = new VoicePanel());
            safe.Add(_objective = new ObjectivePanel());
            safe.Add(_boss = new BossPanel());
            safe.Add(_cards = new CardRowPanel());
            _overlay = new CombatOverlay(_context.Feel, _context.Hud);
            _overlay.StretchToParentSize();
            document.Add(_overlay);
            VisualElement front = UiKit.At(UiKit.Block(area), margin, margin, margin, margin);
            front.Add(_roads = new RouteBoards());
            front.Add(_prompt = new PromptPanel());
            // This one stays: a hint comes once in a match.
            front.Add(_hints);
            _hints.Reword();
            front.Add(_alerts = new AlertPanel(_context.Hud));
            front.Add(_line = new LinePanel());
            front.Add(_away = new AwayPanel());
            front.Add(_captions = new SoundCaptionPanel());
            front.Add(_board = new CardBoard());
            front.Add(_wheel = new QuickWheel());
            front.Add(_subtitles = new SubtitlePanel());
            _spectating = UiKit.At(UiKit.Block(front), left: 0f, right: 0f, bottom: 0f);
            _spectating.style.alignItems = Align.Center;
            // Two lines: on a 4:3 screen one line would reach into the panel of the player's health.
            VisualElement panel = UiKit.Block(_spectating, "gz-panel");
            panel.style.minHeight = 72f;
            panel.style.justifyContent = Justify.Center;
            panel.style.paddingLeft = panel.style.paddingRight = 24f;
            _spectatingText = UiKit.Text(panel, "t-button is-center");
            _spectatingTip = UiKit.Text(panel, "t-small is-center is-second", UiText.SpectatingTip);
            _objective.GoalChanged += () => Sounded?.Invoke(UiSound.Objective);
        }

        internal void ShowLine(LineQuality quality, int reconnectSeconds)
        {
            _line.Set(quality, reconnectSeconds);
            UiKit.Show(_alerts, !_line.Reconnecting);
        }

        /// <summary>In a room a bot takes over from a player who touches nothing.</summary>
        /// <param name="away">It has.</param>
        /// <param name="warnSeconds">It will after that time, 0 when it will not.</param>
        internal void ShowAttendance(bool away, int warnSeconds)
        {
            _context.Away = away;
            if (_away.Set(away, warnSeconds)) Sounded?.Invoke(UiSound.Notice);
        }

        /// <summary>A short line about somebody in the room.</summary>
        internal void Tell(string text, bool good)
        {
            _alerts.Tell(text, good);
            Sounded?.Invoke(UiSound.Notice);
        }

        internal void Announce(string text) => _alerts.Announce(text);

        private void OnDisable() => _runner.GameplayEventRaised -= OnGameplayEvent;

        internal void OnGameplayEvent(GameplayEvent e)
        {
            if (_playerId < 0) return;
            _hints.OnEvent(e, _playerId);
            _voice.OnEvent(e, _playerId);
            UiSound sound = _alerts.OnEvent(e, _playerId, _context.View);
            if (sound != UiSound.None) Sounded?.Invoke(sound);
            switch (e.Type)
            {
                // Only the player's own hits are marked.
                case GameplayEventType.ZombieHit when e.ActorId == _playerId:
                case GameplayEventType.ZombieKilled when e.ActorId == _playerId:
                    _overlay.MarkHit(e.Type == GameplayEventType.ZombieKilled, e.Param == (byte)HitZone.Head);
                    break;
                case GameplayEventType.SpecialPartHit when e.ActorId == _playerId:
                    _overlay.MarkPart((SpecialKind)e.Param, shielded: e.Param == (byte)SpecialKind.Showman && _context.View != null && _context.View.Boss.State.Act != BossAct.Shorted,
                        closed: CombatVfx.IsClosedSpeaker(_context.View, e));
                    break;
                case GameplayEventType.SpecialPartBroken when e.Param == (byte)SpecialKind.Helmet:
                    _markers.HelmetOff(e.Position);
                    break;
                case GameplayEventType.BellRung:
                    _markers.Ring(e);
                    break;
                case GameplayEventType.SpecialKilled when e.Param2 != 0:
                    SpecialLearned?.Invoke((SpecialKind)e.Param);
                    break;
                case GameplayEventType.SurvivorDamaged when e.TargetId == _context.WatchedId:
                    _overlay.MarkDamage(-e.Direction);
                    if (e.Param != (byte)DamageSource.Shock) _vignette.Hurt();
                    if (e.Value > 0f) _prompt.HurtWhileDowned();
                    break;
                case GameplayEventType.ShockArc when e.ActorId == _context.WatchedId:
                    _shockRim.Shock(e.Tick);
                    break;
                case GameplayEventType.CommandRejected when e.ActorId == _playerId:
                    if (e.Param == (byte)RejectReason.CardGone) Board?.Rejected();
                    bool told = MustEmptyFirst(e) ? _prompt.Refuse(UiText.OnlyWhenEmpty) : _prompt.Reject((RejectReason)e.Param, (InteractKind)e.Param2);
                    if (!told || Time.unscaledTime < _nextReject) break;
                    _nextReject = Time.unscaledTime + 0.5f;
                    Sounded?.Invoke(UiSound.Reject);
                    break;
            }
        }

        /// <summary>The price of C14: the match refuses a reload without giving a reason of its own.</summary>
        private bool MustEmptyFirst(in GameplayEvent e) =>
            e.Param == (byte)RejectReason.WrongState && e.Param2 == (byte)InteractKind.None && _context.View != null &&
            _context.View.Survivor(_playerId).Life == LifeState.Healthy && !CardRules.MayReload(_context.View, _playerId);

        private void LateUpdate()
        {
            _context.View = Staged ?? _runner.View;
            bool shown = Visible && _playerId >= 0 && _context.View != null;
            UiKit.Show(_root, shown);
            if (!shown) return;
            if (_english != UiText.English) Build();
            _context.PlayerId = _playerId;
            _context.Dt = _runner.Paused && Staged == null ? 0f : FrameClock.Seconds;
            _context.Clock += _context.Dt;
            _context.Still = ReduceFlashes;
            _context.Voice = Voice?.View ?? default;
            (_context.SpeakNear, _context.SpeakByRadio) = StagedMates ?? (Mates == null ? default : (Mates.Near, Mates.Radio));
            _context.BoardOpen = Board != null && Board.IsOpen && !BehindMenu;
            bool words = Words != null && Words.IsOpen && !BehindMenu;

            ref readonly SurvivorState self = ref _context.Self;
            bool alive = self.Life != LifeState.Dead, spectating = _context.Spectating;
            _objective.Refresh(_context);
            _boss.Refresh(_context);
            _team.Refresh(_context);
            UiKit.Show(_team, !BehindMenu);
            UiKit.Show(_prompt, !BehindMenu && !_context.BoardOpen && !words);
            UiKit.Show(_health, alive || spectating);
            if (alive || spectating) _health.Refresh(_context);
            UiKit.Show(_ammo, alive && !spectating);
            if (alive && !spectating) _ammo.Refresh(_context);
            UiKit.Show(_gear, self.Life == LifeState.Healthy && !spectating);
            _gear.Refresh(_context);
            // The dead speak over the radio.
            bool talks = alive ? _context.Voice.InMatch && !spectating : _context.Voice.ToTeam;
            _voice.Refresh(_context, talks);
            _team.StandAbove(microphone: talks);
            _markers.Refresh(_context, _objective.Goal, _team);
            _overlay.Refresh(_context.Watched, alive && !spectating, alive && !spectating && _context.View.Config.Weapons[(int)_context.Watched.Held.Id].scopeFieldOfView > 0f, _camera.transform.eulerAngles.y, _camera.fieldOfView, _context.Dt);
            _vignette.Refresh(_context.Watched, _context.Still, _context.Dt);
            _shockRim.Refresh(_context.Still ? _context.Feel.reducedFlashScale : 1f, _context.Dt);
            _prompt.Refresh(_context, _team.BleedoutShare(self));
            _roads.Refresh(_context, alive && !spectating && !BehindMenu && !_context.BoardOpen, _prompt.AimedRoad);
            _hints.Refresh(_context, quiet: _prompt.Occupied || !alive || spectating || _context.BoardOpen || words || _context.Away, alerting: _alerts.Alerting);
            // The menu says it itself, and without a line to the host the countdown matters more.
            UiKit.Show(_away, !BehindMenu && !_line.Reconnecting);
            _alerts.GivesWay = _away.Shown;
            _alerts.Refresh(_context);
            _cards.Refresh(_context, self.Life == LifeState.Healthy && !spectating && !BehindMenu);
            _captions.Refresh(_context, BehindMenu ? null : Captions);
            _board.Refresh(_context, BehindMenu ? null : Board);
            if (_wheel.Refresh(words ? Words : null)) Sounded?.Invoke(UiSound.Hover);
            UiKit.Show(_spectating, spectating && !_context.BoardOpen);
            if (spectating && UiKit.Changed(ref _spectatedShown, _context.WatchedId)) _spectatingText.text = UiText.Spectating(_context.WatchedId) + (UiText.IsBot(_context.WatchedId) ? " · " + UiText.Bot : "");
            if (spectating && (UiKit.Changed(ref _takeBodyShown, TakeBodyIn) | UiKit.Changed(ref _tipKeys, UiText.KeysVersion)))
                _spectatingTip.text = TakeBodyIn < 0 ? UiText.SpectatingTip : TakeBodyIn > 0 ? UiText.TakeBodyIn(TakeBodyIn) : UiText.TakeBody;
            SubtitlePlace place = _context.BoardOpen ? SubtitlePlace.Cards : spectating ? SubtitlePlace.Spectating : SubtitlePlace.Hud;
            if (StagedSpeech is (Subtitle team, Subtitle others)) _subtitles.Refresh(team, others, place, _context.Dt);
            else _subtitles.Refresh(Speech, place, _context.Dt);
            Countdown();
        }

        private void Countdown()
        {
            int seconds = _context.View.Match.Phase == MatchPhase.Boarding ? Mathf.CeilToInt(_context.View.Match.PhaseTimeLeft) : 0;
            if (seconds != _tick && seconds > 0 && seconds <= CountdownSeconds) Sounded?.Invoke(UiSound.Tick);
            _tick = seconds;
        }
    }
}
