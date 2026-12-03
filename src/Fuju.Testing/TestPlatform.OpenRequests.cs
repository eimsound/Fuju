using Fuju.Platform;

namespace Fuju.Testing;

public sealed partial class TestPlatform : IPlatformOpenRequests
{
    private readonly OpenRequestQueue _openRequests = new();

    /// <summary>Whether the core is routing the system's requests to open files to the application (it has started).</summary>
    public bool ObservesOpenRequests => _openRequests.IsObserved;

    /// <inheritdoc/>
    public void ObserveOpenRequests(Action<StorageItem[]>? requested) => _openRequests.Observe(requested);

    /// <summary>
    /// Asks the application to open files as the system does (a double-click in the file manager, a file dropped on the
    /// Dock icon): delivered to <see cref="App.OnOpenFiles"/> at once while the application runs, or held, as a platform
    /// holds the files it was started with, until it has started. Call it before <see cref="App.Run"/> for the files the
    /// application starts with.
    /// </summary>
    /// <param name="items">The files and folders; <see cref="FileItem.FromPath"/> and <see cref="FolderItem.FromPath"/> make them.</param>
    public void RequestOpenFromSystem(params StorageItem[] items) => _openRequests.Deliver(items);
}
