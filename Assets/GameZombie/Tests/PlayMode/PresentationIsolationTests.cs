using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GameZombie.Client;
using GraphicsTier = GameZombie.Client.GraphicsTier;
using GameZombie.Host;
using GameZombie.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GameZombie.Tests
{
    /// <summary>AC-37: the graphics tier and the display settings (flashes, shake, brightness, flashlight, gore) change the picture and nothing in the match.</summary>
    public class PresentationIsolationTests
    {
        private const int Ticks = 1800, TicksPerFrame = 2, StateEvery = 60;
        private const ulong Seed = 37;

        /// <summary>Every field of every struct, down to the bits of its numbers, so new fields are compared too.</summary>
        private sealed class Trace
        {
            private readonly List<(uint Tick, string Path, int Bits)> _entries = new List<(uint, string, int)>();
            private readonly Dictionary<(string, FieldInfo), string> _paths = new Dictionary<(string, FieldInfo), string>();
            private readonly Dictionary<Type, FieldInfo[]> _fields = new Dictionary<Type, FieldInfo[]>();

            public int Count => _entries.Count;
            public ulong Hash { get; private set; } = 14695981039346656037ul;
            /// <summary>Of the NavMesh the match began on. Not compared: it only tells where to look when a match differs.</summary>
            public int Ground;

            public void Add(uint tick, string path, object value)
            {
                switch (value)
                {
                    case float number: Put(tick, path, BitConverter.SingleToInt32Bits(number)); return;
                    case int number: Put(tick, path, number); return;
                    case uint number: Put(tick, path, unchecked((int)number)); return;
                    case ulong number:
                        Put(tick, path, unchecked((int)number));
                        Put(tick, path, unchecked((int)(number >> 32)));
                        return;
                    case ushort number: Put(tick, path, number); return;
                    case byte number: Put(tick, path, number); return;
                    case bool flag: Put(tick, path, flag ? 1 : 0); return;
                    case Enum choice: Put(tick, path, Convert.ToInt32(choice)); return;
                }
                Type type = value.GetType();
                if (!_fields.TryGetValue(type, out FieldInfo[] fields))
                {
                    fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
                    if (!type.IsValueType || fields.Length == 0) throw new NotSupportedException("Cannot compare " + type);
                    _fields[type] = fields;
                }
                foreach (FieldInfo field in fields)
                {
                    if (!_paths.TryGetValue((path, field), out string inner)) _paths[(path, field)] = inner = path + "." + field.Name;
                    Add(tick, inner, field.GetValue(value));
                }
            }

            private void Put(uint tick, string path, int bits)
            {
                _entries.Add((tick, path, bits));
                Hash = unchecked((Hash ^ (uint)bits) * 1099511628211ul);
            }

            /// <summary>Null when both are the same.</summary>
            public string FirstDifference(Trace other)
            {
                string ground = Ground == other.Ground ? "; both on the same NavMesh" : "; the NavMesh was not the same either, so look there first";
                for (int i = 0; i < Math.Min(Count, other.Count); i++)
                    if (_entries[i] != other._entries[i]) return "tick " + _entries[i].Tick + ": " + _entries[i] + " against " + other._entries[i] + ground;
                return Count == other.Count ? null : Count + " values against " + other.Count + ground;
            }
        }

        /// <summary>Walks a circle and shoots the nearest zombie. Depends on nothing but the match.</summary>
        private sealed class CircleBrain : ISurvivorBrain
        {
            public bool IsHuman => true;
            public void OnAttached(int survivorId) { }
            public void OnDetached() { }

            public SurvivorCommand Think(in BrainContext ctx)
            {
                ref readonly SurvivorState self = ref ctx.View.Survivor(ctx.SelfId);
                uint tick = ctx.View.Match.Tick;
                Vector3 aim = Vector3.forward;
                float nearest = float.MaxValue;
                for (int slot = 0; slot < ctx.View.Zombies.Capacity; slot++)
                {
                    ref readonly ZombieState zombie = ref ctx.View.Zombies.Get(slot);
                    if (zombie.Mode == ZombieMode.Inactive) continue;
                    Vector3 offset = zombie.Position - self.Position;
                    if (offset.sqrMagnitude >= nearest) continue;
                    nearest = offset.sqrMagnitude;
                    aim = offset;
                }
                float yaw = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg;
                float walk = (tick * 1.5f + ctx.SelfId * 60f - yaw) * Mathf.Deg2Rad;
                return new SurvivorCommand
                {
                    Yaw = yaw, Pitch = 8f, Move = new Vector2(Mathf.Sin(walk), Mathf.Cos(walk)),
                    Buttons = tick % 20 < 12 ? CommandButtons.Fire : tick % 400 == 13 ? CommandButtons.Shove : CommandButtons.None
                };
            }
        }

        private readonly List<GameplayEvent> _events = new List<GameplayEvent>();
        private int _qualityLevel;
        private int _rendered;
        private PlayerFiles _files;

        [SetUp]
        public void RememberQuality()
        {
            _files = new PlayerFiles();
            _qualityLevel = QualitySettings.GetQualityLevel();
        }

        [TearDown]
        public void RestoreQuality()
        {
            RenderPipelineManager.endCameraRendering -= CountCamera;
            CloseShell();
            _files.Restore();
            QualitySettings.SetQualityLevel(_qualityLevel, true);
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator AC37_GraphicsTierDoesNotChangeTheMatch()
        {
            Assert.AreNotEqual(GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType, "Run without -nographics.");
            var first = new Trace();
            yield return Play(GraphicsTier.High, first);
            var second = new Trace();
            yield return Play(GraphicsTier.High, second);
            Assert.IsNull(first.FirstDifference(second), "The simulation does not repeat itself on this machine; nothing can be said about graphics.");

            foreach (GraphicsTier tier in new[] { GraphicsTier.Low, GraphicsTier.Medium, GraphicsTier.Ultra })
            {
                var trace = new Trace();
                yield return Play(tier, trace);
                Assert.IsNull(first.FirstDifference(trace), "The match differs in tier " + tier);
            }
            var switched = new Trace();
            yield return Play(GraphicsTier.High, switched, switchOptions: true);
            Assert.IsNull(first.FirstDifference(switched), "The match differs when flashlight, gore and flashes are switched.");
        }

        /// <summary>The real level with its real session, so the settings take the same way as in the game.</summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator AC37_DisplaySettingsDoNotChangeTheMatch()
        {
            Assert.AreNotEqual(GraphicsDeviceType.Null, SystemInfo.graphicsDeviceType, "Run without -nographics.");
            var first = new Trace();
            yield return PlayLevel("defaults", _ => { }, first);
            foreach ((string name, Action<GameSettings> change) in new (string, Action<GameSettings>)[]
                     {
                         ("defaults again", _ => { }), ("fewer flashes and less shake", s => s.reduceFlashes = s.reduceCameraShake = true),
                         ("brightness 0", s => s.brightness = 0), ("brightness 100", s => s.brightness = 100),
                         ("no flashlight", s => s.flashlight = false), ("less gore", s => s.reduceGore = true),
                         ("silent people", s => (s.speechVolume, s.subtitles, s.teamTalk) = (0, false, TeamTalk.Off))
                     })
            {
                var trace = new Trace();
                yield return PlayLevel(name, change, trace);
                Assert.IsNull(first.FirstDifference(trace), "The match differs with " + name);
            }
        }

        private static void CloseShell()
        {
            var shell = UnityEngine.Object.FindAnyObjectByType<GameShell>();
            if (shell == null) return;
            shell.Settings.KeepFile();
            UnityEngine.Object.DestroyImmediate(shell.gameObject);
        }

        private IEnumerator PlayLevel(string name, Action<GameSettings> change, Trace trace)
        {
            // No step before the match below, or the bodies would start from wherever the frame times left them. The match the
            // session begins by itself gets the same seed: another one would switch on other obstacles, and what they leave
            // behind in the NavMesh shows in the last digits of every place on it.
            void Hold(Scene scene, LoadSceneMode mode)
            {
                UnityEngine.Object.FindAnyObjectByType<MatchRunner>().SpeedMultiplier = 0f;
                typeof(MatchSession).GetField("_options", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(UnityEngine.Object.FindAnyObjectByType<MatchSession>(), AutomationOptions.Parse(new[] { "-gz-seed", Seed.ToString() }));
            }
            SceneManager.sceneLoaded += Hold;
            SceneManager.LoadScene("Level_M1");
            yield return null;
            yield return null;
            SceneManager.sceneLoaded -= Hold;
            var session = UnityEngine.Object.FindAnyObjectByType<MatchSession>();
            Assert.AreEqual(Seed, session.Runner.View.Match.Seed);
            session.Shell.Settings.Reset();
            session.Shell.Settings.Edit(change);
            GameSettings now = session.Shell.Settings.Current;
            Assert.AreEqual(now.reduceCameraShake ? 0.25f : 1f, session.Eyes.ShakeScale);
            Assert.AreEqual(now.reduceFlashes ? 0.3f : 1f, UnityEngine.Object.FindAnyObjectByType<CombatVfx>().FlashScale);
            Assert.AreEqual(now.flashlight, UnityEngine.Object.FindAnyObjectByType<Flashlight>().On);
            Assert.AreEqual(now.reduceGore, UnityEngine.Object.FindAnyObjectByType<CombatVfx>().ReduceGore);
            Assert.AreEqual((now.brightness - 50) / 50f, session.Shell.Brightness.Exposure, 1e-5f);
            yield return Run(name, session.Runner, trace, minKills: 5);
            CloseShell();
        }

        private void CountCamera(ScriptableRenderContext context, Camera camera) => _rendered++;

        private IEnumerator Play(GraphicsTier tier, Trace trace, bool switchOptions = false)
        {
            GraphicsTierApplier.Apply(tier);
            Assert.AreEqual(tier.ToString().ToLowerInvariant(), GraphicsTierApplier.CurrentName);

            // Between Awake and Start, so the session never starts its own match.
            void RemoveSession(Scene scene, LoadSceneMode mode) => UnityEngine.Object.DestroyImmediate(UnityEngine.Object.FindAnyObjectByType<PerfHordeSession>());
            SceneManager.sceneLoaded += RemoveSession;
            SceneManager.LoadScene("PerfHorde");
            yield return null;
            SceneManager.sceneLoaded -= RemoveSession;

            yield return Run("tier " + tier + (switchOptions ? " switching options" : ""), UnityEngine.Object.FindAnyObjectByType<MatchRunner>(), trace, minKills: 20, switchOptions);
        }

        private IEnumerator Run(string name, MatchRunner runner, Trace trace, int minKills, bool switchOptions = false)
        {
            _events.Clear();
            runner.GameplayEventRaised += _events.Add;
            runner.SpeedMultiplier = 0f;
            runner.StartMatch(new MatchSetup
            {
                Seed = Seed, HumanPrimary = WeaponId.Rifle,
                Debug = new DebugOptions { Invulnerable = true, InfiniteReserve = true, HoldZombieCount = true }
            });
            IMatchView view = runner.View;
            for (int id = 0; id < view.SurvivorCount; id++) runner.SetBrain(id, new CircleBrain());
            // The obstacles cut themselves out of the NavMesh first. The game waits for that too.
            while (!runner.Prepared) yield return null;
            trace.Ground = Ground();

            // The test runner has no visible game view, so the camera draws into a texture of its own.
            Camera camera = Camera.main;
            var target = new RenderTexture(640, 360, 24);
            camera.targetTexture = target;
            camera.transform.SetPositionAndRotation(new Vector3(-23.5f, 7f, -16.5f), Quaternion.LookRotation(new Vector3(23.5f, -7f, 16.5f)));
            var vfx = UnityEngine.Object.FindAnyObjectByType<CombatVfx>();
            Flashlight flashlight = null;
            if (switchOptions)
            {
                flashlight = runner.gameObject.AddComponent<Flashlight>();
                flashlight.Begin(runner, camera.transform);
            }
            _rendered = 0;
            RenderPipelineManager.endCameraRendering += CountCamera;
            int read = 0, kills = 0;
            for (int done = 0; done < Ticks; done += TicksPerFrame)
            {
                if (switchOptions && done % 60 == 0)
                {
                    bool on = done % 120 == 0;
                    flashlight.On = on;
                    vfx.ReduceGore = !on;
                    vfx.FlashScale = on ? 1f : 0.3f;
                }
                runner.StepTicks(TicksPerFrame);
                for (; read < _events.Count; read++)
                {
                    trace.Add(view.Match.Tick, _events[read].Type.ToString(), _events[read]);
                    if (_events[read].Type == GameplayEventType.ZombieKilled) kills++;
                }
                if ((done + TicksPerFrame) % StateEvery == 0) AddState(view, trace);
                int before = _rendered;
                yield return null;
                if (_rendered == before) camera.Render();
            }
            RenderPipelineManager.endCameraRendering -= CountCamera;
            Assert.AreEqual((uint)Ticks, view.Match.Tick);
            Assert.GreaterOrEqual(view.Zombies.AliveCount, 150);
            Assert.Greater(kills, minKills, "The match was too quiet to prove anything.");
            Assert.GreaterOrEqual(_rendered, Ticks / TicksPerFrame, "The camera did not draw every frame.");
            Debug.Log("AC-37 " + name + ": hash " + trace.Hash.ToString("x16") + ", ground " + trace.Ground.ToString("x8") + ", " + trace.Count + " values, " + _events.Count + " events, " +
                      kills + " kills, " + _rendered + " pictures.");
            camera.targetTexture = null;
            target.Release();
            UnityEngine.Object.Destroy(target);
        }

        private static int Ground()
        {
            int hash = 17;
            foreach (Vector3 corner in NavMesh.CalculateTriangulation().vertices)
                for (int axis = 0; axis < 3; axis++) hash = unchecked(hash * 31 + BitConverter.SingleToInt32Bits(corner[axis]));
            return hash;
        }

        private static void AddState(IMatchView view, Trace trace)
        {
            uint tick = view.Match.Tick;
            trace.Add(tick, "Match", view.Match);
            for (int i = 0; i < view.SurvivorCount; i++) trace.Add(tick, "Survivor " + i, view.Survivor(i));
            for (int i = 0; i < view.Zombies.Capacity; i++) trace.Add(tick, "Zombie " + i, view.Zombies.Get(i));
            for (int i = 0; i < view.PickupCount; i++) trace.Add(tick, "Pickup " + i, view.Pickup(i));
            for (int i = 0; i < view.GateCount; i++) trace.Add(tick, "Gate " + i, view.Gate(i));
        }
    }
}
