using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What the bots of a match agreed on. Holds intentions only; nothing here changes the match.</summary>
    internal sealed class BotSquadBoard
    {
        public const int None = -1;

        /// <summary>Per survivor: the downed teammate this bot goes to revive, or stands guard for.</summary>
        public readonly int[] ReviveTarget, GuardTarget;
        /// <summary>Per survivor: zombie slot the bot is shooting at.</summary>
        public readonly int[] AimedAt;
        /// <summary>Per survivor: place in the formation.</summary>
        public readonly int[] FormationSlot;
        /// <summary>Per survivor: what this bot does about a special zombie, and its place in <see cref="IMatchView.Specials"/>.</summary>
        public readonly BotRole[] Role;
        public readonly int[] RoleTarget;
        /// <summary>Per zombie slot.</summary>
        public readonly BotStance[] Stances;
        /// <summary>Per special zombie: the team has had the time to understand what it sees.</summary>
        public readonly bool[] Understood;
        /// <summary>Per special zombie: the basket of a porter that a player shoots at, or -1. That one is his.</summary>
        public readonly int[] PlayersBasket;
        /// <summary>Per pickup: the bot that is fetching it.</summary>
        public readonly int[] ItemClaim;
        /// <summary>Per pickup: tick at which a human player came near, or zero.</summary>
        public readonly uint[] HumanNearItemSince;

        /// <summary>The human player the team stays with while they live.</summary>
        public int HumanId = None;
        /// <summary>The bot that leads the team; only without a living human (BR-22).</summary>
        public int LeaderId = None;
        /// <summary>The human, or the leader.</summary>
        public int AnchorId = None;
        /// <summary>Heading of the formation, and a counter that grows whenever it turns.</summary>
        public float FormationYaw;
        public int FormationVersion;
        /// <summary>Next route node the leader walks to.</summary>
        public int RouteIndex;
        /// <summary>Defend the points around the rescue zone, or get inside it.</summary>
        public bool DefendZone, BoardNow;
        /// <summary>The bot that shuts the door of the safe room. A player on his feet decides about that himself.</summary>
        public int DoorId = None;
        /// <summary>D6: the bot on its way to the loudspeaker.</summary>
        public int HornId = None;
        /// <summary>Not before this step does the next bot throw something.</summary>
        public uint NextToss;
        /// <summary>Any special zombie at all, also one that nobody has recognised.</summary>
        public bool SpecialsAround;

        public BotSquadBoard(int survivors, int pickups, int zombies, int specials)
        {
            ReviveTarget = Filled(survivors);
            GuardTarget = Filled(survivors);
            AimedAt = Filled(survivors);
            FormationSlot = Filled(survivors);
            RoleTarget = Filled(survivors);
            Role = new BotRole[survivors];
            Stances = new BotStance[zombies];
            Understood = new bool[specials];
            PlayersBasket = Filled(specials);
            ItemClaim = Filled(pickups);
            HumanNearItemSince = new uint[pickups];
        }

        /// <summary>A bot that loses its body gives back everything it had claimed.</summary>
        public void Release(int survivorId)
        {
            ReviveTarget[survivorId] = GuardTarget[survivorId] = AimedAt[survivorId] = FormationSlot[survivorId] = None;
            ReleaseItems(survivorId);
            DropRole(survivorId);
        }

        public void GiveRole(int survivorId, BotRole role, int specialIndex)
        {
            Role[survivorId] = role;
            RoleTarget[survivorId] = specialIndex;
        }

        public void DropRole(int survivorId) => GiveRole(survivorId, BotRole.None, None);

        public int HolderOf(int specialIndex, BotRole role)
        {
            for (int id = 0; id < Role.Length; id++) if (Role[id] == role && RoleTarget[id] == specialIndex) return id;
            return None;
        }

        public void ReleaseItems(int survivorId)
        {
            for (int i = 0; i < ItemClaim.Length; i++) if (ItemClaim[i] == survivorId) ItemClaim[i] = None;
        }

        public int AimedAtBy(int zombieSlot, int exceptId)
        {
            int count = 0;
            for (int i = 0; i < AimedAt.Length; i++) if (i != exceptId && AimedAt[i] == zombieSlot) count++;
            return count;
        }

        private static int[] Filled(int length)
        {
            var values = new int[length];
            for (int i = 0; i < length; i++) values[i] = None;
            return values;
        }
    }

    /// <summary>Everything a bot brain may use besides the read-only view: line of sight, paths and the shared board.</summary>
    internal sealed class BotSquad
    {
        private const float GuardMaxDistance = 25f;
        // An assigned helper that still is not there after this long is replaced.
        private const float ReviveTravelSeconds = 14f;
        /// <summary>Metres per second to where a player looks.</summary>
        private const float WalksOn = 1f;

        private readonly IMatchView _view;
        private readonly BotConfig _config;
        private readonly Vector3[] _corners = new Vector3[64];
        private readonly uint[] _assignedTick;
        private readonly int[] _failedHelper;
        private readonly uint _period;
        private readonly BotRoles _roles;
        /// <summary>The side the player keeps to, and since when without a shot.</summary>
        private float _facing;
        private uint _facingSince;
        private int _shots;

        public BotSquad(IMatchView view, IWorldQuery world, INavQuery nav, ulong seed)
        {
            _view = view;
            World = world;
            Nav = nav;
            Seed = seed;
            _config = view.Config.Bot;
            Board = new BotSquadBoard(view.SurvivorCount, view.PickupCount, view.Zombies.Capacity, view.Specials.Capacity);
            _roles = new BotRoles(view, this);
            Boss = new BotBossRoles(view, this);
            Orders = new BotOrders(this, view);
            Karaoke = new BotKaraoke(view, this);
            _assignedTick = new uint[view.SurvivorCount];
            _failedHelper = new int[view.SurvivorCount];
            for (int i = 0; i < _failedHelper.Length; i++) _failedHelper[i] = BotSquadBoard.None;
            _period = System.Math.Max(1u, SimTime.ToTicks(_config.botThinkInterval));
        }

        public IWorldQuery World { get; }
        public INavQuery Nav { get; }
        public ulong Seed { get; }
        public BotSquadBoard Board { get; }
        public BotBossRoles Boss { get; }
        public BotOrders Orders { get; }
        public BotKaraoke Karaoke { get; }

        /// <summary>Runs before the brains think.</summary>
        public void Tick()
        {
            Orders.Tick();
            if (_view.Match.Tick % _period != 1 % _period) return;
            ChooseAnchor();
            UpdateFormation();
            AssignRevives();
            AssignGuards();
            WatchItems();
            UpdateMatchGoal();
            Boss.Tick();
            _roles.Tick();
            Karaoke.Tick();
        }

        /// <summary>From here on a bot drops everything and catches up with the anchor.</summary>
        public float LeashOf(int id) => Boss.Fights ? BotBossRoles.Leash : Board.Role[id] == BotRole.None ? _config.botLeashDistance : _config.botSpecialLeash;

        public bool TryPathLength(Vector3 from, Vector3 to, out float length)
        {
            length = 0f;
            if (!Nav.TrySample(from, 2f, out Vector3 start) || !Nav.TrySample(to, 2f, out Vector3 goal) ||
                !Nav.TryPath(start, goal, _corners, out int count, out bool complete) || !complete) return false;
            for (int i = 1; i < count; i++) length += Vector3.Distance(_corners[i - 1], _corners[i]);
            return true;
        }

        /// <summary>
        /// A player looks around all the time, and in a fight he looks wherever they come from. If that sent the others to new places
        /// around him, they would run instead of shoot. So he has to walk that way, or to keep to it for a while without a shot.
        /// </summary>
        private bool HasTurned(float yaw)
        {
            uint now = _view.Match.Tick;
            bool turned = Mathf.Abs(Mathf.DeltaAngle(yaw, Board.FormationYaw)) >= _config.botSlotRefreshDegrees;
            if (!turned || Board.HumanId == BotSquadBoard.None)
            {
                _facingSince = now;
                return turned;
            }
            ref readonly SurvivorState player = ref _view.Survivor(Board.HumanId);
            Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            if (player.Velocity.x * ahead.x + player.Velocity.z * ahead.z > WalksOn) return true;
            if (player.Stats.ShotsFired != _shots || Mathf.Abs(Mathf.DeltaAngle(yaw, _facing)) >= _config.botSlotRefreshDegrees)
            {
                _shots = player.Stats.ShotsFired;
                _facing = yaw;
                _facingSince = now;
            }
            return now - _facingSince >= SimTime.ToTicks(_config.botSlotRefreshSeconds);
        }

        private bool IsReadyBot(int id) => !_view.Survivor(id).IsHuman && _view.Survivor(id).Life == LifeState.Healthy;

        private void ChooseAnchor()
        {
            int human = BotSquadBoard.None, leader = BotSquadBoard.None;
            for (int id = _view.SurvivorCount - 1; id >= 0; id--)
            {
                ref readonly SurvivorState s = ref _view.Survivor(id);
                if (s.IsHuman && s.Life != LifeState.Dead) human = id;
                // The one who is quick with switches goes first.
                if (IsReadyBot(id) && (leader == BotSquadBoard.None || !CardRules.Has(_view, leader, CardId.C13) || CardRules.Has(_view, id, CardId.C13))) leader = id;
            }
            if (human != BotSquadBoard.None) leader = BotSquadBoard.None;
            if (leader != BotSquadBoard.None && Board.LeaderId == BotSquadBoard.None)
                Board.RouteIndex = NearestNode(_view.Survivor(leader).Position);
            Board.HumanId = human;
            Board.LeaderId = leader;
            Board.AnchorId = human != BotSquadBoard.None ? human : leader;
        }

        /// <summary>Never past a gate that is still closed or the radio.</summary>
        private int NearestNode(Vector3 position)
        {
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < _view.Level.Route.Count; i++)
            {
                RouteNode node = _view.Level.Route[i];
                float distance = (node.Position - position).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = i;
                }
                if (node.Interact == InteractKind.OpenGate && !GateRules.LetsWalk(_view, node.TargetId)) break;
                if (node.Interact == InteractKind.HoldBreaker && _view.Match.Phase == MatchPhase.Advancing) break;
            }
            return nearest;
        }

        private void UpdateFormation()
        {
            int slot = 0;
            for (int id = 0; id < _view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref _view.Survivor(id);
                bool follows = !s.IsHuman && s.Life != LifeState.Dead && id != Board.LeaderId;
                Board.FormationSlot[id] = follows ? slot++ : BotSquadBoard.None;
                if (s.IsHuman || s.Life == LifeState.Dead) Board.Release(id);
            }
            if (Board.AnchorId == BotSquadBoard.None) return;

            // A leader turns around while shooting, so its team lines up along the route instead.
            float yaw = _view.Survivor(Board.AnchorId).Yaw;
            if (Board.LeaderId != BotSquadBoard.None)
            {
                Vector3 forward = RouteGuide.DirectionAt(_view.Level.Route, _view.Survivor(Board.LeaderId).Position);
                if (forward != Vector3.zero) yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            }
            if (Board.FormationVersion > 0 && !HasTurned(yaw)) return;
            Board.FormationYaw = yaw;
            Board.FormationVersion++;
        }

        private void AssignRevives()
        {
            for (int bot = 0; bot < _view.SurvivorCount; bot++)
            {
                int target = Board.ReviveTarget[bot];
                if (target == BotSquadBoard.None) continue;
                bool late = _view.Survivor(target).ReviverId != bot &&
                            _view.Match.Tick - _assignedTick[target] > SimTime.ToTicks(ReviveTravelSeconds);
                if (late) _failedHelper[target] = bot;
                if (late || !IsReadyBot(bot) || !NeedsHelper(target, bot)) Board.ReviveTarget[bot] = BotSquadBoard.None;
            }
            // Humans first, then whoever has the least time left.
            for (int round = 0; round < _view.SurvivorCount; round++)
            {
                int next = BotSquadBoard.None;
                float bestKey = float.MaxValue;
                for (int id = 0; id < _view.SurvivorCount; id++)
                {
                    if (!NeedsHelper(id, BotSquadBoard.None) || HelperOf(id) != BotSquadBoard.None || _assignedTick[id] == _view.Match.Tick) continue;
                    float key = _view.Survivor(id).BleedoutLeft + (_view.Survivor(id).IsHuman ? 0f : 1000f);
                    if (key >= bestKey) continue;
                    bestKey = key;
                    next = id;
                }
                if (next == BotSquadBoard.None) return;
                _assignedTick[next] = _view.Match.Tick;
                AssignHelper(next);
            }
        }

        private bool NeedsHelper(int id, int helper)
        {
            ref readonly SurvivorState s = ref _view.Survivor(id);
            if (s.Life != LifeState.Downed) return false;
            // Somebody else is already on it; a human who starts reviving takes over.
            if (s.ReviverId >= 0) return s.ReviverId == helper;
            bool closing = _view.Match.Phase == MatchPhase.Boarding && _view.Match.PhaseTimeLeft <= _config.botStopReviveRemaining;
            return !closing || RescueZone.Contains(_view, s.Position);
        }

        private int HelperOf(int target)
        {
            for (int bot = 0; bot < _view.SurvivorCount; bot++) if (Board.ReviveTarget[bot] == target) return bot;
            return BotSquadBoard.None;
        }

        private void AssignHelper(int target)
        {
            int best = BotSquadBoard.None;
            float shortest = _config.botReviveMaxPath;
            for (int bot = 0; bot < _view.SurvivorCount; bot++)
            {
                if (!IsReadyBot(bot) || Board.ReviveTarget[bot] != BotSquadBoard.None || bot == _failedHelper[target]) continue;
                if ((_view.Survivor(bot).Position - _view.Survivor(target).Position).sqrMagnitude > shortest * shortest) continue;
                if (!TryPathLength(_view.Survivor(bot).Position, _view.Survivor(target).Position, out float length) || length > shortest) continue;
                shortest = length;
                best = bot;
            }
            _failedHelper[target] = BotSquadBoard.None;
            if (best == BotSquadBoard.None) return;
            Board.ReviveTarget[best] = target;
            Board.ReleaseItems(best);
        }

        private void AssignGuards()
        {
            for (int id = 0; id < _view.SurvivorCount; id++) Board.GuardTarget[id] = BotSquadBoard.None;
            for (int target = 0; target < _view.SurvivorCount; target++)
            {
                if (_view.Survivor(target).Life != LifeState.Downed) continue;
                if (_view.Survivor(target).ReviverId < 0 && HelperOf(target) == BotSquadBoard.None) continue;
                for (int guard = 0; guard < BotCardUse.Guards(_view); guard++)
                {
                    int nearest = BotSquadBoard.None;
                    float best = GuardMaxDistance * GuardMaxDistance;
                    for (int bot = 0; bot < _view.SurvivorCount; bot++)
                    {
                        if (!IsReadyBot(bot) || Board.ReviveTarget[bot] != BotSquadBoard.None || Board.GuardTarget[bot] != BotSquadBoard.None) continue;
                        float distance = (_view.Survivor(bot).Position - _view.Survivor(target).Position).sqrMagnitude;
                        if (distance >= best) continue;
                        best = distance;
                        nearest = bot;
                    }
                    if (nearest == BotSquadBoard.None) break;
                    Board.GuardTarget[nearest] = target;
                }
            }
        }

        private void WatchItems()
        {
            for (int i = 0; i < _view.PickupCount; i++)
            {
                bool near = Board.HumanId != BotSquadBoard.None &&
                            (_view.Survivor(Board.HumanId).Position - _view.Pickup(i).Position).sqrMagnitude <= _config.botYieldRange * _config.botYieldRange;
                // What falls down in the fight with the boss is his for some seconds, wherever he stood before.
                if (!near || Boss.Fights && !_view.Pickup(i).Available) Board.HumanNearItemSince[i] = 0;
                else if (Board.HumanNearItemSince[i] == 0) Board.HumanNearItemSince[i] = _view.Match.Tick;
                if (!_view.Pickup(i).Available) Board.ItemClaim[i] = BotSquadBoard.None;
            }
        }

        private void UpdateMatchGoal()
        {
            MatchPhase phase = _view.Match.Phase;
            bool rescue = phase == MatchPhase.Holdout || phase == MatchPhase.Boarding;
            bool doorOpen = RunRules.DoorIsOpen(_view);
            Board.BoardNow = doorOpen || phase == MatchPhase.Boarding && _view.Match.PhaseTimeLeft <= _config.botBoardAtRemaining;
            Board.DoorId = doorOpen ? WhoShutsTheDoor() : BotSquadBoard.None;
            Board.HornId = WhoStartsTheHorn();
            Board.DefendZone = rescue && (Board.HumanId == BotSquadBoard.None ||
                (_view.Survivor(Board.HumanId).Position - RunRules.StandCenter(_view)).sqrMagnitude <= _config.botHoldoutHumanRadius * _config.botHoldoutHumanRadius);
        }

        /// <summary>D6: the nearest one that has nothing better to do. Whoever is on his way goes on.</summary>
        private int WhoStartsTheHorn()
        {
            if (!TeamCardRules.HornIsReady(_view) || Boss.Fights || Board.BoardNow || BotCardUse.Hunters(_view) < _config.botHornZombies) return BotSquadBoard.None;
            int nearest = BotSquadBoard.None;
            float best = float.MaxValue;
            for (int id = 0; id < _view.SurvivorCount; id++)
            {
                if (!IsReadyBot(id) || Board.ReviveTarget[id] != BotSquadBoard.None || Board.Role[id] != BotRole.None) continue;
                if (id == Board.HornId) return id;
                float distance = (_view.Survivor(id).Position - _view.Cards.Team.HornPlace).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = id;
            }
            return nearest;
        }

        private int WhoShutsTheDoor()
        {
            if (_view.Run.State.Outside != 0) return BotSquadBoard.None;
            int nearest = BotSquadBoard.None;
            float best = float.MaxValue;
            for (int id = 0; id < _view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref _view.Survivor(id);
                if (s.Life == LifeState.Healthy && s.IsHuman) return BotSquadBoard.None;
                // Somebody is about to get him.
                if (s.Life == LifeState.Downed && HelperOf(id) != BotSquadBoard.None) return BotSquadBoard.None;
                float distance = (s.Position - _view.Level.Exit.Door).sqrMagnitude;
                if (!IsReadyBot(id) || distance >= best) continue;
                best = distance;
                nearest = id;
            }
            return nearest;
        }
    }
}
