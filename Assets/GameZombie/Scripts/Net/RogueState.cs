using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Net
{
    /// <summary>Cards, special zombies and dropped ammunition as small integers.</summary>
    internal static class RogueQuantizer
    {
        public static readonly int LastCard = Enum.GetValues(typeof(CardId)).Length - 1, LastSpecial = Enum.GetValues(typeof(SpecialKind)).Length - 1,
            LastPhase = Enum.GetValues(typeof(SpecialPhase)).Length - 1;

        /// <summary>The bar on the card C16 moves in tenths of a second.</summary>
        public const float LampSteps = 10f;

        public static void Fill(IMatchView view, WorldLayout layout, uint tick, int[] target)
        {
            for (int id = 0; id < layout.Survivors; id++) FillHand(view.Cards.Hand(id), tick, target, layout.HandAt(id));
            FillTeam(view.Cards.Team, tick, target, layout.TeamAt);
            for (int index = 0; index < WorldLayout.MostSpecials; index++) FillSpecial(view, index, tick, target, layout.SpecialAt(index));
            int drop = 0;
            for (int id = 0; id < layout.Pickups && drop < layout.Drops; id++)
            {
                ref readonly PickupState pickup = ref view.Pickup(id);
                if (pickup.Kind != PickupKind.AmmoHalf) continue;
                int at = layout.DropAt(drop++);
                target[at + DropField.X] = Quantize.Xz(pickup.Position.x);
                target[at + DropField.Y] = Quantize.Y(pickup.Position.y);
                target[at + DropField.Z] = Quantize.Xz(pickup.Position.z);
            }
        }

        private static void FillHand(in HandState hand, uint tick, int[] target, int at)
        {
            target[at + HandField.Owned] = (int)hand.Owned;
            FillOffer(hand.Offer, hand.Turns, target, at + HandField.Offer);
            target[at + HandField.Rerolls] = hand.RerollsLeft > 0 ? 1 : 0;
            target[at + HandField.LureEnd] = Quantize.EndTick(hand.LureLeft, tick);
            target[at + HandField.LureReady] = Quantize.EndTick(hand.LureCooldownLeft, tick);
            target[at + HandField.BlockReady] = Quantize.EndTick(hand.BlockCooldownLeft, tick);
            target[at + HandField.WhistleReady] = Quantize.EndTick(hand.WhistleCooldownLeft, tick);
            target[at + HandField.SteadyEnd] = Quantize.EndTick(hand.SteadyLeft, tick);
            target[at + HandField.LidReady] = Quantize.EndTick(hand.LidCooldownLeft, tick);
            target[at + HandField.Hidden] = hand.Hidden ? 1 : 0;
            target[at + HandField.Lamp] = Mathf.Clamp(Mathf.CeilToInt(hand.LampLeft * LampSteps), 0, 63);
        }

        private static void FillTeam(in TeamCardState team, uint tick, int[] target, int at)
        {
            target[at + TeamField.Owned] = (int)team.Owned;
            FillOffer(team.Offer, team.Turns, target, at + TeamField.Offer);
            target[at + TeamField.Cabinets] = team.OpenedCabinets & 3;
            target[at + TeamField.Votes] = team.Votes & 0xFFF;
            target[at + TeamField.VoteEnd] = Quantize.EndTick(team.VoteLeft, tick);
            target[at + TeamField.Spree] = Quantize.EndTick(team.SpreeLeft, tick);
            target[at + TeamField.Horn] = (int)team.Horn;
            target[at + TeamField.HornEnd] = Quantize.EndTick(team.HornLeft, tick);
            target[at + TeamField.HornX] = team.Horn == HornMode.None ? 0 : Quantize.Xz(team.HornPlace.x);
            target[at + TeamField.HornY] = team.Horn == HornMode.None ? 0 : Quantize.Y(team.HornPlace.y);
            target[at + TeamField.HornZ] = team.Horn == HornMode.None ? 0 : Quantize.Xz(team.HornPlace.z);
            target[at + TeamField.Stash] = (int)team.Stash;
        }

        private static void FillOffer(in CardOffer offer, int turns, int[] target, int at)
        {
            target[at + OfferField.A] = (int)offer.A;
            target[at + OfferField.B] = (int)offer.B;
            target[at + OfferField.C] = (int)offer.C;
            target[at + OfferField.Number] = offer.Number & 15;
            target[at + OfferField.Turns] = Mathf.Clamp(turns, 0, 7);
        }

        private static void FillSpecial(IMatchView view, int index, uint tick, int[] target, int at)
        {
            ISpecialView specials = view.Specials;
            if (index >= specials.Capacity || specials.Get(index).Kind == SpecialKind.None)
            {
                Array.Clear(target, at, WorldLayout.Special.Count);
                return;
            }
            ref readonly SpecialState special = ref specials.Get(index);
            int whole = view.Config.Specials.Of(special.Kind).partHealth;
            target[at + SpecialField.Kind] = (int)special.Kind;
            target[at + SpecialField.Slot] = special.Slot;
            target[at + SpecialField.Phase] = (int)special.Phase;
            target[at + SpecialField.Revealed] = special.Revealed ? 1 : 0;
            target[at + SpecialField.Countered] = special.Countered ? 1 : 0;
            target[at + SpecialField.PartHealth] = Percent(special.PartHealth, whole);
            target[at + SpecialField.OtherPartHealth] = Percent(special.OtherPartHealth, whole);
            target[at + SpecialField.PhaseEnd] = Quantize.EndTick(special.PhaseLeft, tick);
            target[at + SpecialField.Watchers] = special.Watchers & 63;
        }

        /// <summary>Rounded up: a part that still holds never looks broken.</summary>
        private static int Percent(int health, int whole) => whole > 0 ? Mathf.Clamp(Mathf.CeilToInt(100f * health / whole), 0, 100) : 0;

        /// <summary>Cards and kinds that this build does not know, and slots that do not exist.</summary>
        public static bool IsValid(int[] values, WorldLayout layout)
        {
            bool valid = IsOffer(values, layout.TeamAt + TeamField.Offer);
            for (int id = 0; id < layout.Survivors; id++) valid &= IsOffer(values, layout.HandAt(id) + HandField.Offer);
            for (int index = 0; index < WorldLayout.MostSpecials; index++)
            {
                int at = layout.SpecialAt(index);
                valid &= values[at + SpecialField.Kind] <= LastSpecial && values[at + SpecialField.Phase] <= LastPhase &&
                         (values[at + SpecialField.Kind] == 0 || values[at + SpecialField.Slot] < layout.Zombies);
            }
            return valid;
        }

        private static bool IsOffer(int[] values, int at) =>
            values[at + OfferField.A] <= LastCard && values[at + OfferField.B] <= LastCard && values[at + OfferField.C] <= LastCard;
    }

    /// <summary>The cards as the client shows them. How long an offer has been open is not replicated: only bots ask for it.</summary>
    internal sealed class RemoteCards : ICardView
    {
        private readonly HandState[] _hands;
        private TeamCardState _team = new TeamCardState { VoteLeft = -1f };

        public RemoteCards(int survivors) => _hands = new HandState[survivors];

        public ref readonly HandState Hand(int survivorId) => ref _hands[survivorId];
        public ref readonly TeamCardState Team => ref _team;

        public void Show(int[] values, WorldLayout layout, uint tick)
        {
            for (int id = 0; id < _hands.Length; id++)
            {
                int at = layout.HandAt(id);
                _hands[id] = new HandState
                {
                    Owned = (uint)values[at + HandField.Owned], Offer = OfferOf(values, at + HandField.Offer),
                    Turns = (byte)values[at + HandField.Offer + OfferField.Turns], RerollsLeft = (byte)values[at + HandField.Rerolls],
                    LureLeft = Quantize.SecondsLeft(values[at + HandField.LureEnd], tick),
                    LureCooldownLeft = Quantize.SecondsLeft(values[at + HandField.LureReady], tick),
                    BlockCooldownLeft = Quantize.SecondsLeft(values[at + HandField.BlockReady], tick),
                    WhistleCooldownLeft = Quantize.SecondsLeft(values[at + HandField.WhistleReady], tick),
                    SteadyLeft = Quantize.SecondsLeft(values[at + HandField.SteadyEnd], tick),
                    LidCooldownLeft = Quantize.SecondsLeft(values[at + HandField.LidReady], tick),
                    LampLeft = values[at + HandField.Lamp] / RogueQuantizer.LampSteps,
                    Hidden = values[at + HandField.Hidden] != 0
                };
            }
            int team = layout.TeamAt, end = values[team + TeamField.VoteEnd];
            _team = new TeamCardState
            {
                Owned = (uint)values[team + TeamField.Owned], Offer = OfferOf(values, team + TeamField.Offer),
                Turns = (byte)values[team + TeamField.Offer + OfferField.Turns], OpenedCabinets = (byte)values[team + TeamField.Cabinets],
                Votes = (ushort)values[team + TeamField.Votes], VoteLeft = end == 0 ? -1f : Quantize.SecondsLeft(end, tick),
                SpreeLeft = Quantize.SecondsLeft(values[team + TeamField.Spree], tick),
                Horn = (HornMode)values[team + TeamField.Horn], HornLeft = Quantize.SecondsLeft(values[team + TeamField.HornEnd], tick),
                HornPlace = new Vector3(Quantize.Xz(values[team + TeamField.HornX]), Quantize.Y(values[team + TeamField.HornY]), Quantize.Xz(values[team + TeamField.HornZ])),
                Stash = (uint)values[team + TeamField.Stash]
            };
        }

        private static CardOffer OfferOf(int[] values, int at) => new CardOffer
        {
            A = (CardId)values[at + OfferField.A], B = (CardId)values[at + OfferField.B], C = (CardId)values[at + OfferField.C],
            Number = (byte)values[at + OfferField.Number]
        };
    }

    /// <summary>The special zombies as the client shows them.</summary>
    internal sealed class RemoteSpecials : ISpecialView
    {
        private readonly SpecialState[] _states = new SpecialState[WorldLayout.MostSpecials];
        private readonly sbyte[] _indexOf;

        public RemoteSpecials(int zombies)
        {
            _indexOf = new sbyte[zombies];
            for (int slot = 0; slot < zombies; slot++) _indexOf[slot] = -1;
        }

        public int Capacity => _states.Length;
        public ref readonly SpecialState Get(int index) => ref _states[index];
        public int IndexOf(int slot) => slot >= 0 && slot < _indexOf.Length ? _indexOf[slot] : -1;

        /// <summary>For what the client knows better than the picture.</summary>
        public void Set(int index, in SpecialState state) => _states[index] = state;

        /// <param name="zombies">Already at the same step.</param>
        public void Show(int[] values, WorldLayout layout, uint tick, ZombieState[] zombies, SpecialConfig config)
        {
            for (int index = 0; index < _states.Length; index++)
                if (_states[index].Kind != SpecialKind.None) _indexOf[_states[index].Slot] = -1;
            for (int index = 0; index < _states.Length; index++)
            {
                int at = layout.SpecialAt(index), slot = values[at + SpecialField.Slot];
                var kind = (SpecialKind)values[at + SpecialField.Kind];
                _states[index] = default;
                if (kind == SpecialKind.None || zombies[slot].Mode == ZombieMode.Inactive) continue;
                _indexOf[slot] = (sbyte)index;
                _states[index] = new SpecialState
                {
                    Kind = kind, Phase = (SpecialPhase)values[at + SpecialField.Phase], Slot = (ushort)slot, Generation = zombies[slot].Generation,
                    PartHealth = Mathf.CeilToInt(values[at + SpecialField.PartHealth] * 0.01f * config.Of(kind).partHealth),
                    OtherPartHealth = Mathf.CeilToInt(values[at + SpecialField.OtherPartHealth] * 0.01f * config.Of(kind).partHealth),
                    PhaseLeft = Quantize.SecondsLeft(values[at + SpecialField.PhaseEnd], tick), Watchers = (byte)values[at + SpecialField.Watchers],
                    Revealed = values[at + SpecialField.Revealed] != 0, Countered = values[at + SpecialField.Countered] != 0
                };
            }
        }
    }
}
