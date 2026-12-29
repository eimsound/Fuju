using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// A value in a range that the keyboard adjusts: what <c>.Adjustable(...)</c> attaches, and what accessibility reads.
/// Its stepping is WinUI's <c>RangeBase</c> and <c>Slider</c>: values snap to multiples of the step counted from
/// zero, ties rounding down, and are clamped to the range.
/// </summary>
/// <remarks>
/// Accessibility: the RangeValue pattern (<see cref="Value"/>, <see cref="Minimum"/>, <see cref="Maximum"/>,
/// <see cref="SmallChange"/>, <see cref="LargeChange"/>; read-only while disabled; <see cref="SetValue"/> clamps and
/// does not snap).
/// </remarks>
public sealed partial class RangeBehaviour
{
    private readonly Node _node;
    private readonly Func<double> _value;
    private readonly Action<double> _set;
    private readonly Signal<Func<double>> _minimum;
    private readonly Signal<Func<double>> _maximum;
    private readonly Signal<Func<double>> _smallChange;
    private readonly Signal<Func<double>> _largeChange;
    private readonly Signal<byte> _orientation;

    internal RangeBehaviour(Node node, Func<double> value, Action<double> set, double minimum, double maximum, double smallChange, double largeChange, Orientation orientation, bool reversed)
    {
        if (!(maximum >= minimum))
            throw new ArgumentException("The maximum must not be below the minimum.", nameof(maximum));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(smallChange);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(largeChange);
        _node = node;
        _value = value;
        _set = set;
        _minimum = new(() => minimum);
        _maximum = new(() => maximum);
        _smallChange = new(() => smallChange);
        _largeChange = new(() => largeChange);
        _orientation = new((byte)orientation);
        IsDirectionReversed = reversed;
    }

    /// <summary>The smallest value; tracked.</summary>
    public double Minimum => _minimum.Value();

    /// <summary>The largest value; tracked.</summary>
    public double Maximum => _maximum.Value();

    /// <summary>How far an arrow key moves the value; tracked.</summary>
    public double SmallChange => _smallChange.Value();

    /// <summary>The large step accessibility reports (WinUI's slider uses it for no key); tracked.</summary>
    public double LargeChange => _largeChange.Value();

    /// <summary>Which arrows move the value along the range first: the horizontal ones or the vertical ones. Tracked.</summary>
    public Orientation Orientation
    {
        get => (Orientation)_orientation.Value;
        set => _orientation.Value = (byte)value;
    }

    /// <summary>
    /// Bounds the range by two functions, read again when what they read changes, as WinUI's <c>Minimum</c> and
    /// <c>Maximum</c> may be set at any time. A value the application holds outside the new bounds is left as it is; the
    /// next step lands inside them.
    /// </summary>
    /// <param name="minimum">Reads the smallest value; tracked.</param>
    /// <param name="maximum">Reads the largest value; tracked.</param>
    public void SetLimits(Func<double> minimum, Func<double> maximum)
    {
        ArgumentNullException.ThrowIfNull(minimum);
        ArgumentNullException.ThrowIfNull(maximum);
        _minimum.Value = minimum;
        _maximum.Value = maximum;
    }

    /// <summary>Takes the small and large changes from two functions, read again when what they read changes.</summary>
    /// <param name="smallChange">Reads an arrow key's step; tracked.</param>
    /// <param name="largeChange">Reads the large step reported to accessibility; tracked.</param>
    public void SetChanges(Func<double> smallChange, Func<double> largeChange)
    {
        ArgumentNullException.ThrowIfNull(smallChange);
        ArgumentNullException.ThrowIfNull(largeChange);
        _smallChange.Value = smallChange;
        _largeChange.Value = largeChange;
    }

    /// <summary>Whether the value grows towards the start (horizontally) or downwards (vertically).</summary>
    public bool IsDirectionReversed { get; }

    /// <summary>The value now. Reading it is tracked.</summary>
    public double Value => _value();

    /// <summary>Sets the value, clamped to the range and not snapped, as accessibility's <c>SetValue</c> does.</summary>
    public void SetValue(double value) => Write(Clamp(value));

    /// <summary>
    /// The multiple of <paramref name="step"/> nearest to <paramref name="value"/>, counted from zero and within the
    /// range, ties going down: WinUI's <c>Slider.GetClosestStep</c>.
    /// </summary>
    public double ClosestStep(double step, double value)
    {
        if (!(step > 0))
            return Clamp(value);
        double n = value / step;
        double next = Math.Min(Maximum, Math.Ceiling(n) * step);
        double previous = Math.Max(Minimum, Math.Floor(n) * step);
        return next - value < value - previous ? next : previous;
    }

