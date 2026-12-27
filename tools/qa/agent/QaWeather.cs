#if QA_NEXT
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GameZombie.Qa
{
    /// <summary>
    /// Build 5.1, two things a player meets on the way: a road on which it rains, and guns that lie about. Numbers where there are
    /// some; how rain and blade look and sound is for a person to judge from the pictures.
    /// </summary>
    public sealed partial class QaAgent
    {
        private static readonly FieldInfo NextLightning = typeof(RainView).GetField("_nextFlash", BindingFlags.Instance | BindingFlags.NonPublic);

        private RainView Sky => FindAnyObjectByType<CombatVfx>()?.Rain;
        private static Vector4 WetWorld => Shader.GetGlobalVector("_GzWeather");

        // Rain ---------------------------------------------------------------------------------------------------------------------------

        private IEnumerator RainOnTheWay()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            RunConfig rules = Shell.Config.Run;
            // Half of the choices into stages 2 and 3 have it on one of the two roads, and no other stage ever.
            int choices = 0, rainy = 0, elsewhere = 0, both = 0;
            for (ulong seed = 1; seed <= 2000; seed++)
                for (int stage = 0; stage < Stages; stage++)
                {
                    bool a = RunPlanner.Stage(seed, stage, 0, rules).Mark == RouteMark.Rain, b = stage > 0 && RunPlanner.Stage(seed, stage, (byte)(1 << (stage - 1)), rules).Mark == RouteMark.Rain;
                    if (stage != 1 && stage != 2)
                    {
                        if (a || b) elsewhere++;
                        continue;
                    }
                    choices++;
                    if (a || b) rainy++;
                    if (a && b) both++;
                }
            Check("rain", "2,000 runs: rain on one road of about every second choice into stages 2 and 3, never on both, never elsewhere",
                Mathf.Abs(rainy / (float)choices - rules.rainChance) < 0.03f && elsewhere == 0 && both == 0, new Map { ["choices"] = choices, ["with rain"] = rainy, ["on both roads"] = both, ["in other stages"] = elsewhere });

            // The way a player gets there: the first safe room has the board, the map shows the road, and then it begins.
            ulong first = 1;
            while (RunPlanner.Stage(first, 1, 0, rules).Mark != RouteMark.Rain) first++;
            MatchSession old = Session;
            Shell.Choose();
            Shell.Run.BeginAt(first, 1, WeaponId.Rifle, RunVariant.Usual);
            Shell.LoadStage(Shell.Run.Stage);
            yield return Arrive(old, 0);
            Check("rain", "the first stage is dry", View.Rain == 0f && Sky == null && WetWorld == Vector4.zero, WetWorld);
            // A gun from the ground goes along into the next stage like the own one.
            WeaponConfig smg = View.Config.Weapons[(int)WeaponId.Smg];
            Sim.Context.Survivors[_me].Primary = new WeaponState { Id = WeaponId.Smg, Magazine = smg.magazineSize - 7, Reserve = 60 };
            yield return StageWithTheKeys("1 (rain ahead)", pictures: true);
            old = Session;
            yield return Arrive(old, 1);
            Check("rain", "the way into the rainy stage says so", _wayThere.Any(t => t.Contains(Plain(UiText.Mark(RouteMark.Rain)))) && Trip.Plan.Mark == RouteMark.Rain, _wayThere);
            Same("into the rain with a submachine gun,", Shell.Run.Carry);
            Check("found guns", "the gun from the ground is still in his hands in the next stage", Me.Primary.Id == WeaponId.Smg && HudSays(UiText.Weapon(WeaponId.Smg)), Me.Primary.Id + " " + Me.Primary.Magazine + "/" + Me.Primary.Reserve);
            Sim.Context.Debug.Invulnerable = true;
            _noZombies = true;
            QuietBots();

            float worst = 0f, last = -1f;
            bool falls = false;
            var rise = new List<object>();
            for (float until = Now + 12f; Now < until && View.Match.Elapsed < rules.rainFadeSeconds + 2f;)
            {
                worst = Mathf.Max(worst, Mathf.Abs(View.Rain - Mathf.SmoothStep(0f, 1f, View.Match.Elapsed / rules.rainFadeSeconds)));
                falls |= View.Rain < last - 1e-4f;
                last = View.Rain;
                if (View.Match.Elapsed >= rise.Count) rise.Add(new Vector2(View.Match.Elapsed, View.Rain));
                yield return null;
            }
            yield return Frames(2);
            Check("rain", "it begins smoothly within six seconds and stays, and the picture follows", worst < 0.01f && !falls && View.Rain >= 1f && Sky != null && Mathf.Abs(Sky.Falling - View.Rain) < 0.01f,
                new Map { ["seconds, rain"] = rise, ["worst difference"] = worst, ["picture"] = Sky?.Falling });
            Check("rain", "every noise carries 60 % as far, for zombies as for ears", Mathf.Approximately(Sim.Context.Noise.RainScale, rules.rainNoiseScale) && Mathf.Approximately(RunRules.HearingScale(View), rules.rainNoiseScale),
                Sim.Context.Noise.RainScale + " " + RunRules.HearingScale(View));
            yield return Shot("rain-begins");
            yield return Until(() => Sky.Wet >= 1f, 30f, "the street to be wet");
            yield return Shot("rain-wet", 0.5f);

            yield return RainBeds("stage 2");
            yield return Thunderstorm();
            yield return InsideWhileItRains();
            string scene = SceneManager.GetActiveScene().name;
            RunCarry carry = Shell.Run.Carry;
            yield return SeenInTheRain(scene + "-rain");
            yield return ToTheMenu();
            Check("rain", "the menu afterwards is dry", Sky == null && WetWorld == Vector4.zero, WetWorld);

            // The same stage without rain, thing for thing: the mark was laid over the plan.
            float chance = rules.rainChance;
            rules.rainChance = 0f;
            yield return PlayStage(carry, 1, quietBots: true, noZombies: true, safe: true);
            Check("rain", "the dry twin is the same scene with the same doors", SceneManager.GetActiveScene().name == scene && Trip.Plan.Mark != RouteMark.Rain && View.Rain == 0f && Sky == null && WetWorld == Vector4.zero, Trip.Plan.Mark);
            yield return SeenInTheRain(scene + "-dry");
            rules.rainChance = chance;

            // The other scenes in which it can rain.
            var seen = new HashSet<string> { scene };
            for (ulong seed = 1; seed < 300; seed++)
                foreach (int stage in new[] { 1, 2 })
                {
                    RunCarry other = RunShortcut.To(seed, stage, WeaponId.Rifle, Shell.Config, RunVariant.Usual, RouteMark.Rain);
                    if (!seen.Add(SceneOf(other))) continue;
                    yield return PlayStage(other, 1, quietBots: true, noZombies: true, safe: true);
                    string name = SceneManager.GetActiveScene().name;
                    yield return Until(() => View.Rain >= 1f && Sky != null && Sky.Wet >= 1f, 40f, "the rain in " + name);
                    yield return Shot("rain-" + name, 0.3f);
                    yield return RainBeds(name);
                    yield return SeenInTheRain(name + "-rain");
                    rules.rainChance = 0f;
                    yield return PlayStage(other, 1, quietBots: true, noZombies: true, safe: true);
                    yield return SeenInTheRain(name + "-dry");
                    rules.rainChance = chance;
                }
            _here["scenes with rain"] = seen.ToList();
        }

        /// <summary>
        /// For the first half hour of a new build: every scene in which it can rain, four looks around, judged by numbers. A street that is
        /// white or black all over cannot be played, and nothing but a picture shows that.
        /// </summary>
        private IEnumerator RainAtAGlance()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            var seen = new HashSet<string>();
            for (ulong seed = 1; seed < 300; seed++)
                foreach (int stage in new[] { 1, 2 })
                {
                    RunCarry other = RunShortcut.To(seed, stage, WeaponId.Rifle, Shell.Config, RunVariant.Usual, RouteMark.Rain);
                    if (!seen.Add(SceneOf(other))) continue;
                    yield return PlayStage(other, 1, quietBots: true, noZombies: true, safe: true);
                    string name = SceneManager.GetActiveScene().name;
                    yield return Until(() => View.Rain >= 1f && Sky != null, 40f, "the rain in " + name);
                    yield return Seconds(2f);
                    var looks = new List<object>();
                    float white = 0f, bright = 0f, dark = 255f;
                    for (int yaw = 0; yaw < 360; yaw += 90)
                    {
                        yield return Face(yaw);
                        yield return Seconds(0.4f);
                        yield return new WaitForEndOfFrame();
                        Vector3 light = WhiteBlackMean();
                        looks.Add(new Map { ["yaw"] = yaw, ["white %"] = light.x, ["black %"] = light.y, ["mean of 255"] = light.z });
                        (white, bright, dark) = (Mathf.Max(white, light.x), Mathf.Max(bright, light.z), Mathf.Min(dark, light.z));
                        yield return Shot("glance-" + name + "-" + yaw, 0f);
                    }
                    for (int id = 1; id < 6; id++) SendAway(id);
                    IReadOnlyList<RouteNode> way = View.Level.Route;
                    int street = 0;
                    for (int node = 1; node < way.Count && street < 5; node++)
                    {
                        if (!FindRoom(way[node].Position, 5f, 28f, out Vector3 spot, out float along)) continue;
                        Put(_me, spot);
                        yield return Face(along);
                        yield return Seconds(0.8f);
                        yield return new WaitForEndOfFrame();
                        Vector3 light = WhiteBlackMean();
                        looks.Add(new Map { ["street"] = street, ["at"] = spot, ["yaw"] = along, ["white %"] = light.x, ["black %"] = light.y, ["mean of 255"] = light.z });
                        (white, bright, dark) = (Mathf.Max(white, light.x), Mathf.Max(bright, light.z), Mathf.Min(dark, light.z));
                        yield return Shot("street-" + name + "-" + street++, 0f);
                    }
                    // The streets of build 5 in dry weather, 77 pictures: mean 24 to 99, at most 6 % white.
                    Check("rain", "the room and the street in the rain are neither white nor black: " + name, white < 15f && bright < 130f && bright > 12f && dark > 8f, looks);
                }
        }

        /// <summary>Of the picture on the screen now, at the end of a frame: percent nearly white, percent nearly black, mean of 0 to 255.</summary>
        private static Vector3 WhiteBlackMean()
        {
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            Color32[] pixels = picture.GetPixels32();
            Destroy(picture);
            int white = 0, black = 0, all = 0;
            double sum = 0;
            for (int i = 0; i < pixels.Length; i += 7)
            {
                float light = pixels[i].r * 0.299f + pixels[i].g * 0.587f + pixels[i].b * 0.114f;
                all++;
                sum += light;
                if (light >= 245f) white++;
                else if (light <= 10f) black++;
            }
            return new Vector3(100f * white / all, 100f * black / all, (float)(sum / all));
        }

        /// <summary>
        /// What a player sees of zombies far away, from the same place with and without rain, with flashlight and gun in his hands.
        /// tools/qa/rain.py compares the pictures: "-empty" is the street without anybody.
        /// </summary>
        private IEnumerator SeenInTheRain(string tag)
        {
            float most = 0f;
            foreach (RouteNode node in View.Level.Route)
            {
                if (!FindRoom(node.Position, 5f, 28f, out Vector3 spot, out float yaw)) continue;
                float free = Free(spot, yaw, 28f, GateMask());
                if (free <= most) continue;
                (most, _room, _roomYaw) = (free, spot, yaw);
            }
            Put(_me, _room);
            yield return Face(_roomYaw);
            for (int id = 1; id < 6; id++) SendAway(id);
            Map times = null;
            yield return FrameTimes(5f, t => times = t);
            _here["pictures " + tag] = new Map { ["from"] = _room, ["yaw"] = _roomYaw, ["free"] = most, ["frame ms"] = times };
            foreach (float distance in new[] { 8f, 15f, 25f })
            {
                if (distance > most) continue;
                NoZombies();
                yield return Seconds(0.3f);
                yield return Shot("seen-" + tag + "-" + distance + "m-empty");
                for (int i = 0; i < 4; i++) NewZombie(Ahead(distance, (i - 1.5f) * 1.1f), _roomYaw + 180f, i);
                yield return Seconds(0.4f);
                yield return Shot("seen-" + tag + "-" + distance + "m");
            }
            NoZombies();
        }

        /// <summary>
        /// For the quiet machine. What a street full of zombies costs from one place, dry and in the rain, at the two best tiers. None of
        /// the views of the performance gate ever sees rain, and the smallest machine starts in High but may be set to Ultra.
        /// The budget of the rain is 1.2 ms of a picture (rain-gfx.md).
        /// </summary>
        private IEnumerator RainSpeed()
        {
            const int hunters = 100;
            const float warm = 4f, measured = 20f;
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            RunConfig rules = Shell.Config.Run;
            RunCarry carry = RunShortcut.To(1, 1, WeaponId.Rifle, Shell.Config, RunVariant.Usual, RouteMark.Rain);
            GraphicsTier usual = Shell.Settings.Current.qualityTier;
            var means = new Dictionary<string, float>();
            var rows = new List<object>();
            foreach (bool rains in new[] { false, true })
            {
                float chance = rules.rainChance;
                if (!rains) rules.rainChance = 0f;
                yield return PlayStage(carry, 1, quietBots: false, noZombies: true, safe: true);
                rules.rainChance = chance;
                if (rains) yield return Until(() => Sky != null && Sky.Wet >= 1f, 60f, "the street to be wet");
                float most = 0f;
                foreach (RouteNode node in View.Level.Route)
                {
                    if (!FindRoom(node.Position, 5f, 28f, out Vector3 spot, out float yaw)) continue;
                    float free = Free(spot, yaw, 28f, GateMask());
                    if (free <= most) continue;
                    (most, _room, _roomYaw) = (free, spot, yaw);
                }
                Put(_me, _room);
                for (int id = 1; id < 6; id++) Put(id, _room + Quaternion.Euler(0f, _roomYaw + (id - 3) * 40f, 0f) * Vector3.forward * 2f);
                yield return Face(_roomYaw);
                foreach (GraphicsTier tier in new[] { GraphicsTier.High, GraphicsTier.Ultra })
                {
                    GraphicsTierApplier.Apply(tier);
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    var street = new List<ZombieHandle>();
                    var times = new List<float>();
                    int fewest = int.MaxValue, added = 0;
                    float began = Now, next = 0f;
                    while (Now - began < warm + measured)
                    {
                        if (Now >= next)
                        {
                            next = Now + 0.25f;
                            street.RemoveAll(z => !Alive(z));
                            if (Now - began > warm) fewest = Mathf.Min(fewest, street.Count);
                            // Whoever has been shot is replaced farther away, so the street stays as full as it was.
                            for (int i = street.Count; i < hunters; i++, added++)
                            {
                                Vector3 at = Ahead(Mathf.Lerp(9f, Mathf.Max(12f, most - 1f), added * 0.618f % 1f), ((added * 7) % 9 - 4) * 0.9f);
                                if (NavMesh.SamplePosition(at, out NavMeshHit on, 2f, GateMask())) street.Add(NewZombie(on.position, _roomYaw + 180f, added, _room));
                            }
                        }
                        yield return null;
                        if (Now - began > warm) times.Add(Time.unscaledDeltaTime * 1000f);
                    }
                    times.Sort();
                    int slow = Mathf.Max(1, times.Count / 100);
                    float mean = times.Average(), low = 1000f / times.Skip(times.Count - slow).Average();
                    string name = (rains ? "rain" : "dry") + " " + tier;
                    means[name] = mean;
                    rows.Add(new Map
                    {
                        ["street"] = name, ["fps"] = 1000f / mean, ["1 % low fps"] = low, ["ms"] = mean, ["pictures"] = times.Count, ["fewest zombies"] = fewest, ["free metres"] = most,
                        ["render scale"] = GraphicsTierApplier.RenderScale, ["size"] = Screen.width + "x" + Screen.height
                    });
                    yield return Shot("speed-" + name.Replace(' ', '-'), 0f);
                    foreach (ZombieHandle z in street) if (Alive(z)) Sim.Context.Horde.Despawn(z);
                    NoZombies();
                    Check(tier == GraphicsTier.High ? "PF rain" : "PF ultra", name + ", " + hunters + " zombies in one street: 60 pictures a second, the slowest hundredth 45", 1000f / mean >= 60f && low >= 45f, rows[rows.Count - 1]);
                }
            }
            GraphicsTierApplier.Apply(usual);
            _here["streets"] = rows;
            foreach (GraphicsTier tier in new[] { GraphicsTier.High, GraphicsTier.Ultra })
            {
                float more = means["rain " + tier] - means["dry " + tier];
                Check(tier == GraphicsTier.High ? "PF rain" : "PF ultra", tier + ": the rain costs at most 1.2 ms of a picture", more <= 1.2f, more);
            }
        }

        /// <summary>Of the machine as it is just now, busy or not: only good for comparing two of them taken one after the other.</summary>
        private static IEnumerator FrameTimes(float seconds, Action<Map> result)
        {
            var times = new List<float>();
            for (float until = Now + seconds; Now < until;)
            {
                yield return null;
                times.Add(Time.unscaledDeltaTime * 1000f);
            }
            times.Sort();
            result(new Map { ["pictures"] = times.Count, ["mean"] = times.Average(), ["99 of 100 under"] = times[(int)(times.Count * 0.99f)] });
        }

        /// <summary>Under tin, under canvas, in a house and under the sky it sounds different, and one hears it at once.</summary>
        private IEnumerator RainBeds(string tag)
        {
            var level = FindAnyObjectByType<LevelSound>();
            Check("rain sound", tag + ": the scene knows its roofs and gutters", level != null && level.Map.Covers.Length > 0 && level.Spouts.Length > 0, level == null ? "no LevelSound" : (object)new Vector2(level.Map.Covers.Length, level.Spouts.Length));
            if (level == null) yield break;
            var beds = (AudioSource[])Inside(Inside(Inside(Session, "_audio"), "_rain"), "_beds");
            var heard = new Map();
            _here["rain beds " + tag] = heard;
            foreach (Shelter kind in new[] { Shelter.Open, Shelter.Tin, Shelter.Tarp, Shelter.Inside })
            {
                if (!SpotUnder(level.Map, kind, out Vector3 spot))
                {
                    heard[kind.ToString()] = "nowhere to stand";
                    continue;
                }
                Put(_me, spot);
                float took = -1f;
                // Several places may follow one another with the same roof.
                yield return Try(() => beds[(int)kind].isPlaying && beds[(int)kind].volume > 0.05f && beds.Where((bed, i) => i != (int)kind).All(bed => !bed.isPlaying || bed.volume < 0.01f), 2.5f, (ok, s) => took = ok ? s : -1f);
                heard[kind.ToString()] = new Map { ["at"] = spot, ["after"] = took, ["volumes"] = beds.Select(b => (object)(b.isPlaying ? b.volume : 0f)).ToList(), ["eaves and gutters"] = Playing("SFX_Rain_").Count };
                Check("rain sound", tag + ", " + kind + ": within a second only the rain of that place is heard", took >= 0f && took <= 1f, heard[kind.ToString()]);
                yield return Shot("rain-under-" + tag.Replace(' ', '-') + "-" + kind, 0.2f);
            }
        }

        private static bool SpotUnder(SoundMap map, Shelter kind, out Vector3 spot)
        {
            IEnumerable<Vector2> places = kind == Shelter.Inside ? map.Areas.Where(a => a.Bed == AudioCue.InteriorDark).Select(a => a.Place.center)
                : kind == Shelter.Open ? map.Areas.Where(a => a.Bed != AudioCue.InteriorDark).SelectMany(a => Enumerable.Range(0, 25).Select(i => new Vector2(Mathf.Lerp(a.Place.xMin, a.Place.xMax, 0.1f + i % 5 * 0.2f), Mathf.Lerp(a.Place.yMin, a.Place.yMax, 0.1f + i / 5 * 0.2f))))
                : map.Covers.Where(c => c.Kind == kind).OrderByDescending(c => c.Place.width * c.Place.height).Select(c => c.Place.center);
            foreach (Vector2 place in places)
            {
                if (!NavMesh.SamplePosition(new Vector3(place.x, 0f, place.y), out NavMeshHit hit, 1.2f, NavMesh.AllAreas) || map.ShelterAt(new Vector2(hit.position.x, hit.position.z)) != kind) continue;
                spot = hit.position;
                return true;
            }
            spot = default;
            return false;
        }

        private IEnumerator Thunderstorm()
        {
            var level = FindAnyObjectByType<LevelSound>();
            if (SpotUnder(level.Map, Shelter.Open, out Vector3 spot)) Put(_me, spot);
            FindRoom(spot, 6f, 20f, out Vector3 room, out float yaw);
            Put(_me, room);
            yield return Face(yaw, -8f);
            int struck = 0;
            RainView sky = Sky;
            void Count() => struck++;
            sky.Struck += Count;
            float before = 0f, brightest = 0f;
            yield return Brightness(b => before = b);
            NextLightning.SetValue(sky, 0f);
            float from = Now;
            for (int i = 1; i <= 6; i++)
            {
                yield return Brightness(b => brightest = Mathf.Max(brightest, b));
                if (i <= 4) yield return Shot("rain-lightning-" + i, 0f);
            }
            float heard = -1f;
            yield return Try(() => Playing("ThunderFar").Count > 0, 8f, (ok, s) => heard = ok ? Now - from : -1f);
            Check("rain", "lightning far away, and thunder two to six seconds later", struck == 1 && heard >= 1.9f && heard <= 6.6f, new Map { ["flashes"] = struck, ["thunder after"] = heard, ["brightness before"] = before, ["brightest"] = brightest });
            Shell.Settings.Edit(s => s.reduceFlashes = true);
            yield return Seconds(0.3f);
            NextLightning.SetValue(sky, 0f);
            yield return Seconds(2f);
            Check("rain", "with \"Giảm chớp sáng\" there is no lightning at all", struck == 1, struck);
            Shell.Settings.Edit(s => s.reduceFlashes = false);
            NextLightning.SetValue(sky, 60f);
            sky.Struck -= Count;
        }

        /// <summary>Nothing falls through a roof, and the gun dries.</summary>
        private IEnumerator InsideWhileItRains()
        {
            var level = FindAnyObjectByType<LevelSound>();
            var roofs = (RoofMap)Inside(Sky, "_roofs");
            if (!SpotUnder(level.Map, Shelter.Inside, out Vector3 spot))
            {
                _here["inside"] = "this scene has no house";
                yield break;
            }
            FindRoom(spot, 3f, 8f, out Vector3 room, out float yaw);
            Put(_me, room);
            yield return Face(yaw);
            yield return Seconds(3.5f);
            Vector3 eye = Session.Eyes.transform.position;
            Check("rain", "in a house there is a roof over the player and his gun is dry", !roofs.IsOpen(eye) && WetWorld.z <= 0.01f, new Map { ["open to the sky"] = roofs.IsOpen(eye), ["wet gun"] = WetWorld.z });
            yield return Shot("rain-inside");
            yield return Face(yaw + 180f);
            yield return Shot("rain-inside-back");
        }

        // Guns that lie about --------------------------------------------------------------------------------------------------------------

        private IEnumerator FoundGuns()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            RogueliteConfig rules = Shell.Config.Roguelite;
            Check("found guns", "this build has them", rules.foundGuns, new Vector2(rules.smgChance, rules.macheteChance));
            if (!rules.foundGuns) yield break;
            yield return Fresh(1, quietBots: true, noZombies: true);
            int smgs = 0, blades = 0;
            ulong both = 0;
            var wrong = new List<string>();
            for (ulong seed = 1; seed <= 1000; seed++)
            {
                MatchLayout layout = MatchLayout.Choose(seed, View.Level, View.Config);
                if (layout.Guns.Any(g => g.Gun == WeaponId.Smg)) smgs++;
                if (layout.Guns.Any(g => g.Gun == WeaponId.Machete)) blades++;
                if (layout.Guns.Length == 2 && both == 0) both = seed;
                if (layout.Guns.Length > 2 || layout.Guns.Select(g => g.Gun).Distinct().Count() != layout.Guns.Length || layout.Guns.Select(g => g.Pickup).Distinct().Count() != layout.Guns.Length || layout.Guns.Any(g => !layout.PickupActive[g.Pickup]))
                    wrong.Add(seed + ": " + string.Join(" ", layout.Guns.Select(g => g.Gun + "@" + g.Pickup)));
            }
            Check("found guns", "1,000 matches: a submachine gun in 60 %, a blade in 50 %, never two of a kind or two in one place", Mathf.Abs(smgs - 1000f * rules.smgChance) < 50f && Mathf.Abs(blades - 1000f * rules.macheteChance) < 50f && wrong.Count == 0,
                new Map { ["submachine guns"] = smgs, ["blades"] = blades, ["wrong"] = wrong.Take(10).ToList() });
            yield return Fresh(both, quietBots: true, noZombies: true);
            Sim.Context.Debug.Invulnerable = true;
            foreach (WeaponId gun in new[] { WeaponId.Smg, WeaponId.Machete }) yield return TakeTheGun(gun);
            yield return Submachine();
            yield return Blade();
            yield return InOtherHands();
        }

        /// <summary>Seen on the ground, offered, taken with E, and the own one stays there with every round it had.</summary>
        private IEnumerator TakeTheGun(WeaponId gun)
        {
            int at = Sim.Context.Layout.Guns.First(g => g.Gun == gun).Pickup;
            Vector3 lies = View.Pickup(at).Position;
            string name = UiText.Weapon(gun);
            foreach (float distance in new[] { 1.2f, 3f, 8f })
            {
                if (!StandBeside(lies, distance, out Vector3 spot)) continue;
                Put(_me, spot);
                yield return FacePoint(lies + Vector3.up * 0.1f);
                yield return Shot("gun-" + gun + "-lies-" + distance.ToString("0") + "m", 0.3f);
            }
            yield return SignOver(gun, lies);
            if (!StandBeside(lies, 1f, out Vector3 near))
            {
                Check("found guns", name + ": can be reached on foot", false, lies);
                yield break;
            }
            Put(_me, near);
            yield return FacePoint(lies);
            yield return Seconds(0.25f);
            WeaponState mine = Me.Primary, there = View.Pickup(at).Gun;
            string offer = UiText.Prompt(InteractKind.Pickup, at, View);
            bool asked = HudSays(offer) && offer.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;
            yield return Shot("gun-" + gun + "-offer", 0f);
            float shown = -1f;
            yield return Tap(Key.E);
            yield return Try(() => HudSays(name), 1f, (ok, s) => shown = ok ? s : -1f);
            WeaponState left = View.Pickup(at).Gun;
            Check("found guns", name + ": E changes it for the own gun, which stays there with every round", asked && Me.Primary.Id == gun && Me.Primary.Magazine == there.Magazine && Me.Primary.Reserve == there.Reserve && View.Pickup(at).Available && left.Id == mine.Id && left.Magazine == mine.Magazine && left.Reserve == mine.Reserve,
                new Map { ["offer"] = offer, ["asked"] = asked, ["now"] = Me.Primary.Id + " " + Me.Primary.Magazine + "/" + Me.Primary.Reserve, ["left"] = left.Id + " " + left.Magazine + "/" + left.Reserve, ["had"] = mine.Id + " " + mine.Magazine + "/" + mine.Reserve });
            Quick(name + " in the own hands", shown);
            Check("found guns", name + ": the HUD counts its rounds" + (gun == WeaponId.Machete ? " not at all" : ""), gun == WeaponId.Machete ? HudSays(UiText.Blade) && !HudTexts().Contains("/") : HudTexts().Contains(Me.Primary.Magazine.ToString()) && HudTexts().Contains(Me.Primary.Reserve.ToString()), HudTexts());
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("AC-24", name + ": every text of the HUD fits", problems.Count == 0, problems);
            yield return Until(() => Me.EquipLeft <= 0f, 3f, "the new gun");
            // Back again.
            yield return FacePoint(lies);
            yield return Seconds(0.2f);
            yield return Tap(Key.E);
            yield return Seconds(0.2f);
            Check("found guns", name + ": E once more takes the old one back", Me.Primary.Id == mine.Id && Me.Primary.Magazine == mine.Magazine && Me.Primary.Reserve == mine.Reserve && View.Pickup(at).Gun.Id == gun, Me.Primary.Id + " " + Me.Primary.Magazine + "/" + Me.Primary.Reserve);
            yield return Until(() => Me.EquipLeft <= 0f, 3f, "the old gun");
        }

        private void Arm(int id, WeaponId gun)
        {
            WeaponConfig weapon = View.Config.Weapons[(int)gun];
            ref SurvivorState s = ref Sim.Context.Survivors[id];
            s.Primary = new WeaponState { Id = gun, Magazine = weapon.magazineSize, Reserve = weapon.reserveMax };
            s.Active = WeaponSlot.Primary;
            s.Reloading = false;
            s.EquipLeft = 0f;
        }

        private IEnumerator Submachine()
        {
            WeaponConfig smg = View.Config.Weapons[(int)WeaponId.Smg];
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 12f, 20f, out _room, out _roomYaw);
            Put(_me, _room);
            Arm(0, WeaponId.Smg);
            yield return Face(_roomYaw);
            yield return Shot("smg-hip", 0.5f);
            int from = _events.Count;
            _left = true;
            yield return Seconds(0.12f);
            yield return Shot("smg-fires", 0f);
            yield return Seconds(1.4f);
            _left = false;
            yield return Seconds(0.2f);
            List<GameplayEvent> shots = _events.Skip(from).Where(e => e.Type == GameplayEventType.ShotFired && e.ActorId == _me).ToList();
            float rate = shots.Count > 1 ? 60f * (shots.Count - 1) / Between(shots[0], shots[shots.Count - 1]) : 0f;
            Check("found guns", "Tiểu liên fires 900 rounds a minute", Mathf.Abs(rate - smg.roundsPerMinute) < smg.roundsPerMinute * 0.03f && shots.All(e => e.Param == (byte)WeaponId.Smg), new Map { ["rounds a minute"] = rate, ["shots"] = shots.Count });
            Arm(0, WeaponId.Smg);
            _right = true;
            yield return Seconds(0.6f);
            yield return Shot("smg-aimed", 0f);
            _left = true;
            yield return Seconds(0.3f);
            yield return Shot("smg-aimed-fires", 0f);
            _left = _right = false;
            yield return Seconds(0.4f);
            yield return Tap(Key.R);
            yield return Shot("smg-reload-1", smg.reloadSeconds * 0.3f);
            yield return Shot("smg-reload-2", smg.reloadSeconds * 0.3f);
            yield return Until(() => !Me.Reloading, 4f, "the reload");
            Check("found guns", "Tiểu liên reloads", Me.Primary.Magazine == smg.magazineSize, Me.Primary.Magazine);
        }

        private IEnumerator Blade()
        {
            WeaponConfig blade = View.Config.Weapons[(int)WeaponId.Machete];
            Put(_me, _room);
            Arm(0, WeaponId.Machete);
            yield return Face(_roomYaw);
            Camera camera = Session.Eyes.GetComponent<Camera>();
            float wide = camera.fieldOfView;
            _right = true;
            yield return Seconds(0.6f);
            float aimed = camera.fieldOfView;
            _right = false;
            yield return Tap(Key.R);
            yield return Seconds(0.2f);
            Check("found guns", "Mã tấu: nothing to aim and nothing to reload", Mathf.Abs(aimed - wide) < 0.5f && !Me.Reloading && !HudSays(UiText.Reloading), new Vector2(wide, aimed));
            yield return Shot("machete-hip", 0.3f);
            // While he runs the hand must stay in the picture, or the blade flies alone.
            Vector3 began = Me.Position;
            Hold(Key.W, Key.LeftShift);
            yield return Seconds(0.9f);
            for (int i = 1; i <= 5; i++) yield return Shot("machete-runs-" + i, 0.11f);
            LetGo();
            _here["metres run with the blade"] = Flat(Me.Position, began);
            Put(_me, _room);
            yield return Face(_roomYaw);
            yield return Seconds(0.4f);

            // Four in reach: three are hit, and pushed back.
            NoZombies();
            var four = new List<ZombieHandle>();
            for (int i = 0; i < 4; i++) four.Add(NewZombie(Ahead(1.3f + 0.15f * i, (i - 1.5f) * 0.55f), _roomYaw + 180f, i));
            yield return Frames(3);
            int from = _events.Count, health = View.Config.Zombie.zombieHealth;
            var stood = four.Select(z => Seen(z).Position).ToList();
            _left = true;
            yield return Frames(2);
            _left = false;
            yield return Shot("machete-hits", 0.02f);
            yield return Shot("machete-hits-2", 0.06f);
            yield return Seconds(0.3f);
            List<int> hurt = four.Select(z => Alive(z) ? health - Seen(z).Health : health).ToList();
            List<float> pushed = four.Select((z, i) => Flat(Seen(z).Position, stood[i])).ToList();
            int swings = Count(GameplayEventType.ShotFired, from, e => e.ActorId == _me);
            Check("found guns", "Mã tấu: one stroke hits three of four in reach with " + blade.damage, swings == 1 && hurt.Count(h => h > 0) == blade.meleeTargets && hurt.Where(h => h > 0).All(h => h == blade.damage || h == health), new Map { ["strokes"] = swings, ["damage"] = hurt, ["moved"] = pushed });

            // How often, and how far it is heard.
            NoZombies();
            from = _events.Count;
            _left = true;
            for (int i = 1; i <= 8; i++) yield return Shot("machete-swing-" + i, 0.08f);
            yield return Seconds(2.4f);
            _left = false;
            yield return Seconds(0.3f);
            List<GameplayEvent> strokes = _events.Skip(from).Where(e => e.Type == GameplayEventType.ShotFired && e.ActorId == _me).ToList();
            float rate = strokes.Count > 1 ? 60f * (strokes.Count - 1) / Between(strokes[0], strokes[strokes.Count - 1]) : 0f;
            Check("found guns", "Mã tấu: 100 strokes a minute while the button is held", Mathf.Abs(rate - blade.roundsPerMinute) < blade.roundsPerMinute * 0.03f && Me.Primary.Magazine >= 0, new Map { ["strokes a minute"] = rate, ["strokes"] = strokes.Count });
            // One that dies of it.
            ZombieHandle weak = NewZombie(Ahead(1.4f), _roomYaw + 180f, 1);
            yield return Frames(2);
            _left = true;
            for (int i = 1; i <= 6 && Alive(weak); i++) yield return Shot("machete-kills-" + i, 0.15f);
            _left = false;
            yield return Until(() => !Alive(weak), 5f, "the zombie to fall under the blade");
            yield return Shot("machete-killed", 0.4f);
        }

        /// <summary>How the others carry them.</summary>
        private IEnumerator InOtherHands()
        {
            NoZombies();
            Arm(1, WeaponId.Smg);
            Arm(2, WeaponId.Machete);
            for (int id = 1; id <= 2; id++)
            {
                Obey(id);
                Place(id, Ahead(3f, id == 1 ? -0.9f : 0.9f), _roomYaw + 180f);
                Arm(id, id == 1 ? WeaponId.Smg : WeaponId.Machete);
            }
            Put(_me, _room);
            yield return Face(_roomYaw, 4f);
            yield return Shot("guns-in-other-hands", 1f);
            for (int i = 1; i <= 5; i++)
            {
                _orders[1].Buttons = _orders[2].Buttons = CommandButtons.Fire;
                yield return Shot("guns-in-other-hands-used-" + i, 0.12f);
            }
            _orders[1].Buttons = _orders[2].Buttons = CommandButtons.None;
            foreach (int id in new[] { 1, 2 }) _orders[id].Move = new Vector2(id == 1 ? 1f : -1f, 0f);
            yield return Shot("guns-in-other-hands-walking", 0.5f);
            foreach (int id in new[] { 1, 2 }) SendAway(id);
        }
    }
}
#endif
