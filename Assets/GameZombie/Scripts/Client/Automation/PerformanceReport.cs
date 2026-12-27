using System;

namespace GameZombie.Client
{
    /// <summary>Fields of the JSON report. Times are milliseconds; -1 means the platform gave no value.</summary>
    [Serializable]
    public sealed class PerformanceReport
    {
        /// <summary>The -gz-view of this run; horde-close when none was given.</summary>
        public string view;
        /// <summary>False when the run says nothing about the game: wrong load, or a busy machine spoiled it.</summary>
        public bool valid;
        public string invalidReason = "";
        public float avgFps, low1PercentFps;
        /// <summary>The same without the frames another program caused. Only for sorting runs, never for passing.</summary>
        public float avgFpsNoExternal, low1PercentFpsNoExternal;
        /// <summary>Processor time the main thread really used.</summary>
        public float cpuMsAvg;
        /// <summary>Wall-clock times of FrameTimingManager. They contain waiting.</summary>
        public float cpuMainThreadMsAvg, cpuPresentWaitMsAvg;
        public float cpuRenderThreadMsAvg, gpuMsAvg, simMsAvg, simMsMax, frameMsMax;
        public float processCpuMsAvg, processCpuMsP95;
        public int gcCollections;
        public float gcAllocBytesPerFrame;
        public string gcAllocSource;
        /// <summary>Zombies chasing, investigating or fighting. Far below 150 means the load was not real.</summary>
        public float huntingZombiesAvg;
        public int droppedTicks, minAliveZombies, zombiesKilled, frames;
        public float zombiesWithin10mAvg, zombiesInViewAvg, corpsesAvg;
        public int survivorsInViewMin;
        /// <summary>Share of the frames with the boss in the picture.</summary>
        public float bossInViewShare;
        /// <summary>The phase during the whole measurement, or "changed".</summary>
        public string matchPhase;
        public float seconds;
        public int errors;
        public bool wideCamera;
        public int framesOver16Ms, framesOver33Ms;
        /// <summary>GPU timestamps the driver returned as nonsense; left out of gpuMsAvg.</summary>
        public int gpuSamplesRejected;
        /// <summary>Frames whose FrameTimingManager record was found, out of frames.</summary>
        public int framesTimed;
        /// <summary>Frames above 16.67 ms with their cause. The same second in every run points at the game.</summary>
        public SlowFrame[] slowFrames;
        public int slowFramesDropped, slowFramesGame, slowFramesExternal, slowFramesUnknown;
        public float availableRamMBStart, availableRamMBMin, commitUsedMBMax, processPrivateMBMax;
        /// <summary>Load of the whole machine without this game.</summary>
        public float otherCpuPercentAvg, otherCpuPercentMax;
        public string qualityTier;
        public float renderScale;
        public float drawCalls, triangles, gfxMemoryMB;
        /// <summary>Per LOD, nearest first; -1 until the zombies have LODs.</summary>
        public float[] visibleZombiesPerLod = { -1f, -1f, -1f, -1f };
        public ulong seed;
        public int width, height;
        public string graphicsDevice, graphicsApi, processor;
    }

    /// <summary>One frame above 16.67 ms. mainCpuMs and processCpuMs are processor time, the rest is wall-clock time.</summary>
    [Serializable]
    public struct SlowFrame
    {
        public float second, frameMs, simMs;
        public int ticks;
        public float mainCpuMs, processCpuMs, renderThreadMs, gpuMs;
        public int gcCount;
        public long ioReadBytes;
        /// <summary>game, external or unknown. Unknown counts against the game.</summary>
        public string cause;
    }
}
