namespace Fuju.Linux.Interop;

/// <summary>
/// The libraries this assembly binds to: two directly, every other one at run time.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Libc"/> and <see cref="Native"/> are named by native imports and listed for direct binding in
/// <c>build/Fuju.Linux.targets</c>: glibc is linked into every executable anyway, and Fuju's native library is a static
/// archive. Keep the two in sync.
/// </para>
/// <para>
/// The window-system libraries are opened with <c>dlopen</c> when a backend starts and their functions are called
/// through function pointers (<see cref="SharedLibrary"/>), so that a machine without X11's libraries still runs on
/// Wayland and the other way round: an executable names none of them. A lazily bound import would do the same, but
/// would bring the runtime's library resolution into every executable.
/// </para>
/// </remarks>
internal static class Libraries
{
    /// <summary>glibc (2.34 and later also holds <c>dlopen</c>, <c>dlsym</c> and the threading functions).</summary>
    public const string Libc = "libc";

    /// <summary>Fuju's native library (wgpu-native and the other Rust components), linked statically.</summary>
    public const string Native = "fuju_native";

    public const string WaylandClient = "libwayland-client.so.0";
    public const string WaylandCursor = "libwayland-cursor.so.0";
    public const string XkbCommon = "libxkbcommon.so.0";
    public const string XkbCommonX11 = "libxkbcommon-x11.so.0";
    public const string Xcb = "libxcb.so.1";
    public const string XcbXkb = "libxcb-xkb.so.1";
    public const string XcbXInput = "libxcb-xinput.so.0";
    public const string XcbPresent = "libxcb-present.so.0";
    public const string XcbSync = "libxcb-sync.so.1";
    public const string X11 = "libX11.so.6";
    public const string X11Xcb = "libX11-xcb.so.1";
    public const string Xcursor = "libXcursor.so.1";
}
