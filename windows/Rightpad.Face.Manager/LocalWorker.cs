using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Rightpad.Face.Manager.Tests")]

namespace Rightpad.Face.Manager;

// Windows x64 only. No name-based process discovery, inherited handles or shell.
internal static class LocalWorker
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Security
    {
        internal int Length;
        internal IntPtr Descriptor;
        internal int Inherit;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(
        string sddl, int revision, out IntPtr descriptor, IntPtr size);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr pointer);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafePipeHandle CreateNamedPipe(string name, uint access, uint mode,
        int count, int outgoing, int incoming, int timeout, ref Security attributes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ProcessIdToSessionId(uint pid, out uint session);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(SafeAccessTokenHandle token, int kind,
        IntPtr data, int bytes, out int length);

    private static SecurityIdentifier LogonSid()
    {
        using var identity = WindowsIdentity.GetCurrent();
        const int TokenLogonSid = 28;
        GetTokenInformation(identity.AccessToken, TokenLogonSid, 0, 0, out int bytes);
        if (bytes < 2 * IntPtr.Size) throw new Win32Exception();
        IntPtr data = Marshal.AllocHGlobal(bytes);
        try
        {
            if (!GetTokenInformation(identity.AccessToken, TokenLogonSid, data, bytes, out _))
                throw new Win32Exception();
            // TOKEN_GROUPS, one SID_AND_ATTRIBUTES aligned to pointer width.
            if (Marshal.ReadInt32(data) != 1) throw new InvalidOperationException("No unique logon SID");
            return new SecurityIdentifier(Marshal.ReadIntPtr(data, IntPtr.Size));
        }
        finally { Marshal.FreeHGlobal(data); }
    }

    internal static NamedPipeServerStream Server(string name)
    {
        var logon = LogonSid();
        // Protected DACL for this logon only, first instance, overlapped,
        // duplex byte stream, remote clients explicitly rejected.
        if (!ConvertStringSecurityDescriptorToSecurityDescriptor(
                $"D:P(A;;GRGW;;;{logon.Value})", 1, out var sd, IntPtr.Zero))
            throw new Win32Exception();
        try
        {
            var sa = new Security { Length = Marshal.SizeOf<Security>(), Descriptor = sd };
            var pipe = CreateNamedPipe(@"\\.\pipe\" + name, 0x40080003, 8, 1, 4096, 4096, 0, ref sa);
            if (pipe.IsInvalid) throw new Win32Exception();
            try { return new NamedPipeServerStream(PipeDirection.InOut, true, false, pipe); }
            catch { pipe.Dispose(); throw; }
        }
        finally { LocalFree(sd); }
    }

    internal static bool Matches(NamedPipeServerStream server, OwnedChild child) =>
        GetNamedPipeClientProcessId(server.SafePipeHandle, out var pid) && pid == child.Pid &&
        ProcessIdToSessionId(pid, out var session) &&
        ProcessIdToSessionId((uint)Environment.ProcessId, out var mine) && mine == session && !child.Exited;
}

internal sealed class OwnedChild : IDisposable
{
    // STARTUPINFOEXW and JOBOBJECT_EXTENDED_LIMIT_INFORMATION on Windows x64.
    [StructLayout(LayoutKind.Explicit, Size = 112)]
    private struct Startup
    {
        [FieldOffset(0)] public int Size;
        [FieldOffset(104)] public IntPtr Attributes;
    }

    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct Limits
    {
        [FieldOffset(16)] public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo
    {
        public IntPtr Process, Thread;
        public uint Pid, Tid;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeFileHandle CreateJobObjectW(IntPtr attributes, IntPtr name);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(SafeFileHandle job, int type, ref Limits data, int size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref nuint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, nuint key,
        IntPtr value, nuint size, IntPtr previous, IntPtr returned);
    [DllImport("kernel32.dll")]
    private static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string path, System.Text.StringBuilder arguments, IntPtr process,
        IntPtr thread, bool inherit, uint flags, IntPtr environment, string directory,
        ref Startup startup, out ProcessInfo info);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsProcessInJob(SafeProcessHandle process, SafeFileHandle job, out bool inside);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeProcessHandle process, uint milliseconds);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeProcess(SafeProcessHandle process, out int code);
    private readonly SafeFileHandle job;
    private readonly SafeProcessHandle process;
    internal SafeProcessHandle Handle => process;
    internal uint Pid { get; }
    internal bool Exited => WaitForSingleObject(process, 0) switch
    {
        0 => true, 258 => false, _ => throw new Win32Exception()
    };
    internal int ExitCode => Exited && GetExitCodeProcess(process, out int code) ? code :
        throw new InvalidOperationException("Exit not verified");

    internal bool Contains(SafeProcessHandle handle) =>
        IsProcessInJob(handle, job, out bool inside) && inside;

    internal OwnedChild(string executable, string directory, params string[] args)
    {
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
            !Path.IsPathFullyQualified(executable) || !Path.IsPathFullyQualified(directory))
            throw new NotSupportedException("Absolute Windows x64 launch required");
        string Quote(string part) => part.IndexOfAny(['"', '\0']) < 0 && !part.EndsWith('\\')
            ? "\"" + part + "\"" : throw new ArgumentException("Invalid launch argument");
        var command = new System.Text.StringBuilder(string.Join(" ", args.Prepend(executable).Select(Quote)));
        job = CreateJobObjectW(0, 0);
        if (job.IsInvalid) throw new Win32Exception();
        try
        {
            var limits = new Limits { Flags = 0x2000 }; // KILL_ON_JOB_CLOSE
            if (!SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf<Limits>()))
                throw new Win32Exception();
            nuint size = 0;
            InitializeProcThreadAttributeList(0, 1, 0, ref size);
            if (size == 0) throw new Win32Exception();
            IntPtr list = Marshal.AllocHGlobal(checked((int)size + IntPtr.Size));
            bool initialized = false;
            try
            {
                initialized = InitializeProcThreadAttributeList(list, 1, 0, ref size);
                if (!initialized) throw new Win32Exception();
                IntPtr value = list + checked((int)size);
                Marshal.WriteIntPtr(value, job.DangerousGetHandle());
                // PROC_THREAD_ATTRIBUTE_JOB_LIST: already owned at creation.
                if (!UpdateProcThreadAttribute(list, 0, 0x2000D, value, (nuint)IntPtr.Size, 0, 0))
                    throw new Win32Exception();
                var startup = new Startup { Size = Marshal.SizeOf<Startup>(), Attributes = list };
                // CREATE_NO_WINDOW | EXTENDED_STARTUPINFO_PRESENT
                if (!CreateProcess(executable, command, 0, 0, false, 0x08080000, 0, directory,
                        ref startup, out var info)) throw new Win32Exception();
                using var thread = new SafeWaitHandle(info.Thread, true);
                process = new SafeProcessHandle(info.Process, true);
                Pid = info.Pid;
                if (!Contains(process)) throw new InvalidOperationException("Worker outside its job");
            }
            finally
            {
                if (initialized) DeleteProcThreadAttributeList(list);
                Marshal.FreeHGlobal(list);
            }
        }
        catch { job.Dispose(); process?.Dispose(); throw; }
    }

    internal void CloseJob() => job.Dispose();

    public void Dispose()
    {
        job.Dispose();
        process.Dispose();
    }
}