    /// <summary>
    /// Moves by one small step forward (towards <see cref="Maximum"/>) or back, snapped to the step, as an arrow key does.
    /// On a node with <see cref="Modifiers.OnStep{T}"/> the handler receives the step instead, and nothing is set.
    /// </summary>
    public void Step(bool forward)
    {
        if (_node.InvokeStep(forward ? SmallChange : -SmallChange))
            return;
        double value = CheckableBehaviour.Untracked(_value);
        double delta = SmallChange;
        double next;
        if (!forward && value == Maximum && Math.IEEERemainder(Maximum, delta) != 0)
            next = Math.Floor(value / delta) * delta; // From the end, to the last whole step.
        else
            next = ClosestStep(delta, forward ? value + delta : value - delta);
        Write(Clamp(next));
    }

    /// <summary>Sets the value, clamped to the range, as the keyboard and assistive technology do.</summary>
    public void Write(double value)
    {
        if (CheckableBehaviour.Untracked(_value) != value)
            _set(value);
    }

    // Bounds read from functions can pass through an inverted state, which Math.Clamp refuses.
    private double Clamp(double value) => Math.Min(Math.Max(value, Minimum), Maximum);

    /// <summary>The keyboard of WinUI's slider: arrows step (horizontal ones mirrored in right-to-left layout), Home and End go to the ends.</summary>
    internal void OnKeyDown(Node node, KeyEventArgs e)
    {
        if (e.Target != node || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        bool invert = node.IsRightToLeft ^ IsDirectionReversed;
        switch (e.Key.Named)
        {
            case NamedKey.ArrowLeft:
                Step(forward: invert);
                break;
            case NamedKey.ArrowRight:
                Step(forward: !invert);
                break;
            case NamedKey.ArrowUp:
                Step(forward: !IsDirectionReversed);
                break;
            case NamedKey.ArrowDown:
                Step(forward: IsDirectionReversed);
                break;
            case NamedKey.Home:
                Write(Minimum);
                break;
            case NamedKey.End:
                Write(Maximum);
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}

public static partial class Modifiers
{
    /// <summary>
    /// Makes the node adjust a value in a range with the keyboard, as WinUI's <c>Slider</c> does: the left and right
    /// arrows step by <paramref name="smallChange"/> (left decreases, mirrored in right-to-left layout and by
    /// <paramref name="reversed"/>), up increases and down decreases (only <paramref name="reversed"/> flips them), and
    /// <c>Home</c> and <c>End</c> go to the ends. Steps land on multiples of <paramref name="smallChange"/>. The node
    /// becomes focusable. Keys with <c>Control</c>, <c>Alt</c> or <c>Meta</c> are left alone, and so are
    /// <c>Page Up</c> and <c>Page Down</c>, which WinUI's slider ignores.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="value">Reads the value.</param>
    /// <param name="setValue">Writes a new value.</param>
    /// <param name="minimum">The smallest value.</param>
    /// <param name="maximum">The largest value.</param>
    /// <param name="smallChange">An arrow key's step.</param>
    /// <param name="largeChange">The large step reported to accessibility.</param>
    /// <param name="orientation">The range's axis, reported to accessibility.</param>
    /// <param name="reversed">Whether the value grows towards the start or downwards.</param>
    public static T Adjustable<T>(this T node, Func<double> value, Action<double> setValue, double minimum = 0, double maximum = 100,
        double smallChange = 1, double largeChange = 10, Fuju.Orientation orientation = Fuju.Orientation.Horizontal, bool reversed = false)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(setValue);
        var behaviour = new RangeBehaviour(node, value, setValue, minimum, maximum, smallChange, largeChange, orientation, reversed);
        node.Interaction.Semantics = behaviour;
        NodeInput input = NodeInput.Of(node);
        input.Focusability = Focusability.Focusable;
        NodeInput.AddBehaviorKeyDown(node, e => behaviour.OnKeyDown(node, e));
        return node;
    }

    /// <summary>
    /// <see cref="Adjustable{T}(T, Func{double}, Action{double}, double, double, double, double, Fuju.Orientation, bool)"/> with
    /// bounds and steps read from functions, for a range that changes while the node is shown: a track's length, a
    /// document's page count.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="value">Reads the value.</param>
    /// <param name="setValue">Writes a new value.</param>
    /// <param name="minimum">Reads the smallest value; tracked.</param>
    /// <param name="maximum">Reads the largest value; tracked.</param>
    /// <param name="smallChange">Reads an arrow key's step; 1 when omitted.</param>
    /// <param name="largeChange">Reads the large step reported to accessibility; 10 when omitted.</param>
    /// <param name="orientation">The range's axis, reported to accessibility.</param>
    /// <param name="reversed">Whether the value grows towards the start or downwards.</param>
    public static T Adjustable<T>(this T node, Func<double> value, Action<double> setValue, Func<double> minimum, Func<double> maximum,
        Func<double>? smallChange = null, Func<double>? largeChange = null, Fuju.Orientation orientation = Fuju.Orientation.Horizontal,
        bool reversed = false)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(minimum);
        ArgumentNullException.ThrowIfNull(maximum);
        node.Adjustable(value, setValue, double.NegativeInfinity, double.PositiveInfinity, 1, 10, orientation, reversed);
        var behaviour = (RangeBehaviour)node.Interaction.Semantics!;
        behaviour.SetLimits(minimum, maximum);
        behaviour.SetChanges(smallChange ?? (static () => 1), largeChange ?? (static () => 10));
        return node;
    }

    /// <summary>
    /// Has a handler take the steps of a control that adjusts a number, which then sets nothing for them: a slider, a
    /// number box, anything
    /// <see cref="Adjustable{T}(T, Func{double}, Action{double}, double, double, double, double, Fuju.Orientation, bool)"/>. Without it, a step sets the value the control works out from the
    /// one it shows; with it, the application learns that the user asked for one more or one less, and applies that to the
    /// value it holds. For a value that others change too, or that the control shows late:
    /// <c>NumberBox(() =&gt; counter.Value, counter.Set).OnStep(counter.Add)</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A step is an arrow key, a number box's <c>Page Up</c>, <c>Page Down</c>, spin buttons and wheel, an assistive
    /// technology's increment or decrement, and <see cref="RangeBehaviour.Step"/>. Each is reported once, as it was asked
    /// for: before the control reads its value, snaps, limits to the range or leaves out what changes nothing, so a step up
    /// is reported at the maximum too. The direction is the value's: in right-to-left layout, the right arrow of a
    /// horizontal slider steps by a negative amount.
    /// </para>
    /// <para>
    /// What names a value still goes to the setter: a drag or a press on a slider's track, <c>Home</c> and <c>End</c>, a
    /// number typed into a number box (stepped from before it is committed, it is set as well: the step starts from the
    /// typed number, not from the value), and an assistive technology's set value. Several handlers each receive the step,
    /// in the order they were added. On a node that is no such control the handler is never called.
    /// </para>
    /// </remarks>
    /// <param name="node">The control.</param>
    /// <param name="handler">Receives how far to step: the control's small or large change, negative towards the minimum.</param>
    public static T OnStep<T>(this T node, Action<double> handler)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(handler);
        NodeInput.Of(node).Step += handler;
        return node;
    }
}

