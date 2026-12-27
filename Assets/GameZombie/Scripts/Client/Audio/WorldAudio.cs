using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Gates, radio, siren and bus. Loops follow the state of the match.</summary>
    internal sealed class WorldAudio
    {
        private const float SirenDelay = 2f, SirenFade = 1.5f, GateFade = 0.06f, DepartDelay = 1f, DoorFallSeconds = 0.45f;
        /// <summary>The clip brakes after 4.1 seconds and hisses after 5.3, and then the coach has to stand.</summary>
        private const float BusLead = 5.4f, BusClip = 6.2f, BusCrossfade = 0.3f;

        private readonly AudioContext _audio;
        private readonly VoiceHandle[] _gates;
        private readonly HoldAction[] _doing = new HoldAction[6];
        private VoiceHandle _static, _siren, _engine, _coming, _yard, _lure;
        private float _holdout, _arriving = -1f, _lureLeft;
        private bool _luring, _yardOpens;

        public WorldAudio(AudioContext audio)
        {
            _audio = audio;
            _gates = new VoiceHandle[audio.View.GateCount];
        }

        private Vector3 Radio => _audio.View.Level.RadioPosition;
        private Vector3 Bus => _audio.Coach != null ? _audio.Coach.Place : _audio.View.Level.RescueZoneCenter + Vector3.up;

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.GateActivated: _audio.Pool.PlayAt(AudioCue.GateStart, e.Position); break;
                case GameplayEventType.GateOpened: _audio.Pool.PlayAt(AudioCue.GateStop, _audio.View.Level.Gates[e.TargetId].Center); break;
                case GameplayEventType.RescueCalled: _audio.Pool.PlayAt(AudioCue.RadioCall, Radio); break;
                case GameplayEventType.RescueArrived:
                    _audio.Pool.PlayAt(AudioCue.BusHorn, Bus);
                    _audio.Pool.PlayAt(AudioCue.BusDoor, Bus);
                    break;
                case GameplayEventType.SafeDoorOpened: _audio.Pool.PlayAt(AudioCue.GateStop, e.Position); break;
                case GameplayEventType.SafeDoorClosed:
                    _audio.Pool.PlayAt(AudioCue.GateStart, e.Position);
                    // It comes down as fast as GateWorld lets the panel slide.
                    _audio.PlayLater(DoorFallSeconds, AudioCue.GateStop, e.Position, -1);
                    break;
                case GameplayEventType.LidRang: _audio.Pool.PlayAt(AudioCue.LidRing, e.Position); break;
                case GameplayEventType.BellRung: Bell(e); break;
                case GameplayEventType.CabinetOpened: _audio.Pool.PlayAt(AudioCue.CardLocker, e.Position + Vector3.up); break;
                case GameplayEventType.ZoneClosed:
                    _audio.Pool.PlayAt(AudioCue.BusDoor, Bus);
                    _audio.PlayLater(DepartDelay, AudioCue.BusDepart, Bus, -2);
                    break;
            }
        }

        private const float BellApart = 0.35f, BellHeight = 4f, OtherBells = 0.6f;
        private const float LureHeight = 1.6f, LureClip = 12.6f, LureLate = 0.3f, LureCut = 0.2f;

        /// <summary>A gong where they will come from. With several sides one starts after the other, the first the loudest.</summary>
        private void Bell(in GameplayEvent e) =>
            _audio.PlayLater(BellApart * e.Param, AudioCue.AlarmGong, e.Position + Vector3.up * BellHeight, -1, e.Param == 0 ? 1f : OtherBells);

        /// <summary>
        /// The clip lasts as long as the loudspeaker plays, with the switch and the failing current in it. Whoever joins late
        /// hears the rest, and only a stand that ends before the tune cuts it off.
        /// </summary>
        private void Lure(in TeamCardState team)
        {
            bool plays = team.Horn == HornMode.Playing;
            if (plays && !_luring)
            {
                _lure = _audio.Pool.PlayAt(AudioCue.LureMusic, team.HornPlace + Vector3.up * LureHeight);
                float gone = _audio.View.Config.Cards.hornSeconds - team.HornLeft;
                if (gone > LureLate) _audio.Pool.Skip(_lure, gone / LureClip);
            }
            else if (!plays && _luring && _lureLeft > LureLate) _audio.Pool.Stop(ref _lure, LureCut);
            _luring = plays;
            _lureLeft = team.HornLeft > 0f ? team.HornLeft : _lureLeft;
        }

        public void Update(float dt)
        {
            IMatchView view = _audio.View;
            for (int i = 0; i < _gates.Length; i++)
                Loop(ref _gates[i], AudioCue.GateMove, view.Gate(i).Mode == GateMode.Opening, view.Level.Gates[i].Center, GateFade);
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                if (s.Action == _doing[id]) continue;
                _doing[id] = s.Action;
                if (s.Action == HoldAction.OpenGate) _audio.Pool.PlayAt(AudioCue.GateSwitch, view.Level.Gates[s.ActionTargetId].SwitchPosition);
                else if (s.Action == HoldAction.ThrowSwitch || s.Action == HoldAction.HoldBreaker) _audio.Pool.PlayAt(AudioCue.GateSwitch, s.Position + Vector3.up);
                else if (s.Action == HoldAction.CallRescue) _audio.Pool.PlayAt(AudioCue.RadioKey, Radio);
            }
            Lure(view.Cards.Team);
            if (view.Level.Route.Count == 0) return;
            bool holdout = view.Match.Phase == MatchPhase.Holdout, boarding = view.Match.Phase == MatchPhase.Boarding;
            _holdout = holdout ? _holdout + dt : 0f;
            // Nobody comes to a stage of a run: its siren howls until the door of the safe room is open.
            if (RunRules.LeadsToSafeRoom(view))
            {
                Loop(ref _siren, AudioCue.Siren, holdout && _holdout > SirenDelay && !RunRules.DoorIsOpen(view), view.Level.Exit.Breaker + Vector3.up * 4f, SirenFade);
                return;
            }
            Loop(ref _static, AudioCue.RadioStatic, view.Match.Phase == MatchPhase.Advancing, Radio, 0.2f);
            Loop(ref _siren, AudioCue.Siren, holdout && !_audio.HasBoss && _holdout > SirenDelay, Radio + Vector3.up * 4f, SirenFade);
            float left = holdout ? RescueBusTrack.SecondsLeft(view) : float.PositiveInfinity;
            if (_audio.Coach != null) Yard(left);
            if (_arriving < 0f && left <= BusLead)
            {
                float late = BusLead - left;
                _arriving = BusClip - BusCrossfade - late;
                _coming = _audio.Pool.PlayAt(AudioCue.BusArrive, Bus);
                if (late > LureLate) _audio.Pool.Skip(_coming, late / BusClip);
            }
            if (_arriving > 0f) _arriving = Mathf.Max(0f, _arriving - dt);
            // Whoever joins while they get in hears no arrival, only the engine.
            Loop(ref _engine, AudioCue.BusIdle, _arriving == 0f || boarding && _arriving < 0f, Bus, BusCrossfade);
            if (_audio.Coach == null) return;
            _audio.Pool.Move(_coming, Bus, 1f);
            _audio.Pool.Move(_engine, Bus, 1f);
        }

        /// <summary>The gate that the coach comes through.</summary>
        private void Yard(float left)
        {
            bool opens = left < RescueBusTrack.GateOpens && RescueBusTrack.GateOpen(left) < 1f;
            if (opens && !_yardOpens) _audio.Pool.PlayAt(AudioCue.GateStart, _audio.Coach.Gate);
            else if (!opens && _yardOpens) _audio.Pool.PlayAt(AudioCue.GateStop, _audio.Coach.Gate);
            _yardOpens = opens;
            Loop(ref _yard, AudioCue.GateMove, opens, _audio.Coach.Gate, GateFade);
        }

        private void Loop(ref VoiceHandle voice, AudioCue cue, bool wanted, Vector3 position, float fade)
        {
            if (!wanted) _audio.Pool.Stop(ref voice, fade);
            else if (!_audio.Pool.IsPlaying(voice) && InReach(cue, position)) voice = _audio.Pool.PlayAt(cue, position);
        }

        /// <summary>A loop nobody can hear would only take a voice from something near.</summary>
        private bool InReach(AudioCue cue, Vector3 position)
        {
            float reach = _audio.Pool.Reach(cue);
            return (position - _audio.Listener.position).sqrMagnitude < reach * reach;
        }

        public void StopLoops()
        {
            _audio.Pool.Stop(ref _lure, 0.5f);
            _audio.Pool.Stop(ref _static, 0.5f);
            _audio.Pool.Stop(ref _siren, 0.5f);
            _audio.Pool.Stop(ref _engine, 1.5f);
            _audio.Pool.Stop(ref _yard, GateFade);
            for (int i = 0; i < _gates.Length; i++) _audio.Pool.Stop(ref _gates[i], GateFade);
        }
    }
}
