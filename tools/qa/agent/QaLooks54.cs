#if QA_CABLE && QA_CARDS24
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GameZombie.Client;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// What is new in 5.4, in the real game: the cable and the porter in every phase, what they sound like, and the nine cards on
    /// the HUD. Their rules are checked by RogueCable, RoguePorter and RogueCards24. A person judges the pictures; tools/qa/strips.py
    /// puts the pictures of one movement on one sheet.
    /// </summary>
    public sealed partial class QaAgent
    {
        private const int StripRate = 30;

        /// <summary>Pictures of one movement, a fixed time of the match apart, however long each of them takes to save.</summary>
        private IEnumerator Strip(string name, float seconds, Action look, int every = 3)
        {
            Time.captureFramerate = StripRate;
            for (int i = 1, pictures = Mathf.CeilToInt(seconds * StripRate / every); i <= pictures; i++)
            {
                look();
                yield return Shot(name + "-" + i.ToString("00"), 0f);
                for (int frame = _shots == null ? 0 : 2; frame < every; frame++)
                {
                    look();
                    yield return null;
                }
            }
            Time.captureFramerate = 0;
        }

        /// <summary>The longest free way of the level becomes the room of the scenario.</summary>
        private float LongestWay(float most)
        {
            float best = 0f;
            foreach (RouteNode node in View.Level.Route)
            {
                if (!FindRoom(node.Position, 6f, most, out Vector3 spot, out float yaw)) continue;
                float free = Free(spot, yaw, most, GateMask());
                if (free <= best) continue;
                (best, _room, _roomYaw) = (free, spot, yaw);
            }
            _here["stage"] = new Map { ["at"] = _room, ["yaw"] = _roomYaw, ["free"] = best };
            return best;
        }

        /// <summary>From beside a place, on the side where nothing is in the way.</summary>
        private Vector3 Beside(Vector3 feet, float yaw, float metres, float height)
        {
            Vector3 middle = feet + Vector3.up;
            foreach (float turn in new[] { 0f, 180f, 30f, 150f, 210f, 330f, 60f, 120f })
            {
                Vector3 eye = feet + Facing(yaw + turn) * metres + Vector3.up * height;
                if (!Physics.Linecast(middle, eye, GameLayers.WorldMask)) return eye;
            }
            return feet + Facing(yaw) * 1.5f + Vector3.up * height;
        }

        private void Wound(ZombieHandle zombie, HitZone zone, int amount) => Sim.Damage.DamageZombie(zombie, new DamageInfo
        {
            Source = DamageSource.Survivor, SourceId = 0, Weapon = WeaponId.Rifle, Zone = zone, Amount = amount,
            Point = Seen(zombie).Position + Vector3.up * 1.2f, Direction = Flat(Seen(zombie).Position, View.Survivor(_me).Position) < 0.1f ? Vector3.forward : (Seen(zombie).Position - View.Survivor(_me).Position).normalized
        });

        // The cable and the porter in every phase ------------------------------------------------------------------------------

        private IEnumerator CableAndPorterLooks()
        {
            yield return Fresh(AskedSeed, quietBots: true, noZombies: true);
            for (int id = 0; id < 6; id++) SendAway(id);
            float most = LongestWay(26f);
            TakeTheCamera();
            yield return NearAndFar(new[] { SpecialKind.Cable, SpecialKind.Porter }, most);
            yield return CableOnFilm();
            yield return PorterOnFilm();
            GiveTheCameraBack();
            yield return ShockedOnTheHud();
        }

        private IEnumerator CableOnFilm()
        {
            float across = _roomYaw + 90f;
            // The current jumps from the first to the second and on to the third.
            void Three()
            {
                Place(0, Ahead(0f), _roomYaw);
                Place(1, Ahead(0.4f, 2.2f), _roomYaw);
                Place(2, Ahead(0.4f, -2.2f), _roomYaw);
            }

            NoZombies();
            Three();
            ZombieHandle cable = NewSpecial(SpecialKind.Cable, Ahead(8f), _roomYaw + 180f, View.Survivor(_me).Position);
            int from = _events.Count;
            bool charged = false;
            yield return Try(() => SpecialOf(cable).Phase == SpecialPhase.Windup, 15f, (ok, s) => charged = ok);
            // What the one it aims at sees, then the same from beside them.
            void FromTheEyes() => LookFrom(View.Survivor(_me).Position + Vector3.up * EyeHeight, Seen(cable).Position + Vector3.up * 1.2f);
            yield return Strip("film-cable-charge-eyes", 1.7f, FromTheEyes);
            int arcs = Count(GameplayEventType.ShockArc, from);
            Check("looks 54", "a cable in front of three who stand together charges and strikes all three", charged && arcs == 3, new Map { ["charged"] = charged, ["arcs"] = arcs });
            Three();
            from = _events.Count;
            yield return Try(() => SpecialOf(cable).Phase == SpecialPhase.Windup, 8f, (ok, s) => charged = ok);
            void FromBeside()
            {
                Vector3 middle = (Seen(cable).Position + View.Survivor(_me).Position) * 0.5f;
                LookFrom(Beside(middle, across, 5.5f, 2.2f), middle + Vector3.up * 1f);
            }
            yield return Strip("film-cable-charge-beside", 1.7f, FromBeside);

            // Pushed in the middle of it.
            for (int id = 1; id < 3; id++) SendAway(id);
            from = _events.Count;
            yield return Try(() => { Restore(_me); return SpecialOf(cable).Phase == SpecialPhase.Windup; }, 8f, (ok, s) => charged = ok);
            Vector3 at = Seen(cable).Position;
            float back = YawTo(at, View.Survivor(_me).Position);
            Place(0, at + Facing(back) * 1.2f, back + 180f);
            yield return Steps(6);
            _orders[0].Buttons = CommandButtons.Shove;
            yield return Steps(2);
            _orders[0].Buttons = CommandButtons.None;
            yield return Strip("film-cable-pushed", 1f, () => LookFrom(Beside(at, back + 90f, 3f, 1.6f), at + Vector3.up * 1.1f));
            yield return Seconds(0.8f);
            Check("looks 54", "a push takes the charge away: nobody is struck", charged && Count(GameplayEventType.ShockArc, from) == 0, new Map { ["charged"] = charged, ["arcs"] = Count(GameplayEventType.ShockArc, from) });

            // Shot dead it stands and shakes for 0.6 s, with one beside it who has not understood.
            Place(0, Ahead(0f), _roomYaw);
            at = Seen(cable).Position;
            Place(1, NavMesh.SamplePosition(at + Facing(across) * 1.6f, out NavMeshHit near, 1f, NavMesh.AllAreas) ? near.position : at, across + 180f);
            yield return Steps(4);
            from = _events.Count;
            Wound(cable, HitZone.Body, 5000);
            at = Seen(cable).Position;
            yield return Strip("film-cable-death", 1.6f, () => LookFrom(Beside(at, back + 90f, 4.5f, 2f), at + Vector3.up * 0.8f));
            Check("looks 54", "dead it discharges once more, 0.6 s later, and strikes the one beside it", Count(GameplayEventType.ShockBurst, from) == 1 && Count(GameplayEventType.ShockArc, from) >= 1 && !Alive(cable),
                new Map { ["bursts"] = Count(GameplayEventType.ShockBurst, from), ["arcs"] = Count(GameplayEventType.ShockArc, from), ["alive"] = Alive(cable) });
            SendAway(1);
            NoZombies();
            yield return LampsBesideIt();
        }

        /// <summary>
        /// Light that flickers more than three times a second is dangerous for some people. The lamps beside a cable, and the light of
        /// the cable itself, followed picture by picture; with "Giảm chớp sáng" nothing may flicker at all.
        /// </summary>
        private IEnumerator LampsBesideIt()
        {
            Light lamp = FindObjectsByType<Light>().Where(l => l.enabled && l.type != LightType.Directional && l.bakingOutput.isBaked && l.bakingOutput.lightmapBakeType == LightmapBakeType.Mixed)
                .Where(l => NavMesh.SamplePosition(new Vector3(l.transform.position.x, 0f, l.transform.position.z), out _, 6f, NavMesh.AllAreas)).OrderByDescending(l => l.intensity * l.range).FirstOrDefault();
            if (lamp == null)
            {
                _here["lamps beside it"] = "no lamp of this level is lit in the game";
                yield break;
            }
            NavMesh.SamplePosition(new Vector3(lamp.transform.position.x, 0f, lamp.transform.position.z), out NavMeshHit on, 6f, NavMesh.AllAreas);
            for (int id = 0; id < 6; id++) SendAway(id);
            bool kept = Shell.Settings.Current.reduceFlashes;
            foreach (bool calm in new[] { false, true })
            {
                Shell.Settings.Edit(s => s.reduceFlashes = calm);
                NoZombies();
                yield return Seconds(1f);
                float full = lamp.intensity;
                ZombieHandle cable = NewSpecial(SpecialKind.Cable, on.position, 0f);
                LookFrom(Beside(on.position, 45f, 6f, 1.7f), on.position + Vector3.up * 1.6f);
                yield return Seconds(1f);
                var light = new List<float>();
                float began = Now;
                while (Now - began < 8f)
                {
                    light.Add(lamp.intensity);
                    yield return null;
                }
                (float low, float high) = (light.Min(), light.Max());
                // Down through the middle and up again counts as one.
                int dips = 0;
                float middle = (low + high) * 0.5f;
                for (int i = 1; i < light.Count; i++) if (light[i - 1] > middle && light[i] <= middle) dips++;
                if (high - low < 0.05f * full) dips = 0;
                float perSecond = dips / 8f;
                yield return Shot(calm ? "lamp-calm" : "lamp-nervous", 0.1f);
                Check("looks 54", calm ? "with \"Giảm chớp sáng\" the lamp beside a cable is steady" : "the lamp beside a cable flickers, never more than three times a second", calm ? dips == 0 : dips > 0 && perSecond <= 3f,
                    new Map { ["lamp"] = lamp.name, ["full"] = full, ["lowest"] = low, ["highest"] = high, ["per second"] = perSecond });
                NoZombies();
                yield return Seconds(1.5f);
                Check("looks 54", "after it the lamp is as bright as before", Mathf.Abs(lamp.intensity - full) < 0.02f * Mathf.Max(0.01f, full), new Map { ["before"] = full, ["after"] = lamp.intensity });
            }
            Shell.Settings.Edit(s => s.reduceFlashes = kept);
        }

        private IEnumerator PorterOnFilm()
        {
            float across = _roomYaw + 90f;
            NoZombies();
            for (int id = 1; id < 6; id++) SendAway(id);
            Place(0, Ahead(0f), _roomYaw);
            ZombieHandle porter = NewSpecial(SpecialKind.Porter, Ahead(9f), _roomYaw + 180f, View.Survivor(_me).Position);
            void Follow(float metres, float height, float turn) =>
                LookFrom(Beside(Seen(porter).Position, across + turn, metres, height), Seen(porter).Position + Vector3.up * 0.95f);
            yield return Seconds(0.6f);
            yield return Strip("film-porter-carry", 1f, () => Follow(3.4f, 1.6f, 0f));
            yield return Strip("film-porter-carry-front", 0.6f, () => LookFrom(View.Survivor(_me).Position + Vector3.up * EyeHeight, Seen(porter).Position + Vector3.up * 1f));

            // Braced and once around, seen by the one who should step back, and from above.
            foreach (bool above in new[] { false, true })
            {
                int from = _events.Count;
                bool braced = false;
                yield return Try(() =>
                {
                    if (Flat(View.Survivor(_me).Position, Seen(porter).Position) > 9f) Place(0, Ahead(0f), _roomYaw);
                    Restore(_me);
                    return SpecialOf(porter).Phase == SpecialPhase.Windup;
                }, 20f, (ok, s) => braced = ok);
                Vector3 at = Seen(porter).Position, eyes = View.Survivor(_me).Position + Vector3.up * EyeHeight;
                yield return Strip(above ? "film-porter-sweep-above" : "film-porter-sweep-eyes", 2.1f, () =>
                {
                    if (above) LookFrom(Beside(at, across, 4.2f, 3.2f), at + Vector3.up * 0.7f);
                    else LookFrom(eyes, at + Vector3.up * 1f);
                });
                Check("looks 54", "a porter braces and sweeps, and the one in front of it is thrown", braced && Count(GameplayEventType.PorterSweep, from) >= 1 && Count(GameplayEventType.SurvivorThrown, from) >= 1,
                    new Map { ["braced"] = braced, ["sweeps"] = Count(GameplayEventType.PorterSweep, from), ["thrown"] = Count(GameplayEventType.SurvivorThrown, from) });
                Place(0, Ahead(0f), _roomYaw);
            }

            // One basket, the other one, empty hands, the end.
            int broken = _events.Count;
            Wound(porter, HitZone.Part, 34);
            yield return Strip("film-porter-basket-hit", 0.4f, () => Follow(3f, 1.4f, 0f), 2);
            Wound(porter, HitZone.Part, 400);
            yield return Strip("film-porter-one-broken", 1.2f, () => Follow(3f, 1.4f, 0f));
            bool one = Count(GameplayEventType.SpecialPartBroken, broken) == 1 && SpecialOf(porter).Phase != SpecialPhase.Broken;
            Wound(porter, HitZone.Part, 400);
            yield return Strip("film-porter-both-broken", 1.2f, () => Follow(3f, 1.4f, 0f));
            Check("looks 54", "the baskets break one after the other; without them it has nothing left to swing", one && Count(GameplayEventType.SpecialPartBroken, broken) == 2 && SpecialOf(porter).Phase == SpecialPhase.Broken,
                new Map { ["one left the pole"] = one, ["broken"] = Count(GameplayEventType.SpecialPartBroken, broken), ["phase"] = SpecialOf(porter).Phase });
            Restore(_me);
            yield return Strip("film-porter-empty", 0.9f, () => Follow(3f, 1.5f, 0f));
            Vector3 lies = Seen(porter).Position;
            Wound(porter, HitZone.Head, 5000);
            yield return Strip("film-porter-death", 1.2f, () => LookFrom(Beside(lies, across, 3.4f, 1.8f), lies + Vector3.up * 0.6f));
            yield return Shot("film-porter-what-is-left", 1.5f);
            NoZombies();
            SendAway(0);
        }

        /// <summary>What a player sees who gets the current himself, and who is thrown.</summary>
        private IEnumerator ShockedOnTheHud()
        {
            bool kept = Shell.Settings.Current.reduceFlashes;
            foreach (bool calm in new[] { false, true })
            {
                Shell.Settings.Edit(s => s.reduceFlashes = calm);
                NoZombies();
                GiveBack();
                Restore(_me);
                Put(_me, _room);
                yield return Face(_roomYaw);
                ZombieHandle cable = NewSpecial(SpecialKind.Cable, Ahead(7f), _roomYaw + 180f, _room);
                int from = _events.Count;
                bool struck = false;
                yield return Try(() => Count(GameplayEventType.ShockArc, from) > 0, 15f, (ok, s) => struck = ok);
                yield return Strip("hud-shocked" + (calm ? "-calm" : ""), 0.8f, () => { }, 2);
                Check("looks 54", "the player gets a shock and sees it" + (calm ? ", with \"Giảm chớp sáng\"" : ""), struck && Me.Health < View.Config.Survivor.maxHealth, new Map { ["struck"] = struck, ["health"] = Me.Health });
                if (!Alive(cable)) _here["the cable of the HUD"] = "it was gone";
            }
            Shell.Settings.Edit(s => s.reduceFlashes = kept);

            NoZombies();
            Restore(_me);
            Put(_me, _room);
            yield return Face(_roomYaw);
            NewSpecial(SpecialKind.Porter, Ahead(4f), _roomYaw + 180f, _room);
            int thrown = _events.Count;
            bool flew = false;
            yield return Try(() => { if (Count(GameplayEventType.SpecialWindup, thrown) == 0) Restore(_me); return Count(GameplayEventType.SurvivorThrown, thrown) > 0; }, 15f, (ok, s) => flew = ok);
            Vector3 start = Me.Position;
            yield return Strip("hud-thrown", 0.8f, () => { }, 2);
            Check("looks 54", "the player is thrown about three metres by the pole", flew && Flat(start, Me.Position) > 1f, new Map { ["thrown"] = flew, ["metres seen"] = Flat(start, Me.Position), ["free behind"] = Free(_room, _roomYaw + 180f, 4f, GateMask()) });
            NoZombies();
        }

        // How they sound -------------------------------------------------------------------------------------------------------

        /// <summary>Distances and clips from .tmp/handoff/54-audio.md, measured at the ear of the player against the ambience.</summary>
        private IEnumerator CableAndPorterSounds()
        {
            yield return Fresh(1, quietBots: true, noZombies: true);
            for (int id = 1; id < 6; id++) SendAway(id);
            float most = LongestWay(26f);
            Put(_me, _room);
            // With the back to them: heard, not seen.
            yield return Face(_roomYaw + 180f);
            Listen("cable and porter");
            var map = new Map();
            _here["dB"] = map;
            _here["free way"] = most;
            yield return Seconds(2f);
            float floor = 0f, loudest = 0f;
            yield return Hear(map, "ambience", 5f, null, h => (floor, loudest) = (h.Mean, h.Loudest));

            IEnumerator Clip(string what, string clip, Action begin, float seconds, float above)
            {
                Ear.Heard heard = default;
                bool played = false;
                StartCoroutine(Hear(map, what, seconds, begin, h => heard = h));
                for (float until = Now + seconds + 0.1f; Now < until;)
                {
                    played |= Playing(clip).Count > 0;
                    yield return null;
                }
                Check("sound 54", what + " can be heard", played && heard.Loudest > loudest + above, new Map { ["clip"] = clip, ["played"] = played, ["dB"] = heard.Loudest, ["ambience"] = loudest });
            }

            // Loops and steps, far away: loud enough to know that it comes, and from where.
            foreach ((SpecialKind kind, string clip, float distance) in new[]
            {
                (SpecialKind.Cable, "Cable_Hum", 12f), (SpecialKind.Cable, "Cable_Hum", 24f), (SpecialKind.Porter, "Porter_Step", 12f), (SpecialKind.Porter, "Porter_Step", 21f)
            })
            {
                NoZombies();
                if (!FarSpot(_room, distance, out Vector3 where)) continue;
                ZombieHandle zombie = NewSpecial(kind, where, YawTo(where, _room), _room);
                bool played = false;
                Ear.Heard heard = default;
                StartCoroutine(Hear(map, kind + " at " + distance + " m", 2.5f, null, h => heard = h));
                for (float until = Now + 2.6f; Now < until;)
                {
                    Restore(_me);
                    played |= Playing(clip).Count > 0;
                    yield return null;
                }
                Check("sound 54", kind + " " + distance + " m behind the player is heard above the ambience", played && (heard.Mean > floor + 0.7f || heard.Loudest > loudest + 2f),
                    new Map { ["clip"] = clip, ["played"] = played, ["mean"] = heard.Mean, ["loudest"] = heard.Loudest, ["ambience"] = floor, ["ends at"] = Flat(Seen(zombie).Position, _room) });
            }

            // With "Kẻng Báo" the same cable is heard from forty metres.
            NoZombies();
            if (FarSpot(_room, 38f, out Vector3 far))
            {
                NewSpecial(SpecialKind.Cable, far, 0f);
                yield return Seconds(1f);
                bool before = Playing("Cable_Hum").Count > 0;
                Sim.Context.Cards.Give(0, CardId.D4);
                yield return Seconds(1f);
                bool after = Playing("Cable_Hum").Count > 0;
                yield return Hear(map, "cable at 38 m with D4", 2.5f);
                Check("sound 54", "a cable 38 m away is silent, and with \"Kẻng Báo\" it is heard", !before && after, new Map { ["before"] = before, ["after"] = after });
                NoTeamCards();
            }

            // Its attack, from ten metres behind the back.
            NoZombies();
            Restore(_me);
            ZombieHandle cable = NewSpecial(SpecialKind.Cable, Ahead(Mathf.Min(9f, most - 1f)), _roomYaw + 180f, _room);
            int from = _events.Count;
            yield return Try(() => Count(GameplayEventType.SpecialWindup, from) > 0, 15f, (ok, s) => { });
            float told = -1f;
            yield return Try(() => Playing("Cable_Charge").Count > 0, 0.4f, (ok, s) => told = ok ? s : -1f);
            yield return Hear(map, "cable charging", 0.8f, null, h => Check("sound 54", "the charge is heard at once by the one it aims at, well above the ambience", told >= 0f && told < 0.12f && h.Loudest > loudest + 4f,
                new Map { ["heard after"] = told, ["dB"] = h.Loudest, ["ambience"] = loudest }));
            bool shock = false, shocked = false;
            yield return Try(() => { shock |= Playing("Cable_Shock").Any(c => !c.Contains("Shocked")); shocked |= Playing("Cable_Shocked").Count > 0; return shock && shocked; }, 1.2f, (ok, s) => { });
            Check("sound 54", "the discharge and the shock of the player himself have their sounds", shock && shocked, new Map { ["discharge"] = shock, ["own"] = shocked });

            // Out of reach in time: it goes into the air.
            from = _events.Count;
            Restore(_me);
            yield return Try(() => Count(GameplayEventType.SpecialWindup, from) > 0, 12f, (ok, s) => { });
            yield return Seconds(0.3f);
            Put(_me, View.Level.SurvivorSpawns[0].Position);
            bool fizzled = false;
            yield return Try(() => fizzled |= Playing("Cable_Fizzle").Count > 0, 1.6f, (ok, s) => { });
            _here["fizzle"] = new Map { ["played"] = fizzled, ["metres"] = Flat(View.Level.SurvivorSpawns[0].Position, Seen(cable).Position), ["arcs"] = Count(GameplayEventType.ShockArc, from) };
            Put(_me, _room);
            yield return Face(_roomYaw + 180f);
            Restore(_me);

            // Two together: the jump. Then its death.
            Place(1, Ahead(0f, 2f), _roomYaw);
            from = _events.Count;
            bool jumped = false;
            yield return Try(() => { Restore(_me); return Count(GameplayEventType.ShockArc, from) > 1; }, 14f, (ok, s) => { });
            yield return Try(() => jumped |= Playing("Cable_Jump").Count > 0, 0.6f, (ok, s) => { });
            Check("sound 54", "the jump to the next one has its own sound", jumped, new Map { ["arcs"] = Count(GameplayEventType.ShockArc, from) });
            SendAway(1);
            Restore(_me);
            yield return Seconds(1f);
            yield return Clip("the last moments of a cable", "Cable_Dying", () => Wound(cable, HitZone.Body, 5000), 0.6f, 3f);
            yield return Clip("its last discharge", "Cable_Burst", null, 0.7f, 6f);

            // The porter at arm's length.
            NoZombies();
            Restore(_me);
            ZombieHandle porter = NewSpecial(SpecialKind.Porter, Ahead(4f), _roomYaw + 180f, _room);
            from = _events.Count;
            yield return Try(() => { Restore(_me); return Count(GameplayEventType.SpecialWindup, from) > 0; }, 12f, (ok, s) => { });
            told = -1f;
            yield return Try(() => Playing("Porter_Windup").Count > 0, 0.4f, (ok, s) => told = ok ? s : -1f);
            bool sweep = false, hit = false;
            yield return Try(() => { sweep |= Playing("Porter_Sweep").Count > 0; hit |= Playing("Porter_Hit").Count > 0; return sweep && hit; }, 1.6f, (ok, s) => { });
            Check("sound 54", "bracing is heard at once, then the pole and the blow", told >= 0f && told < 0.12f && sweep && hit, new Map { ["bracing after"] = told, ["pole"] = sweep, ["blow"] = hit });
            Place(0, _room, _roomYaw + 180f);
            GiveBack();
            yield return Seconds(1f);
            yield return Clip("a bullet in a basket", "Basket_Hit", () => Wound(porter, HitZone.Part, 34), 0.5f, 3f);
            yield return Clip("a basket that breaks", "Basket_Break", () => Wound(porter, HitZone.Part, 400), 0.8f, 5f);
            NoZombies();
        }

        // The nine cards on the HUD --------------------------------------------------------------------------------------------

        private void NoTeamCards() => typeof(CardSystem).GetField("_team", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(Sim.Context.Cards, new TeamCardState { VoteLeft = -1f, OpenedCabinets = View.Cards.Team.OpenedCabinets });

        private void OnlyThisCard(int id, CardId card)
        {
            Deal(id, 0u, default);
            if (card != CardId.None) Sim.Context.Cards.Give(id, card);
        }

        private IEnumerator Tells(string what, string text, float most = 0.5f)
        {
            float shown = -1f;
            yield return Try(() => HudSays(text), most, (ok, s) => shown = ok ? s : -1f);
            Check("cards 54", what + ": the HUD says \"" + text + "\"", shown >= 0f, shown >= 0f ? shown : (object)HudTexts());
        }

        private void FitsWith(string what)
        {
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("cards 54", what + ": every text of the HUD fits, stays in the window and overlaps nothing", problems.Count == 0, problems);
        }

        /// <summary>Names and numbers of 04-game-design.md 3.2 and 3.3, which have to stand on the faces.</summary>
        private static readonly (CardId Card, string Name, string[] Effect, string[] Price)[] NineFaces =
        {
            (CardId.C09, "Đỡ Hộ", new[] { "5 m", "một nửa" }, new string[0]), (CardId.C10, "Máu Nóng", new[] { "30 máu" }, new[] { "60 máu" }),
            (CardId.C11, "Chưa Xong Đâu", new[] { "1,5 giây", "40 giây" }, new[] { "6 giây" }), (CardId.C16, "Đèn Soi", new[] { "1,5 giây", "40%", "3 giây" }, new[] { "40 m" }),
            (CardId.D3, "Mở Vội", new[] { "gấp đôi" }, new[] { "30%" }), (CardId.D4, "Kẻng Báo", new[] { "8 giây", "40 m" }, new[] { "12 giây" }),
            (CardId.D6, "Loa Mồi", new[] { "35 m", "12 giây" }, new[] { "20%" }), (CardId.D7, "Mối Quen", new[] { "3 vật phẩm" }, new[] { "4 tới 6" }), (CardId.D8, "Xả Kho", new[] { "20 giây" }, new[] { "2 hộp" })
        };

        /// <summary>The words on the faces: every enabled card short enough to be read in a fight, in both languages the build has.</summary>
        private void WordsOfAllCards()
        {
            if (!InEnglish)
            {
                var wrong = new List<string>();
                foreach ((CardId card, string name, string[] effect, string[] price) in NineFaces)
                {
                    if (UiText.Card(card) != name) wrong.Add(card + " is called " + UiText.Card(card));
                    wrong.AddRange(effect.Where(part => !Plain(UiText.CardEffect(card, Shell.Config)).Contains(part)).Select(part => card + ", effect without \"" + part + "\": " + Plain(UiText.CardEffect(card, Shell.Config))));
                    wrong.AddRange(price.Where(part => !Plain(UiText.CardPrice(card, Shell.Config)).Contains(part)).Select(part => card + ", price without \"" + part + "\": " + Plain(UiText.CardPrice(card, Shell.Config))));
                }
                Check("cards 54", "the nine new cards have the names and numbers of the design on their faces", wrong.Count == 0, wrong);
            }
            var list = new Map();
            var wordy = new List<string>();
            foreach (CardDef card in Shell.Config.Cards.cards.Where(c => c.enabled))
            {
                string effect = Plain(UiText.CardEffect(card.id, Shell.Config)), price = Plain(UiText.CardPrice(card.id, Shell.Config)), name = UiText.Card(card.id);
                int words = (effect + " " + price).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
                list[card.id + " " + name] = effect + " | " + price + " | " + words;
                if (string.IsNullOrWhiteSpace(name) || name == card.id.ToString() || effect.Length == 0 || price.Length == 0 || words > 36) wordy.Add(card.id + ": " + words);
            }
            _here["faces" + (InEnglish ? " in English" : "")] = list;
            Check("cards 54", "every card has a name, an effect and a price, 24 of them", list.Count == 24 && wordy.Count == 0, new Map { ["cards"] = list.Count, ["odd"] = wordy });
        }

        private IEnumerator NewCardsOnTheHud()
        {
            yield return Fresh(5, quietBots: true, noZombies: true);
            WordsOfAllCards();
            for (int id = 0; id < 6; id++) TakeWhatIsOpen(id);
            for (int id = 0; id < 6; id++) Deal(id, 0u, default);
            for (int id = 1; id < 6; id++) SendAway(id);
            LongestWay(20f);

            // C09: two of them side by side. The blow is that of a zombie: only that is shared.
            void Blow(int id) => Sim.Damage.DamageSurvivor(id, new DamageInfo { Source = DamageSource.Zombie, SourceId = -1, Amount = 10, Point = View.Survivor(id).Position + Vector3.up, Direction = Facing(_roomYaw) });
            Put(_me, _room);
            yield return Face(_roomYaw);
            Place(1, Ahead(0.6f, 1.4f), _roomYaw);
            OnlyThisCard(0, CardId.C09);
            yield return Seconds(0.3f);
            Blow(1);
            yield return Tells("C09, the player takes a part", UiText.NoticeCovering(1));
            FitsWith("C09, the player takes a part");
            yield return Shot("card-C09-covering", 0.2f);
            _here["C09 health"] = new Map { ["player"] = Me.Health, ["mate"] = View.Survivor(1).Health };
            yield return Seconds(4f);
            Restore(_me);
            Restore(1);
            OnlyThisCard(0, CardId.None);
            OnlyThisCard(1, CardId.C09);
            yield return Seconds(1.2f);
            Blow(0);
            yield return Tells("C09, a mate takes a part", UiText.NoticeCovered(1));
            yield return Shot("card-C09-covered", 0.2f);
            OnlyThisCard(1, CardId.None);

            // C16: the lamp on a helmet, then a mate with it, from beside and in his light.
            Restore(_me);
            Restore(1);
            SendAway(1);
            OnlyThisCard(0, CardId.C16);
            ZombieHandle helmet = NewSpecial(SpecialKind.Helmet, Ahead(9f), _roomYaw + 180f);
            yield return FacePoint(Ahead(9f) + Vector3.up * 1.2f);
            yield return Shot("card-C16-from-the-hip", 0.3f);
            _right = true;
            float slowed = -1f;
            yield return Try(() => { SteerTo(Seen(helmet).Position + Vector3.up * 1.2f); return View.Cards.Hand(_me).LampLeft > 0f; }, 4f, (ok, s) => slowed = ok ? s : -1f);
            _turn = Vector2.zero;
            yield return Shot("card-C16-aimed", 0.1f);
            _right = false;
            LetGo();
            Check("cards 54", "C16: a second in the light of the player slows a special zombie", slowed >= 0f && slowed < 2.5f, new Map { ["seconds"] = slowed });
            NoZombies();
            OnlyThisCard(0, CardId.None);
            foreach (CardId card in new[] { CardId.None, CardId.C16 })
            {
                OnlyThisCard(1, card);
                Place(1, Ahead(3f, 1.2f), _roomYaw);
                NewZombie(Ahead(12f, 0.5f), _roomYaw + 180f, 1);
                TakeTheCamera();
                _orders[1].Buttons = CommandButtons.Aim;
                LookFrom(Ahead(0.6f) + Vector3.up * 1.7f, Ahead(9f, 0.6f) + Vector3.up * 1f);
                yield return Shot("card-C16-mate-" + (card == CardId.None ? "without" : "with"), 1f);
                LookFrom(Ahead(10f) + Vector3.up * 1.6f, Ahead(3f, 1.2f) + Vector3.up * 1.4f);
                yield return Shot("card-C16-mate-in-his-light-" + (card == CardId.None ? "without" : "with"), 0.4f);
                GiveTheCameraBack();
                NoZombies();
            }
            SendAway(1);
            OnlyThisCard(1, CardId.None);

            // C11: down with the long gun, from inside and from outside, beside one who has only the pistol.
            Restore(_me);
            GiveBack();
            Put(_me, _room);
            yield return Face(_roomYaw);
            OnlyThisCard(0, CardId.C11);
            Hurt(_me, 1000);
            yield return Until(() => Me.Life == LifeState.Downed, 2f, "the player to go down");
            yield return Tells("C11, on the ground", UiText.SelfDownedGunTip);
            yield return Shot("card-C11-own-view", 1.2f);
            FitsWith("C11, on the ground");
            int rounds = Me.Primary.Magazine;
            float left = Me.BleedoutLeft;
            ZombieHandle victim = NewZombie(Ahead(5f), _roomYaw + 180f, 0);
            yield return FacePoint(Seen(victim).Position + Vector3.up * 1.4f);
            _left = true;
            yield return Try(() => { SteerTo(Seen(victim).Position + Vector3.up * 1.4f); return !Alive(victim); }, 4f, (ok, s) => { });
            _left = false;
            yield return Shot("card-C11-after-a-kill", 0.05f);
            Check("cards 54", "C11: the player on the ground shoots the long gun, and the kill gives him time", Me.Primary.Magazine < rounds && !Alive(victim) && Me.BleedoutLeft > left - 3f,
                new Map { ["rounds"] = rounds, ["then"] = Me.Primary.Magazine, ["bleeding before"] = left, ["after"] = Me.BleedoutLeft, ["dead"] = !Alive(victim) });
            _turn = Vector2.zero;
            LetGo();
            Restore(_me);
            OnlyThisCard(0, CardId.None);
            SendAway(0);
            Place(1, Ahead(3f, -1f), _roomYaw + 90f);
            Place(2, Ahead(3f, 1.4f), _roomYaw + 90f);
            OnlyThisCard(1, CardId.C11);
            yield return Seconds(0.3f);
            Hurt(1, 1000);
            Hurt(2, 1000);
            TakeTheCamera();
            yield return Seconds(1.6f);
            LookFrom(Ahead(0f) + Vector3.up * 1.5f, Ahead(3f, 0.2f) + Vector3.up * 0.3f);
            yield return Shot("card-C11-beside-the-pistol", 0.1f);
            Vector3 gunner = View.Survivor(1).Position;
            LookFrom(gunner + Facing(_roomYaw + 90f) * 2.4f + Vector3.up * 0.9f, gunner + Vector3.up * 0.35f);
            yield return Shot("card-C11-front", 0.1f);
            _orders[1].Buttons = CommandButtons.Fire;
            yield return Strip("card-C11-fire", 0.5f, () => LookFrom(gunner + Facing(_roomYaw) * -1.8f + Vector3.up * 1f, gunner + Vector3.up * 0.3f));
            _orders[1].Buttons = CommandButtons.None;
            GiveTheCameraBack();
            for (int id = 0; id < 3; id++) SendAway(id);
            OnlyThisCard(1, CardId.None);
            yield return StashOnTheHud();
        }

        /// <summary>D7: three things more in the stage, each with a sign, a warning in its prompt, and a call when it is taken.</summary>
        private IEnumerator StashOnTheHud()
        {
            Sim.Context.Cards.Give(0, CardId.D7);
            GiveBack();
            yield return Seconds(0.3f);
            int[] stash = Enumerable.Range(0, View.PickupCount).Where(i => View.Cards.Team.IsStashed(i) && View.Pickup(i).Available).ToArray();
            _here["stash"] = stash.Select(i => (object)(View.Pickup(i).Kind + " " + View.Pickup(i).Position)).ToList();
            Check("cards 54", "D7 puts things on places that were empty", stash.Length > 0 && stash.Length <= 3, stash.Length);
            int n = 0;
            foreach (int item in stash)
            {
                n++;
                Vector3 at = View.Pickup(item).Position;
                if (SeeFrom(at + Vector3.up * 0.15f, 7f, out Vector3 away))
                {
                    Put(_me, new Vector3(away.x, at.y, away.z));
                    yield return FacePoint(at + Vector3.up * 0.2f);
                    yield return Shot("card-D7-" + n + "-from-7m", 0.4f);
                }
                if (!StandBeside(at, 1.1f, out Vector3 beside)) continue;
                Restore(_me);
                Sim.Context.Survivors[_me].Medkits = 0;
                Sim.Context.Survivors[_me].Primary.Reserve = 5;
                Put(_me, beside);
                yield return FacePoint(at);
                string prompt = UiText.Prompt(InteractKind.Pickup, item, View);
                yield return Tells("D7 " + n + ", in front of it", prompt, 1f);
                Check("cards 54", "D7 " + n + ": the prompt warns of the zombies", Plain(prompt).Contains(Word("gọi zombie", "calls zombies")), prompt);
                FitsWith("D7 " + n);
                yield return Shot("card-D7-" + n + "-prompt", 0.2f);
                int from = _events.Count;
                yield return Tap(Key.E);
                yield return Seconds(0.1f);
                if (!First(GameplayEventType.StashTaken, from, out GameplayEvent taken))
                {
                    Check("cards 54", "D7 " + n + ": E takes it", false, Describe());
                    continue;
                }
                yield return Tells("D7 " + n + ", taken", UiText.NoticeStash(0, 0, taken.Amount));
                if (n == 1) yield return Shot("card-D7-taken", 0.1f);
            }
            NoTeamCards();
        }

        /// <summary>D4, D6 and D8 around a stand of the quick match: the bell on the way, the bell of a wave, the loudspeaker, the free rounds.</summary>
        private IEnumerator TeamCardsAtTheStand()
        {
            yield return Fresh(5, quietBots: true, noZombies: true);
            for (int id = 0; id < 6; id++) TakeWhatIsOpen(id);
            for (int id = 0; id < 6; id++) Deal(id, 0u, default);
            for (int id = 1; id < 6; id++) SendAway(id);
            LongestWay(20f);
            Put(_me, _room);
            Sim.Context.Cards.Give(0, CardId.D4);
            GiveBack();
            int from = _events.Count;
            yield return Advance(300f, () => { Restore(_me); return Count(GameplayEventType.BellRung, from) > 0; }, 6);
            if (First(GameplayEventType.BellRung, from, out GameplayEvent bell))
            {
                yield return Tells("D4 on the way", UiText.AlertBell(Mathf.CeilToInt(bell.Value), bell.Param2), 0.6f);
                yield return FacePoint(bell.Position + Vector3.up);
                yield return Shot("card-D4-toward", 0.1f);
                FitsWith("D4 on the way");
                yield return Face(YawTo(Me.Position, bell.Position) + 150f);
                yield return Shot("card-D4-away", 0.1f);
                _here["bell on the way"] = new Map { ["seconds"] = bell.Value, ["sides"] = bell.Param2, ["zombies"] = bell.Amount };
                Check("cards 54", "D4: a bell on the way rings eight seconds before the horde", Close(bell.Value, 8f, 0.1f), bell.Value);
            }
            else Check("cards 54", "D4: a bell rings before a horde", false, "no horde within five minutes");

            // The stand, with all three.
            Restore(_me);
            Sim.Context.Cards.Give(0, CardId.D6);
            Sim.Context.Cards.Give(0, CardId.D8);
            yield return Seconds(1.2f);
            from = _events.Count;
            yield return CallRescue();
            yield return Seconds(0.3f);
            TeamCardState team = View.Cards.Team;
            Check("cards 54", "D8: the first twenty seconds of the stand cost no spare rounds", team.SpreeLeft > 15f, team.SpreeLeft);
            Check("cards 54", "D6: there is a loudspeaker at the stand", team.Horn == HornMode.Ready, team.Horn);
            FitsWith("a stand with three team cards");
            yield return Shot("card-D8-first-seconds", 0.1f);
            int reserve = Me.Primary.Reserve;
            Sim.Context.Survivors[_me].Primary.Magazine = 3;
            yield return Tap(Key.R);
            yield return Try(() => !Me.Reloading && Me.Primary.Magazine > 3, 6f, (ok, s) => { });
            Check("cards 54", "D8: a reload with R takes nothing from the reserve", Me.Primary.Reserve == reserve && Me.Primary.Magazine > 3, new Map { ["before"] = reserve, ["after"] = Me.Primary.Reserve, ["magazine"] = Me.Primary.Magazine });
            if (team.Horn == HornMode.Ready)
            {
                Vector3 horn = team.HornPlace;
                if (SeeFrom(horn + Vector3.up * 0.8f, 5f, out Vector3 away))
                {
                    Put(_me, new Vector3(away.x, horn.y, away.z));
                    yield return FacePoint(horn + Vector3.up * 0.8f);
                    yield return Shot("card-D6-ready", 0.3f);
                }
                yield return AtTheHorn(horn, from);
            }

            // The next wave: how long before it does the bell of a stand ring?
            from = _events.Count;
            yield return Advance(90f, () => { Restore(_me); return Count(GameplayEventType.BellRung, from) > 0; }, 6);
            if (First(GameplayEventType.BellRung, from, out GameplayEvent wave))
            {
                _here["bell of a wave"] = new Map { ["seconds"] = wave.Value, ["sides"] = wave.Param2, ["zombies"] = wave.Amount };
                yield return Seconds(0.2f);
                yield return Shot("card-D4-at-the-stand", 0.1f);
                // The director of the hordes looks twice a second.
                Check("cards 54", "D4: the bell of a wave at the stand rings eight seconds before it as well", wave.Value > 7.4f && wave.Value < 8.1f, wave.Value);
            }
            else Check("cards 54", "D4: a bell rings before a wave of the stand", false, "no bell within 90 s of the stand");
        }

        private IEnumerator AtTheHorn(Vector3 horn, int from)
        {
            if (!StandBeside(horn, 1.1f, out Vector3 beside))
            {
                Check("cards 54", "D6: somebody can stand beside the loudspeaker", false, horn);
                yield break;
            }
            Restore(_me);
            Put(_me, beside);
            yield return FacePoint(horn + Vector3.up * 0.6f);
            yield return Tells("D6, in front of it", UiText.StartHorn, 1f);
            yield return Shot("card-D6-prompt", 0.2f);
            yield return Tap(Key.E);
            yield return Seconds(0.15f);
            Check("cards 54", "D6: one press of E starts it", Count(GameplayEventType.HornStarted, from) == 1 && View.Cards.Team.Horn == HornMode.Playing, View.Cards.Team.Horn);
            yield return Tells("D6, started", UiText.NoticeHorn(0, 0));
            Check("cards 54", "D6: its music plays", Playing("Lure_Music").Count > 0, Playing(""));
            FitsWith("D6, playing");
            yield return Shot("card-D6-playing", 0.3f);
            float hornSeconds = View.Config.Cards.hornSeconds;
            float played = -1f;
            yield return Try(() => View.Cards.Team.Horn == HornMode.Spent, hornSeconds + 2f, (ok, s) => played = ok ? s : -1f);
            yield return Shot("card-D6-spent", 0.8f);
            Check("cards 54", "D6: after its twelve seconds it is silent and has no prompt any more", played >= 0f && Playing("Lure_Music").Count == 0 && !HudSays(UiText.StartHorn), new Map { ["played"] = played, ["still"] = Playing("Lure_Music"), ["hud"] = HudTexts() });
        }
    }
}
#endif
