using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Steps, voices, healing and reviving. Loops follow the state instead of start and stop events, so no interruption can
    /// leave one running.
    /// </summary>
    internal sealed class SurvivorAudio
    {
        private const float WalkStride = 1.9f, SprintStride = 2.4f, CrouchStride = 1.4f, SprintSpeed = 4.6f, LandAfter = 0.35f;
        /// <summary>What the player hears of cards that no zombie hears.</summary>
        private const float BarefootLevel = 0.4f;
        private const float HurtPause = 0.6f, BreathPause = 4f, LoopFade = 0.08f;

        private sealed class Body
        {
            public float Walked, Airborne, NextHurt, FallsIn;
            public VoiceHandle Action;
            public HoldAction Doing;
        }

        private readonly AudioContext _audio;
        private readonly Body[] _bodies = new Body[6];
        private VoiceHandle _drone;
        private float _time, _nextBreath, _beat;

        public SurvivorAudio(AudioContext audio)
        {
            _audio = audio;
            for (int i = 0; i < _bodies.Length; i++) _bodies[i] = new Body();
        }

        // Only men's voices exist so far; Hạnh and Linh breathe instead (audio plan section 8).
        private static bool HasVoice(int id) => id != 1 && id != 4;

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.SurvivorDamaged when e.Amount > 0:
                    Body body = _bodies[e.TargetId];
                    bool own = _audio.IsOwn(e.TargetId);
                    if (_time >= body.NextHurt)
                    {
                        body.NextHurt = _time + HurtPause;
                        if (HasVoice(e.TargetId)) _audio.PlayFor(e.TargetId, AudioCue.Hurt, e.Position, 1f, 0.86f);
                        else _audio.PlayFor(e.TargetId, AudioCue.BreathHurt, e.Position, 1.6f, 1.4f);
                    }
                    if (!own || _time < _nextBreath) break;
                    _nextBreath = _time + BreathPause;
                    _audio.PlayLater(0.5f, AudioCue.BreathHurt, e.Position, e.TargetId);
                    break;
                case GameplayEventType.SurvivorDowned: _audio.PlayFor(e.TargetId, AudioCue.Downed, e.Position); break;
                case GameplayEventType.SurvivorDied: _audio.PlayFor(e.TargetId, AudioCue.Death, e.Position); break;
                case GameplayEventType.SurvivorRevived: _audio.PlayFor(e.TargetId, AudioCue.Revived, Position(e.TargetId)); break;
                case GameplayEventType.SurvivorThrown:
                    _audio.PlayFor(e.ActorId, AudioCue.PorterHit, e.Position + Vector3.up);
                    _bodies[e.ActorId].FallsIn = _audio.View.Config.Specials.throwSeconds;
                    break;
                case GameplayEventType.WhistleBlown: _audio.PlayFor(e.ActorId, AudioCue.Whistle, e.Position, 0.6f); break;
                // A silent mark is only for its owner.
                case GameplayEventType.MarkPlaced when _audio.IsOwn(e.ActorId) || e.Param2 != 0:
                    _audio.Pool.Play2D(AudioCue.UiMark, _audio.IsOwn(e.ActorId) ? 1f : 0.5f, e.ActorId);
                    break;
                case GameplayEventType.Healed: _audio.PlayFor(e.TargetId, AudioCue.Healed, e.Position); break;
                case GameplayEventType.PickupTaken: _audio.PlayFor(e.ActorId, Taken((PickupKind)e.Param, (GearKind)e.Amount), e.Position); break;
            }
        }

        internal static AudioCue Taken(PickupKind kind, GearKind gear) => kind switch
        {
            PickupKind.Medkit => AudioCue.PickupMedkit,
            PickupKind.Gun => AudioCue.WeaponSwitch,
            PickupKind.Gear => gear switch
            {
                GearKind.Grenade => AudioCue.PickupGrenade,
                GearKind.Molotov => AudioCue.PickupBottle,
                GearKind.Firecracker => AudioCue.PickupFirecracker,
                GearKind.Vest => AudioCue.PickupVest,
                GearKind.Drink => AudioCue.PickupDrink,
                GearKind.Silencer => AudioCue.PickupSilencer,
                _ => AudioCue.PickupRounds
            },
            _ => AudioCue.PickupAmmo
        };

        public void Update(float dt)
        {
            _time += dt;
            for (int id = 0; id < _audio.View.SurvivorCount; id++) Update(_bodies[id], id, _audio.View.Survivor(id), dt);
            if (_audio.PlayerId < 0) return;
            ref readonly SurvivorState self = ref _audio.View.Survivor(_audio.PlayerId);
            if (self.Life == LifeState.Healthy && self.Health < _audio.Feel.lowHealthThreshold)
            {
                // The same rhythm as the red edge of the screen.
                _beat -= dt;
                if (_beat <= 0f)
                {
                    _beat += _audio.Feel.heartbeatInterval;
                    _audio.Pool.Play2D(AudioCue.Heartbeat);
                }
            }
            else _beat = 0f;
            if (self.Life != LifeState.Downed) _audio.Pool.Stop(ref _drone, 0.3f);
            else if (!_audio.Pool.IsPlaying(_drone)) _drone = _audio.Pool.Play2D(AudioCue.DownedDrone, 0.6f);
        }

        private void Update(Body body, int id, in SurvivorState s, float dt)
        {
            bool own = _audio.IsOwn(id);
            float speed = new Vector2(s.Velocity.x, s.Velocity.z).magnitude;
            if (s.Life == LifeState.Healthy && s.Grounded && speed > 0.3f)
            {
                bool sprinting = speed > SprintSpeed;
                body.Walked += speed * dt;
                if (body.Walked >= (s.Crouching ? CrouchStride : sprinting ? SprintStride : WalkStride))
                {
                    body.Walked = 0f;
                    // Checked against the bed and the guns by tools/audio/levels.py. A teammate is softer still.
                    float level = s.Crouching ? 0.24f : sprinting ? 1.07f : 0.74f;
                    if (CardRules.Has(_audio.View, id, CardId.C04)) level *= BarefootLevel;
                    _audio.PlayFor(id, _audio.Step(AudioCue.Footstep, AudioCue.FootstepTile, AudioCue.FootstepWet, s.Position), s.Position, level, level * 0.35f);
                }
            }
            // Where a wall stopped the throw, not where it was aimed at.
            if (body.FallsIn > 0f && (body.FallsIn -= dt) <= 0f) _audio.PlayFor(id, AudioCue.Land, s.Position);
            if (s.Grounded)
            {
                if (own && body.Airborne > LandAfter) _audio.Pool.Play2D(AudioCue.Land);
                body.Airborne = 0f;
            }
            else body.Airborne += dt;

            if (body.Doing == s.Action && (s.Action == HoldAction.None || _audio.Pool.IsPlaying(body.Action))) return;
            _audio.Pool.Stop(ref body.Action, LoopFade);
            body.Doing = s.Action;
            if (s.Action == HoldAction.Revive) body.Action = _audio.Pool.PlayAt(AudioCue.ReviveLoop, s.Position + Vector3.up * 0.8f, 1f, id);
            else if (s.Action == HoldAction.HealSelf || s.Action == HoldAction.HealOther)
                body.Action = _audio.PlayFor(id, AudioCue.HealLoop, s.Position + Vector3.up);
        }

        public void StopLoops()
        {
            _audio.Pool.Stop(ref _drone, 0.3f);
            foreach (Body body in _bodies) _audio.Pool.Stop(ref body.Action, LoopFade);
        }

        private Vector3 Position(int id) => _audio.View.Survivor(id).Position + Vector3.up;
    }
}
