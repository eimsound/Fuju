using System.Collections;
using System.Runtime.InteropServices;
using Fuju.Linux.Interop;

namespace Fuju.Linux.Platform;

/// <summary>
/// Opens a URI with <c>xdg-open</c>, where the desktop portal does not: started as a child process with the URI as its
/// one argument, never through a shell.
/// </summary>
/// <remarks>
/// <para>
/// <b>Finding it.</b> The first <c>xdg-open</c> that is an executable file in a directory of <c>PATH</c>
/// (<c>/bin:/usr/bin</c> when <c>PATH</c> is unset or empty), read from the process environment as .NET sees it.
/// Relative directories in <c>PATH</c> are not searched.
/// </para>
/// <para>
/// <b>Starting it.</b> <c>posix_spawn</c> with the found path; the environment is the process's as .NET sees it (what
/// <see cref="Environment.SetEnvironmentVariable(string, string)"/> set included, as for
/// <c>System.Diagnostics.Process</c>), standard input, output and error are <c>/dev/null</c>, the child runs in a
/// session of its own (so a terminal's interrupt does not reach the program it opens), with no signal blocked and
/// <c>SIGPIPE</c>, which .NET ignores, back to its default. Descriptors are not passed on: this assembly and the runtime
/// open theirs close-on-exec.
/// </para>
/// <para>
/// <b>The result.</b> Whether <c>xdg-open</c> exited with status 0: it exits 3 or 4 when the desktop has no program for
/// the URI or that program failed to start. A thread of its own waits for it (<c>waitpid</c>, which also reaps it) and
/// posts the status to the UI thread. Where <c>xdg-open</c> runs the program in the foreground (a browser started by
/// its generic fallback) it does not exit while the program runs, so after <see cref="ExitWait"/> milliseconds still
/// running counts as taken. Not found or not started (<c>posix_spawn</c> failed) is false at once.
/// </para>
/// </remarks>
internal static unsafe class XdgOpen
{
    /// <summary>How long the result waits for <c>xdg-open</c> to exit before taking a running one as success.</summary>
    internal const int ExitWait = 3000; // Ours: well above what xdg-open takes to hand a URI to a running desktop.

    /// <summary>The path of <c>xdg-open</c> on <c>PATH</c>, or null.</summary>
    public static string? Find()
    {
        string search = Environment.GetEnvironmentVariable("PATH") is { Length: > 0 } path ? path : "/bin:/usr/bin";
        foreach (string directory in search.Split(':'))
        {
            if (!directory.StartsWith('/'))
                continue;
            string candidate = Path.Join(directory, "xdg-open");
            if (File.Exists(candidate) && IsExecutable(candidate))
                return candidate;
        }
        return null;
    }

    private static bool IsExecutable(string path)
    {
        nint text = Marshal.StringToCoTaskMemUTF8(path);
        try
        {
            return Libc.access((byte*)text, Libc.X_OK) == 0;
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    /// <summary>
    /// Starts <c>xdg-open</c> with <paramref name="uri"/> and completes <paramref name="result"/> on the UI thread with
    /// whether it took the URI (see the remarks). UI thread.
    /// </summary>
    public static void Open(LinuxPlatform platform, string uri, TaskCompletionSource<bool> result)
    {
        int pid = Find() is { } program ? Spawn(program, uri) : -1;
        if (pid <= 0)
        {
            result.TrySetResult(false);
            return;
        }
        new Child(platform, pid, result).Watch();
    }

    /// <summary>Starts <paramref name="program"/> with <paramref name="argument"/>; the process id, or -1.</summary>
    private static int Spawn(string program, string argument)
    {
        byte* actions = stackalloc byte[Libc.SpawnStructSize];
        byte* attributes = stackalloc byte[Libc.SpawnStructSize];
        byte* mask = stackalloc byte[Libc.SpawnStructSize];
        byte* defaults = stackalloc byte[Libc.SpawnStructSize];
        IDictionary variables = Environment.GetEnvironmentVariables();
        nint* environment = (nint*)NativeMemory.AllocZeroed((nuint)(variables.Count + 1), (nuint)sizeof(nint));
        nint path = Marshal.StringToCoTaskMemUTF8(program);
        nint text = Marshal.StringToCoTaskMemUTF8(argument);
        Libc.posix_spawn_file_actions_init(actions);
        Libc.posix_spawnattr_init(attributes);
        try
        {
            int count = 0;
            foreach (DictionaryEntry variable in variables)
                environment[count++] = Marshal.StringToCoTaskMemUTF8((string)variable.Key + "=" + (string?)variable.Value);

            fixed (byte* devNull = "/dev/null\0"u8)
            {
                Libc.posix_spawn_file_actions_addopen(actions, 0, devNull, Libc.O_RDONLY, 0);
                Libc.posix_spawn_file_actions_addopen(actions, 1, devNull, Libc.O_WRONLY, 0);
                Libc.posix_spawn_file_actions_addopen(actions, 2, devNull, Libc.O_WRONLY, 0);
            }
            Libc.sigemptyset(mask);
            Libc.posix_spawnattr_setsigmask(attributes, mask);
            Libc.sigemptyset(defaults);
            Libc.sigaddset(defaults, Libc.SIGPIPE);
            Libc.posix_spawnattr_setsigdefault(attributes, defaults);
            Libc.posix_spawnattr_setflags(attributes, Libc.POSIX_SPAWN_SETSIGMASK | Libc.POSIX_SPAWN_SETSIGDEF | Libc.POSIX_SPAWN_SETSID);

            byte** argv = stackalloc byte*[3];
            argv[0] = (byte*)path;
            argv[1] = (byte*)text;
            argv[2] = null;
            int pid;
            return Libc.posix_spawn(&pid, (byte*)path, actions, attributes, argv, (byte**)environment) == 0 ? pid : -1;
        }
        finally
        {
            Libc.posix_spawnattr_destroy(attributes);
            Libc.posix_spawn_file_actions_destroy(actions);
            for (nint* variable = environment; *variable != 0; variable++)
                Marshal.FreeCoTaskMem(*variable);
            NativeMemory.Free(environment);
            Marshal.FreeCoTaskMem(text);
            Marshal.FreeCoTaskMem(path);
        }
    }

    /// <summary>A started <c>xdg-open</c>: the thread that waits for it and the timer that bounds the wait for the result.</summary>
    private sealed class Child(LinuxPlatform platform, int pid, TaskCompletionSource<bool> result)
    {
        private TimerSource? _timer;

        public void Watch()
        {
            _timer = new TimerSource(platform.Loop, _ => Settle(true));
            _timer.Start(ExitWait, 0);
            // Small: the thread only waits. It ends when xdg-open does.
            Thread waiter = new(static state => ((Child)state!).Wait(), 64 * 1024) { IsBackground = true, Name = "xdg-open" };
            waiter.Start(this);
        }

        private void Wait()
        {
            int status = 0;
            int reaped;
            do
                reaped = Libc.waitpid(pid, &status, 0);
            while (reaped < 0 && Marshal.GetLastPInvokeError() == Libc.EINTR);
            // Reaped elsewhere (ECHILD: the application ignores SIGCHLD, or reaps every child itself): it was started.
            bool taken = reaped < 0 || status == 0; // status 0: exited (no signal), with status 0
            platform.Post(() => Settle(taken));
        }

        private void Settle(bool taken)
        {
            if (_timer is null)
                return;
            _timer.Dispose();
            _timer = null;
            result.TrySetResult(taken);
        }
    }
}
