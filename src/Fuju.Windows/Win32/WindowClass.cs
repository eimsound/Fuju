using System.Runtime.InteropServices;
using Fuju.Windows.Interop;

namespace Fuju.Windows.Win32;

/// <summary>
/// The window class every window of this assembly uses, and its window procedure.
/// </summary>
/// <remarks>
/// A window's <c>GWLP_USERDATA</c> holds a <see cref="GCHandle"/> to the object that owns it, a
/// <see cref="Win32Window"/> or the <see cref="WindowsPlatform"/> (for its message-only window). The
/// handle is passed as the creation parameter and stored on <c>WM_NCCREATE</c>, and cleared on
/// <c>WM_NCDESTROY</c>, so no message reaches an owner before it exists or after its window is gone.
/// The procedure is the boundary between native and managed code: nothing thrown by the application
/// escapes it. The first exception is handed to the owning platform, which ends its event loop and
/// rethrows it from <see cref="WindowsPlatform.Run"/>.
/// </remarks>
internal static unsafe class WindowClass
{
    private static readonly Lock s_lock = new();
    private static bool s_registered;

    /// <summary>The class name, null-terminated.</summary>
    internal static ReadOnlySpan<char> Name => "Fuju.Window\0";

    /// <summary>Registers the class for this process if that has not happened yet.</summary>
    internal static void EnsureRegistered()
    {
        lock (s_lock)
        {
            if (s_registered)
                return;

            fixed (char* name = Name)
            {
                WNDCLASSEXW windowClass = new()
                {
                    Size = (uint)sizeof(WNDCLASSEXW),
                    WndProc = &WindowProcedure,
                    Instance = Kernel32.GetModuleHandleW(null),
                    Cursor = User32.LoadCursorW(0, User32.IDC_ARROW),
                    // No background brush: the swap chain covers the client area, and erasing it with GDI
                    // first would flash during resizes.
                    ClassName = name,
                };
                if (User32.RegisterClassExW(&windowClass) == 0)
                    throw new InvalidOperationException("RegisterClassExW failed with error " + Marshal.GetLastPInvokeError().ToString() + ".");
            }
            s_registered = true;
        }
    }

    [UnmanagedCallersOnly]
    private static nint WindowProcedure(nint window, uint message, nint wParam, nint lParam)
    {
        nint owner = 0;
        try
        {
            if (message == User32.WM_NCCREATE)
            {
                // CREATESTRUCTW starts with lpCreateParams.
                nint parameter = *(nint*)lParam;
                User32.SetWindowLongPtrW(window, User32.GWLP_USERDATA, parameter);
            }

            owner = User32.GetWindowLongPtrW(window, User32.GWLP_USERDATA);
            if (owner != 0)
            {
                object? target = GCHandle.FromIntPtr(owner).Target;
                if (message == User32.WM_NCDESTROY)
                    User32.SetWindowLongPtrW(window, User32.GWLP_USERDATA, 0);
                if (target is Win32Window platformWindow)
                    return platformWindow.HandleMessage(window, message, wParam, lParam);
                if (target is WindowsPlatform platform)
                    return platform.HandleMessage(window, message, wParam, lParam);
            }
            return User32.DefWindowProcW(window, message, wParam, lParam);
        }
        catch (Exception e)
        {
            Report(owner, e);
            return 0;
        }
    }

    /// <summary>Hands an exception caught at a native boundary to the platform that owns the window.</summary>
    internal static void Report(nint owner, Exception exception)
    {
        try
        {
            object? target = owner != 0 ? GCHandle.FromIntPtr(owner).Target : null;
            WindowsPlatform? platform = target switch
            {
                Win32Window window => window.Platform,
                WindowsPlatform p => p,
                _ => null,
            };
            platform?.ReportCallbackError(exception);
        }
        catch
        {
            // Reporting must not throw into the native caller either.
        }
    }
}
