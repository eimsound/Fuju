using Fuju.Platform;

namespace Fuju.Input;

/// <summary>
/// A pointer press, release or move on its way from the deepest node under the pointer up through its ancestors.
/// Set <see cref="Handled"/> to stop it there.
/// </summary>
/// <remarks>
/// A window reuses one instance for every event, so the object is only valid during the handler call; copy
/// <see cref="Event"/> to keep it.
/// </remarks>
public sealed class PointerEventArgs
{
    internal PointerEventArgs(WindowHost window)
    {
        Window = window;
    }

    /// <summary>The event as the platform reported it.</summary>
    public PointerEvent Event { get; private set; }

    /// <summary>Whether the pointer was pressed, released, moved or cancelled.</summary>
    public PointerEventKind Kind => Event.Kind;

    /// <summary>The button pressed or released; <see cref="PointerButton.None"/> for a move.</summary>
    public PointerButton Button => Event.Button;

    /// <summary>
    /// For a press or a release, its place in a series of presses in quick succession at about the same place, counted
    /// by the system's rules (its double-click time and distance): 1 for a single click, 2 for the second press of a
    /// double click. Zero for a move.
    /// </summary>
    public int ClickCount => Event.ClickCount;

    /// <summary>The modifiers held.</summary>
    public KeyModifiers Modifiers => Event.Modifiers;

    /// <summary>The kind of device.</summary>
    public PointerType PointerType => Event.PointerType;

    /// <summary>The pointer in logical window coordinates.</summary>
    public Point WindowPosition => Event.Position;

    /// <summary>
    /// The pointer relative to the top-left corner of the node whose handler is running, as of its last layout, in
    /// logical pixels (x grows to the right in either layout direction).
    /// </summary>
    public Point Position { get; private set; }

    /// <summary>The deepest node under the pointer, where the event started.</summary>
    public Node? Target { get; private set; }

    /// <summary>The window the event arrived in.</summary>
    public WindowHost Window { get; }

    /// <summary>Set it to stop the event from reaching the ancestors. It does not cancel a click or a drag.</summary>
    public bool Handled { get; set; }

    /// <summary>
    /// When the event happened, on the clock of frame timestamps (<see cref="Animation.AnimationClock.Now"/>), as a
    /// drag's <see cref="DragEventArgs.Timestamp"/> is: the system's own time for the event where the platform gives it
    /// (<see cref="PointerEvent.Time"/>), else the moment the window handled it. It advances while the window is still, as
    /// the animation clock's own time does not, and a test's window advances it.
    /// </summary>
    public TimeSpan Timestamp { get; private set; }

    internal void Reset(in PointerEvent pointerEvent, Node? target)
    {
        Event = pointerEvent;
        Target = target;
        Timestamp = new TimeSpan(Window.InputNow);
        Handled = false;
    }

    internal void At(Node node) => Position = PointerTracking.ToLocal(node, Event.Position);
}

/// <summary>
/// Routes pointer events to the application's handlers (<c>.OnPointerPressed</c>, <c>.OnPointerMoved</c>,
/// <c>.OnPointerReleased</c>, <c>.OnDoubleClick</c>). Installed by the first of those modifiers, so that an application
/// that uses none carries none of it; one instance serves every window.
/// </summary>
internal abstract class PointerRouting
{
    /// <summary>The routing, once any node asked for pointer events.</summary>
    internal static PointerRouting? Installed;

    /// <summary>A pointer event that reached the window, before its click, focus and drag handling. Never consumes it.</summary>
    public abstract void OnPointer(WindowHost host, in PointerEvent pointerEvent);
}

/// <summary>The one implementation of <see cref="PointerRouting"/>.</summary>
internal sealed class PointerEvents : PointerRouting
{
    public static void Install() => Installed ??= new PointerEvents();

    public override void OnPointer(WindowHost host, in PointerEvent pointerEvent)
    {
        PointerEventKind kind = pointerEvent.Kind;
        if (kind == PointerEventKind.Leave)
            return;
        Node? target = host.HitTest(pointerEvent.Position);
        if (target is null)
            return;

        // Disabled is inherited: everything at or below the topmost disabled node is skipped.
        Node? topDisabled = null;
        for (Node? node = target; node is not null; node = node.Parent)
        {
            if (!node.IsEnabled)
                topDisabled = node;
        }

        State? state = null;
        PointerEventArgs? args = null;
        try
        {
            bool skipping = topDisabled is not null;
            bool doubleClick = kind == PointerEventKind.Down && pointerEvent.Button == PointerButton.Primary && pointerEvent.ClickCount == 2;
            for (Node? node = target; node is not null && args is not { Handled: true }; node = node.Parent)
            {
                if (!skipping && node.InteractionState?.Input is { } input)
                {
                    Action<PointerEventArgs>? handler = kind switch
                    {
                        PointerEventKind.Down => input.PointerPressed,
                        PointerEventKind.Up => input.PointerReleased,
                        PointerEventKind.Cancel => input.PointerCanceled,
                        _ => input.PointerMoved,
                    };
                    if (handler is not null)
                    {
                        if (args is null)
                        {
                            state = State.Of(host);
                            args = state.Rent(host);
                            args.Reset(pointerEvent, target);
                        }

                        args.At(node);
                        handler(args);
                    }

                    if (doubleClick && input.DoubleClick is { } action && node.IsMounted)
                    {
                        doubleClick = false; // The nearest node that takes double clicks has it.
                        action();
                    }
                }

                if (node == topDisabled)
                    skipping = false;
                if (!node.IsMounted)
                    break; // A handler removed it.
            }
        }
        finally
        {
            if (args is not null)
                state!.Return(args);
        }
    }

    /// <summary>A window's reused event object.</summary>
    private sealed class State
    {
        private static readonly WindowExtensionSlot<State> s_slot = new();
        private PointerEventArgs? _args;
        private bool _inUse;

        public static State Of(WindowHost host) => host.GetOrCreateExtension(s_slot, static () => new State());

        public PointerEventArgs Rent(WindowHost window)
        {
            // A handler that synthesises a pointer event gets a fresh object; the shared one is still in use.
            if (_inUse)
                return new PointerEventArgs(window);
            _inUse = true;
            return _args ??= new PointerEventArgs(window);
        }

        public void Return(PointerEventArgs args)
        {
            if (args == _args)
                _inUse = false;
        }
    }
}
