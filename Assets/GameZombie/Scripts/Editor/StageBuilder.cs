using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Editor
{
    /// <summary>
    /// Builds the scenes of a run. Each holds every door a seed may choose: the runner shuts those it did not. Boxes, walls and
    /// light come from the same code as Level_M1.
    /// </summary>
    public static class StageBuilder
    {
        internal static readonly string[] Scenes = MoreStages.Scenes;
        private const float SwitchReach = 0.45f, SwitchStand = 1.05f;

        [MenuItem("GameZombie/Build Stages")]
        public static void Build()
        {
            foreach (string scene in Scenes) Build(scene);
        }

        /// <summary>The first pair alone, for a quick look.</summary>
        public static void BuildFirst() => Build(StageLayout.P01P02);

        /// <summary>From the command line: only the stages named in GZ_STAGES, "P06_P02,P04_P06".</summary>
        public static void BuildSome()
        {
            foreach (string name in System.Environment.GetEnvironmentVariable("GZ_STAGES").Split(',')) Build(BuildPaths.Scenes + "/Stage_" + name.Trim() + ".unity");
        }

        public static void Build(string path)
        {
            BuildPaths.EnsureFolder(BuildPaths.Scenes);
            StageLayout stage = MoreStages.For(path);
            if (stage.Second is P07KaraokeNgoNho) KrKit.Offer();
            LevelPlan plan = stage.Level;
            var scene = EnvBake.Open(path);
            Transform root = LevelBuilder.BuildBoxes(plan);
            var level = root.gameObject.AddComponent<LevelDefinition>();
            Define(level, plan);
            if (stage.Second != null) DefinePair(level, stage);
            else DefineLast(level, stage);
            MatchRunner runner = LevelBuilder.BuildGame(root, level, plan);

            Transform doors = LevelBuilder.Child(root, "Doors");
            // The gate stands in one place, but each of the three can be the one.
            for (int i = 0; i < level.OutOfFirst.Length; i++)
                if (i != 1) LevelBuilder.GateGround(doors, "Gate Ground " + i, level.OutOfFirst[i].Gate, 0);
            BuildOuterDoors(doors, plan);
            SceneKit.BakeNavMesh(path);
            // After the bake: they cut their holes while the game runs.
            for (int i = 0; i < level.OutOfFirst.Length; i++)
            {
                level.OutOfFirst[i].Shut = Shut(doors, "Out Of First " + i, level.OutOfFirst[i].Gate, true);
                level.IntoSecond[i].Shut = Shut(doors, "Into Second " + i, level.IntoSecond[i].Gate, false);
                level.OutOfSecond[i].Shut = Shut(doors, "Out Of Second " + i, level.OutOfSecond[i].Gate, false);
            }
            EnvLevelArt.Dress(root, plan, level);
            StageTidy.Run(root, plan);
            if (path == StageLayout.P02P01) AlleySign.Lower(stage.Second.Sign);
            if (stage.Second == null) P03DuongVao.SoftenRadioLamp();
            LevelSoundBuilder.Add(root, plan);
            if (stage.Second != null) BuildSwitch(root, level, plan, runner, stage);
            BuildRoadCards(root, level);
            GameObject rogue = LevelRogueBuilder.Add(level, stage.RogueParts(), stage.Second != null ? new[] { (0, new Vector3(4.7f, 0f, StageLayout.FirstJoint + 0.4f)) } : new (int, Vector3)[0]);
            if (stage.Second != null) LevelJamBuilder.Add(level, rogue.transform, stage.Level);
            if (StageDark.Is(path)) BlackoutLook.Run(root, stage);
            LevelDress.Add(root, plan, rogue.transform, path);
            LevelKaraokeBuilder.Add(level, root);
            LootPlacer.Place(level);
            Check(level, path, rogue.transform);
            EditorUtility.SetDirty(level);
            SceneKit.Save(scene, path);
        }

        private static void Define(LevelDefinition level, LevelPlan plan)
        {
            // In the south room, away from the counter, looking at the door.
            level.SurvivorSpawns = new[] { (-1.2f, 9f), (0.2f, 8.6f), (1.6f, 9f), (-1.2f, 6.8f), (0.4f, 6.4f), (2f, 6.8f) }
                .Select(p => new SpawnPose { Position = new Vector3(p.Item1, 0f, p.Item2 - K01TiemTapHoa.Depth) }).ToArray();
            level.Pickups = LevelBuilder.Pickups(plan);
            level.ZombieSpawns = LevelBuilder.ZombieSpawns(plan).ToArray();
        }

        private static void DefinePair(LevelDefinition level, StageLayout stage)
        {
            IStagePiece first = stage.First, second = stage.Second;
            level.Route = stage.Way(stage.FirstShift, p => first.Enter(p, 1));
            level.OutOfFirst = StageJoint.Doors.Select((x, i) =>
            {
                (Vector3 back, float yaw) = stage.Ask(stage.FirstShift, p => first.Switch(p, i));
                Vector3 front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var stand = new RouteNode { Position = LevelRogueBuilder.Flat(back + front * SwitchStand), Interact = InteractKind.OpenGate, TargetId = 0 };
                return new DoorSpot
                {
                    Gate = new GateDef { Id = 0, SwitchPosition = back + front * SwitchReach, Center = Middle(x, StageLayout.FirstJoint), Size = DoorSize },
                    Route = stage.Way(stage.FirstShift, p => first.Leave(p, i)).Append(stand).Append(Node(x, StageLayout.FirstJoint + 3f)).ToArray()
                };
            }).ToArray();
            level.IntoSecond = StageJoint.Doors.Select((x, i) => new DoorSpot
            {
                Gate = new GateDef { Id = -1, Center = Middle(x, StageLayout.SecondSouth), Size = DoorSize },
                Route = new[] { Node(x, StageLayout.SecondSouth - 3f) }.Concat(stage.Way(stage.SecondShift, p => second.Enter(p, i))).ToArray()
            }).ToArray();
            var breaker = new Vector3(StageJoint.BreakerX, 1.2f, StageLayout.NorthRoom - LevelBuilder.WallThickness * 0.5f);
            level.OutOfSecond = StageJoint.Doors.Select((x, i) => new DoorSpot
            {
                Gate = new GateDef { Id = -1, Center = Middle(x, StageLayout.LastJoint), Size = DoorSize },
                Route = stage.Way(stage.SecondShift, p => second.Leave(p, i)).Concat(new[]
                {
                    Node(x, StageLayout.LastJoint - 2f), Node(x, StageLayout.LastJoint + 2.6f),
                    new RouteNode { Position = LevelRogueBuilder.Flat(breaker + Vector3.back * SwitchStand), Interact = InteractKind.HoldBreaker }
                }).ToArray()
            }).ToArray();

            level.BreakerPosition = breaker + Vector3.back * SwitchReach;
            level.SafeDoor = new GateDef
            {
                Id = 1, SwitchPosition = new Vector3(1.35f, 1.2f, StageLayout.NorthRoom + 0.4f),
                Center = new Vector3(0f, LevelBuilder.DoorHeight * 0.5f, StageLayout.NorthRoom), Size = new Vector3(K01TiemTapHoa.DoorWidth, LevelBuilder.DoorHeight, 0.2f)
            };
            level.SafeRoom = new Bounds(new Vector3(0f, 1.5f, StageLayout.NorthRoom + K01TiemTapHoa.Depth * 0.5f), new Vector3(12f, 4f, K01TiemTapHoa.Depth));
            level.RoadCards = new[] { 5.2f, 6.8f }.Select(z => new Vector3(-3.12f, LevelBuilder.TableHeight + 0.17f, StageLayout.NorthRoom + z)).ToArray();
            level.HoldoutPoints = new[] { (-6.6f, 3.4f), (-2.2f, 3f), (2.2f, 3f), (6.6f, 3.4f), (-0.6f, 5.6f) }
                .Select(p => new SpawnPose { Position = new Vector3(p.Item1, 0f, StageLayout.LastJoint + p.Item2), Yaw = p.Item1 < -5f ? -90f : p.Item1 > 5f ? 90f : 180f }).ToArray();
            level.RegionAnchors = new[] { stage.Ask(stage.FirstShift, first.Anchor), stage.Ask(stage.SecondShift, second.Anchor), new Vector3(0f, 0f, StageLayout.NorthRoom + 4f) };
            // A draft: the match puts the first gate where its seed wants it.
            level.Gates = new[] { level.OutOfFirst[1].Gate, level.SafeDoor };
            stage.Level.Switches.Add(("Switch 1", stage.Ask(stage.FirstShift, p => first.Switch(p, 1)).Back, stage.Ask(stage.FirstShift, p => first.Switch(p, 1)).Yaw));
        }

        private static void DefineLast(LevelDefinition level, StageLayout stage)
        {
            stage.Ask(stage.SecondShift, p => { P03BenXe.Define(p, level); return 0; });
            level.Route = stage.Way(stage.FirstShift, P03DuongVao.Way).Concat(stage.Way(stage.SecondShift, p => new[] { p.Node(25.5f, 136f, InteractKind.CallRescue) })).ToArray();
            level.RegionAnchors = new[] { new Vector3(0f, 0f, 4f) };
        }

        private static readonly Vector3 DoorSize = new Vector3(StageJoint.DoorWidth, LevelBuilder.GateHeight, 0.2f);
        private static Vector3 Middle(float x, float z) => new Vector3(x, LevelBuilder.GateHeight * 0.5f, z);
        private static RouteNode Node(float x, float z) => new RouteNode { Position = new Vector3(x, 0f, z) };

        /// <summary>What the pieces of a stage offer a seed, with their shifts.</summary>
        private static (LevelRogueParts, Vector3)[] RogueParts(this StageLayout stage)
        {
            var parts = new List<(LevelRogueParts, Vector3)>();
            foreach ((ILevelPiece piece, Vector3 shift) in stage.Level.Pieces)
            {
                if (piece is P01HemGap)
                {
                    parts.Add((LevelRogueParts.P01, shift));
                    parts.Add((LevelRogueParts.P01Branches, shift));
                }
                else if (piece is P02SanCho) parts.Add((LevelRogueParts.P02, shift));
                else if (piece is P03BenXe) parts.Add((LevelRogueParts.P03, shift));
                else if (piece is P06BaiGiuXe) parts.Add((P06BaiGiuXe.Rogue, shift));
                else if (piece is P07KaraokeNgoNho) parts.Add((P07KaraokeNgoNho.Rogue, shift));
                else if (piece is P04XomTro && MoreStages.IsNew(stage)) parts.Add((MoreRogueParts.P04, shift));
                else if (piece is P05PhoQuan && MoreStages.IsNew(stage)) parts.Add((MoreRogueParts.P05, shift));
            }
            return parts.ToArray();
        }

        // --- doors

        /// <summary>The doors of the safe rooms that lead out of the map. Nobody ever opens them.</summary>
        private static void BuildOuterDoors(Transform parent, LevelPlan plan)
        {
            var spots = new List<float> { -K01TiemTapHoa.Depth };
            if (plan.Zones.Any(zone => zone.Name == "K2")) spots.Add(StageLayout.Length);
            foreach (float z in spots)
            {
                GameObject door = SceneKit.Box(parent, "Outer Door " + z, new Vector3(0f, LevelBuilder.DoorHeight * 0.5f, z), new Vector3(K01TiemTapHoa.DoorWidth, LevelBuilder.DoorHeight, 0.3f), "M_Wall", obstacle: true);
                UnityEngine.Object.DestroyImmediate(door.GetComponent<MeshRenderer>());
                UnityEngine.Object.DestroyImmediate(door.GetComponent<MeshFilter>());
                // The chain hangs on the side of the room.
                GameObject leaf = LevelRogueBuilder.KitArt(LevelBuilder.Child(parent, "Outer Leaf " + z), "K01_RollerDoor_Leaf");
                leaf.transform.SetPositionAndRotation(new Vector3(0f, 0f, z), Quaternion.Euler(0f, z < 0f ? 180f : 0f, 0f));
            }
        }

        /// <summary>
        /// What stands in a place that this seed does not use: a gate with a chain of junk before it, or two sheets of tin that
        /// somebody nailed up.
        /// </summary>
        private static GameObject Shut(Transform parent, string name, GateDef door, bool gate)
        {
            var shut = new GameObject("Shut " + name) { layer = GameLayers.World };
            shut.transform.SetParent(parent, false);
            shut.transform.position = LevelRogueBuilder.Flat(door.Center);
            LevelRogueBuilder.Solid(shut, new Vector3(0f, door.Size.y * 0.5f, 0f), new Vector3(door.Size.x, door.Size.y, 0.3f));
            void Art(string piece, Vector3 at, float yaw, Vector3 scale)
            {
                GameObject art = LevelRogueBuilder.KitArt(shut.transform, piece);
                art.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                art.transform.localScale = scale;
            }
            if (gate) Art("Gate_Leaf_4m", Vector3.zero, 0f, Vector3.one);
            else
            {
                Art("Partition_Tin_2p5m", new Vector3(-1f, 0f, 0f), 0f, new Vector3(0.82f, 0.74f, 1f));
                Art("Partition_Tin_2p5m", new Vector3(1f, 0f, 0.05f), 180f, new Vector3(0.82f, 0.72f, 1f));
            }
            shut.SetActive(false);
            return shut;
        }

        /// <summary>The switch box with its marks and lamps, one for all three places of the gate.</summary>
        private static void BuildSwitch(Transform root, LevelDefinition level, LevelPlan plan, MatchRunner runner, StageLayout stage)
        {
            Transform objects = root.Find("Objects");
            (string name, Vector3 back, float yaw) = plan.Switches[0];
            Transform rig = LevelBuilder.Child(objects, "Gate Switch");
            rig.SetPositionAndRotation(back, Quaternion.Euler(0f, yaw, 0f));
            LevelRogueBuilder.KitArt(rig, "Gate_Switch");
            foreach (string part in new[] { name, "Lamp Closed 1", "Lamp Open 1" }) objects.Find(part).SetParent(rig, true);

            var view = root.gameObject.AddComponent<StageDoorsView>();
            BuildPaths.Assign(view, "_runner", runner);
            BuildPaths.Assign(view, "_level", level);
            BuildPaths.Assign(view, "_switch", rig);
            BuildPaths.Assign(view, "_roller", level.GatePanels[1].Find("Visual Art"));
            var spots = new SerializedObject(view);
            SerializedProperty poses = spots.FindProperty("_switchPoses");
            poses.arraySize = level.OutOfFirst.Length;
            for (int i = 0; i < poses.arraySize; i++)
            {
                (Vector3 at, float turn) = stage.Ask(stage.FirstShift, p => stage.First.Switch(p, i));
                poses.GetArrayElementAtIndex(i).vector4Value = new Vector4(at.x, at.y, at.z, turn);
            }
            spots.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Two pieces of cardboard leaning on the counter, the same in both rooms. The words come from the UI.</summary>
        private static void BuildRoadCards(Transform root, LevelDefinition level)
        {
            Transform cards = LevelBuilder.Child(root, "Road Cards");
            Vector3 toSouth = Vector3.back * StageLayout.Length;
            Vector3[] spots = level.RoadCards.Length > 0 ? level.RoadCards : new Vector3[0];
            for (int i = 0; i < spots.Length; i++)
                foreach (bool north in new[] { true, false })
                {
                    Transform card = LevelBuilder.Child(cards, "Road Card " + (char)('A' + i) + (north ? " North" : " South"));
                    card.SetPositionAndRotation(north ? spots[i] : spots[i] + toSouth, Quaternion.Euler(-12f, 90f, 0f));
                    LevelRogueBuilder.KitArt(card, "K01_RouteSign").transform.SetPositionAndRotation(card.position + new Vector3(0.037f, -0.176f, 0f), Quaternion.Euler(0f, 90f, 0f));
                }
        }

        // --- can it be played?

        /// <summary>
        /// Walks the way of every set of doors. Everything that fails is an error in the log, so that there still is a scene to
        /// look at; the edit mode test fails on the same list.
        /// </summary>
        private static void Check(LevelDefinition level, string path, Transform rogue)
        {
            List<string> problems = LevelRogueCheck.Stage(level, out string lengths, System.Environment.GetEnvironmentVariable("GZ_CHECK_ALL") == "1");
            problems.AddRange(LevelRogueCheck.Overlaps(rogue));
            if (level.Circles.Length > 0) for (int group = -1; group < level.ObstacleGroups.Length; group++) problems.AddRange(LevelRogueCheck.Arena(level, group));
            Debug.Log(path + ": " + lengths);
            foreach (string problem in problems) Debug.LogError("Stage problem " + path + ": " + problem);
        }
    }
}
