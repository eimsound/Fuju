using Fuju.Animation;
using Fuju.Platform;

namespace Fuju.Input;

/// <summary>How the user asked for a context menu.</summary>
public enum ContextRequestSource : byte
{
    /// <summary>The secondary button (or, on Apple systems, the primary button with <c>Control</c> held).</summary>
    Pointer,

    /// <summary>The menu key, or <c>Shift</c>+<c>F10</c>.</summary>
    Keyboard,

    /// <summary>A touch or a pen held still: a long press.</summary>
    Hold,
}

/// <summary>
/// A request for a context menu on its way from the node it concerns (the node under the pointer, or the focused node
/// for the keyboard) up through its ancestors. Set <see cref="Handled"/> once a node has shown its menu.
/// </summary>
/// <remarks>A window reuses one instance for every request, so the object is only valid during the handler call.</remarks>
public sealed class ContextRequestedEventArgs
{
    internal ContextRequestedEventArgs(WindowHost window)
    {
        Host = window;
    }

    /// <summary>The window the request arrived in.</summary>
    public AppWindow Window => Host.AppWindow;

    /// <summary>The host of the window the event arrived in (a popup's own, for an event in a popup).</summary>
    internal WindowHost Host { get; }

    /// <summary>The node the request concerns: the deepest node under the pointer, or the focused node.</summary>
    public Node? Target { get; private set; }

    /// <summary>How the user asked.</summary>
    public ContextRequestSource Source { get; private set; }

    /// <summary>
    /// Where the pointer was, in logical pixels relative to the window's content, for <see cref="ContextRequestSource.Pointer"/>
    /// and <see cref="ContextRequestSource.Hold"/>; for the keyboard there is no point, and a menu goes beside its node.
    /// </summary>
    public Point? Position { get; private set; }

    /// <summary>Set it to stop the request from reaching the ancestors.</summary>
    public bool Handled { get; set; }

    /// <summary>
    /// For a long press it handled: the finger's press goes on, so that dragging it extends the selection the long press
    /// made, as on a phone. Otherwise a handled long press ends the press, which then clicks nothing when it lifts.
    /// </summary>
    internal bool KeepsPress { get; set; }

    /// <summary>What <see cref="WhenReleased"/> registered.</summary>
    internal Action? Released { get; private set; }

    /// <summary>
    /// For a long press (<see cref="ContextRequestSource.Hold"/>) this handler handles: calls <paramref name="released"/>
    /// once when the finger or pen that held lifts, the system cancels it, or the window closes, so that what the long
    /// press showed (a tooltip) can stay while it is held and go after. The press itself has ended: lifting clicks
    /// nothing. For the other sources nothing is held and the action is not called.
    /// </summary>
    /// <param name="released">What to do when the hold ends; a later call replaces an earlier one.</param>
    public void WhenReleased(Action released)
    {
        ArgumentNullException.ThrowIfNull(released);
        if (Source == ContextRequestSource.Hold)
            Released = released;
    }

    internal void Reset(Node? target, ContextRequestSource source, Point? position)
    {
        Target = target;
        Source = source;
        Position = position;
        Handled = false;
        KeepsPress = false;
        Released = null;
    }
}

/// <summary>
/// Turns presses and keys into context requests and routes them. Installed by the first <c>.OnContextRequested(...)</c>,
/// so that an application without context menus carries none of it; one instance serves every window.
/// </summary>
internal abstract class ContextRouting
{
    /// <summary>The routing, once any node asked for context requests.</summary>
    internal static ContextRouting? Installed;

    /// <summary>A pointer event that reached the window (and was not swallowed by a popup's dismissal). Returns whether it was consumed.</summary>
    public abstract bool OnPointer(WindowHost host, in PointerEvent pointerEvent);

    /// <summary>A key press nothing on the focused node's path handled. Returns whether it asked for a context menu that a node showed.</summary>
    public abstract bool OnKey(WindowHost host, in KeyEvent keyEvent, Node? focused);

    /// <summary>Cancels any pending touch-hold timer on <paramref name="host"/> when another gesture takes over the touch.</summary>
    public abstract void CancelHold(WindowHost host);
}

/// <summary>The one implementation of <see cref="ContextRouting"/>.</summary>
internal sealed class ContextRequests : ContextRouting
{
    /// <summary>
    /// How far, in logical pixels, a held touch may move and still be a long press. Source: UIKit's
    /// <c>UILongPressGestureRecognizer.allowableMovement</c>, "The default distance is 10 points"; WinUI leaves the hold
    /// to the system's gesture recogniser, whose tolerance is neither in its sources nor documented.
    /// </summary>
    internal const float HoldSlop = 10;

