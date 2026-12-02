using System.Runtime.InteropServices;
using Fuju.Apple.Interop;
using Fuju.Platform;

namespace Fuju.Apple.MacOS;

/// <summary>
/// A window's accessibility on macOS: AccessKit's macOS adapter (NSAccessibility) over the core's semantic tree,
/// answering for the window's content view.
/// </summary>
/// <remarks>
/// <para>
/// <b>Lazy.</b> AppKit asks a view about its accessibility through <c>accessibilityChildren</c>,
/// <c>accessibilityFocusedUIElement</c> and <c>accessibilityHitTest:</c>. The view class gets those three methods
/// when the first window connects (so an application without accessibility has none of this code); the adapter is
/// created on the first question, which also activates the core's tree. Until an assistive technology (or any
/// program reading the accessibility interface: window managers, automation tools, the Accessibility Inspector)
/// asks, nothing exists and nothing runs.
/// </para>
/// <para>
/// AccessKit calls the action handler on the main thread; the core posts the action, so it runs after the
/// accessibility call returns, as input does. A popup's view answers as a plain view: its content is part of the tree
/// of the window that opened it.
/// </para>
/// </remarks>
internal sealed unsafe partial class MacAccessibility : IPlatformAccessibility
{
    private const string Native = "fuju_native";

    private static readonly nint s_children = ObjC.Sel("accessibilityChildren"u8);
    private static readonly nint s_focused = ObjC.Sel("accessibilityFocusedUIElement"u8);
    private static readonly nint s_hitTest = ObjC.Sel("accessibilityHitTest:"u8);
    private static readonly void* s_sendSuper = LibSystem.Symbol("objc_msgSendSuper"u8);
    private static bool s_methodsAdded;

    private readonly MacWindow _window;
    private readonly AccessibilityTree _tree;
    private nint _adapter;

    internal MacAccessibility(MacWindow window, AccessibilityTree tree)
    {
        _window = window;
        _tree = tree;
        tree.CoordinateScale = window.Scale;
        AddViewMethods();
    }

    /// <summary>Whether AccessKit's adapter exists: an assistive technology has asked about the window.</summary>
    internal bool IsCreated => _adapter != 0;

    /// <summary>The tree, for tests.</summary>
    internal AccessibilityTree Tree => _tree;

    /// <inheritdoc/>
    public void TreeChanged()
    {
        if (_adapter == 0)
            return;
        nint events = accesskit_macos_adapter_update_if_active(_adapter, AccessibilityTree.AccessKitUpdateFactory, _tree.AccessKitUserData);
        if (events != 0)
            accesskit_macos_queued_events_raise(events);
    }

    /// <summary>The window's scale changed: AccessKit's adapter takes coordinates in pixels of the backing store.</summary>
    internal void OnScaleChanged(float scale) => _tree.CoordinateScale = scale;

    /// <summary>The window became or stopped being the key window of the active application.</summary>
    internal void OnFocusChanged(bool focused)
    {
        if (_adapter == 0)
            return;
        nint events = accesskit_macos_adapter_update_view_focus_state(_adapter, focused ? (byte)1 : (byte)0);
        if (events != 0)
            accesskit_macos_queued_events_raise(events);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _window.OnAccessibilityDisposed(this);
        if (_adapter == 0)
            return;
        nint adapter = _adapter;
        _adapter = 0;
        accesskit_macos_adapter_free(adapter);
    }

    private nint Adapter
    {
        get
        {
            if (_adapter == 0 && _window.NativeView != 0)
                _adapter = accesskit_macos_adapter_new(_window.NativeView, _window.IsFocused ? (byte)1 : (byte)0, AccessibilityTree.AccessKitActionHandler, _tree.AccessKitUserData);
            return _adapter;
        }
    }

    private nint Children() => Adapter is var a && a != 0 ? accesskit_macos_adapter_view_children(a, AccessibilityTree.AccessKitActivationHandler, _tree.AccessKitUserData) : 0;

    private nint Focus() => Adapter is var a && a != 0 ? accesskit_macos_adapter_focus(a, AccessibilityTree.AccessKitActivationHandler, _tree.AccessKitUserData) : 0;

