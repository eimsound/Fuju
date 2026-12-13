using Fuju.Platform;

namespace Fuju.Input;

/// <summary>
/// A key press or release on its way from the focused node up through its ancestors. Set
/// <see cref="Handled"/> to stop it.
/// </summary>
/// <remarks>
/// A window reuses one instance for every event, so the object is only valid during the handler call;
/// copy <see cref="Event"/> to keep it.
/// </remarks>
public sealed class KeyEventArgs
{
    internal KeyEventArgs(WindowHost window)
    {
        Host = window;
    }

    /// <summary>The event as the platform reported it.</summary>
    public KeyEvent Event { get; private set; }

    /// <summary>Whether the key went down (or repeats) or up.</summary>
    public KeyEventKind Kind => Event.Kind;

    /// <summary>What the key means with the current layout.</summary>
    public Key Key => Event.Key;

    /// <summary>The physical key.</summary>
    public KeyCode Code => Event.Code;

    /// <summary>The modifiers held.</summary>
    public KeyModifiers Modifiers => Event.Modifiers;

    /// <summary>Whether this is an automatic repeat.</summary>
    public bool IsRepeat => Event.IsRepeat;

    /// <summary>The node the event was sent to: the focused node, or <see langword="null"/> when nothing has focus.</summary>
    public Node? Target { get; private set; }

    /// <summary>The window the event arrived in.</summary>
    public AppWindow Window => Host.AppWindow;

    /// <summary>The host of the window the event arrived in (a popup's own, for an event in a popup).</summary>
    internal WindowHost Host { get; }

    /// <summary>
    /// Set it to stop the event: no further handler, behaviour or shortcut sees it, and the platform
    /// does not turn the key press into text.
    /// </summary>
    public bool Handled { get; set; }

    /// <summary>Whether this press triggers a chord, with <see cref="KeyModifiers.Primary"/> resolved for this platform.</summary>
    public bool Matches(KeyChord chord) => chord.Matches(Event, Host.Input.PrimaryModifier);

    /// <summary>The text editing conventions of the window the press arrived in (<see cref="WindowHost.EditingConvention"/>).</summary>
    public Editing.TextEditingConvention EditingConvention => Host.EditingConvention;

    /// <summary>
    /// Has the platform decide what this press does as a text editing key, and has the focused node that takes text (an
    /// <see cref="ITextInputTarget"/>) carry it out, here, at the calling handler's place in the press's route. A node that
    /// edits text calls it from its key handler, after its own keys, so that the application's handlers before it come
    /// first and an unhandled press goes on up the tree.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Where the system interprets keys (macOS, through <see cref="IPlatformWindow.InterpretKey"/>), its key bindings and
    /// the user's (<c>DefaultKeyBinding.dict</c>) decide: the text, compositions and <see cref="TextCommand"/>s they make
    /// of the press reach the target through <see cref="ITextInputTarget.OnTextInput"/>, the composition callbacks and
    /// <see cref="ITextInputTarget.OnTextCommand"/> before this returns. Elsewhere the convention's
    /// <see cref="Editing.TextKeyBindings"/> table decides, and its command reaches the target the same way, through
    /// <see cref="ITextInputTarget.OnTextCommand"/>. The commands of the standard Edit menu (select all, copy, cut, paste,
    /// undo, redo) come from the table everywhere, since macOS sends them from its menu, not from its key bindings. So a
    /// target that carries out every <see cref="TextCommand"/> behaves as the system's text boxes do on every system.
    /// </para>
    /// <para>
    /// The press is marked handled when the target performed a command for it, or, where the system interprets keys, took
    /// any text, composition or input method edit the system made of it. A key release, a press already handled and a
    /// press while nothing that takes text has focus do nothing.
    /// </para>
    /// </remarks>
    /// <returns>Whether the press is handled.</returns>
    public bool InterpretEditingKey()
    {
        if (Handled || Kind == KeyEventKind.Up || !Host.Input.HasTextTarget)
            return false;
        Editing.TextKeyBindings table = Editing.TextKeyBindings.For(Host.EditingConvention);
        bool matched = table.TryMatch(Event, out Editing.TextKeyBinding binding);
        if (!(matched && Editing.TextKeyBindings.IsMenuCommand(binding.Command)))
        {
            int before = WindowInput.TextActions;
            if (Host.InterpretKey())
            {
                // The system decided; a press nothing it made of applied to goes on up the tree.
                if (WindowInput.TextActions != before)
                    Handled = true;
                return Handled;
            }
        }

        if (matched && Host.Input.OnTextCommand(binding.Command, binding.ExtendsSelection))
            Handled = true;
        return Handled;
    }

