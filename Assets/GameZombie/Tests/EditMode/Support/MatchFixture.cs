using System.Collections.Generic;
using System.Linq;
using GameZombie.Sim;
using UnityEngine;

namespace GameZombie.Tests
{
    /// <summary>A match on a flat floor with scripted brains. Gate 0 lies across z = 20, gate 1 across z = 40.</summary>
    internal sealed class MatchFixture
    {
        public const int Medkit = 0, AmmoBox = 1;

        public readonly MatchConfig Config = new MatchConfig();
        public readonly LevelData Level = CreateLevel();
        public readonly FlatWorld World = new FlatWorld();
        public readonly FakeMotor[] Motors = new FakeMotor[MatchSimulation.TeamSize];
        public readonly ScriptedBrain[] Brains = new ScriptedBrain[MatchSimulation.TeamSize];
        public readonly List<GameplayEvent> Log = new List<GameplayEvent>();
        public readonly MatchSimulation Sim;
        public FakeHorde Horde;
        /// <summary>Set in beforeStart to walk on something else than the flat world.</summary>
        public INavQuery NavOverride;

        public MatchFixture(MatchSetup setup = null, bool realHorde = false, System.Action<MatchFixture> beforeStart = null)
        {
            beforeStart?.Invoke(this);
            foreach (GateDef gate in Level.Gates) World.GateBlockers[gate.Id] = new Bounds(gate.Center, gate.Size);
            for (int i = 0; i < Motors.Length; i++) Motors[i] = new FakeMotor(World);
            Sim = new MatchSimulation(setup ?? new MatchSetup { Seed = 1, HumanPrimary = WeaponId.Rifle }, Config, Level,
                World, NavOverride ?? World, World, Motors, realHorde ? (HordeFactory)null : (context, view, damage) => Horde = new FakeHorde(Config) { Noise = context.Noise });
            for (int i = 0; i < Brains.Length; i++)
            {
                Brains[i] = new ScriptedBrain { Human = i == 0 };
                Sim.SetBrain(i, Brains[i]);
            }
        }

        public static LevelData CreateLevel()
        {
            var level = new LevelData
            {
                SurvivorSpawns = Enumerable.Range(0, MatchSimulation.TeamSize)
                    .Select(i => new SpawnPose { Position = new Vector3(i * 5f, 0f, 0f) }).ToArray(),
                ZombieSpawns = new ZombieSpawnPoint[0],
                Route = new RouteNode[0],
                HoldoutPoints = new SpawnPose[0],
                Gates = new[]
                {
                    new GateDef { Id = 0, SwitchPosition = new Vector3(3f, 1.2f, 18f), Center = new Vector3(0f, 2f, 20f), Size = new Vector3(200f, 4f, 1f) },
                    new GateDef { Id = 1, SwitchPosition = new Vector3(3f, 1.2f, 38f), Center = new Vector3(0f, 2f, 40f), Size = new Vector3(200f, 4f, 1f) }
                },
                RegionAnchors = new[] { new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, 30f), new Vector3(0f, 0f, 50f) },
                Pickups = new[]
                {
                    new PickupState { Id = Medkit, Kind = PickupKind.Medkit, Position = new Vector3(-30f, 0f, 0f), Available = true },
                    new PickupState { Id = AmmoBox, Kind = PickupKind.AmmoBox, Position = new Vector3(-30f, 0f, 10f), Available = true }
                },
                RadioPosition = new Vector3(20f, 1f, 60f),
                RescueZoneCenter = new Vector3(0f, 0f, 60f)
            };
            return level;
        }

        /// <summary>Only with realHorde.</summary>
        public ZombieHorde RealHorde => (ZombieHorde)Sim.Context.Horde;
        public ref readonly ZombieState Z(int slot) => ref RealHorde.Get(slot);

        public int Spawn(Vector3 position, float chaseSpeed = 4.4f, float yaw = 0f, SpawnKind kind = SpawnKind.Group, Vector3? clue = null)
        {
            NUnit.Framework.Assert.IsTrue(RealHorde.TrySpawn(new SpawnRequest
            {
                Position = position, ChaseSpeed = chaseSpeed, Yaw = yaw, Kind = kind, HasClue = clue.HasValue,
                Clue = clue ?? Vector3.zero, Variant = 1
            }, out ZombieHandle handle));
            return handle.Slot;
        }

        public ZombieHandle Handle(int slot) => new ZombieHandle((ushort)slot, Z(slot).Generation);

        public ref readonly SurvivorState S(int id) => ref Sim.Survivor(id);

        public void Ticks(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Sim.Tick();
                Log.AddRange(Sim.Events);
            }
        }

        public void Seconds(float seconds) => Ticks(Mathf.RoundToInt(seconds * SimTime.TicksPerSecond));

        /// <summary>One idle tick, so the next held button counts as a new press.</summary>
        public void Release(int id)
        {
            Brains[id].Command.Buttons = CommandButtons.None;
            Ticks(1);
        }

        public void Hold(int id, CommandButtons buttons) => Brains[id].Command.Buttons = buttons;

        public void HoldInteract(int id, InteractKind kind, int target)
        {
            Brains[id].Command.Buttons = CommandButtons.Interact;
            Brains[id].Command.InteractKind = kind;
            Brains[id].Command.InteractTargetId = target;
        }

        public void Place(int id, Vector3 position)
        {
            Motors[id].Teleport(position);
            ref SurvivorState s = ref Sim.Context.Survivors[id];
            s.Position = s.PrevPosition = position;
            s.Velocity = Vector3.zero;
        }

        public DamageResult Hit(int id, int amount) =>
            Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Zombie, Amount = amount });

        public void Down(int id) => Hit(id, Config.Survivor.maxHealth);

        public void Kill(int id)
        {
            if (S(id).Life == LifeState.Healthy) Down(id);
            for (int i = 0; i < 100 && S(id).Life != LifeState.Dead; i++) Hit(id, 1);
        }

        public int Count(GameplayEventType type) => Log.Count(e => e.Type == type);
        public GameplayEvent Last(GameplayEventType type) => Log.Last(e => e.Type == type);
        public int Rejections(RejectReason reason) =>
            Log.Count(e => e.Type == GameplayEventType.CommandRejected && e.Param == (byte)reason);
    }
}
