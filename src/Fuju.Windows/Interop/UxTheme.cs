using System.Runtime.InteropServices;

namespace Fuju.Windows.Interop;

/// <summary><c>RTL_OSVERSIONINFOW</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RTL_OSVERSIONINFOW
{
    public uint Size;
    public uint MajorVersion;
    public uint MinorVersion;
    public uint BuildNumber;
    public uint PlatformId;
    public fixed char CSDVersion[128];
}

/// <summary>
/// The light or dark theme of the popup menus the system draws for this process, through the functions of
/// <c>uxtheme.dll</c>.
/// </summary>
/// <remarks>
/// <para>
/// Windows has no documented way to give a Win32 popup menu the dark theme. <c>uxtheme.dll</c> exports, by ordinal
/// only, <c>SetPreferredAppMode</c> (135), which sets for the whole process whether menus are drawn light or dark
/// whatever the app mode in Settings, and <c>FlushMenuThemes</c> (136), which makes the next menu use that. They are
/// looked up at run time, never imported: an executable that imports a function the system lacks is refused by the
/// loader before it runs.
/// </para>
/// <para>
/// Ordinal 135 is <c>SetPreferredAppMode</c> from Windows 10 version 1903 (build 18362) on; in version 1809 it is
/// <c>AllowDarkModeForApp</c>, with another meaning, and earlier versions export no such functions. An export without
/// a name cannot be asked for by what it is, so the build number (<c>RtlGetVersion</c>, which reports the system's own
/// version whatever the executable's manifest says) decides whether the ordinals are used; before 1903 menus keep the
/// light theme.
/// </para>
/// </remarks>
internal static unsafe class UxTheme
{
    /// <summary>The first build whose <c>uxtheme.dll</c> ordinal 135 is <c>SetPreferredAppMode</c> (Windows 10 version 1903).</summary>
    internal const uint SetPreferredAppModeBuild = 18362;

    // PreferredAppMode.
    private const int ForceDark = 2;
    private const int ForceLight = 3;

    private static bool s_resolved;
    private static delegate* unmanaged<int, int> s_setPreferredAppMode;
    private static delegate* unmanaged<void> s_flushMenuThemes;
    private static int s_mode = -1;

    /// <summary>Whether the system lets this process choose the theme of its popup menus.</summary>
    internal static bool CanThemeMenus
    {
        get
        {
            Resolve();
            return s_setPreferredAppMode != null && s_flushMenuThemes != null;
        }
    }

    /// <summary>
    /// Makes the popup menus the system draws for this process dark or light from now on; does nothing where the system
    /// does not let the process choose.
    /// </summary>
    internal static void SetMenuTheme(bool dark)
    {
        if (!CanThemeMenus)
            return;
        int mode = dark ? ForceDark : ForceLight;
        if (mode == s_mode)
            return;
        s_mode = mode;
        s_setPreferredAppMode(mode);
        s_flushMenuThemes();
    }

    /// <summary>The system's build number, from <c>ntdll.dll</c>'s <c>RtlGetVersion</c>; 0 if it cannot be read.</summary>
    internal static uint SystemBuild()
    {
        nint ntdll;
        fixed (char* name = "ntdll.dll")
            ntdll = Kernel32.GetModuleHandleW(name);
        if (ntdll == 0)
            return 0;
        delegate* unmanaged<RTL_OSVERSIONINFOW*, int> getVersion;
        fixed (byte* proc = "RtlGetVersion\0"u8)
            getVersion = (delegate* unmanaged<RTL_OSVERSIONINFOW*, int>)Kernel32.GetProcAddress(ntdll, proc);
        if (getVersion == null)
            return 0;
        RTL_OSVERSIONINFOW info = default;
        info.Size = (uint)sizeof(RTL_OSVERSIONINFOW);
        return getVersion(&info) == 0 ? info.BuildNumber : 0;
    }

    private static void Resolve()
    {
        if (s_resolved)
            return;
        s_resolved = true;
        if (SystemBuild() < SetPreferredAppModeBuild)
            return;
        nint module;
        fixed (char* name = "uxtheme.dll")
            module = Kernel32.LoadLibraryExW(name, 0, Kernel32.LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (module == 0)
            return;
        s_setPreferredAppMode = (delegate* unmanaged<int, int>)Kernel32.GetProcAddress(module, (byte*)135);
        s_flushMenuThemes = (delegate* unmanaged<void>)Kernel32.GetProcAddress(module, (byte*)136);
    }
}
