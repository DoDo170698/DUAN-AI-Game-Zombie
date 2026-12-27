using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Guns, shoves, impacts and the player's hit confirmation.</summary>
    internal sealed class CombatAudio
    {
        private const float FarShot = 20f, PumpDelay = 0.3f, CasingDelay = 0.35f, ReloadFade = 0.05f, MuffledLevel = 0.45f;
        private const int ImpactsPerShot = 2;

        private readonly AudioContext _audio;
        private readonly VoiceHandle[] _reload = new VoiceHandle[6];
        private readonly int[] _magazine = new int[6], _impacts = new int[6];
        private AudioCue _confirm;

        public CombatAudio(AudioContext audio) => _audio = audio;

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.ShotFired: Shot(e); break;
                case GameplayEventType.DryFire when _audio.IsOwn(e.ActorId): _audio.Pool.Play2D(AudioCue.DryFire, 1f, e.ActorId); break;
                case GameplayEventType.WeaponSwitched when _audio.IsOwn(e.ActorId): _audio.Pool.Play2D(AudioCue.WeaponSwitch, 1f, e.ActorId); break;
                case GameplayEventType.ReloadStarted:
                    var weapon = (WeaponId)e.Param;
                    _magazine[e.ActorId] = _audio.View.Survivor(e.ActorId).Primary.Magazine;
                    _reload[e.ActorId] = _audio.PlayFor(e.ActorId, Reload(weapon), Hands(e.ActorId), 1f, 0.57f);
                    break;
                case GameplayEventType.Shoved:
                    _audio.PlayFor(e.ActorId, AudioCue.Shove, Hands(e.ActorId));
                    if (e.Amount > 0) _audio.PlayFor(e.ActorId, AudioCue.ShoveHit, Hands(e.ActorId));
                    break;
                case GameplayEventType.BulletImpact when e.Direction != Vector3.zero:
                    if (TakeImpact(e.ActorId)) _audio.Pool.PlayAt(AudioCue.ImpactConcrete, e.Position, 1f, e.ActorId);
                    break;
                case GameplayEventType.SpecialPartHit when e.Param == (byte)SpecialKind.Porter:
                    if (TakeImpact(e.ActorId)) _audio.Pool.PlayAt(AudioCue.BasketHit, e.Position, 1f, e.ActorId);
                    break;
                case GameplayEventType.SpecialPartHit when e.Param == (byte)SpecialKind.Helmet || e.Param == (byte)SpecialKind.Speaker || e.Param == (byte)SpecialKind.Showman:
                    if (TakeImpact(e.ActorId))
                        _audio.Pool.PlayAt(e.Param == (byte)SpecialKind.Helmet || CombatVfx.IsClosedSpeaker(_audio.View, e) ? AudioCue.HelmetHit : AudioCue.ImpactMetal, e.Position, 1f, e.ActorId);
                    break;
                case GameplayEventType.ZombieHit:
                case GameplayEventType.ZombieKilled:
                    if (e.ActorId < 0) break;
                    bool head = e.Param == (byte)HitZone.Head, killed = e.Type == GameplayEventType.ZombieKilled;
                    SpecialState special = _audio.Special.StateOf(e.TargetId);
                    // The helmet rings instead, and the head under it was not hit.
                    if (head && !killed && special.Kind == SpecialKind.Helmet && special.Phase != SpecialPhase.Broken) break;
                    AudioCue impact = special.Kind == SpecialKind.Mannequin && special.Phase != SpecialPhase.Cracked ? AudioCue.ImpactConcrete
                        : head ? AudioCue.ImpactHead : AudioCue.ImpactFlesh;
                    if (e.Param != (byte)HitZone.Part && TakeImpact(e.ActorId)) _audio.Pool.PlayAt(impact, e.Position, 1f, e.ActorId);
                    if (!_audio.IsOwn(e.ActorId)) break;
                    AudioCue cue = killed ? AudioCue.HitKill : head ? AudioCue.HitHead : AudioCue.HitBody;
                    if (cue > _confirm) _confirm = cue;
                    break;
            }
        }

        /// <summary>One frame is at most a few steps: the best hit of them is confirmed, once.</summary>
        public void Update()
        {
            if (_confirm != AudioCue.None) _audio.Pool.Play2D(_confirm);
            _confirm = AudioCue.None;
            for (int id = 0; id < _audio.View.SurvivorCount; id++)
            {
                _impacts[id] = 0;
                ref readonly SurvivorState s = ref _audio.View.Survivor(id);
                if (!s.Reloading) _audio.Pool.Stop(ref _reload[id], ReloadFade);
                bool shotgun = s.Active == WeaponSlot.Primary && s.Primary.Id == WeaponId.Shotgun;
                if (s.Reloading && shotgun && s.Primary.Magazine > _magazine[id]) _audio.PlayFor(id, AudioCue.ShotgunShell, Hands(id), 1f, 0.57f);
                _magazine[id] = s.Primary.Magazine;
            }
        }

        private void Shot(in GameplayEvent e)
        {
            var weapon = (WeaponId)e.Param;
            if (weapon == WeaponId.Machete)
            {
                _audio.PlayFor(e.ActorId, AudioCue.MacheteSwing, Hands(e.ActorId));
                // One blow is one sound, however many it goes through.
                if (e.Amount > 0) _audio.PlayFor(e.ActorId, AudioCue.MacheteHit, Hands(e.ActorId));
                return;
            }
            (AudioCue near, AudioCue away) = Fire(weapon);
            float level = CardRules.Has(_audio.View, e.ActorId, CardId.C05) ? MuffledLevel : 1f;
            if (_audio.IsOwn(e.ActorId)) _audio.Pool.Play2D(near, level, e.ActorId, VoiceGroup.OwnGuns);
            else
            {
                Vector3 muzzle = Hands(e.ActorId);
                bool far = (muzzle - _audio.Listener.position).sqrMagnitude > FarShot * FarShot;
                _audio.Pool.PlayAt(far ? away : near, muzzle, level * (far ? 1f : 0.7f), e.ActorId);
            }
            if (weapon == WeaponId.Shotgun)
            {
                if (_audio.View.Survivor(e.ActorId).Primary.Magazine > 0) _audio.PlayLater(PumpDelay, AudioCue.ShotgunPump, Hands(e.ActorId), e.ActorId);
            }
            else if (_audio.IsOwn(e.ActorId)) _audio.PlayLater(CasingDelay, AudioCue.Casing, Vector3.zero, e.ActorId);
        }

        internal static (AudioCue Near, AudioCue Away) Fire(WeaponId gun) => gun switch
        {
            WeaponId.Pistol => (AudioCue.PistolFire, AudioCue.PistolFireFar),
            WeaponId.Rifle => (AudioCue.RifleFire, AudioCue.RifleFireFar),
            WeaponId.Smg => (AudioCue.SmgFire, AudioCue.SmgFireFar),
            _ => (AudioCue.ShotgunFire, AudioCue.ShotgunFireFar)
        };

        internal static AudioCue Reload(WeaponId gun) => gun switch
        {
            WeaponId.Pistol => AudioCue.PistolReload,
            WeaponId.Rifle => AudioCue.RifleReload,
            WeaponId.Smg => AudioCue.SmgReload,
            _ => AudioCue.ShotgunReloadStart
        };

        private bool TakeImpact(int shooter) => shooter < 0 || shooter >= _impacts.Length || _impacts[shooter]++ < ImpactsPerShot;

        private Vector3 Hands(int id) => _audio.View.Survivor(id).Position + Vector3.up * 1.3f;
    }
}
