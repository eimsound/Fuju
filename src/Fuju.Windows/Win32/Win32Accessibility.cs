using System.Runtime.InteropServices;
using Fuju.Platform;

namespace Fuju.Windows.Win32;

/// <summary>
/// A window's accessibility on Windows: AccessKit's Windows adapter (UI Automation) over the core's semantic tree,
/// answering <c>WM_GETOBJECT</c> for the window.
/// </summary>
/// <remarks>
/// <para>
/// AccessKit requires its adapter to exist before the first <c>WM_GETOBJECT</c> (creating it initialises UI
/// Automation, which must not happen inside that message), so the adapter is created when the core connects the
/// window, right after creating it. It holds no tree: the tree is built when UI Automation first asks for the
/// window's root element, so an application nobody inspects builds nothing and runs no accessibility code per frame.
/// </para>
/// <para>
/// UI Automation works in physical pixels of the screen; the tree's coordinates are logical pixels of the client
/// area, scaled by the window's DPI (<see cref="AccessibilityTree.CoordinateScale"/>), and AccessKit adds the client
/// area's screen position. AccessKit may call the action handler on UI Automation's own threads; the core posts
/// every action to the UI thread.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32Accessibility : IPlatformAccessibility
{
    private const string Native = "fuju_native";

    private readonly Win32Window? _window;
    private readonly AccessibilityTree _tree;
    private nint _adapter;

    internal Win32Accessibility(Win32Window? window, nint hwnd, bool focused, float scale, AccessibilityTree tree)
    {
        _window = window;
        _tree = tree;
        tree.CoordinateScale = scale;
        _adapter = accesskit_windows_adapter_new(hwnd, focused ? (byte)1 : (byte)0, AccessibilityTree.AccessKitActionHandler, tree.AccessKitUserData);
    }

    /// <summary>The tree, for tests.</summary>
    internal AccessibilityTree Tree => _tree;

    /// <summary>Answers <c>WM_GETOBJECT</c>; false to leave it to <c>DefWindowProc</c>.</summary>
    internal bool TryHandleGetObject(nint wParam, nint lParam, out nint result)
    {
        result = 0;
        if (_adapter == 0)
            return false;
        OptLResult answer = accesskit_windows_adapter_handle_wm_getobject(_adapter, wParam, lParam, AccessibilityTree.AccessKitActivationHandler, _tree.AccessKitUserData);
        if (answer.HasValue == 0)
            return false;
        result = answer.Value;
        return true;
    }

    /// <inheritdoc/>
    public void TreeChanged()
    {
        if (_adapter == 0)
            return;
        nint events = accesskit_windows_adapter_update_if_active(_adapter, AccessibilityTree.AccessKitUpdateFactory, _tree.AccessKitUserData);
        if (events != 0)
            accesskit_windows_queued_events_raise(events);
    }

    /// <summary>The window gained or lost the keyboard focus.</summary>
    internal void OnFocusChanged(bool focused)
    {
        if (_adapter == 0)
            return;
        nint events = accesskit_windows_adapter_update_window_focus_state(_adapter, focused ? (byte)1 : (byte)0);
        if (events != 0)
            accesskit_windows_queued_events_raise(events);
    }

    /// <summary>The window's DPI changed.</summary>
    internal void OnScaleChanged(float scale) => _tree.CoordinateScale = scale;

    /// <inheritdoc/>
    public void Dispose()
    {
        _window?.OnAccessibilityDisposed(this);
        if (_adapter == 0)
            return;
        nint adapter = _adapter;
        _adapter = 0;
        accesskit_windows_adapter_free(adapter);
    }

    /// <summary><c>accesskit_opt_lresult</c>: a C bool and an <c>LRESULT</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct OptLResult
    {
        public byte HasValue;
        public nint Value;
    }

    // ---- AccessKit's Windows adapter (accesskit.h, _WIN32) ----

    [LibraryImport(Native)]
    private static partial nint accesskit_windows_adapter_new(nint hwnd, byte isWindowFocused, delegate* unmanaged<nint, nint, void> actionHandler, nint userdata);

    [LibraryImport(Native)]
    private static partial void accesskit_windows_adapter_free(nint adapter);

    [LibraryImport(Native)]
    private static partial nint accesskit_windows_adapter_update_if_active(nint adapter, delegate* unmanaged<nint, nint> factory, nint userdata);

    [LibraryImport(Native)]
    private static partial nint accesskit_windows_adapter_update_window_focus_state(nint adapter, byte isFocused);

    [LibraryImport(Native)]
    private static partial OptLResult accesskit_windows_adapter_handle_wm_getobject(nint adapter, nint wParam, nint lParam,
        delegate* unmanaged<nint, nint> activationHandler, nint userdata);

    [LibraryImport(Native)]
    private static partial void accesskit_windows_queued_events_raise(nint events);
}
