using Fuju.Animation;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;

namespace Fuju;

public static partial class Modifiers
{
    /// <summary>
    /// Makes the node click repeatedly while held, as WinUI's <c>RepeatButton</c>: <paramref name="onClick"/> runs at a
    /// primary press, again after <paramref name="delayMilliseconds"/> and then every
    /// <paramref name="intervalMilliseconds"/> while the press lasts and the pointer is over the node (leaving pauses the
    /// repeats; coming back restarts them after the delay). While the node has focus, <c>Space</c> does the same while
    /// held, and <c>Enter</c> clicks once. The node becomes focusable and shows its pressed style while held. Ignored
    /// while the node or an ancestor is disabled.
    /// </summary>
    /// <remarks>
    /// The waits between repeats ask the window for a delayed frame (<see cref="IPlatformWindow.RequestFrameAfter(TimeSpan)"/>);
    /// on a platform that does not implement it, frames come at every refresh until then.
    /// </remarks>
    public static T Repeating<T>(this T node, Action onClick, int delayMilliseconds = 500, int intervalMilliseconds = 33)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(onClick);
        ArgumentOutOfRangeException.ThrowIfNegative(delayMilliseconds);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(intervalMilliseconds);
        var behaviour = new RepeatBehaviour(node, onClick, TimeSpan.FromMilliseconds(delayMilliseconds).Ticks, TimeSpan.FromMilliseconds(intervalMilliseconds).Ticks);
        Interaction interaction = node.Interaction;
        interaction.Tracker = behaviour;
        interaction.Semantics = behaviour;
        NodeInput input = NodeInput.Of(node);
        input.Focusability = Focusability.Focusable;
        NodeInput.AddBehaviorKeyDown(node, behaviour.OnKeyDown);
        NodeInput.AddBehaviorKeyUp(node, behaviour.OnKeyUp);
        input.FocusChanged += behaviour.OnFocusChanged;
        return node;
    }
}

/// <summary>
/// The repeat behaviour (<c>.Repeating(...)</c>). Accessibility: the Invoke pattern, whose action is
/// <see cref="Invoke"/> (one click).
/// </summary>
public sealed partial class RepeatBehaviour : IPointerTracker, ISlottedAnimator
{
    private readonly Node _node;
    private readonly Action _onClick;
    private readonly long _delay;
    private readonly long _interval;
    private bool _pointer; // A primary press is held.
    private bool _over;
    private bool _key; // Space is held.
    private long _next = long.MaxValue; // Negative: that many ticks after the next frame.
    private int _slot = -1;

    internal RepeatBehaviour(Node node, Action onClick, long delay, long interval)
    {
        _node = node;
        _onClick = onClick;
        _delay = delay;
        _interval = interval;
    }

    /// <summary>Clicks once, as accessibility's Invoke does.</summary>
    public void Invoke()
    {
        if (_node.IsEffectivelyEnabled)
            Handlers.Invoke(_node, _onClick); // Each repeat runs as a click does, the timer's included.
    }

    int ISlottedAnimator.ClockSlot
    {
        get => _slot;
        set => _slot = value;
    }

    private bool Repeating => ((_pointer && _over) || _key) && _node.IsEffectivelyEnabled;

    private void Start()
    {
        Handlers.Invoke(_node, _onClick); // Each repeat runs as a click does, the timer's included.
        _next = -Math.Max(1, _delay);
        Schedule();
    }

    private void Schedule()
    {
        if (_node.Host is not { IsShowing: true } host)
            return;
        if (!Repeating)
        {
            host.Delays.Cancel(this);
            return;
        }

        host.Clock.Add(this); // The next frame turns a pending wait into a moment.
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (!_node.IsEffectivelyEnabled)
        {
            _pointer = false;
            StopKey();
            return false;
        }

        if (!Repeating || _node.Host is not { } host)
            return false;
        long ticks = now.Ticks;
        if (_next < 0)
            _next = ticks - _next;
        if (_next <= ticks)
        {
            _next = ticks + _interval;
            Handlers.Invoke(_node, _onClick); // Each repeat runs as a click does, the timer's included.
            if (!Repeating)
                return false;
        }

        host.Delays.WakeAt(this, _next);
        return false;
    }

    void IPointerTracker.PointerPressed(Point position)
    {
        _pointer = true;
        _over = true;
        Start();
    }

    void IPointerTracker.PointerMoved(Point position)
    {
        Point local = PointerTracking.ToLocal(_node, position);
        bool over = local.X >= 0 && local.Y >= 0 && local.X < _node.Size.Width && local.Y < _node.Size.Height;
        if (over == _over)
            return;
        _over = over;
        if (over)
            _next = -Math.Max(1, _delay); // WinUI restarts with the delay when the pointer comes back.
        Schedule();
    }

    bool IPointerTracker.PointerReleased(Point position)
    {
        _pointer = false;
        Schedule();
        return true; // The press already clicked; the release does not click again.
    }

    void IPointerTracker.PointerCancelled()
    {
        _pointer = false;
        Schedule();
    }

    internal void OnKeyDown(KeyEventArgs e)
    {
        if (e.Target != _node || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        if (e.Key == Key.Space)
        {
            e.Handled = true;
            if (e.IsRepeat || _key)
                return; // The repeats are timed here, not by the keyboard's auto-repeat.
            _key = true;
            SetKeyPressed(true);
            Start();
        }
        else if (e.Key.Named == NamedKey.Enter)
        {
            e.Handled = true;
            if (!e.IsRepeat)
                Handlers.Invoke(_node, _onClick); // Each repeat runs as a click does, the timer's included.
        }
    }

    internal void OnKeyUp(KeyEventArgs e)
    {
        if (e.Key != Key.Space || !_key)
            return;
        e.Handled = true;
        StopKey();
    }

    internal void OnFocusChanged(bool focused)
    {
        if (!focused)
            StopKey();
    }

    private void StopKey()
    {
        if (!_key)
            return;
        _key = false;
        SetKeyPressed(false);
        Schedule();
    }

    private void SetKeyPressed(bool pressed)
    {
        Interaction interaction = _node.Interaction;
        if (interaction.IsKeyPressed == pressed)
            return;
        interaction.IsKeyPressed = pressed;
        interaction.OnStateChanged(_node, interaction.Pressed);
    }
}
