using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// Watches <c>HKCU\Control Panel\Accessibility</c>, where Settings writes "Always show scrollbars"
/// (<c>DynamicScrollbars</c>), and passes a change to the platform on its UI thread.
/// </summary>
/// <remarks>
/// <para>
/// The setting is not announced by a broadcast the platform can rely on: WinUI itself watches the key
/// (<c>DXamlCore::RegisterForChangeVisualStateOnDynamicScrollbarsRegistryKeySettingChanged</c>), and so does this. The
/// key's notification (<c>RegNotifyChangeKeyValue</c>, thread-agnostic, re-armed after each change) signals an event,
/// which a wait of the system thread pool (<c>RegisterWaitForSingleObject</c>, not the managed thread pool) turns into a
/// <see cref="WindowsPlatform.Post(Action)"/> of the appearance check. Started with the first observer of the
/// appearance, stopped when observing stops.
/// </para>
/// </remarks>
internal static unsafe class RegistryWatcher
{
    private static nint s_key;
    private static nint s_event;
    private static nint s_wait;
    private static WindowsPlatform? s_platform;
    private static Action? s_check;

    /// <summary>Whether a platform is watching the key; for tests.</summary>
    internal static bool IsWatching(WindowsPlatform platform) => s_wait != 0 && ReferenceEquals(s_platform, platform);

    /// <summary>Starts watching for a platform, if not already.</summary>
    public static void Start(WindowsPlatform platform)
    {
        if (s_wait != 0)
            return;
        nint key;
        fixed (char* path = "Control Panel\\Accessibility\0")
        {
            if (Advapi32.RegOpenKeyExW(Advapi32.HKEY_CURRENT_USER, path, 0, Advapi32.KEY_NOTIFY, &key) != Advapi32.ERROR_SUCCESS)
                return;
        }

        nint signal = Kernel32.CreateEventW(null, 0, 0, null);
        if (signal == 0)
        {
            Advapi32.RegCloseKey(key);
            return;
        }

        s_key = key;
        s_event = signal;
        s_platform = platform;
        s_check ??= static () => s_platform?.OnSystemSettingsChanged();
        Arm();
        nint wait;
        if (Kernel32.RegisterWaitForSingleObject(&wait, signal, &Signalled, 0, Kernel32.INFINITE, Kernel32.WT_EXECUTEDEFAULT) == 0)
        {
            Stop(platform);
            return;
        }

        s_wait = wait;
    }

    /// <summary>Stops watching for a platform and releases the key, the event and the wait.</summary>
    public static void Stop(WindowsPlatform platform)
    {
        if (!ReferenceEquals(s_platform, platform))
            return;
        if (s_wait != 0)
            Kernel32.UnregisterWaitEx(s_wait, Kernel32.INVALID_HANDLE_VALUE); // Waits for a running callback.
        if (s_key != 0)
            Advapi32.RegCloseKey(s_key);
        if (s_event != 0)
            Kernel32.CloseHandle(s_event);
        s_wait = s_key = s_event = 0;
        s_platform = null;
    }

    private static void Arm() =>
        Advapi32.RegNotifyChangeKeyValue(s_key, 0, Advapi32.REG_NOTIFY_CHANGE_LAST_SET | Advapi32.REG_NOTIFY_THREAD_AGNOSTIC, s_event, 1);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void Signalled(nint context, byte timedOut)
    {
        if (s_key == 0 || s_platform is not { } platform)
            return;
        Arm();
        platform.Post(s_check!);
    }
}
