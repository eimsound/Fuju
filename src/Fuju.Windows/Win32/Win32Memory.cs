using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The system's low-memory notification, for <see cref="Platform.IPlatform.ObserveMemoryPressure"/>: a critical
/// warning when the available physical memory falls below the system's low threshold.
/// </summary>
/// <remarks>
/// <c>CreateMemoryResourceNotification</c> gives two events that stay signalled while memory is low
/// (<c>LowMemoryResourceNotification</c>, about 32 MB per 4 GB of memory, 64 MB at most) or plentiful
/// (<c>HighMemoryResourceNotification</c>, about three times that). One wait of the system thread pool, for one signal,
/// watches the low event; when it fires, the warning is posted to the UI thread and the wait moves to the high event,
/// which brings it back to the low one once memory has recovered. A shortage is reported once, however long it lasts.
/// The low threshold is close to exhaustion: the warning is critical.
/// </remarks>
internal static unsafe class Win32Memory
{
    private const int LowMemoryResourceNotification = 0;
    private const int HighMemoryResourceNotification = 1;
    private const uint WT_EXECUTEONLYONCE = 0x8;

    private static nint s_low;
    private static nint s_high;
    private static nint s_wait;
    private static bool s_waitingForLow;
    private static WindowsPlatform? s_platform;
    private static Action<bool>? s_warned;
    private static Action? s_fired;

    /// <summary>Whether the notification is watched; for tests.</summary>
    internal static bool IsWatching => s_wait != 0;

    /// <summary>Starts (or, with <see langword="null"/>, stops) reporting warnings to <paramref name="platform"/>. UI thread.</summary>
    public static void Observe(WindowsPlatform platform, Action<bool>? warned)
    {
        if (warned is null)
        {
            if (ReferenceEquals(s_platform, platform))
                Stop();
            return;
        }

        s_warned = warned;
        if (s_platform is not null)
            return;
        s_low = Kernel32.CreateMemoryResourceNotification(LowMemoryResourceNotification);
        s_high = Kernel32.CreateMemoryResourceNotification(HighMemoryResourceNotification);
        if (s_low == 0 || s_high == 0)
        {
            Stop();
            return;
        }

        s_platform = platform;
        s_fired ??= static () => OnFired();
        Wait(low: true);
    }

    /// <summary>Waits, once, for the low event or for the high one.</summary>
    private static void Wait(bool low)
    {
        nint wait;
        s_waitingForLow = low;
        s_wait = Kernel32.RegisterWaitForSingleObject(&wait, low ? s_low : s_high, &Signalled, 0, Kernel32.INFINITE, WT_EXECUTEONLYONCE) != 0 ? wait : 0;
    }

    private static void Stop()
    {
        if (s_wait != 0)
            Kernel32.UnregisterWaitEx(s_wait, Kernel32.INVALID_HANDLE_VALUE); // Waits for a running callback.
        if (s_low != 0)
            Kernel32.CloseHandle(s_low);
        if (s_high != 0)
            Kernel32.CloseHandle(s_high);
        s_wait = s_low = s_high = 0;
        s_platform = null;
        s_warned = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void Signalled(nint context, byte timedOut) => s_platform?.Post(s_fired!);

    /// <summary>On the UI thread: the wait fired; the next one watches the other event.</summary>
    private static void OnFired()
    {
        if (s_platform is null || s_wait == 0)
            return; // Stopped meanwhile.
        Kernel32.UnregisterWaitEx(s_wait, Kernel32.INVALID_HANDLE_VALUE); // A wait for one signal is released all the same.
        bool wasLow = s_waitingForLow;
        Wait(low: !wasLow);
        if (wasLow)
            s_warned?.Invoke(true);
    }
}
