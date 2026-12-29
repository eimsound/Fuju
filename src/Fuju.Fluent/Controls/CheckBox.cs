using System.Runtime.CompilerServices;
using Fuju.Controls;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>A two-state checkbox without a label, bound to a value: <c>CheckBox(() =&gt; Done, v =&gt; Done = v)</c>.</summary>
    /// <param name="isChecked">Reads the value; tracked.</param>
    /// <param name="setChecked">Writes the new value when the user toggles the box.</param>
    /// <remarks><inheritdoc cref="CheckBox(string, Func{bool}, Action{bool})" path="/remarks"/></remarks>
    public static RowLayout CheckBox(Func<bool> isChecked, Action<bool> setChecked) => CheckBox(null, isChecked, setChecked);

    /// <summary>A two-state checkbox with a label, bound to a value: <c>CheckBox("Done", () =&gt; Done, v =&gt; Done = v)</c>.</summary>
    /// <param name="label">The label, after the box; <see langword="null"/> for none.</param>
    /// <param name="isChecked">Reads the value; tracked.</param>
    /// <param name="setChecked">Writes the new value when the user toggles the box.</param>
    /// <remarks>
    /// <para>
    /// WinUI's <c>CheckBox</c>: a 20 px box with a 4 px radius, 8 px before the label, in a row at least 32 px high
    /// and 120 px wide. The colours are <see cref="CheckBoxStyles"/>' tokens, which follow the accent and the system's
    /// high-contrast colours. The whole row is the control: the box shows its hover and press wherever the pointer is
    /// on it.
    /// </para>
    /// <para>
    /// Behaviour: <see cref="Modifiers.Checkable{T}(T, Func{bool}, Action{bool}, bool)"/>. A click (released over the row)
    /// or <c>Space</c> (released) toggles it; <c>Enter</c> does not; the keypad's <c>+</c> and <c>-</c> check and
    /// uncheck a two-state box (not a three-state one). Keyboard focus shows Fluent's focus visual around the row. Disable it with <c>.Enabled(false)</c>.
    /// </para>
    /// <para>
    /// Accessibility: role check box; Toggle pattern with state on, off or indeterminate; name from the label.
    /// </para>
    /// </remarks>
    [OverloadResolutionPriority(1)] // A null label is this form's.
    public static RowLayout CheckBox(string? label, Func<bool> isChecked, Action<bool> setChecked)
    {
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        RowLayout row = CheckBoxRow(label is null ? null : CheckBoxLabel(Text(label)), () => isChecked());
        return row.Checkable(isChecked, setChecked);
    }

    /// <summary>
    /// A three-state checkbox bound to a nullable value: checked, unchecked or indeterminate (<see langword="null"/>).
    /// A click cycles unchecked, checked, indeterminate, as WinUI's <c>IsThreeState</c> checkbox does.
    /// </summary>
    /// <param name="label">The label, after the box; <see langword="null"/> for none.</param>
    /// <param name="state">Reads the state; tracked.</param>
    /// <param name="setState">Writes the new state when the user toggles the box.</param>
    /// <remarks><inheritdoc cref="CheckBox(string, Func{bool}, Action{bool})" path="/remarks"/></remarks>
    [OverloadResolutionPriority(1)] // A null label is this form's.
    public static RowLayout CheckBox(string? label, Func<bool?> state, Action<bool?> setState)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(setState);
        return CheckBoxRow(label is null ? null : CheckBoxLabel(Text(label)), state).Checkable(state, setState);
    }

    /// <summary>A three-state checkbox without a label.</summary>
    /// <param name="state">Reads the state; tracked.</param>
    /// <param name="setState">Writes the new state.</param>
    public static RowLayout CheckBox(Func<bool?> state, Action<bool?> setState) => CheckBox(null, state, setState);

    /// <summary>A two-state checkbox with a label that follows the state it reads, such as the application's language.</summary>
    /// <param name="label">Reads the label; tracked.</param>
    /// <param name="isChecked">Reads the value; tracked.</param>
    /// <param name="setChecked">Writes the new value when the user toggles the box.</param>
    /// <remarks><inheritdoc cref="CheckBox(string, Func{bool}, Action{bool})" path="/remarks"/></remarks>
    public static RowLayout CheckBox(Func<string> label, Func<bool> isChecked, Action<bool> setChecked)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        return CheckBoxRow(CheckBoxLabel(Text(label)), () => isChecked()).Checkable(isChecked, setChecked);
    }

    /// <summary>A three-state checkbox with a label that follows the state it reads.</summary>
    /// <param name="label">Reads the label; tracked.</param>
    /// <param name="state">Reads the state; tracked.</param>
    /// <param name="setState">Writes the new state when the user toggles the box.</param>
    /// <remarks><inheritdoc cref="CheckBox(string, Func{bool}, Action{bool})" path="/remarks"/></remarks>
    public static RowLayout CheckBox(Func<string> label, Func<bool?> state, Action<bool?> setState)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(setState);
        return CheckBoxRow(CheckBoxLabel(Text(label)), state).Checkable(state, setState);
    }

    /// <summary>A two-state checkbox whose label is any content: an icon and text, two lines of text.</summary>
    /// <param name="content">The content after the box, as WinUI's <c>Content</c>.</param>
    /// <param name="isChecked">Reads the value; tracked.</param>
    /// <param name="setChecked">Writes the new value when the user toggles the box.</param>
    /// <remarks>
    /// The checkbox's name is the text inside <paramref name="content"/>; give content without text a name with
    /// <c>.AccessibleName</c>. Otherwise as <see cref="CheckBox(string, Func{bool}, Action{bool})"/>.
    /// </remarks>
    public static RowLayout CheckBox(Node content, Func<bool> isChecked, Action<bool> setChecked)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        return CheckBoxRow(CheckBoxLabel(Stack(content)), () => isChecked()).Checkable(isChecked, setChecked);
    }

    /// <summary>A three-state checkbox whose label is any content.</summary>
    /// <param name="content">The content after the box.</param>
    /// <param name="state">Reads the state; tracked.</param>
    /// <param name="setState">Writes the new state when the user toggles the box.</param>
    /// <remarks><inheritdoc cref="CheckBox(Node, Func{bool}, Action{bool})" path="/remarks"/></remarks>
    public static RowLayout CheckBox(Node content, Func<bool?> state, Action<bool?> setState)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(setState);
        return CheckBoxRow(CheckBoxLabel(Stack(content)), state).Checkable(state, setState);
    }

    private static T CheckBoxLabel<T>(T label)
        where T : Node => label.Padding(start: 8);

    private static RowLayout CheckBoxRow(Node? label, Func<bool?> state)
    {
        // Glyphs.Checkmark and Dash (the official 12 px icons) drawn 15 px wide: WinUI's animated check spans 9.35 px of
        // the 20 px box with a 1.225 px stroke; the 12 px check mark spans 7.5 units with a 1-unit stroke, so at 15 px
        // 9.4 px with a 1.25 px stroke, in the same place.
        StackLayout box = Stack(new CheckGlyphNode(CheckBoxStyles.BoxSize, 15, state))
            .Width(CheckBoxStyles.BoxSize)
            .Height(CheckBoxStyles.BoxSize)
            .CornerRadius(FluentMetrics.ControlCornerRadius)
            .Style(() => state() switch
            {
                true => CheckBoxStyles.Checked,
                false => CheckBoxStyles.Unchecked,
                null => CheckBoxStyles.Indeterminate,
            });

        // WinUI's 32 px high cell keeps the box at the top beside a label that wraps, centred on its first line's letters.
        StackLayout cell = Stack(box).AlignItems(Align.Center).Width(CheckBoxStyles.BoxSize).Height(CheckBoxStyles.MinHeight);
        RowLayout row = label is null ? Row(cell) : Row(cell, label).AlignItems(Align.Baseline);
        row.Style(CheckBoxStyles.Root);
        if (label is not null)
            row.MinWidth(CheckBoxStyles.MinWidth);
        box.BorderWidths = new Insets(1); // The colours come from the picked style.
        box.InteractionStateFrom(row);
        return row;
    }
}
