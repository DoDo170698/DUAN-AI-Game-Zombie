using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>Matches with cabinets next to the gates, and short names for what the card tests do all the time.</summary>
    internal static class CardKit
    {
        public static readonly CardId[] Personal = { CardId.C01, CardId.C07, CardId.C08, CardId.C12, CardId.C13, CardId.C14, CardId.C15 };
        public static readonly CardId[] Team = { CardId.D1, CardId.D2, CardId.D5 };
        /// <summary>The loud and the quiet ones. They are off until the match switches them on.</summary>
        public static readonly CardId[] Later = { CardId.C02, CardId.C03, CardId.C04, CardId.C05, CardId.C06 };

        public static MatchFixture Match(MatchSetup setup = null, bool realHorde = false, Action<MatchFixture> change = null) =>
            new MatchFixture(setup, realHorde, f =>
            {
                f.Level.Cabinets = new[]
                {
                    new CabinetDef { Id = 0, GateId = 0, Position = new Vector3(8f, 1f, 18f) },
                    new CabinetDef { Id = 1, GateId = 1, Position = new Vector3(8f, 1f, 38f) }
                };
                // Nobody fights on the way in these matches, and nothing is said to be left there.
                foreach (StageNumbers stage in f.Config.Run.stages) stage.wayZombies = 0;
                change?.Invoke(f);
            });

        /// <summary>Nothing is open: the starting turn is out of the way.</summary>
        public static MatchFixture Calm(WeaponId primary = WeaponId.Rifle, bool realHorde = false, Action<MatchFixture> change = null)
        {
            var match = Match(new MatchSetup { Seed = 1, HumanPrimary = primary }, realHorde, f =>
            {
                f.Config.Cards.cards = f.Config.Cards.cards.Select(c =>
                    new CardDef { id = c.id, group = c.group, rarity = c.rarity, team = c.team, botRefuses = c.botRefuses, enabled = false }).ToArray();
                change?.Invoke(f);
            });
            return match;
        }

        /// <summary>The same with real zombies on an endless floor, without gates and cabinets. Only the listed survivors are alive.</summary>
        public static MatchFixture Field(WeaponId primary, params int[] present)
        {
            MatchFixture match = Calm(primary, true, f =>
            {
                f.Level.Gates = new GateDef[0];
                f.Level.Cabinets = new CabinetDef[0];
                f.Level.RegionAnchors = new[] { new Vector3(0f, 0f, 5f) };
            });
            for (int id = 0; id < 6; id++) if (!present.Contains(id)) match.Kill(id);
            match.Ticks(1);
            match.Log.Clear();
            return match;
        }

        public static void Give(this MatchFixture m, int id, params CardId[] cards)
        {
            foreach (CardId card in cards) m.Sim.Context.Cards.Give(id, card);
        }

        public static HandState Hand(this MatchFixture m, int id) => m.Sim.Cards.Hand(id);
        public static TeamCardState TeamCards(this MatchFixture m) => m.Sim.Cards.Team;
        public static uint Bit(CardId card) => 1u << (int)card;
        public static bool Owns(this MatchFixture m, int id, CardId card) => (m.Hand(id).Owned & Bit(card)) != 0u;

        /// <summary>One press with the number of the offer that is open now.</summary>
        public static void Press(this MatchFixture m, int id, CardAction action, int? offer = null)
        {
            byte number = action >= CardAction.Vote1 ? m.TeamCards().Offer.Number : m.Hand(id).Offer.Number;
            m.Brains[id].Command.Card = action;
            m.Brains[id].Command.CardOffer = (byte)(offer ?? number);
            m.Ticks(1);
            m.Brains[id].Command.Card = CardAction.None;
            m.Brains[id].Command.CardOffer = 0;
            m.Ticks(1);
        }

        public static void Humans(this MatchFixture m, params int[] ids)
        {
            for (int id = 0; id < m.Brains.Length; id++)
            {
                m.Brains[id] = new ScriptedBrain { Human = ids.Contains(id) };
                m.Sim.SetBrain(id, m.Brains[id]);
            }
        }

        public static void OpenGate(this MatchFixture m, int gate)
        {
            m.Sim.Context.Gates[gate].Mode = GateMode.Open;
            m.Sim.Context.Gates[gate].Progress = 1f;
        }

        public static void OpenCabinet(this MatchFixture m, int cabinet)
        {
            m.OpenGate(m.Level.Cabinets[cabinet].GateId);
            m.Sim.Context.Cards.OpenCabinet(0, cabinet);
        }

        public static IEnumerable<CardId> Cards(this CardOffer offer) => new[] { offer.A, offer.B, offer.C }.Where(c => c != CardId.None);
        public static int Reserve(this MatchFixture m, int id) => m.S(id).Primary.Reserve;
    }

    /// <summary>Stands still and picks cards the way bots do.</summary>
    internal sealed class PickingBot : ISurvivorBrain
    {
        public bool IsHuman => false;
        public void OnAttached(int survivorId) { }
        public void OnDetached() { }

        public SurvivorCommand Think(in BrainContext ctx)
        {
            var command = new SurvivorCommand();
            BotCards.Fill(ref command, ctx.View, ctx.SelfId);
            return command;
        }
    }
}
