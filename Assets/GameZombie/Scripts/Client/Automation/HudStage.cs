using System;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// A copy of a running match whose states can be set by hand, so pictures and tests can show what is hard to reach in
    /// play. Only the HUD ever sees it; the real match does not change.
    /// </summary>
    internal sealed class HudStage : IMatchView, ICardView, IBossView, IMarkView
    {
        /// <summary>Slots from here on belong to the special zombies of the stage.</summary>
        private const int FirstStagedSlot = 1000;

        private readonly IMatchView _real;
        private readonly StagedZombies _zombies;
        private readonly StagedSpecials _specials;
        public MatchState Now;
        public PacingPhase Pace;
        public readonly SurvivorState[] Survivors;
        public readonly GateState[] Gates;
        public readonly HandState[] Hands;
        public readonly MarkState[] Marked;
        public TeamCardState TeamCards;
        public BossState Fight = NoBoss.Instance.State;
        /// <summary>None: a stand without the boss.</summary>
        public CircleState[] Circles = Array.Empty<CircleState>();

        public HudStage(IMatchView real)
        {
            _real = real;
            Now = real.Match;
            Pace = real.Pacing;
            Run = real.Run;
            Survivors = new SurvivorState[real.SurvivorCount];
            Hands = new HandState[real.SurvivorCount];
            Marked = new MarkState[real.SurvivorCount];
            Level = real.Level;
            for (int i = 0; i < Survivors.Length; i++)
            {
                Survivors[i] = real.Survivor(i);
                Hands[i] = real.Cards.Hand(i);
            }
            TeamCards = real.Cards.Team;
            Gates = new GateState[real.GateCount];
            for (int i = 0; i < Gates.Length; i++) Gates[i] = real.Gate(i);
            _zombies = new StagedZombies(real.Zombies);
            _specials = new StagedSpecials(real.Specials);
        }

        public ref readonly MatchState Match => ref Now;
        public int SurvivorCount => Survivors.Length;
        public ref readonly SurvivorState Survivor(int id) => ref Survivors[id];
        public IZombieHordeView Zombies => _zombies;
        public int PickupCount => _real.PickupCount;
        public ref readonly PickupState Pickup(int id) => ref _real.Pickup(id);
        public int GateCount => Gates.Length;
        public ref readonly GateState Gate(int id) => ref Gates[id];
        public PacingPhase Pacing => Pace;
        public float TeamIntensity => _real.TeamIntensity;
        public LevelData Level { get; set; }
        public MatchConfig Config => _real.Config;
        public ICardView Cards => this;
        public ISpecialView Specials => _specials;
        public ref readonly HandState Hand(int survivorId) => ref Hands[survivorId];
        public ref readonly TeamCardState Team => ref TeamCards;
        public IBossView Boss => this;
        public IRunView Run { get; set; }
        public ref readonly BossState State => ref Fight;
        public int CircleCount => Circles.Length;
        public ref readonly CircleState Circle(int id) => ref Circles[id];
        public IMarkView Marks => this;
        public ref readonly MarkState Of(int survivorId) => ref Marked[survivorId];

        public void Down(int id, float bleedout, int reviver = -1, float progress = 0f)
        {
            ref SurvivorState s = ref Survivors[id];
            s.Life = LifeState.Downed;
            s.Health = 0;
            s.BleedoutLeft = bleedout;
            s.ReviverId = reviver;
            s.Active = WeaponSlot.Pistol;
            if (reviver < 0) return;
            Survivors[reviver].Action = HoldAction.Revive;
            Survivors[reviver].ActionTargetId = id;
            Survivors[reviver].ActionProgress = progress;
        }

        public void OpenGates()
        {
            for (int i = 0; i < Gates.Length; i++) Gates[i] = new GateState { Id = i, Mode = GateMode.Open, Progress = 1f };
        }

        public void Place(int id, Vector3 position) => Survivors[id].Position = Survivors[id].PrevPosition = position;

        /// <summary>Puts cards into a hand, or on the table of the team.</summary>
        public void Give(int id, params CardId[] cards)
        {
            foreach (CardId card in cards)
                if (Config.Cards.Find(card).team) TeamCards.Owned |= 1u << (int)card;
                else Hands[id].Owned |= 1u << (int)card;
        }

        public void Offer(int id, CardId a, CardId b, CardId c, byte turns = 1, byte number = 1)
        {
            Hands[id].Offer = new CardOffer { A = a, B = b, C = c, Number = number };
            Hands[id].Turns = turns;
        }

        public void OfferTeam(CardId a, CardId b, CardId c, byte turns = 1, byte number = 1)
        {
            TeamCards.Offer = new CardOffer { A = a, B = b, C = c, Number = number };
            TeamCards.Turns = turns;
        }

        public void Vote(int id, int place) => TeamCards.Votes = (ushort)(TeamCards.Votes & ~(3 << 2 * id) | place + 1 << 2 * id);

        /// <summary>In the middle of the fight, with every circle ready. Called again it moves the one who is there.</summary>
        /// <param name="health">Of the open speaker, 0 to 1.</param>
        public void AddBoss(Vector3 position, BossAct act = BossAct.Roaming, int stage = 1, float health = 1f, float actLeft = 0f, int louder = -1)
        {
            int slot = Fight.Act == BossAct.None ? AddSpecial(SpecialKind.Showman, position) : Fight.Slot;
            ref ZombieState him = ref _zombies.Staged[slot - FirstStagedSlot];
            him.Position = him.PrevPosition = position;
            Now.Phase = MatchPhase.Holdout;
            Circles = new CircleState[Level.Circles.Count];
            Fight = new BossState
            {
                Act = act, Stage = (byte)stage, Slot = (ushort)slot, SpeakerHealth = Mathf.RoundToInt(Config.Boss.speakerHealth[stage - 1] * health),
                ActLeft = actLeft, LouderId = louder, HintCircle = -1
            };
        }

        /// <summary>Points at a zombie of this stage.</summary>
        public void Mark(int id, int slot, bool called, float left) => Marked[id] = new MarkState
        {
            Kind = MarkKind.Zombie, Slot = (ushort)slot, Position = _zombies.Get(slot).Position, Called = called, Left = left
        };

        /// <param name="watchers">One bit per survivor.</param>
        /// <returns>The slot it has on this stage.</returns>
        public int AddSpecial(SpecialKind kind, Vector3 position, SpecialPhase phase = SpecialPhase.Active, int watchers = 0, float phaseLeft = 0f)
        {
            int index = _specials.Add(new SpecialState { Kind = kind, Phase = phase, PhaseLeft = phaseLeft, Watchers = (byte)watchers, Revealed = phase != SpecialPhase.Dormant }, FirstStagedSlot);
            _zombies.Staged[index] = new ZombieState { Mode = ZombieMode.Chase, Position = position, PrevPosition = position, Health = 100, TargetSurvivorId = -1 };
            return FirstStagedSlot + index;
        }

        private sealed class StagedZombies : IZombieHordeView
        {
            private readonly IZombieHordeView _real;
            public readonly ZombieState[] Staged = new ZombieState[StagedSpecials.Most];

            public StagedZombies(IZombieHordeView real) => _real = real;

            public int Capacity => _real.Capacity;
            public int AliveCount => _real.AliveCount;

            public ref readonly ZombieState Get(int slot)
            {
                if (slot >= FirstStagedSlot) return ref Staged[slot - FirstStagedSlot];
                return ref _real.Get(slot);
            }
        }

        /// <summary>The real ones until the first is added by hand.</summary>
        private sealed class StagedSpecials : ISpecialView
        {
            public const int Most = 8;
            private readonly ISpecialView _real;
            public readonly SpecialState[] States = new SpecialState[Most];
            private int _count;

            public StagedSpecials(ISpecialView real) => _real = real;

            public int Capacity => _count > 0 ? _count : _real.Capacity;

            public ref readonly SpecialState Get(int index)
            {
                if (_count > 0) return ref States[index];
                return ref _real.Get(index);
            }

            public int IndexOf(int slot) => _count > 0 ? Array.FindIndex(States, 0, _count, s => s.Slot == slot) : _real.IndexOf(slot);

            public int Add(SpecialState state, int firstSlot)
            {
                state.Slot = (ushort)(firstSlot + _count);
                States[_count] = state;
                return _count++;
            }
        }
    }
}
