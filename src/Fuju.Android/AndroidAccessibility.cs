using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Views.Accessibility;
using Fuju.Platform;
using Java.Interop;

namespace Fuju.Android;

/// <summary>
/// Connects an <see cref="AndroidWindow"/>'s semantic tree to Android's TalkBack and accessibility services through
/// AccessKit's Android adapter (<c>accesskit_android_adapter</c>) and an <see cref="AccessibilityNodeProvider"/> on the
/// hosting <see cref="FujuSurfaceView"/>.
/// </summary>
internal sealed unsafe partial class AndroidAccessibility : IPlatformAccessibility
{
    private const string Native = "fuju_native";
    private const string SwitchName = "Fuju.Accessibility.IsSupported";

    /// <summary>Whether accessibility support is kept by the trimmer (<c>Fuju.Accessibility.IsSupported</c>).</summary>
    [FeatureSwitchDefinition(SwitchName)]
    internal static bool IsSupported => AppContext.TryGetSwitch(SwitchName, out bool enabled) ? enabled : true;

    private readonly AccessibilityTree _tree;
    private FujuSurfaceView? _view;
    private FujuAccessibilityNodeProvider? _provider;
    private nint _adapter;
    private bool _disposed;

    /// <summary>Connects the tree; a window still without its activity gives its view later (<see cref="AttachView"/>).</summary>
    internal AndroidAccessibility(AccessibilityTree tree, FujuSurfaceView? view, float scale)
    {
        _tree = tree;
        _view = view;
        _tree.CoordinateScale = scale;
        if (IsSupported)
            _adapter = accesskit_android_adapter_new();
    }

    internal void OnScaleChanged(float scale) => _tree.CoordinateScale = scale;

    /// <summary>The window has its activity: the view that answers TalkBack.</summary>
    internal void AttachView(FujuSurfaceView view) => _view = view;

    internal AccessibilityNodeProvider? Provider
    {
        get
        {
            if (_disposed || !IsSupported || _adapter == 0)
                return null;
            return _provider ??= new FujuAccessibilityNodeProvider(this);
        }
    }

    /// <inheritdoc/>
    public void TreeChanged()
    {
        if (_disposed || !IsSupported || _adapter == 0)
            return;

        nint events = accesskit_android_adapter_update_if_active(_adapter, AccessibilityTree.AccessKitUpdateFactory, _tree.AccessKitUserData);
        RaiseEvents(events);
    }

    internal bool OnHoverEvent(MotionEvent ev)
    {
        if (_disposed || !IsSupported || _adapter == 0)
            return false;

        nint events = accesskit_android_adapter_on_hover_event(
            _adapter,
            AccessibilityTree.AccessKitActivationHandler,
            _tree.AccessKitUserData,
            (int)ev.Action,
            ev.GetX(),
            ev.GetY());
        RaiseEvents(events);
        return events != 0;
    }

    internal AccessibilityNodeInfo? CreateNodeInfo(int virtualViewId)
    {
        if (_disposed || !IsSupported || _adapter == 0 || _view is not { IsAttachedToWindow: true } view)
            return null;

        nint env = JniEnvironment.EnvironmentPointer;
        nint info = accesskit_android_adapter_create_accessibility_node_info(
            _adapter,
            AccessibilityTree.AccessKitActivationHandler,
            _tree.AccessKitUserData,
            env,
            view.Handle,
            virtualViewId);
        return info == 0 ? null : global::Java.Lang.Object.GetObject<AccessibilityNodeInfo>(info, JniHandleOwnership.TransferLocalRef);
    }

    internal AccessibilityNodeInfo? FindFocus(NodeFocus focus)
    {
        if (_disposed || !IsSupported || _adapter == 0 || _view is not { IsAttachedToWindow: true } view)
            return null;

        nint env = JniEnvironment.EnvironmentPointer;
        nint info = accesskit_android_adapter_find_focus(
            _adapter,
            AccessibilityTree.AccessKitActivationHandler,
            _tree.AccessKitUserData,
            env,
            view.Handle,
            (int)focus);
        return info == 0 ? null : global::Java.Lang.Object.GetObject<AccessibilityNodeInfo>(info, JniHandleOwnership.TransferLocalRef);
    }

