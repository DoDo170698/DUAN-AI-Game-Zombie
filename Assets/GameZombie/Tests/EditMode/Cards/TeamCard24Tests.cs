using System.Collections.Generic;
using System.Linq;
using GameZombie.Net;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>GT-03. D3, D4, D6, D7 and D8: what each card of the team does, what it costs and that nothing of it is left without the card.</summary>
    public class TeamCard24Tests
    {
        private static readonly CardId[] New = { CardId.D3, CardId.D4, CardId.D6, CardId.D7, CardId.D8 };

        /// <summary>The radio is called, so the stand is on. Nobody else does anything.</summary>
        private static void Stand(MatchFixture m)
        {
            m.Place(0, m.Level.RadioPosition + new Vector3(0f, -1f, -1f));
            m.HoldInteract(0, InteractKind.CallRescue, 0);
            for (int i = 0; i < 300 && m.Sim.Match.Phase != MatchPhase.Holdout; i++) m.Ticks(1);
            Assert.AreEqual(MatchPhase.Holdout, m.Sim.Match.Phase);
            m.Release(0);
        }

        [Test]
        public void TheyAreOffUntilTheConfigSwitchesThemOn()
        {
            var config = new MatchConfig();
            foreach (CardId id in New)
            {
                CardDef card = config.Cards.Find(id);
                Assert.IsTrue(card.team && !card.enabled, id.ToString());
            }
            for (ulong seed = 1; seed <= 200; seed++) Assert.IsFalse(CardOffers.Team(seed, 0, 0u, config.Cards).Cards().Any(New.Contains));
        }

        // D3 Mở Vội ------------------------------------------------------------------------------------------------------

        [TestCase(true)]
        [TestCase(false)]
        public void D3_TheGateOpensInHalfTheTime(bool owned)
        {
            MatchFixture m = CardKit.Calm();
            if (owned) m.Give(0, CardId.D3);
            float whole = m.Config.Rescue.gate1OpenSeconds, seconds = owned ? whole * 0.5f : whole;
            Assert.AreEqual(seconds, TeamCardRules.GateSeconds(m.Sim, 0));
            m.Sim.Context.Gates[0].Mode = GateMode.Closed;
            m.Place(0, m.Level.Gates[0].SwitchPosition + new Vector3(0f, -1.2f, -1f));
            m.HoldInteract(0, InteractKind.OpenGate, 0);
            for (int i = 0; i < 300 && m.Sim.Gate(0).Mode == GateMode.Closed; i++) m.Ticks(1);
            Assert.AreEqual(owned, CardRules.IsActiveNow(m.Sim, 0, CardId.D3));
            m.Seconds(seconds - 0.2f);
            Assert.AreEqual(GateMode.Opening, m.Sim.Gate(0).Mode);
            m.Seconds(0.4f);
            Assert.AreEqual(GateMode.Open, m.Sim.Gate(0).Mode);
        }

        private static readonly MatchConfig Numbers = new MatchConfig();

        /// <summary>The hordes of a director that is told these numbers for so many seconds.</summary>
        private static List<(float At, SpawnOrder Order)> Hordes(float seconds, float gateAt = -1f, float gateScale = 1f, float rest = 0f, float bell = 0f)
        {
            var director = new Director(Numbers.Director, Numbers.Holdout);
            var input = new DirectorInput { Dt = 0.5f, Match = MatchPhase.Advancing, HumanCount = 1, GateHordeScale = gateScale, RestSeconds = rest, BellSeconds = bell };
            var random = new SimRandom(1, RandomStream.Director);
            var orders = new List<SpawnOrder>();
            var hordes = new List<(float, SpawnOrder)>();
            for (float at = 0.5f; at <= seconds; at += 0.5f)
            {
                input.Elapsed += input.Dt;
                input.GateActivated = Mathf.Approximately(at, gateAt);
                orders.Clear();
                director.Tick(input, ref random, orders);
                foreach (SpawnOrder order in orders) if (order.Kind == SpawnKind.Horde) hordes.Add((at, order));
            }
            return hordes;
        }

        [Test]
        public void D3_Price_OnlyTheHordeOfTheGateIsLarger()
        {
            List<(float At, SpawnOrder Order)> usual = Hordes(400f, 40f), larger = Hordes(400f, 40f, 1.3f);
            Assert.Greater(usual.Count, 2);
            Assert.AreEqual(usual.Select(h => h.At), larger.Select(h => h.At));
            Assert.AreEqual(usual[0].Order.Count * 1.3f, larger[0].Order.Count, 1f);
            Assert.AreEqual(usual.Skip(1).Select(h => h.Order.Count), larger.Skip(1).Select(h => h.Order.Count));
        }

        // D4 Kẻng Báo ----------------------------------------------------------------------------------------------------

        [Test]
        public void D4_TheHordeIsKnownEightSecondsAheadAndTheRestIsShorter()
        {
            List<(float At, SpawnOrder Order)> usual = Hordes(400f), rung = Hordes(400f, rest: 12f, bell: 8f);
            Assert.IsTrue(usual.All(h => h.Order.DelaySeconds == Numbers.Director.hordeWarningSeconds) && rung.All(h => h.Order.DelaySeconds == 8f));
            Assert.AreEqual(usual[0].At, rung[0].At);
            Assert.AreEqual(usual[1].At - (Numbers.Director.restMinSeconds - 12f), rung[1].At, 0.51f);
        }

        /// <summary>The waves of a whole stand: when each was ordered, and the order.</summary>
        private static List<(float At, SpawnOrder Order)> Waves(StageHold hold, int leftBehind, float bell)
        {
            var director = new Director(Numbers.Director, Numbers.Holdout, 1f, hold);
            float whole = LeftBehind.Seconds(leftBehind, Numbers.Director) + (hold?.seconds ?? 150f);
            var input = new DirectorInput { Dt = 0.5f, Match = MatchPhase.Holdout, HumanCount = 1, HoldoutSeconds = whole, LeftBehind = leftBehind, BellSeconds = bell };
            var random = new SimRandom(1, RandomStream.Director);
            var orders = new List<SpawnOrder>();
            var waves = new List<(float, SpawnOrder)>();
            for (float time = 0f; time < whole; time += 0.5f)
            {
                input.PhaseTimeLeft = whole - time;
                orders.Clear();
                director.Tick(input, ref random, orders);
                foreach (SpawnOrder order in orders) if (order.Kind == SpawnKind.HoldoutWave || order.Kind == SpawnKind.FinalWave) waves.Add((time, order));
            }
            return waves;
        }

        /// <summary>They come out at the same moments as without the bell. Only what comes with the call itself cannot be told ahead.</summary>
        [TestCase(false, 0)]
        [TestCase(true, 0)]
        [TestCase(true, 3)]
        public void D4_EveryWaveOfAStandIsToldAheadAndComesWhenItWould(bool stage, int leftBehind)
        {
            StageHold hold = stage ? new StageHold { seconds = 60f, waves = new[] { new HoldWave { at = 5f, size = 18 }, new HoldWave { at = 35f, size = 34 } } } : null;
            List<(float At, SpawnOrder Order)> usual = Waves(hold, leftBehind, 0f), rung = Waves(hold, leftBehind, 8f);
            Assert.AreEqual(usual.Select(w => (w.Order.Kind, w.Order.Count, w.At + w.Order.DelaySeconds)), rung.Select(w => (w.Order.Kind, w.Order.Count, w.At + w.Order.DelaySeconds)));
            Assert.Greater(rung.Count, 1);
            float call = leftBehind > 0 ? LeftBehind.Seconds(leftBehind, Numbers.Director) : 0f;
            foreach ((float at, SpawnOrder order) in rung) if (at > 0f && at != call) Assert.AreEqual(8f, order.DelaySeconds, 0.01f, at + " " + order.Kind);
            Assert.AreEqual(leftBehind > 0 ? 0f : 5f, rung[0].Order.DelaySeconds);
            Assert.IsTrue(usual.All(w => w.Order.DelaySeconds == (w.Order.Kind == SpawnKind.FinalWave ? Numbers.Holdout.finalWaveWarningSeconds : 0f)), "Nothing changes without the card.");
        }

        [Test]
        public void D4_WhatTheMatchTellsTheDirector()
        {
            MatchFixture m = CardKit.Calm();
            Assert.AreEqual((Numbers.Director.restMinSeconds, 0f, 0f), (TeamCardRules.RestSeconds(m.Sim), TeamCardRules.BellSeconds(m.Sim), TeamCardRules.HearsSpecialsWithin(m.Sim)));
            m.Give(0, CardId.D4);
            Assert.AreEqual((12f, 8f, 40f), (TeamCardRules.RestSeconds(m.Sim), TeamCardRules.BellSeconds(m.Sim), TeamCardRules.HearsSpecialsWithin(m.Sim)));
        }

        /// <summary>A whole match of bots: every horde is announced from every side, and comes out when the bell said.</summary>
        [Test]
        public void D4_TheBellNamesTheSideAndTheTime()
        {
            // Nothing hides anybody on this street. In this match the side they were told of can still be used when their time has come.
            var m = new NetFixture(9, crowd: false);
            m.Sim.Context.Cards.Give(0, CardId.D4);
            m.KeepHistory = false;
            var log = new List<GameplayEvent>();
            // The first moment five of them stand there who were not on the street when the bell rang.
            float outAt = -1f, now = 0f;
            var before = new bool[m.Sim.Zombies.Capacity];
            for (int i = 0; i < 9000 && outAt < 0f; i++)
            {
                m.Ticks(1);
                now = m.Sim.Match.Tick * SimTime.TickSeconds;
                foreach (GameplayEvent e in m.Sim.Events) if (e.Type == GameplayEventType.BellRung) log.Add(e);
                int fresh = 0;
                for (int slot = 0; slot < before.Length; slot++)
                {
                    bool alive = m.Sim.Zombies.Get(slot).Mode != ZombieMode.Inactive;
                    if (log.Count == 0) before[slot] = alive;
                    else if (alive && !before[slot]) fresh++;
                }
                if (fresh >= 5) outAt = now;
            }
            Assert.IsNotEmpty(log);
            GameplayEvent first = log[0];
            Assert.AreEqual(first.Param2, log.Count(e => e.Tick == first.Tick));
            Assert.AreEqual(8f, first.Value, 0.1f);
            Assert.Greater(first.Amount, 5);
            Assert.AreEqual(first.Value, outAt - first.Tick * SimTime.TickSeconds, 1.5f);
        }

        // D6 Loa Mồi -----------------------------------------------------------------------------------------------------

        private static MatchFixture WithHorn(bool realHorde = false)
        {
            MatchFixture m = CardKit.Calm(realHorde: realHorde);
            m.Give(0, CardId.D6);
            m.Seconds(2f);
            Assert.AreEqual(HornMode.Ready, m.TeamCards().Horn);
            return m;
        }

        private static void PressHorn(MatchFixture m, int id = 0)
        {
            m.Place(id, m.TeamCards().HornPlace + Vector3.back);
            m.Brains[id].Command.Yaw = 0f;
            m.HoldInteract(id, InteractKind.StartHorn, 0);
            m.Ticks(1);
            m.Release(id);
        }

        [Test]
        public void D6_TheSpeakerStandsBesideTheStandAndPlaysOnce()
        {
            MatchFixture m = WithHorn();
            float away = HordeData.FlatDistance(m.TeamCards().HornPlace, RunRules.StandCenter(m.Sim));
            Assert.That(away, Is.InRange(8.5f, 13.5f));
            PressHorn(m);
            Assert.AreEqual(HornMode.Ready, m.TeamCards().Horn, "Nothing to lure before the stand.");
            Stand(m);
            PressHorn(m);
            Assert.AreEqual((HornMode.Playing, 1), (m.TeamCards().Horn, m.Count(GameplayEventType.HornStarted)));
            Assert.AreEqual(12f, m.TeamCards().HornLeft, 0.1f);
            Assert.IsTrue(CardRules.IsActiveNow(m.Sim, 0, CardId.D6));
            m.Seconds(12.1f);
            Assert.AreEqual(HornMode.Spent, m.TeamCards().Horn);
            PressHorn(m);
            Assert.AreEqual((HornMode.Spent, 1), (m.TeamCards().Horn, m.Count(GameplayEventType.HornStarted)));
        }

        [Test]
        public void D6_ZombiesLeaveThePlayersForIt()
        {
            MatchFixture m = WithHorn(realHorde: true);
            for (int id = 1; id < 6; id++) m.Kill(id);
            Stand(m);
            Vector3 horn = m.TeamCards().HornPlace;
            // Stays far away from everything but the speaker he has just switched on.
            m.Sim.Context.Horde.LureTo(horn, 0f, 0f, 0f);
            int near = m.Spawn(horn + new Vector3(0f, 0f, 20f)), far = m.Spawn(horn + new Vector3(0f, 0f, 50f));
            PressHorn(m);
            m.Place(0, horn + new Vector3(-25f, 0f, 0f));
            m.Seconds(1f);
            Assert.AreEqual(ZombieMode.Investigate, m.Z(near).Mode);
            Assert.AreNotEqual(horn, m.Z(far).LastKnownPosition);
            m.Seconds(6f);
            Assert.Less(HordeData.FlatDistance(horn, m.Z(near).Position), 6f);
            // Whoever comes too close is noticed all the same.
            m.Place(0, m.Z(near).Position + new Vector3(3f, 0f, 0f));
            m.Seconds(1.5f);
            Assert.That(m.Z(near).Mode, Is.EqualTo(ZombieMode.Chase).Or.EqualTo(ZombieMode.Attack));
        }

        [Test]
        public void D6_Price_OneWaveIsLarger()
        {
            MatchFixture m = WithHorn();
            Stand(m);
            Assert.AreEqual(1f, m.Sim.Context.TeamCards.TakeWaveScale());
            PressHorn(m);
            Assert.AreEqual((1.2f, 1f), (m.Sim.Context.TeamCards.TakeWaveScale(), m.Sim.Context.TeamCards.TakeWaveScale()));
        }

        // D7 Mối Quen ----------------------------------------------------------------------------------------------------

        /// <summary>Boxes far from everybody. Those from the third on are empty in this match.</summary>
        private static MatchFixture WithEmptyPlaces(int empty) => CardKit.Calm(change: f =>
            f.Level.Pickups = f.Level.Pickups.Concat(Enumerable.Range(2, empty).Select(id => new PickupState
            {
                Id = id, Kind = id % 2 == 0 ? PickupKind.AmmoBox : PickupKind.Medkit, Position = new Vector3(-200f - 5f * id, 0f, -100f), Available = true
            })).ToArray());

        private static void Empty(MatchFixture m, int from)
        {
            for (int id = from; id < m.Sim.PickupCount; id++) m.Sim.Context.Layout.PickupActive[id] = m.Sim.Context.Pickups[id].Available = false;
        }

        [Test]
        public void D7_ThreeItemsMoreAndEachOneCallsZombies()
        {
            MatchFixture m = WithEmptyPlaces(6);
            Empty(m, 2);
            m.Give(0, CardId.D7);
            int[] stash = Enumerable.Range(0, m.Sim.PickupCount).Where(id => m.TeamCards().IsStashed(id)).ToArray();
            Assert.AreEqual(3, stash.Length);
            Assert.IsTrue(stash.All(id => id >= 2 && m.Sim.Pickup(id).Available && TeamCardRules.CallsZombies(m.Sim, id)));
            Assert.IsFalse(TeamCardRules.CallsZombies(m.Sim, MatchFixture.Medkit));
            foreach (int id in stash)
            {
                m.Sim.Context.Survivors[0].Medkits = 0;
                m.Sim.Context.Survivors[0].Primary.Reserve = 0;
                m.Place(0, m.Sim.Pickup(id).Position + Vector3.back);
                m.HoldInteract(0, InteractKind.Pickup, id);
                m.Ticks(1);
                m.Release(0);
                Assert.IsFalse(m.Sim.Pickup(id).Available || TeamCardRules.CallsZombies(m.Sim, id));
                Assert.That(m.Last(GameplayEventType.StashTaken).Amount, Is.InRange(4, 6));
            }
            Assert.AreEqual(3, m.Count(GameplayEventType.StashTaken));
        }

        [Test]
        public void D7_AFullLevelHasNoPlaceForIt()
        {
            MatchFixture m = WithEmptyPlaces(1);
            Empty(m, 2);
            m.Give(0, CardId.D7);
            Assert.AreEqual(1, Enumerable.Range(0, m.Sim.PickupCount).Count(id => m.TeamCards().IsStashed(id)));
        }

        // D8 Xả Kho ------------------------------------------------------------------------------------------------------

        [Test]
        public void D8_ReloadsAreFreeForTwentySeconds()
        {
            MatchFixture m = CardKit.Calm();
            m.Give(0, CardId.D8);
            m.Seconds(1f);
            Assert.IsFalse(TeamCardRules.IsSpree(m.Sim));
            Stand(m);
            m.Ticks(2);
            Assert.AreEqual(20f, m.TeamCards().SpreeLeft, 0.3f);
            void Reload(int left, int reserve)
            {
                m.Sim.Context.Survivors[0].Primary.Magazine = left;
                m.Sim.Context.Survivors[0].Primary.Reserve = reserve;
                m.Hold(0, CommandButtons.Reload);
                m.Ticks(2);
                m.Release(0);
                m.Seconds(3.5f);
            }
            int full = m.Config.Weapons[1].magazineSize;
            Reload(3, 60);
            Assert.AreEqual((full, 60), (m.S(0).Primary.Magazine, m.Reserve(0)));
            Reload(3, 0);
            Assert.AreEqual((full, 0), (m.S(0).Primary.Magazine, m.Reserve(0)), "Even with empty pockets.");
            m.Seconds(14f);
            Assert.AreEqual(0f, m.TeamCards().SpreeLeft);
            Reload(3, 60);
            Assert.AreEqual((full, 60 - (full - 3)), (m.S(0).Primary.Magazine, m.Reserve(0)));
            Reload(3, 0);
            Assert.AreEqual((3, 0), (m.S(0).Primary.Magazine, m.Reserve(0)));
        }

        [Test]
        public void D8_Price_TwoBoxesLessButNeverTheLastOne()
        {
            int Boxes(MatchFixture m) => Enumerable.Range(0, m.Sim.PickupCount).Count(id => m.Sim.Pickup(id).Available && m.Sim.Pickup(id).Kind == PickupKind.AmmoBox);
            foreach ((int more, int less) in new[] { (8, 2), (2, 1), (0, 0) })
            {
                MatchFixture m = WithEmptyPlaces(more);
                int before = Boxes(m);
                m.Give(0, CardId.D8);
                Assert.AreEqual(before - less, Boxes(m));
                Assert.GreaterOrEqual(Boxes(m), 1);
            }
        }

        // Another machine ------------------------------------------------------------------------------------------------

        [Test]
        public void AClientSeesTheSpeakerTheStashAndTheClocks()
        {
            var m = new NetFixture(1, crowd: false);
            TestClient client = m.Connect(1);
            m.Seconds(1f);
            ref TeamCardState team = ref m.Sim.Context.Cards.TeamState;
            // Without D6 the match itself leaves the speaker alone.
            team.Owned |= CardKit.Bit(CardId.D7) | CardKit.Bit(CardId.D8);
            (team.Horn, team.HornPlace, team.Stash) = (HornMode.Playing, new Vector3(-12.5f, 0f, 30.25f), 1u | 2u << 8);
            m.BeforeTick = () =>
            {
                m.Sim.Context.Match.Phase = MatchPhase.Holdout;
                m.Sim.Context.Match.PhaseTimeLeft = 60f;
                (m.Sim.Context.Cards.TeamState.HornLeft, m.Sim.Context.Cards.TeamState.SpreeLeft) = (7f, 15f);
            };
            m.Seconds(1f);
            TeamCardState shown = client.View.Cards.Team;
            Assert.AreEqual((team.Owned, HornMode.Playing, 1u | 2u << 8), (shown.Owned, shown.Horn, shown.Stash));
            Assert.AreEqual(7f, shown.HornLeft, 0.2f);
            Assert.AreEqual(15f, shown.SpreeLeft, 0.2f);
            Assert.Less(Vector3.Distance(team.HornPlace, shown.HornPlace), 0.05f);
            Assert.IsTrue(shown.IsStashed(0) && shown.IsStashed(1) && !shown.IsStashed(2));
        }

        /// <summary>The own reload during the sale is worked out ahead, so the count of the rounds must not jump back.</summary>
        [Test]
        public void D8_AClientForeseesTheFreeReload()
        {
            var m = new NetFixture(1, crowd: false);
            TestClient client = m.Connect(1, 0f, 0.075f, predicts: true);
            m.Seconds(2f);
            int id = client.Net.SurvivorId;
            m.BeforeTick = () =>
            {
                m.Sim.Context.Match.Phase = MatchPhase.Holdout;
                m.Sim.Context.Match.PhaseTimeLeft = 60f;
                m.Sim.Context.Cards.TeamState.SpreeLeft = 15f;
            };
            m.Seconds(1f);
            m.Sim.Context.Survivors[id].Primary.Magazine = 3;
            m.Seconds(0.5f);
            int reserve = m.Sim.Survivor(id).Primary.Reserve, before = client.Net.Prediction.Corrections;
            client.Brain.Command.Buttons = CommandButtons.Reload;
            m.Ticks(4);
            client.Brain.Command.Buttons = CommandButtons.None;
            var seen = new HashSet<int>();
            m.Seconds(4f, () => seen.Add(client.View.Survivor(id).Primary.Reserve));
            Assert.AreEqual(m.Config.Weapons[(int)m.Sim.Survivor(id).Primary.Id].magazineSize, m.Sim.Survivor(id).Primary.Magazine);
            CollectionAssert.AreEqual(new[] { reserve }, seen);
            Assert.LessOrEqual(client.Net.Prediction.Corrections - before, 1);
        }

        // Bots -----------------------------------------------------------------------------------------------------------

        [Test]
        public void ABotSwitchesTheSpeakerOnWhenManyCome()
        {
            MatchFixture m = WithHorn(realHorde: true);
            Stand(m);
            Vector3 center = RunRules.StandCenter(m.Sim);
            for (int id = 0; id < 6; id++) m.Place(id, center + new Vector3(id - 3f, 0f, 0f));
            for (int id = 1; id < 6; id++) m.Sim.SetBrain(id, null);
            m.Seconds(3f);
            Assert.AreEqual(HornMode.Ready, m.TeamCards().Horn, "Two or three are no reason.");
            for (int i = 0; i < 70; i++) m.Spawn(center + SurvivorGeometry.Forward(i * 10f, 0f) * (28f + i / 36 * 2f), kind: SpawnKind.Horde, clue: center);
            for (int i = 0; i < 600 && m.TeamCards().Horn == HornMode.Ready; i++)
            {
                m.Ticks(1);
                for (int id = 0; id < 6; id++) m.Sim.Context.Survivors[id].Health = 100;
            }
            Assert.AreEqual(1, m.Count(GameplayEventType.HornStarted));
            Assert.Greater(m.Last(GameplayEventType.HornStarted).ActorId, 0);
        }
    }
}
