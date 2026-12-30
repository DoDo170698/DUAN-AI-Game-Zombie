using System;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GameZombie.Editor
{
    /// <summary>
    /// Builds a level from a plan. Areas are rectangles; walls are derived from their edges, so two areas that touch share one
    /// wall and only listed openings connect them. Level_M1 is P01, P02 and P03 side by side; StageBuilder makes the stages
    /// of a run from the same pieces.
    /// </summary>
    public static class LevelBuilder
    {
        internal const float WallHeight = 4f, WallThickness = 0.3f, DoorHeight = 2.4f, GateHeight = 3f, TableHeight = 0.8f, AlcoveLength = 12f, AlcoveWidth = 4f, BaffleLength = 2.5f;
        private const string InputActions = "Assets/InputSystem_Actions.inputactions";

        internal static LevelPlan PlanM1()
        {
            var plan = new LevelPlan(BuildPaths.LevelScene) { Probes = new Bounds(new Vector3(24f, 3.4f, 77f), new Vector3(86f, 8.8f, 182f)) };
            foreach (ILevelPiece piece in new ILevelPiece[] { new P01HemGap(false), new P02SanCho(false), new P03BenXe(), new M1Links() }) plan.Add(piece, Vector3.zero);
            return plan;
        }

        /// <summary>The walls of a plan are worked out while its boxes are built. This is the plan with its walls, for whoever comes after that.</summary>
        internal static LevelPlan PlanM1WithWalls()
        {
            LevelPlan plan = PlanM1();
            UnityEngine.Object.DestroyImmediate(BuildBoxes(plan).gameObject);
            return plan;
        }

        public static void Build()
        {
            LevelPlan plan = PlanM1();
            var scene = EnvBake.Open(plan.Scene);
            Transform root = BuildBoxes(plan);
            LevelDefinition level = BuildDefinition(root.gameObject, plan);
            MatchRunner runner = BuildGame(root, level, plan);
            SceneKit.BakeNavMesh(plan.Scene);
            Validate(level);
            // Last, because it only adds pictures: no collider, no change to anything above.
            EnvLevelArt.Dress(root, plan, level);
            LevelSoundBuilder.Add(root, plan);
            SceneKit.Save(scene, plan.Scene);
        }

        /// <summary>The solid part of a level.</summary>
        internal static Transform BuildBoxes(LevelPlan plan)
        {
            plan.Check();
            Transform root = new GameObject("Level").transform, collision = Child(root, "Collision");
            BuildGround(collision, plan);
            BuildWalls(collision, plan);
            BuildAlcoveBaffles(collision, plan);
            foreach (LevelPlan.Box box in plan.Boxes) SceneKit.Box(Child(collision, box.Zone), box.Name, box.Center, box.Size, box.Material, obstacle: true);
            LevelFurniture.Build(collision, plan);
            return root;
        }

        /// <summary>Everything that moves, is used or shows: gates, items, the player's eyes, the horde.</summary>
        internal static MatchRunner BuildGame(Transform root, LevelDefinition level, LevelPlan plan)
        {
            BuildGates(Child(root, "Gates"), level);
            MatchRunner runner = SceneKit.Match(level);
            BuildObjects(Child(root, "Objects"), level, runner, plan);
            BuildPlayer(runner);
            return runner;
        }

        private static void BuildGround(Transform collision, LevelPlan plan)
        {
            foreach (Zone zone in plan.AllZones())
                SceneKit.Box(Child(collision, zone.Name), "Ground", zone.Center + Vector3.down * 0.25f, zone.Size + Vector3.up * 0.5f, "M_Ground");
        }

        private static void BuildWalls(Transform collision, LevelPlan plan)
        {
            var openings = new List<Opening>(plan.Openings);
            foreach (LevelPlan.Alcove alcove in plan.Alcoves)
            {
                bool alongX = alcove.Inward.x == 0f;
                float middle = alongX ? alcove.Mouth.x : alcove.Mouth.z;
                openings.Add(new Opening { AlongX = alongX, Line = alongX ? alcove.Mouth.z : alcove.Mouth.x, From = middle - AlcoveWidth * 0.5f, To = middle + AlcoveWidth * 0.5f });
            }

            var edges = new Dictionary<(bool AlongX, float Line), List<Vector2>>();
            void Edge(bool alongX, float line, float from, float to)
            {
                if (!edges.TryGetValue((alongX, line), out List<Vector2> list)) edges[(alongX, line)] = list = new List<Vector2>();
                list.Add(new Vector2(from, to));
            }
            foreach (Zone zone in plan.AllZones())
            {
                Edge(true, zone.Z0, zone.X0, zone.X1);
                Edge(true, zone.Z1, zone.X0, zone.X1);
                Edge(false, zone.X0, zone.Z0, zone.Z1);
                Edge(false, zone.X1, zone.Z0, zone.Z1);
            }

            Transform walls = Child(collision, "Walls");
            foreach (KeyValuePair<(bool AlongX, float Line), List<Vector2>> edge in edges.OrderBy(e => e.Key.AlongX).ThenBy(e => e.Key.Line))
            {
                List<Opening> gaps = openings.Where(o => o.AlongX == edge.Key.AlongX && o.Line == edge.Key.Line).OrderBy(o => o.From).ToList();
                foreach (Vector2 span in Merge(edge.Value))
                {
                    float from = span.x - WallThickness * 0.5f;
                    foreach (Opening gap in gaps.Where(g => g.From >= span.x && g.To <= span.y))
                    {
                        Wall(plan, walls, edge.Key.AlongX, edge.Key.Line, from, gap.From, 0f, WallHeight);
                        // A raised leaf hides behind its lintel, which is therefore twice as high.
                        if (gap.Lintel > 0f)
                            Wall(plan, walls, edge.Key.AlongX, edge.Key.Line, gap.From, gap.To, gap.Lintel, gap.Leaf ? gap.Lintel * 2f + 0.1f : WallHeight);
                        from = gap.To;
                    }
                    Wall(plan, walls, edge.Key.AlongX, edge.Key.Line, from, span.y + WallThickness * 0.5f, 0f, WallHeight);
                }
            }

            foreach (LevelPlan.InnerWall inner in plan.InnerWalls)
                Wall(plan, Child(collision, inner.Zone), inner.AlongX, inner.Line, inner.From, inner.To, inner.Bottom, inner.Top);
        }

        private static List<Vector2> Merge(List<Vector2> spans)
        {
            var merged = new List<Vector2>();
            foreach (Vector2 span in spans.OrderBy(s => s.x))
            {
                if (merged.Count > 0 && span.x <= merged[merged.Count - 1].y)
                    merged[merged.Count - 1] = new Vector2(merged[merged.Count - 1].x, Mathf.Max(merged[merged.Count - 1].y, span.y));
                else merged.Add(span);
            }
            return merged;
        }

        private static void Wall(LevelPlan plan, Transform parent, bool alongX, float line, float from, float to, float bottom, float top)
        {
            // Openings that reach a corner leave only half a wall thickness behind.
            if (to - from <= WallThickness * 0.5f + 0.001f) return;
            plan.Walls.Add(new WallRun { AlongX = alongX, Line = line, From = from, To = to, Bottom = bottom, Top = top });
            float middle = (from + to) * 0.5f, height = (bottom + top) * 0.5f;
            SceneKit.Box(parent, "Wall " + (alongX ? "Z" : "X") + line + " " + from.ToString("0.#") + (bottom > 0f ? " Lintel" : ""),
                alongX ? new Vector3(middle, height, line) : new Vector3(line, height, middle),
                alongX ? new Vector3(to - from, top - bottom, WallThickness) : new Vector3(WallThickness, top - bottom, to - from), "M_Wall", obstacle: true);
        }

        private static void BuildAlcoveBaffles(Transform collision, LevelPlan plan)
        {
            foreach (LevelPlan.Alcove alcove in plan.Alcoves)
            {
                Vector3 inward = alcove.Inward, mouth = alcove.Mouth + Vector3.up * (WallHeight * 0.5f), right = Vector3.Cross(Vector3.up, inward);
                float offset = (AlcoveWidth - BaffleLength) * 0.5f;
                Vector3 size = right * BaffleLength + inward * WallThickness;
                size = new Vector3(Mathf.Abs(size.x), WallHeight, Mathf.Abs(size.z));
                Transform zone = Child(collision, alcove.Name);
                SceneKit.Box(zone, "Baffle 1", mouth + inward * 5f - right * offset, size, "M_Wall", obstacle: true);
                SceneKit.Box(zone, "Baffle 2", mouth + inward * 8f + right * offset, size, "M_Wall", obstacle: true);
            }
        }

        private static LevelDefinition BuildDefinition(GameObject root, LevelPlan plan)
        {
            var level = root.AddComponent<LevelDefinition>();
            level.SurvivorSpawns = new[] { (3f, 3f), (7f, 3f), (11f, 3f), (3f, 6f), (7f, 6f), (11f, 6f) }
                .Select(p => new SpawnPose { Position = new Vector3(p.Item1, 0f, p.Item2) }).ToArray();
            level.Gates = new[]
            {
                new GateDef { Id = 0, SwitchPosition = new Vector3(25.5f, 1.2f, 58f), Center = new Vector3(27f, 1.5f, 60f), Size = new Vector3(4f, GateHeight, 0.2f) },
                new GateDef { Id = 1, SwitchPosition = new Vector3(33f, 1.2f, 117.3f), Center = new Vector3(36f, 1.5f, 118f), Size = new Vector3(5f, GateHeight, 0.2f) }
            };
            level.Route = new[]
            {
                Node(7f, 14f), Node(7f, 40f), Node(27f, 40f), Node(26.2f, 58f, InteractKind.OpenGate, 0), Node(28.5f, 71.5f), Node(28.5f, 93f),
                Node(29f, 98f), Node(27f, 104f), Node(31f, 110f), Node(33f, 116.6f, InteractKind.OpenGate, 1), Node(36f, 122f),
                Node(25.5f, 136f, InteractKind.CallRescue)
            };
            level.RegionAnchors = new[] { new Vector3(7f, 0f, 14f), new Vector3(28.5f, 0f, 71.5f), new Vector3(36f, 0f, 122f) };
            P03BenXe.Define(plan, level);
            level.Pickups = Pickups(plan);
            level.ZombieSpawns = ZombieSpawns(plan).ToArray();
            return level;
        }

        /// <summary>First aid before ammunition, each kind in the order of the pieces.</summary>
        internal static PickupState[] Pickups(LevelPlan plan) => plan.Pickups.OrderBy(item => item.Kind)
            .Select((item, id) => new PickupState { Id = id, Kind = item.Kind, Available = true, Position = item.Position }).ToArray();

        internal static IEnumerable<ZombieSpawnPoint> ZombieSpawns(LevelPlan plan)
        {
            byte group = 0;
            foreach (LevelPlan.Alcove alcove in plan.Alcoves)
            {
                group++;
                Vector3 right = Vector3.Cross(Vector3.up, alcove.Inward);
                foreach (float depth in new[] { 9.3f, 11.2f })
                foreach (float side in new[] { -1f, 1f })
                    yield return new ZombieSpawnPoint { Position = alcove.Mouth + alcove.Inward * depth + right * side, Group = group };
            }
            foreach ((Vector3 first, Vector3 second) in plan.HouseSpawns)
            {
                group++;
                yield return new ZombieSpawnPoint { Position = first, Group = group };
                yield return new ZombieSpawnPoint { Position = second, Group = group };
            }
        }

        private static void BuildGates(Transform parent, LevelDefinition level)
        {
            var prefab = BuildPaths.Load<GameObject>(PrefabBuilder.Gate);
            level.GatePanels = new Transform[level.Gates.Length];
            level.GateBlockers = new Collider[level.Gates.Length];
            for (int i = 0; i < level.Gates.Length; i++)
            {
                GateDef gate = level.Gates[i];
                var panel = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                panel.name = "Gate " + (i + 1);
                panel.transform.position = gate.Center;
                panel.transform.localScale = new Vector3(gate.Size.x / PrefabBuilder.GateSize.x, gate.Size.y / PrefabBuilder.GateSize.y, 1f);
                level.GatePanels[i] = panel.transform;

                var blocker = new GameObject("Gate " + (i + 1) + " Blocker") { layer = GameLayers.GateBlocker }.AddComponent<BoxCollider>();
                blocker.transform.SetParent(parent, false);
                blocker.transform.position = gate.Center;
                blocker.size = new Vector3(gate.Size.x, gate.Size.y, 1f);
                level.GateBlockers[i] = blocker;

                GateGround(parent, "Gate " + (i + 1) + " Area", gate, i);
            }
        }

        /// <summary>The ground under a gate gets an area of its own, which is closed to paths while the gate is shut.</summary>
        internal static void GateGround(Transform parent, string name, GateDef gate, int index)
        {
            var area = new GameObject(name) { layer = GameLayers.World }.AddComponent<NavMeshModifierVolume>();
            area.transform.SetParent(parent, false);
            area.transform.position = gate.Center;
            area.center = Vector3.zero;
            area.size = new Vector3(gate.Size.x + 0.4f, gate.Size.y + 1f, 1f);
            area.area = GateArea(index);
        }

        private static void BuildObjects(Transform parent, LevelDefinition level, MatchRunner runner, LevelPlan plan)
        {
            var pickups = new UnityEngine.Object[level.Pickups.Length];
            for (int i = 0; i < pickups.Length; i++)
            {
                string path = level.Pickups[i].Kind == PickupKind.Medkit ? PrefabBuilder.Medkit : PrefabBuilder.AmmoBox;
                var pickup = (GameObject)PrefabUtility.InstantiatePrefab(BuildPaths.Load<GameObject>(path), parent);
                pickup.name = level.Pickups[i].Kind + " " + i;
                // Nobody puts two boxes down at the same angle.
                pickup.transform.SetPositionAndRotation(level.Pickups[i].Position, Quaternion.Euler(0f, i * 137 % 60 - 30, 0f));
                pickups[i] = pickup;
            }

            // What a hand reaches for; the art takes the place of these boxes.
            foreach ((string name, Vector3 back, float yaw) in plan.Switches)
            {
                Vector3 front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Decoration(parent, name, back + front * 0.2f, Vector3.one * 0.4f, "M_Interactable");
            }
            var closed = plan.Switches.Select((s, i) => (UnityEngine.Object)Decoration(parent, "Lamp Closed " + (i + 1), s.Back + Vector3.up * 0.4f, Vector3.one * 0.14f, "M_LampClosed")).ToArray();
            var open = plan.Switches.Select((s, i) => (UnityEngine.Object)Decoration(parent, "Lamp Open " + (i + 1), s.Back + Vector3.up * 0.4f, Vector3.one * 0.14f, "M_LampOpen")).ToArray();
            var view = parent.gameObject.AddComponent<LevelObjectsView>();
            BuildPaths.Assign(view, "_runner", runner);
            BuildPaths.Assign(view, "_pickups", pickups);
            BuildPaths.Assign(view, "_closedLamps", closed);
            BuildPaths.Assign(view, "_openLamps", open);
            if (level.RadioPosition == Vector3.zero) return;

            Decoration(parent, "Radio", level.RadioPosition + Vector3.down * 0.05f, new Vector3(0.3f, 0.3f, 0.5f), "M_Interactable");
            float radius = BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig().Rescue.rescueZoneRadius;
            GameObject zone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(zone.GetComponent<Collider>());
            zone.name = "Rescue Zone";
            zone.transform.SetParent(parent, false);
            zone.transform.position = level.RescueZoneCenter + Vector3.up * 0.01f;
            zone.transform.localScale = new Vector3(radius * 2f, 0.01f, radius * 2f);
            zone.GetComponent<MeshRenderer>().sharedMaterial = ArtBuilder.Material("M_Zone");

            BuildPaths.Assign(view, "_rescueZone", zone);
        }

        private static GameObject Decoration(Transform parent, string name, Vector3 center, Vector3 size, string material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            box.name = name;
            box.layer = GameLayers.Interactable;
            box.transform.SetParent(parent, false);
            box.transform.position = center;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = ArtBuilder.Material(material);
            return box;
        }

        private static void BuildPlayer(MatchRunner runner)
        {
            Camera camera = SceneKit.MainCamera();
            var feel = BuildPaths.Load<GameFeelConfigAsset>(ConfigBuilder.FeelAsset);
            var eyes = camera.gameObject.AddComponent<FirstPersonCamera>();
            BuildPaths.Assign(eyes, "_runner", runner);
            BuildPaths.Assign(eyes, "_camera", camera);
            BuildPaths.Assign(eyes, "_feelAsset", feel);

            var hands = new GameObject("View Model") { layer = GameLayers.ViewModel };
            hands.transform.SetParent(camera.transform, false);
            var viewModel = hands.AddComponent<WeaponViewModel>();
            BuildPaths.Assign(viewModel, "_runner", runner);
            BuildPaths.Assign(viewModel, "_feelAsset", feel);
            BuildPaths.Assign(viewModel, "_models", PrefabBuilder.ViewModels
                .Select(path => PrefabUtility.InstantiatePrefab(BuildPaths.Load<GameObject>(path), hands.transform)).ToArray());

            BuildPaths.Assign(viewModel, "_loot", BuildPaths.Load<LootArtAsset>(LootArtBuilder.Asset));

            SceneKit.Zombies(runner, camera);
            CombatVfx vfx = SceneKit.Vfx(runner);
            BuildPaths.Assign(vfx, "_viewModel", viewModel);
            CombatHud hud = SceneKit.Hud(runner, camera);

            var session = new GameObject("Session").AddComponent<MatchSession>();
            BuildPaths.Assign(session, "_runner", runner);
            BuildPaths.Assign(session, "_actions", BuildPaths.Load<InputActionAsset>(InputActions));
            BuildPaths.Assign(session, "_camera", eyes);
            BuildPaths.Assign(session, "_viewModel", viewModel);
            BuildPaths.Assign(session, "_vfx", vfx);
            BuildPaths.Assign(session, "_hud", hud);
            BuildPaths.Assign(session, "_feelAsset", feel);
            BuildPaths.Assign(session, "_shellPrefab", BuildPaths.Load<GameObject>(MenuSceneBuilder.Shell).GetComponent<GameShell>());
        }

        /// <summary>Throws when the level cannot be finished as designed.</summary>
        private static void Validate(LevelDefinition level)
        {
            MatchConfig config = BuildPaths.Load<MatchConfigAsset>(ConfigBuilder.MatchAsset).CreateMatchConfig();
            Require(level.Pickups.Count(p => p.Kind == PickupKind.Medkit) == config.Rescue.mapMedkits, "The number of medkits differs from mapMedkits.");
            Require(level.Pickups.Count(p => p.Kind == PickupKind.AmmoBox) == config.Rescue.mapAmmoBoxes, "The number of ammo boxes differs from mapAmmoBoxes.");

            foreach (SpawnPose spawn in level.SurvivorSpawns) SceneKit.RequireOnNavMesh("Survivor spawn", spawn.Position);
            foreach (ZombieSpawnPoint spawn in level.ZombieSpawns) SceneKit.RequireOnNavMesh("Zombie spawn", spawn.Position);
            foreach (RouteNode node in level.Route) SceneKit.RequireOnNavMesh("Route node", node.Position);
            foreach (SpawnPose point in level.HoldoutPoints) SceneKit.RequireOnNavMesh("Holdout point", point.Position);
            foreach (Vector3 anchor in level.RegionAnchors) SceneKit.RequireOnNavMesh("Region anchor", anchor);
            SceneKit.RequireOnNavMesh("Rescue zone", level.RescueZoneCenter);

            Vector3 start = level.SurvivorSpawns[0].Position;
            int gate1 = 1 << GateArea(0), gate2 = 1 << GateArea(1), all = NavMesh.AllAreas;
            Vector3 beyond1 = level.RegionAnchors[1], beyond2 = level.RegionAnchors[2];
            Require(!HasPath(start, beyond1, all & ~gate1), "Gate 1 can be walked around.");
            Require(!HasPath(start, beyond2, all & ~gate2), "Gate 2 can be walked around.");
            Require(HasPath(start, beyond1, all & ~gate2), "The market cannot be reached through gate 1.");
            foreach (RouteNode node in level.Route) Require(HasPath(start, node.Position, all), "No path to the route node at " + node.Position);
            Require(HasPath(start, level.RescueZoneCenter, all), "No path to the rescue zone.");
            foreach (ZombieSpawnPoint spawn in level.ZombieSpawns) Require(HasPath(spawn.Position, start, all), "No path from the zombie spawn at " + spawn.Position);
            foreach (PickupState pickup in level.Pickups)
            {
                var ground = new Vector3(pickup.Position.x, 0f, pickup.Position.z);
                Require(NavMesh.SamplePosition(ground, out NavMeshHit near, 1.2f, all) && HasPath(start, near.position, all), "Cannot reach the pickup at " + ground);
            }
        }

        internal static bool HasPath(Vector3 from, Vector3 to, int mask)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(from, out NavMeshHit a, 0.5f, mask) && NavMesh.SamplePosition(to, out NavMeshHit b, 0.5f, mask) &&
                   NavMesh.CalculatePath(a.position, b.position, mask, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Level_M1: " + message);
        }

        internal static int GateArea(int gate) => ProjectSetup.Gate1Area + gate;
        internal static float YawOf(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        private static RouteNode Node(float x, float z, InteractKind interact = InteractKind.None, int target = 0) =>
            new RouteNode { Position = new Vector3(x, 0f, z), Interact = interact, TargetId = target };

        /// <summary>Finds or creates, so several builders can add to the same zone.</summary>
        internal static Transform Child(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }
    }
}
