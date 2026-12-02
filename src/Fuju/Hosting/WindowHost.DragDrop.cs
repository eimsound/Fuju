using Fuju.Platform;

namespace Fuju;

/// <summary>What drag and drop needs of a window host.</summary>
public sealed partial class WindowHost
{
    /// <summary>
    /// The platform window, or <see langword="null"/> before it exists: a popup mounts its tree first, to measure it,
    /// and creates its surface after.
    /// </summary>
    internal IPlatformWindow? WindowIfCreated => _window;
}
