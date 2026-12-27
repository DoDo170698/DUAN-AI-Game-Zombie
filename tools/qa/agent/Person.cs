using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Qa
{
    /// <summary>
    /// Somebody at the keyboard, as far as the rules can tell: the bots follow and leave gates, radio and cabinets alone. It has the hands
    /// and eyes of a bot but leads by a plan of its own:
    ///   wait=0       seconds it waits for the team and for a quiet moment before it goes on (a bot: 12)
    ///   items=0      picks up nothing on the way; items=80: ammunition as soon as less than 80 % is left (a bot: 40)
    ///   cabinets=0   leaves the cabinets shut
    ///   sprint=1     runs where nothing is in the way
    ///   help=0       picks nobody up and bandages nobody else
    ///   aim=1.5      aims so many times worse than a bot
    ///   pace=60,110,160   works no switch before these seconds
    ///   stand=0      leaves the keyboard as soon as the rescue has been called (BT-06)
    /// "wait=0 items=0 cabinets=0 sprint=1 help=0" is close to how the scripted player of the build plays (-gz-walkthrough): straight to
    /// the radio, and then it shoots from the middle of the zone and helps nobody.
    /// </summary>
    internal sealed class Person : ISurvivorBrain, IMatchView
    {
        private const CommandButtons Busy = CommandButtons.Fire | CommandButtons.Aim | CommandButtons.Reload | CommandButtons.Shove | CommandButtons.Interact | CommandButtons.UseMedkit;

        private readonly IMatchView _real;
        private readonly int _id;
        private readonly bool _sprint, _leaves;
        private readonly float[] _pace;
        private readonly BotSquad _squad;
        private readonly BotBrain _hands;
        private SurvivorState _self;

        public Person(MatchSimulation sim, int id, string plan)
        {
            _real = sim;
            _id = id;
            var words = plan.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Where(w => w.Contains("=")).Select(w => w.Split('=')).ToDictionary(w => w[0], w => w[1]);
            float Take(string name, float usual)
            {
                if (!words.TryGetValue(name, out string text)) return usual;
                words.Remove(name);
                return float.Parse(text, CultureInfo.InvariantCulture);
            }
            _sprint = Take("sprint", 0f) > 0f;
            _leaves = Take("stand", 1f) <= 0f;
            Config = Copy(sim.Config);
            BotConfig bot = Config.Bot = Copy(sim.Config.Bot);
            bot.botLeaderMaxWaitSeconds = Take("wait", bot.botLeaderMaxWaitSeconds);
            bot.botSeekAmmoPercent = Take("items", bot.botSeekAmmoPercent);
            if (bot.botSeekAmmoPercent <= 0f) bot.botPickupRange = 0f;
            bot.botAimSigma *= Take("aim", 1f);
            if (Take("help", 1f) <= 0f) bot.botReviveMaxPath = bot.botHealHumanRange = 0f;
            float cabinets = Take("cabinets", 1f);
#if QA_ROGUE
            if (cabinets <= 0f) bot.botCabinetRange = 0f;
#endif
            if (words.TryGetValue("pace", out string times)) _pace = times.Split(',').Select(t => float.Parse(t, CultureInfo.InvariantCulture)).ToArray();
            words.Remove("pace");
            if (words.Count > 0) throw new ArgumentException("A person knows no \"" + words.Keys.First() + "\"");
            _self = sim.Survivor(id);
            _squad = new BotSquad(this, sim.Context.World, sim.Context.Nav, sim.Match.Seed + 977UL);
            _hands = new BotBrain(_squad, bot, id);
#if QA_BENCH
            // The interface answers for whatever is not passed on here: a person without eyes for the boss still plays, only much worse.
            InterfaceMapping map = typeof(Person).GetInterfaceMap(typeof(IMatchView));
            for (int i = 0; i < map.TargetMethods.Length; i++)
                if (map.TargetMethods[i] == null || map.TargetMethods[i].DeclaringType != typeof(Person)) throw new InvalidOperationException("Person does not pass on " + map.InterfaceMethods[i].Name);
#endif
        }

        public BotGoal Goal => _hands.Goal;
#if QA_RUN
        public int DoorId => _squad.Board.DoorId;
#endif
        public bool IsHuman => true;
        public void OnAttached(int survivorId) => _hands.OnAttached(survivorId);
        public void OnDetached() => _hands.OnDetached();

        public SurvivorCommand Think(in BrainContext ctx)
        {
            _self = _real.Survivor(_id);
            _self.IsHuman = false;
            if (_leaves && (_real.Match.Phase == MatchPhase.Holdout || _real.Match.Phase == MatchPhase.Boarding)) return new SurvivorCommand { Yaw = _self.Yaw };
            _squad.Tick();
            BotSquadBoard board = _squad.Board;
            if (_self.Life == LifeState.Healthy)
            {
                board.LeaderId = board.AnchorId = _id;
                board.FormationSlot[_id] = BotSquadBoard.None;
#if QA_RUN
                // Bots leave the door of the safe room to a player, so this is the one who shuts it.
                if (board.DoorId != BotSquadBoard.None) board.DoorId = _id;
#endif
            }
            SurvivorCommand command = _hands.Think(new BrainContext(this, _id, ctx.Dt));
            int step = command.InteractKind == InteractKind.OpenGate ? command.InteractTargetId : command.InteractKind == InteractKind.CallRescue ? 2 : -1;
            if (step >= 0 && _pace != null && _real.Match.Elapsed < _pace[Mathf.Min(step, _pace.Length - 1)])
            {
                command.InteractKind = InteractKind.None;
                command.Buttons &= ~CommandButtons.Interact;
            }
            if (_sprint && _hands.Goal == BotGoal.Lead && !_hands.Gunner.HasTarget && command.Move.y > 0.5f && (command.Buttons & Busy) == 0) command.Buttons |= CommandButtons.Sprint;
#if QA_ROGUE
            Vote(ref command);
#endif
#if QA_RUN
            ChooseRoad(ref command);
#endif
            return command;
        }

#if QA_ROGUE
        /// <summary>Bots do not vote. A player does it as soon as the own card is taken.</summary>
        private void Vote(ref SurvivorCommand command)
        {
            TeamCardState team = Cards.Team;
            if (command.Card != CardAction.None || team.Offer.Number == 0 || team.VoteOf(_id) != 0 || Cards.Hand(_id).Turns > 0 || _self.Life != LifeState.Healthy) return;
            int place = BotCards.DecideTeam(this);
            if (place < 0) return;
            command.Card = (CardAction)((int)CardAction.Vote1 + place);
            command.CardOffer = team.Offer.Number;
        }
#endif

#if QA_RUN
        /// <summary>The road is for the players to choose, and no clock runs for somebody who plays alone.</summary>
        private void ChooseRoad(ref SurvivorCommand command)
        {
            if (_real.Match.Phase != MatchPhase.SafeRoom || Run.State.Road != 0 || command.Card != CardAction.None || Cards.Hand(_id).Turns > 0 || _self.Life != LifeState.Healthy) return;
            int road = (int)(_real.Match.Seed % 2UL);
            Vector3 to = (road == 0 ? Level.Exit.RoadA : Level.Exit.RoadB) - _self.Position;
            to.y = 0f;
            command.Yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            command.Move = to.magnitude > 1f ? Vector2.up : Vector2.zero;
            command.Buttons &= ~(CommandButtons.Interact | CommandButtons.Sprint);
            if (to.magnitude > 1.4f || _real.Match.Tick % 30 != 0) return;
            command.Buttons |= CommandButtons.Interact;
            command.InteractKind = InteractKind.TakeRoad;
            command.InteractTargetId = (short)road;
        }
#endif

        /// <summary>The same numbers in an object of its own; what they refer to is shared.</summary>
        private static T Copy<T>(T from) where T : new()
        {
            object copy = new T();
            foreach (FieldInfo field in typeof(T).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) field.SetValue(copy, field.GetValue(from));
            return (T)copy;
        }

        // The match as this person's plan sees it: everything as it is, but nobody here is a player.

        public ref readonly MatchState Match => ref _real.Match;
        public int SurvivorCount => _real.SurvivorCount;
        public ref readonly SurvivorState Survivor(int id)
        {
            if (id == _id) return ref _self;
            return ref _real.Survivor(id);
        }
        public IZombieHordeView Zombies => _real.Zombies;
        public int PickupCount => _real.PickupCount;
        public ref readonly PickupState Pickup(int id) => ref _real.Pickup(id);
        public int GateCount => _real.GateCount;
        public ref readonly GateState Gate(int id) => ref _real.Gate(id);
        public PacingPhase Pacing => _real.Pacing;
        public float TeamIntensity => _real.TeamIntensity;
        public LevelData Level => _real.Level;
        public MatchConfig Config { get; }
#if QA_ROGUE
        public ICardView Cards => _real.Cards;
        public ISpecialView Specials => _real.Specials;
#endif
#if QA_RUN
        public IBossView Boss => _real.Boss;
        public IMarkView Marks => _real.Marks;
        public IRunView Run => _real.Run;
#endif
#if QA_NEXT
        public float Rain => _real.Rain;
#endif
    }
}
