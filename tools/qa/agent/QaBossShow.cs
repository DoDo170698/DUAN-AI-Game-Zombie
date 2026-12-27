#if QA_RUN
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
using UnityEngine.UIElements;

namespace GameZombie.Qa
{
    /// <summary>
    /// Bầu Sô in the last stage of a run as the player sees and hears him: call, arrival, whom he follows, circles, wave, open speaker,
    /// chorus, the end. The rules are in RogueBoss.cs; here everything is real time, keys, HUD, sound and pictures.
    /// </summary>
    public sealed partial class QaAgent
    {
        private static readonly FieldInfo HordeStates = typeof(ZombieHorde).GetField("_data", BindingFlags.Instance | BindingFlags.NonPublic);
        /// <summary>Where he is held for a picture, null when he may go where he wants.</summary>
        private (Vector3 At, float Yaw)? _pin;

        private BossState TheBoss => View.Boss.State;
        private ZombieState HisBody => View.Zombies.Get(TheBoss.Slot);
        private Vector3 HisSpeaker => BossSpeakers.Center(HisBody.Position, HisBody.Yaw, Mathf.Clamp(TheBoss.Stage, 1, 3) - 1);
        private CircleDef Ring(int id) => View.Level.Circles[id];

        private void HoldHim()
        {
            if (_pin == null || Sim == null || TheBoss.Act == BossAct.None || TheBoss.Act == BossAct.Dying) return;
            ref ZombieState body = ref ((HordeData)HordeStates.GetValue(Sim.Context.Horde)).States[TheBoss.Slot];
            body.Position = body.PrevPosition = _pin.Value.At;
            body.Yaw = _pin.Value.Yaw;
        }

        private static Vector3 OnTheFloor(Vector3 wanted) => NavMesh.SamplePosition(new Vector3(wanted.x, 0f, wanted.z), out NavMeshHit hit, 4f, NavMesh.AllAreas) ? hit.position : wanted;

        /// <summary>A stage of a run from its first step on, with keyboard and mouse in the hands of survivor 0.</summary>
        /// <summary>
        /// The zombies of the way count as fought. Since build 5.1 those a team ran past come to the stand first, and only the
        /// scenarios that are about that want to wait for them.
        /// </summary>
        private void TheWayIsClear()
        {
#if QA_BEHIND
            int stage = View.Run.State.StageCount > 0 ? View.Config.Run.stages[View.Run.State.Stage].wayZombies : View.Config.Boss.wayZombies;
            Sim.Context.Match.ZombiesKilled = Mathf.Max(Sim.Context.Match.ZombiesKilled, stage);
#endif
        }

        private IEnumerator PlayStage(RunCarry carry, ulong seed, bool quietBots, bool noZombies, bool safe, bool cleared = true)
        {
            yield return Into(carry);
            Runner.StartMatch(new MatchSetup { Seed = seed, HumanPrimary = WeaponId.Rifle, HumanSurvivorId = _me, Carry = carry, Debug = new DebugOptions { Invulnerable = safe } });
            GiveBack();
            PlugIn();
            Session.Controls.RestrictTo(Mine);
            Listen();
            Runner.TickCompleted += HoldHim;
            _pin = null;
            _noZombies = noZombies;
            if (quietBots) QuietBots();
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            if (Shell.Menu.Top is PauseScreen) Shell.Menu.CloseTop();
            yield return Ready();
            yield return Frames(3);
            if (cleared) TheWayIsClear();
        }

        /// <summary>Something that has just happened must be on the HUD at once (AC-25).</summary>
        private IEnumerator Says(string what, string text, float most = 1f)
        {
            float shown = -1f;
            yield return Try(() => HudSays(text), most, (ok, s) => shown = ok ? s : -1f);
            Check("boss UI", what + ": the HUD says \"" + text + "\"", shown >= 0f, shown >= 0f ? shown * 1000f : (object)HudTexts());
        }

