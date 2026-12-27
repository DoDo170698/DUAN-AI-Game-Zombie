using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GameZombie.Client
{
    /// <summary>
    /// Processor time, memory and disk counters of Windows. The counters are cumulative; every read returns -1 when the
    /// platform has no answer. Never reads anything about other processes by name.
    /// </summary>
    internal static class HostMachine
    {
        private const int CalibrationRounds = 8;

        /// <summary>
        /// Clock cycles per millisecond, from a loop that keeps the processor busy. The highest of several rounds counts,
        /// because an interrupted round measures too few cycles.
        /// </summary>
        public static double CalibrateCyclesPerMs()
        {
            double best = -1.0;
            for (int round = 0; round < CalibrationRounds; round++)
            {
                double before = ThreadCycles();
                long start = Stopwatch.GetTimestamp(), end = start + Stopwatch.Frequency / 200, now;
                do now = Stopwatch.GetTimestamp(); while (now < end);
                double after = ThreadCycles();
                if (before < 0.0 || after < 0.0) return -1.0;
                best = Math.Max(best, (after - before) * Stopwatch.Frequency / (1000.0 * (now - start)));
            }
            return best;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static readonly IntPtr Process = new IntPtr(-1), Thread = new IntPtr(-2);

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length, Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtended;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters { public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessMemory
        {
            public uint Size, PageFaults;
            public UIntPtr PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool, PeakNonPagedPool, NonPagedPool, PageFile, PeakPageFile, Private;
        }

        [DllImport("kernel32.dll")] private static extern bool QueryPerformanceCounter(out long count);
        [DllImport("kernel32.dll")] private static extern bool QueryThreadCycleTime(IntPtr thread, out ulong cycles);
        [DllImport("kernel32.dll")] private static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);
        [DllImport("kernel32.dll")] private static extern bool GetProcessIoCounters(IntPtr process, out IoCounters counters);
        [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32.dll")] private static extern bool K32GetProcessMemoryInfo(IntPtr process, ref ProcessMemory memory, uint size);

        /// <summary>The clock of FrameTiming time stamps. Stopwatch runs at the same rate but starts at another zero.</summary>
        public static long Clock() => QueryPerformanceCounter(out long count) ? count : 0L;
        /// <summary>Cycles the calling thread really spent running. Waiting and being interrupted do not count.</summary>
        public static double ThreadCycles() => QueryThreadCycleTime(Thread, out ulong cycles) ? cycles : -1.0;
        public static double ProcessCycles() => QueryProcessCycleTime(Process, out ulong cycles) ? cycles : -1.0;
        public static long BytesRead() => GetProcessIoCounters(Process, out IoCounters counters) ? (long)counters.ReadBytes : -1L;

        public static void ReadMemory(out float availableMB, out float commitMB, out float privateMB)
        {
            const float mb = 1024f * 1024f;
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            bool known = GlobalMemoryStatusEx(ref status);
            availableMB = known ? status.AvailablePhysical / mb : -1f;
            commitMB = known ? (status.TotalPageFile - status.AvailablePageFile) / mb : -1f;
            var memory = new ProcessMemory { Size = (uint)Marshal.SizeOf<ProcessMemory>() };
            privateMB = K32GetProcessMemoryInfo(Process, ref memory, memory.Size) ? memory.Private.ToUInt64() / mb : -1f;
        }

        /// <summary>Busy time of all cores together and of this process, in the same unit as the total.</summary>
        public static bool ReadLoad(out long total, out long idle, out long own)
        {
            total = idle = own = 0;
            // Kernel time already contains idle time.
            if (!GetSystemTimes(out idle, out long kernel, out long user)) return false;
            if (!GetProcessTimes(Process, out _, out _, out long ownKernel, out long ownUser)) return false;
            total = kernel + user;
            own = ownKernel + ownUser;
            return true;
        }
#else
        public static long Clock() => 0L;
        public static double ThreadCycles() => -1.0;
        public static double ProcessCycles() => -1.0;
        public static long BytesRead() => -1L;
        public static void ReadMemory(out float availableMB, out float commitMB, out float privateMB) => availableMB = commitMB = privateMB = -1f;
        public static bool ReadLoad(out long total, out long idle, out long own)
        {
            total = idle = own = 0;
            return false;
        }
#endif
    }
}
