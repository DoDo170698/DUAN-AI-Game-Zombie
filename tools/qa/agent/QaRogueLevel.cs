#if QA_ROGUE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;

namespace GameZombie.Qa
{
    /// <summary>What a seed changes in the level, and how the special zombies look and sound (docs/team/roguelite-run, slice 1).</summary>
    public sealed partial class QaAgent
    {
        private const float WayCell = 0.4f;

        // RT-10 -----------------------------------------------------------------------------------------------------------

        private IEnumerator Layouts()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            LevelData level = View.Level;
            MatchConfig config = View.Config;
            Vector3[] spots = level.Pickups.Select(p => p.Position).ToArray();
            int[] region = spots.Select(p => MatchLayout.RegionOf(level, p)).ToArray(), used = new int[spots.Length], dolls = new int[level.MannequinSpots.Count], groups = new int[Mathf.Max(1, level.ObstacleGroups)];
            var seedOf = new Dictionary<int, ulong>();
            var wrong = new List<string>();
            var plans = new Dictionary<string, int>();
            for (ulong seed = 1; seed <= 200; seed++)
            {
                MatchLayout layout = MatchLayout.Choose(seed, level, config);
                SpecialPlan plan = SpecialPlan.Choose(seed, config);
                foreach ((PickupKind kind, int wanted) in new[] { (PickupKind.Medkit, 6), (PickupKind.AmmoBox, 10), (PickupKind.AmmoHalf, 0) })
                {
                    List<int> here = Enumerable.Range(0, spots.Length).Where(i => layout.PickupActive[i] && level.Pickups[i].Kind == kind).ToList();
                    if (here.Count != wanted) wrong.Add("seed " + seed + ": " + here.Count + " " + kind);
                    for (int area = 0; area <= level.Gates.Count && wanted > 0; area++)
                        if (here.All(i => region[i] != area) && Enumerable.Range(0, spots.Length).Any(i => level.Pickups[i].Kind == kind && region[i] == area)) wrong.Add("seed " + seed + ": no " + kind + " in area " + area);
                    foreach (int i in here) used[i]++;
                }
                if (layout.ObstacleGroup < 0 || layout.ObstacleGroup >= level.ObstacleGroups) wrong.Add("seed " + seed + ": obstacles " + layout.ObstacleGroup);
                else
                {
                    groups[layout.ObstacleGroup]++;
                    if (!seedOf.ContainsKey(layout.ObstacleGroup)) seedOf[layout.ObstacleGroup] = seed;
                }
                if (layout.LiveMannequins.Distinct().Count() != layout.LiveMannequins.Length || layout.LiveMannequins.Length != plan.Mannequins) wrong.Add("seed " + seed + ": mannequins " + string.Join(" ", layout.LiveMannequins));
                foreach (byte doll in layout.LiveMannequins) dolls[doll]++;
                if (plan.Helmets + plan.Speakers + plan.Mannequins > 8) wrong.Add("seed " + seed + ": more than eight special zombies");
                string night = plan.Helmets + "/" + plan.Speakers + "/" + plan.Mannequins;
                plans[night] = plans.TryGetValue(night, out int times) ? times + 1 : 1;
            }
            Check("RT-10", "200 seeds: 6 medkits and 10 boxes, one of each in every area, as many mannequins as planned, at most eight special zombies", wrong.Count == 0, wrong.Take(12).ToList());
            var idle = Enumerable.Range(0, spots.Length).Where(i => used[i] == 0 && level.Pickups[i].Kind != PickupKind.AmmoHalf).ToList();
            Check("RT-10", "200 seeds use every place for an item, every spot for a mannequin and all three sets of obstacles", idle.Count == 0 && dolls.All(n => n > 0) && groups.Length == 3 && groups.All(n => n > 30),
                new Map { ["places never used"] = idle, ["mannequins"] = dolls, ["obstacles"] = groups, ["nights (helmets/speakers/mannequins)"] = string.Join(", ", plans.Select(p => p.Key + ": " + p.Value)) });

            var ways = new Map();
            _here["ways"] = ways;
            foreach (KeyValuePair<int, ulong> pair in seedOf.OrderBy(p => p.Key)) yield return Way(pair.Key, pair.Value, ways);
        }

