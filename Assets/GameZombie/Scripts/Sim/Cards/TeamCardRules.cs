using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>What the team cards D3, D4, D6, D7 and D8 change. The match, a client, the bots and the HUD all ask here.</summary>
    public static class TeamCardRules
    {
        /// <summary>Whether the team has it.</summary>
        public static bool Has(IMatchView view, CardId card) => (view.Cards.Team.Owned & CardOffers.Bit(card)) != 0u;

        /// <summary>D3: from the switch to the open gate.</summary>
        public static float GateSeconds(IMatchView view, int gateId)
        {
            float seconds = gateId == 0 ? view.Config.Rescue.gate1OpenSeconds : view.Config.Rescue.gate2OpenSeconds;
            return Has(view, CardId.D3) ? seconds * view.Config.Cards.gateOpenScale : seconds;
        }

        /// <summary>D3: how many times the usual number come when it was a gate that called them.</summary>
        internal static float GateHordeScale(IMatchView view) => Has(view, CardId.D3) ? view.Config.Cards.gateHordeScale : 1f;

        /// <summary>D4: the shortest rest between two hordes.</summary>
        internal static float RestSeconds(IMatchView view)
        {
            float rest = view.Config.Director.restMinSeconds;
            return Has(view, CardId.D4) ? Mathf.Min(rest, view.Config.Cards.bellRestSeconds) : rest;
        }

        /// <summary>D4: so long before a horde comes out the bell rings. Zero without the card.</summary>
        internal static float BellSeconds(IMatchView view) => Has(view, CardId.D4) ? view.Config.Cards.bellSeconds : 0f;

        /// <summary>D4: walls do not muffle a special zombie that is this near. Zero without the card.</summary>
        public static float HearsSpecialsWithin(IMatchView view) => Has(view, CardId.D4) ? view.Config.Cards.bellHearRange : 0f;

        /// <summary>D6: the loudspeaker is there and has not been used in this stand.</summary>
        public static bool HornIsReady(IMatchView view) => view.Cards.Team.Horn == HornMode.Ready && view.Match.Phase == MatchPhase.Holdout;

        /// <summary>D7: whoever takes this item calls zombies.</summary>
        public static bool CallsZombies(IMatchView view, int pickupId) => view.Cards.Team.IsStashed(pickupId) && view.Pickup(pickupId).Available;

        /// <summary>D8: a reload that starts now takes nothing from the reserve.</summary>
        public static bool IsSpree(IMatchView view) => view.Cards.Team.SpreeLeft > SimTime.Epsilon;

        /// <summary>Whether the card does something right now; the HUD marks it then.</summary>
        internal static bool IsActiveNow(IMatchView view, CardId card)
        {
            switch (card)
            {
                case CardId.D3:
                    for (int id = 0; id < view.GateCount; id++) if (view.Gate(id).Mode == GateMode.Opening) return true;
                    return false;
                case CardId.D6: return view.Cards.Team.Horn == HornMode.Playing;
                case CardId.D8: return IsSpree(view);
                default: return false;
            }
        }
    }
}
