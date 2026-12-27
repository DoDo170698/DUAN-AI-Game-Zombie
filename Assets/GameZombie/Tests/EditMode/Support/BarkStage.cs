using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>
    /// A match for people to talk about: a test sets every part of it, moves its clock and reads what was said. Six bots
    /// stand in a row, two metres apart, and nothing happens. Every occasion is spoken about; the numbers are those of the game.
    /// </summary>
    internal sealed class BarkStage : IMatchView, IZombieHordeView, ISpecialView, IBossView, IRunView
    {
        public MatchState Now = new MatchState { Phase = MatchPhase.Advancing, Seed = 1, Tick = 60, PhaseTimeLeft = -1f };
        public PacingPhase Pace = PacingPhase.BuildUp;
        public RunViewState Journey;
        public BossState Showman = new BossState { LouderId = -1, HintCircle = -1 };
        public readonly SurvivorState[] Team = new SurvivorState[6];
        public readonly ZombieState[] Horde = new ZombieState[150];
        public readonly SpecialState[] Known = new SpecialState[8];
        public readonly GateState[] Doors = new GateState[2];
        public readonly CircleState[] Lamps = new CircleState[3];
        public readonly LevelData Place = MatchFixture.CreateLevel();
        public readonly MatchConfig Rules = new MatchConfig();
        public readonly BarkConfig Talk;
        public readonly BarkScript Script;
        public readonly BarkDirector Director;
        public readonly List<Utterance> Said = new List<Utterance>();
        private uint _team, _others;

        public BarkStage(BarkScript script = null, bool certain = true, ulong seed = 1)
        {
            Now.Seed = seed;
            for (int id = 0; id < Team.Length; id++)
            {
                Team[id] = new SurvivorState
                {
                    Id = id, Health = 100, ReviverId = -1, Position = new Vector3(2f * id, 0f, 0f),
                    Primary = new WeaponState { Id = WeaponId.Rifle, Magazine = 30, Reserve = 120 }, Pistol = new WeaponState { Id = WeaponId.Pistol, Magazine = 12, Reserve = -1 }
                };
            }
            Talk = new BarkConfig { answerShare = 1f, seenBeforeShare = 1f, playerShare = 1f };
            var rules = (BarkRule[])Talk.rules;
            if (certain) for (int i = 0; i < rules.Length; i++) rules[i].chance = 1f;
            Script = script ?? Lines();
            Director = new BarkDirector(Script, Talk);
        }

        /// <summary>The same number of lines about everything for everybody, one and a half seconds long. Some of them call somebody by name.</summary>
        public static BarkScript Lines(int each = 3, float seconds = 1.5f, params (Speaker From, Bark Bark, int To)[] calls)
        {
            var lines = new List<BarkScript.Entry>();
            foreach (Speaker speaker in Enum.GetValues(typeof(Speaker)))
            foreach (Bark bark in Enum.GetValues(typeof(Bark)))
            {
                if (bark == Bark.None || (Barks.IsOfTheTeam(bark) ? speaker > Speaker.S6 : speaker != Barks.OwnerOf(bark))) continue;
                int[] named = calls.Where(c => c.From == speaker && c.Bark == bark).Select(c => c.To).ToArray();
                int count = named.Length > 0 ? named.Length : bark == Bark.Announce ? 12 : each;
                for (int i = 0; i < count; i++) lines.Add(new BarkScript.Entry { Speaker = speaker, Bark = bark, Seconds = seconds, To = named.Length > 0 ? named[i] : 0 });
            }
            return new BarkScript(lines);
        }

        public void Ticks(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Now.Tick++;
                See();
            }
        }

        /// <summary>One picture, however many steps after the last one.</summary>
        public void See()
        {
            Director.Update(this);
            Listen();
        }

        public void Seconds(float seconds) => Ticks(Mathf.RoundToInt(seconds * SimTime.TicksPerSecond));

        /// <param name="tick">When it happened, if not just now.</param>
        public void Happens(GameplayEventType type, int actor = -1, int target = -1, byte param = 0, Vector3 at = default, int amount = 0, uint? tick = null, byte param2 = 0)
        {
            Director.OnEvent(new GameplayEvent { Type = type, Tick = tick ?? Now.Tick, ActorId = actor, TargetId = target, Param = param, Param2 = param2, Position = at, Amount = amount }, this);
            Listen();
        }

        /// <summary>Somebody falls, and everybody hears of it.</summary>
        public void Fall(int id)
        {
            Team[id].Life = LifeState.Downed;
            Team[id].Health = 0;
            Happens(GameplayEventType.SurvivorDowned, target: id, at: Team[id].Position);
        }

        private void Listen()
        {
            if (Director.Team.Serial > _team) Said.Add(Director.Team);
            if (Director.Others.Serial > _others) Said.Add(Director.Others);
            _team = Math.Max(_team, Director.Team.Serial);
            _others = Math.Max(_others, Director.Others.Serial);
        }

        public Bark[] Heard => Said.Select(u => u.Bark).ToArray();
        public Utterance[] Of(Bark bark) => Said.Where(u => u.Bark == bark).ToArray();
        /// <summary>Which of the lines of its speaker about this, counted from 0.</summary>
        public int NumberOf(in Utterance said) => Script.Lines(said.Speaker, said.Bark).IndexOf(said.Line);

        /// <summary>An ordinary zombie.</summary>
        public void Put(int slot, Vector3 position, ZombieMode mode) => Horde[slot] = new ZombieState { Mode = mode, Position = position, Generation = 1 };

        public void Put(int index, int slot, SpecialKind kind, Vector3 position, SpecialPhase phase = SpecialPhase.Active)
        {
            Put(slot, position, ZombieMode.Wander);
            Known[index] = new SpecialState { Kind = kind, Phase = phase, Slot = (ushort)slot, Generation = 1 };
        }

        /// <summary>The last stage of a run, with the boss in it.</summary>
        public void BringTheBoss()
        {
            Rules.Roguelite.enabled = Rules.Boss.enabled = true;
            Place.Circles = Enumerable.Range(0, 3).Select(i => new CircleDef { Id = i, Center = new Vector3(100f + 14f * i, 0f, 0f), SwitchPosition = new Vector3(100f + 14f * i, 0f, 8f) }).ToArray();
            Journey = new RunViewState { Stage = 3, StageCount = 4, Seed = 9, SafeLeft = -1f, VoteLeft = -1f };
        }

        public ref readonly MatchState Match => ref Now;
        public int SurvivorCount => Team.Length;
        public ref readonly SurvivorState Survivor(int id) => ref Team[id];
        public IZombieHordeView Zombies => this;
        public int PickupCount => 0;
        public ref readonly PickupState Pickup(int id) => throw new NotSupportedException();
        public int GateCount => Doors.Length;
        public ref readonly GateState Gate(int id) => ref Doors[id];
        public PacingPhase Pacing => Pace;
        public float TeamIntensity => 0f;
        public LevelData Level => Place;
        public MatchConfig Config => Rules;
        public ISpecialView Specials => this;
        public IBossView Boss => this;
        public IRunView Run => this;

        int IZombieHordeView.Capacity => Horde.Length;
        int IZombieHordeView.AliveCount => Horde.Count(z => z.Mode != ZombieMode.Inactive);
        ref readonly ZombieState IZombieHordeView.Get(int slot) => ref Horde[slot];
        int ISpecialView.Capacity => Known.Length;
        ref readonly SpecialState ISpecialView.Get(int index) => ref Known[index];
        int ISpecialView.IndexOf(int slot) => Array.FindIndex(Known, k => k.Kind != SpecialKind.None && k.Slot == slot);
        ref readonly BossState IBossView.State => ref Showman;
        int IBossView.CircleCount => Lamps.Length;
        ref readonly CircleState IBossView.Circle(int id) => ref Lamps[id];
        ref readonly RunViewState IRunView.State => ref Journey;
    }
}
