using Fuju.Platform;

namespace Fuju.Linux;

/// <summary>The files the application was started with, from its command line.</summary>
public sealed partial class LinuxPlatform : IPlatformOpenRequests
{
    private OpenRequestQueue? _openRequests;

    /// <inheritdoc/>
    /// <remarks>
    /// The arguments of the command line that name existing files or folders (<see cref="OpenRequestQueue.FromArguments"/>),
    /// read when the core first observes: what the desktop entry's <c>Exec=… %F</c> passes when the user opens files with
    /// the application, document portal paths (<c>/run/user/…/doc/…</c>) included. Each launch is a process of its own, so
    /// there are no requests while the application runs.
    /// </remarks>
    public void ObserveOpenRequests(Action<StorageItem[]>? requested)
    {
        RequireUiThread();
        if (_openRequests is null)
        {
            _openRequests = new OpenRequestQueue();
            string[] arguments = Environment.GetCommandLineArgs();
            _openRequests.Deliver(OpenRequestQueue.FromArguments(arguments.AsSpan(Math.Min(1, arguments.Length))));
        }

        _openRequests.Observe(requested);
    }
}