    /// <summary>
    /// How much longer a finger held on a drag source must stay still before it asks for a context menu. Source: WinUI's
    /// <c>CONTEXT_REQUEST_ON_HOLD_DELAY_MSEC</c> (<c>ContextMenuProcessor.cpp</c> 21), waited on a draggable element.
    /// </summary>
    internal const long DraggableHoldDelayTicks = 500 * TimeSpan.TicksPerMillisecond;

    public static void Install() => Installed ??= new ContextRequests();

    public override bool OnPointer(WindowHost host, in PointerEvent pointerEvent)
    {
        HostState? existing = HostState.Find(host);
        switch (pointerEvent.Kind)
        {
            case PointerEventKind.Down when pointerEvent.Button == PointerButton.Secondary:
                existing?.CancelHold();
                if (!host.Platform.OpensContextMenuOnRelease)
                    Raise(host, host.HitTest(pointerEvent.Position), ContextRequestSource.Pointer, pointerEvent.Position);
                return false;

            case PointerEventKind.Up when pointerEvent.Button == PointerButton.Secondary:
                if (host.Platform.OpensContextMenuOnRelease)
                    Raise(host, host.HitTest(pointerEvent.Position), ContextRequestSource.Pointer, pointerEvent.Position);
                return false;

            case PointerEventKind.Down when pointerEvent.Button == PointerButton.Primary &&
                                            host.Platform.PrimaryModifier == KeyModifiers.Meta &&
                                            (pointerEvent.Modifiers & KeyModifiers.Control) != 0:
                // Control-click on Apple systems: a context request instead of a press; its release does nothing.
                if (Raise(host, host.HitTest(pointerEvent.Position), ContextRequestSource.Pointer, pointerEvent.Position))
                {
                    HostState.Of(host).SwallowRelease = true;
                    return true;
                }

                if (existing is not null)
                    existing.SwallowRelease = false;
                return false;

            case PointerEventKind.Up or PointerEventKind.Cancel when existing is { SwallowRelease: true } && pointerEvent.Button == PointerButton.Primary:
                existing.SwallowRelease = false;
                return true;

            case PointerEventKind.Down when pointerEvent.Button == PointerButton.Primary && pointerEvent.PointerType != PointerType.Mouse:
                existing?.EndHeld(); // A release the window never saw (a pinch took it) ends with the next press.
                HostState.Of(host).StartHold(pointerEvent.Position, pointerEvent.PointerId);
                return false;

            case PointerEventKind.Move when existing is { Holding: true } && pointerEvent.PointerId == existing.HoldPointer:
                existing.MoveHold(pointerEvent.Position);
                return false;

            case PointerEventKind.Up or PointerEventKind.Cancel or PointerEventKind.Leave:
                existing?.CancelHold();
                existing?.EndHeld(pointerEvent.PointerId);
                return false;
        }

        return false;
    }

    public override bool OnKey(WindowHost host, in KeyEvent keyEvent, Node? focused)
    {
        if (keyEvent.Kind != KeyEventKind.Down || keyEvent.IsRepeat)
            return false;
        KeyModifiers modifiers = keyEvent.Modifiers & (KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta);
        bool menuKey = keyEvent.Key.Named == NamedKey.ContextMenu && modifiers == KeyModifiers.None;
        bool shiftF10 = keyEvent.Key.Named == NamedKey.F10 && modifiers == KeyModifiers.Shift;
        if (!menuKey && !shiftF10)
            return false;
        Node? target = focused?.InteractionState?.Input?.KeyboardContextTarget?.Invoke() ?? focused;
        return Raise(host, target, ContextRequestSource.Keyboard, null);
    }

    public override void CancelHold(WindowHost host) => HostState.Find(host)?.CancelHold();

    /// <summary>Sends a request from a node up to the root; returns whether a handler took it.</summary>
    internal static bool Raise(WindowHost host, Node? target, ContextRequestSource source, Point? position) =>
        Raise(host, target, source, position, out _, out _, out _);

    internal static bool Raise(WindowHost host, Node? target, ContextRequestSource source, Point? position, out bool keepsPress, out Action? released, out Node? handledBy)
    {
        keepsPress = false;
        released = null;
        handledBy = null;
        if (target is null)
            return false;

        // Disabled is inherited: everything at or below the topmost disabled node is skipped.
        Node? topDisabled = null;
        for (Node? node = target; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled)
                topDisabled = node;
        }

