namespace Fuju.Apple.Interop;

/// <summary>
/// Loads the system's user-interface framework, AppKit on macOS, which nothing else is guaranteed to load.
/// </summary>
/// <remarks>
/// <para>
/// AppKit's classes are only ever looked up by name, so no import binds to it: on the JIT runtime nothing
/// loads it, and a linker that drops unreferenced libraries would drop its load command.
/// </para>
/// <para>
/// It must also be loaded before Core Text creates its first font. UIFoundation keeps one font cache for
/// Core Text and AppKit; entries that Core Text creates while AppKit is absent are later handed to AppKit,
/// which sends them messages they do not understand and the process aborts in <c>+[NSFont systemFontOfSize:]</c>
/// as soon as AppKit builds a window's title bar. <see cref="Typography.CoreTextSystem"/> therefore calls
/// <see cref="EnsureLoaded"/> before anything else, as the macOS platform layer does.
/// </para>
/// <para>Thread-safe: loading is idempotent, so a race only loads twice.</para>
/// </remarks>
internal static class UIFramework
{
    private static volatile bool s_loaded;

    /// <summary>Loads the framework if it is not loaded yet.</summary>
    public static void EnsureLoaded()
    {
        if (s_loaded)
            return;
        if (OperatingSystem.IsMacOS())
            LibSystem.LoadFramework(Libraries.AppKit);
        s_loaded = true;
    }
}
