using System;
using System.IO;
using System.Linq;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    /// <summary>A run in a file: played on once, and never a reason to crash.</summary>
    public class RunSaveTests
    {
        private readonly MatchConfig _config = new MatchConfig();
        private string _path;

        [SetUp] public void SetUp() => _path = Path.Combine(Directory.GetCurrentDirectory(), ".tmp", "run-save-test-" + Guid.NewGuid().ToString("N"), "run.json");
        [TearDown] public void TearDown() { if (Directory.Exists(Path.GetDirectoryName(_path))) Directory.Delete(Path.GetDirectoryName(_path), true); }

        private RunSaveStore Store(ulong hash = 5) => new RunSaveStore(_path, hash, _config);

        internal static RunCarry Carry()
        {
            var carry = new RunCarry { RunSeed = ulong.MaxValue - 4ul, Stage = 2, Choices = 3, Elapsed = 640.1f, Kills = 512, TeamCards = CardKit.Bit(CardId.D2), TeamTurns = 1, TeamTurnsDone = 2, RareTeamTurns = 1, Team = RunCarryTests.Fresh() };
            (carry.Team[3].Cards, carry.Team[3].Newest, carry.Team[3].Health) = (CardKit.Bit(CardId.C08) | CardKit.Bit(CardId.C13), CardId.C13, 41);
            carry.Team[3].Stats = new SurvivorStats { Kills = 71, NoiseMade = 12345, WatchTicks = 90 };
            // What was found on the way.
            (carry.Team[3].Throwable, carry.Team[3].Throwables, carry.Team[3].Armor) = (GearKind.Molotov, 2, 65);
            (carry.Team[3].Primary.Rounds, carry.Team[3].Primary.RoundsLeft, carry.Team[3].Primary.Silenced) = (RoundKind.Fire, 17, true);
            carry.Team[3].Pistol = new WeaponState { Id = WeaponId.Revolver, Magazine = 4, Reserve = -1, Rounds = RoundKind.Pierce, RoundsLeft = 3 };
            return carry;
        }

        [Test]
        public void ARunComesBackOnceExactlyAsItWas()
        {
            Assert.IsNull(Store().Peek());
            RunCarry saved = Carry();
            Assert.IsTrue(Store().Save(saved));
            Assert.IsTrue(Store().Save(saved), "Over the old one.");
            Assert.AreEqual(2, Store().Peek().Stage);
            var director = new RunDirector(_config, Store());
            Assert.IsTrue(director.Continue());
            Assert.IsFalse(File.Exists(_path));
            RunCarry back = director.Carry;
            Assert.AreEqual((saved.RunSeed, saved.Stage, saved.Choices, saved.Elapsed, saved.Kills, saved.TeamCards, saved.TeamTurns, saved.TeamTurnsDone),
                (back.RunSeed, back.Stage, back.Choices, back.Elapsed, back.Kills, back.TeamCards, back.TeamTurns, back.TeamTurnsDone));
            Assert.AreEqual(1, back.RareTeamTurns);
            CollectionAssert.AreEqual(saved.Team, back.Team);
            Assert.IsFalse(new RunDirector(_config, Store()).Continue());
        }

        /// <summary>Whatever the player unlocks or chooses in the meantime.</summary>
        [Test]
        public void RP06_AKeptRunGoesOnInTheSameNightWithTheSameCards([Values(0, 2)] int difficulty)
        {
            RunVariantTests.AllCards(_config);
            var variant = new RunVariant((byte)difficulty, RunVariantTests.NewPool);
            var director = new RunDirector(_config, Store());
            director.Begin(9, variant);
            Assert.AreEqual(variant, director.Stage.Variant);
            RunCarry next = Carry();
            (next.Difficulty, next.CardPool) = (director.Carry.Difficulty, director.Carry.CardPool);
            Assert.IsTrue(director.StageEnded(MatchResult.StageCleared, next));

            var later = new RunDirector(_config, Store());
            Assert.AreEqual(variant, later.Kept(out bool broken).Variant);
            Assert.IsFalse(broken);
            Assert.IsTrue(later.Continue());
            Assert.AreEqual(variant, later.Stage.Variant);
            var m = new MatchFixture(new MatchSetup { Seed = 1, Carry = later.Carry }, beforeStart: f => RunVariantTests.AllCards(f.Config));
            Assert.AreEqual((byte)difficulty, m.Sim.Context.Stage.Before.Difficulty);
            CollectionAssert.IsEmpty(m.Sim.Config.Cards.cards.Where(card => card.enabled && !variant.Has(card.id)));
        }

        /// <summary>A backup program may hold it just when the menu looks.</summary>
        [Test]
        public void ARunThatCannotBeReadIsNotLost()
        {
            Store().Save(Carry());
            string good = File.ReadAllText(_path);
            RunSaveStore store = Store();
            var director = new RunDirector(_config, store);
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.IsNull(director.Kept(out bool broken));
                Assert.IsTrue(director.KeptIsUnread && !broken);
                Assert.IsFalse(director.Continue());
            }
            Assert.AreEqual(2, director.Kept(out _).Stage);
            Assert.IsFalse(director.KeptIsUnread);

            // The player begins another one without having heard of this.
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) director.Kept(out _);
            director.Begin(9);
            Assert.IsFalse(File.Exists(_path));
            Assert.AreEqual(good, File.ReadAllText(Path.ChangeExtension(_path, ".bak.json")));
        }

        [Test]
        public void AFileThatIsNotRightIsNoRun()
        {
            void Refused(string why, RunSaveStore store = null)
            {
                store ??= Store();
                Assert.IsNull(store.Peek(), why);
                Assert.IsTrue(store.FoundBroken, why);
                Assert.IsNull(store.Take(), why);
                Assert.IsFalse(File.Exists(_path), why);
            }
            Store().Save(Carry());
            string good = File.ReadAllText(_path);
            Refused("Other rules.", Store(6));
            foreach (string text in new[] { "", "{", "null", "[]", good.Substring(0, good.Length / 2), new string(' ', 100000) + good, good.Replace("\"format\"", "\"f\"") })
            {
                File.WriteAllText(_path, text);
                Refused("A file of " + text.Length);
            }
            void Changed(string why, Action<RunCarry> change)
            {
                RunCarry carry = Carry();
                change(carry);
                Store().Save(carry);
                Refused(why);
            }
            Changed("stage", c => c.Stage = 4);
            Changed("first stage", c => c.Stage = 0);
            Changed("road", c => c.Choices = 4);
            Changed("team", c => c.Team = new CarriedSurvivor[5]);
            Changed("health", c => c.Team[0].Health = 1000);
            Changed("dead", c => c.Team[0].Health = 0);
            Changed("medkits", c => c.Team[0].Medkits = -1);
            Changed("gun", c => c.Team[0].Primary.Id = (WeaponId)WeaponIds.Count);
            Changed("two pistols", c => c.Team[0].Primary.Id = WeaponId.Pistol);
            Changed("a pistol and a revolver", c => c.Team[0].Primary = new WeaponState { Id = WeaponId.Revolver, Reserve = -1 });
            Changed("two rifles", c => c.Team[0].Pistol = c.Team[0].Primary);
            Changed("magazine", c => c.Team[0].Primary.Magazine = 999);
            Changed("ammunition", c => c.Team[0].Primary.Reserve = 99999);
            Changed("rounds without an end", c => c.Team[0].Primary.Rounds = RoundKind.Fire);
            Changed("rounds of no kind", c => c.Team[0].Primary.RoundsLeft = 5);
            Changed("a kind that is none", c => (c.Team[0].Primary.Rounds, c.Team[0].Primary.RoundsLeft) = (RoundKind.Pierce + 1, 5));
            Changed("more rounds than a tin holds", c => (c.Team[0].Pistol.Rounds, c.Team[0].Pistol.RoundsLeft) = (RoundKind.Blast, _config.Gear.tinMost + 1));
            Changed("a grenade too many", c => (c.Team[0].Throwable, c.Team[0].Throwables) = (GearKind.Grenade, _config.Gear.throwMost + 1));
            Changed("no grenade", c => c.Team[0].Throwable = GearKind.Grenade);
            Changed("a number of nothing", c => c.Team[0].Throwables = 1);
            Changed("a vest to throw", c => (c.Team[0].Throwable, c.Team[0].Throwables) = (GearKind.Vest, 1));
            Changed("vest", c => c.Team[0].Armor = _config.Gear.vestPoints + 1);
            Changed("less than no vest", c => c.Team[0].Armor = -1);
            Changed("cards", c => c.Team[0].Cards = 1u << 31);
            Changed("a card of the team", c => c.Team[0].Cards = CardKit.Bit(CardId.D1));
            Changed("newest", c => c.Team[0].Newest = CardId.C01);
            Changed("turns", c => c.Team[0].Turns = 255);
            Changed("difficulty", c => c.Difficulty = 3);
            Changed("too few cards", c => c.CardPool = CardKit.Bit(CardId.D1) | CardKit.Bit(CardId.D2) | CardKit.Bit(CardId.D5) | CardKit.Bit(CardId.C01) | CardKit.Bit(CardId.C07));
            // Before the player could be somebody else.
            File.WriteAllText(_path, good.Replace("\"format\": 3", "\"format\": 2"));
            Refused("An older format.");
        }

        [Test]
        public void TheFileGoesWithTheRun()
        {
            var director = new RunDirector(_config, Store());
            director.Begin(9);
            Assert.AreEqual((RunDirector.SceneFor(RunPlanner.Stage(9, 0, 0, new RunConfig())), (byte)0), (RunDirector.SceneFor(director.Plan), director.Plan.Index));
            Assert.IsTrue(director.StageEnded(MatchResult.StageCleared, Carry()));
            Assert.IsTrue(File.Exists(_path));
            Assert.IsFalse(director.StageEnded(MatchResult.Lost, null));
            Assert.IsNull(director.Carry);
            Assert.IsFalse(File.Exists(_path));
            director.Begin(9);
            director.Saves = false;
            Assert.IsTrue(director.StageEnded(MatchResult.StageCleared, new RunCarry { RunSeed = 9, Stage = 3, Team = RunCarryTests.Fresh() }));
            Assert.IsFalse(File.Exists(_path), "Only one player alone can continue.");
            foreach ((byte choices, string scene) in new[] { ((byte)0, "Stage_P04_P02"), ((byte)2, "Stage_P01_P05") })
                Assert.AreEqual(scene, RunDirector.SceneFor(RunPlanner.Stage(1, 2, choices, RunPlannerTests.AsBefore())));
            Assert.AreEqual("Stage_P03", RunDirector.SceneFor(director.Plan));
        }

        [Test]
        public void ARunInARoomLeavesTheKeptOneAlone()
        {
            Store().Save(Carry());
            var director = new RunDirector(_config, Store()) { Saves = false };
            director.Begin(9);
            Assert.AreEqual(new RunStage(9, 0, 0), director.Stage);
            Assert.IsFalse(director.StageEnded(MatchResult.Lost, null));
            Assert.IsFalse(director.Stage.Exists);
            Assert.AreEqual(2, Store().Peek().Stage);
        }
    }
}