        HostState? state = null;
        ContextRequestedEventArgs? args = null;
        try
        {
            bool skipping = topDisabled is not null;
            for (Node? node = target; node is not null; node = node.Parent)
            {
                if (!skipping && node.InteractionState?.Input?.ContextRequested is { } handler)
                {
                    if (args is null)
                    {
                        state = HostState.Of(host);
                        args = state.Rent(host);
                        args.Reset(target, source, position);
                    }

                    Handlers.Invoke(node, handler, args);
                    if (args.Handled)
                    {
                        keepsPress = args.KeepsPress;
                        released = args.Released;
                        handledBy = node;
                        return true;
                    }
                }

                if (node == topDisabled)
                    skipping = false;
            }

            return false;
        }
        finally
        {
            if (args is not null)
                state!.Return(args);
        }
    }

    /// <summary>A window's long press in progress and its reused event object.</summary>
    private sealed class HostState(WindowHost host) : WindowExtension, ISlottedAnimator
    {
        private static readonly WindowExtensionSlot<HostState> s_slot = new();
        private ContextRequestedEventArgs? _args;
        private bool _argsInUse;
        private Point _holdStart;
        private int _slot = -1;
        private bool _deferred;
        private Action? _released;
        private Node? _releasedFor; // The node whose handler asked: the callback runs as its handlers do.
        private uint _heldPointer;

        public bool SwallowRelease;

        public bool Holding { get; private set; }

        public uint HoldPointer { get; private set; }

        int ISlottedAnimator.ClockSlot
        {
            get => _slot;
            set => _slot = value;
        }

        public static HostState? Find(WindowHost host) => host.GetExtension(s_slot);

        public static HostState Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static h => new HostState(h));

        public override void OnClosed()
        {
            Holding = false;
            _args = null;
            _argsInUse = false;
            EndHeld();
        }

        public void EndHeld() => EndHeld(_heldPointer);

        /// <summary>The finger whose long press was handled has lifted: tells whoever asked (<see cref="ContextRequestedEventArgs.WhenReleased"/>).</summary>
        public void EndHeld(uint pointer)
        {
            if (_released is not { } released || pointer != _heldPointer)
                return;
            Node node = _releasedFor!;
            _released = null;
            _releasedFor = null;
            Handlers.Invoke(node, released);
        }

        public ContextRequestedEventArgs Rent(WindowHost window)
        {
            if (_argsInUse)
                return new ContextRequestedEventArgs(window);
            _argsInUse = true;
            return _args ??= new ContextRequestedEventArgs(window);
        }

        public void Return(ContextRequestedEventArgs args)
        {
            if (args == _args)
                _argsInUse = false;
        }

        public void StartHold(Point position, uint pointer)
        {
            CancelHold();
            Holding = true;
            _deferred = false;
            HoldPointer = pointer;
            _holdStart = position;
            // The system's long-press time. WinUI requests the context menu when the system's gesture recogniser reports a
            // hold, and 500 ms after that on a draggable or pannable element (CONTEXT_REQUEST_ON_HOLD_DELAY_MSEC,
            // ContextMenuProcessor.cpp 21): that is the default where the system reports none.
            host.Delays.WakeAt(this, host.Delays.After(TimeSpan.FromTicks(host.SystemAppearance.LongPressOrDefault * TimeSpan.TicksPerMillisecond)));
        }

        public void MoveHold(Point position)
        {
            float dx = position.X - _holdStart.X, dy = position.Y - _holdStart.Y;
            float slop = MathF.Max(HoldSlop, host.SystemAppearance.TouchSlop); // Still where the system says it has not moved.
            if ((dx * dx) + (dy * dy) > slop * slop)
                CancelHold();
        }

        public void CancelHold()
        {
            if (!Holding)
                return;
            Holding = false;
            host.Delays.Cancel(this);
            host.Clock.Remove(this);
        }

        bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
        {
            if (!Holding)
                return false;
            if (!_deferred && host.PressTracker(out _) is { LiftsOnHold: true })
            {
                // A held drag source is ready to be lifted: the menu waits until the finger has stayed still this much longer.
                _deferred = true;
                host.Delays.WakeAt(this, host.Delays.After(TimeSpan.FromTicks(DraggableHoldDelayTicks)));
                return false;
            }

            Holding = false;
            Point at = _holdStart;
            Node? target = host.HitTest(at);
            if (!Raise(host, target, ContextRequestSource.Hold, at, out bool keepsPress, out Action? released, out Node? handler))
                return false;
            _released = released;
            _releasedFor = handler;
            _heldPointer = HoldPointer;
            host.PerformLongPressFeedback();
            if (!keepsPress)
                host.CancelPress(); // The touch that asked for the menu clicks nothing when it lifts.
            return false;
        }
    }
}
