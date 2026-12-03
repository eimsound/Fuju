namespace Fuju.Platform;

/// <summary>
/// The system's requests to open files with the application: those it was started with (a double-click in the file
/// manager, "Open with") and those it is given while it runs (a file dropped on its Dock icon, a document opened in it
/// on iOS or Android). A platform implements it alongside <see cref="IPlatform"/>; the core finds it by a type test.
/// </summary>
/// <remarks>
/// The core calls <see cref="ObserveOpenRequests"/> once the main window has opened and the application's
/// <see cref="App.OnStarted"/> has run, and only in an application that declares the kinds of file it opens (the
/// feature switch <c>Fuju.OpenFiles.IsSupported</c>, which the build sets from the project's <c>FujuDocumentType</c>
/// items), so an application that opens no files carries none of the platform's code for it. A platform holds the
/// requests that arrive before then and delivers them, in order, when the core starts observing; <see cref="OpenRequestQueue"/>
/// does that.
/// </remarks>
public interface IPlatformOpenRequests
{
    /// <summary>
    /// Sets the callback the platform calls, on the UI thread, with the files and folders the system asks the application
    /// to open (never an empty array), or <see langword="null"/> to stop. Requests that arrived while none was set are
    /// delivered to the new callback before this returns.
    /// </summary>
    /// <param name="requested">The callback, or <see langword="null"/>.</param>
    void ObserveOpenRequests(Action<StorageItem[]>? requested);
}

/// <summary>
/// Holds a platform's open requests (<see cref="IPlatformOpenRequests"/>) until the core observes them, and delivers
/// them in order. UI thread only.
/// </summary>
public sealed class OpenRequestQueue
{
    private Action<StorageItem[]>? _observer;
    private List<StorageItem[]>? _pending;

    /// <summary>Whether the core observes the requests.</summary>
    public bool IsObserved => _observer is not null;

    /// <summary>Sets the callback; what arrived before it is delivered to it now, in order. See <see cref="IPlatformOpenRequests.ObserveOpenRequests"/>.</summary>
    /// <param name="requested">The callback, or <see langword="null"/>.</param>
    public void Observe(Action<StorageItem[]>? requested)
    {
        _observer = requested;
        while (_observer is { } observer && _pending is { Count: > 0 } pending)
        {
            StorageItem[] items = pending[0];
            pending.RemoveAt(0);
            observer(items);
        }
    }

    /// <summary>Delivers a request to the callback, or holds it until one is set. An empty request is dropped.</summary>
    /// <param name="items">The files and folders to open.</param>
    public void Deliver(StorageItem[] items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Length == 0)
            return;
        if (_observer is { } observer)
            observer(items);
        else
            (_pending ??= []).Add(items);
    }

    /// <summary>
    /// The items a command line names: each argument that is the path of an existing file or folder, absolute or relative
    /// to the current directory, in order; the other arguments are left to the application. This is how Windows ("Open
    /// with", a double-click) and a Linux desktop entry's <c>%F</c> hand an application its files.
    /// </summary>
    /// <param name="arguments">The arguments, without the program's own path.</param>
    public static StorageItem[] FromArguments(ReadOnlySpan<string> arguments)
    {
        List<StorageItem>? items = null;
        foreach (string argument in arguments)
        {
            if (string.IsNullOrEmpty(argument) || argument.Contains('\0', StringComparison.Ordinal))
                continue;
            string path;
            try
            {
                path = Path.GetFullPath(argument);
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
            {
                continue;
            }

            if (Directory.Exists(path))
                (items ??= []).Add(FolderItem.FromPath(path));
            else if (File.Exists(path))
                (items ??= []).Add(FileItem.FromPath(path));
        }

        return items is null ? [] : [.. items];
    }
}
