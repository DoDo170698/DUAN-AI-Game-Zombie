using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What a bot is busy with. Shooting runs alongside whenever the hands are free.</summary>
    internal enum BotGoal : byte { Follow, CatchUp, Revive, Guard, HealSelf, HealOther, Pickup, DefendZone, Board, Lead, Special, Cabinet, ShutDoor, Boss, Horn, Gather, Wait, Karaoke }

    /// <summary>
    /// Plays one survivor through the same commands a human sends (BR-19). Goals are chosen every botThinkInterval in the
    /// order of 04-game-design.md section 6.1; walking, aiming and holding buttons run every tick.
    /// </summary>
    internal sealed class BotBrain : ISurvivorBrain
    {
        private const float ArriveDistance = 0.8f, CloseArriveDistance = 0.3f, GuardDistance = 2f, ReachMargin = 0.35f;
        private const float GazeAngle = 25f, InVainSeconds = 0.5f, HumanSpeedToAvoid = 0.5f, LeaderNodeDistance = 1.2f;
        private const float DesperateBleedout = 10f, StepBackDistance = 1.8f, StepSeconds = 0.6f, StepPauseSeconds = 2f;

        private readonly BotSquad _squad;
        private readonly BotSquadBoard _board;
        private readonly BotConfig _config;
        private readonly int _id;
        private readonly BotGunner _gunner;
        private readonly BotMover _mover;
        private readonly BotSpecialist _specialist;
        private readonly BotLid _lid;
        private readonly BotToss _toss;
        private readonly BotGuardWatch _guard;
        private readonly BotGaze _gaze;
        private readonly BotEvasion _evasion;
        /// <summary>So long it has wanted to walk without getting anywhere.</summary>
        private float _blockedFor;
        /// <summary>So long it has held a button of its hands and nothing came of it.</summary>
        private float _heldInVain;
        /// <summary>From behind a corner, because of a hunter.</summary>
        private bool _steppedOut;
        private SimRandom _random;
        private BotGoal _goal;
        private int _goalTarget, _formationVersion = -1;
        private bool _started, _shoveHeld, _walkingToSlot, _whistles;
        /// <summary>C06: it sits still. C02: not before this step does it give the beat again.</summary>
        private bool _hides;
        private uint _nextBeat;
        private float _lineOfFireTime, _sidestepLeft, _leaderWait, _stepClock;
        private int _leaderNode = -1;
        private bool _leaderArrived, _leaderStopsWaiting;
        /// <summary>At the switch, and either the team is ready or the leader's patience is over.</summary>
        private bool _leaderMayUse;
        private Vector3 _sidestep;
        /// <summary>Instead of a player who may be back soon, and for how long already.</summary>
        private readonly bool _standsIn;
        private float _stoodFor;

        /// <param name="standsIn">It takes over from a player.</param>
        public BotBrain(BotSquad squad, BotConfig config, int id, bool standsIn = false)
        {
            _squad = squad;
            _board = squad.Board;
            _config = config;
            _id = id;
            _standsIn = standsIn;
            _guard = new BotGuardWatch(squad, config, id);
            _gunner = new BotGunner(squad, config, _guard, id);
            _mover = new BotMover(squad.Nav, config);
            _specialist = new BotSpecialist(squad.Board, config, id);
            _lid = new BotLid(squad, config, id);
            _toss = new BotToss(squad, config, id);
            _gaze = new BotGaze(squad, config, id);
            _evasion = new BotEvasion(squad, config, id);
            _random = new SimRandom(squad.Seed, RandomStream.Bot, (uint)id);
        }

        public bool IsHuman => false;
        internal BotGoal Goal => _goal;
        internal BotGunner Gunner => _gunner;

        public void OnAttached(int survivorId) => _started = false;
        public void OnDetached() => _board.Release(_id);

        public SurvivorCommand Think(in BrainContext ctx)
        {
            IMatchView view = ctx.View;
            ref readonly SurvivorState self = ref view.Survivor(_id);
            if (self.Life == LifeState.Dead) return new SurvivorCommand { Yaw = self.Yaw, Pitch = self.Pitch };
            if (!_started)
            {
                _started = true;
                _gunner.Begin(self);
            }

            uint period = System.Math.Max(1u, SimTime.ToTicks(_config.botThinkInterval));
            // Bots think on different ticks, after the squad has made its plan.
            if ((view.Match.Tick + (uint)_id * 2u) % period == 2 % period) Decide(view, self);

            CommandButtons buttons = CommandButtons.None;
            var command = new SurvivorCommand();
            bool lid = _lid.Busy, throws = lid || _toss.Busy, busy = UseHands(view, self, ref command, ref buttons) || throws || _hides;
            Vector3 way = _hides ? Vector3.zero : Steer(view, self, ctx.Dt);

            CommandButtons shot = CommandButtons.None;
            if (!busy)
            {
                shot = _gunner.Shoot(view, self, way == Vector3.zero, ctx.Dt, ref _random);
                command.SelectWeapon = _gunner.ManageWeapon(view, self, ctx.Dt, ref buttons);
                if (ShouldShove(view, self)) shot = CommandButtons.Shove;
            }
            if (throws) shot = lid ? _lid.Throw(view, self, _gunner, ctx.Dt) : _toss.Throw(self, _gunner, ctx.Dt);
            _shoveHeld = (shot & CommandButtons.Shove) != 0;
            buttons |= shot;
            if (_whistles) buttons |= CommandButtons.Whistle;
            bool ducks = Ducks();
            if (_hides || ducks) buttons |= CommandButtons.Crouch;
            if (!throws && (busy || !_gunner.HasTarget)) LookWhileFree(view, self, way, ctx.Dt);
            if (way != Vector3.zero && !busy && !ducks && !_gunner.HasTarget && WantsSprint(view, self)) buttons |= CommandButtons.Sprint;

            _stoodFor += ctx.Dt;
            // The open cards are the player's to pick. Only in the safe room the whole team waits for them.
            if (!_standsIn || _stoodFor >= view.Config.Roguelite.botPickMaxWait || view.Match.Phase == MatchPhase.SafeRoom) BotCards.Fill(ref command, view, _id, !_standsIn);
            // Recoil is part of the body; the bot pulls against it.
            command.Yaw = _gunner.Yaw - self.RecoilYaw;
            command.Pitch = _gunner.Pitch - self.RecoilPitch;
            command.Buttons = LetGo(self, buttons, ctx.Dt);
            Vector3 local = Quaternion.Euler(0f, -command.Yaw, 0f) * way;
            command.Move = new Vector2(local.x, local.z);
            return command;
        }

        // Goals ---------------------------------------------------------------------------------------------------------

        private void Decide(IMatchView view, in SurvivorState self)
        {
            // Whoever has called it need not be the one the team stays with.
            bool tooFar = self.Life == LifeState.Healthy && _squad.Orders.Of(_id) == QuickWord.None && AnchorDistance(view, self) > _squad.LeashOf(_id);
            float aimLimit = _specialist.AimLimit(view, self);
            _gunner.KeepWithin(aimLimit < 180f ? YawOf(_specialist.LookPoint(view) - self.Position) : 0f, aimLimit);
            _guard.Decide(view, self, _gunner.FireRange(view, self));
            _gunner.LookAround(view, self, tooFar && _board.ReviveTarget[_id] < 0, ref _random);
            _whistles = _squad.Boss.Fights ? _squad.Boss.Whistles(self)
                : !_guard.WouldHear(view, self) && (BotCardUse.Whistles(view, _board, self) || GivesBeat(view, self));
            _hides = !tooFar && BotCardUse.Hides(view, _board, self, _gunner.NearestChaser);
            _lid.Decide(view, self, _gunner.NearestChaser);
            if (!_lid.Busy && !_hides && !_guard.WouldHear(view, self)) _toss.Decide(view, self, _gunner.NearestChaser);
            if (self.Life != LifeState.Healthy)
            {
                _mover.Stop();
                return;
            }

            BotGoal goal = ChooseGoal(view, self, tooFar, out int target);
            if (goal != BotGoal.Pickup) _board.ReleaseItems(_id);
            if (goal != _goal || target != _goalTarget)
            {
                _goal = goal;
                _goalTarget = target;
                _walkingToSlot = _leaderMayUse = false;
                _mover.Stop();
            }
            SetDestination(view, self);
        }

        /// <summary>Under the light of a guard, unless there is something more urgent than not to be seen.</summary>
        private bool Ducks() => _guard.Ducks && _goal != BotGoal.CatchUp && _goal != BotGoal.Revive && _goal != BotGoal.Board && _goal != BotGoal.ShutDoor &&
                                _gunner.NearestChaser > _config.botDangerRadius;

        private bool GivesBeat(IMatchView view, in SurvivorState self)
        {
            if (view.Match.Tick < _nextBeat || !BotCardUse.GivesBeat(view, self)) return false;
            _nextBeat = view.Match.Tick + SimTime.ToTicks(_config.botBeatInterval);
            return true;
        }

        private BotGoal ChooseGoal(IMatchView view, in SurvivorState self, bool tooFar, out int target)
        {
            target = _board.ReviveTarget[_id];
            if (target >= 0 && !(self.Health < _config.botReviveAbortHealth && _gunner.ChasersClose > 0)) return BotGoal.Revive;
            if (tooFar)
            {
                target = _board.AnchorId;
                return BotGoal.CatchUp;
            }
            target = 0;
            if (_board.DoorId == _id) return BotGoal.ShutDoor;
            // Anyone still far away heads for the zone; healing and items can no longer matter.
            if (_board.BoardNow)
            {
                target = -1;
                return BotGoal.Board;
            }
            target = (int)_squad.Boss.DutyOf(_id);
            if (_squad.Boss.IsTiedUp(_id)) return BotGoal.Boss;
            target = _specialist.Target;
            if (target >= 0) return BotGoal.Special;
            if (IsAskedToHeal(self, out target)) return BotGoal.HealOther;
            if (WantsHeal(view, self, out target)) return target == _id ? BotGoal.HealSelf : BotGoal.HealOther;
            target = _board.GuardTarget[_id];
            if (target >= 0) return BotGoal.Guard;
            target = 0;
            if (_board.HornId == _id) return BotGoal.Horn;
            target = _squad.Karaoke.SpeakerFor(_id);
            if (target >= 0) return BotGoal.Karaoke;
            if (IsCalled(self, out BotGoal called, out target)) return called;
            if (WantsItem(view, self, out target)) return BotGoal.Pickup;
            target = (int)_squad.Boss.DutyOf(_id);
            if (target != (int)BossDuty.None) return BotGoal.Boss;
            target = _board.LeaderId == _id ? BotCardUse.CabinetToOpen(view, self) : -1;
            if (target >= 0) return BotGoal.Cabinet;
            if (_board.DefendZone) return BotGoal.DefendZone;
            return _board.LeaderId == _id ? BotGoal.Lead : BotGoal.Follow;
        }

        /// <summary>A player has asked for a bandage. The bot goes to him whatever is around, but its hands are free until it is quiet enough.</summary>
        private bool IsAskedToHeal(in SurvivorState self, out int target)
        {
            target = _squad.Orders.CallerOf(_id);
            return _squad.Orders.Of(_id) == QuickWord.Medkit && self.Medkits > 0;
        }

        private bool MayHeal(in SurvivorState self) => _squad.Orders.Of(_id) != QuickWord.Medkit ||
            _gunner.NearestChaser > (self.Action == HoldAction.HealOther ? _config.botSelfDefenseRange : _config.botWordHealSafeRange);

        /// <summary>To come along, or to wait. Badly hurt with one of them upon it, a bot waits for nobody.</summary>
        private bool IsCalled(in SurvivorState self, out BotGoal goal, out int target)
        {
            QuickWord word = _squad.Orders.Of(_id);
            goal = word == QuickWord.Wait ? BotGoal.Wait : BotGoal.Gather;
            target = _squad.Orders.CallerOf(_id);
            if (word == QuickWord.Wait && self.Health < _config.botHealSelfHealth && _gunner.NearestChaser <= _config.botSelfDefenseRange)
            {
                _squad.Orders.Drop(_id);
                return false;
            }
            return word == QuickWord.Wait || word == QuickWord.Follow;
        }

        private void SetDestination(IMatchView view, in SurvivorState self)
        {
            float reach = view.Config.Survivor.interactRange - ReachMargin;
            switch (_goal)
            {
                case BotGoal.Revive:
                    if (self.Action != HoldAction.Revive) _mover.GoTo(view.Survivor(_goalTarget).Position, reach * 0.8f);
                    break;
                case BotGoal.HealOther:
                    if (self.Action != HoldAction.HealOther) _mover.GoTo(view.Survivor(_goalTarget).Position, reach * 0.8f);
                    break;
                case BotGoal.Pickup: _mover.GoTo(view.Pickup(_goalTarget).Position, reach * 0.8f); break;
                case BotGoal.Cabinet: _mover.GoTo(view.Level.Cabinets[_goalTarget].Position, reach * 0.8f); break;
                case BotGoal.Horn: _mover.GoTo(view.Cards.Team.HornPlace, reach * 0.8f); break;
                case BotGoal.Karaoke: _mover.GoTo(view.Level.Karaoke[_goalTarget].Stand, CloseArriveDistance); break;
                case BotGoal.ShutDoor: _mover.GoTo(view.Level.Exit.Door, reach * 0.8f); break;
                case BotGoal.HealSelf: _mover.Stop(); break;
                case BotGoal.Guard: GoNear(self, view.Survivor(_goalTarget).Position, GuardDistance); break;
                case BotGoal.Special: _specialist.Walk(view, self, _mover); break;
                case BotGoal.Boss: _squad.Boss.Walk(self, _mover, reach * 0.8f); break;
                case BotGoal.CatchUp:
                    if (_goalTarget >= 0) _mover.GoTo(view.Survivor(_goalTarget).Position, _config.botFollowMin);
                    break;
                case BotGoal.DefendZone: Defend(view); break;
                case BotGoal.Gather: Gather(view, self); break;
                case BotGoal.Wait:
                    if (Flat(_squad.Orders.PlaceOf(_id) - self.Position).magnitude > ArriveDistance) _mover.GoTo(_squad.Orders.PlaceOf(_id), CloseArriveDistance);
                    break;
                case BotGoal.Board:
                {
                    Vector3 spot = Quaternion.Euler(0f, 60f * _id, 0f) * Vector3.forward * (view.Config.Rescue.rescueZoneRadius * 0.5f);
                    if (!RunRules.LeadsToSafeRoom(view)) _mover.GoTo(view.Level.RescueZoneCenter + spot, ArriveDistance);
                    else _mover.GoTo(InRoom(view.Level.Exit.Room, spot), ArriveDistance);
                    break;
                }
                case BotGoal.Lead: Lead(view, self); break;
                default: Follow(view, self); break;
            }
        }

        private void GoNear(in SurvivorState self, Vector3 position, float distance)
        {
            if ((self.Position - position).sqrMagnitude > distance * distance * 2.25f) _mover.GoTo(position, distance);
        }

        /// <summary>On the floor of the room, and far enough from its walls to count as inside.</summary>
        private static Vector3 InRoom(Bounds room, Vector3 spot)
        {
            Vector3 center = room.center, half = room.size * 0.5f;
            float x = Mathf.Max(0f, half.x - 1.5f), z = Mathf.Max(0f, half.z - 1.5f);
            return new Vector3(center.x + Mathf.Clamp(spot.x, -x, x), center.y - half.y + 0.5f, center.z + Mathf.Clamp(spot.z, -z, z));
        }

        private bool IsUrgent => _goal == BotGoal.Revive || _goal == BotGoal.HealOther || _goal == BotGoal.CatchUp || _goal == BotGoal.Board || _goal == BotGoal.ShutDoor;

        private void Defend(IMatchView view)
        {
            int slot = _board.FormationSlot[_id];
            Vector3 own = slot < 0 || view.Level.HoldoutPoints.Count == 0
                ? RunRules.StandCenter(view)
                : view.Level.HoldoutPoints[slot % view.Level.HoldoutPoints.Count].Position;
            if (!_evasion.Spreads && BotCardUse.TryStandInFront(view, _board, _id, own, out Vector3 place)) _mover.GoTo(place, CloseArriveDistance);
            else _mover.GoTo(own, ArriveDistance);
        }

        private float AnchorDistance(IMatchView view, in SurvivorState self) =>
            _board.AnchorId < 0 || _board.AnchorId == _id ? 0f : Flat(view.Survivor(_board.AnchorId).Position - self.Position).magnitude;

        private void Follow(IMatchView view, in SurvivorState self)
        {
            int slot = _board.FormationSlot[_id];
            if (_board.AnchorId < 0 || slot < 0) return;
            if (_guard.NeedsLine)
            {
                _mover.GoTo(view.Survivor(_board.AnchorId).Position, LeaderNodeDistance);
                return;
            }
            if (!_gunner.HasTarget && _gaze.TryStepOut(view, self, view.Survivor(_board.AnchorId).Position, out Vector3 open))
            {
                _mover.GoTo(open, CloseArriveDistance);
                _steppedOut = true;
                return;
            }
            if (_steppedOut)
            {
                if ((_gaze.Alert || _gunner.HasTarget) && AnchorDistance(view, self) <= _config.botFollowMax && _formationVersion == _board.FormationVersion) return;
                _steppedOut = false;
                _walkingToSlot = true;
            }
            float distance = AnchorDistance(view, self);
            bool turned = _formationVersion != _board.FormationVersion;
            _formationVersion = _board.FormationVersion;
            if (distance > _config.botFollowMax || turned) _walkingToSlot = true;
            if (!_walkingToSlot) return;
            Vector3 place = FormationPlace(view.Survivor(_board.AnchorId).Position, _config.botSlotRadius, slot, out float stop);
            if (Flat(place - self.Position).magnitude <= stop)
            {
                _walkingToSlot = false;
                return;
            }
            _mover.GoTo(place, stop);
        }

        /// <summary>Close around whoever called, also while he walks.</summary>
        private void Gather(IMatchView view, in SurvivorState self)
        {
            Vector3 place = FormationPlace(view.Survivor(_goalTarget).Position, _config.botGatherRadius, Mathf.Max(0, _board.FormationSlot[_id]), out float stop);
            // Two half-steps of the caller are no reason to move.
            if (Flat(place - self.Position).magnitude > stop + ArriveDistance) _mover.GoTo(place, stop);
        }

        /// <summary>Beside or behind the anchor; in a narrow alley the bots queue up behind instead.</summary>
        private Vector3 FormationPlace(Vector3 anchor, float radius, int slot, out float stop)
        {
            stop = ArriveDistance;
            float angle = _board.FormationYaw + _config.botSlotAngles[slot % _config.botSlotAngles.Count];
            if (IsFree(anchor, anchor + Direction(angle) * radius, out Vector3 place)) return place;
            if (IsFree(anchor, anchor - Direction(_board.FormationYaw) * (_config.botFollowMin + slot * 0.9f), out place)) return place;
            stop = _config.botFollowMin + slot * 0.8f;
            return anchor;
        }

        private bool IsFree(Vector3 anchor, Vector3 wanted, out Vector3 place) =>
            _squad.Nav.TrySample(wanted, 1f, out place) && _squad.World.HasLineOfSight(anchor + Vector3.up, place + Vector3.up);

        /// <summary>Walks the route, opens gates and calls the rescue, but waits for the team and for a quiet moment.</summary>
        private void Lead(IMatchView view, in SurvivorState self)
        {
            _leaderMayUse = false;
            if (_board.RouteIndex >= view.Level.Route.Count)
            {
                _mover.Stop();
                return;
            }
            if (_board.RouteIndex != _leaderNode)
            {
                _leaderNode = _board.RouteIndex;
                _leaderArrived = _leaderStopsWaiting = false;
                _leaderWait = 0f;
            }
            RouteNode node = view.Level.Route[_board.RouteIndex];
            bool works = node.Interact != InteractKind.None;
            // At a switch only the reach of the hand counts.
            bool arrived = works && InteractionRules.TryGetPoint(view, _id, node.Interact, node.TargetId, out Vector3 point)
                ? SurvivorGeometry.ReachDistance(self, point, view.Config.Survivor) <= view.Config.Survivor.interactRange - 0.1f
                : Flat(node.Position - self.Position).magnitude <= LeaderNodeDistance;
            bool done = node.Interact == InteractKind.OpenGate ? GateRules.LetsWalk(view, node.TargetId)
                : node.Interact == InteractKind.CallRescue || node.Interact == InteractKind.HoldBreaker ? view.Match.Phase != MatchPhase.Advancing : arrived;
            if (done)
            {
                _board.RouteIndex++;
                return;
            }
            if (works && arrived && !_leaderArrived)
            {
                // Patience lost on the way does not count here: the team may only now need a moment.
                _leaderArrived = true;
                _leaderStopsWaiting = false;
                _leaderWait = 0f;
            }

            bool ready = _gunner.NearestChaser > _config.botLeaderClearRadius && TeamIsClose(view, self) && !_guard.IsInTheWay &&
                         // The opening is for getting started; waking the whole market up can wait until it is over.
                         (!works || !arrived || view.Pacing != PacingPhase.Opening) &&
                         (node.Interact != InteractKind.CallRescue && node.Interact != InteractKind.HoldBreaker || !arrived || AverageHealth(view) >= _config.botLeaderReadyHealth);
            _leaderWait = ready ? 0f : _leaderWait + _config.botThinkInterval;
            _leaderStopsWaiting |= _leaderWait >= _config.botLeaderMaxWaitSeconds;
            _leaderMayUse = works && arrived && (ready || _leaderStopsWaiting);
            if (!ready && !_leaderStopsWaiting) _mover.Stop();
            else if (!arrived) _mover.GoTo(node.Position, works ? 0.3f : LeaderNodeDistance * 0.7f);
            else _mover.Stop();
        }

        private bool TeamIsClose(IMatchView view, in SurvivorState self)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState other = ref view.Survivor(id);
                if (other.Life == LifeState.Dead) continue;
                if (other.Life == LifeState.Downed || Flat(other.Position - self.Position).magnitude > _config.botLeaderClearRadius) return false;
            }
            return true;
        }

        private static float AverageHealth(IMatchView view)
        {
            float sum = 0f;
            int count = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (view.Survivor(id).Life == LifeState.Dead) continue;
                sum += view.Survivor(id).Health;
                count++;
            }
            return count > 0 ? sum / count : 0f;
        }

        // Healing and items ---------------------------------------------------------------------------------------------

        private bool WantsHeal(IMatchView view, in SurvivorState self, out int target)
        {
            target = _id;
            if (self.Medkits <= 0) return false;
            // Once started, only a zombie at arm's length interrupts.
            bool healing = self.Action == HoldAction.HealSelf || self.Action == HoldAction.HealOther;
            if (_gunner.NearestChaser <= (healing ? _config.botSelfDefenseRange : _config.botHealSafeRange)) return false;
            if (self.Action == HoldAction.HealSelf || BotCardUse.SharesMedkit(view, _id)) return true;
            if (self.Health < _config.botHealSelfFirstHealth) return InteractionRules.CanTreat(view, _id, _id, out _);

            int human = _board.HumanId;
            if (human >= 0 && view.Survivor(human).Medkits == 0 && view.Survivor(human).Health < _config.botHealHumanHealth &&
                IsHealTarget(view, self, human))
            {
                target = human;
                return true;
            }
            if (self.Health < _config.botHealSelfHealth) return InteractionRules.CanTreat(view, _id, _id, out _);
            if (self.Health < _config.botHealBotOwnHealth) return false;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (id == _id || view.Survivor(id).IsHuman || view.Survivor(id).Medkits > 0 ||
                    view.Survivor(id).Health >= _config.botHealBotHealth || !IsHealTarget(view, self, id)) continue;
                target = id;
                return true;
            }
            return false;
        }

        private bool IsHealTarget(IMatchView view, in SurvivorState self, int id)
        {
            ref readonly SurvivorState other = ref view.Survivor(id);
            if (!InteractionRules.CanTreat(view, _id, id, out _) || Flat(other.Position - self.Position).magnitude > _config.botHealHumanRange) return false;
            for (int helper = 0; helper < view.SurvivorCount; helper++)
                if (helper != _id && view.Survivor(helper).Action == HoldAction.HealOther && view.Survivor(helper).ActionTargetId == id) return false;
            return true;
        }

        private bool WantsItem(IMatchView view, in SurvivorState self, out int item)
        {
            item = -1;
            if (_gunner.NearestChaser <= _config.botDangerRadius) return false;
            float best = _config.botPickupRange;
            for (int i = 0; i < view.PickupCount; i++)
            {
                ref readonly PickupState pickup = ref view.Pickup(i);
                if (!pickup.Available || !Needs(view, self, pickup) || TeamCardRules.CallsZombies(view, i) || BotCardUse.WaitsForMates(view, _id, pickup)) continue;
                float distance = Flat(pickup.Position - self.Position).magnitude;
                distance += BotFinds.Reluctance(pickup);
                if (distance >= best || (_board.ItemClaim[i] >= 0 && _board.ItemClaim[i] != _id) || MustYield(view, i)) continue;
                if (!_squad.TryPathLength(self.Position, pickup.Position, out float path) || path > _config.botPickupRange * 2f) continue;
                best = distance;
                item = i;
            }
            if (item < 0) return false;
            _board.ReleaseItems(_id);
            _board.ItemClaim[item] = _id;
            return true;
        }

        private bool Needs(IMatchView view, in SurvivorState self, in PickupState pickup) => pickup.Kind == PickupKind.Medkit
            ? self.Medkits == 0
            : pickup.Kind == PickupKind.Gun || pickup.Kind == PickupKind.Gear ? BotFinds.Wants(view, self, pickup)
            : BotCardUse.ReservePercent(view, _id) < _config.botSeekAmmoPercent;

        /// <summary>
        /// Items belong to the human first: while they need one, while they just arrived, and while they look at it. In the fight with
        /// the boss their need alone does not keep ammunition from the others for ever.
        /// </summary>
        private bool MustYield(IMatchView view, int item)
        {
            if (_board.HumanId < 0) return false;
            if (BotFinds.IsPlayersTurn(view, item)) return true;
            ref readonly SurvivorState human = ref view.Survivor(_board.HumanId);
            ref readonly PickupState pickup = ref view.Pickup(item);
            Vector3 offset = pickup.Position - human.Position;
            if (offset.magnitude <= _config.botItemGazeRange)
            {
                Vector3 toItem = pickup.Position - SurvivorGeometry.EyePosition(human, view.Config.Survivor);
                if (Vector3.Angle(SurvivorGeometry.Forward(human.Yaw, human.Pitch), toItem) <= GazeAngle) return true;
            }
            if (offset.magnitude > _config.botYieldRange) return false;
            // Guns and gear are a matter of taste: he gets the time to look at them and no more.
            bool lacks = pickup.Kind == PickupKind.Medkit
                ? human.Medkits == 0
                : pickup.Kind != PickupKind.Gun && pickup.Kind != PickupKind.Gear && BotCardUse.ReservePercent(view, human.Id) < _config.humanNeedsAmmoPercent;
            uint since = _board.HumanNearItemSince[item];
            if (_squad.Boss.Fights && pickup.Kind != PickupKind.Medkit) return since == 0 || view.Match.Tick - since < SimTime.ToTicks(_config.botBossPickupDelay);
            return lacks || since == 0 || view.Match.Tick - since < SimTime.ToTicks(BotFinds.PlayersSeconds(view, human.Id, pickup));
        }

        // Hands ---------------------------------------------------------------------------------------------------------

        /// <summary>A shove ends a hold and uses up its press. Like a player the bot has to press again, or it stands at the switch for ever.</summary>
        private CommandButtons LetGo(in SurvivorState self, CommandButtons buttons, float dt)
        {
            const CommandButtons hands = CommandButtons.Interact | CommandButtons.UseMedkit;
            _heldInVain = (buttons & hands) != 0 && self.Action == HoldAction.None ? _heldInVain + dt : 0f;
            if (_heldInVain < InVainSeconds) return buttons;
            _heldInVain = 0f;
            return buttons & ~hands;
        }

        /// <summary>Holds or presses the button of the current goal. True while the hands are busy with it.</summary>
        private bool UseHands(IMatchView view, in SurvivorState self, ref SurvivorCommand command, ref CommandButtons buttons)
        {
            if (self.Life != LifeState.Healthy) return false;
            switch (_goal)
            {
                case BotGoal.HealSelf:
                    if (self.Medkits <= 0 || (self.Health >= CardRules.MostHealth(view, _id) - view.Config.Survivor.medkitMinMissingHealth &&
                                              self.Action != HoldAction.HealSelf && !BotCardUse.SharesMedkit(view, _id))) return false;
                    buttons |= CommandButtons.UseMedkit;
                    return true;
                case BotGoal.Revive:
                {
                    ref readonly SurvivorState target = ref view.Survivor(_goalTarget);
                    // Clear the closest zombies first, unless there is no time left for that.
                    bool threatened = _gunner.ChasersClose > 0 && target.BleedoutLeft > DesperateBleedout;
                    if (target.Life != LifeState.Downed || (threatened && self.Action != HoldAction.Revive)) return false;
                    return Interact(view, self, InteractKind.Revive, _goalTarget, ref command, ref buttons);
                }
                case BotGoal.HealOther: return MayHeal(self) && Interact(view, self, InteractKind.HealOther, _goalTarget, ref command, ref buttons);
                case BotGoal.Pickup:
                    // A pickup is a press, so every other tick lets go.
                    // His own thing lies there now. He would take it back and forth until he thinks again.
                    if ((view.Pickup(_goalTarget).Kind == PickupKind.Gun || view.Pickup(_goalTarget).Kind == PickupKind.Gear) && !Needs(view, self, view.Pickup(_goalTarget))) return false;
                    if (view.Match.Tick % 2 == 0) Interact(view, self, InteractKind.Pickup, _goalTarget, ref command, ref buttons);
                    return false;
                case BotGoal.Cabinet:
                    if (view.Match.Tick % 2 == 0) Interact(view, self, InteractKind.OpenCabinet, _goalTarget, ref command, ref buttons);
                    return false;
                case BotGoal.Horn:
                    if (view.Match.Tick % 2 == 0) Interact(view, self, InteractKind.StartHorn, 0, ref command, ref buttons);
                    return false;
                case BotGoal.Karaoke:
                    if (view.Match.Tick % 2 == 0) Interact(view, self, InteractKind.StartKaraoke, _goalTarget, ref command, ref buttons);
                    return false;
                case BotGoal.ShutDoor: return Interact(view, self, InteractKind.CloseSafeDoor, 0, ref command, ref buttons);
                case BotGoal.Boss: return _squad.Boss.Presses(self) && Interact(view, self, InteractKind.ThrowSwitch, _squad.Boss.Circle, ref command, ref buttons);
                case BotGoal.Lead:
                {
                    if (_board.LeaderId != _id || _board.RouteIndex >= view.Level.Route.Count || _mover.Moving) return false;
                    if (!_leaderMayUse && self.Action == HoldAction.None) return false;
                    RouteNode node = view.Level.Route[_board.RouteIndex];
                    return node.Interact != InteractKind.None && Interact(view, self, node.Interact, node.TargetId, ref command, ref buttons);
                }
                default: return false;
            }
        }

        private static bool Interact(IMatchView view, in SurvivorState self, InteractKind kind, int target, ref SurvivorCommand command,
            ref CommandButtons buttons)
        {
            if (!InteractionRules.Check(view, self.Id, kind, target, view.Config.Survivor.interactRange, out _)) return false;
            command.InteractKind = kind;
            command.InteractTargetId = target;
            buttons |= CommandButtons.Interact;
            return true;
        }

        private bool ShouldShove(IMatchView view, in SurvivorState self)
        {
            if (_shoveHeld || self.Life != LifeState.Healthy || self.ShoveCooldown > 0f) return false;
            if (_specialist.WantsPush(view, self)) return true;
            if (_gunner.NearestChaser > view.Config.Survivor.shoveRange) return false;
            WeaponState weapon = self.Held;
            if (_gunner.ChasersClose < BotCardUse.ZombiesForAPush(view, _id) && weapon.Magazine > 0) return false;
            Vector3 offset = _gunner.NearestChaserPosition - self.Position;
            return Mathf.Abs(Mathf.DeltaAngle(self.Yaw, YawOf(offset))) <= view.Config.Survivor.shoveArc * 0.5f;
        }

        // Legs and eyes -------------------------------------------------------------------------------------------------

        private Vector3 Steer(IMatchView view, in SurvivorState self, float dt)
        {
            if (self.Life != LifeState.Healthy || self.Action != HoldAction.None) return Vector3.zero;
            Vector3 way = _mover.Tick(self.Position, dt, ref _random);
            if (_squad.Boss.LeavesFan(self, out Vector3 aside) || _evasion.Leaves(view, self, IsUrgent, out aside)) return aside;
            if (StepsBack(self, dt, out Vector3 back)) return back;
            if (_goal == BotGoal.Revive || _goal == BotGoal.HealOther || _board.HumanId < 0) return way;
            ref readonly SurvivorState human = ref view.Survivor(_board.HumanId);
            if (human.Life != LifeState.Healthy) return way;
            AvoidLineOfFire(self, human, dt);
            if (_sidestepLeft > 0f)
            {
                _sidestepLeft -= dt;
                return _sidestep;
            }

            // Make room for a human who walks up to the bot.
            Vector3 away = Flat(self.Position - human.Position);
            Vector3 velocity = Flat(human.Velocity);
            if (away.magnitude >= _config.botPersonalSpace || velocity.magnitude < HumanSpeedToAvoid || Vector3.Dot(velocity, away) <= 0f) return way;
            Vector3 side = Vector3.Cross(Vector3.up, velocity.normalized);
            if (Vector3.Dot(side, away) < 0f) side = -side;
            return (side + away.normalized * 0.5f).normalized;
        }

        /// <summary>
        /// Gives ground to a zombie at arm's length, but not into a wall and not while somebody needs help. One step at a
        /// time with a pause after it: a bot that always retreats is never hit.
        /// </summary>
        private bool StepsBack(in SurvivorState self, float dt, out Vector3 back)
        {
            back = default;
            _stepClock = Mathf.Max(0f, _stepClock - dt);
            if (_stepClock > 0f && _stepClock <= StepPauseSeconds) return false;
            if (_gunner.NearestChaser > StepBackDistance || _goal == BotGoal.Revive || _goal == BotGoal.HealOther || _goal == BotGoal.Board ||
                _specialist.StandsItsGround) return false;
            Vector3 away = Flat(self.Position - _gunner.NearestChaserPosition);
            if (away.sqrMagnitude < 1e-4f) return false;
            if (_stepClock <= 0f) _stepClock = StepSeconds + StepPauseSeconds;
            back = away.normalized;
            if (_squad.Nav.TrySample(self.Position + back * 1.2f, 0.4f, out _)) return true;
            // Along the wall instead; the same side every time, so the bot does not tremble.
            back = Vector3.Cross(Vector3.up, back);
            return _squad.Nav.TrySample(self.Position + back * 1.2f, 0.4f, out _);
        }

        private void AvoidLineOfFire(in SurvivorState self, in SurvivorState human, float dt)
        {
            Vector3 forward = Direction(human.Yaw);
            Vector3 offset = Flat(self.Position - human.Position);
            float along = Vector3.Dot(offset, forward);
            Vector3 beside = offset - forward * along;
            bool inTheWay = along > 0f && along < _config.botLineOfFireLength && beside.magnitude < _config.botLineOfFireClearance;
            _lineOfFireTime = inTheWay ? _lineOfFireTime + dt : 0f;
            if (_lineOfFireTime < _config.botLineOfFireGrace || _sidestepLeft > 0f) return;
            _lineOfFireTime = 0f;
            Vector3 side = beside.magnitude > 0.05f ? beside.normalized : Vector3.Cross(Vector3.up, forward);
            // Not into a wall.
            if (!_squad.Nav.TrySample(self.Position + side * _config.botSidestepDistance, 0.4f, out _)) side = -side;
            _sidestep = side;
            _sidestepLeft = _config.botSidestepDistance / 4f;
        }

        private bool WantsSprint(IMatchView view, in SurvivorState self)
        {
            switch (_goal)
            {
                case BotGoal.CatchUp:
                case BotGoal.Revive:
                case BotGoal.ShutDoor:
                case BotGoal.Horn:
                case BotGoal.Karaoke:
                case BotGoal.Board: return true;
                case BotGoal.Lead: return false;
                case BotGoal.Special: return _specialist.Hurries(view, self);
                case BotGoal.Boss: return _squad.Boss.Hurries(self);
                case BotGoal.Gather: return IsFarFrom(view, self, _goalTarget);
                case BotGoal.HealOther when _squad.Orders.Of(_id) == QuickWord.Medkit: return IsFarFrom(view, self, _goalTarget);
                default: return AnchorDistance(view, self) > _config.botSprintDistance;
            }
        }

        private bool IsFarFrom(IMatchView view, in SurvivorState self, int other) =>
            Flat(view.Survivor(other).Position - self.Position).magnitude > 2f * _config.botGatherRadius;

        private void LookWhileFree(IMatchView view, in SurvivorState self, Vector3 way, float dt)
        {
            if (self.Action != HoldAction.None && self.Action != HoldAction.HealSelf)
            {
                Vector3 point = self.Action == HoldAction.OpenGate ? view.Level.Gates[self.ActionTargetId].SwitchPosition
                    : self.Action == HoldAction.CallRescue ? view.Level.RadioPosition : self.Action == HoldAction.HoldBreaker ? view.Level.Exit.Breaker
                    : self.Action == HoldAction.CloseSafeDoor ? view.Level.Exit.Door
                    : self.Action == HoldAction.ThrowSwitch ? view.Level.Circles[self.ActionTargetId].SwitchPosition : view.Survivor(self.ActionTargetId).Position;
                Vector3 aim = point - SurvivorGeometry.EyePosition(self, view.Config.Survivor);
                _gunner.LookToward(YawOf(aim), Mathf.Min(50f, -Mathf.Atan2(aim.y, Flat(aim).magnitude) * Mathf.Rad2Deg), dt);
                return;
            }
            if (_specialist.Role != BotRole.None)
            {
                Vector3 aim = _specialist.LookPoint(view) - SurvivorGeometry.EyePosition(self, view.Config.Survivor);
                _gunner.LookToward(YawOf(aim), -Mathf.Atan2(aim.y, Flat(aim).magnitude) * Mathf.Rad2Deg, dt);
                return;
            }
            _blockedFor = way != Vector3.zero && Flat(self.Velocity).sqrMagnitude < 0.1f ? _blockedFor + dt : 0f;
            if (way != Vector3.zero && _blockedFor < 0.5f)
            {
                _gunner.LookToward(YawOf(way), 0f, dt);
                return;
            }
            if (_goal == BotGoal.Boss) _gunner.LookToward(_gaze.Toward(view, self, _squad.Boss.LookPoint(self)), 0f, dt);
            else _gunner.LookToward(_gaze.Yaw(view, self, Share(view, self)), 0f, dt, _config.botGazeTurnSpeed);
        }

        /// <summary>The side this bot looks after while the others look after theirs.</summary>
        private float Share(IMatchView view, in SurvivorState self)
        {
            if (_goal == BotGoal.DefendZone || _goal == BotGoal.Board)
            {
                Vector3 outward = Flat(self.Position - (_goal == BotGoal.Board ? view.Level.RescueZoneCenter : RunRules.StandCenter(view)));
                return outward.magnitude > 1.5f ? YawOf(outward) : 60f * _id;
            }
            if (_goal == BotGoal.Guard) return YawOf(self.Position - view.Survivor(_goalTarget).Position);
            int slot = _board.FormationSlot[_id];
            return slot < 0 || _goal == BotGoal.Lead ? _board.FormationYaw : _board.FormationYaw + _config.botSlotAngles[slot % _config.botSlotAngles.Count];
        }

        private static float YawOf(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        private static Vector3 Direction(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
