using System;
using System.Collections;
using System.Collections.Generic;
using GameZombie.Client;
using GameZombie.Sim;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace GameZombie.Qa
{
    /// <summary>
    /// Sits last on the AudioListener, measures what would reach the loudspeakers in windows of 50 ms and lets nothing
    /// through, so a run does not make a noise on the machine of the user.
    /// </summary>
    internal sealed class Ear : MonoBehaviour
    {
        public struct Heard
        {
            /// <summary>dB below full scale: the loudest 50 ms, the whole time, the highest sample.</summary>
            public float Loudest, Mean, Peak;
            /// <summary>Of the loudest window: right minus left in dB.</summary>
            public float RightMinusLeft;
            /// <summary>Share of windows that touch the ceiling of the limiter.</summary>
            public float AtCeilingPercent;
            public float Seconds;
        }

        private const float Ceiling = 0.95f;
        private readonly object _lock = new object();
        private int _window, _rate;
        private double _left, _right, _sum, _best, _bestLeft, _bestRight;
        private long _frames;
        private int _inWindow, _windows, _loud;
        private float _peak, _windowPeak;

        private void Awake()
        {
            _rate = AudioSettings.outputSampleRate;
            _window = _rate / 20;
        }

        public Heard Take()
        {
            lock (_lock)
            {
                var heard = new Heard
                {
                    Loudest = Db(_best / 2), Mean = _frames > 0 ? Db(_sum / _frames / 2) : -100f, Peak = 20f * Mathf.Log10(Mathf.Max(_peak, 1e-5f)),
                    RightMinusLeft = Db(_bestRight) - Db(_bestLeft), AtCeilingPercent = _windows > 0 ? 100f * _loud / _windows : 0f, Seconds = (float)_frames / _rate
                };
                _left = _right = _sum = _best = _bestLeft = _bestRight = 0;
                _frames = 0;
                _inWindow = _windows = _loud = 0;
                _peak = _windowPeak = 0f;
                return heard;
            }
        }

        private static float Db(double power) => (float)(10.0 * Math.Log10(Math.Max(power, 1e-10)));

        // Audio thread.
        private void OnAudioFilterRead(float[] data, int channels)
        {
            lock (_lock)
            {
                for (int i = 0; i + channels <= data.Length; i += channels)
                {
                    float l = data[i], r = channels > 1 ? data[i + 1] : l;
                    _left += l * l;
                    _right += r * r;
                    _windowPeak = Mathf.Max(_windowPeak, Mathf.Max(Mathf.Abs(l), Mathf.Abs(r)));
                    _frames++;
                    if (++_inWindow < _window) continue;
                    double left = _left / _window, right = _right / _window;
                    _sum += (left + right) * _window;
                    if (left + right > _best)
                    {
                        _best = left + right;
                        _bestLeft = left;
                        _bestRight = right;
                    }
                    _windows++;
                    if (_windowPeak >= Ceiling) _loud++;
                    _peak = Mathf.Max(_peak, _windowPeak);
                    _left = _right = 0;
                    _windowPeak = 0f;
                    _inWindow = 0;
                }
            }
            Array.Clear(data, 0, data.Length);
        }
    }

    /// <summary>Nobody can listen in an automated run, but a silent action, a wrong side and an overloaded mix can be measured.</summary>
    public sealed partial class QaAgent
    {
        private Ear _ear;

        private void Listen(string where)
        {
            var listener = FindAnyObjectByType<AudioListener>();
            _ear = listener.gameObject.AddComponent<Ear>();
            _here["listener " + where] = listener.name + ", " + AudioSettings.outputSampleRate + " Hz, " + AudioSettings.speakerMode;
        }

        private IEnumerator Hear(Map map, string name, float seconds, Action begin = null, Action<Ear.Heard> result = null)
        {
            _ear.Take();
            begin?.Invoke();
            yield return Seconds(seconds);
            Ear.Heard heard = _ear.Take();
            map[name] = new Map
            {
                ["loudest50ms"] = heard.Loudest, ["mean"] = heard.Mean, ["peak"] = heard.Peak, ["rightMinusLeft"] = heard.RightMinusLeft,
                ["atCeilingPercent"] = heard.AtCeilingPercent, ["seconds"] = heard.Seconds
            };
            result?.Invoke(heard);
        }

        /// <summary>What is playing and from where, to explain a measured side.</summary>
        private IEnumerator Sources(string name, float after, Vector3 offset, float yaw)
        {
            yield return Seconds(after);
            Transform ear = FindAnyObjectByType<AudioListener>().transform;
            var list = new List<object> { new Map { ["he stands at"] = Quaternion.Euler(0f, -yaw, 0f) * offset, ["listener"] = ear.position, ["listener looks to"] = ear.eulerAngles.y, ["asked for"] = yaw } };
            foreach (AudioSource source in FindObjectsByType<AudioSource>())
                if (source.isPlaying && !source.mute && source.clip != null && source.volume > 0.01f)
                    list.Add(new Map { ["clip"] = source.clip.name, ["channels"] = source.clip.channels, ["from"] = source.spatialBlend > 0f ? (object)ear.InverseTransformPoint(source.transform.position) : "everywhere", ["volume"] = source.volume, ["spread"] = source.spread });
            _here[name] = list;
        }

        private IEnumerator Sound()
        {
            var map = new Map();
            _here["dB"] = map;
            float floor = 0f;
            var silent = new List<object>();
            IEnumerator Action(string name, float seconds, Action begin, float above = 1.5f)
            {
                Ear.Heard heard = default;
                yield return Hear(map, name, seconds, begin, h => heard = h);
                LetGo();
                if (heard.Loudest < floor + above) silent.Add(new Map { ["action"] = name, ["loudest"] = heard.Loudest, ["ambience"] = floor });
                yield return Seconds(0.5f);
            }

            yield return AtMenu();
            Listen("menu");
            yield return Hear(map, "menu music", 3f, null, h => floor = h.Loudest);
            Check("sound", "the menu has music", floor > -50f, floor);
            yield return Hear(map, "menu: moving the focus", 0.4f, () => StartCoroutine(Press(Key.DownArrow)));

            yield return Fresh(1, quietBots: true, noZombies: true);
            Listen("match");
            FindRoom(View.Level.Route[Mathf.Min(1, View.Level.Route.Count - 1)].Position, 12f, 12f, out Vector3 room, out float yaw);
            Put(_me, room);
            yield return Face(yaw);
            yield return Seconds(3f);
            // Slow swells of the ambience count as silence too.
            yield return Hear(map, "ambience", 6f, null, h => floor = h.Loudest);
            Check("sound", "the level has an ambience that does not drown anything", floor > -60f && floor < -18f, floor);

            yield return Action("rifle, short burst", 0.6f, () => { _left = true; });
            yield return Action("reload", 2.4f, () => { StartCoroutine(Tap(Key.R)); });
            yield return Action("change to the pistol", 0.6f, () => { StartCoroutine(Tap(Key.Digit2)); });
            int fired = Me.Stats.ShotsFired;
            yield return Action("pistol", 0.4f, () => { _left = true; });
            _here["pistol shots"] = Me.Stats.ShotsFired - fired;
            yield return Action("change to the rifle", 0.6f, () => { StartCoroutine(Tap(Key.Digit1)); });
            yield return Action("shove", 0.6f, () => { StartCoroutine(Tap(Key.F)); });
            Put(_me, room);
            yield return Action("running", 1.4f, () => { Hold(Key.W, Key.LeftShift); }, 1f);
            Put(_me, room);
            yield return Action("jump and landing", 1.2f, () => { StartCoroutine(Tap(Key.Space)); }, 1f);

            // The same without the ambience, to know whether a step is missing or only too quiet.
            var beds = new List<AudioSource>();
            foreach (AudioSource source in FindObjectsByType<AudioSource>())
                if (source.clip != null && source.isPlaying && !source.mute && (source.clip.name.StartsWith("AMB_") || source.clip.name.StartsWith("MUS_"))) beds.Add(source);
            foreach (AudioSource bed in beds) bed.mute = true;
            yield return Seconds(0.3f);
            yield return Hear(map, "alone: nothing", 1.4f);
            Put(_me, room);
            yield return Hear(map, "alone: walking", 2f, () => { Hold(Key.W); });
            LetGo();
            Put(_me, room);
            yield return Hear(map, "alone: running", 1.4f, () => { Hold(Key.W, Key.LeftShift); });
            LetGo();
            Put(_me, room);
            yield return Seconds(0.5f);
            yield return Hear(map, "alone: jump and landing", 1.2f, () => { StartCoroutine(Tap(Key.Space)); });
            foreach (AudioSource bed in beds) bed.mute = false;
            _here["muted for the steps"] = beds.Count;
            Sim.Context.Survivors[_me].Primary.Magazine = 0;
            Sim.Context.Survivors[_me].Primary.Reserve = 0;
            Sim.Context.Survivors[_me].Pistol.Magazine = 0;
            yield return Action("dry fire", 0.4f, () => { StartCoroutine(Tap(Key.Digit1)); _left = true; });
            Restore(_me);
            Hurt(_me, 60);
            yield return Seconds(1f);
            yield return Action("healing", 2.6f, () => { Hold(Key.Digit4); }, 1f);
            Restore(_me);

            // The same zombie to the left and to the right.
            _noZombies = false;
            foreach (int side in new[] { -1, 1 })
            {
                SweepNow();
                Vector3 beside = room + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * side * 4f;
                if (!NavMesh.SamplePosition(beside, out NavMeshHit hit, 3f, NavMesh.AllAreas)) hit.position = beside;
                Vector3 offset = Quaternion.Euler(0f, -yaw, 0f) * (hit.position - room);
                Ear.Heard heard = default;
                string where = side < 0 ? "left" : "right";
                Restore(_me);
                Put(_me, room);
                yield return Hear(map, "attacking zombie from the " + where, 2.5f, () =>
                {
                    var request = new SpawnRequest { Kind = SpawnKind.Horde, Position = hit.position, Clue = Me.Position, HasClue = true, ChaseSpeed = 4.4f, Variant = 1 };
                    Sim.Context.Horde.TrySpawn(request, out _);
                }, h => heard = h);
                _here["zombie " + where + " stood at"] = offset;
                Check("sound", "a zombie attacking from the " + where + " is louder than the ambience", heard.Loudest > floor + 1.5f, new Vector2(heard.Loudest, floor));
            }
            SweepNow();
            _noZombies = true;
            Restore(_me);

            // A teammate fires from either side; the side must be heard.
            foreach (int side in new[] { -1, 1 })
            {
                Vector3 beside = room + Quaternion.Euler(0f, yaw, 0f) * Vector3.right * side * 5f;
                if (NavMesh.SamplePosition(beside, out NavMeshHit hit, 3f, NavMesh.AllAreas)) beside = hit.position;
                float aside = (Quaternion.Euler(0f, -yaw, 0f) * (beside - room)).x;
                Restore(1);
                Put(1, beside);
                Runner.SetBrain(1, new ScriptBrain((in BrainContext ctx) => new SurvivorCommand { Yaw = yaw, Buttons = CommandButtons.Fire }));
                Ear.Heard heard = default;
                string where = side < 0 ? "left" : "right";
                yield return Seconds(0.2f);
                StartCoroutine(Sources("sources while a teammate fires on the " + where, 0.35f, beside - room, yaw));
                yield return Hear(map, "teammate fires on the " + where, 1f, null, h => heard = h);
                Runner.SetBrain(1, new ScriptBrain());
                Check("sound", "a teammate firing on the " + where + " is heard on the " + where, Mathf.Abs(aside) < 1f || heard.RightMinusLeft * Mathf.Sign(aside) > 2f, new Vector2(aside, heard.RightMinusLeft));
                yield return Seconds(0.8f);
            }
            Put(1, View.Level.SurvivorSpawns[1].Position);
            Restore(1);

            foreach (PickupKind kind in new[] { PickupKind.AmmoBox, PickupKind.Medkit })
            {
                for (int i = 0; i < View.PickupCount; i++)
                {
                    if (View.Pickup(i).Kind != kind || !View.Pickup(i).Available || !StandBeside(View.Pickup(i).Position, 1.1f, out Vector3 place)) continue;
                    Sim.Context.Survivors[_me].Medkits = 0;
                    Sim.Context.Survivors[_me].Primary.Reserve = 10;
                    Put(_me, place);
                    yield return FacePoint(View.Pickup(i).Position);
                    yield return Seconds(2.5f);
                    yield return Action("picking up: " + kind, 0.6f, () => { StartCoroutine(Tap(Key.E)); });
                    break;
                }
            }
            Restore(_me);
            GateDef gate = View.Level.Gates[0];
            StandBeside(gate.SwitchPosition, 1f, out Vector3 spot);
            Put(_me, spot);
            yield return FacePoint(gate.SwitchPosition);
            yield return Seconds(2.5f);
            yield return Action("gate switch and motor", 4f, () => { Hold(Key.E); });
            yield return Advance(60f, () => View.Gate(0).Mode == GateMode.Open);
            StandBeside(View.Level.RadioPosition, 1f, out spot);
            Put(_me, spot);
            yield return FacePoint(View.Level.RadioPosition);
            yield return Seconds(3f);
            // With the music of the gate that has just opened: not the floor to compare with.
            yield return Hear(map, "station before the call", 3f);
            yield return Action("radio, siren and music of the holdout", 8f, () => { Hold(Key.E); });

            // The loudest part of a match: six guns and a wave, in real time.
            WakeBots();
            _noZombies = false;
            for (int id = 0; id < 6; id++)
            {
                Restore(id);
                Put(id, View.Level.RescueZoneCenter + Quaternion.Euler(0f, id * 60f, 0f) * Vector3.forward * 2f);
            }
            yield return Advance(40f, stepsPerFrame: 30);
            Ear.Heard fight = default;
            _left = true;
            yield return Hear(map, "holdout with six guns", 15f, null, h => fight = h);
            _left = false;
            Check("sound", "the mix of a fight never exceeds full scale", fight.Peak < 0f && fight.Loudest > floor, new Vector2(fight.Peak, fight.AtCeilingPercent));

            Restore(_me);
            Hurt(_me, 1000);
            yield return Hear(map, "lying on the ground", 2f);
            SweepNow();
            _noZombies = true;
            for (int id = 0; id < 6; id++) Hurt(id, 1000);
            yield return Until(() => Shell.Menu.Top is ResultsScreen, 5f, "the results");
            yield return Hear(map, "music of the defeat", 4f, null, h => fight = h);
            Check("sound", "the results have their music", fight.Loudest > -50f, fight.Loudest);
            Check("sound", "every action of the player can be heard", silent.Count == 0, silent);
        }

        private void SweepNow()
        {
            bool before = _noZombies;
            _noZombies = true;
            SweepZombies();
            _noZombies = before;
        }
    }
}
