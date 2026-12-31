using Fuju.Accessibility;
using Fuju.Accessibility.AccessKit;

namespace Fuju.Platform;

/// <summary>
/// A window's semantic tree as a platform sees it: what the core gives <see cref="IPlatformWindow.ConnectAccessibility"/>.
/// The core implements it; the platform connects it to the system's accessibility interface and forwards what
/// assistive technologies ask.
/// </summary>
/// <remarks>
/// <para>
/// <b>Activation.</b> The tree is empty and costs nothing until an assistive technology asks for it. The platform
/// creates nothing for it either: it answers the system's first question for the window (macOS's
/// <c>accessibilityChildren</c>, Windows's <c>WM_GETOBJECT</c>, AT-SPI's activation) by activating the tree, which
/// builds it from the current layout, and from then on the core keeps it current and calls
/// <see cref="IPlatformAccessibility.TreeChanged"/> after any frame that changed it, and when focus moves. The web
/// platform, which no system asks, activates the tree when it connects it.
/// </para>
/// <para>
/// <b>AccessKit.</b> macOS, Windows, Linux, iOS and Android connect through AccessKit's adapters (in Fuju's native
/// library). For them the tree provides the callbacks AccessKit's C interface takes, as function pointers whose user
/// data is <see cref="AccessKitUserData"/>; they turn the tree into AccessKit's tree updates and AccessKit's action
/// requests into <see cref="Perform"/>. A platform without AccessKit (the web, which mirrors the tree in a hidden DOM
/// tree) reads the same tree through the neutral members instead; nothing in the tree depends on AccessKit.
/// </para>
/// <para>
/// <b>Threads.</b> Every member is for the UI thread except <see cref="RequestActivation"/>, <see cref="Deactivate"/>
/// and the callbacks marked as callable from any thread, which post to the UI thread.
/// </para>
/// <para>
/// <b>Coordinates</b> are logical pixels from the top-left corner of the window's content, multiplied by
/// <see cref="CoordinateScale"/>, the window's scale: UI Automation on Windows works in physical pixels of the client
/// area, and AccessKit's adapters on macOS, Linux, iOS and Android are given physical pixels too.
/// </para>
/// </remarks>
public abstract unsafe class AccessibilityTree
{
    private protected AccessibilityTree()
    {
    }

    /// <summary>Whether an assistive technology has activated the tree and the core keeps it current.</summary>
    public abstract bool IsActive { get; }

    /// <summary>
    /// Whether an assistive technology reads the window, as far as the platform can tell: what
    /// <see cref="AppWindow.HasAssistiveTechnology"/> gives the application. Unlike <see cref="IsActive"/> it stays
    /// <see langword="false"/> when the platform activates the tree by itself (in a browser) or a test reads it.
    /// </summary>
    public abstract bool HasAssistiveTechnology { get; }

    /// <summary>
    /// An assistive technology asked for the window; any thread. AccessKit's activation handlers below call it. A platform
    /// without AccessKit calls it only if it knows that one is there; <see cref="Deactivate"/> says that it has gone.
    /// </summary>
    public abstract void AssistiveTechnologyAttached();

    /// <summary>What the platform's coordinates are per logical pixel; see the remarks. Setting it sends the change.</summary>
    public abstract float CoordinateScale { get; set; }

    /// <summary>
    /// Whether an element that takes the keyboard focus carries AccessKit's focus action: <see langword="true"/>, the
    /// default. A platform whose adapter never performs that action and takes it as making an element a leaf whose
    /// content is not exposed (AccessKit's iOS adapter, which would hide a focusable scroll viewer's or list's content
    /// from VoiceOver) sets it to <see langword="false"/> when it connects, before the tree is first sent.
    /// </summary>
    public bool DescribesFocusAction { get; set; } = true;

    /// <summary>Builds the tree now, on the UI thread, if it is not active yet.</summary>
    public abstract void Activate();

    /// <summary>Asks for the tree to be built on the UI thread, from any thread; the platform then gets a full tree through <see cref="IPlatformAccessibility.TreeChanged"/>.</summary>
    public abstract void RequestActivation();

    /// <summary>The assistive technologies have gone (AT-SPI says so; macOS and Windows never do): drops the tree. Any thread.</summary>
    public abstract void Deactivate();

