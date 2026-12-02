using Fuju.Input;
using Fuju.Platform;

namespace Fuju;

/// <summary>
/// What a checkable node is, for accessibility and tests: its current state and how it changes. Attached by
/// <c>.Checkable(...)</c>, which keeps it in the node's interaction data (<c>Interaction.Semantics</c>).
/// </summary>
/// <remarks>
/// Accessibility: the Toggle pattern (<c>ToggleState</c> on, off or indeterminate; the <c>Toggle</c> action is
/// <see cref="Toggle"/>). The node's role is the control's (check box, toggle button, toggle switch).
/// </remarks>
public sealed partial class CheckableBehaviour
{
    private readonly Func<bool?> _state;
    private readonly Action<bool?> _set;

    internal CheckableBehaviour(Func<bool?> state, Action<bool?> set, bool threeState)
    {
        _state = state;
        _set = set;
        IsThreeState = threeState;
    }

    /// <summary>Whether the node cycles through the indeterminate state.</summary>
    public bool IsThreeState { get; }

    /// <summary>The state: checked, unchecked, or <see langword="null"/> for indeterminate. Reading it is tracked.</summary>
    public bool? State => _state();

    /// <summary>
    /// Moves to the next state, as a click does: unchecked to checked; checked to indeterminate if the node has three
    /// states, else to unchecked; indeterminate to unchecked (WinUI's <c>ToggleButton.OnToggle</c>).
    /// </summary>
    public void Toggle()
    {
        bool? state = Untracked(_state);
        _set(state == true ? (IsThreeState ? null : false) : state is null ? false : true);
    }

    /// <summary>Sets a state directly, as the keypad's <c>+</c> and <c>-</c> do on a two-state checkbox.</summary>
    public void SetState(bool? state)
    {
        if (state is null && !IsThreeState)
            throw new ArgumentException("A two-state node cannot be indeterminate.", nameof(state));
        if (Untracked(_state) != state)
            _set(state);
    }

    internal static TValue Untracked<TValue>(Func<TValue> read)
    {
        Computation? tracking = Computation.Current;
        Computation.Current = null;
        try
        {
            return read();
        }
        finally
        {
            Computation.Current = tracking;
        }
    }
}

public static partial class Modifiers
{
    /// <summary>
    /// Makes the node a two-state toggle bound to a value: a click (a primary press released over it, or
    /// <c>Space</c> released while it has focus) sets the opposite value. <c>Enter</c> does not toggle it, and the
    /// keypad's <c>+</c> and <c>-</c> check and uncheck it, as with WinUI's <c>CheckBox</c>. The node becomes
    /// focusable and shows its pressed style while <c>Space</c> is held. Ignored while the node or an ancestor is
    /// disabled.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="isChecked">Reads the value; the controls built on the behaviour track it.</param>
    /// <param name="setChecked">Writes a new value, usually to the state it was read from: <c>v =&gt; Done = v</c>.</param>
    /// <param name="keypad">Whether the keypad's <c>+</c> and <c>-</c> check and uncheck it; a toggle switch takes neither.</param>
    public static T Checkable<T>(this T node, Func<bool> isChecked, Action<bool> setChecked, bool keypad = true)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        return Attach(node, new CheckableBehaviour(() => isChecked(), v => setChecked(v == true), threeState: false), keypad);
    }

    /// <summary>
    /// Makes the node a three-state toggle: unchecked, checked and indeterminate (<see langword="null"/>), which a
    /// click cycles through in that order, as WinUI's <c>IsThreeState</c> checkbox does. Otherwise as the two-state
    /// form, without the keypad keys.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="state">Reads the state.</param>
    /// <param name="setState">Writes a new state.</param>
    public static T Checkable<T>(this T node, Func<bool?> state, Action<bool?> setState)
        where T : Node
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(setState);
        return Attach(node, new CheckableBehaviour(state, setState, threeState: true));
    }

    private static T Attach<T>(T node, CheckableBehaviour behaviour, bool keypad = true)
        where T : Node
    {
        Interaction interaction = node.Interaction;
        interaction.Click = behaviour.Toggle;
        interaction.EnterClicks = false;
        interaction.Semantics = behaviour;
        if (keypad && !behaviour.IsThreeState)
            NodeInput.AddBehaviorKeyDown(node, e => OnCheckKey(node, behaviour, e));
        return node;
    }

    private static void OnCheckKey(Node node, CheckableBehaviour behaviour, KeyEventArgs e)
    {
        if (e.Target != node || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        if (e.Code == KeyCode.NumpadAdd)
        {
            behaviour.SetState(true);
            e.Handled = true;
        }
        else if (e.Code == KeyCode.NumpadSubtract)
        {
            behaviour.SetState(false);
            e.Handled = true;
        }
    }
}
