using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Kamala.Domain;
using Microsoft.Win32.SafeHandles;

namespace Kamala.Infrastructure.Processes;

/// <summary>
/// OS-enforced limits for one engine run (R-002, D-017). Windows: a Job Object (memory cap per process, process-count
/// cap, no breakaway, no desktop/clipboard access, no crash dialogs, and every process killed when the run ends).
/// Linux: kernel resource limits on the engine process (memory, file size, no core dumps), inherited by its children.
/// Applied right after start; imgcore and docengine block on stdin until then. Failure to confine fails the run.
/// </summary>
internal sealed class EngineSandbox : IDisposable
{
    internal const long MaxFileBytes = 2L * 1024 * 1024 * 1024;
    private const uint MaxProcesses = 16;

    private readonly SafeJobHandle? _job;

    private EngineSandbox(SafeJobHandle? job) => _job = job;

    public static EngineSandbox Confine(Process process, long memoryBytes)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return new EngineSandbox(Windows.Confine(process, memoryBytes));
            if (OperatingSystem.IsLinux())
                Linux.Confine(process.Id, memoryBytes);
            return new EngineSandbox(null);
        }
        catch (Win32Exception ex)
        {
            throw new ProcessingFailedException("Could not confine the engine process.", ex);
        }
    }

    /// <summary>Kills whatever the engine left running, so no process outlives its run (Windows).</summary>
    public void EndRun()
    {
        if (_job is { IsInvalid: false })
            _ = Windows.TerminateJobObject(_job, 1);
    }

    public void Dispose() => _job?.Dispose();

    private static class Windows
    {
        private const int ExtendedLimitInformation = 9;
        private const int BasicUiRestrictions = 4;
        private const uint LimitActiveProcess = 0x8;
        private const uint LimitProcessMemory = 0x100;
        private const uint LimitDieOnUnhandledException = 0x400;
        private const uint LimitKillOnJobClose = 0x2000;
        private const uint UiLimitAll = 0xFF; // handles, clipboard, system parameters, display, atoms, desktop, exit

        public static SafeJobHandle Confine(Process process, long memoryBytes)
        {
            var job = CreateJobObjectW(IntPtr.Zero, IntPtr.Zero);
            if (job.IsInvalid)
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            try
            {
                var limits = new ExtendedLimits
                {
                    Basic = new BasicLimits
                    {
                        LimitFlags = LimitActiveProcess | LimitDieOnUnhandledException | LimitKillOnJobClose
                                     | (memoryBytes > 0 ? LimitProcessMemory : 0),
                        ActiveProcessLimit = MaxProcesses,
                    },
                    ProcessMemoryLimit = memoryBytes > 0 ? (nuint)memoryBytes : 0,
                };
                Check(SetInformationJobObject(job, ExtendedLimitInformation, ref limits, (uint)Marshal.SizeOf<ExtendedLimits>()));
                var ui = new UiRestrictions { Class = UiLimitAll };
                Check(SetInformationJobObject(job, BasicUiRestrictions, ref ui, (uint)Marshal.SizeOf<UiRestrictions>()));
                Check(AssignProcessToJobObject(job, process.Handle));
                return job;
            }
            catch
            {
                job.Dispose();
                throw;
            }
        }

        private static void Check(bool ok)
        {
            if (!ok)
                throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeJobHandle CreateJobObjectW(IntPtr attributes, IntPtr name);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(SafeJobHandle job, int infoClass, ref ExtendedLimits info, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(SafeJobHandle job, int infoClass, ref UiRestrictions info, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AssignProcessToJobObject(SafeJobHandle job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool TerminateJobObject(SafeJobHandle job, uint exitCode);

        [StructLayout(LayoutKind.Sequential)]
        private struct BasicLimits
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public nuint MinimumWorkingSetSize;
            public nuint MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public nuint Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ExtendedLimits
        {
            public BasicLimits Basic;
            public IoCounters IoInfo;
            public nuint ProcessMemoryLimit;
            public nuint JobMemoryLimit;
            public nuint PeakProcessMemoryUsed;
            public nuint PeakJobMemoryUsed;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct UiRestrictions
        {
            public uint Class;
        }
    }

    private static class Linux
    {
        private const int RlimitFsize = 1;
        private const int RlimitData = 2;
        private const int RlimitCore = 4;
        private const int NoSuchProcess = 3; // ESRCH: the engine already exited, nothing left to confine

        public static void Confine(int pid, long memoryBytes)
        {
            Set(pid, RlimitCore, 0);
            Set(pid, RlimitFsize, MaxFileBytes);
            if (memoryBytes > 0)
                Set(pid, RlimitData, memoryBytes);
        }

        private static void Set(int pid, int resource, long value)
        {
            var limit = new RLimit { Current = (ulong)value, Max = (ulong)value };
            if (prlimit(pid, resource, ref limit, IntPtr.Zero) != 0 && Marshal.GetLastPInvokeError() is var error && error != NoSuchProcess)
                throw new Win32Exception(error);
        }

        [DllImport("libc.so.6", SetLastError = true)]
        private static extern int prlimit(int pid, int resource, ref RLimit newLimit, IntPtr oldLimit);

        [StructLayout(LayoutKind.Sequential)]
        private struct RLimit
        {
            public ulong Current;
            public ulong Max;
        }
    }

    private sealed class SafeJobHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public SafeJobHandle() : base(ownsHandle: true) { }

        protected override bool ReleaseHandle() => CloseHandle(handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
