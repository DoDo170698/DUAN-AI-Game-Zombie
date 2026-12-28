using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace GameZombie.Client
{
    [Serializable]
    public sealed class WalkthroughGate
    {
        public int id;
        /// <summary>Furthest the player got while walking into the gate, minus the gate's own position. Negative = held back.</summary>
        public float reachClosed, reachOpening;
        public float activatedAt, openedAt, passedAt;
    }

    [Serializable]
    public sealed class WalkthroughReport
    {
        public bool completed;
        public string failure = "";
        public string result, lossReason;
        public float seconds;
        public List<WalkthroughGate> gates = new List<WalkthroughGate>();
        public List<string> reached = new List<string>();
        public int kills, headshots, shotsFired, shotsHit, timesDowned, finalHealth, escaped;
        public int zombiesAlerted, damageTaken, errors;
        public ulong seed;
    }

    /// <summary>
    /// Plays the level through a virtual keyboard and mouse, so the whole path from key press to command is exercised. It
    /// reads the same view a player sees and has no other way into the match. Started by -gz-walkthrough. With -gz-stage a bot
    /// plays instead, whatever the stage asks for, and this only takes the pictures and writes the report.
    /// </summary>
    public sealed class WalkthroughDriver : MonoBehaviour
    {
        private const float LegTimeout = 120f, MatchTimeout = 900f;
        private const float TossNear = 7f, TossFar = 16f, TossHold = 0.7f, TossPause = 4f;
        private const float FireRange = 28f, StopRange = 7f, ShoveRange = 1.6f, AimRange = 9f;

        private readonly HashSet<Key> _keys = new HashSet<Key>();
        private readonly Vector3[] _corners = new Vector3[64];
        private readonly WalkthroughReport _report = new WalkthroughReport();
        private MatchSession _session;
        private MatchRunner _runner;
        private AutomationOptions _options;
        /// <summary>Null unless -gz-camera has a file, which may want keys pressed.</summary>
        private FilmCamera _film;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private NavMeshPath _path;
        private Vector3 _lastPosition;
        private Vector2 _turn, _lastTurn;
        private float _toss = -TossPause;
        private float _pathAge, _stillTime, _legTime, _tapPause;
        private int _cornerCount, _corner, _combatShots, _aimedShots, _reloadShots, _shoveShots, _fireShots, _bossShots;
        private bool _tap, _failed, _aim, _clicks, _filmed;
        private InputSettings.BackgroundBehavior _background;

        private IMatchView View => _runner.View;

        public void Begin(MatchSession session, AutomationOptions options)
        {
            _session = session;
            _runner = session.Runner;
            _options = options;
            _filmed = options.FilmFolder != null;
            TryGetComponent(out _film);
            _runner.GameplayEventRaised += OnGameplayEvent;
            Application.logMessageReceived += OnLog;
            if (options.ShotsFolder != null) Directory.CreateDirectory(options.ShotsFolder);
            for (int i = 0; i < View.GateCount; i++) _report.gates.Add(new WalkthroughGate { id = i });
            if (options.RidesAlong)
            {
                StartCoroutine(Ride());
                return;
            }
            _path = new NavMeshPath();
            // The window need not have focus, and the real mouse must not steer.
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            _keyboard = InputSystem.AddDevice<Keyboard>("WalkthroughKeyboard");
            _mouse = InputSystem.AddDevice<Mouse>("WalkthroughMouse");
            session.Controls.RestrictTo(_keyboard, _mouse);
            StartCoroutine(Play());
        }

        private void OnDestroy()
        {
            if (_runner == null) return;
            _runner.GameplayEventRaised -= OnGameplayEvent;
            Application.logMessageReceived -= OnLog;
            if (_keyboard == null) return;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _background;
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Log && type != LogType.Warning) _report.errors++;
        }

        private void OnGameplayEvent(GameplayEvent e)
        {
            if (e.ActorId == MatchSession.PlayerId) PhotographGun(e.Type);
            if (_options.RidesAlong) PhotographStage(e);
            if (e.Type == GameplayEventType.ZombieAlerted) _report.zombiesAlerted++;
            else if (e.Type == GameplayEventType.SurvivorDamaged && e.TargetId == MatchSession.PlayerId) _report.damageTaken += e.Amount;
            else if (e.Type == GameplayEventType.GateOpened) _report.gates[e.TargetId].openedAt = View.Match.Elapsed;
            else if (e.Type == GameplayEventType.GateActivated) _report.gates[e.TargetId].activatedAt = View.Match.Elapsed;
            else if (e.ActorId == MatchSession.PlayerId && (e.Type == GameplayEventType.ZombieHit || e.Type == GameplayEventType.ZombieKilled))
            {
                bool aimed = View.Survivor(MatchSession.PlayerId).AdsProgress > 0.95f;
                if (aimed && _aimedShots < 4) Shoot("combat-aimed-" + ++_aimedShots);
                else if (!aimed && _combatShots < 4) Shoot("combat-" + ++_combatShots);
            }
        }

        /// <summary>The moments a stage is remembered by, once each; those of the boss every time.</summary>
        private void PhotographStage(in GameplayEvent e)
        {
            switch (e.Type)
            {
                case GameplayEventType.StageHoldStarted: StartCoroutine(Later("stage-hold", 8f)); break;
                case GameplayEventType.SafeDoorOpened: StartCoroutine(Later("stage-door", 1f)); break;
                case GameplayEventType.RouteVoteStarted: StartCoroutine(Later("stage-room", 1.2f)); break;
                case GameplayEventType.BossArrived: StartCoroutine(Later("boss-arrives", 1.5f)); break;
                case GameplayEventType.BossWaveWindup when _bossShots < 12: StartCoroutine(Later("boss-wave-" + ++_bossShots, 0.4f)); break;
                case GameplayEventType.BossShorted when _bossShots < 12: StartCoroutine(Later("boss-shorted-" + ++_bossShots, 1f)); break;
            }
        }

        private IEnumerator Later(string label, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            Shoot(label);
        }

        /// <summary>A bot plays; the match goes on without the player as it would for a real one, up to the results.</summary>
        private IEnumerator Ride()
        {
            yield return new WaitForSeconds(1.5f);
            Shoot("1-start");
            while (View.Match.Phase != MatchPhase.Ended && View.Match.Elapsed <= MatchTimeout) yield return null;
            if (View.Match.Phase != MatchPhase.Ended) Fail("the match took too long");
            else if (View.Match.Result == MatchResult.Lost) Fail("the match was lost");
            Shoot("9-end");
            if (_filmed) yield return new WaitForSeconds(View.Match.Result == MatchResult.StageCleared ? 1.5f : 6f);
            // A picture is only written at the end of its frame.
            yield return null;
            yield return null;
            Finish();
        }

        /// <summary>Pictures of what the hands do: the first reload, shoves and the first run.</summary>
        private void PhotographGun(GameplayEventType type)
        {
            if (_options.ShotsFolder == null) return;
            if (type == GameplayEventType.ReloadStarted && _reloadShots++ < 2) StartCoroutine(Series("reload-" + _reloadShots, 0.28f, 6));
            else if (type == GameplayEventType.Shoved && _shoveShots++ < 2) StartCoroutine(Series("shove-" + _shoveShots, 0.09f, 3));
            else if (type == GameplayEventType.ShotFired && _fireShots < 3 && View.Match.Elapsed > 6f && ++_fireShots > 0) StartCoroutine(Series("fire-" + _fireShots, 0f, 4));
        }

        private IEnumerator Series(string label, float pause, int count)
        {
            for (int i = 1; i <= count; i++)
            {
                Shoot(label + "-" + i);
                yield return pause > 0f ? new WaitForSeconds(pause) : null;
            }
        }

        private IEnumerator Play()
        {
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) yield return null;
            Shoot("1-start");
            yield return TakeCard();
            for (int i = 0; i < View.Level.Route.Count && !_failed; i++)
            {
                RouteNode node = View.Level.Route[i];
                yield return WalkTo(node.Position, "W" + (i + 1), node.Interact == InteractKind.CallRescue ? View.Level.RadioPosition : (Vector3?)null);
                if (_failed) break;
                if (node.Interact == InteractKind.OpenGate) yield return PassGate(node);
                else if (node.Interact == InteractKind.CallRescue)
                {
                    yield return Hold(View.Level.RadioPosition, () => View.Match.Phase == MatchPhase.Holdout, "call the rescue");
                }
            }
            if (!_failed) yield return HoldOut();
            // The results stay on the film for a while.
            if (_filmed) yield return new WaitForSeconds(6f);
            Finish();
        }

        /// <summary>Everybody starts with three cards on offer. Opens the board, takes the first, and must still hold the same gun.</summary>
        private IEnumerator TakeCard()
        {
            uint Owned() => View.Cards.Hand(MatchSession.PlayerId).Owned;
            if (View.Cards.Hand(MatchSession.PlayerId).Turns == 0) yield break;
            WeaponSlot gun = View.Survivor(MatchSession.PlayerId).Active;
            bool shot = false;
            float takenFor = 0f;
            for (float t = 0f; takenFor < 0.2f; t += Time.deltaTime)
            {
                if (t > 5f)
                {
                    Fail("could not take a card");
                    break;
                }
                if (Owned() != 0u) takenFor += Time.deltaTime;
                _keys.Clear();
                _keys.Add(Key.Tab);
                // Time to look at them first.
                if (t > (_filmed ? 2.5f : 0.6f) && Owned() == 0u) Tap(Key.Digit1);
                else if (t > 0.4f && !shot)
                {
                    shot = true;
                    Shoot("1-cards");
                }
                Send(false);
                yield return null;
            }
            Shoot("1-card-taken");
            _keys.Clear();
            Send(false);
            yield return null;
            if (View.Survivor(MatchSession.PlayerId).Active != gun) Fail("taking a card switched the gun");
        }

        private IEnumerator PassGate(RouteNode node)
        {
            int id = node.TargetId;
            GateDef gate = View.Level.Gates[id];
            WalkthroughGate result = _report.gates[id];
            Vector3 front = gate.Center + Vector3.back * 4f;
            front.y = 0f;
            yield return WalkTo(front, "front of gate " + (id + 1));
            if (_failed) yield break;
            if (!_filmed)
            {
                yield return Photograph((id == 0 ? "2" : "3") + "-gate" + (id + 1) + "-closed", gate.Center);
                yield return Push(gate, reach => result.reachClosed = reach);
            }
            yield return WalkTo(node.Position, "switch " + (id + 1), gate.SwitchPosition);
            yield return Hold(gate.SwitchPosition, () => View.Gate(id).Mode != GateMode.Closed, "open gate " + (id + 1));
            yield return WalkTo(front, "front of gate " + (id + 1));
            if (!_filmed) yield return Push(gate, reach => result.reachOpening = reach);
            Shoot((id == 0 ? "2" : "3") + "-gate" + (id + 1) + "-opening");
            for (float waited = 0f; !GateRules.LetsWalk(View, id) && !_failed; waited += Time.deltaTime)
            {
                if (waited > LegTimeout) Fail("gate " + (id + 1) + " never opened");
                Step(null, gate.Center + Vector3.back * 8f + Vector3.up * -0.5f);
                yield return null;
            }
            Vector3 beyond = gate.Center + Vector3.forward * 3f;
            beyond.y = 0f;
            yield return WalkTo(beyond, "through gate " + (id + 1));
            if (_failed) yield break;
            result.passedAt = View.Match.Elapsed;
            if (!_filmed) yield return Photograph((id == 0 ? "2" : "4") + "-gate" + (id + 1) + "-behind", gate.Center + Vector3.forward * 20f);
        }

        /// <summary>Turns to a point once nothing threatens, then takes a picture.</summary>
        private IEnumerator Photograph(string label, Vector3 lookAt)
        {
            for (float calm = 0f, waited = 0f; calm < 0.8f && waited < 10f && !_failed; waited += Time.deltaTime)
            {
                calm = NearestVisible(View.Survivor(MatchSession.PlayerId), out _) < 0 ? calm + Time.deltaTime : 0f;
                Step(null, lookAt);
                yield return null;
            }
            Shoot(label);
        }

        /// <summary>Walks straight into the gate for two seconds without looking for a way.</summary>
        private IEnumerator Push(GateDef gate, Action<float> setReach)
        {
            float furthest = float.MinValue;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                Vector3 self = View.Survivor(MatchSession.PlayerId).Position;
                furthest = Mathf.Max(furthest, self.z);
                _keys.Clear();
                Look(new Vector3(self.x, 1.5f, gate.Center.z + 5f));
                _keys.Add(Key.W);
                Send(false);
                yield return null;
            }
            setReach(furthest - gate.Center.z);
        }

        private IEnumerator Hold(Vector3 point, Func<bool> done, string what)
        {
            float idle = 0f;
            for (float t = 0f; !done(); t += Time.deltaTime)
            {
                if (CheckFailed() || t > 30f)
                {
                    Fail("could not " + what);
                    yield break;
                }
                _keys.Clear();
                // Pressed while still turning, the key would go to whatever lies next to the target and stay used up.
                // It is also used up when a wounded teammate steps in between, so it is let go whenever nothing comes of it.
                idle = View.Survivor(MatchSession.PlayerId).Action != HoldAction.None || idle > 1.2f ? 0f : idle + Time.deltaTime;
                if (Look(point) < 4f && idle < 1f) _keys.Add(Key.E);
                Send(false);
                yield return null;
            }
            _keys.Clear();
            Send(false);
            yield return null;
        }

        private IEnumerator HoldOut()
        {
            yield return WalkTo(View.Level.RescueZoneCenter + new Vector3(0f, 0f, 1f), "rescue zone");
            bool shot = false;
            float started = View.Match.Elapsed;
            while (View.Match.Phase != MatchPhase.Ended && !_failed)
            {
                if (CheckFailed()) yield break;
                if (!shot && View.Match.Elapsed - started > 4f)
                {
                    shot = true;
                    Shoot("5-holdout");
                }
                // Look around slowly while nothing comes.
                float angle = View.Match.Elapsed * 0.4f;
                Vector3 self = View.Survivor(MatchSession.PlayerId).Position;
                Step(null, self + new Vector3(Mathf.Sin(angle) * 10f, 1.4f, Mathf.Cos(angle) * 10f));
                yield return null;
            }
        }

        /// <param name="use">What the walker wants to touch from there: it goes on until its hand reaches it.</param>
        private IEnumerator WalkTo(Vector3 goal, string label, Vector3? use = null)
        {
            _legTime = _stillTime = 0f;
            _pathAge = float.MaxValue;
            while (Flat(goal - View.Survivor(MatchSession.PlayerId).Position).magnitude > 0.6f || use.HasValue && !WithinReach(use.Value))
            {
                _legTime += Time.deltaTime;
                if (CheckFailed()) yield break;
                if (_legTime > LegTimeout)
                {
                    Fail("stuck on the way to " + label + " at " + View.Survivor(MatchSession.PlayerId).Position);
                    yield break;
                }
                Step(goal, null);
                yield return null;
            }
            _report.reached.Add(label);
        }

        private bool WithinReach(Vector3 point)
        {
            SurvivorConfig config = View.Config.Survivor;
            return SurvivorGeometry.ReachDistance(View.Survivor(MatchSession.PlayerId), point, config) < config.interactRange - 0.1f;
        }

        private bool CheckFailed()
        {
            if (View.Match.Phase == MatchPhase.Ended && View.Match.Result == MatchResult.Lost) Fail("the match was lost");
            else if (View.Survivor(MatchSession.PlayerId).Life == LifeState.Dead) Fail("the player died");
            else if (View.Match.Elapsed > MatchTimeout) Fail("the match took too long");
            return _failed;
        }

        private void Fail(string why)
        {
            if (_failed) return;
            _failed = true;
            _report.failure = why;
        }

        /// <summary>One frame of play: fight what is close, otherwise walk to the goal or look around.</summary>
        private void Step(Vector3? goal, Vector3? lookAt)
        {
            _keys.Clear();
            ref readonly SurvivorState self = ref View.Survivor(MatchSession.PlayerId);
            int threat = NearestVisible(self, out float distance);
            bool fire = false;
            WeaponState weapon = self.Held;
            WeaponConfig held = View.Config.Weapons[(int)weapon.Id];
            _aim = threat >= 0 && distance > AimRange && !held.IsMelee;
            if (Tosses(self, threat, distance)) _keys.Add(Key.G);
            else if (threat >= 0)
            {
                Vector3 target = View.Zombies.Get(threat).Position + Vector3.up * 1.25f;
                fire = Look(target) < Mathf.Max(1.2f, 14f / Mathf.Max(1f, distance));
                if (distance < ShoveRange && self.ShoveCooldown <= 0f) Tap(Key.F);
            }
            else if (goal == null && lookAt.HasValue) Look(lookAt.Value);

            if (_options.Weapon == WeaponId.Pistol && self.Active != WeaponSlot.Pistol) Tap(Key.Digit2);
            if (threat < 0 && !self.Reloading && weapon.Magazine < held.magazineSize / 2 && CardRules.MayReload(View, MatchSession.PlayerId)) Tap(Key.R);
            if (threat < 0 && self.Health <= 50 && self.Medkits > 0) _keys.Add(Key.Digit4);
            else if (goal.HasValue && (threat < 0 || distance > StopRange)) Walk(self, goal.Value, threat < 0);
            Send(fire);
        }

        /// <summary>Holds the hand up towards the threat for a moment and lets go; then the gun is due again.</summary>
        private bool Tosses(in SurvivorState self, int threat, float distance)
        {
            if (_toss < 0f) _toss = Mathf.Min(0f, _toss + Time.deltaTime);
            if (self.Throwables == 0 || threat < 0 || _toss < 0f || _toss == 0f && (distance < TossNear || distance > TossFar)) return false;
            Vector3 eye = SurvivorGeometry.EyePosition(self, View.Config.Survivor), way = Flat(View.Zombies.Get(threat).Position - eye);
            Look(eye + Quaternion.AngleAxis(TossPitch(way.magnitude), Vector3.Cross(Vector3.up, way)) * way.normalized * 10f);
            _toss += Time.deltaTime;
            if (_toss < TossHold) return true;
            _toss = -TossPause;
            return false;
        }

        /// <summary>Degrees down from level at which it lands so far away on flat ground.</summary>
        private float TossPitch(float distance)
        {
            GearConfig gear = View.Config.Gear;
            float best = 0f, miss = float.MaxValue;
            for (float pitch = -30f; pitch <= 30f; pitch += 2f)
            {
                Vector3 v = ThrowPath.Velocity(0f, pitch, gear);
                float lands = v.z * (v.y + Mathf.Sqrt(v.y * v.y + 2f * gear.throwGravity * View.Config.Survivor.eyeHeight)) / gear.throwGravity;
                if (Mathf.Abs(lands - distance) >= miss) continue;
                miss = Mathf.Abs(lands - distance);
                best = pitch;
            }
            return best;
        }

        private void Walk(in SurvivorState self, Vector3 goal, bool turn)
        {
            _pathAge += Time.deltaTime;
            if (_pathAge > 0.5f)
            {
                _pathAge = 0f;
                int mask = NavMesh.AllAreas;
                for (int i = 0; i < View.GateCount; i++)
                    if (!GateRules.LetsWalk(View, i)) mask &= ~(1 << NavMesh.GetAreaFromName("Gate" + (i + 1)));
                NavMesh.SamplePosition(self.Position, out NavMeshHit from, 2f, mask);
                NavMesh.SamplePosition(goal, out NavMeshHit to, 2f, mask);
                NavMesh.CalculatePath(from.position, to.position, mask, _path);
                _cornerCount = _path.GetCornersNonAlloc(_corners);
                _corner = Mathf.Min(1, _cornerCount - 1);
            }
            if (_cornerCount == 0) return;
            while (_corner < _cornerCount - 1 && Flat(_corners[_corner] - self.Position).magnitude < 0.5f) _corner++;
            Vector3 way = Flat(_corners[_corner] - self.Position);
            float off = 0f;
            if (turn) off = Look(self.Position + way.normalized * 5f + Vector3.up * 1.4f);
            Vector3 local = Quaternion.Euler(0f, -self.Yaw, 0f) * way.normalized;
            if (local.z > 0.35f) _keys.Add(Key.W);
            if (local.z < -0.35f) _keys.Add(Key.S);
            if (local.x > 0.35f) _keys.Add(Key.D);
            if (local.x < -0.35f) _keys.Add(Key.A);
            if (turn && off < 15f && way.magnitude > 4f) _keys.Add(Key.LeftShift);

            // Something low is in the way: hop over it.
            _stillTime = Flat(self.Position - _lastPosition).magnitude > 0.4f * Time.deltaTime ? 0f : _stillTime + Time.deltaTime;
            _lastPosition = self.Position;
            if (_stillTime > 1f) Tap(Key.Space);
        }

        private int NearestVisible(in SurvivorState self, out float distance)
        {
            Vector3 eye = SurvivorGeometry.EyePosition(self, View.Config.Survivor);
            int best = -1;
            distance = FireRange;
            for (int slot = 0; slot < View.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState zombie = ref View.Zombies.Get(slot);
                if (zombie.Mode == ZombieMode.Inactive) continue;
                float d = Vector3.Distance(zombie.Position, self.Position);
                if (d >= distance || Physics.Linecast(eye, zombie.Position + Vector3.up * 1.3f, GameLayers.WorldMask)) continue;
                distance = d;
                best = slot;
            }
            return best;
        }

        /// <summary>Moves the mouse toward a point and returns how many degrees are left.</summary>
        private float Look(Vector3 point)
        {
            ref readonly SurvivorState self = ref View.Survivor(MatchSession.PlayerId);
            Vector3 aim = point - SurvivorGeometry.EyePosition(self, View.Config.Survivor);
            float yaw = Mathf.DeltaAngle(self.Yaw + self.RecoilYaw, Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg);
            float pitch = -Mathf.Atan2(aim.y, Flat(aim).magnitude) * Mathf.Rad2Deg - self.Pitch - self.RecoilPitch;
            // On film the head turns like a person's: it gathers speed and slows down again.
            float most = (_filmed ? 260f : 420f) * Time.deltaTime, share = _filmed ? 0.14f : 0.35f;
            var wanted = new Vector2(Mathf.Clamp(yaw * share, -most, most), -Mathf.Clamp(pitch * share, -most, most));
            _turn = _filmed ? _lastTurn + Vector2.ClampMagnitude(wanted - _lastTurn, 22f * Time.deltaTime) : wanted;
            return Mathf.Max(Mathf.Abs(yaw), Mathf.Abs(pitch));
        }

        private void Tap(Key key)
        {
            if (_tap) _keys.Add(key);
        }

        private void Send(bool fire)
        {
            _tapPause += Time.deltaTime;
            if (_tapPause > 0.08f)
            {
                _tapPause = 0f;
                _tap = !_tap;
            }
            var keys = new KeyboardState();
            foreach (Key key in _keys) keys.Set(key, true);
            var mouse = new MouseState { delta = _turn / _session.DegreesPerPixel };
            if (fire) mouse = mouse.WithButton(MouseButton.Left);
            // One click brings the gun up and the next one takes it down. With something to throw in the hand a click would drop that.
            _clicks = !_clicks && !_keys.Contains(Key.G) && _aim != _session.SightsUp;
            if (_clicks) mouse = mouse.WithButton(MouseButton.Right);
            _aim = false;
            if (_film != null) _film.Press(ref keys, ref mouse);
            InputSystem.QueueStateEvent(_keyboard, keys);
            InputSystem.QueueStateEvent(_mouse, mouse);
            _lastTurn = _turn;
            _turn = Vector2.zero;
        }

        private void Shoot(string label)
        {
            if (_options.ShotsFolder != null) ScreenCapture.CaptureScreenshot(Path.Combine(_options.ShotsFolder, label + ".png"));
        }

        private void Finish()
        {
            ref readonly SurvivorState self = ref View.Survivor(MatchSession.PlayerId);
            _report.completed = !_failed && View.Match.Phase == MatchPhase.Ended;
            _report.result = View.Match.Result.ToString();
            _report.lossReason = View.Match.Reason.ToString();
            _report.seconds = View.Match.Elapsed;
            _report.kills = self.Stats.Kills;
            _report.headshots = self.Stats.Headshots;
            _report.shotsFired = self.Stats.ShotsFired;
            _report.shotsHit = self.Stats.ShotsHit;
            _report.timesDowned = self.Stats.TimesDowned;
            _report.finalHealth = self.Health;
            _report.escaped = View.Match.EscapedCount;
            _report.seed = View.Match.Seed;
            string json = JsonUtility.ToJson(_report, true);
            Debug.Log(json);
            if (_options.ReportPath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_options.ReportPath)));
                File.WriteAllText(_options.ReportPath, json);
            }
            Application.Quit(_report.completed && _report.errors == 0 ? 0 : 1);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
