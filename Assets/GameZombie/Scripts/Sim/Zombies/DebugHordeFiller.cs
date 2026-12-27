using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>Keeps the horde at its cap and always hunting. Only for the performance scene (DebugOptions.HoldZombieCount).</summary>
    internal sealed class DebugHordeFiller
    {
        private const int NoiseTicks = 3 * SimTime.TicksPerSecond;
        private const float SpawnJitter = 1.5f;
        /// <summary>With the roguelite rules the scene also holds the special zombies of its worst moment. The cable and the porter stand in for two helmets.</summary>
        private const int Helmets = 5, Speakers = 1, Mannequins = 2;

        private readonly SimContext _ctx;
        private SimRandom _spawnRandom, _variantRandom;

        public DebugHordeFiller(SimContext ctx)
        {
            _ctx = ctx;
            _spawnRandom = new SimRandom(ctx.Match.Seed, RandomStream.Spawn);
            _variantRandom = new SimRandom(ctx.Match.Seed, RandomStream.ZombieVariant);
        }

        public void EmitNoise()
        {
            if (_ctx.Match.Tick % NoiseTicks != 0) return;
            _ctx.Noise.Emit(new NoiseEvent
            {
                Position = _ctx.Survivors[(int)(_ctx.Match.Tick / NoiseTicks) % _ctx.Survivors.Length].Position,
                Radius = 1000f, Kind = NoiseKind.Other, SourceSurvivorId = -1
            });
        }

        public void Fill()
        {
            if (_ctx.Level.ZombieSpawns.Count == 0) return;
            if (_ctx.Config.Roguelite.enabled)
            {
                int cables = _ctx.Config.Specials.Cable.maxAlive > 0 ? 1 : 0, porters = _ctx.Config.Specials.Porter.maxAlive > 0 ? 1 : 0;
                FillUp(SpecialKind.Helmet, Helmets - cables - porters);
                FillUp(SpecialKind.Speaker, Speakers);
                FillUp(SpecialKind.Mannequin, Mannequins);
                FillUp(SpecialKind.Cable, cables);
                FillUp(SpecialKind.Porter, porters);
            }
            // The last stage of a run never has more than the boss allows.
            int most = _ctx.Boss != null && _ctx.Stage != null ? _ctx.Config.Boss.bossMaxAlive : _ctx.Config.Director.hardMaxAlive;
            int missing = most - _ctx.Horde.AliveCount;
            for (int i = 0; i < missing; i++)
            {
                Vector3 point = _ctx.Level.ZombieSpawns[_spawnRandom.Range(0, _ctx.Level.ZombieSpawns.Count)].Position;
                byte variant = ZombieVariants.Pick(_ctx.Config.Zombie, ref _variantRandom);
                bool spawned = _ctx.Horde.TrySpawn(new SpawnRequest
                {
                    Kind = SpawnKind.Horde, HasClue = true, Variant = variant,
                    Clue = _ctx.Survivors[_spawnRandom.Range(0, _ctx.Survivors.Length)].Position,
                    Position = point + new Vector3(_spawnRandom.Range(-SpawnJitter, SpawnJitter), 0f, _spawnRandom.Range(-SpawnJitter, SpawnJitter)),
                    Yaw = _spawnRandom.Range(0f, 360f), ChaseSpeed = ZombieVariants.ChaseSpeed(_ctx.Config.Zombie, variant, 1f)
                }, out _);
                if (!spawned) return;
            }
        }

        private void FillUp(SpecialKind kind, int wanted)
        {
            ISpecialView specials = _ctx.Horde.Specials;
            for (int i = 0; i < specials.Capacity; i++) if (specials.Get(i).Kind == kind) wanted--;
            for (; wanted > 0; wanted--)
            {
                int survivor = _spawnRandom.Range(0, _ctx.Survivors.Length);
                Vector3 clue = _ctx.Survivors[survivor].Position;
                var request = new SpawnRequest
                {
                    Kind = SpawnKind.Horde, HasClue = true, Clue = clue, Position = PointNear(clue), Yaw = _spawnRandom.Range(0f, 360f),
                    ChaseSpeed = 1f, Special = kind
                };
                if (!_ctx.Horde.TrySpawn(request, out ZombieHandle zombie)) return;
                // Nobody walks by to wake this one up.
                if (kind == SpecialKind.Mannequin) _ctx.Horde.ApplyShove(zombie, survivor, Vector3.forward, 0f, 0f, false);
            }
        }

        /// <summary>A spawn point from which a mannequin still follows; the nearest one if there is none.</summary>
        private Vector3 PointNear(Vector3 place)
        {
            int count = _ctx.Level.ZombieSpawns.Count, first = _spawnRandom.Range(0, count);
            Vector3 nearest = _ctx.Level.ZombieSpawns[first].Position;
            for (int i = 0; i < count; i++)
            {
                Vector3 point = _ctx.Level.ZombieSpawns[(first + i) % count].Position;
                float distance = (point - place).sqrMagnitude, reach = _ctx.Config.Specials.stalkRange, least = _ctx.Config.Director.spawnMinDistance;
                if (distance <= reach * reach && distance >= least * least) return point;
                if (distance < (nearest - place).sqrMagnitude) nearest = point;
            }
            return nearest;
        }
    }
}
