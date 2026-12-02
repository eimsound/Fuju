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
    private readonly Func<double> _value;
    private readonly Action<double> _set;

    internal RangeBehaviour(Func<double> value, Action<double> set, double minimum, double maximum, double smallChange, double largeChange, Orientation orientation, bool reversed)
    {
        if (!(maximum >= minimum))
            throw new ArgumentException("The maximum must not be below the minimum.", nameof(maximum));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(smallChange);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(largeChange);
        _value = value;
        _set = set;
        Minimum = minimum;
        Maximum = maximum;
        SmallChange = smallChange;
        LargeChange = largeChange;
        Orientation = orientation;
        IsDirectionReversed = reversed;
    }

    /// <summary>The smallest value.</summary>
    public double Minimum { get; }

    /// <summary>The largest value.</summary>
    public double Maximum { get; }

    /// <summary>How far an arrow key moves the value.</summary>
    public double SmallChange { get; }

    /// <summary>The large step accessibility reports (WinUI's slider uses it for no key).</summary>
    public double LargeChange { get; }

    /// <summary>Which arrows move the value along the range first: the horizontal ones or the vertical ones.</summary>
    public Orientation Orientation { get; }

    /// <summary>Whether the value grows towards the start (horizontally) or downwards (vertically).</summary>
    public bool IsDirectionReversed { get; }

    /// <summary>The value now. Reading it is tracked.</summary>
    public double Value => _value();

    /// <summary>Sets the value, clamped to the range and not snapped, as accessibility's <c>SetValue</c> does.</summary>
    public void SetValue(double value) => Write(Math.Clamp(value, Minimum, Maximum));

    /// <summary>
    /// The multiple of <paramref name="step"/> nearest to <paramref name="value"/>, counted from zero and within the
    /// range, ties going down: WinUI's <c>Slider.GetClosestStep</c>.
    /// </summary>
    public double ClosestStep(double step, double value)
    {
        if (!(step > 0))
            return Math.Clamp(value, Minimum, Maximum);
        double n = value / step;
        double next = Math.Min(Maximum, Math.Ceiling(n) * step);
        double previous = Math.Max(Minimum, Math.Floor(n) * step);
        return next - value < value - previous ? next : previous;
    }

    /// <summary>Moves by one small step forward (towards <see cref="Maximum"/>) or back, snapped to the step, as an arrow key does.</summary>
    public void Step(bool forward)
    {
        double value = CheckableBehaviour.Untracked(_value);
        double delta = SmallChange;
        double next;
        if (!forward && value == Maximum && Math.IEEERemainder(Maximum, delta) != 0)
            next = Math.Floor(value / delta) * delta; // From the end, to the last whole step.
        else
            next = ClosestStep(delta, forward ? value + delta : value - delta);
        Write(Math.Clamp(next, Minimum, Maximum));
    }

    /// <summary>Sets the value, clamped to the range, as the keyboard and assistive technology do.</summary>
    public void Write(double value)
    {
        if (CheckableBehaviour.Untracked(_value) != value)
            _set(value);
    }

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
        var behaviour = new RangeBehaviour(value, setValue, minimum, maximum, smallChange, largeChange, orientation, reversed);
        node.Interaction.Semantics = behaviour;
        NodeInput input = NodeInput.Of(node);
        input.Focusability = Focusability.Focusable;
        NodeInput.AddBehaviorKeyDown(node, e => behaviour.OnKeyDown(node, e));
        return node;
    }
}