        /// <summary>One set of obstacles: it is there alone, and the way, the items, the lockers and the mannequins can be reached.</summary>
        private IEnumerator Way(int group, ulong seed, Map ways)
        {
            string name = "obstacles " + (group + 1);
            yield return Adopt(seed, quietBots: true, noZombies: true);
            LevelDefinition definition = FindAnyObjectByType<LevelDefinition>();
            var on = Enumerable.Range(0, definition.ObstacleGroups.Length).Where(i => definition.ObstacleGroups[i].activeInHierarchy).ToList();
            NavMeshObstacle[] parts = definition.ObstacleGroups[group].GetComponentsInChildren<NavMeshObstacle>();
            var uncut = parts.Where(p => NavMesh.SamplePosition(p.transform.TransformPoint(p.center + Vector3.down * (p.size.y * 0.5f)), out _, 0.2f, NavMesh.AllAreas)).Select(p => p.name).ToList();
            Check("RT-10", name + ": only this set stands in the level and each of its parts has cut the NavMesh", on.Count == 1 && on[0] == group && parts.Length > 0 && uncut.Count == 0,
                new Map { ["on"] = on, ["parts"] = parts.Length, ["not cut"] = uncut, ["seed"] = seed });

            for (int gate = 0; gate < View.GateCount; gate++) OpenAtOnce(gate);
            yield return Frames(5);
            LevelData level = View.Level;
            Vector3 start = level.SurvivorSpawns[0].Position;
            var marks = new List<(string Name, Vector3 At)> { ("start", start) };
            for (int gate = 0; gate < level.Gates.Count; gate++) marks.Add(("gate " + (gate + 1), level.Gates[gate].SwitchPosition));
            marks.Add(("radio", level.RadioPosition));
            marks.Add(("bus", level.RescueZoneCenter));

            var far = new List<string>();
            void Reach(string what, Vector3 at, float range)
            {
                if (!StandBeside(at, range, out Vector3 spot) || !HasPath(start, spot, out _)) far.Add(what + " at " + at.ToString("F1"));
            }
            for (int i = 0; i < View.PickupCount; i++) if (View.Pickup(i).Available) Reach(View.Pickup(i).Kind + " " + i, View.Pickup(i).Position, 1.2f);
            foreach (CabinetDef cabinet in level.Cabinets) Reach("locker " + cabinet.Id, cabinet.Position, 1.2f);
            // One that lives stands on the ground everybody walks on; the others are dolls that have cut their place out of it.
            for (int i = 0; i < level.MannequinSpots.Count; i++)
            {
                Vector3 at = level.MannequinSpots[i].Position;
                if (!Sim.Context.Layout.LiveMannequins.Contains((byte)i)) Reach("doll " + i, at, 1.2f);
                else if (!NavMesh.SamplePosition(at, out NavMeshHit hit, 0.5f, GateMask()) || !HasPath(start, hit.position, out _)) far.Add("living mannequin " + i + " at " + at.ToString("F1"));
            }
            Check("RT-10", name + ": every item, locker and mannequin can be reached on foot", far.Count == 0, far);

            // The narrowest place of the widest way.
            float metres = 0f, narrow = float.MaxValue;
            var widths = new Map();
            var pinches = new List<(float Width, Vector3 At)>();
            float[,] room = null;
            Vector3 corner = default;
            yield return Clearance((map, at) => { room = map; corner = at; });
            for (int i = 1; i < marks.Count; i++)
            {
                bool there = HasPath(marks[i - 1].At, marks[i].At, out float length);
                metres += length;
                float width = Widest(room, corner, marks[i - 1].At, marks[i].At, out Vector3 pinch);
                // The NavMesh is made of small blocks and keeps a little more away from every edge than a shoulder does: at the narrowest
                // place the walls themselves are measured.
                float gap = there ? Gap(pinch) : 0f;
                pinches.Add((gap, pinch));
                narrow = Mathf.Min(narrow, Mathf.Max(there ? width : 0f, gap));
                widths[marks[i - 1].Name + " to " + marks[i].Name] = new Map { ["metres"] = length, ["width on the NavMesh"] = width, ["at"] = pinch, ["from wall to wall"] = gap };
            }
            ways[name] = new Map { ["metres"] = metres, ["length and width of each part"] = widths };
            Check("RT-10", name + ": from the start to the bus there is a way that is nowhere narrower than 1.6 m", narrow >= 1.55f, ways[name]);

            if (_shots == null) yield break;
            TakeTheCamera();
            (float Width, Vector3 At) tightest = pinches.OrderBy(p => p.Width).First();
            if (SeeFrom(tightest.At + Vector3.up * 0.6f, 5f, out Vector3 before))
            {
                LookFrom(before, tightest.At + Vector3.up * 0.3f);
                yield return Shot("obstacles-" + (group + 1) + "-narrowest", 0.3f);
            }
            foreach (NavMeshObstacle part in parts.GroupBy(p => Mathf.RoundToInt(p.transform.position.z / 12f)).Select(g => g.First()).Take(5))
            {
                Vector3 middle = part.transform.TransformPoint(part.center);
                if (!SeeFrom(middle + Vector3.up * 0.6f, 6f, out Vector3 eye)) continue;
                LookFrom(eye, middle);
                yield return Shot("obstacles-" + (group + 1) + "-" + part.name.Replace(' ', '_') + "-z" + Mathf.RoundToInt(middle.z), 0.3f);
            }
            GiveTheCameraBack();
        }

