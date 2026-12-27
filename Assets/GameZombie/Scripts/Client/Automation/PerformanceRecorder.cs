using System;
using System.Diagnostics;
using GameZombie.Sim;
using Unity.Profiling;
using UnityEngine;

namespace GameZombie.Client
{
    /// <summary>
    /// Collects frame statistics into memory reserved up front, so measuring does not disturb the result. AddFrame must be
    /// called first thing in a frame: everything it reads then belongs to the frame that has just ended.
    /// </summary>
    public sealed class PerformanceRecorder : IDisposable
    {
        public const float SlowFrameMs = 16.67f;
        private const int MaxFrames = 200000, MaxSlowFrames = 1024;
        // FrameTimingManager reports a few frames late.
        private const int Pending = 16;
        private const double MaxPlausibleGpuMs = 1000.0;
        private const float MinFreeRamMB = 4096f, MaxOtherCpuPercent = 10f;

        private struct PendingFrame { public long Start; public int Slow; public bool Timed; }

        private readonly float[] _frameMs = new float[MaxFrames], _processMs = new float[MaxFrames];
        private readonly SlowFrame[] _slow = new SlowFrame[MaxSlowFrames];
        private readonly PendingFrame[] _pending = new PendingFrame[Pending];
        private readonly FrameTiming[] _timing = new FrameTiming[Pending];
        private readonly double _cyclesPerMs;
        private ProfilerRecorder _allocated, _drawCalls, _triangles, _gfxMemory;
        private int _frames, _timed, _gpuTimed, _gpuRejected, _slowCount, _slowDropped, _collectionsAtStart, _collections, _loadSamples;
        private double _totalMs, _cpuMs, _mainMs, _waitMs, _renderMs, _gpuMs, _simMs, _processTotalMs, _allocatedBytes, _heapGrowth, _hunting;
        private double _drawCallSum, _triangleSum, _otherCpu;
        private float _simMax, _ramStart, _ramMin, _commitMax, _privateMax, _otherCpuMax;
        private double _threadCycles, _processCycles;
        private long _lastHeap, _bytesRead, _frameStart, _frameClock, _loadTotal, _loadIdle, _loadOwn, _nextMachineSample;
        private uint _tick;

        public int MinAlive { get; private set; } = int.MaxValue;

        public PerformanceRecorder() => _cyclesPerMs = HostMachine.CalibrateCyclesPerMs();

        public void Begin(uint tick)
        {
            // Touches the pages now; the first write to a new page costs time.
            Array.Fill(_frameMs, 0f);
            Array.Fill(_processMs, 0f);
            for (int i = 0; i < Pending; i++) _pending[i].Timed = true;
            _allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            _gfxMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            HostMachine.ReadMemory(out _ramStart, out _commitMax, out _privateMax);
            _ramMin = _ramStart;
            HostMachine.ReadLoad(out _loadTotal, out _loadIdle, out _loadOwn);
            _nextMachineSample = Stopwatch.GetTimestamp() + Stopwatch.Frequency;
            _collectionsAtStart = _collections = GC.CollectionCount(0);
            _lastHeap = GC.GetTotalMemory(false);
            _bytesRead = HostMachine.BytesRead();
            _tick = tick;
            _threadCycles = HostMachine.ThreadCycles();
            _processCycles = HostMachine.ProcessCycles();
            _frameStart = Stopwatch.GetTimestamp();
            _frameClock = HostMachine.Clock();
        }

        public void AddFrame(float frameMs, float simMs, uint tick, IZombieHordeView zombies)
        {
            if (_frames == MaxFrames) return;
            double threadCycles = HostMachine.ThreadCycles(), processCycles = HostMachine.ProcessCycles();
            float mainMs = ToMs(threadCycles, _threadCycles), processMs = ToMs(processCycles, _processCycles);
            _threadCycles = threadCycles;
            _processCycles = processCycles;
            long bytesRead = HostMachine.BytesRead();
            int collections = GC.CollectionCount(0);

            int slow = -1;
            if (frameMs > SlowFrameMs)
            {
                if (_slowCount == MaxSlowFrames) _slowDropped++;
                else
                {
                    slow = _slowCount++;
                    _slow[slow] = new SlowFrame
                    {
                        second = (float)((_totalMs + frameMs) / 1000.0), frameMs = frameMs, simMs = simMs, ticks = (int)(tick - _tick),
                        mainCpuMs = mainMs, processCpuMs = processMs, renderThreadMs = -1f, gpuMs = -1f, gcCount = collections - _collections,
                        ioReadBytes = bytesRead < 0L || _bytesRead < 0L ? -1L : bytesRead - _bytesRead
                    };
                }
            }
            _pending[_frames % Pending] = new PendingFrame { Start = _frameClock, Slow = slow };
            _frameStart = Stopwatch.GetTimestamp();
            _frameClock = HostMachine.Clock();
            _tick = tick;
            _bytesRead = bytesRead;
            _collections = collections;

            _processMs[_frames] = processMs;
            _frameMs[_frames++] = frameMs;
            _totalMs += frameMs;
            _simMs += simMs;
            _cpuMs += mainMs;
            _processTotalMs += processMs;
            _simMax = Mathf.Max(_simMax, simMs);
            MinAlive = Mathf.Min(MinAlive, zombies.AliveCount);
            for (int slot = 0; slot < zombies.Capacity; slot++)
                if (zombies.Get(slot).Mode >= ZombieMode.Investigate) _hunting++;
            if (_allocated.Valid) _allocatedBytes += _allocated.LastValue;
            if (_drawCalls.Valid) _drawCallSum += _drawCalls.LastValue;
            if (_triangles.Valid) _triangleSum += _triangles.LastValue;
            long heap = GC.GetTotalMemory(false);
            if (heap > _lastHeap) _heapGrowth += heap - _lastHeap;
            _lastHeap = heap;
            ReadTimings();
            if (_frameStart >= _nextMachineSample) SampleMachine();
        }

