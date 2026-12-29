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
        private enum Part : uint { Medkits, AmmoBoxes, Obstacles, Mannequins, Guards, Finds }

        /// <summary>By pickup id.</summary>
        public bool[] PickupActive { get; private set; }
        /// <summary>What lies in each place for finds, in the order of <see cref="LevelData.Finds"/>, as a <see cref="FindCode"/>.</summary>
        public byte[] Finds { get; private set; }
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
            var layout = new MatchLayout { PickupActive = new bool[level.Pickups.Count], Finds = new byte[level.Finds.Count], ObstacleGroup = -1, LiveMannequins = Array.Empty<byte>(), LiveGuards = Array.Empty<byte>() };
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
            if (config.Roguelite.finds) layout.PlaceFinds(level, config.Roguelite, !stage.HasValue || stage.Value.Index == 0, new SimRandom(seed, RandomStream.Layout, (uint)Part.Finds));
            if (!random) return layout;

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
            while (last >= 0 && level.Pickups[last].Kind >= PickupKind.AmmoHalf) last--;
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
            // A promise of the road comes before what may lie anywhere: before the first gate while there is room, then in the next area.
            for (; early > 0 && open.Count > 0; early--)
            {
                int first = level.Gates.Count;
                foreach (int id in open) first = Math.Min(first, RegionOf(level, level.Pickups[id].Position));
                List<int> here = open.FindAll(id => RegionOf(level, level.Pickups[id].Position) == first);
                Take(open, here[dice.Range(0, here.Count)]);
            }
            for (; count > 0 && open.Count > 0; count--) Take(open, open[dice.Range(0, open.Count)]);
        }

        /// <summary>
        /// The mat has a gun for everybody when a run begins, and a few after a safe room. Between the gates lie some more, and gear.
        /// Every kind has its turn before any comes again, so no two nights are alike and none is poor.
        /// </summary>
        private void PlaceFinds(LevelData level, RogueliteConfig config, bool begins, SimRandom dice)
        {
            var mat = new List<int>();
            var areas = new List<int>[level.Gates.Count + 1];
            for (int i = 0; i < areas.Length; i++) areas[i] = new List<int>();
            for (int i = 0; i < level.Finds.Count; i++) (level.Finds[i].OnMat ? mat : areas[RegionOf(level, level.Finds[i].Position)]).Add(i);

            var way = new Bag<WeaponId>(config.wayGuns);
            var extras = new Bag<WeaponId>(config.matExtras);
            int count = begins ? mat.Count : Mathf.Min(config.matLater, mat.Count), fixedOnes = begins ? config.matGuns.Count : 0;
            for (int n = 0; n < count; n++) Lay(mat, FindCode.Of(n < fixedOnes ? config.matGuns[n] : begins ? extras.Draw(ref dice) : way.Draw(ref dice)), ref dice);

            var gear = new Bag<GearKind>(config.wayGear);
            foreach (List<int> area in areas)
            {
                for (int n = 0; n < config.areaGuns && area.Count > 0; n++) Lay(area, FindCode.Of(way.Draw(ref dice)), ref dice);
                for (int n = 0; n < config.areaGear && area.Count > 0; n++) Lay(area, FindCode.Of(gear.Draw(ref dice)), ref dice);
            }
        }

        private void Lay(List<int> open, byte what, ref SimRandom dice)
        {
            int pick = dice.Range(0, open.Count), spot = open[pick];
            open.RemoveAt(pick);
            Finds[spot] = what;
            PickupActive[PickupActive.Length - Finds.Length + spot] = true;
        }

        /// <summary>Everything in it comes out once, in any order, before it is filled again.</summary>
        private sealed class Bag<T>
        {
            private readonly IReadOnlyList<T> _all;
            private readonly List<T> _left = new List<T>();
            public Bag(IReadOnlyList<T> all) => _all = all;

            public T Draw(ref SimRandom dice)
            {
                if (_left.Count == 0) _left.AddRange(_all);
                int pick = dice.Range(0, _left.Count);
                T drawn = _left[pick];
                _left.RemoveAt(pick);
                return drawn;
            }
        }

        /// <summary>Puts the finds among the pickups of a match.</summary>
        public void ApplyFinds(PickupState[] pickups, LevelData level, MatchConfig config)
        {
            for (int i = 0; i < Finds.Length; i++)
            {
                ref PickupState pickup = ref pickups[level.FirstFind + i];
                if (Finds[i] == 0) continue;
                if (FindCode.IsGear(Finds[i]))
                {
                    (pickup.Kind, pickup.Gear, pickup.Count) = (PickupKind.Gear, FindCode.Gear(Finds[i]), 1);
                    continue;
                }
                WeaponConfig weapon = config.Weapons[(int)FindCode.Gun(Finds[i])];
                pickup.Kind = PickupKind.Gun;
                pickup.Gun = new WeaponState
                {
                    Id = weapon.id, Magazine = weapon.magazineSize,
                    Reserve = level.Finds[i].OnMat || weapon.reserveMax < 0 ? weapon.reserveStart : Mathf.CeilToInt(weapon.reserveMax * config.Roguelite.foundAmmoShare)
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
