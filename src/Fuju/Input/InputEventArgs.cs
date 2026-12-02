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

    internal void Reset(in ScrollEvent scrollEvent, Node? target)
    {
        Event = scrollEvent;
        Target = target;
        Handled = false;
    }
}
