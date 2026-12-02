using Fuju.Theming;
using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Styling;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// A button that stays pressed: WinUI's <c>ToggleButton</c>, bound to a value. Unchecked it looks like
    /// <see cref="Button(string, Action)"/>; checked, like <see cref="AccentButton(string, Action)"/>.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="isChecked">Reads the value; tracked.</param>
    /// <param name="setChecked">Writes the new value when the user toggles it.</param>
    /// <remarks>
    /// <para>
    /// A click, <c>Space</c> released or <c>Enter</c> toggles it (WinUI's toggle button takes <c>Enter</c>, unlike its
    /// checkbox). The background fades over 83 ms between states, as WinUI's <c>BrushTransition</c> does.
    /// </para>
    /// <para>Accessibility: role button; Toggle pattern with state on or off (or indeterminate); name from the label.</para>
    /// </remarks>
    public static StackLayout ToggleButton(string label, Func<bool> isChecked, Action<bool> setChecked)
    {
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        StackLayout button = ToggleButtonNode(label, () => isChecked());
        button.Checkable(isChecked, setChecked, keypad: false); // The keypad's + and - are the checkbox's alone.
        button.ClicksOnEnter();
        button.Role(SemanticRole.Button); // A button with the Toggle pattern, as WinUI's.
        return button;
    }

    /// <summary>A three-state toggle button: a click cycles unchecked, checked, indeterminate (which looks unchecked).</summary>
    /// <param name="label">The label.</param>
    /// <param name="state">Reads the state; tracked.</param>
    /// <param name="setState">Writes the new state.</param>
    /// <remarks><inheritdoc cref="ToggleButton(string, Func{bool}, Action{bool})" path="/remarks"/></remarks>
    public static StackLayout ToggleButton(string label, Func<bool?> state, Action<bool?> setState)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(setState);
        StackLayout button = ToggleButtonNode(label, state);
        button.Checkable(state, setState);
        button.ClicksOnEnter();
        button.Role(SemanticRole.Button); // A button with the Toggle pattern, as WinUI's.
        return button;
    }

    private static StackLayout ToggleButtonNode(string label, Func<bool?> state) =>
        Stack(Text(label))
            .AlignItems(Align.Center)
            .Padding(ButtonStyles.Padding)
            .WithBorderWidth(1)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Style(() => state() == true ? ToggleButtonStyles.Checked : ToggleButtonStyles.Unchecked);

    internal static T WithBorderWidth<T>(this T node, float width)
        where T : Node
    {
        node.BorderWidths = new Insets(width);
        return node;
    }
}
