using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameZombie.Sim
{
    /// <summary>
    /// What a match uses of all that its level offers. It follows from the seed alone, so every machine works it out for
    /// itself and nothing of it has to be sent.
    /// </summary>
    public sealed class MatchLayout
    {
        private enum Part : uint { Medkits, AmmoBoxes, Obstacles, Mannequins, Guards, Guns }

        /// <summary>By pickup id.</summary>
        public bool[] PickupActive { get; private set; }
        /// <summary>Pickups that hold a gun instead of what the level puts there, and which one. At most one of each kind.</summary>
        public (int Pickup, WeaponId Gun)[] Guns { get; private set; }
        /// <summary>-1 for none.</summary>
        public int ObstacleGroup { get; private set; }
        /// <summary>Indices into the mannequin spots of the level, never of one near the start. The other spots hold real mannequins.</summary>
        public byte[] LiveMannequins { get; private set; }
        /// <summary>Indices into the guard paths of the level: the ones with a guard on them.</summary>
        public byte[] LiveGuards { get; private set; }

        /// <summary>For a match that decides by itself which special zombies come (DebugOptions.OnlySpecial).</summary>
        internal void LeaveOutSpecials() => LiveMannequins = LiveGuards = Array.Empty<byte>();

        /// <summary>Of a match that is running, here or on another machine.</summary>
        public static MatchLayout Of(IMatchView view) =>
            Choose(view.Match.Seed, view.Level, view.Config, view.Run.State.StageCount > 0 ? view.Run.State.Plan : (StagePlan?)null);

        /// <summary>Without the roguelite rules: the first items in the list, no obstacles, and every mannequin is a real one.</summary>
        /// <param name="stage">The stage of the run the match is, if any.</param>
        public static MatchLayout Choose(ulong seed, LevelData level, MatchConfig config, StagePlan? stage = null)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (config == null) throw new ArgumentNullException(nameof(config));
            var layout = new MatchLayout { PickupActive = new bool[level.Pickups.Count], Guns = Array.Empty<(int, WeaponId)>(), ObstacleGroup = -1, LiveMannequins = Array.Empty<byte>(), LiveGuards = Array.Empty<byte>() };
            bool random = config.Roguelite.enabled;
            int medkits = config.Rescue.mapMedkits, boxes = config.Rescue.mapAmmoBoxes, early = 0;
            if (stage.HasValue)
            {
                StageNumbers numbers = config.Run.stages[stage.Value.Index];
                medkits = numbers.medkits;
                boxes = numbers.ammoBoxes + (stage.Value.Mark == RouteMark.Familiar ? config.Run.familiarAmmoBoxes : 0);
                if (stage.Value.Mark == RouteMark.Quiet) early = config.Run.quietMedkits;
            }
            layout._lastOwn = LastOwn(level);
            if (stage.HasValue && stage.Value.Mark == RouteMark.Jam)
                for (int i = 0; i < level.JamBoxes && i < config.Run.jamAmmoBoxes; i++) layout.PickupActive[layout._lastOwn + 1 + i] = true;
            layout.ChoosePickups(level, PickupKind.Medkit, medkits, early, random, new SimRandom(seed, RandomStream.Layout, (uint)Part.Medkits));
            layout.ChoosePickups(level, PickupKind.AmmoBox, boxes, 0, random, new SimRandom(seed, RandomStream.Layout, (uint)Part.AmmoBoxes));
            if (!random) return layout;
            if (config.Roguelite.foundGuns) layout.PlaceGuns(level, config.Roguelite, new SimRandom(seed, RandomStream.Layout, (uint)Part.Guns));

            if (level.ObstacleGroups > 0)
                layout.ObstacleGroup = new SimRandom(seed, RandomStream.Layout, (uint)Part.Obstacles).Range(0, level.ObstacleGroups);
            SpecialPlan plan = SpecialPlan.Choose(seed, config, stage);
            layout.LiveMannequins = ChooseSome(FarFromTheStart(level, config.Director.spawnMinDistance), plan.Mannequins, new SimRandom(seed, RandomStream.Layout, (uint)Part.Mannequins));
            // Where on his round a guard begins is for the SpecialDirector: it needs the walls.
            var rounds = new List<byte>();
            for (int i = 0; i < level.GuardPaths.Count; i++) rounds.Add((byte)i);
            layout.LiveGuards = ChooseSome(rounds, plan.Guards, new SimRandom(seed, RandomStream.Layout, (uint)Part.Guards));
            return layout;
        }

        private int _lastOwn;

        /// <summary>The last item that every match on this level may use. After it come those of a jammed road and the empty places.</summary>
        private static int LastOwn(LevelData level)
        {
            int last = level.Pickups.Count - 1;
            if (level.JamBoxes == 0) return last;
            while (last >= 0 && level.Pickups[last].Kind == PickupKind.AmmoHalf) last--;
            return last - level.JamBoxes;
        }

        /// <summary>The mannequin spots that keep the distance every zombie has to keep when it appears (BR-15).</summary>
        private static List<byte> FarFromTheStart(LevelData level, float distance)
        {
            var far = new List<byte>();
            for (int i = 0; i < level.MannequinSpots.Count; i++)
            {
                bool near = false;
                foreach (SpawnPose start in level.SurvivorSpawns) near |= (start.Position - level.MannequinSpots[i].Position).sqrMagnitude < distance * distance;
                if (!near) far.Add((byte)i);
            }
            return far;
        }

        private void ChoosePickups(LevelData level, PickupKind kind, int count, int early, bool random, SimRandom dice)
        {
            var open = new List<int>();
            for (int id = 0; id <= _lastOwn; id++) if (level.Pickups[id].Kind == kind && level.Pickups[id].Available) open.Add(id);
            if (!random)
            {
                for (int i = 0; i < open.Count && i < count + early; i++) PickupActive[open[i]] = true;
                return;
            }
            // First one for every area between gates, so no stretch of the way is without help, then the rest anywhere.
            for (int region = 0; region <= level.Gates.Count && count > 0; region++)
            {
                List<int> here = open.FindAll(id => RegionOf(level, level.Pickups[id].Position) == region);
                if (here.Count == 0) continue;
                Take(open, here[dice.Range(0, here.Count)]);
                count--;
            }
            for (; count > 0 && open.Count > 0; count--) Take(open, open[dice.Range(0, open.Count)]);
            // A promise of the road: these lie before the first gate, as far as there is room.
            for (; early > 0; early--)
            {
                List<int> here = open.FindAll(id => RegionOf(level, level.Pickups[id].Position) == 0);
                if (here.Count == 0) break;
                Take(open, here[dice.Range(0, here.Count)]);
            }
        }

        /// <summary>Where a medkit or a box could have been. Call it when those have their places.</summary>
        private void PlaceGuns(LevelData level, RogueliteConfig config, SimRandom dice)
        {
            var open = new List<int>();
            for (int id = 0; id <= _lastOwn; id++)
                if (level.Pickups[id].Available && !PickupActive[id] && level.Pickups[id].Kind <= PickupKind.AmmoBox) open.Add(id);
            var guns = new List<(int, WeaponId)>();
            void Place(WeaponId gun, float chance)
            {
                if (dice.Value01() >= chance || open.Count == 0) return;
                int id = open[dice.Range(0, open.Count)];
                Take(open, id);
                guns.Add((id, gun));
            }
            Place(WeaponId.Smg, config.smgChance);
            Place(WeaponId.Machete, config.macheteChance);
            Guns = guns.ToArray();
        }

        /// <summary>Puts the guns among the pickups of a match.</summary>
        public void ApplyGuns(PickupState[] pickups, MatchConfig config)
        {
            foreach ((int id, WeaponId gun) in Guns)
            {
                WeaponConfig weapon = config.Weapons[(int)gun];
                pickups[id].Kind = PickupKind.Gun;
                pickups[id].Gun = new WeaponState
                {
                    Id = gun, Magazine = weapon.magazineSize, Reserve = weapon.reserveMax < 0 ? weapon.reserveMax : Mathf.CeilToInt(weapon.reserveMax * config.Roguelite.foundAmmoShare)
                };
            }
        }

        private void Take(List<int> open, int id)
        {
            open.Remove(id);
            PickupActive[id] = true;
        }

        private static byte[] ChooseSome(List<byte> open, int count, SimRandom dice)
        {
            var chosen = new byte[Mathf.Min(count, open.Count)];
            for (int i = 0; i < chosen.Length; i++)
            {
                int pick = dice.Range(i, open.Count);
                chosen[i] = open[pick];
                open[pick] = open[i];
            }
            return chosen;
        }

        /// <summary>How many gates lie between the start and a point: 0 is the area the team starts in.</summary>
        public static int RegionOf(LevelData level, Vector3 point)
        {
            int region = 0;
            for (int i = 0; i < level.Gates.Count; i++)
            {
                GateDef gate = level.Gates[i];
                Vector3 across = gate.Size.x < gate.Size.z ? Vector3.right : Vector3.forward;
                if (Vector3.Dot(level.RegionAnchors[i + 1] - level.RegionAnchors[i], across) < 0f) across = -across;
                if (Vector3.Dot(point - gate.Center, across) > 0f) region = i + 1;
            }
            return region;
        }
    }
}