    internal bool PerformAction(int virtualViewId, global::Android.Views.Accessibility.Action action, Bundle? arguments)
    {
        if (_disposed || !IsSupported || _adapter == 0 || _view is not { IsAttachedToWindow: true } view)
            return false;

        nint env = JniEnvironment.EnvironmentPointer;
        nint platformAction = accesskit_android_platform_action_from_java(env, (int)action, arguments?.Handle ?? 0);
        if (platformAction == 0)
            return false;

        nint events;
        try
        {
            events = accesskit_android_adapter_perform_action(
                _adapter,
                AccessibilityTree.AccessKitActionHandler,
                _tree.AccessKitUserData,
                virtualViewId,
                platformAction);
        }
        finally
        {
            accesskit_android_platform_action_free(platformAction);
        }

        if (events == 0)
            return false;

        RaiseEvents(events);
        return true;
    }

    private void RaiseEvents(nint queuedEvents)
    {
        if (queuedEvents == 0)
            return;
        if (_view is { Handle: not 0 } view)
            accesskit_android_queued_events_raise(queuedEvents, JniEnvironment.EnvironmentPointer, view.Handle);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _view?.DetachAccessibility();
        _provider?.Dispose();
        _provider = null;
        if (!IsSupported || _adapter == 0)
            return;
        nint adapter = _adapter;
        _adapter = 0;
        accesskit_android_adapter_free(adapter);
    }

    private sealed class FujuAccessibilityNodeProvider : AccessibilityNodeProvider
    {
        private readonly AndroidAccessibility _owner;

        public FujuAccessibilityNodeProvider(AndroidAccessibility owner)
        {
            _owner = owner;
        }

        public override AccessibilityNodeInfo? CreateAccessibilityNodeInfo(int virtualViewId) =>
            _owner.CreateNodeInfo(virtualViewId);

        public override AccessibilityNodeInfo? FindFocus(NodeFocus focus) =>
            _owner.FindFocus(focus);

        public override bool PerformAction(int virtualViewId, global::Android.Views.Accessibility.Action action, Bundle? arguments) =>
            _owner.PerformAction(virtualViewId, action, arguments);
    }

    [LibraryImport(Native)]
    private static partial nint accesskit_android_adapter_new();

    [LibraryImport(Native)]
    private static partial void accesskit_android_adapter_free(nint adapter);

    [LibraryImport(Native)]
    private static partial nint accesskit_android_adapter_update_if_active(nint adapter, delegate* unmanaged<nint, nint> factory, nint userdata);

    [LibraryImport(Native)]
    private static partial nint accesskit_android_adapter_create_accessibility_node_info(
        nint adapter,
        delegate* unmanaged<nint, nint> activationHandler,
        nint activationUserdata,
        nint env,
        nint host,
        int virtualViewId);

    [LibraryImport(Native)]
    private static partial nint accesskit_android_adapter_find_focus(
        nint adapter,
        delegate* unmanaged<nint, nint> activationHandler,
        nint activationUserdata,
        nint env,
        nint host,
        int focusType);

    [LibraryImport(Native)]
    private static partial nint accesskit_android_adapter_perform_action(
        nint adapter,
        delegate* unmanaged<nint, nint, void> actionHandler,
        nint actionUserdata,
        int virtualViewId,
        nint action);

    [LibraryImport(Native)]
    private static partial nint accesskit_android_adapter_on_hover_event(
        nint adapter,
        delegate* unmanaged<nint, nint> activationHandler,
        nint activationUserdata,
        int action,
        float x,
        float y);

    [LibraryImport(Native)]
    private static partial nint accesskit_android_platform_action_from_java(nint env, int action, nint arguments);

    [LibraryImport(Native)]
    private static partial void accesskit_android_platform_action_free(nint action);

    [LibraryImport(Native)]
    private static partial void accesskit_android_queued_events_raise(nint events, nint env, nint host);
}
