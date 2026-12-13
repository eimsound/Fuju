using Fuju.Input;

namespace Fuju;

public static partial class InputModifiers
{
    // ---- Pointer ----
    //
    // Pointer events go to the deepest node under the pointer and bubble to its ancestors until a handler sets
    // PointerEventArgs.Handled; disabled nodes (and everything inside them) are skipped, as for scrolling. They are
    // delivered before the window's own handling of the event (focus, clicks, drags), and handling one does not cancel
    // those. The first use of any of these modifiers installs the routing (PointerEvents); an application that never
    // calls one carries none of its code.

    /// <summary>
    /// Calls a handler when a pointer button (any of them) goes down over the node or a descendant. The press goes to the
    /// deepest node under the pointer and bubbles to its ancestors until a handler sets <see cref="PointerEventArgs.Handled"/>;
    /// disabled nodes are skipped. <see cref="PointerEventArgs.ClickCount"/> counts presses in quick succession by the
    /// system's rules.
    /// </summary>
    /// <remarks>
    /// The handler runs before the window's own handling of the press (focus, a click, a drag), which handling it does not
    /// cancel. To follow the pointer for the rest of a press wherever it goes, use <c>.Draggable(...)</c>.
    /// </remarks>
    public static T OnPointerPressed<T>(this T node, Action<PointerEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        PointerEvents.Install();
        NodeInput.Of(node).PointerPressed += handler;
        return node;
    }

    /// <summary>
    /// Calls a handler when a pointer button goes up over the node or a descendant, routed as
    /// <see cref="OnPointerPressed{T}"/> routes presses (to the node under the pointer at the release, which need not be
    /// where the press began).
    /// </summary>
    public static T OnPointerReleased<T>(this T node, Action<PointerEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        PointerEvents.Install();
        NodeInput.Of(node).PointerReleased += handler;
        return node;
    }

    /// <summary>
    /// Calls a handler when the pointer moves over the node or a descendant, with or without a button held, routed as
    /// <see cref="OnPointerPressed{T}"/> routes presses. Moves are reported as the system reports them, at most once per
    /// event, and only where the pointer is: a move outside the node during a press that began on it is not reported here
    /// (<c>.Draggable(...)</c> follows a press).
    /// </summary>
    public static T OnPointerMoved<T>(this T node, Action<PointerEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        PointerEvents.Install();
        NodeInput.Of(node).PointerMoved += handler;
        return node;
    }

    /// <summary>
    /// Calls a handler when the system takes a pointer away over the node or a descendant: a finger that became a system
    /// gesture (a swipe from the screen's edge, say), a press the window lost. Whatever the pointer began ends without a
    /// click or a drop, and nothing it did should stand: put back what a press or a move changed. Routed as
    /// <see cref="OnPointerPressed{T}"/> routes presses, from where the platform last saw the pointer.
    /// <see cref="PointerEventArgs.Event"/>'s <c>PointerId</c> is zero when every pointer was taken.
    /// </summary>
    public static T OnPointerCanceled<T>(this T node, Action<PointerEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        PointerEvents.Install();
        NodeInput.Of(node).PointerCanceled += handler;
        return node;
    }

    /// <summary>
    /// Calls an action when the node or a descendant is double-clicked with the primary button: on the second press of a
    /// series the system counts as a double click (its double-click time and distance: <c>NSEvent.doubleClickInterval</c>
    /// on macOS, <c>GetDoubleClickTime</c> and <c>SM_CXDOUBLECLK</c> on Windows; on Linux, GTK's default of 400 ms within 5 logical pixels, since neither Wayland nor X11 says). Only
    /// the nearest node on the way up that takes double clicks gets it; disabled nodes are skipped.
    /// </summary>
    /// <remarks>
    /// A double click is also two clicks: a clickable node's click action runs for each press as well, as WinUI raises
    /// <c>Tapped</c> before <c>DoubleTapped</c>. There is no keyboard equivalent; give what a double click does another
    /// way in as well (a button, <c>Enter</c>, a menu item).
    /// </remarks>
    /// <example><c>Row(Icon(FluentIcons.Document20Regular), Text(file.Name)).OnDoubleClick(() =&gt; Open(file))</c></example>
    public static T OnDoubleClick<T>(this T node, Action action)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(action);
        PointerEvents.Install();
        NodeInput.Of(node).DoubleClick += action;
        return node;
    }

    /// <summary>
    /// Calls a handler through a pinch over the node: two fingers on a touch screen, from the moment they have moved
    /// (apart, together or round each other) enough to be a pinch until one lifts, or a trackpad's pinch where the system reports one (macOS, iPadOS, Linux on Wayland).
    /// The nearest node around both fingers that takes pinches (this modifier, a scroll view that zooms, a semantic
    /// zoom) takes the whole pinch: the first finger's press, long press and panning end without a click, and no other
    /// node sees the fingers until they lift. Disabled nodes take none.
    /// </summary>
    /// <remarks>
    /// <see cref="PinchEventArgs.Scale"/> is relative to the start, so a zoom keeps the factor it had then and multiplies
    /// it; <see cref="PinchEventArgs.Centre"/> is where to keep the content still, and its movement is a pan. On Windows
    /// and in a browser a trackpad's pinch arrives as <c>Ctrl</c> with the wheel, as the system or the browser sends it to
    /// every application (a scroll view that zooms and a semantic zoom take it in that form too).
    /// </remarks>
    /// <example><c>Image(map).OnPinch(e =&gt; { if (e.Phase == PinchPhase.Started) start = zoom.Value; else zoom.Value = start * e.Scale; })</c></example>
    public static T OnPinch<T>(this T node, Action<PinchEventArgs> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        PinchRecognizer.Install();
        NodeInput.Of(node).Pinch += handler;
        return node;
    }
}