    internal void Reset(in KeyEvent keyEvent, Node? target)
    {
        Event = keyEvent;
        Target = target;
        Handled = false;
    }
}

/// <summary>
/// A wheel or trackpad scroll on its way from the node under the pointer up through its ancestors.
/// Set <see cref="Handled"/> once a node has scrolled.
/// </summary>
/// <remarks>
/// A window reuses one instance for every event, so the object is only valid during the handler call;
/// copy <see cref="Event"/> to keep it.
/// </remarks>
public sealed class ScrollEventArgs
{
    internal ScrollEventArgs(WindowHost window)
    {
        Host = window;
    }

    /// <summary>The event as the platform reported it; see <see cref="ScrollEvent"/> for the conventions.</summary>
    public ScrollEvent Event { get; private set; }

    /// <summary>How far to scroll horizontally, in logical pixels; positive scrolls right.</summary>
    public float DeltaX => Event.DeltaX;

    /// <summary>How far to scroll vertically, in logical pixels; positive scrolls down.</summary>
    public float DeltaY => Event.DeltaY;

    /// <summary>Whether the delta is continuous (trackpad) rather than converted from wheel notches.</summary>
    public bool IsPrecise => Event.IsPrecise;

    /// <summary>Where the event falls in a gesture.</summary>
    public ScrollPhase Phase => Event.Phase;

    /// <summary>Whether the system generated the event as momentum.</summary>
    public bool IsMomentum => Event.IsMomentum;

    /// <summary>The modifiers held.</summary>
    public KeyModifiers Modifiers => Event.Modifiers;

    /// <summary>The pointer position, in logical window coordinates.</summary>
    public Point Position => Event.Position;

    /// <summary>The deepest node under the pointer.</summary>
    public Node? Target { get; private set; }

    /// <summary>The window the event arrived in.</summary>
    public AppWindow Window => Host.AppWindow;

    /// <summary>The host of the window the event arrived in (a popup's own, for an event in a popup).</summary>
    internal WindowHost Host { get; }

    /// <summary>Set it to stop the event from reaching the ancestors.</summary>
    public bool Handled { get; set; }

    /// <summary>
    /// When the event happened, on the clock of frame timestamps (<see cref="Animation.AnimationClock.Now"/>), as a
    /// drag's <see cref="DragEventArgs.Timestamp"/> is: the system's own time for the event where the platform gives it
    /// (<see cref="ScrollEvent.Time"/>), else the moment the window handled it.
    /// </summary>
    public TimeSpan Timestamp { get; private set; }

    /// <summary>
    /// How fast the gesture has been scrolling, in <see cref="DeltaX"/>'s and <see cref="DeltaY"/>'s units and direction a
    /// second, over its last 150 milliseconds, as a drag's <see cref="DragEventArgs.Velocity"/> is measured: at a
    /// touchpad's <see cref="ScrollPhase.Ended"/>, the speed the fingers lifted at, which tells a flick from a slow
    /// release. A gesture counts from its <see cref="ScrollPhase.Began"/> (or <see cref="ScrollPhase.MayBegin"/>); wheel
    /// events without phases count from the first after a pause.
    /// </summary>
    public Point Velocity { get; private set; }

    internal void Reset(in ScrollEvent scrollEvent, Node? target, long ticks, Point velocity)
    {
        Event = scrollEvent;
        Target = target;
        Timestamp = new TimeSpan(ticks);
        Velocity = velocity;
        Handled = false;
    }
}
