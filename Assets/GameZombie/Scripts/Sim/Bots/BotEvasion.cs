using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// The feet of one bot near a cable or a porter: it leaves its teammates while a cable charges, the cable itself when that is
    /// about to discharge for the last time, and the reach of a pole that is about to swing. And it does not let a porter come close.
    /// </summary>
    internal sealed class BotEvasion
    {
        /// <summary>The ways it tries one after the other, in degrees away from the one it would like best.</summary>
        private static readonly float[] Turns = { 0f, 40f, -40f, 80f, -80f };
        private const float LookAhead = 1.2f, NavReach = 0.4f;
        /// <summary>For the way to the most room: how many it compares, how far it looks along them, and what the one it is on already is worth.</summary>
        private const int Ways = 8;
        private const float Stride = 2f, SameWay = 0.4f, WorthIt = 0.2f;
        /// <summary>Not everybody is awake at the same moment.</summary>
        private const float LaterById = 0.03f;
        /// <summary>It goes on for this much longer once it has begun to back off from a porter.</summary>
        private const float BacksOffFurther = 1f;

        private readonly BotSquad _squad;
        private readonly BotConfig _config;
        private readonly int _id;
        private bool _backsOff;
        /// <summary>Which of the ways it takes while it spreads, or -1.</summary>
        private int _spreadWay = -1;

        public BotEvasion(BotSquad squad, BotConfig config, int id)
        {
            _squad = squad;
            _config = config;
            _id = id;
        }

        /// <summary>A cable charges near enough. Nobody stands shoulder to shoulder then.</summary>
        public bool Spreads { get; private set; }

        /// <param name="hurries">On its way to something that cannot wait: only what is about to hit it counts.</param>
        public bool Leaves(IMatchView view, in SurvivorState self, bool hurries, out Vector3 way)
        {
            way = default;
            Spreads = false;
            int spreadWay = _spreadWay;
            _spreadWay = -1;
            if (!_squad.Board.SpecialsAround)
            {
                _backsOff = false;
                return false;
            }
            SpecialConfig config = view.Config.Specials;
            Vector3 blow = default, porter = default;
            float blowDistance = float.MaxValue, porterDistance = float.MaxValue;
            for (int index = 0; index < view.Specials.Capacity; index++)
            {
                ref readonly SpecialState special = ref view.Specials.Get(index);
                if (special.Kind != SpecialKind.Cable && special.Kind != SpecialKind.Porter) continue;
                Vector3 position = view.Zombies.Get(special.Slot).Position;
                float distance = HordeData.FlatDistance(position, self.Position);
                if (special.Kind == SpecialKind.Cable && special.Phase == SpecialPhase.Windup)
                {
                    Spreads |= distance <= CableAbility.RangeOf(view) + config.shockJumpRange && HasNoticed(config.Cable.windupSeconds, special.PhaseLeft) &&
                               !(_squad.Board.Role[_id] == BotRole.Shover && _squad.Board.RoleTarget[_id] == index);
                    continue;
                }
                float reach = special.Phase == SpecialPhase.Dying ? config.shockBurstRadius : special.Phase == SpecialPhase.Windup ? config.sweepRange : 0f;
                if (reach > 0f && distance <= reach + _config.botDodgeMargin && distance < blowDistance &&
                    HasNoticed(special.Phase == SpecialPhase.Dying ? config.dyingSeconds : config.Porter.windupSeconds, special.PhaseLeft))
                {
                    blowDistance = distance;
                    blow = position;
                }
                if (special.Kind != SpecialKind.Porter || special.Phase == SpecialPhase.Broken || distance >= porterDistance) continue;
                porterDistance = distance;
                porter = position;
            }
            _backsOff = porterDistance < _config.botPorterDistance + (_backsOff ? BacksOffFurther : 0f);
            if (blowDistance < float.MaxValue && TryGo(self, self.Position - blow, out way)) return true;
            if (hurries) return false;
            if (Spreads && TrySpread(view, self, spreadWay, out way)) return true;
            return _backsOff && TryGo(self, self.Position - porter, out way);
        }

        private bool HasNoticed(float whole, float left) => whole - left >= _config.botDodgeReaction + LaterById * _id;

        /// <summary>To where the nearest teammate is farthest away. In an alley that may well be the other side of it.</summary>
        private bool TrySpread(IMatchView view, in SurvivorState self, int before, out Vector3 way)
        {
            way = default;
            float most = Room(view, self.Position);
            if (most >= _config.botShockSpacing) return false;
            most += WorthIt;
            for (int i = 0; i < Ways; i++)
            {
                // Two on the same spot do not think of the same way first.
                int turn = (i + _id) % Ways;
                Vector3 direction = SurvivorGeometry.Forward(turn * (360f / Ways), 0f);
                float same = turn == before ? SameWay : 0f, room = Room(view, self.Position + direction * Stride) + same;
                if (room <= most) continue;
                if (!_squad.Nav.TrySample(self.Position + direction * Stride, NavReach, out Vector3 place))
                {
                    // A wall: what counts is how far it gets.
                    if (!_squad.Nav.TrySample(self.Position + direction * LookAhead, NavReach, out place)) continue;
                    room = Room(view, place) + same;
                    if (room <= most) continue;
                }
                most = room;
                way = direction;
                _spreadWay = turn;
            }
            return _spreadWay >= 0;
        }

        private float Room(IMatchView view, Vector3 place)
        {
            float nearest = float.MaxValue;
            for (int id = 0; id < view.SurvivorCount; id++)
                if (id != _id && view.Survivor(id).Life == LifeState.Healthy) nearest = Mathf.Min(nearest, HordeData.FlatDistance(view.Survivor(id).Position, place));
            return nearest;
        }

        /// <summary>That way, or as near to it as the ground allows.</summary>
        private bool TryGo(in SurvivorState self, Vector3 wanted, out Vector3 way)
        {
            wanted.y = 0f;
            way = default;
            if (wanted.sqrMagnitude < 0.01f) return false;
            float yaw = Mathf.Atan2(wanted.x, wanted.z) * Mathf.Rad2Deg;
            foreach (float turn in Turns)
            {
                way = SurvivorGeometry.Forward(yaw + turn, 0f);
                if (_squad.Nav.TrySample(self.Position + way * LookAhead, NavReach, out _)) return true;
            }
            way = default;
            return false;
        }
    }
}
