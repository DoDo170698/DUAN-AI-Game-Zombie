using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Builds the horde once the shared match state and damage service exist.</summary>
    internal delegate IZombieHordeCombat HordeFactory(SimContext context, IMatchView view, IDamageService damage);

    /// <summary>One match, stepped at a fixed 60 Hz. A replay creates a new instance; nothing is reset in place.</summary>
    internal sealed class MatchSimulation : IMatchView
    {
        public const int TeamSize = 6;

        private readonly SimContext _ctx;
        private readonly SurvivorMovement _movement;
        private readonly WeaponSystem _weapons;
        private readonly ShoveSystem _shove;
        private readonly LidSystem _lids;
        private readonly ThrowSystem _throws;
        private readonly InteractionSystem _interactions;
        private readonly LifeSystem _life;
        private readonly VoiceNoise _voices;
        private readonly WhistleSystem _whistles;
        private readonly QuickWordSystem _words;
        private readonly MarkSystem _marks;
        private readonly LampSystem _lamps;
        private readonly GateSystem _gates;
        private readonly MatchFlow _flow;
        /// <summary>Null for a match that belongs to no run.</summary>
        private readonly StageFlow _stage;
        private readonly DebugHordeFiller _filler;
        /// <summary>Null while the filler holds the horde at its cap.</summary>
        private readonly PacingSystem _pacing;
        private readonly BotSquad _bots;
        private readonly BotWarpService _botWarp;

        public MatchSimulation(MatchSetup setup, MatchConfig config, LevelData level, IWorldQuery world, INavQuery nav,
            IGateWorld gateWorld, ISurvivorMotor[] motors, HordeFactory hordeFactory = null)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (motors == null || motors.Length != TeamSize) throw new ArgumentException("Exactly " + TeamSize + " motors are needed.", nameof(motors));
            if (setup.HumanSurvivorId < 0 || setup.HumanSurvivorId >= TeamSize) throw new ArgumentException("HumanSurvivorId is out of range.", nameof(setup));
            if (setup.StartCards != null && setup.StartCards.Length != TeamSize) throw new ArgumentException("StartCards needs one entry for each of the " + TeamSize + ".", nameof(setup));
            if (setup.Carry?.Team != null && setup.Carry.Team.Length != TeamSize) throw new ArgumentException("Carry needs all " + TeamSize + " survivors.", nameof(setup));
            ThrowIfInvalid(config, level);
            config = (setup.Carry == null ? RunStage.Alone(setup.LongWarnings) : RunStage.Of(setup.Carry)).RulesOf(config);
            StageRules stage = setup.Carry != null ? new StageRules(setup.Carry, config.Run) : null;
            ulong seed = stage?.Plan.Seed ?? setup.Seed;
            if (stage?.Hold != null && !level.Exit.Exists) level = StageRules.WithImprovisedExit(level, config.Rescue);

            _ctx = new SimContext
            {
                Config = config, Level = level, Debug = setup.Debug,
                World = world ?? throw new ArgumentNullException(nameof(world)),
                Nav = nav ?? throw new ArgumentNullException(nameof(nav)),
                GateWorld = gateWorld ?? throw new ArgumentNullException(nameof(gateWorld)),
                Motors = motors,
                Match = new MatchState { Seed = seed }, Stage = stage,
                Survivors = new SurvivorState[TeamSize],
                Runtime = new SurvivorRuntime[TeamSize],
                Layout = MatchLayout.Choose(seed, level, config, stage?.Plan),
                Pickups = level.Pickups.ToArray(),
                Gates = new GateState[level.Gates.Count]
            };
            if (setup.Debug.OnlySpecial != SpecialKind.None) _ctx.Layout.LeaveOutSpecials();
            _ctx.View = this;
            _ctx.Noise.TeamScale = stage?.NoiseScale ?? 1f;
            _ctx.Noise.RainScale = stage?.RainNoiseScale ?? 1f;
            for (int i = 0; i < _ctx.Gates.Length; i++) _ctx.Gates[i] = new GateState { Id = i };
            for (int i = 0; i < _ctx.Pickups.Length; i++) _ctx.Pickups[i].Available &= _ctx.Layout.PickupActive[i];
            _ctx.Layout.ApplyFinds(_ctx.Pickups, level, config);
            CreateSurvivors(setup);
            _ctx.Cards = new CardSystem(_ctx, setup.StartCards, setup.HumanSurvivorId);

            _life = new LifeSystem(_ctx);
            Damage = new DamageService(_ctx, _life);
            _ctx.Horde = hordeFactory != null ? hordeFactory(_ctx, this, Damage) : new ZombieHorde(_ctx, this, Damage);
            _movement = new SurvivorMovement(_ctx);
            _weapons = new WeaponSystem(_ctx, Damage);
            _shove = new ShoveSystem(_ctx);
            _lids = new LidSystem(_ctx);
            _ctx.Blasts = new BlastSystem(_ctx, Damage);
            _throws = new ThrowSystem(_ctx, _ctx.Blasts);
            _voices = new VoiceNoise(_ctx);
            _whistles = new WhistleSystem(_ctx, _voices);
            _marks = new MarkSystem(_ctx);
            _lamps = new LampSystem(_ctx);
            _gates = new GateSystem(_ctx);
            if (stage != null) _stage = new StageFlow(_ctx, _gates, SetBrain, setup.HumanSurvivorId);
            if (BossSystem.ComesTo(this)) _ctx.Boss = new BossSystem(_ctx, Damage);
            _ctx.TeamCards = new TeamCards(_ctx);
            _ctx.Karaoke = new KaraokeSystem(_ctx);
            _flow = new MatchFlow(_ctx, this, _stage);
            _interactions = new InteractionSystem(_ctx, this, _life, _gates, _flow);
            if (setup.Debug.HoldZombieCount) _filler = new DebugHordeFiller(_ctx);
            else _pacing = new PacingSystem(_ctx, this, _gates);
            _bots = new BotSquad(this, _ctx.World, _ctx.Nav, seed);
            _botWarp = new BotWarpService(_ctx, _bots);
            _words = new QuickWordSystem(_ctx, _voices, _bots.Orders);
            for (int id = 0; id < TeamSize; id++)
            {
                _ctx.Runtime[id].Brain = new BotBrain(_bots, config.Bot, id);
                _ctx.Runtime[id].Brain.OnAttached(id);
            }
            _gates.ApplyAll();
            if (setup.Debug.Gear != GearKind.None) _interactions.Give(setup.HumanSurvivorId, setup.Debug.Gear);
        }

        public ref readonly MatchState Match => ref _ctx.Match;
        public int SurvivorCount => _ctx.Survivors.Length;
        public ref readonly SurvivorState Survivor(int id) => ref _ctx.Survivors[id];
        public IZombieHordeView Zombies => _ctx.Horde;
        public int PickupCount => _ctx.Pickups.Length;
        public ref readonly PickupState Pickup(int id) => ref _ctx.Pickups[id];
        public int GateCount => _ctx.Gates.Length;
        public ref readonly GateState Gate(int id) => ref _ctx.Gates[id];
        public PacingPhase Pacing => _pacing?.Phase ?? PacingPhase.Opening;
        public float TeamIntensity => _pacing?.TeamIntensity ?? 0f;
        public LevelData Level => _ctx.Level;
        public MatchConfig Config => _ctx.Config;
        public ICardView Cards => _ctx.Cards;
        public ISpecialView Specials => _ctx.Horde.Specials;
        public IRunView Run => (IRunView)_stage ?? NoRun.Instance;
        public IMarkView Marks => _marks;
        public IBossView Boss => (IBossView)_ctx.Boss ?? NoBoss.Instance;
        public IKaraokeView Karaoke => (IKaraokeView)_ctx.Karaoke ?? NoKaraoke.Instance;
        /// <summary>For the next stage; null before this one is cleared.</summary>
        internal RunCarry Carry => _stage?.Result;
        internal StageFlow Stage => _stage;

        public IDamageService Damage { get; }
        public INoiseBus Noise => _ctx.Noise;
        public SimContext Context => _ctx;
        internal BotSquad Bots => _bots;
        internal PacingSystem PacingSystem => _pacing;
        /// <summary>Events of the last tick; the list is reused by the next one.</summary>
        public List<GameplayEvent> Events => _ctx.Events.Published;

        /// <summary>Changes who controls a body. Null gives it back to the default bot brain. The body itself is untouched.</summary>
        public void SetBrain(int survivorId, ISurvivorBrain brain)
        {
            if (!_ctx.IsSurvivor(survivorId)) throw new ArgumentOutOfRangeException(nameof(survivorId));
            SurvivorRuntime rt = _ctx.Runtime[survivorId];
            if (ReferenceEquals(rt.Brain, brain)) return;
            if (brain != null) _stage?.Vacate(survivorId);
            brain ??= new BotBrain(_bots, _ctx.Config.Bot, survivorId, standsIn: _ctx.Survivors[survivorId].IsHuman);
            rt.Brain?.OnDetached();
            rt.Brain = brain;
            rt.ClearPresses();
            _ctx.Survivors[survivorId].IsHuman = brain.IsHuman;
            brain.OnAttached(survivorId);
            _ctx.Events.Emit(new GameplayEvent
            {
                Type = GameplayEventType.BrainChanged, ActorId = survivorId,
                Position = _ctx.Survivors[survivorId].Position, Param = (byte)(brain.IsHuman ? 1 : 0)
            });
        }

        public void DetachBrains()
        {
            foreach (SurvivorRuntime rt in _ctx.Runtime)
            {
                rt.Brain?.OnDetached();
                rt.Brain = null;
            }
        }

        /// <summary>Runs one step. The order is part of the contract (03-architecture.md section 3.5).</summary>
        public void Tick()
        {
            if (_ctx.Match.Phase == MatchPhase.Ended)
            {
                _ctx.Events.Publish(_ctx.Match.Tick);
                return;
            }
            const float dt = SimTime.TickSeconds;
            _ctx.Match.Tick++;
            _ctx.Match.Elapsed = SimTime.ToSeconds(_ctx.Match.Tick);
            if (_ctx.Match.Phase == MatchPhase.Preparing)
            {
                if (_filler == null) InitialWanderers.Place(_ctx, this);
                _flow.BeginAdvancing();
            }

            _bots.Tick();
            ReadCommands(dt);
            _ctx.Cards.Tick(dt);
            _ctx.TeamCards.Tick(dt);
            _movement.Tick(dt);
            _weapons.Tick(dt);
            _shove.Tick(dt);
            _lids.Tick(dt);
            _throws.Tick(dt);
            _ctx.Blasts.Tick(dt);
            _interactions.Tick(dt);
            _life.Tick(dt);
            _gates.Tick();
            _voices.Tick(dt);
            _whistles.Tick();
            _words.Tick(dt);
            _marks.Tick(dt);
            _lamps.Tick(dt);
            _ctx.Karaoke.Tick(dt);
            _flow.EmitNoise();
            _filler?.EmitNoise();
            _ctx.Boss?.Tick(dt);
            _ctx.Horde.Tick(_ctx.Match.Tick, dt);
            _filler?.Fill();
            _pacing?.Tick(dt);
            _botWarp.Tick(dt);
            _flow.Tick();

            CountNoise();
            _ctx.Noise.Clear();
            for (int id = 0; id < TeamSize; id++)
            {
                SurvivorRuntime rt = _ctx.Runtime[id];
                rt.PreviousButtons = rt.Command.Buttons;
                rt.PreviousSelect = rt.Command.SelectWeapon;
                rt.PreviousCard = rt.Command.Card;
                rt.PreviousCardOffer = rt.Command.CardOffer;
                rt.PreviousWord = rt.Command.Word;
            }
            _ctx.Events.Publish(_ctx.Match.Tick);
            CountLured();
        }

        private void CountNoise()
        {
            for (int i = 0; i < _ctx.Noise.Count; i++)
            {
                NoiseEvent noise = _ctx.Noise[i];
                if (_ctx.IsSurvivor(noise.SourceSurvivorId)) _ctx.Survivors[noise.SourceSurvivorId].Stats.NoiseMade += Mathf.RoundToInt(noise.Radius);
            }
        }

        private void CountLured()
        {
            List<GameplayEvent> events = Events;
            for (int i = 0; i < events.Count; i++)
                if (events[i].Type == GameplayEventType.ZombieAlerted && events[i].Param == (byte)NoiseKind.Voice && _ctx.IsSurvivor(events[i].ActorId))
                    _ctx.Survivors[events[i].ActorId].Stats.ZombiesLured++;
        }

        private void ReadCommands(float dt)
        {
            int leaves = 0;
            for (int id = 0; id < TeamSize; id++)
            {
                SurvivorRuntime rt = _ctx.Runtime[id];
                SurvivorCommand command = rt.Brain.Think(new BrainContext(this, id, dt));
                rt.TicksBack = HordeHistory.TicksBack(command.Tick, _ctx.Match.Tick);
                rt.PictureAge = PictureAge(command.Tick, _ctx.Match.Tick);
                rt.Command = CommandSanitizer.Clean(command, _ctx.Survivors[id], _ctx.Match.Tick);
                if (rt.Command.InteractKind == InteractKind.TakeBody && (rt.Command.Buttons & CommandButtons.Interact) != 0) leaves |= 1 << id;
            }
            for (int id = 0; leaves >> id != 0; id++) if ((leaves & 1 << id) != 0) _stage?.TakeBody(id);
        }

        /// <summary>The number comes from a client. Zero and the future mean the present.</summary>
        private static int PictureAge(uint seenTick, uint tick) =>
            seenTick == 0u || seenTick + 1u >= tick ? 0 : (int)Math.Min(tick - 1u - seenTick, SurvivorRuntime.OldestPicture);

        private void CreateSurvivors(MatchSetup setup)
        {
            SurvivorConfig config = _ctx.Config.Survivor;
            int botIndex = 0;
            for (int id = 0; id < TeamSize; id++)
            {
                SpawnPose pose = _ctx.Level.SurvivorSpawns[id];
                _ctx.Motors[id].Teleport(pose.Position);
                WeaponId primary = PrimaryOrDefault(id == setup.HumanSurvivorId ? setup.HumanPrimary : _ctx.Config.Roguelite.finds ? WeaponId.Pistol : _ctx.Config.Bot.PrimaryOf(botIndex++));
                _ctx.Survivors[id] = new SurvivorState
                {
                    Id = id, Life = LifeState.Healthy, Health = config.maxHealth, Medkits = config.startMedkits,
                    Position = _ctx.Motors[id].Position, PrevPosition = _ctx.Motors[id].Position, Yaw = Mathf.Repeat(pose.Yaw, 360f),
                    Grounded = _ctx.Motors[id].Grounded, Active = WeaponSlot.Primary, ReviverId = -1,
                    Primary = LoadedWeapon(primary), Pistol = LoadedWeapon(WeaponId.Pistol)
                };
                if (setup.Carry?.Team != null) RunRules.Arrive(setup.Carry.Team[id], ref _ctx.Survivors[id]);
                _ctx.Runtime[id] = new SurvivorRuntime
                {
                    SlotBeforeDown = WeaponSlot.Primary,
                    WeaponRandom = new SimRandom(_ctx.Match.Seed, RandomStream.Weapon, (uint)id)
                };
            }
        }

        // The pistol is the enum default and never a primary, so it stands for no choice at all.
        private WeaponId PrimaryOrDefault(WeaponId chosen) =>
            !chosen.IsSidearm() && chosen <= WeaponIds.Last ? chosen : _ctx.Config.Roguelite.finds ? WeaponId.Machete : WeaponId.Rifle;

        private WeaponState LoadedWeapon(WeaponId id)
        {
            WeaponConfig weapon = _ctx.Weapon(id);
            return new WeaponState { Id = id, Magazine = weapon.magazineSize, Reserve = weapon.reserveStart };
        }

        private static void ThrowIfInvalid(MatchConfig config, LevelData level)
        {
            var errors = new List<string>();
            ConfigValidator.Validate(config, errors);
            LevelValidator.Validate(level, errors);
            if (errors.Count > 0) throw new ArgumentException("The match cannot start:\n" + string.Join("\n", errors));
        }
    }
}
