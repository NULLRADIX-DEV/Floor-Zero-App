using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace FloorZero.Engine.Claude;

// Windows starts the process suspended, so no child gets out of the job
// Elsewhere only children seen before stdin closes are killed, a crash leaves its children running
internal sealed partial class ChildProcessJob : IDisposable
{
    private const int ExtendedLimitInformation = 9;
    private const uint KillOnJobClose = 0x2000;

    private readonly SafeFileHandle? _job;
    private readonly int _rootPid;
    private readonly Lock _snapshotLock = new();
    private DescendantSnapshot _snapshot = DescendantSnapshot.Empty;

    private ChildProcessJob(SafeFileHandle? job, int rootPid)
    {
        _job = job;
        _rootPid = rootPid;
    }

    public static (Process Process, ChildProcessJob Job) Start(ProcessStartInfo info, bool killOnClose)
    {
        if (OperatingSystem.IsWindows())
        {
            info.StartSuspended = true;
        }

        var process = Process.Start(info) ?? throw new InvalidOperationException($"{info.FileName} did not start");
        try
        {
            var job = Attach(process, killOnClose);
            if (OperatingSystem.IsWindows())
            {
                process.SafeHandle.Resume();
            }

            return (process, job);
        }
        catch
        {
            process.Kill();
            process.Dispose();
            throw;
        }
    }

    private static ChildProcessJob Attach(Process process, bool killOnClose)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new ChildProcessJob(null, process.Id);
        }

        var job = CreateJob(killOnClose);
        var assigned = AssignProcessToJobObject(job, process.SafeHandle);
        var errorCode = Marshal.GetLastPInvokeError();
        if (!assigned && !process.HasExited)
        {
            job.Dispose();
            throw new Win32Exception(errorCode);
        }

        return new ChildProcessJob(job, process.Id);
    }

    public void RememberChildren()
    {
        lock (_snapshotLock)
        {
            _snapshot = _snapshot.Merge(DescendantSnapshot.Take(_rootPid));
        }
    }

    public void Terminate()
    {
        DescendantSnapshot snapshot;
        lock (_snapshotLock)
        {
            snapshot = _snapshot;
        }

        snapshot.KillSurvivors();
        if (_job is { IsInvalid: false, IsClosed: false } && OperatingSystem.IsWindows())
        {
            TerminateJobObject(_job, 1);
        }
    }

    public void Dispose() => _job?.Dispose();

    [SupportedOSPlatform("windows")]
    private static SafeFileHandle CreateJob(bool killOnClose)
    {
        var job = CreateJobObjectW(0, 0);
        if (job.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        var limits = new ExtendedLimits { LimitFlags = killOnClose ? KillOnJobClose : 0 };
        if (!SetInformationJobObject(job, ExtendedLimitInformation, ref limits, (uint)Marshal.SizeOf<ExtendedLimits>()))
        {
            var error = new Win32Exception(Marshal.GetLastPInvokeError());
            job.Dispose();
            throw error;
        }

        return job;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [SupportedOSPlatform("windows")]
    private static partial SafeFileHandle CreateJobObjectW(nint attributes, nint name);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [SupportedOSPlatform("windows")]
    private static partial bool SetInformationJobObject(SafeFileHandle job, int informationClass, ref ExtendedLimits information, uint size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [SupportedOSPlatform("windows")]
    private static partial bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [SupportedOSPlatform("windows")]
    private static partial bool TerminateJobObject(SafeFileHandle job, uint exitCode);

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperations;
        public ulong WriteOperations;
        public ulong OtherOperations;
        public ulong ReadBytes;
        public ulong WriteBytes;
        public ulong OtherBytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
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
        public IoCounters IoInfo;
        public nuint ProcessMemoryLimit;
        public nuint JobMemoryLimit;
        public nuint PeakProcessMemoryUsed;
        public nuint PeakJobMemoryUsed;
    }
}
