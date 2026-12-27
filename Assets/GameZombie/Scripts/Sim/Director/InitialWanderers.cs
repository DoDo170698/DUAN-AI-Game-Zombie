using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// Zombies placed while the match prepares, spread over the whole level. They need no path to the team and no maximum
    /// distance, but still stay out of sight and beyond spawnMinDistance (BR-15).
    /// </summary>
    internal static class InitialWanderers
    {
        public static void Place(SimContext ctx, IMatchView view)
        {
            IReadOnlyList<ZombieSpawnPoint> points = ctx.Level.ZombieSpawns;
            if (points.Count == 0) return;
            DirectorConfig director = ctx.Config.Director;
            float speed = ctx.Stage != null ? Director.Difficulty(director.difficultyCurve, ctx.Stage.CurveSeconds(0f)).speedMultiplier : director.difficultyCurve[0].speedMultiplier;
            var random = new SimRandom(ctx.Match.Seed, RandomStream.Spawn);
            var variants = new SimRandom(ctx.Match.Seed, RandomStream.ZombieVariant);

            var order = new int[points.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int other = random.Range(0, i + 1);
                (order[i], order[other]) = (order[other], order[i]);
            }

            // Every round takes at most one point per group, so the zombies do not bunch up in a few alcoves.
            int left = director.initialWanderers;
            var used = new bool[points.Count];
            var groups = new HashSet<byte>();
            for (bool placedAny = true; left > 0 && placedAny;)
            {
                placedAny = false;
                groups.Clear();
                foreach (int index in order)
                {
                    if (left == 0) break;
                    if (used[index] || !groups.Add(points[index].Group)) continue;
                    used[index] = true;
                    placedAny = true;
                    Vector3 position = points[index].Position;
                    if (IsTooClose(view, position, director.spawnMinDistance) || VisibilityCheck.AnyoneNotices(ctx, position)) continue;
                    byte variant = ZombieVariants.Pick(ctx.Config.Zombie, ref variants);
                    if (!ctx.Horde.TrySpawn(new SpawnRequest
                        {
                            Kind = SpawnKind.Initial, Position = position, Yaw = random.Range(0f, 360f), Variant = variant,
                            ChaseSpeed = ZombieVariants.ChaseSpeed(ctx.Config.Zombie, variant, speed)
                        }, out _)) return;
                    left--;
                }
            }
        }

        private static bool IsTooClose(IMatchView view, Vector3 position, float minDistance)
        {
            for (int id = 0; id < view.SurvivorCount; id++)
                if ((view.Survivor(id).Position - position).sqrMagnitude < minDistance * minDistance) return true;
            return false;
        }
    }
}