public abstract partial class Node
{
    /// <summary>
    /// Whether the node has an <see cref="Modifiers.OnStep{T}"/> handler to take its steps: what <see cref="InvokeStep"/>
    /// would return, without stepping. For a control that offers a step only where it does something: at the maximum, a
    /// step up has nothing to set, but a handler takes it all the same.
    /// </summary>
    /// <remarks>
    /// <see langword="false"/> does not mean that the control has no steps: without a handler, it sets a value for them.
    /// Reading this is not tracked. A control that describes itself to assistive technologies by it is described again
    /// after <see cref="InvalidateSemantics"/>, should a handler be added once the node is shown.
    /// </remarks>
    public bool TakesSteps => InteractionState?.Input?.Step is not null;

    /// <summary>
    /// Hands a step to the node's <see cref="Modifiers.OnStep{T}"/> handlers, in the scope they were attached in. A control
    /// that adjusts a number calls it for each step it is asked for, before it works out a value, and sets nothing if this
    /// returns <see langword="true"/>.
    /// </summary>
    /// <param name="amount">How far to step: negative towards the minimum, whatever the layout direction.</param>
    /// <returns>Whether the node had a handler, which took the step.</returns>
    public bool InvokeStep(double amount)
    {
        if (InteractionState?.Input?.Step is not { } step)
            return false;
        Handlers.Entered entered = Handlers.Enter(this);
        try
        {
            step(amount);
        }
        finally
        {
            Handlers.Exit(entered);
        }

        return true;
    }
}