        private void FitsNow(string what)
        {
            List<object> problems = TextProblems(Session.Hud.Root);
            Check("boss UI", what + ": every text fits, stays in the window and overlaps nothing", problems.Count == 0, problems);
        }

#if QA_BEHIND
        /// <summary>
        /// The call of a player who ran past everything: the HUD says before what it costs, the zombies come first and the boss after
        /// them. In every other scenario with him the way counts as cleared, see <see cref="TheWayIsClear"/>.
        /// </summary>
        private IEnumerator CallWithDebts()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            yield return PlayStage(new RunCarry { RunSeed = 5, Stage = (byte)(Stages - 1) }, 1, quietBots: true, noZombies: false, safe: true, cleared: false);
            DirectorConfig director = View.Config.Director;
            StandBeside(View.Level.RadioPosition, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(View.Level.RadioPosition);
            yield return Seconds(0.3f);
            int waves = LeftBehind.Waves(View);
            float later = waves * director.leftBehindWaveSeconds;
            string longer = Word("thủ thêm ", "") + UiText.Clock(Mathf.CeilToInt(later)) + Word(" vì bầy bị bỏ lại", " longer for the horde you skipped");
            Check("LB HUD", "at the radio stands how much longer the stand will be for those who ran past the zombies", waves > 0 && HudSays(longer), new Map { ["waves"] = waves, ["wanted"] = longer, ["hud"] = HudTexts() });
            FitsNow("the radio with zombies left behind");
            yield return Shot("behind-radio");
            int from = _events.Count;
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the call");
            LetGo();
            float called = View.Match.Elapsed;
            yield return Says("the call with zombies left behind", UiText.AlertBossCalledLeftBehind);
            bool Clock() => HudTexts().Any(t => t.StartsWith(Word("Bầu Sô tới sau", "Bầu Sô in"), StringComparison.Ordinal));
            float shown = -1f;
            yield return Try(Clock, 1f, (ok, s) => shown = ok ? s : -1f);
            Check("LB HUD", "the goal counts down to the boss", shown >= 0f, HudTexts());
            FitsNow("the clock before the boss");
            yield return Shot("behind-called", 0.6f);
            yield return Seconds(11f);
            yield return Shot("behind-horde");
            yield return Advance(later + director.leftBehindWaveSeconds, () => Count(GameplayEventType.BossArrived, from) > 0);
            float came = View.Match.Elapsed - called;
            Check("LB boss", "the boss comes when their time is over, four seconds later as always", Count(GameplayEventType.BossArrived, from) == 1 && Mathf.Abs(came - later - View.Config.Boss.arrivalDelaySeconds) < 1.3f, new Map { ["came after"] = came, ["waves"] = waves });
            yield return Seconds(1f);
            Check("LB HUD", "with him the clock is gone", !Clock(), HudTexts());
            GiveBack();
        }
#endif

