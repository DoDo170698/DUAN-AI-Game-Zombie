using System;
using GameZombie.Sim;

namespace GameZombie.Host
{
    /// <summary>Leads a team through the stages of a run, each of which is a match of its own.</summary>
    public sealed class RunDirector
    {
        private readonly MatchConfig _match;
        private readonly RunConfig _config;
        private readonly RunSaveStore _store;

        /// <param name="store">Null keeps nothing between two starts of the game.</param>
        public RunDirector(MatchConfig config, RunSaveStore store)
        {
            _match = config ?? throw new ArgumentNullException(nameof(config));
            _config = config.Run;
            _store = store;
        }

        /// <summary>What the team takes into the stage that is on or comes next; null without a run.</summary>
        public RunCarry Carry { get; private set; }
        public RunStage Stage => RunStage.Of(Carry);
        public StagePlan Plan => RunPlanner.Stage(Carry.RunSeed, Carry.Stage, Carry.Choices, _config);
        /// <summary>Whether the run is kept when the game closes. Only for one player alone; a run in a room leaves the kept one as it is.</summary>
        public bool Saves { get; set; } = true;

        /// <summary>A run that could go on, null when there is none. A file that cannot be used is thrown away.</summary>
        public RunCarry Kept(out bool broken)
        {
            RunCarry kept = _store?.Peek();
            broken = kept == null && _store != null && _store.FoundBroken;
            if (broken) _store.Delete();
            return kept;
        }

        /// <summary>After <see cref="Kept"/>: there may be a run, but its file cannot be read now.</summary>
        public bool KeptIsUnread => _store != null && _store.Unread;

        public void Begin(ulong runSeed) => Begin(runSeed, RunVariant.Usual);

        /// <param name="variant">The same for the whole run, whatever the player chooses or unlocks in the meantime.</param>
        /// <param name="player">The survivor of the player.</param>
        public void Begin(ulong runSeed, RunVariant variant, int player = 0)
        {
            // There is one run at a time.
            if (Saves) _store?.Delete();
            Carry = RunCarry.Begin(runSeed, variant, player);
        }

        /// <summary>
        /// Straight into a stage, with what a team could own by then. To try it out: nothing of it is kept, and a run that is
        /// kept stays as it is.
        /// </summary>
        /// <param name="number">1 for the first stage.</param>
        /// <param name="primary">The gun of survivor 0. In the first stage the match asks for it itself.</param>
        public void BeginAt(ulong runSeed, int number, WeaponId primary) => BeginAt(runSeed, number, primary, RunVariant.Usual);

        /// <param name="road">Which road the team came by. The run may then get a later seed, see <see cref="Carry"/>. Null for any.</param>
        public void BeginAt(ulong runSeed, int number, WeaponId primary, RunVariant variant, RouteMark? road = null)
        {
            if (number < 1 || number > _config.stages.Count) throw new ArgumentOutOfRangeException(nameof(number), "A run has stages 1 to " + _config.stages.Count + ".");
            Saves = false;
            Carry = RunShortcut.To(runSeed, number - 1, primary, _match, variant, road);
        }

        /// <summary>A saved run is there to be continued once.</summary>
        /// <returns>False when there is none or it is broken; nothing has begun then.</returns>
        public bool Continue()
        {
            Carry = _store?.Take();
            return Carry != null;
        }

        /// <summary>The run of a room whose host is gone goes on with this player as its leader. The one he has kept for himself stays.</summary>
        public void TakeOver(RunCarry carry)
        {
            Saves = false;
            Carry = carry ?? throw new ArgumentNullException(nameof(carry));
        }

        /// <summary>Call it when the match of a stage has ended.</summary>
        /// <param name="next">What the match carries over, null when it was the last one.</param>
        /// <returns>True when another stage follows.</returns>
        public bool StageEnded(MatchResult result, RunCarry next)
        {
            if (result == MatchResult.StageCleared && next != null)
            {
                Carry = next;
                if (Saves) _store?.Save(next);
                return true;
            }
            Abandon();
            return false;
        }

        /// <summary>Back to the menu. What was kept at the last safe room can still go on.</summary>
        public void Leave() => Carry = null;

        public void Abandon()
        {
            Carry = null;
            if (Saves) _store?.Delete();
        }

        /// <summary>How the name of a scene without power ends.</summary>
        public const string Dark = "_Dark";

        /// <summary>The scene with the two pieces of a stage; the last stage has one. Without power it is the same place with other light.</summary>
        public static string SceneFor(in StagePlan plan) =>
            (plan.Second == RoutePiece.None ? "Stage_" + plan.First : "Stage_" + plan.First + "_" + plan.Second) + (plan.Mark == RouteMark.Blackout ? Dark : "");
    }
}
