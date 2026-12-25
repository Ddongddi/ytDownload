using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Start suspended so even the first subprocess belongs to the kill-on-close job.
internal sealed class ChildProcess : IDisposable
{
    private readonly object gate = new object();
    private IntPtr job;
    private bool cancelled;

    public void Cancel()
    {
        lock (gate)
        {
            cancelled = true;
            if (job != IntPtr.Zero) TerminateJobObject(job, 1);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (job != IntPtr.Zero) CloseHandle(job);
            job = IntPtr.Zero;
        }
    }

    public int Run(string exe, IEnumerable<string> arguments, Action<string> onLine)
    {
        var command = new StringBuilder(Quote(exe));
        foreach (string arg in arguments) command.Append(' ').Append(Quote(arg));
        var security = new Security { Size = Marshal.SizeOf(typeof(Security)), Inherit = true };
        SafeFileHandle read, write;
        if (!CreatePipe(out read, out write, ref security, 0)) throw new Win32Exception();
        using (read)
        using (write)
        using (var input = CreateFile("NUL", 0x80000000, 3, ref security, 3, 0, IntPtr.Zero))
        {
            if (input.IsInvalid || !SetHandleInformation(read, 1, 0)) throw new Win32Exception();
            var startup = new Startup
            {
                Size = Marshal.SizeOf(typeof(Startup)), Flags = 0x100,
                Input = input.DangerousGetHandle(), Output = write.DangerousGetHandle(),
                Error = write.DangerousGetHandle()
            };
            ProcessInfo process;
            lock (gate)
            {
                if (cancelled) return 1;
                job = CreateJobObject(IntPtr.Zero, null);
                if (job == IntPtr.Zero) throw new Win32Exception();
                var limits = new JobLimits();
                limits.Basic.Flags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                if (!SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf(limits)))
                    throw new Win32Exception();
                if (!CreateProcess(exe, command, IntPtr.Zero, IntPtr.Zero, true, 0x08000004,
                    IntPtr.Zero, Path.GetDirectoryName(exe), ref startup, out process))
                    throw new Win32Exception();
            }
            try
            {
                write.Dispose();
                lock (gate)
                {
                    if (cancelled || !AssignProcessToJobObject(job, process.Process))
                    {
                        int error = Marshal.GetLastWin32Error();
                        TerminateProcess(process.Process, 1);
                        WaitForSingleObject(process.Process, uint.MaxValue);
                        if (cancelled) return 1;
                        throw new Win32Exception(error);
                    }
                    if (ResumeThread(process.Thread) == uint.MaxValue) throw new Win32Exception();
                }
                using (var reader = new StreamReader(new FileStream(read, FileAccess.Read), Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null) onLine(line);
                }
                if (WaitForSingleObject(process.Process, uint.MaxValue) != 0) throw new Win32Exception();
                int exitCode;
                if (!GetExitCodeProcess(process.Process, out exitCode)) throw new Win32Exception();
                // A child may have closed its output stream before it exits.
                Accounting counts;
                do
                {
                    if (!QueryInformationJobObject(job, 1, out counts, Marshal.SizeOf(typeof(Accounting)), IntPtr.Zero))
                        throw new Win32Exception();
                    if (counts.Active != 0) Thread.Sleep(30);
                } while (counts.Active != 0);
                return exitCode;
            }
            finally
            {
                CloseHandle(process.Thread);
                CloseHandle(process.Process);
            }
        }
    }

    internal static string Quote(string value)
    {
        var result = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in value)
        {
            if (c == '\\') { slashes++; continue; }
            result.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
            result.Append(c);
            slashes = 0;
        }
        return result.Append('\\', slashes * 2).Append('"').ToString();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Security { public int Size; public IntPtr Descriptor; public bool Inherit; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Startup
    {
        public int Size;
        public IntPtr Reserved, Desktop, Title;
        public int X, Y, Width, Height, Columns, Rows, Fill, Flags;
        public short Show, ReservedSize;
        public IntPtr ReservedData, Input, Output, Error;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo { public IntPtr Process, Thread; public int ProcessId, ThreadId; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BasicLimits
    {
        public long ProcessTime, JobTime;
        public int Flags;
        public UIntPtr MinWorkingSet, MaxWorkingSet;
        public int ActiveLimit;
        public UIntPtr Affinity;
        public int Priority, Scheduling;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct JobLimits
    {
        public BasicLimits Basic;
        public long ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
        public UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Accounting
    {
        public long UserTime, KernelTime, PeriodUserTime, PeriodKernelTime;
        public int Faults, Total, Active, Terminated;
    }
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, ref Security security, int size);
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool SetHandleInformation(SafeFileHandle handle, int mask, int flags);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, int share, ref Security security, int mode, int flags, IntPtr template);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string path, StringBuilder cmd, IntPtr processSecurity, IntPtr threadSecurity,
        bool inherit, int flags, IntPtr environment, string directory, ref Startup startup, out ProcessInfo info);
    [DllImport("kernel32", SetLastError = true)]
    private static extern IntPtr CreateJobObject(IntPtr security, string name);
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int type, ref JobLimits limits, int size);
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool QueryInformationJobObject(IntPtr job, int type, out Accounting info, int size, IntPtr length);
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32", SetLastError = true)]
    private static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32")]
    private static extern bool TerminateJobObject(IntPtr job, int code);
    [DllImport("kernel32")]
    private static extern bool TerminateProcess(IntPtr process, int code);
    [DllImport("kernel32", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr process, uint delay);
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool GetExitCodeProcess(IntPtr process, out int code);
    [DllImport("kernel32")]
    private static extern bool CloseHandle(IntPtr handle);
}
