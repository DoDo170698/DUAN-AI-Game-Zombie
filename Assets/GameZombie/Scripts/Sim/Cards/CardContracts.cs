using System;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Saved and sent as a number: new cards go to the end.</summary>
    public enum CardId : byte { None, C01, C07, C08, C12, C13, C14, C15, D1, D2, D5, C02, C03, C04, C05, C06, C09, C10, C11, C16, D3, D4, D6, D7, D8 }
    /// <summary>Loud, quiet, close together, risky, handy.</summary>
    public enum CardGroup : byte { On, Im, Ke, Lieu, Kheo }
    public enum CardRarity : byte { Common, Rare, Unique }

    /// <summary>Three cards to pick from. A place stays None when there are not enough cards left.</summary>
    public struct CardOffer
    {
        public CardId A, B, C;
        /// <summary>1 to 15 and round again, a new one for every offer. Zero: there is no offer.</summary>
        public byte Number;

        public CardId this[int index] => index == 0 ? A : index == 1 ? B : index == 2 ? C : CardId.None;
    }

    /// <summary>The cards of one survivor. Times are seconds left unless they say otherwise.</summary>
    public struct HandState
    {
        /// <summary>One bit per <see cref="CardId"/>.</summary>
        public uint Owned;
        public CardOffer Offer;
        public byte Turns, RerollsLeft;
        /// <summary>How often the cards of the open turn were changed. For the bots, not replicated.</summary>
        public byte Changed;
        /// <summary>Seconds since the offer appeared, or since the last pick when no turn is open.</summary>
        public float TurnAge;
        public float LureLeft, LureCooldownLeft, BlockCooldownLeft, WhistleCooldownLeft, SteadyLeft, LidCooldownLeft;
        /// <summary>C16: how long the special zombie he has lit stays slow.</summary>
        public float LampLeft;
        /// <summary>Holds his breath (C06).</summary>
        public bool Hidden;
    }

    /// <summary>The loudspeaker of D6: standing there, playing, or used up for this stand.</summary>
    public enum HornMode : byte { None, Ready, Playing, Spent }

    public struct TeamCardState
    {
        /// <summary>One bit per <see cref="CardId"/>.</summary>
        public uint Owned;
        public CardOffer Offer;
        public byte Turns;
        /// <summary>One bit per cabinet.</summary>
        public byte OpenedCabinets;
        /// <summary>Two bits per survivor: 0 has not voted, 1 to 3 is the card.</summary>
        public ushort Votes;
        /// <summary>Below zero while nobody has voted.</summary>
        public float VoteLeft;

        /// <summary>D6. Where it stands, and seconds left while it plays.</summary>
        public Vector3 HornPlace;
        public HornMode Horn;
        public float HornLeft;
        /// <summary>D7: up to three pickups that call zombies, a byte each: the number of the pickup plus one.</summary>
        public uint Stash;
        /// <summary>D8: seconds left in which reloading takes nothing from the reserve.</summary>
        public float SpreeLeft;
        /// <summary>D4: where the next horde comes from, for the bots. Not replicated.</summary>
        public Vector3 BellA, BellB, BellC;
        public float BellLeft;

        public bool IsStashed(int pickupId)
        {
            for (uint left = Stash; left != 0u; left >>= 8) if ((left & 255u) == (uint)pickupId + 1u) return true;
            return false;
        }

        public int VoteOf(int survivorId) => (Votes >> (2 * survivorId)) & 3;
    }

    /// <summary>All cards of a match. Read-only.</summary>
    public interface ICardView
    {
        ref readonly HandState Hand(int survivorId);
        ref readonly TeamCardState Team { get; }
    }

    /// <summary>A match without cards.</summary>
    public sealed class NoCards : ICardView
    {
        public static readonly NoCards Instance = new NoCards();
        private readonly HandState _hand;
        private readonly TeamCardState _team = new TeamCardState { VoteLeft = -1f };

        private NoCards() { }

        public ref readonly HandState Hand(int survivorId) => ref _hand;
        public ref readonly TeamCardState Team => ref _team;
    }
}
