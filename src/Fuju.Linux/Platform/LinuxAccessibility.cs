using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Fuju.Platform;

namespace Fuju.Linux.Platform;

/// <summary>
/// A window's accessibility on Linux: AccessKit's Unix adapter (AT-SPI over D-Bus) over the core's semantic tree.
/// Works the same on Wayland and X11, since AT-SPI does not go through the window system.
/// </summary>
/// <remarks>
/// <para>
/// <b>Created when needed.</b> The window connects at once, but the adapter is created only when
/// <see cref="AccessibilityStatus"/> reports that assistive technologies are enabled in the session (now or later):
/// AccessKit's adapter brings its own D-Bus stack (zbus) and runs it on a thread of its own, started when the first
/// adapter of the process is created and kept until the process ends. That thread connects to the session bus,
/// follows <c>org.a11y.Status.IsEnabled</c> itself and, while it is true, registers the application on the
/// accessibility bus. It calls every handler on that thread; the core posts each to the UI thread (the activation too:
/// the full tree is sent by <see cref="TreeChanged"/> once it is built there). Until the adapter exists, nothing here
/// calls the native library.
/// </para>
/// <para>
/// <b>Coordinates.</b> AT-SPI's are the screen's; Wayland does not tell a window where it is, so only window-relative
/// positions are right there, as AccessKit documents.
/// </para>
/// </remarks>
internal sealed unsafe partial class LinuxAccessibility : IPlatformAccessibility
{
    private const string Native = "fuju_native";
    private const string SwitchName = "Fuju.Accessibility.IsSupported";

    /// <summary>
    /// Whether applications keep accessibility: the feature switch <c>Fuju.Accessibility.IsSupported</c>, true unless
    /// an application turns it off (<c>&lt;FujuAccessibility&gt;false&lt;/FujuAccessibility&gt;</c>), in which case
    /// trimming removes the adapter and AccessKit's AT-SPI/zbus stack from the native binary.
    /// </summary>
    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsSupported => !AppContext.TryGetSwitch(SwitchName, out bool enabled) || enabled;

    private readonly AccessibilityTree _tree;
    private readonly LinuxWindow _window;
    private readonly AccessibilityStatus _status;
    private nint _adapter;
    private bool _adapterCreated;
    private bool _disposed;

    internal LinuxAccessibility(AccessibilityTree tree, LinuxWindow window, AccessibilityStatus status)
    {
        _tree = tree;
        _window = window;
        _status = status;
        tree.CoordinateScale = window.Scale;
        status.Add(this);
    }

    /// <summary>The next window waiting for its adapter, in <see cref="AccessibilityStatus"/>'s list.</summary>
    internal LinuxAccessibility? NextWaiting;

    /// <summary>Whether the adapter has been created (or, where tests turn AccessKit off, would have been).</summary>
    internal bool HasAdapter => _adapterCreated;

    /// <summary>
    /// Creates AccessKit's adapter, unless it exists or the window has closed; called by <see cref="AccessibilityStatus"/>
    /// when assistive technologies are enabled.
    /// </summary>
    internal void CreateAdapter()
    {
        if (!IsSupported || _adapterCreated || _disposed)
            return;
        _adapterCreated = true;
        if (!_window.Platform.CreatesAccessKitAdapters)
            return;
        nint userdata = _tree.AccessKitUserData;
        _adapter = accesskit_unix_adapter_new(AccessibilityTree.AccessKitActivationHandlerFromAnyThread, userdata,
            AccessibilityTree.AccessKitActionHandler, userdata, AccessibilityTree.AccessKitDeactivationHandler, userdata);
        if (_window.IsFocused)
            OnFocusChanged(true);
    }

    /// <inheritdoc/>
    public void TreeChanged()
    {
        if (IsSupported && _adapter != 0)
            accesskit_unix_adapter_update_if_active(_adapter, AccessibilityTree.AccessKitUpdateFactory, _tree.AccessKitUserData);
    }

    /// <summary>The window gained or lost the keyboard focus.</summary>
    internal void OnFocusChanged(bool focused)
    {
        if (IsSupported && _adapter != 0)
            accesskit_unix_adapter_update_window_focus_state(_adapter, focused ? (byte)1 : (byte)0);
    }

    /// <summary>The window's scale changed.</summary>
    internal void OnScaleChanged(float scale) => _tree.CoordinateScale = scale;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _status.Remove(this);
        if (!IsSupported || _adapter == 0)
            return;
        nint adapter = _adapter;
        _adapter = 0;
        accesskit_unix_adapter_free(adapter);
    }

    [LibraryImport(Native)]
    private static partial nint accesskit_unix_adapter_new(delegate* unmanaged<nint, nint> activationHandler, nint activationUserdata,
        delegate* unmanaged<nint, nint, void> actionHandler, nint actionUserdata, delegate* unmanaged<nint, void> deactivationHandler, nint deactivationUserdata);

    [LibraryImport(Native)]
    private static partial void accesskit_unix_adapter_free(nint adapter);

    [LibraryImport(Native)]
    private static partial void accesskit_unix_adapter_update_if_active(nint adapter, delegate* unmanaged<nint, nint> factory, nint userdata);

    [LibraryImport(Native)]
    private static partial void accesskit_unix_adapter_update_window_focus_state(nint adapter, byte isFocused);
}
