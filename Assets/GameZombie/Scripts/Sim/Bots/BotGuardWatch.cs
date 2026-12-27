using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What one bot does about a guard on his round. Nobody shoots at zombies near him that have not noticed the team, until a
    /// player does. Whoever could stand in his light ducks. Whoever has him in view keeps the gun on him: he does not get far
    /// with his whistle then. Without a player the bots do not wait for that; they shoot together as soon as enough of them aim.
    /// </summary>
    internal sealed class BotGuardWatch
    {
        /// <summary>It ducks a little before the light could reach it, and stays down for a moment.</summary>
        private const float DuckMargin = 4f, DuckSeconds = 1.5f;
        /// <summary>Once they have begun to shoot they see it through.</summary>
        private const float CommitSeconds = 4f;
        private const float FullEnough = 75f;
        private const float EyeHeight = 1.6f;

        private readonly BotSquad _squad;
        private readonly BotConfig _config;
        private readonly int _id;
        private int _playerShots = -1;
        private uint _loudUntil, _duckUntil, _committedUntil, _coveredSince, _alertedSince;
        private bool _open, _inRange, _together;

        public BotGuardWatch(BotSquad squad, BotConfig config, int id)
        {
            _squad = squad;
            _config = config;
            _id = id;
        }

        /// <summary>The zombie slot of the nearest guard who has not noticed anybody yet, or -1.</summary>
        public int Slot { get; private set; } = -1;
        /// <summary>Its position when the bot last thought about him.</summary>
        private Vector3 _position;

        /// <summary>He is there and nobody has broken the silence.</summary>
        public bool IsQuiet { get; private set; }
        public bool Ducks { get; private set; }
        /// <summary>Within the reach of its gun, and nothing in between.</summary>
        public bool HasHim => Slot >= 0 && _open && _inRange;
        /// <summary>Whoever leads goes no further: one more step and his light could find it.</summary>
        public bool IsInTheWay { get; private set; }
        /// <summary>The leader can see him and this bot cannot: next to the leader it could.</summary>
        public bool NeedsLine { get; private set; }

        /// <summary>Once every time the bot thinks, before it looks for something to shoot at.</summary>
        public void Decide(IMatchView view, in SurvivorState self, float fireRange)
        {
            uint now = view.Match.Tick;
            Find(view, self);
            if (Slot < 0)
            {
                IsQuiet = Ducks = IsInTheWay = NeedsLine = _open = _together = false;
                _committedUntil = 0u;
                _playerShots = -1;
                return;
            }
            int shots = PlayerShots(view);
            if (_playerShots >= 0 && shots > _playerShots) _loudUntil = now + SimTime.ToTicks(_config.botGuardLoudSeconds);
            _playerShots = shots;
            IsQuiet = now >= _loudUntil;

            Vector3 eye = SurvivorGeometry.EyePosition(self, view.Config.Survivor), his = _position + Vector3.up * EyeHeight;
            float distance = Vector3.Distance(_position, self.Position);
            bool near = distance <= view.Config.Specials.guardSightRange + DuckMargin;
            _open = _squad.World.HasLineOfSight(eye, his);
            _inRange = distance <= Mathf.Min(fireRange, _config.botGuardShotRange);
            IsInTheWay = _open && near;
            if (_open && near) _duckUntil = now + SimTime.ToTicks(DuckSeconds);
            Ducks = now < _duckUntil;
            bool alone = _squad.Board.HumanId < 0;
            NeedsLine = alone && !_open && LeaderSees(view, his);
            if (alone && HasHim && EnoughAim(view, now)) _committedUntil = now + SimTime.ToTicks(CommitSeconds);
            _together = now < _committedUntil;
        }

        private void Find(IMatchView view, in SurvivorState self)
        {
            Slot = -1;
            float best = float.MaxValue;
            for (int index = 0; index < view.Specials.Capacity; index++)
            {
                ref readonly SpecialState special = ref view.Specials.Get(index);
                if (special.Kind != SpecialKind.Guard || special.Phase != SpecialPhase.Patrol) continue;
                Vector3 position = view.Zombies.Get(special.Slot).Position;
                float distance = (position - self.Position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                Slot = special.Slot;
                _position = position;
            }
        }

        private static int PlayerShots(IMatchView view)
        {
            int shots = 0;
            for (int id = 0; id < view.SurvivorCount; id++) if (view.Survivor(id).IsHuman) shots += view.Survivor(id).Stats.ShotsFired;
            return shots;
        }

        private bool LeaderSees(IMatchView view, Vector3 his)
        {
            int leader = _squad.Board.LeaderId;
            return leader >= 0 && leader != _id && _squad.World.HasLineOfSight(SurvivorGeometry.EyePosition(view.Survivor(leader), view.Config.Survivor), his);
        }

        /// <summary>Before it begins it fills up its magazine, and then it does not stop for that.</summary>
        public float TopUpPercent => Slot < 0 || _together ? 0f : FullEnough;

        /// <summary>A few of them, or after a while whoever has him.</summary>
        private bool EnoughAim(IMatchView view, uint now)
        {
            if (_squad.Board.AimedAt[_id] != Slot || _coveredSince == 0u || view.Survivor(_id).Reloading) return false;
            float covered = SimTime.ToSeconds(now - _coveredSince);
            if (covered >= _config.botGuardPatience) return true;
            int aiming = 0, able = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (view.Survivor(id).Life == LifeState.Healthy) able++;
                if (_squad.Board.AimedAt[id] == Slot && !view.Survivor(id).Reloading) aiming++;
            }
            return covered >= _config.botAimSettleSeconds && aiming >= Mathf.Min(_config.botGuardShooters, able);
        }

        /// <summary>A zombie that has not noticed anybody is left alone near him.</summary>
        public bool Spares(in ZombieState zombie) => IsQuiet && zombie.TargetSurvivorId < 0 &&
            (zombie.Position - _position).sqrMagnitude <= _config.botGuardQuietRange * _config.botGuardQuietRange;

        /// <summary>Whether a whistle from here would tell him everything.</summary>
        public bool WouldHear(IMatchView view, in SurvivorState self) => Slot >= 0 &&
            HordeData.FlatDistance(_position, self.Position) <= CardRules.VoiceRadius(view, _id, VoiceLoudness.Shout) * view.Config.Specials.guardVoiceScale;

        /// <summary>Asked for zombies the squad leaves alone: what it agreed on may be a moment old.</summary>
        public static bool IsAlerted(IMatchView view, int slot)
        {
            int index = view.Specials.IndexOf(slot);
            return index >= 0 && view.Specials.Get(index).Phase == SpecialPhase.Alerted;
        }

        /// <summary>Every step while the gun is on him. It may be fired as soon as he has noticed somebody, or when all of them are ready.</summary>
        public bool MayShoot(IMatchView view, int slot)
        {
            uint now = view.Match.Tick;
            if (view.Specials.Get(view.Specials.IndexOf(slot)).Phase == SpecialPhase.Patrol && view.Zombies.Get(slot).Mode != ZombieMode.Stagger)
            {
                // Whoever has begun to shoot does not stop to look what he does about it.
                _alertedSince = _together ? System.Math.Max(1u, now - System.Math.Min(now, SimTime.ToTicks(_config.botGuardReaction))) : 0u;
                return _together;
            }
            if (_alertedSince == 0u) _alertedSince = now;
            return now - _alertedSince >= SimTime.ToTicks(_config.botGuardReaction);
        }

        /// <summary>The gun goes onto him, or off him.</summary>
        public void Cover(IMatchView view, bool covers)
        {
            if (!covers) _coveredSince = _alertedSince = 0u;
            else if (_coveredSince == 0u) _coveredSince = view.Match.Tick;
        }
    }
}