    /// <summary>Carries out an assistive technology's request for the element <paramref name="id"/>; on the UI thread.</summary>
    /// <returns>Whether the element exists and handled it.</returns>
    public abstract bool Perform(ulong id, in SemanticActionRequest request);

    /// <summary>
    /// For a platform that reads the tree without AccessKit (through <see cref="WindowHost.ReadAccessibility"/>):
    /// marks the changes reported by <see cref="IPlatformAccessibility.TreeChanged"/> as delivered, and returns how
    /// many elements changed. A platform that neither takes AccessKit's updates nor calls this loses nothing: the core
    /// drops the changes nobody took after each report.
    /// </summary>
    public abstract int Acknowledge();

    /// <summary>
    /// Reads a snapshot of the window's semantic tree, activating it if it is not active yet. Returns <see langword="null"/>
    /// if the window has no root node yet or the tree has been disposed. UI thread.
    /// </summary>
    public abstract AccessibleElement? ReadRoot();

    /// <summary>
    /// The identifier (<see cref="AccessibleElement.Id"/>) of the element that currently has keyboard focus, or
    /// <c>0</c> if there is none. UI thread.
    /// </summary>
    public abstract ulong FocusedElementId { get; }

    // ---- AccessKit ----

    /// <summary>The user data to pass with the callbacks below: a handle to this tree, valid until the window closes.</summary>
    public abstract nint AccessKitUserData { get; }

    /// <summary>
    /// AccessKit's activation handler for adapters that call it on the UI thread (macOS, Windows): activates the
    /// tree and returns the full tree update, or null if the window is gone.
    /// </summary>
    public static delegate* unmanaged<nint, nint> AccessKitActivationHandler => &AccessKitBridge.Activate;

    /// <summary>
    /// AccessKit's activation handler for adapters that call it on another thread (Linux): returns null, so that
    /// AccessKit waits, and posts the activation; the full tree then comes through <see cref="IPlatformAccessibility.TreeChanged"/>.
    /// </summary>
    public static delegate* unmanaged<nint, nint> AccessKitActivationHandlerFromAnyThread => &AccessKitBridge.ActivateLater;

    /// <summary>AccessKit's action handler, callable from any thread: posts the request to the UI thread.</summary>
    public static delegate* unmanaged<nint, nint, void> AccessKitActionHandler => &AccessKitBridge.Act;

    /// <summary>AccessKit's deactivation handler, callable from any thread.</summary>
    public static delegate* unmanaged<nint, void> AccessKitDeactivationHandler => &AccessKitBridge.Deactivated;

    /// <summary>
    /// The tree-update factory to pass to an adapter's <c>update_if_active</c> from <see cref="IPlatformAccessibility.TreeChanged"/>:
    /// returns the changes since the last update (the full tree after an activation through
    /// <see cref="AccessKitActivationHandlerFromAnyThread"/>). UI thread.
    /// </summary>
    public static delegate* unmanaged<nint, nint> AccessKitUpdateFactory => &AccessKitBridge.Update;

    /// <summary>Queues an AccessKit action request (which this call frees) for the UI thread.</summary>
    internal abstract void PostAccessKitAction(nint request);

    /// <summary>Called on an AccessKit callback's failure, from any thread: the exception goes to the UI thread's error handling.</summary>
    internal abstract void ReportFailure(Exception exception);
}

/// <summary>The platform's side of a window's accessibility, created by <see cref="IPlatformWindow.ConnectAccessibility"/>.</summary>
/// <remarks>The core disposes it when the window closes, before it disposes the window.</remarks>
public interface IPlatformAccessibility : IDisposable
{
    /// <summary>
    /// The active tree changed, or focus moved: the platform delivers the changes now (with AccessKit:
    /// <c>update_if_active</c> with <see cref="AccessibilityTree.AccessKitUpdateFactory"/>, then raising the queued
    /// events). Called on the UI thread, after a frame or from an input handler, never during layout or painting.
    /// </summary>
    void TreeChanged();

    /// <summary>
    /// The application announced a message (<see cref="WindowHost.Announce"/>), whether or not an assistive
    /// technology is attached; <paramref name="urgency"/> is never <see cref="LiveRegion.Off"/>. A system's platform
    /// does nothing here: an attached assistive technology gets the message from the tree, as a live status element.
    /// A test platform records it, so that a test sees every announcement in order.
    /// </summary>
    void Announced(string message, LiveRegion urgency)
    {
    }
}
