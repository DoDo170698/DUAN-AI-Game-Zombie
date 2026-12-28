using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GameZombie.Host;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Client
{
    /// <summary>
    /// Films a match from outside (-gz-camera): places the camera of the player where a <see cref="FilmScript"/> wants it, and
    /// writes down when each shot began and where everybody was. It reads the match and never answers it.
    /// </summary>
    // After the eyes of the player and the views for measuring, before everything that looks where the camera is.
    [DefaultExecutionOrder(-9)]
    internal sealed class FilmCamera : MonoBehaviour
    {
        private const float HurryUp = 6f, Ball = 0.28f, Chest = 1.2f, Together = 12f, NoteEvery = 0.5f, WaveReach = 25f;
        private static readonly Vector3 HandDegrees = new Vector3(0.32f, 0.4f, 0.22f), HandMetres = new Vector3(0.012f, 0.016f, 0.008f);

        /// <summary>Something the camera follows, a little behind it.</summary>
        private struct Anchor
        {
            public Vector3 Place;
            public float Yaw;
            /// <summary>The zombie or survivor that was chosen when the shot began, so that it never jumps to another one. -1 before that.</summary>
            public int Held;
            public ushort Generation;
        }

        private MatchRunner _runner;
        private Camera _camera;
        private FilmScript _script;
        private FilmRecorder _recorder;
        private StreamWriter _notes;
        private string _folder;
        private bool _rolling, _slowed, _filmedByView;
        private float _clock, _nextNote, _swing, _free, _kick, _sharp;
        private Anchor _on, _aim;
        private Vector3 _team, _teamWay, _eventPlace;
        private float _teamYaw;
        private bool _teamSeen;
        private DepthOfField _lens;
        private VolumeProfile _profile;
        private readonly List<Light> _lights = new List<Light>();

        /// <summary>False when the player's own eyes film.</summary>
        public bool Flies => _script.Flies;
        public FilmScript Script => _script;

        /// <param name="filmedByView">A view for measuring starts the film by itself, once its moment has come.</param>
        /// <returns>Null when the script is wrong; the game is on its way out then.</returns>
        public static FilmCamera Create(GameObject owner, MatchRunner runner, Camera camera, AutomationOptions options, bool filmedByView = false)
        {
            FilmScript script;
            try
            {
                script = FilmScript.Load(options.CameraFile);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Application.Quit(1);
                return null;
            }
            var film = owner.AddComponent<FilmCamera>();
            film._runner = runner;
            film._camera = camera;
            film._script = script;
            film._rolling = script.From == null || filmedByView;
            film._filmedByView = filmedByView;
            if (options.CameraLog != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(options.CameraLog)));
                // The game may be ended from outside at any time.
                film._notes = new StreamWriter(options.CameraLog, append: false, new UTF8Encoding(false)) { AutoFlush = true };
            }
            runner.GameplayEventRaised += film.OnGameplayEvent;
            return film;
        }

        /// <summary>Films into this folder, at once or from the moment on that the script wants.</summary>
        public void Record(string folder)
        {
            _folder = folder;
            if (_rolling) Roll();
        }

        private void Roll()
        {
            _rolling = true;
            _clock = 0f;
            _runner.SpeedMultiplier = 1f;
            Time.captureFramerate = 0;
            if (_folder != null) (_recorder = gameObject.AddComponent<FilmRecorder>()).Begin(_folder);
        }

        private void OnDestroy()
        {
            if (_runner != null) _runner.GameplayEventRaised -= OnGameplayEvent;
            if (_slowed) Time.timeScale = 1f;
            _notes?.Dispose();
            if (_profile == null) return;
            Destroy(_lens);
            Destroy(_profile);
        }

        /// <summary>Adds what the script wants pressed now to what the virtual player does anyway.</summary>
        public void Press(ref KeyboardState keys, ref MouseState mouse)
        {
            if (!_rolling) return;
            foreach (FilmHand hand in _script.hands)
            {
                if (!hand.IsDown(Now)) continue;
                foreach (Key key in hand.Keys) keys.Set(key, true);
                if (hand.Points) mouse.delta = hand.Move(Now, FrameClock.Seconds);
            }
        }

        /// <summary>Seconds of the film. Slow shots make it longer than the match.</summary>
        private float Now => _recorder != null ? _recorder.Seconds : _clock;

        private void OnGameplayEvent(GameplayEvent e)
        {
            if (!_rolling)
            {
                _script.From.Hears(e, _runner.View.Match.Elapsed);
                return;
            }
            _script.OnEvent(e, Now);
            if (e.Type == GameplayEventType.BossWave) _kick = Mathf.Max(_kick, 1f - Vector3.Distance(e.Position, _camera.transform.position) / WaveReach);
            if (IsMoment(e.Type)) Note(e);
        }

        private static bool IsMoment(GameplayEventType type)
        {
            switch (type)
            {
                case GameplayEventType.ZombieSpawned: case GameplayEventType.ZombieHit: case GameplayEventType.ZombieKilled: case GameplayEventType.ZombieRemoved:
                case GameplayEventType.ZombieAlerted: case GameplayEventType.ZombieAttack: case GameplayEventType.ShotFired: case GameplayEventType.BulletImpact:
                case GameplayEventType.DryFire: case GameplayEventType.ReloadStarted: case GameplayEventType.ReloadFinished: case GameplayEventType.WeaponSwitched:
                case GameplayEventType.SurvivorDamaged: case GameplayEventType.CommandRejected: case GameplayEventType.SpawnDeferred: case GameplayEventType.BrainChanged:
                case GameplayEventType.SpecialPartHit: case GameplayEventType.MarkPlaced: case GameplayEventType.HitBlocked: case GameplayEventType.ZombieBurning: return false;
                default: return true;
            }
        }

        private void LateUpdate()
        {
            IMatchView view = _runner.View;
            if (view == null) return;
            if (!_rolling)
            {
                if (_script.From.Due > view.Match.Elapsed)
                {
                    // Every step of the way there is as long as in the film, whatever the machine does.
                    Time.captureFramerate = 60;
                    _runner.SpeedMultiplier = HurryUp;
                    return;
                }
                Roll();
            }
            if (_filmedByView && _recorder == null && !TryGetComponent(out _recorder)) return;
            float dt = Mathf.Min(FrameClock.Seconds, 0.1f), now = Now;
            _clock += dt;
            WatchTeam(view, dt);
            if (Flies)
            {
                WaitForComers(view, now);
                bool fresh = _script.Step(now);
                if (fresh) Begin(_script.Current, view, now);
                if (_script.Current != null) Place(_script.Current, view, now - _script.Since, dt, fresh);
            }
            Track(view, now);
        }

        private void WaitForComers(IMatchView view, float now)
        {
            foreach (FilmShot shot in _script.shots)
                foreach (FilmCue cue in shot.Cues)
                {
                    if (cue.Near <= 0f || cue.Due <= now) continue;
                    var who = new Anchor { Held = -1 };
                    if (Find(cue.Who, view, ref who, out Vector3 place, out _) && Flat(place - shot.Place(0f)).magnitude < cue.Near) cue.Meet(now);
                }
        }

        private void Begin(FilmShot shot, IMatchView view, float now)
        {
            _on.Held = _aim.Held = -1;
            _swing = 0f;
            Follow(shot, shot.On, ref _on, view, 0f, true);
            Follow(shot, shot.Aim, ref _aim, view, 0f, true);
            if (shot.swing > 0f && shot.On.Subject != FilmSubject.Level) _swing = FreeSide(shot);
            _slowed = shot.Speed != 1f;
            Time.timeScale = _runner.SpeedMultiplier = shot.Speed;
            // A cut: nothing of the picture before belongs into this one.
            _camera.GetUniversalAdditionalCameraData().resetHistory = true;
            Write("{\"event\":\"shot\",\"t\":" + Text(now) + ",\"name\":\"" + shot.name + "\",\"match\":" + Text(view.Match.Elapsed) + "}");
        }

        private void Place(FilmShot shot, IMatchView view, float t, float dt, bool fresh)
        {
            if (!fresh)
            {
                Follow(shot, shot.On, ref _on, view, dt, false);
                Follow(shot, shot.Aim, ref _aim, view, dt, false);
            }
            Vector3 eye = _on.Place + Axes(shot) * shot.Place(t), point = _aim.Place + Quaternion.Euler(0f, _aim.Yaw, 0f) * shot.Point(t), lens = shot.Lens(t);
            if (shot.On.Subject != FilmSubject.Level) eye = KeepFree(_on.Place + Vector3.up * Chest, eye, dt, fresh);

            Vector3 way = point - eye;
            if (way.sqrMagnitude < 0.0001f) way = Vector3.forward;
            // The hand gets its unrest from the clock of the film, so two takes of one shot move alike. A blast shakes it for a moment.
            _kick *= Mathf.Exp(-6f * dt);
            Vector3 hand = FilmPath.Hand(_script.Since + t) * shot.shake + FilmPath.Hand((_script.Since + t) * 9f) * (_kick * 2.5f);
            float angle = Mathf.Clamp(lens.x, 5f, 110f);
            Quaternion turn = Quaternion.LookRotation(way) * Quaternion.Euler(FilmPath.Aside(shot.Aside(t), angle)) * Quaternion.Euler(Vector3.Scale(hand, HandDegrees)) * Quaternion.Euler(0f, 0f, lens.y);
            eye += turn * Vector3.Scale(new Vector3(hand.z, hand.x, hand.y), HandMetres);
            _camera.transform.SetPositionAndRotation(eye, turn);
            _camera.fieldOfView = angle;
            if (_camera.rect.width < 1f) _camera.rect = new Rect(0f, 0f, 1f, 1f);
            Focus(shot, lens.z > 0f ? lens.z : way.magnitude, dt, fresh);
            for (int i = 0; i < Mathf.Max(shot.lights.Length, _lights.Count); i++) Shine(i, i < shot.lights.Length ? shot.lights[i] : null, shot, eye, turn, point);
        }

        private void Shine(int index, FilmLight lamp, FilmShot shot, Vector3 eye, Quaternion turn, Vector3 point)
        {
            if (index == _lights.Count)
            {
                _lights.Add(new GameObject("Film Light").AddComponent<Light>());
                _lights[index].transform.SetParent(transform, false);
                _lights[index].type = LightType.Spot;
                _lights[index].gameObject.AddComponent<UniversalAdditionalLightData>().softShadowQuality = SoftShadowQuality.High;
            }
            Light light = _lights[index];
            light.enabled = lamp != null && lamp.strength > 0f;
            if (!light.enabled) return;
            Vector3 from = lamp.camera ? eye + turn * lamp.Place : _on.Place + Axes(shot) * lamp.Place;
            Vector3 to = !lamp.Point.HasValue ? point : lamp.camera ? eye + turn * lamp.Point.Value : _on.Place + Axes(shot) * lamp.Point.Value;
            Vector3 way = to - from;
            float far = Mathf.Max(way.magnitude, 0.5f);
            light.transform.SetPositionAndRotation(from, way.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(way) : turn);
            light.color = lamp.Tint;
            light.spotAngle = lamp.Angle;
            light.innerSpotAngle = lamp.Angle * 0.35f;
            light.range = far * 3f;
            light.intensity = lamp.strength * far * far;
            light.shadows = lamp.shadow ? LightShadows.Soft : LightShadows.None;
        }

        /// <summary>A lens in front of a picture 24 mm high, like that of a film camera.</summary>
        private void Focus(FilmShot shot, float distance, float dt, bool fresh)
        {
            if (shot.stop > 0f && _lens == null)
            {
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _profile.name = "Film Lens";
                _lens = _profile.Add<DepthOfField>();
                _lens.bladeCount.Override(7);
                var volume = new GameObject("Film Lens").AddComponent<Volume>();
                volume.transform.SetParent(transform, false);
                volume.isGlobal = true;
                volume.priority = 30f;
                volume.sharedProfile = _profile;
            }
            if (_lens == null) return;
            _sharp = fresh ? distance : Mathf.Lerp(_sharp, distance, 1f - Mathf.Exp(-9f * dt));
            _lens.mode.Override(shot.stop > 0f ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Off);
            _lens.aperture.Override(Mathf.Clamp(shot.stop, 1f, 32f));
            _lens.focalLength.Override(12f / Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad));
            _lens.focusDistance.Override(Mathf.Max(0.2f, _sharp));
        }

        // Walls ----------------------------------------------------------------------------------------------------------

        /// <summary>Never behind a wall: as near to what it follows as the way there is free. In at once, out again slowly.</summary>
        private Vector3 KeepFree(Vector3 from, Vector3 wanted, float dt, bool fresh)
        {
            Vector3 way = wanted - from;
            float far = way.magnitude, free = FreeWay(from, way, far);
            _free = fresh || free < _free ? free : Mathf.Min(free, _free + 1.5f * dt);
            return far < 0.01f ? wanted : from + way * (Mathf.Min(_free, far) / far);
        }

        private static float FreeWay(Vector3 from, Vector3 way, float far) =>
            far > 0.01f && Physics.SphereCast(from, Ball, way / far, out RaycastHit hit, far, GameLayers.WorldMask) ? Mathf.Max(hit.distance - 0.03f, 0.3f) : far;

        /// <summary>The wanted side when nothing is in the way there, otherwise the nearest one that is as free as it gets.</summary>
        private float FreeSide(FilmShot shot)
        {
            Vector3 from = _on.Place + Vector3.up * Chest;
            float best = 0f, most = 0f;
            for (float off = 0f; off <= shot.swing; off += 15f)
                for (int side = off > 0f ? -1 : 1; side <= 1; side += 2)
                {
                    _swing = off * side;
                    float share = 1f;
                    for (int i = 0; i <= 2; i++)
                    {
                        Vector3 way = _on.Place + Axes(shot) * shot.Place(shot.Length * i * 0.5f) - from;
                        share = Mathf.Min(share, FreeWay(from, way, way.magnitude) / Mathf.Max(way.magnitude, 0.01f));
                    }
                    if (share > most + 0.04f) (best, most) = (_swing, share);
                }
            return best;
        }

        // What it follows --------------------------------------------------------------------------------------------------

        private Quaternion Axes(FilmShot shot) => shot.On.Subject == FilmSubject.Level ? Quaternion.identity : Quaternion.Euler(0f, _on.Yaw + _swing, 0f);

        private void Follow(FilmShot shot, in FilmFocus focus, ref Anchor anchor, IMatchView view, float dt, bool fresh)
        {
            if (focus.Subject == FilmSubject.Level)
            {
                anchor = default;
                return;
            }
            if (!Find(focus, view, ref anchor, out Vector3 place, out float yaw))
            {
                // Gone: it keeps looking at the place. Never there: at the team.
                if (!fresh) return;
                (place, yaw) = (_team, _teamYaw);
            }
            if (string.IsNullOrEmpty(shot.turn)) yaw = 0f;
            else if (shot.turn == "team" && Flat(_team - place).sqrMagnitude > 0.01f) yaw = YawOf(_team - place);
            float lag = shot.Lag;
            anchor.Place = fresh || lag <= 0f ? place : Vector3.Lerp(anchor.Place, place, 1f - Mathf.Exp(-dt / lag));
            // Slower than the place: somebody who turns on his heel must not throw the camera around him.
            anchor.Yaw = fresh ? yaw : Mathf.LerpAngle(anchor.Yaw, yaw, 1f - Mathf.Exp(-dt / Mathf.Max(0.5f, lag * 2.5f)));
        }

        /// <returns>False when there is no such thing now.</returns>
        private bool Find(in FilmFocus focus, IMatchView view, ref Anchor anchor, out Vector3 place, out float yaw)
        {
            (place, yaw) = (_team, _teamYaw);
            switch (focus.Subject)
            {
                case FilmSubject.Player: return focus.Id < view.SurvivorCount && Survivor(view, focus.Id, out place, out yaw);
                case FilmSubject.Team: return _teamSeen;
                case FilmSubject.Front:
                    // Every level leads north.
                    int front = -1;
                    for (int id = 0; id < view.SurvivorCount; id++)
                        if (view.Survivor(id).Life == LifeState.Healthy && (front < 0 || view.Survivor(id).Position.z > view.Survivor(front).Position.z)) front = id;
                    if (front < 0) return false;
                    Survivor(view, front, out place, out _);
                    return true;
                case FilmSubject.Special: return Special(focus.Kind, view, ref anchor, out place, out yaw);
                case FilmSubject.Boss:
                    ref readonly BossState boss = ref view.Boss.State;
                    return boss.Act != BossAct.None && Zombie(view, boss.Slot, out place, out yaw);
                case FilmSubject.Horde: return Horde(view, out place, out yaw);
                case FilmSubject.Downed: return Downed(view, ref anchor, out place, out yaw);
                case FilmSubject.Event:
                    place = _eventPlace;
                    return true;
                case FilmSubject.Mat:
                    int guns = 0;
                    place = Vector3.zero;
                    foreach (FindSpot spot in view.Level.Finds)
                    {
                        if (!spot.OnMat) continue;
                        place += spot.Position;
                        yaw = spot.Yaw;
                        guns++;
                    }
                    if (guns > 0) place /= guns;
                    return guns > 0;
                default: return false;
            }
        }

        private bool Survivor(IMatchView view, int id, out Vector3 place, out float yaw)
        {
            ref readonly SurvivorState s = ref view.Survivor(id);
            place = Vector3.Lerp(s.PrevPosition, s.Position, _runner.InterpolationAlpha);
            yaw = s.Yaw;
            return s.Life != LifeState.Dead;
        }

        private bool Zombie(IMatchView view, int slot, out Vector3 place, out float yaw)
        {
            ref readonly ZombieState z = ref view.Zombies.Get(slot);
            place = Vector3.Lerp(z.PrevPosition, z.Position, _runner.InterpolationAlpha);
            yaw = z.Yaw;
            return z.Mode != ZombieMode.Inactive;
        }

        private bool Special(SpecialKind kind, IMatchView view, ref Anchor anchor, out Vector3 place, out float yaw)
        {
            (place, yaw) = (_team, _teamYaw);
            if (anchor.Held < 0)
            {
                float best = float.MaxValue;
                for (int i = 0; i < view.Specials.Capacity; i++)
                {
                    ref readonly SpecialState special = ref view.Specials.Get(i);
                    // The boss is a subject of its own.
                    if (special.Kind == SpecialKind.None || (kind == SpecialKind.None ? special.Kind == SpecialKind.Showman : special.Kind != kind)) continue;
                    // One that still passes for a dummy comes last.
                    float distance = Flat(view.Zombies.Get(special.Slot).Position - _team).magnitude + (special.Phase == SpecialPhase.Dormant ? 1000f : 0f);
                    if (distance >= best) continue;
                    best = distance;
                    anchor.Held = special.Slot;
                    anchor.Generation = view.Zombies.Get(special.Slot).Generation;
                }
            }
            return anchor.Held >= 0 && view.Zombies.Get(anchor.Held).Generation == anchor.Generation && Zombie(view, anchor.Held, out place, out yaw);
        }

        /// <summary>Whoever lies on the ground. Its axes point to the one who helps.</summary>
        private bool Downed(IMatchView view, ref Anchor anchor, out Vector3 place, out float yaw)
        {
            (place, yaw) = (_team, _teamYaw);
            for (int id = 0; id < view.SurvivorCount && anchor.Held < 0; id++)
                if (view.Survivor(id).Life == LifeState.Downed && view.Survivor(id).ReviverId >= 0) anchor.Held = id;
            for (int id = 0; id < view.SurvivorCount && anchor.Held < 0; id++)
                if (view.Survivor(id).Life == LifeState.Downed) anchor.Held = id;
            if (anchor.Held < 0) return false;
            Survivor(view, anchor.Held, out place, out yaw);
            int helper = view.Survivor(anchor.Held).ReviverId;
            if (helper >= 0) yaw = YawOf(view.Survivor(helper).Position - place);
            else if (Flat(_team - place).sqrMagnitude > 0.25f) yaw = YawOf(_team - place);
            return true;
        }

        /// <summary>The middle of those who come for the team, the nearest most of all, looking at the team.</summary>
        private bool Horde(IMatchView view, out Vector3 place, out float yaw)
        {
            Vector3 sum = Vector3.zero;
            float all = 0f;
            for (int slot = 0; slot < view.Zombies.Capacity; slot++)
            {
                ref readonly ZombieState z = ref view.Zombies.Get(slot);
                if (z.Mode != ZombieMode.Chase && z.Mode != ZombieMode.WaitTurn && z.Mode != ZombieMode.Attack && z.Mode != ZombieMode.Investigate) continue;
                float weight = 1f / (1f + (z.Position - _team).sqrMagnitude / 100f);
                sum += z.Position * weight;
                all += weight;
            }
            place = all > 0f ? sum / all : _team;
            yaw = YawOf(_team - place);
            return all > 0f;
        }

        /// <summary>
        /// The middle of the six without whoever is far behind, and which way they go: slowly, for six people never turn at once.
        /// It begins northwards, as every level does.
        /// </summary>
        private void WatchTeam(IMatchView view, float dt)
        {
            if (!Middle(view, Vector3.zero, float.MaxValue, out Vector3 all)) return;
            if (!Middle(view, all, Together, out Vector3 middle)) middle = all;
            Vector3 step = Flat(middle - _team);
            // Somebody who died or was left behind moves the middle, but the team has not gone anywhere.
            if (_teamSeen && step.magnitude < 0.5f) _teamWay = Vector3.Lerp(_teamWay, step / dt, 1f - Mathf.Exp(-dt / 1.2f));
            if (_teamWay.magnitude > 0.6f) _teamYaw = Mathf.LerpAngle(_teamYaw, YawOf(_teamWay), 1f - Mathf.Exp(-dt / 0.8f));
            _team = middle;
            _teamSeen = true;
        }

        private bool Middle(IMatchView view, Vector3 near, float reach, out Vector3 middle)
        {
            middle = Vector3.zero;
            int count = 0;
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                if (!Survivor(view, id, out Vector3 place, out _) || reach < float.MaxValue && Flat(place - near).magnitude > reach) continue;
                middle += place;
                count++;
            }
            if (count > 0) middle /= count;
            return count > 0;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        private static float YawOf(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

        // Notes, for choosing the places of the next take and for cutting ---------------------------------------------------

        private void Note(in GameplayEvent e)
        {
            Vector3 place = e.Position;
            if (place == Vector3.zero && e.TargetId >= 0 && (e.Type == GameplayEventType.SurvivorDowned || e.Type == GameplayEventType.ReviveStarted || e.Type == GameplayEventType.SurvivorRevived))
                place = _runner.View.Survivor(e.TargetId).Position;
            _eventPlace = place;
            Write("{\"event\":\"" + e.Type + "\",\"t\":" + Text(Now) + ",\"match\":" + Text(_runner.View.Match.Elapsed) + ",\"actor\":" + e.ActorId + ",\"target\":" + e.TargetId +
                  ",\"param\":" + e.Param + (e.Type >= GameplayEventType.SpecialSpawned && e.Type <= GameplayEventType.SpecialKilled ? ",\"kind\":\"" + (SpecialKind)e.Param + "\"" : "") + ",\"at\":" + Text(place) + "}");
        }

        private void Track(IMatchView view, float now)
        {
            if (_notes == null || now < _nextNote) return;
            _nextNote = now + NoteEvery;
            var line = new StringBuilder("{\"event\":\"track\",\"t\":").Append(Text(now)).Append(",\"match\":").Append(Text(view.Match.Elapsed)).Append(",\"phase\":\"").Append(view.Match.Phase)
                .Append("\",\"camera\":").Append(Text(_camera.transform.position)).Append(",\"team\":").Append(Text(_team)).Append(",\"way\":").Append(Text(_teamYaw)).Append(",\"six\":[");
            for (int id = 0; id < view.SurvivorCount; id++)
            {
                ref readonly SurvivorState s = ref view.Survivor(id);
                line.Append(id > 0 ? ",[" : "[").Append(Text(s.Position.x)).Append(',').Append(Text(s.Position.z)).Append(',').Append(Text(s.Yaw)).Append(',').Append((int)s.Life).Append(',').Append(s.Health).Append(']');
            }
            line.Append("],\"specials\":[");
            bool first = true;
            for (int i = 0; i < view.Specials.Capacity; i++)
            {
                ref readonly SpecialState special = ref view.Specials.Get(i);
                if (special.Kind == SpecialKind.None) continue;
                line.Append(first ? "[\"" : ",[\"").Append(special.Kind).Append("\",\"").Append(special.Phase).Append("\",").Append(Text(view.Zombies.Get(special.Slot).Position.x)).Append(',')
                    .Append(Text(view.Zombies.Get(special.Slot).Position.z)).Append(']');
                first = false;
            }
            line.Append("],\"zombies\":").Append(view.Zombies.AliveCount);
            if (Horde(view, out Vector3 horde, out _)) line.Append(",\"horde\":").Append(Text(horde));
            Write(line.Append('}').ToString());
        }

        private void Write(string line) => _notes?.WriteLine(line);
        private static string Text(float number) => number.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Text(Vector3 place) => "[" + Text(place.x) + "," + Text(place.y) + "," + Text(place.z) + "]";
    }
}
