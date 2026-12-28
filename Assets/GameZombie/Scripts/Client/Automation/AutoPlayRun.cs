using System;
using System.Collections.Generic;
using System.IO;
using GameZombie.Host;
using GameZombie.Sim;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameZombie.Client
{
    [Serializable]
    public struct MemorySample { public float seconds; public long managedUsedBytes, processUsedBytes; }

    [Serializable]
    public sealed class AutoPlayReport
    {
        public float seconds;
        public int errors, matches;
        public List<string> errorMessages = new List<string>();
        public List<MemorySample> memory = new List<MemorySample>();
        public List<MatchReport> results = new List<MatchReport>();
    }

    /// <summary>
    /// Six bots play whole matches on the build (-gz-autoplay). Lives across scene loads: a finished match reloads the
    /// scene and plays the next seed until -gz-duration is used up; without a duration it stops after one match, or with
    /// -gz-run after one run. -gz-stage begins every match or run at that stage.
    /// </summary>
    public sealed class AutoPlayRun : MonoBehaviour
    {
        private const float BetweenMatches = 3f, MemoryPeriod = 60f, ShotPeriod = 45f;

        private readonly AutoPlayReport _report = new AutoPlayReport();
        private AutomationOptions _options;
        private MatchRunner _runner;
        private MatchMonitor _monitor;
        private MatchLogger _logger;
        /// <summary>Null when every match stands for itself.</summary>
        private RunDirector _run;
        private int _runs;
        private bool _goesOn;
        private ProfilerRecorder _managed, _process;
        private float _elapsed, _endedFor, _nextMemory, _nextShot = 10f;
        private int _shots;
        /// <summary>1 while the first one is on.</summary>
        public int Matches => _report.matches;
        private bool _finished;

        /// <summary>Joins the run that is already going on, or starts one.</summary>
        public static AutoPlayRun GetOrCreate(AutomationOptions options)
        {
            var run = FindAnyObjectByType<AutoPlayRun>();
            if (run != null) return run;
            run = new GameObject("AutoPlayRun").AddComponent<AutoPlayRun>();
            DontDestroyOnLoad(run.gameObject);
            run._options = options;
            run._managed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            run._process = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            if (options.ShotsFolder != null) Directory.CreateDirectory(options.ShotsFolder);
            Application.logMessageReceived += run.OnLog;
            return run;
        }

        private bool PlaysStages => _options.WholeRun || _options.Stage > 0;

        private void BeginRun() => _run.BeginAt(_options.Seed + (ulong)_runs++, Mathf.Max(1, _options.Stage), _options.Weapon ?? WeaponId.Pistol, _options.Variant, _options.Road);

        /// <summary>Starts the next match on a freshly loaded scene.</summary>
        /// <returns>False when it belongs in another scene, which is loading now.</returns>
        public bool Play(MatchRunner runner)
        {
            if (PlaysStages)
            {
                _run ??= new RunDirector(runner.Place.Config, null);
                if (_run.Carry == null) BeginRun();
                string scene = GameShell.SceneOf(_run.Plan);
                if (scene != SceneManager.GetActiveScene().name)
                {
                    SceneManager.LoadScene(scene);
                    return false;
                }
            }
            _runner = runner;
            _endedFor = 0f;
            runner.SpeedMultiplier = _options.Speed;
            runner.StartMatch(new MatchSetup
            {
                Carry = _run?.Carry, Seed = _options.Seed + (ulong)_report.matches, HumanPrimary = _options.Weapon ?? WeaponId.Pistol, AutoPlay = true, LongWarnings = _options.LongWarnings
            });
            _report.matches++;
            _monitor = new MatchMonitor(runner);
            if (_options.LogPath != null) _logger = new MatchLogger(runner, _options.LogPath);
            return true;
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            _report.errors++;
            if (_report.errorMessages.Count < 20) _report.errorMessages.Add(message);
        }

        private void Update()
        {
            if (_finished || _runner == null || _runner.View == null) return;
            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= _nextMemory)
            {
                _nextMemory += MemoryPeriod;
                _report.memory.Add(new MemorySample { seconds = _elapsed, managedUsedBytes = _managed.LastValue, processUsedBytes = _process.LastValue });
            }
            if (_options.ShotsFolder != null && _elapsed >= _nextShot)
            {
                _nextShot += ShotPeriod;
                ScreenCapture.CaptureScreenshot(Path.Combine(_options.ShotsFolder, "autoplay-" + ++_shots + ".png"));
            }
            if (_options.Duration > 0f && _elapsed >= _options.Duration)
            {
                CloseMatch();
                Finish();
                return;
            }
            if (_runner.View.Match.Phase != MatchPhase.Ended) return;
            _endedFor += Time.unscaledDeltaTime;
            if (_endedFor < BetweenMatches) return;
            CloseMatch();
            if (_options.Duration <= 0f && !_goesOn) Finish();
            else
            {
                if (_run != null && !_goesOn) BeginRun();
                SceneManager.LoadScene(_run != null ? GameShell.SceneOf(_run.Plan) : SceneManager.GetActiveScene().name);
            }
        }

        private void CloseMatch()
        {
            _monitor.Finish();
            _goesOn = _run != null && _run.StageEnded(_runner.View.Match.Result, _runner.Carry) && _options.WholeRun;
            _report.results.Add(_monitor.Report);
            _monitor.Dispose();
            _logger?.Dispose();
            _logger = null;
            _runner = null;
        }

        private void Finish()
        {
            _finished = true;
            _report.seconds = _elapsed;
            if (_options.ReportPath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_options.ReportPath)));
                File.WriteAllText(_options.ReportPath, JsonUtility.ToJson(_report, true));
            }
            Debug.Log("Auto-play finished: " + _report.matches + " matches, " + _report.errors + " errors.");
            Application.Quit(_report.errors == 0 ? 0 : 1);
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            _logger?.Dispose();
            _managed.Dispose();
            _process.Dispose();
        }
    }
}
