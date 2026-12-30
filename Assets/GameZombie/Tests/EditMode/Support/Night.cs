using System;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>A match in which the test places every zombie.</summary>
    internal sealed class Night : IMatchView, IZombieHordeView, ISpecialView, ICardView, IBossView
    {
        private readonly IMatchView _real = new MatchFixture().Sim;
        public readonly ZombieState[] Horde = new ZombieState[150];
        public readonly SpecialState[] Places = new SpecialState[8];
        public readonly HandState[] Hands = new HandState[6];
        public TeamCardState TeamCards;
        public MatchState Now;
        public BossState Boss = new BossState { LouderId = -1, HintCircle = -1 };
        public readonly CircleState[] Circles = new CircleState[3];

        public Night()
        {
            Now = _real.Match;
            _real.Level.Circles = Enumerable.Range(0, 3).Select(i => new CircleDef { Id = i, Center = new Vector3(14f * i, 0f, 0f) }).ToArray();
        }

        public void Put(int slot, Vector3 position) => Horde[slot] = new ZombieState { Mode = ZombieMode.Chase, Position = position, Generation = 1 };

        public void Put(int index, int slot, SpecialKind kind, Vector3 position, SpecialPhase phase = SpecialPhase.Active)
        {
            Put(slot, position);
            Places[index] = new SpecialState { Kind = kind, Phase = phase, Slot = (ushort)slot, Generation = 1 };
        }

        public ref readonly MatchState Match => ref Now;
        public int SurvivorCount => _real.SurvivorCount;
        public ref readonly SurvivorState Survivor(int id) => ref _real.Survivor(id);
        public IZombieHordeView Zombies => this;
        public int PickupCount => _real.PickupCount;
        public ref readonly PickupState Pickup(int id) => ref _real.Pickup(id);
        public int GateCount => _real.GateCount;
        public ref readonly GateState Gate(int id) => ref _real.Gate(id);
        public PacingPhase Pacing => _real.Pacing;
        public float TeamIntensity => _real.TeamIntensity;
        public LevelData Level => _real.Level;
        public MatchConfig Config => _real.Config;
        public ISpecialView Specials => this;
        public ICardView Cards => this;
        public IKaraokeView Karaoke { get; set; } = NoKaraoke.Instance;
        IBossView IMatchView.Boss => this;

        int IZombieHordeView.Capacity => Horde.Length;
        int IZombieHordeView.AliveCount => Horde.Count(z => z.Mode != ZombieMode.Inactive);
        ref readonly ZombieState IZombieHordeView.Get(int slot) => ref Horde[slot];
        int ISpecialView.Capacity => Places.Length;
        ref readonly SpecialState ISpecialView.Get(int index) => ref Places[index];
        int ISpecialView.IndexOf(int slot) => Array.FindIndex(Places, p => p.Kind != SpecialKind.None && p.Slot == slot);
        ref readonly HandState ICardView.Hand(int survivorId) => ref Hands[survivorId];
        ref readonly TeamCardState ICardView.Team => ref TeamCards;
        ref readonly BossState IBossView.State => ref Boss;
        int IBossView.CircleCount => Circles.Length;
        ref readonly CircleState IBossView.Circle(int id) => ref Circles[id];
    }
}