        /// <summary>Free width around every cell of the level, 0 where nobody can walk.</summary>
        private IEnumerator Clearance(Action<float[,], Vector3> result)
        {
            NavMeshTriangulation mesh = NavMesh.CalculateTriangulation();
            var bounds = new Bounds(mesh.vertices[0], Vector3.zero);
            foreach (Vector3 vertex in mesh.vertices) bounds.Encapsulate(vertex);
            int wide = Mathf.CeilToInt(bounds.size.x / WayCell) + 1, deep = Mathf.CeilToInt(bounds.size.z / WayCell) + 1, mask = GateMask();
            float radius = NavMesh.GetSettingsByIndex(0).agentRadius;
            var map = new float[wide, deep];
            Vector3 corner = bounds.min;
            for (int x = 0; x < wide; x++)
            {
                for (int z = 0; z < deep; z++)
                {
                    var at = new Vector3(corner.x + x * WayCell, 0f, corner.z + z * WayCell);
                    if (!NavMesh.SamplePosition(at, out NavMeshHit on, 0.3f, mask) || Flat(on.position, at) > 0.05f || !NavMesh.FindClosestEdge(on.position, out NavMeshHit edge, mask)) continue;
                    map[x, z] = 2f * (edge.distance + radius);
                }
                if (x % 12 == 0) yield return null;
            }
            result(map, corner);
        }