        private IEnumerator BossInTheGame()
        {
            yield return Until(() => Shell != null && !Shell.IsLoading, LoadTimeout, "the game");
            if (!Shell.Config.Boss.enabled) throw new InvalidOperationException("The boss is switched off. Give -qa-set Boss.enabled=1 to try him all the same.");
            yield return PlayStage(new RunCarry { RunSeed = 5, Stage = (byte)(Stages - 1) }, 1, quietBots: true, noZombies: true, safe: true);
            LevelData level = View.Level;
            _here["scene"] = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            Check("boss UI", "before the call nothing of him is on the HUD, and the goal is the radio", !HudSays("Bầu Sô") && HudSays(UiText.Objective(Goal.Radio)), HudTexts());

            // The call ----------------------------------------------------------------------------------------------------------
            StandBeside(level.RadioPosition, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(level.RadioPosition);
            int from = _events.Count;
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the call");
            LetGo();
            yield return Says("the call", UiText.AlertBossCalled);
            yield return Says("the call", UiText.Objective(Goal.BossComes));
            FitsNow("the call");
            yield return Shot("boss-called");
            yield return Until(() => Count(GameplayEventType.BossArrived, from) > 0, 15f, "the arrival of the boss");
            yield return Says("the arrival", UiText.AlertBossHere);
            BossPanel panel = Session.Hud.Root.Query<BossPanel>().First();
            Check("boss UI", "with him comes a bar with his name, his three speakers and the three circles", panel != null && Shown(panel), panel != null);
            yield return Until(() => TheBoss.Act == BossAct.Roaming, 10f, "the boss to walk");
            yield return Says("he walks", UiText.Objective(Goal.BossLure), 0.3f);
            FitsNow("he walks");
            yield return Shot("boss-bar", 0.5f);
            Vector3 entrance = HisBody.Position;

            // Whom he follows ------------------------------------------------------------------------------------------------------
            Vector3 yard = OnTheFloor((Ring(0).Center + Ring(1).Center + Ring(2).Center) / 3f);
            FindRoom(yard, 10f, 26f, out _room, out _roomYaw);
            float free = Free(_room, _roomYaw, 26f, GateMask());
            _here["the longest free way in the yard"] = free;
            Vector3 far = OnTheFloor(_room + Facing(_roomYaw) * Mathf.Min(free - 0.5f, 25f));
            _pin = (far, _roomYaw + 180f);
            Put(_me, _room);
            yield return Face(_roomYaw);
            yield return Tap(Key.T);
            float follows = -1f;
            yield return Try(() => TheBoss.LouderId == 0 && HudSays(UiText.Follows(0, 0)), 1f, (ok, s) => follows = ok ? s : -1f);
            Check("boss UI", "after a whistle the bar says that he goes after the player", follows >= 0f, new Map { ["after"] = follows, ["louder"] = TheBoss.LouderId, ["hud"] = HudTexts() });
            yield return Shot("boss-follows-you", 0.2f);
            yield return Face(_roomYaw + 180f);
            yield return Shot("boss-behind-you", 0.3f);

            // Near and far, from all sides --------------------------------------------------------------------------------------------
            TakeTheCamera();
            for (int id = 0; id < 6; id++) SendAway(id);
            Vector3 eye = _room + Vector3.up * 1.6f;
            foreach (float distance in new[] { 3f, 8f, 15f, Mathf.Min(25f, free - 0.5f) })
            {
                NoZombies();
                Vector3 at = OnTheFloor(_room + Facing(_roomYaw) * distance);
                _pin = (at, _roomYaw + 180f);
                // Is he different enough from ordinary ones beside him?
                if (distance > 4f) for (int i = 0; i < 4; i++) NewZombie(Ahead(distance + (i % 2) * 0.8f, (i < 2 ? -2f : 2f) * (1 + i % 2 * 0.6f)), _roomYaw + 180f, i);
                yield return Seconds(0.5f);
                LookFrom(eye, at + Vector3.up * 1.3f);
                yield return Shot("boss-" + Mathf.RoundToInt(distance) + "m", 0.3f);
                if (distance > 4f) continue;
                foreach (int angle in new[] { 90, 180, 270 })
                {
                    LookFrom(at + Facing(_roomYaw + 180f + angle) * 4.5f + Vector3.up * 1.7f, at + Vector3.up * 1.3f);
                    yield return Shot("boss-side" + angle, 0.15f);
                }
                LookFrom(at + Facing(_roomYaw + 180f) * 1.6f + Vector3.up * 1.8f, at + Vector3.up * 1.75f);
                yield return Shot("boss-face", 0.15f);
            }
            NoZombies();

            // The hint after a while without a circle ---------------------------------------------------------------------------------
            _pin = (entrance, HisBody.Yaw);
            GiveTheCameraBack();
            // SendAway has put a script in the place of the player.
            GiveBack();
            Put(_me, _room);
            Runner.SpeedMultiplier = 8f;
            float hinted = -1f;
            yield return Try(() => TheBoss.HintCircle >= 0, 15f, (ok, s) => hinted = ok ? s : -1f);
            Runner.SpeedMultiplier = 1f;
            Check("boss UI", "after a while without a circle the game points one out", hinted >= 0f, TheBoss.HintCircle);
            if (hinted >= 0f)
            {
                yield return FacePoint(Ring(TheBoss.HintCircle).Center + Vector3.up);
                yield return Shot("boss-hint", 0.4f);
                FitsNow("the hint");
            }

            // Circles --------------------------------------------------------------------------------------------------------------------
            Vector3 centre = Ring(0).Center, lever = Ring(0).SwitchPosition, over = centre - lever;
            over.y = 0f;
            Vector3 view = OnTheFloor(centre + over.normalized * 9f) + Vector3.up * 1.6f;
            if (Physics.Linecast(view, centre + Vector3.up * 0.3f, GameLayers.WorldMask) && SeeFrom(centre + Vector3.up * 0.3f, 9f, out Vector3 other)) view = other;
            yield return LookAtTheCircle("ready", view, centre);
            StandBeside(lever, 1f, out spot);
            Put(_me, spot);
            yield return FacePoint(lever);
            yield return Seconds(0.2f);
            string prompt = UiText.Prompt(InteractKind.ThrowSwitch, 0, View);
            Check("boss UI", "at a switch the HUD says \"" + prompt + "\"", HudSays(prompt), HudTexts());
            yield return Shot("boss-switch");
            from = _events.Count;
            Hold(Key.E);
            yield return Until(() => Count(GameplayEventType.SwitchThrown, from) > 0, 5f, "the switch");
            LetGo();
            yield return Says("a switch", UiText.NoticeSwitch(0, 0));
            yield return Says("a circle has power", UiText.Objective(Goal.BossLit), 0.3f);
            yield return Shot("boss-lit", 0.3f);
            FitsNow("a circle has power");
            yield return LookAtTheCircle("powered", view, centre);
            Runner.SpeedMultiplier = 6f;
            yield return Until(() => View.Boss.Circle(0).Mode == CircleMode.Cooling, 10f, "the circle to cool");
            Runner.SpeedMultiplier = 1f;
            yield return LookAtTheCircle("cooling", view, centre);

            // The wave --------------------------------------------------------------------------------------------------------------------
            Vector3 stands = OnTheFloor(_room + Facing(_roomYaw) * 9f);
            _pin = (stands, _roomYaw + 180f);
            Put(_me, OnTheFloor(stands - Facing(_roomYaw) * 5f));
            yield return Face(_roomYaw);
            from = _events.Count;
            for (float until = Now + 15f; Now < until && Count(GameplayEventType.BossWaveWindup, from) == 0;)
            {
                if (TheBoss.LouderId != 0) _keys.Add(Key.T);
                yield return Frames(3);
                _keys.Remove(Key.T);
                yield return Frames(3);
            }
            Vector3 before = Me.Position;
            float warned = Now, healthy = Me.Health;
            // In this scenario nobody can be hurt, and whoever cannot be hurt is not pushed either.
            Sim.Context.Debug.Invulnerable = false;
            Check("BT-05", "he winds up for his wave when somebody stands five metres in front of him", Count(GameplayEventType.BossWaveWindup, from) > 0, TheBoss.Act);
            yield return Shot("boss-wave-warning", 0.25f);
            yield return Until(() => Count(GameplayEventType.BossWave, from) > 0, 3f, "the wave");
            _here["seconds of warning"] = Now - warned;
            uint hit = Sim.Match.Tick;
            yield return Shot("boss-wave", 0.05f);
            // He flies for 0.4 s of the match, and a slow picture is not 0.4 s of the match.
            yield return Until(() => Sim.Match.Tick > hit + 48u, 8f, "the end of the push");
            Check("BT-05", "the wave hurts the player and throws him back", Flat(before, Me.Position) > 2f && Me.Health < healthy && Me.Life == LifeState.Healthy, new Map { ["metres"] = Flat(before, Me.Position), ["health"] = new Vector2(healthy, Me.Health) });
            Sim.Context.Debug.Invulnerable = true;
            yield return Shot("boss-after-the-wave");

            // Speaker by speaker ------------------------------------------------------------------------------------------------------------
            for (int speaker = 1; speaker <= BossConfig.Stages; speaker++)
            {
                for (int time = 1; time <= 3 && TheBoss.Stage == speaker && TheBoss.Act != BossAct.Dying && TheBoss.Act != BossAct.None; time++)
                    yield return ShortHim(speaker, time);
                if (speaker == BossConfig.Stages) break;
                Check("boss UI", "speaker " + speaker + " breaks", TheBoss.Stage == speaker + 1, new Map { ["stage"] = TheBoss.Stage, ["health"] = TheBoss.SpeakerHealth });
            }
            if (Count(GameplayEventType.SwitchBurnt) > 0)
            {
                int burnt = Enumerable.Range(0, View.Boss.CircleCount).FirstOrDefault(i => View.Boss.Circle(i).Mode == CircleMode.Burnt);
                Vector3 c = Ring(burnt).Center;
                Vector3 from9 = OnTheFloor(c + (c - Ring(burnt).SwitchPosition).normalized * 9f) + Vector3.up * 1.6f;
                yield return LookAtTheCircle("burnt", from9, c);
            }

            // The end ------------------------------------------------------------------------------------------------------------------------
            Check("BT-05", "with the third speaker he dies", Count(GameplayEventType.BossKilled) == 1, new Map { ["stage"] = TheBoss.Stage, ["act"] = TheBoss.Act });
            yield return Until(() => View.Match.Phase == MatchPhase.Boarding, 15f, "the bus after his death");
            yield return Shot("boss-bus-is-there", 0.5f);
            for (int id = 0; id < 6; id++) PutInZone(id, true);
            yield return Advance(40f);
            yield return ResultsPicture("boss-won", UiText.Won);
        }

        private IEnumerator LookAtTheCircle(string state, Vector3 eye, Vector3 centre)
        {
            Vector3 feet = Me.Position;
            TakeTheCamera();
            LookFrom(eye, centre + Vector3.up * 0.4f);
            yield return Shot("circle-" + state, 0.35f);
            GiveTheCameraBack();
            Put(_me, feet);
        }

        /// <summary>He stands in a circle, the player throws its switch, goes behind him and shoots.</summary>
        private IEnumerator ShortHim(int speaker, int time)
        {
            string name = "speaker " + speaker + ", time " + time;
            _pin = (OnTheFloor(_room + Facing(_roomYaw) * 20f), _roomYaw + 180f);
            Runner.SpeedMultiplier = 8f;
            int ring = -1;
            yield return Try(() => (ring = Enumerable.Range(0, View.Boss.CircleCount).Where(i => View.Boss.Circle(i).Mode == CircleMode.Ready).DefaultIfEmpty(-1).First()) >= 0, 20f, (ok, s) => { });
            Runner.SpeedMultiplier = 1f;
            if (ring < 0) throw new InvalidOperationException("No circle gets ready again.");
            Vector3 centre = OnTheFloor(Ring(ring).Center), lever = Ring(ring).SwitchPosition;
            StandBeside(lever, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(lever);
            int from = _events.Count;
            // He looks away from the switch, or his wave throws the player off it.
            _pin = (centre, Quaternion.LookRotation(Vector3.ProjectOnPlane(centre - lever, Vector3.up)).eulerAngles.y);
            if (time == 1 && speaker == 1)
            {
                // Whom he follows is to keep him there, and somebody else throws the switch.
                yield return Frames(2);
                yield return Says("he is in a circle", UiText.Objective(TheBoss.LouderId == 0 ? Goal.BossKeep : Goal.BossSwitch), 0.3f);
                yield return Shot("boss-in-the-circle");
            }
            Hold(Key.E);
            yield return Until(() => Count(GameplayEventType.BossShorted, from) > 0, 6f, "the boss to be shorted by " + name);
            LetGo();
            if (time == 1)
            {
                yield return Says(name + ", shorted", UiText.AlertBossShorted);
                yield return Says(name + ", shorted", UiText.Objective(Goal.BossShoot), 0.3f);
                FitsNow(name + ", shorted");
            }
            yield return Shot("boss-shorted-" + speaker + "-" + time);
            if (time == 1)
            {
                // As those see it who stand before him and beside him: which speaker is it?
                foreach ((string side, float angle) in new[] { ("front", 15f), ("side", 90f) })
                {
                    Put(_me, OnTheFloor(HisBody.Position + Facing(HisBody.Yaw + angle) * 6.5f));
                    yield return FacePoint(HisSpeaker);
                    yield return Shot("boss-open-speaker-" + side + "-" + speaker, 0.05f);
#if QA_NEXT
                    MarkedSpeaker(name + ", from the " + side);
#endif
                }
            }
            // From behind, where the speakers are.
            Vector3 behind = OnTheFloor(HisBody.Position - Facing(HisBody.Yaw) * 6f);
            Put(_me, behind);
            yield return FacePoint(HisSpeaker);
            yield return Shot("boss-open-speaker-" + speaker + "-" + time, 0.05f);
#if QA_NEXT
            MarkedSpeaker(name + ", from behind");
#endif
            int had = TheBoss.SpeakerHealth, stage = TheBoss.Stage;
            if (time == 1)
            {
                Sim.Context.Survivors[_me].Primary.Magazine = 30;
                _left = true;
                yield return Seconds(0.9f);
                _left = false;
                Check("BT-05", name + ": shots with the mouse at the open speaker take its health", TheBoss.SpeakerHealth < had || TheBoss.Stage != stage, new Map { ["before"] = had, ["after"] = TheBoss.SpeakerHealth });
                yield return Shot("boss-hit-" + speaker);
            }
            // The rest at once: what is left of the time belongs to the pictures.
            from = _events.Count;
            for (int i = 0; i < 80 && TheBoss.Act == BossAct.Shorted && TheBoss.Stage == stage; i++)
            {
                Sim.Damage.DamageZombie(new ZombieHandle(TheBoss.Slot, HisBody.Generation), new DamageInfo { Source = DamageSource.Survivor, SourceId = 0, Weapon = WeaponId.Rifle, Zone = HitZone.Part, Amount = 200, Point = HisSpeaker, Direction = Facing(HisBody.Yaw) });
                if (i % 8 == 7) yield return null;
            }
            yield return Frames(3);
            if (Count(GameplayEventType.BossSpeakerBroken, from) > 0 && stage < BossConfig.Stages)
            {
                yield return Says(name + ", it breaks", UiText.AlertSpeakerBroken(BossConfig.Stages - stage));
                yield return Shot("boss-broken-" + speaker, 0.3f);
                yield return Shot("boss-broken-" + speaker + "-later", 0.8f);
            }
            if (Count(GameplayEventType.BossKilled, from) > 0)
            {
                yield return Says("he dies", UiText.AlertBossDead);
                yield return Says("he dies", UiText.Objective(Goal.BossDown), 0.3f);
                for (int i = 1; i <= 3; i++) yield return Shot("boss-dies-" + i, 0.6f);
            }
        }

        // What he sounds like --------------------------------------------------------------------------------------------------------------

        /// <summary>Every sound of the fight at the moment it belongs to, and how loud the ones are that warn. Nobody listens here: only a person can say how it sounds.</summary>
        private IEnumerator BossSounds()
        {
            yield return PlayStage(new RunCarry { RunSeed = 5, Stage = (byte)(Stages - 1) }, 1, quietBots: true, noZombies: true, safe: true);
            Listen("boss");
            var map = new Map();
            _here["dB"] = map;
            var heardAt = new Dictionary<GameplayEventType, List<string>>();
            // The clip of an event has to sound within a tenth of a second.
            IEnumerator Watch(GameplayEventType type, string clip)
            {
                for (float until = Now + 0.12f; Now < until;)
                {
                    List<string> now = Playing(clip);
                    if (now.Count > 0)
                    {
                        if (!heardAt.TryGetValue(type, out List<string> list)) heardAt[type] = list = new List<string>();
                        list.AddRange(now);
                        yield break;
                    }
                    yield return null;
                }
            }
            var clips = new Dictionary<GameplayEventType, string>
            {
                [GameplayEventType.BossWaveWindup] = "Showman_WaveWindup", [GameplayEventType.BossWave] = "Showman_Wave_", [GameplayEventType.BossShorted] = "Showman_Short", [GameplayEventType.BossSpeakerBroken] = "Showman_SpeakerBreak",
                [GameplayEventType.BossKilled] = "Showman_Death", [GameplayEventType.BossChorus] = "Horde", [GameplayEventType.SwitchThrown] = "Circle", [GameplayEventType.SwitchBurnt] = "Circle"
            };
            var happened = new Dictionary<GameplayEventType, int>();
            Runner.GameplayEventRaised += e =>
            {
                if (!clips.TryGetValue(e.Type, out string clip)) return;
                happened[e.Type] = (happened.TryGetValue(e.Type, out int n) ? n : 0) + 1;
                StartCoroutine(Watch(e.Type, clip));
            };
            LevelData level = View.Level;
            float floor = 0f;
            StandBeside(level.RadioPosition, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return Seconds(2f);
            yield return Hear(map, "the yard before the call", 4f, null, h => floor = h.Mean);
            yield return FacePoint(level.RadioPosition);
            Hold(Key.E);
            yield return Until(() => View.Match.Phase == MatchPhase.Holdout, 10f, "the call");
            LetGo();
            yield return Until(() => TheBoss.Act == BossAct.Roaming, 20f, "the boss");
            Vector3 yard = OnTheFloor((Ring(0).Center + Ring(1).Center + Ring(2).Center) / 3f);
            FindRoom(yard, 10f, 26f, out _room, out _roomYaw);
            Put(_me, _room);
            yield return Face(_roomYaw + 180f);
            // His music tells how far he is, even behind the player.
            var music = new List<float>();
            foreach (float distance in new[] { 24f, 12f, 6f })
            {
                Vector3 at = OnTheFloor(_room + Facing(_roomYaw) * distance);
                _pin = (at, _roomYaw);
                yield return Seconds(1.5f);
                float loud = 0f;
                yield return Hear(map, "music, " + Mathf.RoundToInt(Flat(at, _room)) + " m behind the player", 3f, null, h => loud = h.Mean);
                music.Add(loud);
            }
            _here["music now"] = Playing("MUS_");
            Check("boss sound", "his music plays and gets louder as he comes nearer", Playing("MUS_Boss").Count > 0 && music[1] > music[0] + 1.5f && music[2] > music[0] + 1.5f, new Map { ["24, 12, 6 m"] = music, ["before the call"] = floor, ["clips"] = Playing("MUS_") });

            // The warning of the wave, behind the back of the player.
            _pin = (OnTheFloor(_room + Facing(_roomYaw) * 5f), _roomYaw + 180f);
            int from = _events.Count;
            float quiet = music[2];
            for (float until = Now + 15f; Now < until && Count(GameplayEventType.BossWaveWindup, from) == 0;)
            {
                if (TheBoss.LouderId != 0) _keys.Add(Key.T);
                yield return Frames(3);
                _keys.Remove(Key.T);
                yield return Frames(3);
            }
            Ear.Heard warning = default;
            yield return Hear(map, "the wave winds up behind the player", 0.6f, null, h => warning = h);
            Check("boss sound", "the wave can be heard coming without looking", Count(GameplayEventType.BossWaveWindup, from) > 0 && warning.Loudest > quiet + 3f, new Map { ["dB"] = warning.Loudest, ["his music alone"] = quiet });
            yield return Seconds(1f);

            for (int speaker = 1; speaker <= BossConfig.Stages; speaker++)
                for (int time = 1; time <= 3 && TheBoss.Stage == speaker && TheBoss.Act != BossAct.Dying && TheBoss.Act != BossAct.None; time++)
                {
                    yield return ShortHim(speaker, time + 1);
                    if (time == 1) map["music of stage " + speaker] = Playing("MUS_");
                }
            yield return Seconds(1f);
            foreach (KeyValuePair<GameplayEventType, string> sound in clips)
            {
                int times = happened.TryGetValue(sound.Key, out int n) ? n : 0, heard = heardAt.TryGetValue(sound.Key, out List<string> list) ? list.Count : 0;
                Check("boss sound", sound.Key + " is heard at once", times > 0 && heard >= times, new Map { ["happened"] = times, ["with its sound"] = heard, ["clips"] = list?.Distinct().ToList() });
            }
            Check("boss sound", "after his death his music is gone", Playing("MUS_Boss").Count == 0, Playing("MUS_"));
        }

        // What people say ------------------------------------------------------------------------------------------------------------------------

        private static readonly FieldInfo TeamMouth = typeof(BarkVoices).GetField("_team", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>What the subtitle says: the voice is always Vietnamese, the words are in the language of the player.</summary>
#if QA_LANG
        private static string Words(in VoiceBank.Line line) => line.Words;
#else
        private static string Words(in VoiceBank.Line line) => line.Text;
#endif

        /// <summary>The occasions of build 5.4. By name: a build from before them does not know them.</summary>
        private static readonly string[] NewOccasions = { "SeeCable", "CableCharge", "Shocked", "CableDead", "SeePorter", "PorterWindup", "BasketBroken", "BasketsGone", "Thrown", "PorterDead" };

        /// <summary>
        /// Every line of the voice bank: has a sound, a text the font can draw, and fits into one row of the subtitles. Then a real match:
        /// what is said is written, with the name of whoever says it, and the switches in the settings do what they say.
        /// </summary>
        private IEnumerator Barking()
        {
            yield return Fresh(3, quietBots: true, noZombies: true);
            var bank = (VoiceBank)Shell.Lines;
            var broken = new List<string>();
            var tall = new List<string>();
            var each = new SortedDictionary<string, int>(StringComparer.Ordinal);
            Subtitle Line(int i, uint serial) => new Subtitle { Serial = serial, Speaker = bank[i].Speaker, Text = Words(bank[i]), IsUp = true };
            float row = 0f;
            for (int i = 0; i < bank.Count; i++)
            {
                VoiceBank.Line line = bank[i];
                string who = line.Speaker.ToString();
                each[who] = (each.TryGetValue(who, out int n) ? n : 0) + 1;
                if (line.Clip == null) broken.Add(line.Id + ": no sound");
                else if (Mathf.Abs(line.Clip.length - line.Seconds) > 0.15f) broken.Add(line.Id + ": the sound takes " + line.Clip.length.ToString("0.00") + " s, the bank says " + line.Seconds.ToString("0.00"));
                string words = Words(line);
                if (string.IsNullOrWhiteSpace(line.Text)) broken.Add(line.Id + ": no words");
#if QA_LANG
                if (string.IsNullOrWhiteSpace(line.English)) broken.Add(line.Id + ": no English words");
#endif
                bool team = line.Speaker <= Speaker.S6;
                Session.Hud.StagedSpeech = team ? (Line(i, (uint)i + 1u), default(Subtitle)) : (default(Subtitle), Line(i, (uint)i + 1u));
                yield return null;
                yield return null;
                Label label = Labels(Session.Hud.Root).FirstOrDefault(l => l.text.EndsWith(words, StringComparison.Ordinal));
                if (label == null)
                {
                    broken.Add(line.Id + ": not on the HUD");
                    continue;
                }
                if (MissingLetters(label) is string missing) broken.Add(line.Id + ": the font has no " + missing);
                float height = label.worldBound.height;
                if (row == 0f || height < row) row = height;
                if (height > row * 1.5f || label.worldBound.width > Screen.width) tall.Add(line.Id + " (" + words.Length + " letters)");
            }
            Session.Hud.StagedSpeech = null;
            _here["lines"] = bank.Count;
            _here["lines of each"] = each.ToDictionary(p => p.Key, p => (object)p.Value);
            Check("NT barks", "every one of the " + bank.Count + " lines has a sound of the right length, words, and letters that the font can draw", broken.Count == 0, broken.Take(20).ToList());
            Check("NT barks", "every line fits into one row in this window", tall.Count == 0, tall.Take(20).ToList());
#if QA_CABLE
            var none = new List<string>();
            foreach (string occasion in NewOccasions)
                for (Speaker who = Speaker.S1; who <= Speaker.S6; who++)
                    if (!Enumerable.Range(0, bank.Count).Any(i => bank[i].Speaker == who && bank[i].Bark.ToString() == occasion && bank[i].Clip != null)) none.Add(who + " " + occasion);
            Check("NT barks", "each of the six has something to say on each of the ten occasions of the cable and the porter", none.Count == 0, none);
#endif

            // A real match: six bots, the player looks on.
            yield return Heard("said in a match", 100f, "", report => _here["said in a match"] = report);
#if QA_CABLE
            // The cable, then the porter: one after the other through a whole stretch of a match.
            foreach (SpecialKind kind in new[] { SpecialKind.Cable, SpecialKind.Porter })
            {
                Map talk = null;
                yield return Heard("said around the " + kind, 120f, "", report => _here["said around the " + kind] = talk = report, kind);
                var kinds = (Dictionary<string, int>)talk["occasions"];
                string first = "See" + kind;
                string[] others = NewOccasions.Where(o => o != first && kinds.ContainsKey(o) && (kind == SpecialKind.Cable) == (Array.IndexOf(NewOccasions, o) < 4)).ToArray();
                Check("NT barks", "the " + kind + ": somebody names it when it is seen, and at least two more things about it are said", kinds.ContainsKey(first) && others.Length >= 2, talk);
            }
#endif

            // The settings.
            Shell.Settings.Edit(s => s.subtitles = false);
            yield return Heard("subtitles off", 30f, "no words", null);
            Shell.Settings.Edit(s => { s.subtitles = true; s.teamTalk = TeamTalk.Off; });
            yield return Heard("team off", 30f, "no team", null);
            Shell.Settings.Edit(s => { s.teamTalk = TeamTalk.Full; s.speechVolume = 0; });
            yield return Heard("volume 0", 25f, "silent", null);
            Shell.Settings.Edit(s => s.speechVolume = 100);
        }

        /// <summary>A stretch of a match of six bots, and what was said in it.</summary>
        /// <param name="without">What the settings have switched off.</param>
        /// <param name="only">The one kind of special zombie that comes.</param>
        private IEnumerator Heard(string name, float seconds, string without, Action<Map> result, SpecialKind only = SpecialKind.None)
        {
            yield return Reload();
            var debug = new DebugOptions { Invulnerable = true };
#if QA_CABLE
            debug.OnlySpecial = only;
#endif
            Runner.StartMatch(new MatchSetup { Seed = 4, HumanPrimary = WeaponId.Rifle, AutoPlay = true, Debug = debug });
            _noZombies = false;
            yield return Until(() => !Shell.IsLoading, LoadTimeout, "the loading screen to go");
            yield return Ready();
            BarkVoices speech = Shell.Speech;
            object mouth = TeamMouth.GetValue(speech);
            var source = (AudioSource)mouth.GetType().GetField("Source").GetValue(mouth);
            var said = new List<object>();
            var wrong = new List<string>();
            var occasions = new Dictionary<string, int>();
            var bank = (VoiceBank)Shell.Lines;
            uint last = 0, lastOther = 0;
            int written = 0, sounding = 0, team = 0;
            float loudest = 0f;
            for (float until = Now + seconds; Now < until && View.Match.Phase != MatchPhase.Ended;)
            {
                Subtitle now = speech.Team, other = speech.Others;
                loudest = Mathf.Max(loudest, source.isPlaying ? source.volume : 0f);
                if (now.IsUp && now.Serial != last)
                {
                    last = now.Serial;
                    team++;
                    float shown = -1f, heard = -1f;
                    string text = UiText.Subtitle(now.Speaker, now.Text);
                    yield return Try(() => Labels(Session.Hud.Root).Any(l => l.text == text), 0.4f, (ok, s) => shown = ok ? s : -1f);
                    yield return Try(() => source.isPlaying, 0.4f, (ok, s) => heard = ok ? s : -1f);
                    written += shown >= 0f ? 1 : 0;
                    sounding += heard >= 0f ? 1 : 0;
                    int line = Enumerable.Range(0, bank.Count).Where(i => bank[i].Speaker == now.Speaker && Words(bank[i]) == now.Text).DefaultIfEmpty(-1).First();
                    string occasion = line < 0 ? "?" : bank[line].Bark.ToString();
                    occasions[occasion] = occasions.TryGetValue(occasion, out int times) ? times + 1 : 1;
                    said.Add(Mathf.RoundToInt(View.Match.Elapsed) + " s " + now.Speaker + " " + occasion + ": " + now.Text);
                    // Another line may have cut it off meanwhile, which is no fault.
                    if ((shown < 0f || heard < 0f) && speech.Team.Serial == now.Serial) wrong.Add(now.Text + (shown < 0f ? " not written" : "") + (heard < 0f ? " not heard" : ""));
                }
                if (other.IsUp && other.Serial != lastOther)
                {
                    lastOther = other.Serial;
                    said.Add(Mathf.RoundToInt(View.Match.Elapsed) + " s " + other.Speaker + ": " + other.Text);
                }
                yield return null;
            }
            var report = new Map { ["lines"] = said, ["occasions"] = occasions, ["of the team"] = team, ["written"] = written, ["heard"] = sounding, ["for seconds"] = View.Match.Elapsed };
            result?.Invoke(report);
            bool Written() => Labels(Session.Hud.Root).Any(l => l.text.Contains("</color> "));
            switch (without)
            {
                case "no words": Check("NT barks", name + ": nothing is written, but people still speak", team == 0 && !Written() && loudest > 0.05f, report); break;
                case "no team": Check("NT barks", name + ": nobody of the team says or writes anything", team == 0 && loudest < 0.01f, report); break;
                case "silent": Check("NT barks", name + ": nothing is heard, the words stay", loudest < 0.01f && team > 0, report); break;
                default:
                    Check("NT barks", name + ": what is said is written with a name and heard", team >= 5 && wrong.Count == 0, new Map { ["wrong"] = wrong, ["report"] = report });
                    yield return Shot("barks-match" + (only == SpecialKind.None ? "" : "-" + only));
                    break;
            }
        }
    }
}
#endif
