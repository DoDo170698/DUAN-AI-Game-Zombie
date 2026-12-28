using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The part of one bot in the work on a special zombie.</summary>
    internal enum BotRole : byte { None, Watcher, Shover, SpeakerShooter }

    /// <summary>How the bots treat a zombie. All but the first are for special ones.</summary>
    internal enum BotStance : byte
    {
        Ordinary,
        /// <summary>Taken for a real mannequin.</summary>
        Overlook,
        /// <summary>Protected, and somebody is at work on it: no shot is worth it.</summary>
        HoldFire,
        /// <summary>The same, and harmless as long as somebody looks at it.</summary>
        Frozen,
        /// <summary>Protected, but nobody is there to change that: shoot the body.</summary>
        Body,
        /// <summary>One good hit on the head is enough.</summary>
        Head,
        /// <summary>Its shell is cracked for a moment, or something else makes it worth more than the others.</summary>
        Soft,
        /// <summary>A porter: what it carries comes first, the nearer basket before the other one.</summary>
        Baskets
    }

    /// <summary>
    /// Shares the work on special zombies out among the bots: who pushes, who keeps an eye on a mannequin, who shoots the
    /// speaker. One bot per role and zombie, at most one role per bot. Everybody else only learns how to treat the zombie.
    /// </summary>
    internal sealed class BotRoles
    {
        /// <summary>A zombie nobody has noticed for this long is nobody's work any more.</summary>
        private const float MemorySeconds = 3f;
        /// <summary>A role changes hands only when somebody else is this much better placed.</summary>
        private const float HolderBonus = 2f;
        // Metres added for bots that are needed elsewhere.
        private const float LeaderPenalty = 4f, GuardPenalty = 6f, WeakPenalty = 5f;
        private const float SeesBonus = 5f, OpenBonus = 8f;
        private const float DetourFactor = 1.6f;
        /// <summary>So much of the charge of a cable is left once the bot runs.</summary>
        private const float ChargeShare = 0.8f;
        private const float ChestHeight = 1.15f;
        /// <summary>A player shoots at a basket when it is this close to the middle of his picture. It stays his for so long after the shot.</summary>
        private const float BasketAngle = 5f, BasketSeconds = 3f;

        /// <summary>What the team knows about one special zombie.</summary>
        private struct Case
        {
            public bool Open, Known;
            public ushort Slot, Generation;
            public SpecialPhase Phase;
            public uint PhaseSince, KnownSince, NoticedAt, BasketAt;
        }

        private readonly IMatchView _view;
        private readonly BotSquad _squad;
        private readonly BotSquadBoard _board;
        private readonly BotConfig _config;
        private readonly Case[] _cases;
        /// <summary>By survivor: the shots he had fired when the squad thought last, and whether he has fired since.</summary>
        private readonly int[] _shots;
        private readonly bool[] _fires;

        public BotRoles(IMatchView view, BotSquad squad)
        {
            _view = view;
            _squad = squad;
            _board = squad.Board;
            _config = view.Config.Bot;
            _cases = new Case[view.Specials.Capacity];
            _shots = new int[view.SurvivorCount];
            _fires = new bool[view.SurvivorCount];
        }

        /// <summary>Runs with the plan of the squad, after it is clear who revives and who guards.</summary>
        public void Tick()
        {
            _board.SpecialsAround = false;
            for (int id = 0; id < _shots.Length; id++)
            {
                int fired = _view.Survivor(id).Stats.ShotsFired;
                _fires[id] = fired != _shots[id];
                _shots[id] = fired;
            }
            for (int index = 0; index < _cases.Length; index++) Update(index);
            if (!_board.SpecialsAround) return;
            for (int id = 0; id < _view.SurvivorCount; id++)
                if (_board.Role[id] != BotRole.None && !IsAvailable(id)) _board.DropRole(id);
            for (int index = 0; index < _cases.Length; index++) if (NeedsPush(index)) Assign(index, BotRole.Shover);
            for (int index = 0; index < _cases.Length; index++) if (NeedsWatcher(index)) Assign(index, BotRole.Watcher);
            for (int index = 0; index < _cases.Length; index++) if (NeedsShooter(index)) Assign(index, BotRole.SpeakerShooter);
            for (int index = 0; index < _cases.Length; index++) if (_cases[index].Open) _board.Stances[_cases[index].Slot] = StanceOf(index);
        }

        // What is there ---------------------------------------------------------------------------------------------------

        private void Update(int index)
        {
            ref readonly SpecialState special = ref _view.Specials.Get(index);
            ref Case known = ref _cases[index];
            if (known.Open && (special.Kind == SpecialKind.None || special.Slot != known.Slot || special.Generation != known.Generation))
            {
                _board.Stances[known.Slot] = BotStance.Ordinary;
                DropRoles(index);
                known = default;
            }
            if (special.Kind == SpecialKind.None) return;
            _board.SpecialsAround = true;
            uint now = _view.Match.Tick;
            if (!known.Open || known.Phase != special.Phase)
            {
                known.Open = true;
                known.Slot = special.Slot;
                known.Generation = special.Generation;
                known.Phase = special.Phase;
                known.PhaseSince = now;
            }
            if (special.Revealed && IsNoticed(special))
            {
                if (!known.Known) known.KnownSince = now;
                known.Known = true;
                known.NoticedAt = now;
            }
            _board.Understood[index] = known.Known && LastedFor(known.KnownSince, _config.botSpecialReaction);
            if (special.Kind == SpecialKind.Porter) NoteBasket(index, special);
        }

        /// <summary>The bots leave the basket to him that a player has chosen, and take the other one.</summary>
        private void NoteBasket(int index, in SpecialState porter)
        {
            ref int taken = ref _board.PlayersBasket[index];
            if (taken >= 0 && (LastedFor(_cases[index].BasketAt, BasketSeconds) || PorterBaskets.Health(porter, taken) <= 0)) taken = BotSquadBoard.None;
            ref readonly ZombieState zombie = ref _view.Zombies.Get(porter.Slot);
            for (int id = 0; id < _view.SurvivorCount; id++)
            {
                ref readonly SurvivorState player = ref _view.Survivor(id);
                if (!player.IsHuman || !_fires[id]) continue;
                Vector3 eye = SurvivorGeometry.EyePosition(player, _view.Config.Survivor), look = SurvivorGeometry.Forward(player.Yaw, player.Pitch);
                float nearest = BasketAngle;
                for (int basket = 0; basket < PorterBaskets.Count; basket++)
                {
                    float angle = Vector3.Angle(look, PorterBaskets.Center(zombie.Position, zombie.Yaw, porter, basket, _view.Config.Specials) - eye);
                    if (PorterBaskets.Health(porter, basket) <= 0 || angle >= nearest) continue;
                    nearest = angle;
                    taken = basket;
                    _cases[index].BasketAt = _view.Match.Tick;
                }
            }
        }

        /// <summary>One bot sees or hears it, and the whole team knows.</summary>
        private bool IsNoticed(in SpecialState special)
        {
            if (special.Watchers != 0) return true;
            Vector3 position = PositionOf(special);
            for (int id = 0; id < _view.SurvivorCount; id++)
            {
                ref readonly SurvivorState bot = ref _view.Survivor(id);
                if (bot.IsHuman || bot.Life == LifeState.Dead) continue;
                Vector3 offset = position - bot.Position;
                float distance = offset.magnitude;
                if (distance > _config.botViewRange) continue;
                float side = Mathf.Abs(Mathf.DeltaAngle(bot.Yaw, Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg));
                if ((distance <= _config.botHearingRange * RunRules.HearingScale(_view) || side <= _config.botViewAngle * 0.5f) && Sees(bot, position)) return true;
            }
            return false;
        }

        private bool Sees(in SurvivorState bot, Vector3 position) => _squad.World.HasLineOfSight(
            SurvivorGeometry.EyePosition(bot, _view.Config.Survivor), position + Vector3.up * ChestHeight);

        private Vector3 PositionOf(in SpecialState special) => _view.Zombies.Get(special.Slot).Position;

        private bool LastedFor(uint since, float seconds) => _view.Match.Tick - since >= SimTime.ToTicks(seconds);

        // What it needs ---------------------------------------------------------------------------------------------------

        private bool IsKnown(int index) => _cases[index].Known && !LastedFor(_cases[index].NoticedAt, MemorySeconds) && !_board.BoardNow;

        private bool NeedsPush(int index)
        {
            ref readonly SpecialState special = ref _view.Specials.Get(index);
            // There is no time to think about a cable.
            bool needed = IsKnown(index) && (special.Kind == SpecialKind.Cable
                ? special.Phase == SpecialPhase.Windup
                : _board.Understood[index] && (special.Kind == SpecialKind.Mannequin || (special.Kind == SpecialKind.Helmet && _cases[index].Phase == SpecialPhase.Active)));
            if (!needed) DropRole(index, BotRole.Shover);
            return needed;
        }

        /// <summary>Only a player can hold it as long as there is one, so no bot stands around for it.</summary>
        private bool NeedsWatcher(int index)
        {
            bool needed = IsKnown(index) && _view.Specials.Get(index).Kind == SpecialKind.Mannequin && _board.HumanId < 0;
            if (!needed) DropRole(index, BotRole.Watcher);
            return needed;
        }

        private bool NeedsShooter(int index)
        {
            bool needed = IsKnown(index) && _board.Understood[index] && _view.Specials.Get(index).Kind == SpecialKind.Speaker &&
                          _cases[index].Phase == SpecialPhase.Active;
            if (!needed) DropRole(index, BotRole.SpeakerShooter);
            return needed;
        }

        private BotStance StanceOf(int index)
        {
            ref readonly SpecialState special = ref _view.Specials.Get(index);
            ref Case known = ref _cases[index];
            // Something keeps the bots from doing it the right way: whatever hurts it will do.
            bool late = known.Known && LastedFor(known.KnownSince, _config.botSpecialPatience);
            switch (special.Kind)
            {
                case SpecialKind.Helmet:
                    if (special.Phase == SpecialPhase.Broken)
                        return LastedFor(known.PhaseSince, _config.botHelmetWaitSeconds) ? BotStance.Head : BotStance.HoldFire;
                    bool waits = !_board.Understood[index] || _board.HolderOf(index, BotRole.Shover) >= 0 || !IsClose(PositionOf(special));
                    return waits && !late ? BotStance.HoldFire : BotStance.Body;
                case SpecialKind.Speaker:
                    return special.Phase == SpecialPhase.Active && !late && AnyRifle() ? BotStance.HoldFire : BotStance.Ordinary;
                case SpecialKind.Guard:
                    // Leave him to his round, but never let him finish his whistle.
                    return special.Phase == SpecialPhase.Patrol ? BotStance.HoldFire : special.Phase == SpecialPhase.Alerted ? BotStance.Soft : BotStance.Ordinary;
                case SpecialKind.Cable:
                    // The current comes out of a dying one by itself.
                    if (special.Phase == SpecialPhase.Dying) return BotStance.Overlook;
                    return special.Phase == SpecialPhase.Windup || _board.Understood[index] ? BotStance.Soft : BotStance.Ordinary;
                case SpecialKind.Porter:
                    if (special.Phase == SpecialPhase.Broken) return BotStance.Ordinary;
                    return late ? BotStance.Body : _board.Understood[index] ? BotStance.Baskets : BotStance.HoldFire;
                // Only his speakers can be hurt, and BotBossRoles says when.
                case SpecialKind.Showman: return BotStance.HoldFire;
                default:
                    if (!special.Revealed) return BotStance.Overlook;
                    if (special.Phase == SpecialPhase.Cracked) return BotStance.Soft;
                    if (special.Watchers != 0) return BotStance.Frozen;
                    return late ? BotStance.Body : BotStance.HoldFire;
            }
        }

        private bool AnyRifle()
        {
            for (int id = 0; id < _view.SurvivorCount; id++) if (IsAvailable(id) && HasRifle(_view.Survivor(id))) return true;
            return false;
        }

        private static bool HasRifle(in SurvivorState bot) => bot.Primary.Id.Like() == WeaponId.Rifle && bot.Primary.Magazine + bot.Primary.Reserve > 0;

        /// <summary>Close enough to somebody that a bot should have started to deal with it.</summary>
        private bool IsClose(Vector3 position)
        {
            for (int id = 0; id < _view.SurvivorCount; id++)
                if (_view.Survivor(id).Life != LifeState.Dead && HordeData.FlatDistance(_view.Survivor(id).Position, position) <= _config.botHelmetRange) return true;
            return false;
        }

        // Who does it -----------------------------------------------------------------------------------------------------

        private bool IsAvailable(int id)
        {
            ref readonly SurvivorState bot = ref _view.Survivor(id);
            if (bot.IsHuman || bot.Life != LifeState.Healthy || bot.Action != HoldAction.None || _board.ReviveTarget[id] >= 0 || _squad.Boss.IsTiedUp(id)) return false;
            return _board.AnchorId < 0 || HordeData.FlatDistance(bot.Position, _view.Survivor(_board.AnchorId).Position) <= _squad.LeashOf(id);
        }

        private void Assign(int index, BotRole role)
        {
            ref readonly SpecialState special = ref _view.Specials.Get(index);
            Vector3 position = PositionOf(special);
            float range = role == BotRole.SpeakerShooter ? _config.botFireRangeRifle
                : special.Kind == SpecialKind.Helmet ? _config.botHelmetRange
                // As far as somebody can run before it is ready.
                : special.Kind == SpecialKind.Cable ? _view.Config.Survivor.shoveRange + _view.Config.Survivor.sprintSpeed * special.PhaseLeft * ChargeShare : _config.botMannequinRange;
            int holder = _board.HolderOf(index, role), best = BotSquadBoard.None;
            float lowest = float.MaxValue;
            for (int id = 0; id < _view.SurvivorCount; id++)
            {
                // A watcher may become the one who pushes, but nobody leaves the work on another zombie.
                if (!IsAvailable(id) || (_board.Role[id] != BotRole.None && _board.RoleTarget[id] != index) ||
                    (role != BotRole.Shover && _board.Role[id] == BotRole.Shover)) continue;
                float cost = HordeData.FlatDistance(_view.Survivor(id).Position, position);
                if (cost > range) continue;
                cost += Penalty(id) - (id == holder ? HolderBonus : 0f);
                if (role != BotRole.Shover) cost -= LineBonus(id, role, special, position);
                // The way is only searched once, a line of sight can be lost at any time.
                bool keeps = id == holder && role == BotRole.Shover;
                if (cost < lowest && (keeps || CanDo(id, role, position, range)))
                {
                    lowest = cost;
                    best = id;
                }
            }
            if (best == holder) return;
            DropRole(index, role);
            if (best >= 0) _board.GiveRole(best, role, index);
        }

        private float Penalty(int id) =>
            (id == _board.LeaderId ? LeaderPenalty : 0f) + (_board.GuardTarget[id] >= 0 ? GuardPenalty : 0f) +
            (_view.Survivor(id).Health < _config.botHealSelfHealth ? WeakPenalty : 0f);

        /// <summary>Whoever already has it in view, or can hit the speaker from where it stands.</summary>
        private float LineBonus(int id, BotRole role, in SpecialState special, Vector3 position)
        {
            if (role == BotRole.Watcher) return (special.Watchers & (1 << id)) != 0 ? SeesBonus : 0f;
            Vector3 eye = SurvivorGeometry.EyePosition(_view.Survivor(id), _view.Config.Survivor);
            return SpeakerBox.IsOpenTo(eye, position, _view.Zombies.Get(special.Slot).Yaw, _view.Config) ? OpenBonus : 0f;
        }

        private bool CanDo(int id, BotRole role, Vector3 position, float range)
        {
            ref readonly SurvivorState bot = ref _view.Survivor(id);
            switch (role)
            {
                case BotRole.Shover: return _squad.TryPathLength(bot.Position, position, out float length) && length <= range * DetourFactor;
                case BotRole.Watcher: return Sees(bot, position);
                default: return HasRifle(bot) && Sees(bot, position);
            }
        }

        private void DropRole(int index, BotRole role)
        {
            int holder = _board.HolderOf(index, role);
            if (holder >= 0) _board.DropRole(holder);
        }

        private void DropRoles(int index)
        {
            for (int id = 0; id < _view.SurvivorCount; id++) if (_board.RoleTarget[id] == index) _board.DropRole(id);
        }
    }
}