        private float ToMs(double now, double before) => _cyclesPerMs > 0.0 && now >= 0.0 && before >= 0.0 ? (float)((now - before) / _cyclesPerMs) : -1f;

        /// <summary>Gives every record to the frame it belongs to: the one that started nearest to its time stamp.</summary>
        private void ReadTimings()
        {
            uint count = FrameTimingManager.GetLatestTimings(Pending, _timing);
            for (int i = 0; i < count; i++)
            {
                long start = (long)_timing[i].frameStartTimestamp;
                int best = -1;
                long bestGap = Stopwatch.Frequency / 200;
                for (int p = 0; p < Pending; p++)
                {
                    long gap = Math.Abs(_pending[p].Start - start);
                    if (gap >= bestGap) continue;
                    bestGap = gap;
                    best = p;
                }
                if (best < 0 || _pending[best].Timed) continue;
                _pending[best].Timed = true;
                AddTiming(_timing[i], _pending[best].Slow);
            }
        }

        private void AddTiming(in FrameTiming timing, int slow)
        {
            _timed++;
            _mainMs += timing.cpuMainThreadFrameTime;
            _waitMs += timing.cpuMainThreadPresentWaitTime;
            _renderMs += timing.cpuRenderThreadFrameTime;
            if (slow >= 0) _slow[slow].renderThreadMs = (float)timing.cpuRenderThreadFrameTime;
            if (timing.gpuFrameTime <= 0.0) return;
            if (timing.gpuFrameTime > MaxPlausibleGpuMs)
            {
                _gpuRejected++;
                return;
            }
            _gpuTimed++;
            _gpuMs += timing.gpuFrameTime;
            if (slow >= 0) _slow[slow].gpuMs = (float)timing.gpuFrameTime;
        }

        private void SampleMachine()
        {
            _nextMachineSample = _frameStart + Stopwatch.Frequency;
            HostMachine.ReadMemory(out float available, out float commit, out float own);
            _ramMin = Mathf.Min(_ramMin, available);
            _commitMax = Mathf.Max(_commitMax, commit);
            _privateMax = Mathf.Max(_privateMax, own);
            if (!HostMachine.ReadLoad(out long total, out long idle, out long ownTime) || total <= _loadTotal) return;
            double busy = total - _loadTotal - (idle - _loadIdle) - (ownTime - _loadOwn);
            float other = Mathf.Max(0f, (float)(100.0 * busy / (total - _loadTotal)));
            _loadTotal = total;
            _loadIdle = idle;
            _loadOwn = ownTime;
            _otherCpu += other;
            _otherCpuMax = Mathf.Max(_otherCpuMax, other);
            _loadSamples++;
        }

