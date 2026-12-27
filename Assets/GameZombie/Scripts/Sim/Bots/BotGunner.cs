using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>One bot's eyes and gun: who is dangerous, whom to shoot, where the aim points and when to pull the trigger.</summary>
    internal sealed class BotGunner
    {
        private const float ChestHeight = 1.15f, HeadHeight = 1.64f;
        private const float AimTolerance = 0.4f, CloseAimTolerance = 4f, CloseRange = 3f;
        private const float AdsMinDistance = 6f, BladeAimTolerance = 25f, MinSwitchSeconds = 1.5f;

        private readonly BotSquad _squad;
        private readonly BotConfig _config;
        private readonly BotGuardWatch _guard;
        private readonly int _id;
        private int _target = -1, _burstLeft, _shotsSeen;
        /// <summary>The guard it keeps its gun on without shooting, or -1.</summary>
        private int _covered = -1;
        /// <summary>C16: the special zombie it only holds its lamp on, or -1.</summary>
        private int _lit = -1;
        /// <summary>The basket it aims at while its target is a porter, or -1.</summary>
        private int _basket = -1;
        private ushort _targetGeneration;
        private float _reactionLeft, _settleTime, _pauseLeft, _switchAge, _lostTime = 10f;
        private Vector2 _error;
        private bool _aimAtHead, _firePressed;
        private float _sectorYaw, _sectorHalf = 180f;
        /// <summary>Zombies that somebody points at: those this bot was called to, then the others.</summary>
        private readonly int[] _marked;
        private int _calledCount, _markedCount;
        /// <summary>Beyond every other score.</summary>
        private const float CallBonus = 1000f;
        /// <summary>At a zombie somebody calls out it also shoots from a little further away.</summary>
        private const float CallReach = 1.4f;

        public BotGunner(BotSquad squad, BotConfig config, BotGuardWatch guard, int id)
        {
            _squad = squad;
            _config = config;
            _guard = guard;
            _id = id;
            _marked = new int[squad.Board.Role.Length];
        }

        /// <summary>Direction the barrel really points in, without recoil.</summary>
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public bool HasTarget => _target >= 0;
        public int Target => _target;

        // Threats of the last look around. Chasers are zombies that hunt anyone.
        public float NearestChaser { get; private set; }
        public float NearestZombie { get; private set; }
        public Vector3 NearestChaserPosition { get; private set; }
        public int ChasersClose { get; private set; }
        public int ZombiesInDangerRadius { get; private set; }

        public void Begin(in SurvivorState self)
        {
            Yaw = self.Yaw + self.RecoilYaw;
            Pitch = self.Pitch + self.RecoilPitch;
            _shotsSeen = self.Stats.ShotsFired;
        }

        /// <summary>Until told otherwise it only aims at zombies this close to a direction. Zero leaves nothing to shoot at.</summary>
        public void KeepWithin(float yaw, float halfAngle)
        {
            _sectorYaw = yaw;
            _sectorHalf = halfAngle;
        }

        public void LookAround(IMatchView view, in SurvivorState self, bool onlySelfDefense, ref SimRandom random)
        {
            _lit = -1;
            NearestChaser = NearestZombie = float.MaxValue;
            ChasersClose = 0;
            ZombiesInDangerRadius = 0;
            float range = FireRange(view, self);
            if (onlySelfDefense) range = Mathf.Min(range, _config.botSelfDefenseRange);
            ReadMarks(view, self);
            Vector3 eye = SurvivorGeometry.EyePosition(self, view.Config.Survivor);
            int best = -1;
            float bestScore = float.MinValue, currentScore = float.MinValue;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                BotStance stance = _squad.Board.Stances[slot];
                if (stance == BotStance.Overlook) continue;
                if (stance == BotStance.HoldFire && BotGuardWatch.IsAlerted(view, slot)) stance = BotStance.Soft;
                float distance = Vector3.Distance(zombie.Position, self.Position);
                NearestZombie = Mathf.Min(NearestZombie, distance);
                if (distance <= _config.botDangerRadius) ZombiesInDangerRadius++;
                if (zombie.TargetSurvivorId >= 0 && stance != BotStance.Frozen)
                {
                    if (distance <= _config.botSelfDefenseRange) ChasersClose++;
                    if (distance < NearestChaser)
                    {
                        NearestChaser = distance;
                        NearestChaserPosition = zombie.Position;
                    }
                }
                int mark = _markedCount > 0 ? System.Array.IndexOf(_marked, slot, 0, _markedCount) : -1;
                bool called = mark >= 0 && mark < _calledCount && !onlySelfDefense && MayObey(view, slot);
                if (distance > (called ? range * CallReach : range) || !InSector(zombie.Position, self.Position) || !called && _guard.Spares(zombie)) continue;
                float score = Score(view, zombie, slot, distance, range);
                if (called) score += CallBonus;
                else if (stance != BotStance.Ordinary && !Judge(view, zombie, slot, stance, eye, ref score)) continue;
                else if (mark >= 0) score += _config.botMarkBonus;
                bool isCurrent = slot == _target && zombie.Generation == _targetGeneration;
                if (score <= bestScore && !isCurrent) continue;
                // Whoever is told where it is does not have to notice it.
                if (!called && !Notices(view, zombie.Position, self.Position, distance) || !CanSee(eye, zombie.Position)) continue;
                if (isCurrent) currentScore = score;
                if (score <= bestScore) continue;
                bestScore = score;
                best = slot;
            }

            if (!onlySelfDefense && _squad.Boss.ShootsSpeaker(self, eye, range, ChasersClose))
            {
                if (!_squad.Boss.IsHim(_target)) SetTarget(view, _squad.Boss.Slot, ref random);
                return;
            }
            if (best < 0 && !onlySelfDefense) _lit = ToLight(view, self, eye);
            if (_lit >= 0)
            {
                StopCovering(view);
                if (_target != _lit || view.Zombies.Get(_lit).Generation != _targetGeneration) SetTarget(view, _lit, ref random);
                return;
            }
            if (best < 0)
            {
                Cover(view, self, onlySelfDefense, ref random);
                return;
            }
            bool keep = currentScore > float.MinValue && bestScore <= currentScore + _config.botTargetSwitchMargin;
            if (!keep) SetTarget(view, best, ref random);
            _basket = _squad.Board.Stances[_target] == BotStance.Baskets ? BasketOf(view, _target, eye) : -1;
            if (_covered != _target || !BotGuardWatch.IsAlerted(view, _target)) StopCovering(view);
        }

        /// <summary>C16: nothing to shoot at, but the others are busy with a special zombie that its lamp could slow down. -1 for none.</summary>
        private int ToLight(IMatchView view, in SurvivorState self, Vector3 eye)
        {
            if (!CardRules.Has(view, _id, CardId.C16)) return -1;
            int nearest = -1;
            float best = view.Config.Cards.lampRange;
            for (int index = 0; index < view.Specials.Capacity; index++)
            {
                ref readonly SpecialState special = ref view.Specials.Get(index);
                // A guard on his round has noticed nobody, and the lamp would change that.
                if (!CardRules.MayDazzle(special) || special.Phase == SpecialPhase.Patrol) continue;
                Vector3 position = view.Zombies.Get(special.Slot).Position;
                float distance = Vector3.Distance(position, self.Position);
                if (distance >= best || !InSector(position, self.Position) || !IsWanted(special.Slot) || !CanSee(eye, position)) continue;
                best = distance;
                nearest = special.Slot;
            }
            return nearest;
        }

        /// <summary>Somebody else aims at it or points at it.</summary>
        private bool IsWanted(int slot) => _squad.Board.AimedAtBy(slot, _id) > 0 || _markedCount > 0 && System.Array.IndexOf(_marked, slot, 0, _markedCount) >= 0;

        /// <summary>Nothing to shoot at: then the gun goes onto a guard, if there is one in front of it.</summary>
        private void Cover(IMatchView view, in SurvivorState self, bool onlySelfDefense, ref SimRandom random)
        {
            if (onlySelfDefense || !_guard.HasHim || !InSector(view.Zombies.Get(_guard.Slot).Position, self.Position))
            {
                StopCovering(view);
                SetTarget(view, -1, ref random);
                return;
            }
            if (_covered == _guard.Slot && _target == _covered) return;
            _covered = _guard.Slot;
            SetTarget(view, _covered, ref random);
            _guard.Cover(view, true);
        }

        private void StopCovering(IMatchView view)
        {
            _covered = -1;
            _guard.Cover(view, false);
        }

        /// <summary>A call reaches whoever stands near the one who makes it. For the others it is a finger pointing somewhere.</summary>
        private void ReadMarks(IMatchView view, in SurvivorState self)
        {
            _calledCount = _markedCount = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int id = 0; id < view.SurvivorCount; id++)
                {
                    ref readonly MarkState mark = ref view.Marks.Of(id);
                    if (mark.Kind != MarkKind.Zombie || view.Zombies.Get(mark.Slot).Generation != mark.Generation) continue;
                    bool called = mark.Called && (view.Survivor(id).Position - self.Position).sqrMagnitude <= _config.botCallRange * _config.botCallRange;
                    if (called != (pass == 0)) continue;
                    _marked[_markedCount++] = mark.Slot;
                    if (called) _calledCount++;
                }
        }

        /// <summary>A mannequin cannot be shot, whoever says so, and the boss has a part for every bot already.</summary>
        private static bool MayObey(IMatchView view, int slot)
        {
            int index = view.Specials.IndexOf(slot);
            if (index < 0) return true;
            SpecialKind kind = view.Specials.Get(index).Kind;
            return kind != SpecialKind.Mannequin && kind != SpecialKind.Showman;
        }

        private bool InSector(Vector3 zombie, Vector3 self) => _sectorHalf >= 180f ||
            (_sectorHalf > 0f && Mathf.Abs(Mathf.DeltaAngle(_sectorYaw, Mathf.Atan2(zombie.x - self.x, zombie.z - self.z) * Mathf.Rad2Deg)) <= _sectorHalf);

        /// <summary>False when a shot at a special zombie would be wasted; a weak spot that is open comes before most others.</summary>
        private bool Judge(IMatchView view, in ZombieState zombie, int slot, BotStance stance, Vector3 eye, ref float score)
        {
            if (stance == BotStance.Body) return true;
            bool open = stance == BotStance.Head || stance == BotStance.Soft || (stance == BotStance.Baskets && BasketOf(view, slot, eye) >= 0) ||
                        (ShootsSpeakerOf(view, slot) && SpeakerBox.IsOpenTo(eye, zombie.Position, zombie.Yaw, view.Config));
            if (open) score += _config.botWeakSpotBonus;
            return open;
        }

        private bool ShootsSpeakerOf(IMatchView view, int slot) =>
            _squad.Board.Role[_id] == BotRole.SpeakerShooter && view.Specials.Get(_squad.Board.RoleTarget[_id]).Slot == slot;

        /// <summary>The nearer one of the two if it can be hit from here, otherwise the other one. -1 for none: what a player shoots at is his.</summary>
        private int BasketOf(IMatchView view, int slot, Vector3 eye)
        {
            int index = view.Specials.IndexOf(slot);
            if (index < 0) return -1;
            ref readonly SpecialState porter = ref view.Specials.Get(index);
            ref readonly ZombieState zombie = ref view.Zombies.Get(slot);
            SpecialConfig config = view.Config.Specials;
            int first = (PorterBaskets.Center(zombie.Position, zombie.Yaw, porter, 0, config) - eye).sqrMagnitude <= (PorterBaskets.Center(zombie.Position, zombie.Yaw, porter, 1, config) - eye).sqrMagnitude ? 0 : 1;
            int his = porter.PartHealth > 0 && porter.OtherPartHealth > 0 ? _squad.Board.PlayersBasket[index] : BotSquadBoard.None;
            for (int i = 0; i < PorterBaskets.Count; i++)
            {
                int basket = i == 0 ? first : 1 - first;
                if (basket != his && PorterBaskets.Health(porter, basket) > 0 && PorterBaskets.IsOpenTo(eye, zombie.Position, zombie.Yaw, porter, basket, view.Config)) return basket;
            }
            return -1;
        }

        public void Forget() => _target = -1;

        private void SetTarget(IMatchView view, int slot, ref SimRandom random)
        {
            if (slot >= 0)
            {
                // Swinging from one target to the next is not a new surprise.
                if (_target < 0 && _lostTime > 1f) _reactionLeft = random.Range(_config.botReactionMin, _config.botReactionMax);
                _targetGeneration = view.Zombies.Get(slot).Generation;
                _settleTime = 0f;
                if (_burstLeft <= 0) StartBurst(ref random);
                NewError(ref random);
            }
            _target = slot;
            _squad.Board.AimedAt[_id] = slot;
        }

        private float Score(IMatchView view, in ZombieState zombie, int slot, float distance, float range)
        {
            float score = _config.distanceWeight * (1f - distance / range) - _config.crowdPenalty * _squad.Board.AimedAtBy(slot, _id);
            int victim = zombie.TargetSurvivorId;
            if (victim < 0) return score;
            ref readonly SurvivorState survivor = ref view.Survivor(victim);
            bool threatens = zombie.Mode == ZombieMode.Attack ||
                             (survivor.Position - zombie.Position).sqrMagnitude < _config.botThreatNearDistance * _config.botThreatNearDistance;
            if (!threatens) return score;
            if (victim == _id) score += _config.attackingMeBonus;
            else if (survivor.Life == LifeState.Downed) score += _config.attackingDownedBonus;
            else if (survivor.IsHuman) score += _config.attackingHumanBonus;
            // Somebody has to look after the one who cannot turn around.
            else if (_squad.Board.Role[victim] == BotRole.Watcher) score += _config.attackingDownedBonus;
            return score;
        }

        private bool Notices(IMatchView view, Vector3 zombie, Vector3 self, float distance)
        {
            if (distance <= _config.botHearingRange * RunRules.HearingScale(view)) return true;
            if (distance > _config.botViewRange) return false;
            float yaw = Mathf.Atan2(zombie.x - self.x, zombie.z - self.z) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(Yaw, yaw)) <= _config.botViewAngle * 0.5f;
        }

        private bool CanSee(Vector3 eye, Vector3 feet) =>
            _squad.World.HasLineOfSight(eye, feet + Vector3.up * ChestHeight) || _squad.World.HasLineOfSight(eye, feet + Vector3.up * HeadHeight);

        public float FireRange(IMatchView view, in SurvivorState self)
        {
            WeaponId weapon = self.Active == WeaponSlot.Pistol ? self.Pistol.Id : self.Primary.Id;
            if (view.Config.Weapons[(int)weapon].IsMelee) return _config.botBladeKeepRange;
            float range = weapon == WeaponId.Rifle ? _config.botFireRangeRifle : weapon == WeaponId.Smg ? _config.botFireRangeSmg
                : weapon == WeaponId.Shotgun ? _config.botFireRangeShotgun : _config.botFireRangePistol;
            return CardRules.Has(view, _id, CardId.C05) ? range * _config.botMuffledRangeScale : range;
        }

        /// <summary>Turns toward a point or direction when there is nothing to shoot.</summary>
        public void LookToward(float yaw, float pitch, float dt) => LookToward(yaw, pitch, dt, _config.botTurnSpeed);

        public void LookToward(float yaw, float pitch, float dt, float degreesPerSecond)
        {
            float step = degreesPerSecond * dt;
            Yaw = Mathf.MoveTowardsAngle(Yaw, yaw, step);
            Pitch = Mathf.MoveTowards(Pitch, pitch, step);
        }

        /// <summary>Aims at the target and returns the trigger and sights for this tick.</summary>
        public CommandButtons Shoot(IMatchView view, in SurvivorState self, bool standing, float dt, ref SimRandom random)
        {
            _reactionLeft = Mathf.Max(0f, _reactionLeft - dt);
            _pauseLeft = Mathf.Max(0f, _pauseLeft - dt);
            _lostTime = _target >= 0 ? 0f : _lostTime + dt;
            if (self.Stats.ShotsFired != _shotsSeen) AfterShot(self, ref random);
            bool wasPressed = _firePressed;
            _firePressed = false;
            if (_target < 0) return CommandButtons.None;
            ref readonly ZombieState zombie = ref view.Zombies.Get(_target);
            if (zombie.Mode == ZombieMode.Inactive || zombie.Generation != _targetGeneration)
            {
                SetTarget(view, -1, ref random);
                return CommandButtons.None;
            }

            _settleTime += dt;
            Vector3 eye = SurvivorGeometry.EyePosition(self, view.Config.Survivor);
            BotStance stance = _squad.Board.Stances[_target];
            bool atBoss = _squad.Boss.IsHim(_target), atSpeaker = stance == BotStance.HoldFire && ShootsSpeakerOf(view, _target);
            int porter = stance == BotStance.Baskets && _basket >= 0 ? view.Specials.IndexOf(_target) : -1;
            bool atHead = stance == BotStance.Head || (_aimAtHead && stance == BotStance.Ordinary), atBasket = porter >= 0;
            Vector3 aim = atBoss ? _squad.Boss.SpeakerPoint - eye : atSpeaker
                ? SpeakerBox.AimPoint(zombie.Position, zombie.Yaw, view.Config.Specials) - eye : atBasket
                ? PorterBaskets.Center(zombie.Position, zombie.Yaw, view.Specials.Get(porter), _basket, view.Config.Specials) - eye
                : zombie.Position + Vector3.up * (atHead ? HeadHeight : ChestHeight) - eye;
            float distance = aim.magnitude;
            bool covers = _target == _covered;
            float sigma = _config.botAimSigma * (atSpeaker || atBasket || atBoss || covers ? _config.botCarefulSigmaMultiplier : 1f) *
                          Mathf.Lerp(_config.botFirstShotSigmaMultiplier, 1f, _settleTime / _config.botAimSettleSeconds) *
                          (standing ? 1f : _config.botMovingSigmaMultiplier);
            float yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg + _error.x * sigma;
            float pitch = -Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg + _error.y * sigma;
            LookToward(yaw, pitch, dt);
            // On the way somewhere the lamp would only hold it up.
            if (_target == _lit) return standing ? CommandButtons.Aim : CommandButtons.None;
            WeaponState weapon = self.Active == WeaponSlot.Pistol ? self.Pistol : self.Primary;
            WeaponConfig config = view.Config.Weapons[(int)weapon.Id];
            if (config.IsMelee)
                return !covers && _reactionLeft <= 0f && self.EquipLeft <= 0f && weapon.Cooldown <= SimTime.TickSeconds && Mathf.Abs(Mathf.DeltaAngle(Yaw, yaw)) <= BladeAimTolerance &&
                       HordeData.FlatDistance(zombie.Position, self.Position) <= config.meleeRange ? CommandButtons.Fire : CommandButtons.None;

            bool sights = standing && distance > AdsMinDistance;
            CommandButtons buttons = sights ? CommandButtons.Aim : CommandButtons.None;
            float tolerance = distance < CloseRange ? CloseAimTolerance : AimTolerance;
            bool onTarget = Mathf.Abs(Mathf.DeltaAngle(Yaw, yaw)) <= tolerance && Mathf.Abs(Pitch - pitch) <= tolerance;
            if (!onTarget || _reactionLeft > 0f || _pauseLeft > 0f || (sights && self.AdsProgress < 0.95f)) return buttons;

            if (weapon.Magazine <= 0 || self.EquipLeft > 0f || weapon.Cooldown > SimTime.TickSeconds) return buttons;
            // Loading shell by shell may be interrupted, but not for a single shell without need.
            if (self.Reloading && (config.reloadPerShellSeconds <= 0f || (weapon.Magazine < 3 && NearestChaser > CloseRange * 1.5f))) return buttons;
            if (config.fireMode == FireMode.SemiAuto && wasPressed) return buttons;
            if (atBoss ? !_squad.Boss.IsOpen(eye) : !CanSee(eye, zombie.Position) || (atSpeaker && !SpeakerBox.IsOpenTo(eye, zombie.Position, zombie.Yaw, view.Config))) return buttons;
            if (stance == BotStance.Baskets && !(atBasket && BasketIsOpen(view, zombie, eye))) return buttons;
            if (covers && !_guard.MayShoot(view, _target)) return buttons;
            _firePressed = true;
            return buttons | CommandButtons.Fire;
        }

        /// <summary>It may have turned since the bot chose, or lost that basket.</summary>
        private bool BasketIsOpen(IMatchView view, in ZombieState zombie, Vector3 eye)
        {
            int index = view.Specials.IndexOf(_target);
            return index >= 0 && PorterBaskets.IsOpenTo(eye, zombie.Position, zombie.Yaw, view.Specials.Get(index), _basket, view.Config);
        }

        private void AfterShot(in SurvivorState self, ref SimRandom random)
        {
            _shotsSeen = self.Stats.ShotsFired;
            NewError(ref random);
            WeaponId weapon = self.Active == WeaponSlot.Pistol ? self.Pistol.Id : self.Primary.Id;
            if (weapon == WeaponId.Pistol) _pauseLeft = _config.botPistolInterval;
            if (weapon != WeaponId.Rifle && weapon != WeaponId.Smg || --_burstLeft > 0) return;
            _pauseLeft = random.Range(_config.botBurstPauseMin, _config.botBurstPauseMax);
            StartBurst(ref random);
        }

        private void StartBurst(ref SimRandom random)
        {
            _burstLeft = _target == _covered && _covered >= 0 ? _config.botGuardBurst : random.Range(_config.botBurstMin, _config.botBurstMax + 1);
            _aimAtHead = random.Value01() * 100f < _config.botHeadAimChance;
        }

        /// <summary>Two independent normally distributed numbers.</summary>
        private void NewError(ref SimRandom random)
        {
            float radius = Mathf.Sqrt(-2f * Mathf.Log(1f - random.Value01()));
            float angle = random.Range(0f, 2f * Mathf.PI);
            _error = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        /// <summary>Reloading and switching between primary and pistol. Returns the weapon to select, if any.</summary>
        public WeaponSlot ManageWeapon(IMatchView view, in SurvivorState self, float dt, ref CommandButtons buttons)
        {
            _switchAge += dt;
            bool pistol = self.Active == WeaponSlot.Pistol;
            WeaponState active = pistol ? self.Pistol : self.Primary;
            bool pressed = ChasersClose > 0;
            if ((self.Life == LifeState.Healthy || CardRules.MayHoldDowned(view, _id, WeaponSlot.Primary)) && self.EquipLeft <= 0f && _switchAge >= MinSwitchSeconds)
            {
                WeaponConfig primary = view.Config.Weapons[(int)self.Primary.Id];
                // D8: nobody saves what costs nothing.
                bool spree = TeamCardRules.IsSpree(view);
                bool primaryDry = self.Primary.Magazine + self.Primary.Reserve <= 0 && !spree;
                float share = 100f * (self.Primary.Magazine + self.Primary.Reserve) / (primary.magazineSize + primary.reserveMax);
                bool save = !spree && share <= _config.botSaveAmmoPercent && ZombiesInDangerRadius < _config.botSaveAmmoMaxZombies;
                // The last fight of the night: what is left in the rifle is worth nothing afterwards. An empty one is loaded first.
                save &= !(_squad.Boss.Fights && self.Primary.Magazine <= 0 && self.Primary.Reserve > 0);
                bool emptyInHand = self.Primary.Magazine <= 0 && pressed;
                bool wantPistol = primaryDry || save || (emptyInHand && self.Pistol.Magazine > 0);
                // It waits for them with the pistol. Whoever goes to them with a blade leaves the team.
                if (primary.IsMelee) wantPistol = _squad.Boss.Fights && ChasersClose == 0 || NearestZombie > (pistol ? _config.botBladeDrawRange : _config.botBladeKeepRange);
                if (wantPistol != pistol)
                {
                    _switchAge = 0f;
                    return wantPistol ? WeaponSlot.Pistol : WeaponSlot.Primary;
                }
            }

            if (self.Reloading || view.Config.Weapons[(int)active.Id].IsMelee || active.Reserve == 0 && !TeamCardRules.IsSpree(view) || self.EquipLeft > 0f || self.Action != HoldAction.None) return WeaponSlot.None;
            int size = view.Config.Weapons[(int)active.Id].magazineSize;
            bool quiet = NearestZombie > _config.botTacticalReloadSafeRange;
            bool low = active.Magazine * 100f <= size * (_covered >= 0 && _covered == _target ? _guard.TopUpPercent : BotCardUse.TopUpPercent(view, _id));
            // The other tick releases the button, so a refused press can be repeated.
            if ((active.Magazine <= 0 || (low && quiet)) && active.Magazine < size && view.Match.Tick % 2 == 0 && CardRules.MayReload(view, _id))
                buttons |= CommandButtons.Reload;
            return WeaponSlot.None;
        }
    }
}