        /// <summary>The way whose narrowest place is as wide as possible (a search that always goes on where there is most room).</summary>
        private static float Widest(float[,] room, Vector3 corner, Vector3 from, Vector3 to, out Vector3 pinch)
        {
            pinch = from;
            (int, int) Cell(Vector3 at)
            {
                (int, int) best = (0, 0);
                float nearest = float.MaxValue;
                for (int x = 0; x < room.GetLength(0); x++)
                    for (int z = 0; z < room.GetLength(1); z++)
                    {
                        // Where somebody has room to stand, no farther than a hand reaches.
                        float distance = new Vector2(corner.x + x * WayCell - at.x, corner.z + z * WayCell - at.z).magnitude;
                        if (room[x, z] <= 0f || distance > 2.5f) continue;
                        distance -= Mathf.Min(room[x, z], 1.7f);
                        if (distance >= nearest) continue;
                        nearest = distance;
                        best = (x, z);
                    }
                return best;
            }
            (int, int) goal = Cell(to), start = Cell(from);
            var widest = new Dictionary<(int, int), float> { [start] = room[start.Item1, start.Item2] };
            var tightest = new Dictionary<(int, int), (int, int)> { [start] = start };
            var open = new SortedSet<(float, int, int)> { (-widest[start], start.Item1, start.Item2) };
            while (open.Count > 0)
            {
                (float width, int x, int z) = open.Min;
                open.Remove(open.Min);
                if ((x, z) == goal)
                {
                    (int px, int pz) = tightest[goal];
                    pinch = new Vector3(corner.x + px * WayCell, 0f, corner.z + pz * WayCell);
                    return -width;
                }
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int nx = x + dx, nz = z + dz;
                        if (nx < 0 || nz < 0 || nx >= room.GetLength(0) || nz >= room.GetLength(1) || room[nx, nz] <= 0f) continue;
                        float next = Mathf.Min(-width, room[nx, nz]);
                        if (widest.TryGetValue((nx, nz), out float known) && known >= next) continue;
                        if (known > 0f) open.Remove((-known, nx, nz));
                        widest[(nx, nz)] = next;
                        tightest[(nx, nz)] = room[nx, nz] < -width ? (nx, nz) : tightest[(x, z)];
                        open.Add((-next, nx, nz));
                    }
            }
            return 0f;
        }

        /// <summary>From one side to the other through a place, in the direction in which that is shortest. Whatever stops a knee, a hip or a shoulder counts.</summary>
        private static float Gap(Vector3 at)
        {
            float Free(float yaw)
            {
                float least = 6f;
                foreach (float height in new[] { 0.3f, 0.6f, 0.9f, 1.3f })
                    if (Physics.Raycast(at + Vector3.up * height, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, out RaycastHit hit, least, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) least = hit.distance;
                return least;
            }
            float narrowest = float.MaxValue;
            for (float yaw = 0f; yaw < 180f; yaw += 3f) narrowest = Mathf.Min(narrowest, Free(yaw) + Free(yaw + 180f));
            return narrowest;
        }

        // How they look -----------------------------------------------------------------------------------------------------

        private void TakeTheCamera()
        {
            HideHud();
            _lens = Session.Eyes.transform;
            Session.Eyes.enabled = false;
            _lens.GetComponent<Camera>().fieldOfView = 55f;
            foreach (WeaponViewModel gun in FindObjectsByType<WeaponViewModel>()) foreach (Renderer part in gun.GetComponentsInChildren<Renderer>()) part.enabled = false;
        }

        private void GiveTheCameraBack()
        {
            Session.Eyes.enabled = true;
            Session.Hud.Root.style.opacity = 1f;
            foreach (WeaponViewModel gun in FindObjectsByType<WeaponViewModel>()) foreach (Renderer part in gun.GetComponentsInChildren<Renderer>()) part.enabled = true;
        }

        private ZombieHandle NewSpecial(SpecialKind kind, Vector3 at, float yaw, Vector3? clue = null)
        {
            var request = new SpawnRequest { Kind = clue.HasValue ? SpawnKind.Group : SpawnKind.Initial, Position = at, Yaw = yaw, ChaseSpeed = 1f, Variant = 1, HasClue = clue.HasValue, Clue = clue ?? Vector3.zero, Special = kind };
            if (Sim.Context.Horde.TrySpawn(request, out ZombieHandle handle)) _mine.Add((handle.Slot, handle.Generation));
            return handle;
        }

        private SpecialState SpecialOf(ZombieHandle zombie)
        {
            int index = View.Specials.IndexOf(zombie.Slot);
            return index < 0 ? default : View.Specials.Get(index);
        }

        /// <summary>Alone at arm's length, then among ordinary ones where a player first has to tell them apart.</summary>
        private IEnumerator NearAndFar(IEnumerable<SpecialKind> looks, float most)
        {
            Vector3 eye = Ahead(0f) + Vector3.up * 1.6f;
            foreach (SpecialKind kind in looks)
            {
                foreach (float distance in new[] { 2.2f, 8f, Mathf.Min(25f, most - 0.5f) })
                {
                    NoZombies();
                    ZombieHandle zombie = NewSpecial(kind, Ahead(distance), _roomYaw + 180f);
                    // Ordinary ones beside it: is it different enough?
                    if (distance > 3f) for (int i = 0; i < 4; i++) NewZombie(Ahead(distance + (i % 2) * 0.8f, (i < 2 ? -1.2f : 1.2f) * (1 + i % 2)), _roomYaw + 180f, i);
                    yield return Seconds(0.4f);
                    LookFrom(eye, Ahead(distance) + Vector3.up * 1.05f);
                    yield return Shot("look-" + kind + "-" + Mathf.RoundToInt(distance) + "m", 0.3f);
                    if (distance > 3f) continue;
                    foreach (int angle in new[] { 90, 180 })
                    {
                        Vector3 at = Seen(zombie).Position;
                        LookFrom(at + Facing(Seen(zombie).Yaw + angle) * 2.2f + Vector3.up * 1.6f, at + Vector3.up * 1.05f);
                        yield return Shot("look-" + kind + "-side" + angle, 0.1f);
                    }
                    Vector3 face = Seen(zombie).Position + Vector3.up * 1.55f;
                    LookFrom(face + Facing(Seen(zombie).Yaw) * 0.9f, face);
                    yield return Shot("look-" + kind + "-face", 0.1f);
                }
            }
        }

        /// <summary>
        /// Every kind near and far, whole and broken, among ordinary zombies, and living mannequins on the same spot as a real one.
        /// A person judges the pictures.
        /// </summary>
        private IEnumerator SpecialLooks()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            TakeTheCamera();
            for (int id = 0; id < 6; id++) SendAway(id);
            // The longest free way of the level, for the 25 metres at which a player has to tell them apart (PF-02).
            float most = 0f;
            foreach (RouteNode node in View.Level.Route)
            {
                if (!FindRoom(node.Position, 6f, 26f, out Vector3 spot, out float yaw)) continue;
                float free = Free(spot, yaw, 26f, GateMask());
                if (free <= most) continue;
                (most, _room, _roomYaw) = (free, spot, yaw);
            }
            _here["stage"] = new Map { ["at"] = _room, ["yaw"] = _roomYaw, ["free"] = most };
            var kinds = new[] { SpecialKind.Helmet, SpecialKind.Speaker, SpecialKind.Mannequin };
#if QA_RUN
            // HT-01: the guard has to be told apart at 25 metres as well.
            SpecialKind[] looks = kinds.Concat(new[] { SpecialKind.Guard }).ToArray();
#else
            SpecialKind[] looks = kinds;
#endif
            yield return NearAndFar(looks, most);

            // Broken, running, raising an arm.
            foreach (SpecialKind kind in kinds)
            {
                NoZombies();
                Place(0, Ahead(0f), _roomYaw);
                Vector3 prey = View.Survivor(_me).Position;
                ZombieHandle zombie = NewSpecial(kind, Ahead(kind == SpecialKind.Mannequin ? 1.4f : 6f), kind == SpecialKind.Speaker ? _roomYaw : _roomYaw + 180f, kind == SpecialKind.Mannequin ? (Vector3?)null : prey);
                yield return Seconds(0.3f);
                for (float until = Now + 12f; Now < until && SpecialOf(zombie).Phase != SpecialPhase.Broken && SpecialOf(zombie).Phase != SpecialPhase.Cracked;)
                {
                    if (kind == SpecialKind.Speaker)
                        Sim.Damage.DamageZombie(zombie, new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Weapon = WeaponId.Rifle, Zone = HitZone.Part, Amount = 34, Point = Seen(zombie).Position + Vector3.up * 1.3f, Direction = Facing(_roomYaw) });
                    else if (Flat(Seen(zombie).Position, prey) < 1.7f)
                    {
                        _orders[0].Buttons = CommandButtons.Shove;
                        yield return Steps(2);
                        _orders[0].Buttons = CommandButtons.None;
                    }
                    Restore(_me);
                    Vector3 at = Seen(zombie).Position;
                    LookFrom(at + Facing(_roomYaw + 90f) * 3f + Vector3.up * 1.5f, at + Vector3.up * 1f);
                    yield return null;
                }
                for (int i = 1; i <= 4; i++)
                {
                    Restore(_me);
                    Vector3 at = Seen(zombie).Position;
                    LookFrom(at + Facing(_roomYaw + 100f) * 2.6f + Vector3.up * 1.5f, at + Vector3.up * 1f);
                    yield return Shot("broken-" + kind + "-" + i, i == 1 ? 0.05f : 0.35f);
                }
                Check("RT-06", kind + " in the real game: its counter leaves it " + (kind == SpecialKind.Mannequin ? "cracked" : "broken"),
                    SpecialOf(zombie).Phase == (kind == SpecialKind.Mannequin ? SpecialPhase.Cracked : SpecialPhase.Broken) || Count(GameplayEventType.SpecialPartBroken, 0, e => e.Param == (byte)kind) > 0, SpecialOf(zombie).Phase);
            }
            NoZombies();

            // A living mannequin must look like the ones of the shop: the same spot, once with each.
            LevelData level = View.Level;
            for (int spot = 0; spot < level.MannequinSpots.Count; spot++)
            {
                ulong? alive = null, dead = null;
                for (ulong seed = 1; seed < 400 && (alive == null || dead == null); seed++)
                {
                    bool lives = MatchLayout.Choose(seed, level, View.Config).LiveMannequins.Contains((byte)spot);
                    if (lives) alive ??= seed;
                    else dead ??= seed;
                }
                foreach ((string what, ulong? seed) in new[] { ("shop", dead), ("alive", alive) })
                {
                    if (seed == null) continue;
                    yield return Adopt(seed.Value, quietBots: true, noZombies: false);
                    Runner.Paused = false;
                    for (int id = 0; id < 6; id++) SendAway(id);
                    yield return Seconds(0.3f);
                    TakeTheCamera();
                    Vector3 feet = level.MannequinSpots[spot].Position;
                    Vector3 from = feet + Facing(level.MannequinSpots[spot].Yaw) * 2.6f + Vector3.up * 1.6f;
                    if (Physics.Linecast(from, feet + Vector3.up * 1.2f, GameLayers.WorldMask) && SeeFrom(feet + Vector3.up * 1.2f, 2.6f, out Vector3 other)) from = other;
                    LookFrom(from, feet + Vector3.up * 1f);
                    yield return Shot("doll-" + spot + "-" + what, 0.4f);
                }
            }
            GiveTheCameraBack();
        }

        // How they sound ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// The warning of each kind before it is seen, measured at the ear of the player against the ambience, and silence where the
        /// design wants silence. Distances from .tmp/handoff/special-audio.md. Nobody listens: only a person can say whether it is told apart.
        /// </summary>
        private IEnumerator SpecialSounds()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            for (int id = 1; id < 6; id++) SendAway(id);
            float most = 0f;
            Vector3 room = default;
            float yaw = 0f;
            foreach (RouteNode node in View.Level.Route)
            {
                if (!FindRoom(node.Position, 6f, 22f, out Vector3 spot, out float way)) continue;
                float free = Free(spot, way, 22f, GateMask());
                if (free <= most) continue;
                (most, room, yaw) = (free, spot, way);
            }
            Vector3 At(float distance) => NavMesh.SamplePosition(room + Facing(yaw) * distance, out NavMeshHit on, 1.5f, NavMesh.AllAreas) ? on.position : room + Facing(yaw) * distance;
            Put(_me, room);
            // With the back to it: heard, not seen.
            yield return Face(yaw + 180f);
            Listen("specials");
            var map = new Map();
            _here["dB"] = map;
            float floor = 0f;
            yield return Seconds(2f);
            yield return Hear(map, "ambience", 5f, null, h => floor = h.Mean);
            _here["free way"] = most;

            float seconds = 3f;
            foreach ((SpecialKind kind, float distance) in new[] { (SpecialKind.Helmet, 15f), (SpecialKind.Helmet, 30f), (SpecialKind.Speaker, 15f), (SpecialKind.Speaker, 40f) })
            {
                NoZombies();
                // Straight down the street as far as it goes; the rest is made up by a place farther off.
                if (!FarSpot(room, distance, out Vector3 where)) continue;
                NewSpecial(kind, where, yaw);
                yield return Seconds(0.6f);
                List<string> clips = Playing(kind == SpecialKind.Helmet ? "Helmet_Breath" : "KeoKeo_Music");
                Ear.Heard heard = default;
                yield return Hear(map, kind + " at " + Mathf.RoundToInt(Flat(where, room)) + " m", seconds, null, h => heard = h);
                Check("sound", kind + " " + Mathf.RoundToInt(Flat(where, room)) + " m behind the player is heard above the ambience", clips.Count > 0 && heard.Mean > floor + 1f, new Map { ["dB"] = heard.Mean, ["ambience"] = floor, ["clips"] = clips });
            }

            // Asleep and watched it makes no sound at all; on the move it clatters; the raised arm can be heard behind one's back.
            NoZombies();
            ZombieHandle doll = NewSpecial(SpecialKind.Mannequin, At(7f), yaw + 180f);
            yield return Seconds(1f);
            Check("sound", "a sleeping mannequin is silent", Playing("Mannequin").Count == 0, Playing("Mannequin"));
            int from = _events.Count;
            float woke = -1f, step = -1f, windup = -1f;
            Runner.SpeedMultiplier = 4f;
            // The director wakes one only in a build-up, with somebody near who does not look.
            yield return Try(() => { Restore(_me); return SpecialOf(doll).Revealed; }, 60f, (ok, s) => woke = ok ? s : -1f);
            Runner.SpeedMultiplier = 1f;
            yield return Try(() => Playing("Mannequin_Step").Count > 0, 3f, (ok, s) => step = ok ? s : -1f);
            yield return Try(() => { Restore(_me); return Count(GameplayEventType.SpecialWindup, from) > 0; }, 8f, (ok, s) => windup = ok ? s : -1f);
            float told = -1f;
            Ear.Heard blow = default;
            StartCoroutine(Hear(map, "mannequin raising its arm behind the player", 0.5f, null, h => blow = h));
            yield return Try(() => Playing("Mannequin_Windup").Count > 0, 0.3f, (ok, s) => told = ok ? s : -1f);
            yield return Seconds(0.4f);
            Check("sound", "a mannequin clatters while it runs, and its raised arm is heard at once by the one it aims at", woke >= 0f && step >= 0f && windup >= 0f && told >= 0f && told < 0.1f && blow.Loudest > floor + 6f,
                new Map { ["woke after"] = woke, ["first step after"] = step, ["windup after"] = windup, ["heard after"] = told, ["dB"] = blow.Loudest, ["ambience"] = floor });
            Restore(_me);
            yield return FacePoint(Seen(doll).Position + Vector3.up * 1.2f);
            yield return Seconds(1.2f);
            Check("sound", "watched, it is silent again", Playing("Mannequin").Count == 0, Playing("Mannequin"));
            NoZombies();

            // Whistle and cards.
            foreach ((string name, string clip, Action act) in new (string, string, Action)[]
            {
                ("whistle", "Whistle", () => StartCoroutine(Tap(UnityEngine.InputSystem.Key.T))),
                ("card taken", "UI_CardPick", () => StartCoroutine(TabAndOne()))
            })
            {
                Ear.Heard heard = default;
                bool played = false;
                Restore(_me);
                StartCoroutine(Hear(map, name, 0.8f, act, h => heard = h));
                yield return Try(() => played |= Playing(clip).Count > 0, 0.7f, (ok, s) => played = ok);
                yield return Seconds(0.4f);
                Check("sound", name + " can be heard", played && heard.Loudest > floor + 3f, new Map { ["dB"] = heard.Loudest, ["ambience"] = floor, ["played"] = played });
                yield return Seconds(0.6f);
            }
        }

        /// <summary>The first card of the turn that every match begins with.</summary>
        private IEnumerator TabAndOne()
        {
            yield return Tap(UnityEngine.InputSystem.Key.Tab, 0.06f);
            yield return Seconds(0.1f);
            yield return Tap(UnityEngine.InputSystem.Key.Digit1);
        }

        private bool FarSpot(Vector3 from, float distance, out Vector3 where)
        {
            for (int step = 0; step < 72; step++)
            {
                Vector3 wanted = from + Quaternion.Euler(0f, step * 5f, 0f) * Vector3.forward * distance;
                if (NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1f, NavMesh.AllAreas) && Mathf.Abs(Flat(hit.position, from) - distance) < 1.5f)
                {
                    where = hit.position;
                    return true;
                }
            }
            where = from;
            return false;
        }

        /// <summary>Clips that sound now and have this in their name.</summary>
        private static List<string> Playing(string part) =>
            FindObjectsByType<AudioSource>().Where(s => s.isPlaying && !s.mute && s.clip != null && s.volume > 0.01f && s.clip.name.Contains(part)).Select(s => s.clip.name).ToList();
    }
}
#endif