        public PerformanceReport Finish()
        {
            var report = new PerformanceReport
            {
                frames = _frames, seconds = (float)(_totalMs / 1000.0), framesTimed = _timed, gpuSamplesRejected = _gpuRejected,
                cpuMsAvg = _cyclesPerMs > 0.0 ? Average(_cpuMs, _frames) : -1f,
                cpuMainThreadMsAvg = Average(_mainMs, _timed), cpuPresentWaitMsAvg = Average(_waitMs, _timed),
                cpuRenderThreadMsAvg = Average(_renderMs, _timed), gpuMsAvg = Average(_gpuMs, _gpuTimed),
                simMsAvg = Average(_simMs, _frames), simMsMax = _simMax,
                gcCollections = GC.CollectionCount(0) - _collectionsAtStart,
                gcAllocBytesPerFrame = Average(_allocated.Valid ? _allocatedBytes : _heapGrowth, _frames),
                gcAllocSource = _allocated.Valid ? "ProfilerRecorder GC Allocated In Frame" : "managed heap growth",
                minAliveZombies = MinAlive, huntingZombiesAvg = Average(_hunting, _frames),
                drawCalls = _drawCallSum > 0.0 ? Average(_drawCallSum, _frames) : -1f,
                triangles = _triangleSum > 0.0 ? Average(_triangleSum, _frames) : -1f,
                gfxMemoryMB = _gfxMemory.Valid && _gfxMemory.CurrentValue > 0 ? _gfxMemory.CurrentValue / (1024f * 1024f) : -1f,
                availableRamMBStart = _ramStart, availableRamMBMin = _ramMin, commitUsedMBMax = _commitMax, processPrivateMBMax = _privateMax,
                otherCpuPercentAvg = Average(_otherCpu, _loadSamples), otherCpuPercentMax = _loadSamples > 0 ? _otherCpuMax : -1f,
                slowFramesDropped = _slowDropped
            };
            FindCauses(report);
            foreach (float ms in _frameMs)
            {
                if (ms > SlowFrameMs) report.framesOver16Ms++;
                if (ms > 33.33f) report.framesOver33Ms++;
                report.frameMsMax = Mathf.Max(report.frameMsMax, ms);
            }
            Speed(external: true, out report.avgFps, out report.low1PercentFps);
            Speed(external: false, out report.avgFpsNoExternal, out report.low1PercentFpsNoExternal);
            return report;
        }

        /// <summary>Was the machine free enough that a bad result must come from the game?</summary>
        public static bool IsQuiet(PerformanceReport report) =>
            report.availableRamMBStart >= MinFreeRamMB && report.otherCpuPercentAvg >= 0f && report.otherCpuPercentAvg <= MaxOtherCpuPercent;

        private void FindCauses(PerformanceReport report)
        {
            var calm = new float[_frames];
            int count = 0;
            for (int i = 0; i < _frames; i++)
                if (_frameMs[i] <= SlowFrameMs) calm[count++] = _processMs[i];
            Array.Sort(calm, 0, count);
            float p95 = count > 0 ? calm[Mathf.Min(count - 1, Mathf.CeilToInt(count * 0.95f) - 1)] : -1f;
            report.processCpuMsAvg = _cyclesPerMs > 0.0 ? Average(_processTotalMs, _frames) : -1f;
            report.processCpuMsP95 = p95;
            report.slowFrames = new SlowFrame[_slowCount];
            for (int i = 0; i < _slowCount; i++)
            {
                _slow[i].cause = Cause(_slow[i], p95);
                report.slowFrames[i] = _slow[i];
                if (_slow[i].cause == "game") report.slowFramesGame++;
                else if (_slow[i].cause == "external") report.slowFramesExternal++;
                else report.slowFramesUnknown++;
            }
        }

        private static string Cause(in SlowFrame frame, float processP95)
        {
            if (frame.mainCpuMs > SlowFrameMs || frame.gpuMs > SlowFrameMs || frame.gcCount > 0) return "game";
            bool known = frame.mainCpuMs >= 0f && frame.processCpuMs >= 0f && frame.renderThreadMs >= 0f && frame.gpuMs >= 0f && processP95 >= 0f;
            bool idle = frame.renderThreadMs <= SlowFrameMs && frame.processCpuMs <= 2f * processP95 && frame.ioReadBytes == 0L;
            return known && idle ? "external" : "unknown";
        }

        private void Speed(bool external, out float average, out float low)
        {
            var sorted = new float[_frames];
            int count = 0, slow = 0;
            double total = 0, slowest = 0;
            for (int i = 0; i < _frames; i++)
            {
                // Slow frames were stored in order, so the n-th one here is _slow[n]. Dropped ones have no cause and stay in.
                bool skip = _frameMs[i] > SlowFrameMs && slow < _slowCount && _slow[slow++].cause == "external" && !external;
                if (skip) continue;
                sorted[count++] = _frameMs[i];
                total += _frameMs[i];
            }
            Array.Sort(sorted, 0, count);
            int worst = Mathf.Max(1, count / 100);
            for (int i = 0; i < worst && i < count; i++) slowest += sorted[count - 1 - i];
            average = count > 0 ? (float)(1000.0 * count / total) : -1f;
            low = count > 0 ? (float)(1000.0 * worst / slowest) : -1f;
        }

        private static float Average(double sum, int count) => count > 0 ? (float)(sum / count) : -1f;

        public void Dispose()
        {
            _allocated.Dispose();
            _drawCalls.Dispose();
            _triangles.Dispose();
            _gfxMemory.Dispose();
        }
    }
}
