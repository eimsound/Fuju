extern alias ios;

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using ios::CoreGraphics;
using ios::Foundation;
using Fuju.Platform;
using ios::ObjCRuntime;

namespace Fuju.iOS;

/// <summary>
/// Connects an <see cref="iOSWindow"/>'s semantic tree to VoiceOver through AccessKit's iOS adapter
/// (<c>accesskit_ios_adapter</c>) on the hosting <see cref="FujuMetalView"/>.
/// </summary>
internal sealed unsafe partial class iOSAccessibility : IPlatformAccessibility
{
    private const string Native = "fuju_native";
    private const string SwitchName = "Fuju.Accessibility.IsSupported";

    /// <summary>Whether accessibility support is kept by the trimmer (<c>Fuju.Accessibility.IsSupported</c>).</summary>
    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsSupported => AppContext.TryGetSwitch(SwitchName, out bool enabled) ? enabled : true;

    private readonly AccessibilityTree _tree;
    private readonly FujuMetalView _view;
    private nint _adapter;
    private bool _disposed;

    internal iOSAccessibility(AccessibilityTree tree, FujuMetalView view, float scale)
    {
        _tree = tree;
        _view = view;
        _tree.CoordinateScale = scale;
        // VoiceOver has no keyboard focus to move, and AccessKit's iOS adapter makes an element with the focus action a
        // leaf: a focusable scroll viewer or list would read as one element, its content out of reach.
        _tree.DescribesFocusAction = false;
        if (IsSupported)
        {
            _adapter = accesskit_ios_adapter_new(
                (nint)view.Handle,
                AccessibilityTree.AccessKitActivationHandler,
                _tree.AccessKitUserData,
                AccessibilityTree.AccessKitActionHandler,
                _tree.AccessKitUserData,
                AccessibilityTree.AccessKitDeactivationHandler,
                _tree.AccessKitUserData);
        }
    }

    internal void OnScaleChanged(float scale) => _tree.CoordinateScale = scale;

    /// <inheritdoc/>
    public void TreeChanged()
    {
        if (_disposed || !IsSupported || _adapter == 0)
            return;

        nint events = accesskit_ios_adapter_update_if_active(_adapter, AccessibilityTree.AccessKitUpdateFactory, _tree.AccessKitUserData);
        if (events != 0)
            accesskit_ios_queued_events_raise(events);
    }

    internal void ViewDidAppear()
    {
        if (_disposed || !IsSupported || _adapter == 0)
            return;

        nint events = accesskit_ios_adapter_view_did_appear(_adapter);
        if (events != 0)
            accesskit_ios_queued_events_raise(events);
    }

    internal bool IsAccessibilityElement =>
        !_disposed && IsSupported && _adapter != 0 && accesskit_ios_adapter_is_accessibility_element(_adapter) != 0;

    internal NSArray? GetAccessibilityElements()
    {
        if (_disposed || !IsSupported || _adapter == 0)
            return null;

        nint array = accesskit_ios_adapter_accessibility_elements(_adapter);
        return array == 0 ? null : Runtime.GetNSObject<NSArray>(array, owns: false);
    }

    internal NSObject? AccessibilityHitTest(CGPoint point)
    {
        if (_disposed || !IsSupported || _adapter == 0)
            return null;

        nint hitPtr = accesskit_ios_adapter_hit_test(_adapter, (double)point.X, (double)point.Y);
        return hitPtr == 0 ? null : Runtime.GetNSObject<NSObject>(hitPtr, owns: false);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _view.DetachAccessibility();
        if (!IsSupported || _adapter == 0)
            return;
        nint adapter = _adapter;
        _adapter = 0;
        accesskit_ios_adapter_free(adapter);
    }

    [LibraryImport(Native)]
    private static partial nint accesskit_ios_adapter_new(
        nint view,
        delegate* unmanaged<nint, nint> activationHandler,
        nint activationUserdata,
        delegate* unmanaged<nint, nint, void> actionHandler,
        nint actionUserdata,
        delegate* unmanaged<nint, void> deactivationHandler,
        nint deactivationUserdata);

    [LibraryImport(Native)]
    private static partial void accesskit_ios_adapter_free(nint adapter);

    [LibraryImport(Native)]
    private static partial nint accesskit_ios_adapter_update_if_active(
        nint adapter,
        delegate* unmanaged<nint, nint> updateFactory,
        nint userdata);

    [LibraryImport(Native)]
    private static partial nint accesskit_ios_adapter_view_did_appear(nint adapter);

    [LibraryImport(Native)]
    private static partial byte accesskit_ios_adapter_is_accessibility_element(nint adapter);

    [LibraryImport(Native)]
    private static partial nint accesskit_ios_adapter_accessibility_elements(nint adapter);

    [LibraryImport(Native)]
    private static partial nint accesskit_ios_adapter_hit_test(nint adapter, double x, double y);

    [LibraryImport(Native)]
    private static partial void accesskit_ios_queued_events_raise(nint events);
}
