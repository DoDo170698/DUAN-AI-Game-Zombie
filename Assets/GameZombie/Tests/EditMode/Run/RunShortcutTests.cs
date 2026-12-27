using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>-gz-stage: a stage without the ones before it.</summary>
    public class RunShortcutTests
    {
        private static RunCarry At(int number, ulong seed = 7, WeaponId primary = WeaponId.Shotgun)
        {
            var run = new RunDirector(new MatchConfig(), null);
            run.BeginAt(seed, number, primary);
            Assert.IsFalse(run.Saves);
            return run.Carry;
        }

        private static int Count(uint bits)
        {
            int count = 0;
            for (; bits != 0u; bits &= bits - 1) count++;
            return count;
        }

        [Test]
        public void TheFirstStageBringsNothingAlong()
        {
            RunCarry carry = At(1);
            Assert.AreEqual((0, 7ul), ((int)carry.Stage, carry.RunSeed));
            Assert.IsNull(carry.Team);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => At(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => At(5));
        }

        [Test]
        public void TheTeamOwnsWhatTheSafeRoomsWouldHaveGiven([Values(2, 3, 4)] int number)
        {
            var config = new MatchConfig();
            for (ulong seed = 1; seed <= 40; seed++)
            {
                RunCarry carry = At(number, seed);
                Assert.IsTrue(RunRules.IsValid(carry, config), "seed " + seed);
                Assert.AreEqual(number - 1, carry.Stage);
                Assert.AreEqual(number - 1, Count(carry.TeamCards), "one team card a room");
                Assert.AreEqual(WeaponId.Shotgun, carry.Team[0].Primary.Id);
                foreach (CarriedSurvivor s in carry.Team)
                {
                    Assert.AreEqual(number, Count(s.Cards), "the first card and one a room");
                    Assert.AreEqual((number, 0), ((int)s.TurnsDone, (int)s.Turns));
                    Assert.GreaterOrEqual(s.Health, config.Run.safeHealth);
                    Assert.GreaterOrEqual(s.Medkits, config.Run.safeMedkits);
                    Assert.GreaterOrEqual(s.Primary.Reserve, config.Weapons[(int)s.Primary.Id].reserveMax * config.Run.safeAmmoShare - 0.01f);
                }
            }
        }

        [Test]
        public void TheSameSeedGivesTheSameTeamAndOthersDiffer()
        {
            RunCarry a = At(4, 3), b = At(4, 3), c = At(4, 4);
            Assert.AreEqual((a.Choices, a.TeamCards), (b.Choices, b.TeamCards));
            for (int id = 0; id < 6; id++) Assert.AreEqual(a.Team[id], b.Team[id]);
            bool differs = false;
            for (int id = 0; id < 6; id++) differs |= a.Team[id].Cards != c.Team[id].Cards;
            Assert.IsTrue(differs);
            int roads = 0;
            for (ulong seed = 1; seed <= 60; seed++) roads |= 1 << At(4, seed).Choices;
            Assert.AreEqual(0xff, roads, "every way through the town comes up");
        }

        [Test]
        public void AMatchStartsWithIt()
        {
            MatchFixture m = CardKit.Match(new MatchSetup { Seed = 1, Carry = At(4) });
            m.Ticks(60);
            Assert.AreEqual((3, 4), ((int)m.Sim.Run.State.Stage, (int)m.Sim.Run.State.StageCount));
            Assert.AreEqual(4, Count(m.Sim.Cards.Hand(2).Owned));
            Assert.AreEqual(WeaponId.Shotgun, m.Sim.Survivor(0).Primary.Id);
        }
    }
}
