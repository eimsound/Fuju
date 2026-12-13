using System.Runtime.InteropServices;

namespace Fuju.Apple.Interop;

/// <summary>
/// The system's memory-pressure warnings, through a dispatch source on the main queue
/// (<c>DISPATCH_SOURCE_TYPE_MEMORYPRESSURE</c>), for <see cref="Fuju.Platform.IPlatform.ObserveMemoryPressure"/> on
/// macOS and iOS.
/// </summary>
/// <remarks>
/// The source watches the warning and critical levels: <c>DISPATCH_MEMORYPRESSURE_WARN</c> is reported as a warning,
/// <c>DISPATCH_MEMORYPRESSURE_CRITICAL</c> as critical. The return to normal is not reported. The handler runs on the
/// main queue, which the main run loop drains in its common modes.
/// </remarks>
internal static unsafe partial class MemoryPressure
{
    private const nuint Warn = 0x2;     // DISPATCH_MEMORYPRESSURE_WARN
    private const nuint Critical = 0x4; // DISPATCH_MEMORYPRESSURE_CRITICAL

    private static nint s_source;
    private static Action<bool>? s_warned;

    [LibraryImport(Libraries.System)]
    private static partial nint dispatch_source_create(nint type, nuint handle, nuint mask, nint queue);

    [LibraryImport(Libraries.System)]
    private static partial void dispatch_source_set_event_handler_f(nint source, delegate* unmanaged<void*, void> handler);

    [LibraryImport(Libraries.System)]
    private static partial nuint dispatch_source_get_data(nint source);

    [LibraryImport(Libraries.System)]
    private static partial void dispatch_source_cancel(nint source);

    [LibraryImport(Libraries.System)]
    private static partial void dispatch_resume(nint source);

    [LibraryImport(Libraries.System)]
    private static partial void dispatch_release(nint source);

    /// <summary>Whether a source is watching; for tests.</summary>
    internal static bool IsWatching => s_source != 0;

    /// <summary>Starts (or, with <see langword="null"/>, stops) reporting warnings. Main thread only.</summary>
    internal static void Observe(Action<bool>? warned)
    {
        s_warned = warned;
        if (warned is not null && s_source == 0)
        {
            // DISPATCH_SOURCE_TYPE_MEMORYPRESSURE is a macro for the address of this symbol.
            nint type = (nint)LibSystem.Symbol("_dispatch_source_type_memorypressure"u8);
            s_source = dispatch_source_create(type, 0, Warn | Critical, LibSystem.MainQueue);
            if (s_source == 0)
                return;
            dispatch_source_set_event_handler_f(s_source, &Fired);
            dispatch_resume(s_source);
        }
        else if (warned is null && s_source != 0)
        {
            dispatch_source_cancel(s_source);
            dispatch_release(s_source);
            s_source = 0;
        }
    }

    [UnmanagedCallersOnly]
    private static void Fired(void* context)
    {
        try
        {
            if (s_source == 0)
                return;
            nuint level = dispatch_source_get_data(s_source);
            if ((level & (Warn | Critical)) != 0)
                s_warned?.Invoke((level & Critical) != 0);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
        }
    }
}
