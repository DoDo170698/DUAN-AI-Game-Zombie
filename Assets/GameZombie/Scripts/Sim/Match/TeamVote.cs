using UnityEngine;

namespace GameZombie.Sim
{
    internal enum VoteResult : byte { Waiting, NoVoters, Closed }

    /// <summary>
    /// How the players decide something together. Two bits per survivor: 0 has not voted, otherwise the place plus one.
    /// The clock starts with the first vote and the vote closes early when everybody has voted.
    /// </summary>
    internal static class TeamVote
    {
        public const int MostPlaces = 3;

        public static int Of(ushort votes, int survivorId) => (votes >> (2 * survivorId)) & 3;

        /// <param name="place">From 0; -1 takes the vote back.</param>
        public static ushort With(ushort votes, int survivorId, int place) =>
            (ushort)(votes & ~(3 << 2 * survivorId) | (place + 1) << 2 * survivorId);

        /// <param name="left">Below zero while nobody has voted.</param>
        public static VoteResult Tick(IMatchView view, ref ushort votes, ref float left, float seconds, float dt)
        {
            int voters = 0, given = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                // Whoever left the room or died has no say any more.
                if (!view.Survivor(id).IsHuman || view.Survivor(id).Life == LifeState.Dead)
                {
                    votes = With(votes, id, -1);
                    continue;
                }
                voters++;
                if (Of(votes, id) != 0) given++;
            }
            if (voters == 0) return VoteResult.NoVoters;
            if (given == 0)
            {
                left = -1f;
                return VoteResult.Waiting;
            }
            if (given < voters)
            {
                left = left < 0f ? seconds : Mathf.Max(0f, left - dt);
                if (left > SimTime.Epsilon) return VoteResult.Waiting;
            }
            return VoteResult.Closed;
        }

        /// <summary>Most votes. A tie goes to the place the host chose, or to the dice when he chose none of the tied ones.</summary>
        public static int Winner(ushort votes, int places, int hostSurvivorId, SimRandom dice)
        {
            int most = 0, tied = 0, winner = 0;
            for (int place = 0; place < places; place++) most = Mathf.Max(most, Count(votes, place));
            int host = Of(votes, hostSurvivorId) - 1;
            if (host >= 0 && host < places && Count(votes, host) == most) return host;
            for (int place = 0; place < places; place++)
                if (Count(votes, place) == most && dice.Range(0, ++tied) == 0) winner = place;
            return winner;
        }

        private static int Count(ushort votes, int place)
        {
            int count = 0;
            for (int id = 0; id < MatchSimulation.TeamSize; id++) if (Of(votes, id) == place + 1) count++;
            return count;
        }
    }
}
