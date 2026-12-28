using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>The part of one bot in the fight with the boss.</summary>
    internal enum BossDuty : byte { None, Bait, Switch, Gunner }

    /// <summary>
    /// How the bots beat Bầu Sô: one whistles and waits behind a ring of lights, one stands at its switch, the others keep the
    /// horde off both of them. Once he is shorted everybody shoots the speaker that is open. A player who calls him or who
    /// stands at a switch has taken that part over.
    /// </summary>
    internal sealed class BotBossRoles
    {
        private const int None = BotSquadBoard.None;
        /// <summary>Nobody turns back to the anchor in the middle of the fight.</summary>
        public const float Leash = 200f;
        /// <summary>A player who walks further than this from the zone has other plans, and the bots go with him.</summary>
        private const float PlayerRange = 45f;

        // Places around a circle from which its middle can be seen.
        private const int Directions = 24;
        private static readonly float[] Rings = { 7.5f, 9f, 10.5f };
        private const float EyeHeight = 1.55f, SpeakerHeight = 2f, SameFloor = 0.4f;

        // Choosing, in seconds for circles and in metres for bots.
        private const float SameCircle = 3f, Detour = 1.15f, SameBot = 4f, SwitchCard = 10f, BeatCard = 5f, Followed = 6f, RifleElsewhere = 2f, Weak = 30f;
        /// <summary>The one at the switch only leaves it to call when nobody else can whistle.</summary>
        private const float LeavesSwitch = 500f, CannotWhistle = 1000f;

        private struct Place { public Vector3 Position; public float Yaw, Radius; public bool IsFree; }

        private readonly IMatchView _view;
        private readonly BotSquad _squad;
        private readonly BotSquadBoard _board;
        private readonly BotConfig _config;
        private readonly BossConfig _boss;
        private readonly Place[] _places;
        private readonly BossDuty[] _duty;
        private readonly Vector3[] _post;
        private readonly bool[] _hasPost;
        /// <summary>By circle: it has shorted him with the power it still has, and since when a player stands at its switch.</summary>
        private readonly bool[] _spent;
        private readonly uint[] _mannedSince;
        /// <summary>From the middle of the circle to where he comes from, and what the posts were chosen for.</summary>
        private Vector3 _approach = Vector3.forward, _postApproach;
        private int _approachCircle = None, _postCircle = None;

        public BotBossRoles(IMatchView view, BotSquad squad)
        {
            _view = view;
            _squad = squad;
            _board = squad.Board;
            _config = view.Config.Bot;
            _boss = view.Config.Boss;
            int circles = view.Boss.CircleCount;
            _places = new Place[circles * Rings.Length * Directions];
            _spent = new bool[circles];
            _mannedSince = new uint[circles];
            _duty = new BossDuty[view.SurvivorCount];
            _post = new Vector3[view.SurvivorCount];
            _hasPost = new bool[view.SurvivorCount];
            for (int i = 0; i < _places.Length; i++) _places[i] = LookAt(i);
        }

        /// <summary>He is there, and the bots take part.</summary>
        public bool Fights { get; private set; }
        /// <summary>The circle they want him in, or -1.</summary>
        public int Circle { get; private set; } = None;
        public BossDuty DutyOf(int id) => _duty[id];
        /// <summary>Has a part that cannot wait.</summary>
        public bool IsTiedUp(int id) => _duty[id] == BossDuty.Bait || _duty[id] == BossDuty.Switch;

        private ref readonly BossState State => ref _view.Boss.State;
        private ref readonly ZombieState Body => ref _view.Zombies.Get(_view.Boss.State.Slot);
        private Vector3 Center(int circle) => _view.Level.Circles[circle].Center;
        private float Speed => _boss.speed[Mathf.Clamp(State.Stage, 1, BossConfig.Stages) - 1];

        // The plan --------------------------------------------------------------------------------------------------------

        /// <summary>Runs with the plan of the squad, after it is clear who revives.</summary>
        public void Tick()
        {
            BossAct act = State.Act;
            if (act == BossAct.None || act == BossAct.Dying || !PlayerIsNear())
            {
                if (Fights) Dismiss();
                return;
            }
            Fights = true;
            NoteCircles();
            int caller = PlayerWhoCalls();
            ChooseCircle(caller, out bool manned);
            FaceHim();
            int ready = 0;
            for (int id = 0; id < _duty.Length; id++)
            {
                if (!IsReady(id)) _duty[id] = BossDuty.None;
                else
                {
                    ready++;
                    if (_duty[id] == BossDuty.None) _duty[id] = BossDuty.Gunner;
                }
            }
            // The last one on his feet stands at the switch and calls from there.
            Give(BossDuty.Bait, caller >= 0 || ready < 2 ? None : BestFor(BossDuty.Bait));
            Give(BossDuty.Switch, manned || Circle < 0 ? None : BestFor(BossDuty.Switch));
            PlaceGunners();
        }

        private void Dismiss()
        {
            Fights = false;
            Circle = _approachCircle = _postCircle = None;
            System.Array.Clear(_duty, 0, _duty.Length);
            System.Array.Clear(_hasPost, 0, _hasPost.Length);
        }

        private bool PlayerIsNear() => _board.HumanId < 0 ||
            HordeData.FlatDistance(_view.Survivor(_board.HumanId).Position, RunRules.StandCenter(_view)) <= PlayerRange;

        private bool IsReady(int id)
        {
            ref readonly SurvivorState bot = ref _view.Survivor(id);
            return !bot.IsHuman && bot.Life == LifeState.Healthy && _board.ReviveTarget[id] < 0;
        }

        /// <summary>The player who whistled or shouted last, if that was not long ago.</summary>
        private int PlayerWhoCalls()
        {
            if (!(_view.Boss is BossSystem system)) return None;
            for (int id = 0; id < _view.SurvivorCount; id++)
                if (_view.Survivor(id).IsHuman && _view.Survivor(id).Life == LifeState.Healthy && system.Hearing.HasShouted(id, _config.botPlayerCallsSeconds)) return id;
            return None;
        }

        private void NoteCircles()
        {
            uint now = _view.Match.Tick;
            for (int circle = 0; circle < _spent.Length; circle++)
            {
                if (_view.Boss.Circle(circle).Mode != CircleMode.Powered) _spent[circle] = false;
                else if (State.Act == BossAct.Shorted && IsInside(circle, Body.Position)) _spent[circle] = true;
                bool manned = false;
                for (int id = 0; id < _view.SurvivorCount && !manned; id++)
                {
                    ref readonly SurvivorState player = ref _view.Survivor(id);
                    manned = player.IsHuman && player.Life == LifeState.Healthy &&
                             HordeData.FlatDistance(player.Position, _view.Level.Circles[circle].SwitchPosition) <= _config.botPlayerSwitchRange;
                }
                _mannedSince[circle] = !manned ? 0u : _mannedSince[circle] == 0u ? now : _mannedSince[circle];
            }
        }

        private bool IsInside(int circle, Vector3 position) => HordeData.FlatDistance(Center(circle), position) <= _boss.circleRadius;

        /// <summary>Until this circle can be switched on (again).</summary>
        private float ReadyIn(int circle)
        {
            ref readonly CircleState state = ref _view.Boss.Circle(circle);
            switch (state.Mode)
            {
                case CircleMode.Cooling: return state.Left;
                case CircleMode.Powered: return _spent[circle] ? state.Left + _boss.circleCooldownSeconds + _boss.circleRestSeconds : 0f;
                default: return 0f;
            }
        }

        /// <summary>The one he can be led into first. A player at a switch has already chosen.</summary>
        private void ChooseCircle(int caller, out bool manned)
        {
            manned = false;
            int chosen = None;
            float best = float.MaxValue;
            Vector3 leader = caller >= 0 ? _view.Survivor(caller).Position : Body.Position;
            for (int circle = 0; circle < _spent.Length; circle++)
            {
                if (_view.Boss.Circle(circle).Mode == CircleMode.Burnt) continue;
                float ready = ReadyIn(circle);
                bool taken = _mannedSince[circle] != 0u && _view.Match.Tick - _mannedSince[circle] >= SimTime.ToTicks(_config.botPlayerSwitchSeconds) &&
                             ready <= _config.botPlayerSwitchPatience;
                if (taken)
                {
                    manned = true;
                    chosen = circle;
                    break;
                }
                float way = Mathf.Max(0f, HordeData.FlatDistance(Center(circle), leader) - _boss.circleRadius) * Detour / Speed;
                float cost = Mathf.Max(way, ready) + 0.2f * way - (circle == Circle ? SameCircle : 0f);
                if (cost >= best) continue;
                best = cost;
                chosen = circle;
            }
            Circle = chosen;
        }

        /// <summary>Once he is inside, where he came from does not matter any more.</summary>
        private void FaceHim()
        {
            if (Circle < 0) return;
            Vector3 offset = Body.Position - Center(Circle);
            offset.y = 0f;
            bool changed = _approachCircle != Circle;
            if (!changed && offset.magnitude <= _boss.circleRadius) return;
            _approachCircle = Circle;
            _approach = offset.sqrMagnitude > 1f ? offset.normalized : -SurvivorGeometry.Forward(Body.Yaw, 0f);
        }

        // Who does what ---------------------------------------------------------------------------------------------------

        private void Give(BossDuty duty, int id)
        {
            for (int other = 0; other < _duty.Length; other++) if (other != id && _duty[other] == duty) _duty[other] = BossDuty.Gunner;
            if (id >= 0) _duty[id] = duty;
        }

        private int BestFor(BossDuty duty)
        {
            int best = None;
            float lowest = float.MaxValue;
            for (int id = 0; id < _duty.Length; id++)
            {
                bool leaves = duty == BossDuty.Bait && _duty[id] == BossDuty.Switch && _view.Survivor(id).Action != HoldAction.ThrowSwitch;
                if (_duty[id] != BossDuty.Gunner && _duty[id] != duty && !leaves) continue;
                float cost = (duty == BossDuty.Bait ? BaitCost(id) : SwitchCost(id)) - (_duty[id] == duty ? SameBot : 0f) + (leaves ? LeavesSwitch : 0f);
                if (cost >= lowest) continue;
                lowest = cost;
                best = id;
            }
            return best;
        }

        private float BaitCost(int id)
        {
            ref readonly SurvivorState bot = ref _view.Survivor(id);
            float cost = HordeData.FlatDistance(bot.Position, Circle >= 0 ? Center(Circle) : Body.Position);
            if (bot.Health < _config.botBaitMinHealth) cost += Weak + _config.botBaitMinHealth - bot.Health;
            if (!CardRules.MayWhistle(_view, id)) cost += CannotWhistle;
            if (State.LouderId == id) cost -= Followed;
            if (CardRules.Has(_view, id, CardId.C02)) cost -= BeatCard;
            return cost + (bot.Primary.Id.Like() == WeaponId.Rifle ? RifleElsewhere : 0f);
        }

        private float SwitchCost(int id)
        {
            ref readonly SurvivorState bot = ref _view.Survivor(id);
            if (bot.Action == HoldAction.ThrowSwitch) return -1000f;
            float cost = HordeData.FlatDistance(bot.Position, _view.Level.Circles[Circle].SwitchPosition);
            if (CardRules.Has(_view, id, CardId.C13)) cost -= SwitchCard;
            return cost + (bot.Primary.Id.Like() == WeaponId.Rifle ? RifleElsewhere : 0f);
        }

        // Posts of the gunners --------------------------------------------------------------------------------------------

        private Place LookAt(int index)
        {
            int circle = index / (Rings.Length * Directions), ring = index / Directions % Rings.Length;
            var place = new Place { Yaw = index % Directions * (360f / Directions), Radius = Rings[ring] };
            Vector3 center = Center(circle);
            place.IsFree = _squad.Nav.TrySample(center + SurvivorGeometry.Forward(place.Yaw, 0f) * place.Radius, 0.8f, out place.Position) &&
                           Mathf.Abs(place.Position.y - center.y) <= SameFloor &&
                           _squad.World.HasLineOfSight(place.Position + Vector3.up * EyeHeight, center + Vector3.up * SpeakerHeight) &&
                           _squad.TryPathLength(center, place.Position, out float length) && length <= 2f * place.Radius;
            return place;
        }

        /// <summary>To the left and to the right of his way, so that the cart behind him is open to them.</summary>
        private void PlaceGunners()
        {
            if (Circle < 0 || State.Act == BossAct.Shorted) return;
            bool again = _postCircle != Circle || Vector3.Angle(_postApproach, _approach) > _config.botBossTurn;
            if (again)
            {
                _postCircle = Circle;
                _postApproach = _approach;
                System.Array.Clear(_hasPost, 0, _hasPost.Length);
            }
            for (int id = 0; id < _duty.Length; id++)
            {
                if (_duty[id] != BossDuty.Gunner) _hasPost[id] = false;
                else if (!_hasPost[id]) TakePost(id);
            }
        }

        private void TakePost(int id)
        {
            ref readonly SurvivorState bot = ref _view.Survivor(id);
            float from = Mathf.Atan2(_approach.x, _approach.z) * Mathf.Rad2Deg, wanted = bot.Primary.Id.Like() == WeaponId.Shotgun ? Rings[0] : Rings[1];
            int right = 0;
            for (int other = 0; other < _post.Length; other++) if (_hasPost[other]) right += SideOf(_post[other]);
            float best = float.MaxValue;
            _hasPost[id] = true;
            _post[id] = Center(Circle) - _approach * wanted;
            int first = Circle * Rings.Length * Directions;
            for (int i = first; i < first + Rings.Length * Directions; i++)
            {
                Place place = _places[i];
                if (!place.IsFree) continue;
                float angle = Mathf.Abs(Mathf.DeltaAngle(from, place.Yaw));
                float cost = 0.5f * HordeData.FlatDistance(place.Position, bot.Position) + 1.5f * Mathf.Abs(place.Radius - wanted) +
                             0.15f * Mathf.Max(0f, Mathf.Max(60f - angle, angle - 120f)) + 2f * Mathf.Max(0, right * SideOf(place.Position));
                for (int other = 0; other < _post.Length; other++)
                    if (other != id && _hasPost[other] && HordeData.FlatDistance(_post[other], place.Position) < _config.botBossSpacing) cost += 10f;
                if (cost >= best) continue;
                best = cost;
                _post[id] = place.Position;
            }
        }

        /// <summary>1 on the right of his way into the circle, -1 on the left.</summary>
        private int SideOf(Vector3 position)
        {
            Vector3 offset = position - Center(Circle);
            return _approach.z * offset.x - _approach.x * offset.z < 0f ? 1 : -1;
        }

        // For the brain of one bot ----------------------------------------------------------------------------------------

        public void Walk(in SurvivorState self, BotMover mover, float reach)
        {
            if (Circle < 0)
            {
                mover.Stop();
                return;
            }
            switch (_duty[self.Id])
            {
                case BossDuty.Bait: mover.GoTo(BaitPlace(self), 0.5f); break;
                case BossDuty.Switch: mover.GoTo(_view.Level.Circles[Circle].SwitchPosition, reach); break;
                default:
                    if (State.Act == BossAct.Shorted && !IsOpen(SurvivorGeometry.EyePosition(self, _view.Config.Survivor))) mover.GoTo(Flank(self), 0.8f);
                    else if (_hasPost[self.Id]) mover.GoTo(_post[self.Id], 0.8f);
                    break;
            }
        }

        /// <summary>
        /// Behind the middle of the circle, so that he has to walk through it. When he goes for somebody else, near enough to be
        /// heard better, on the side of the circle.
        /// </summary>
        private Vector3 BaitPlace(in SurvivorState self)
        {
            Vector3 center = Center(Circle), way = center - Body.Position;
            way.y = 0f;
            bool lost = State.Act != BossAct.Shorted && State.Act != BossAct.Arriving && State.LouderId != self.Id &&
                        HordeData.FlatDistance(Body.Position, self.Position) > _config.botBaitCallRange;
            if (lost && way.magnitude > _config.botBaitCallRange) return Body.Position + way.normalized * (_config.botBaitCallRange * 0.8f);
            return center - _approach * (_boss.circleRadius * _config.botBaitDepth);
        }

        /// <summary>A place beside him from which the cart can be seen.</summary>
        private Vector3 Flank(in SurvivorState self)
        {
            Vector3 forward = SurvivorGeometry.Forward(Body.Yaw, 0f), right = new Vector3(forward.z, 0f, -forward.x), offset = self.Position - Body.Position;
            return Body.Position - forward * 1.5f + right * ((offset.x * right.x + offset.z * right.z < 0f ? -1f : 1f) * _config.botBossFlank);
        }

        /// <summary>The bot at the switch presses when he is as good as in the circle, and does not let go because he hesitates.</summary>
        public bool Presses(in SurvivorState self)
        {
            if (_duty[self.Id] != BossDuty.Switch || Circle < 0 || State.Act != BossAct.Roaming && State.Act != BossAct.WaveWindup) return false;
            float rim = HordeData.FlatDistance(Body.Position, Center(Circle)) - _boss.circleRadius;
            if (self.Action == HoldAction.ThrowSwitch) return rim <= _config.botSwitchKeepRange;
            if (rim <= 0f) return true;
            int target = State.LouderId;
            if (rim > _config.botSwitchLeadSeconds * Speed || target < 0) return false;
            Vector3 way = Center(Circle) - Body.Position, wants = _view.Survivor(target).Position - Body.Position;
            return way.x * wants.x + way.z * wants.z > 0f;
        }

        /// <summary>As often as it can, but not while he cannot move anyway.</summary>
        public bool Whistles(in SurvivorState self)
        {
            bool calls = _duty[self.Id] == BossDuty.Bait || _duty[self.Id] == BossDuty.Switch && HolderOf(BossDuty.Bait) < 0 && PlayerWhoCalls() < 0;
            if (!calls || self.Life != LifeState.Healthy || _view.Cards.Hand(self.Id).WhistleCooldownLeft > 0f || !CardRules.MayWhistle(_view, self.Id)) return false;
            return State.Act == BossAct.Roaming || State.Act == BossAct.WaveWindup || State.ActLeft <= _config.botBaitCallsBefore;
        }

        private int HolderOf(BossDuty duty)
        {
            for (int id = 0; id < _duty.Length; id++) if (_duty[id] == duty) return id;
            return None;
        }

        public bool Hurries(in SurvivorState self)
        {
            if (Circle < 0) return false;
            Vector3 goal = _duty[self.Id] == BossDuty.Switch ? _view.Level.Circles[Circle].SwitchPosition
                : _duty[self.Id] == BossDuty.Bait || !_hasPost[self.Id] ? Center(Circle) : _post[self.Id];
            return HordeData.FlatDistance(goal, self.Position) > (_duty[self.Id] == BossDuty.Gunner ? _config.botSprintDistance : _config.botBossHurry);
        }

        /// <summary>He has raised his arms: out of the fan the shortest way, if there is time and need to.</summary>
        public bool LeavesFan(in SurvivorState self, out Vector3 way)
        {
            way = default;
            if (!Fights || State.Act != BossAct.WaveWindup) return false;
            // Not everybody is awake at the same moment.
            if (State.ActLeft > _boss.waveWarningSeconds - _config.botFanReaction - 0.03f * self.Id) return false;
            Vector3 feet = Body.Position;
            if (!BossSystem.IsInFan(self.Position, feet, State.WaveDirection, _boss, _config.botFanMargin) || IsSafe(self)) return false;
            Vector3 offset = self.Position - feet;
            offset.y = 0f;
            float distance = offset.magnitude;
            Vector3 back = distance > 0.1f ? offset / distance : State.WaveDirection, side = new Vector3(back.z, 0f, -back.x);
            float turn = Mathf.DeltaAngle(Mathf.Atan2(State.WaveDirection.x, State.WaveDirection.z) * Mathf.Rad2Deg, Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg);
            if (turn < 0f) side = -side;
            float outward = _boss.waveRange - distance, beside = distance * Mathf.Sin(Mathf.Clamp(_boss.waveAngle * 0.5f - Mathf.Abs(turn), 0f, 90f) * Mathf.Deg2Rad);
            Vector3 first = outward < beside ? back : side, second = outward < beside ? side : back;
            way = _squad.Nav.TrySample(self.Position + first * 1.2f, 0.4f, out _) ? first : second;
            return true;
        }

        /// <summary>In a circle that has power, or will have it before the wave comes.</summary>
        private bool IsSafe(in SurvivorState self)
        {
            for (int circle = 0; circle < _spent.Length; circle++)
            {
                if (!IsInside(circle, self.Position)) continue;
                if (_view.Boss.Circle(circle).Mode == CircleMode.Powered) return true;
                for (int id = 0; id < _view.SurvivorCount; id++)
                {
                    ref readonly SurvivorState other = ref _view.Survivor(id);
                    if (other.Action == HoldAction.ThrowSwitch && other.ActionTargetId == circle &&
                        (1f - other.ActionProgress) * CardRules.HoldSeconds(_view, id, HoldAction.ThrowSwitch) < State.ActLeft) return true;
                }
            }
            return false;
        }

        // For the gun of one bot ------------------------------------------------------------------------------------------

        /// <summary>He is shorted, and nothing is in the way of a shot at the speaker that is open.</summary>
        public bool IsOpen(Vector3 eye) => Fights && State.Act == BossAct.Shorted && _squad.World.HasLineOfSight(eye, SpeakerPoint) &&
            BossSpeakers.IsOpenTo(eye, Body.Position, Body.Yaw, State.Stage - 1, _view.Config);

        public Vector3 SpeakerPoint => BossSpeakers.Center(Body.Position, Body.Yaw, State.Stage - 1);
        public int Slot => State.Slot;
        public bool IsHim(int slot) => Fights && slot == State.Slot;

        /// <summary>The open speaker comes before everything else, unless too many are upon the bot.</summary>
        public bool ShootsSpeaker(in SurvivorState self, Vector3 eye, float range, int attackers) =>
            Fights && State.Act == BossAct.Shorted && attackers < _config.botBossAttackers && Vector3.Distance(self.Position, Body.Position) <= range && IsOpen(eye);

        /// <summary>Where it looks while it has nothing to shoot: at him, or away from the circle for whoever keeps the horde off.</summary>
        public Vector3 LookPoint(in SurvivorState self)
        {
            if (_duty[self.Id] != BossDuty.Gunner || Circle < 0 || State.Act == BossAct.Shorted) return SpeakerPoint;
            Vector3 outward = self.Position - Center(Circle);
            outward.y = 0f;
            return self.Position + outward + Vector3.up * EyeHeight;
        }
    }
}