    private nint HitTest(CGPoint point) =>
        Adapter is var a && a != 0 ? accesskit_macos_adapter_hit_test(a, point.X, point.Y, AccessibilityTree.AccessKitActivationHandler, _tree.AccessKitUserData) : 0;

    // ---- The view's methods ----

    /// <summary>Adds the accessibility methods to the content view's class, once.</summary>
    private static void AddViewMethods()
    {
        if (s_methodsAdded)
            return;
        nint view = MacClasses.View;
        ObjC.AddMethod(view, s_children, (delegate* unmanaged<nint, nint, nint>)&ViewChildren, "@@:"u8);
        ObjC.AddMethod(view, s_focused, (delegate* unmanaged<nint, nint, nint>)&ViewFocusedElement, "@@:"u8);
        ObjC.AddMethod(view, s_hitTest, (delegate* unmanaged<nint, nint, CGPoint, nint>)&ViewHitTest, "@@:{CGPoint=dd}"u8);
        s_methodsAdded = true;
    }

    /// <summary>
    /// The window's accessibility, for a question asked on the main thread. AppKit asks there for every other process;
    /// a program asking about itself from another thread (an in-process Accessibility API client) is answered as by a
    /// plain view, because AccessKit's adapter (which aborts the process off the main thread) and the core's tree
    /// belong to the main thread.
    /// </summary>
    private static MacAccessibility? Of(nint view) => LibSystem.IsMainThread ? MacClasses.OwnerOfView(view)?.Accessibility : null;

    [UnmanagedCallersOnly]
    private static nint ViewChildren(nint self, nint cmd)
    {
        try
        {
            if (Of(self) is { } accessibility)
                return accessibility.Children();
            var super = new Msg.Super { Receiver = self, SuperClass = MacClasses.ViewSuperclass };
            return ((delegate* unmanaged<Msg.Super*, nint, nint>)s_sendSuper)(&super, cmd);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static nint ViewFocusedElement(nint self, nint cmd)
    {
        try
        {
            if (Of(self) is { } accessibility)
                return accessibility.Focus();
            var super = new Msg.Super { Receiver = self, SuperClass = MacClasses.ViewSuperclass };
            return ((delegate* unmanaged<Msg.Super*, nint, nint>)s_sendSuper)(&super, cmd);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return 0;
        }
    }

    [UnmanagedCallersOnly]
    private static nint ViewHitTest(nint self, nint cmd, CGPoint point)
    {
        try
        {
            if (Of(self) is { } accessibility)
                return accessibility.HitTest(point);
            var super = new Msg.Super { Receiver = self, SuperClass = MacClasses.ViewSuperclass };
            return ((delegate* unmanaged<Msg.Super*, nint, CGPoint, nint>)s_sendSuper)(&super, cmd, point);
        }
        catch (Exception e)
        {
            CallbackErrors.Report(e);
            return 0;
        }
    }

    // ---- AccessKit's macOS adapter (accesskit.h, ACCESSKIT_MACOS) ----

    [LibraryImport(Native)]
    private static partial nint accesskit_macos_adapter_new(nint view, byte isViewFocused,
        delegate* unmanaged<nint, nint, void> actionHandler, nint actionHandlerUserdata);

    [LibraryImport(Native)]
    private static partial void accesskit_macos_adapter_free(nint adapter);

    [LibraryImport(Native)]
    private static partial nint accesskit_macos_adapter_update_if_active(nint adapter, delegate* unmanaged<nint, nint> factory, nint factoryUserdata);

    [LibraryImport(Native)]
    private static partial nint accesskit_macos_adapter_update_view_focus_state(nint adapter, byte isFocused);

    [LibraryImport(Native)]
    private static partial nint accesskit_macos_adapter_view_children(nint adapter, delegate* unmanaged<nint, nint> activationHandler, nint userdata);

    [LibraryImport(Native)]
    private static partial nint accesskit_macos_adapter_focus(nint adapter, delegate* unmanaged<nint, nint> activationHandler, nint userdata);

    [LibraryImport(Native)]
    private static partial nint accesskit_macos_adapter_hit_test(nint adapter, double x, double y, delegate* unmanaged<nint, nint> activationHandler, nint userdata);

    [LibraryImport(Native)]
    private static partial void accesskit_macos_queued_events_raise(nint events);
}
