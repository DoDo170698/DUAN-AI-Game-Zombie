using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>Guns, shoves, impacts and the player's hit confirmation.</summary>
    internal sealed class CombatAudio
    {
        private const float FarShot = 20f, PumpDelay = 0.3f, CasingDelay = 0.35f, ReloadFade = 0.05f, MuffledLevel = 0.45f;
        /// <summary>The hand is at the bolt then, see WeaponViewModel. The case falls when it is open.</summary>
        private const float BoltDelay = 0.17f, BoltCasingDelay = 0.6f;
        /// <summary>As fast as CombatVfx draws an arrow.</summary>
        private const float ArrowSpeed = 75f;
        /// <summary>Small charges and hisses, whoever fires: an automatic gun would make one noise of them.</summary>
        private const float BlastsApart = 0.07f, HissesApart = 0.15f;
        private const int ImpactsPerShot = 2, MostBlasts = 3, MostHisses = 2;

        private readonly AudioContext _audio;
        private readonly VoiceHandle[] _reload = new VoiceHandle[6];
        private readonly int[] _magazine = new int[6], _impacts = new int[6];
        private AudioCue _confirm;
        private float _time, _nextBlast, _nextHiss;

        public CombatAudio(AudioContext audio) => _audio = audio;

        public void OnEvent(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.ShotFired: Shot(e); break;
                case GameplayEventType.DryFire when _audio.IsOwn(e.ActorId): _audio.Pool.Play2D(AudioCue.DryFire, 1f, e.ActorId); break;
                case GameplayEventType.WeaponSwitched when _audio.IsOwn(e.ActorId): _audio.Pool.Play2D(AudioCue.WeaponSwitch, 1f, e.ActorId); break;
                case GameplayEventType.ReloadStarted:
                    _magazine[e.ActorId] = _audio.View.Survivor(e.ActorId).Held.Magazine;
                    _reload[e.ActorId] = _audio.PlayFor(e.ActorId, Reload((WeaponId)e.Param), Hands(e.ActorId), 1f, 0.57f);
                    break;
                case GameplayEventType.Shoved:
                    _audio.PlayFor(e.ActorId, AudioCue.Shove, Hands(e.ActorId));
                    if (e.Amount > 0) _audio.PlayFor(e.ActorId, AudioCue.ShoveHit, Hands(e.ActorId));
                    break;
                // The shell of a launcher is only on its way then, and tells of itself when it bursts.
                case GameplayEventType.BulletImpact when e.Param != (byte)WeaponId.Launcher: Impact(e); break;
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
        public void Update(float dt = 0f)
        {
            _time += dt;
            if (_confirm != AudioCue.None) _audio.Pool.Play2D(_confirm);
            _confirm = AudioCue.None;
            for (int id = 0; id < _audio.View.SurvivorCount; id++)
            {
                _impacts[id] = 0;
                ref readonly SurvivorState s = ref _audio.View.Survivor(id);
                if (!s.Reloading) _audio.Pool.Stop(ref _reload[id], ReloadFade);
                WeaponState gun = s.Held;
                if (s.Reloading && gun.Magazine > _magazine[id] && LoadsSingly(gun.Id)) _audio.PlayFor(id, AudioCue.ShotgunShell, Hands(id), 1f, 0.57f);
                _magazine[id] = gun.Magazine;
            }
        }

        private void Shot(in GameplayEvent e)
        {
            var weapon = (WeaponId)e.Param;
            Vector3 hands = Hands(e.ActorId);
            if (_audio.View.Config.Weapons[e.Param].IsMelee)
            {
                (AudioCue swing, AudioCue hit) = Blow(weapon);
                _audio.PlayFor(e.ActorId, swing, hands);
                // One blow is one sound, however many it goes through.
                if (e.Amount > 0) _audio.PlayFor(e.ActorId, hit, hands);
                return;
            }
            bool own = _audio.IsOwn(e.ActorId);
            (AudioCue near, AudioCue away) = e.Silenced ? (AudioCue.SilencedFire, AudioCue.SilencedFire) : Fire(weapon);
            float level = CardRules.Has(_audio.View, e.ActorId, CardId.C05) ? MuffledLevel : 1f;
            if (own) _audio.Pool.Play2D(near, level, e.ActorId, VoiceGroup.OwnGuns);
            else
            {
                float distance = Vector3.Distance(hands, _audio.Listener.position);
                AudioCue cue = distance > FarShot ? away : near;
                // A silenced gun or a crossbow is not heard from far, and must not take the voice of one that is.
                if (distance < _audio.Pool.Reach(cue)) _audio.Pool.PlayAt(cue, hands, level * (distance > FarShot ? 1f : 0.7f), e.ActorId);
            }
            bool loaded = _audio.View.Survivor(e.ActorId).Held.Magazine > 0;
            if (weapon == WeaponId.Sniper && loaded) _audio.PlayLater(BoltDelay, AudioCue.SniperBolt, hands, e.ActorId);
            else if (LoadsSingly(weapon) && loaded) _audio.PlayLater(PumpDelay, AudioCue.ShotgunPump, hands, e.ActorId);
            if (own && DropsBrass(weapon)) _audio.PlayLater(weapon == WeaponId.Sniper ? BoltCasingDelay : CasingDelay, AudioCue.Casing, Vector3.zero, e.ActorId);
        }

        private void Impact(in GameplayEvent e)
        {
            // Of the pellets of one shot only the first carries a charge.
            if (e.Rounds == RoundKind.Blast && e.Amount == 0 && Few(AudioCue.RoundBlast, MostBlasts, ref _nextBlast, BlastsApart) ||
                e.Rounds == RoundKind.Fire && Few(AudioCue.RoundFire, MostHisses, ref _nextHiss, HissesApart))
                _audio.Pool.PlayAt(e.Rounds == RoundKind.Blast ? AudioCue.RoundBlast : AudioCue.RoundFire, e.Position, 1f, e.ActorId);
            if (e.Direction == Vector3.zero) return;
            if (e.Param == (byte)WeaponId.Crossbow) _audio.PlayLater(Vector3.Distance(Hands(e.ActorId), e.Position) / ArrowSpeed, AudioCue.ArrowHit, e.Position, -1);
            else if (TakeImpact(e.ActorId)) _audio.Pool.PlayAt(AudioCue.ImpactConcrete, e.Position, 1f, e.ActorId);
        }

        private bool Few(AudioCue cue, int most, ref float next, float apart)
        {
            if (_time < next || _audio.Pool.Playing(cue) >= most) return false;
            next = _time + apart;
            return true;
        }

        private bool LoadsSingly(WeaponId gun) => _audio.View.Config.Weapons[(int)gun].reloadPerShellSeconds > 0f;

        /// <summary>A revolver, a launcher and a crossbow keep what is left of a round, and a shell of a shotgun is made of plastic.</summary>
        private bool DropsBrass(WeaponId gun) => gun != WeaponId.Revolver && gun != WeaponId.Launcher && gun != WeaponId.Crossbow && !LoadsSingly(gun);

        internal static (AudioCue Near, AudioCue Away) Fire(WeaponId gun) => gun switch
        {
            WeaponId.Pistol => (AudioCue.PistolFire, AudioCue.PistolFireFar),
            WeaponId.Rifle => (AudioCue.RifleFire, AudioCue.RifleFireFar),
            WeaponId.Smg => (AudioCue.SmgFire, AudioCue.SmgFireFar),
            WeaponId.Carbine => (AudioCue.CarbineFire, AudioCue.CarbineFireFar),
            WeaponId.Sniper => (AudioCue.SniperFire, AudioCue.SniperFireFar),
            WeaponId.Lmg => (AudioCue.LmgFire, AudioCue.LmgFireFar),
            WeaponId.Sawed => (AudioCue.SawedFire, AudioCue.SawedFireFar),
            WeaponId.Launcher => (AudioCue.LauncherFire, AudioCue.LauncherFireFar),
            // Out of earshot before it would need another sound.
            WeaponId.Crossbow => (AudioCue.CrossbowFire, AudioCue.CrossbowFire),
            WeaponId.Revolver => (AudioCue.RevolverFire, AudioCue.RevolverFireFar),
            _ => (AudioCue.ShotgunFire, AudioCue.ShotgunFireFar)
        };

        internal static (AudioCue Swing, AudioCue Hit) Blow(WeaponId blade) =>
            blade == WeaponId.Axe ? (AudioCue.AxeSwing, AudioCue.AxeHit) : (AudioCue.MacheteSwing, AudioCue.MacheteHit);

        internal static AudioCue Reload(WeaponId gun) => gun switch
        {
            WeaponId.Pistol => AudioCue.PistolReload,
            WeaponId.Rifle => AudioCue.RifleReload,
            WeaponId.Smg => AudioCue.SmgReload,
            WeaponId.Carbine => AudioCue.CarbineReload,
            WeaponId.Sniper => AudioCue.SniperReload,
            WeaponId.Lmg => AudioCue.LmgReload,
            WeaponId.Launcher => AudioCue.LauncherReload,
            WeaponId.Crossbow => AudioCue.CrossbowReload,
            WeaponId.Revolver => AudioCue.RevolverReload,
            // Shotgun and Sawed: one shell after the other.
            _ => AudioCue.ShotgunReloadStart
        };

        private bool TakeImpact(int shooter) => shooter < 0 || shooter >= _impacts.Length || _impacts[shooter]++ < ImpactsPerShot;

        private Vector3 Hands(int id) => _audio.View.Survivor(id).Position + Vector3.up * 1.3f;
    }
}
