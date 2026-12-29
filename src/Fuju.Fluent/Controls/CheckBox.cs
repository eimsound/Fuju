using Fuju.Controls;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>A two-state checkbox without a label, bound to a value: <c>CheckBox(() =&gt; Done, v =&gt; Done = v)</c>.</summary>
    /// <param name="isChecked">Reads the value; tracked.</param>
    /// <param name="setChecked">Writes the new value when the user toggles the box.</param>
    /// <remarks><inheritdoc cref="CheckBox(ContentSlot, Func{bool}, Action{bool})" path="/remarks"/></remarks>
    public static RowLayout CheckBox(Func<bool> isChecked, Action<bool> setChecked) => CheckBox(null, isChecked, setChecked);

    /// <summary>A two-state checkbox with a label, bound to a value: <c>CheckBox("Done", () =&gt; Done, v =&gt; Done = v)</c>.</summary>
    /// <param name="label">What follows the box, as WinUI's <c>Content</c>: text, or any content with <c>Slot</c>; <see langword="null"/> for nothing.</param>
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
    /// Accessibility: role check box; Toggle pattern with state on, off or indeterminate; name from the label: its text,
    /// or the name given with other content, else the text inside it.
    /// </para>
    /// </remarks>
    public static RowLayout CheckBox(ContentSlot? label, Func<bool> isChecked, Action<bool> setChecked)
    {
        ArgumentNullException.ThrowIfNull(isChecked);
        ArgumentNullException.ThrowIfNull(setChecked);
        RowLayout row = CheckBoxRow(label, () => isChecked());
        return row.Checkable(isChecked, setChecked);
    }

    /// <summary>
    /// A three-state checkbox bound to a nullable value: checked, unchecked or indeterminate (<see langword="null"/>).
    /// A click cycles unchecked, checked, indeterminate, as WinUI's <c>IsThreeState</c> checkbox does.
    /// </summary>
    /// <param name="label">What follows the box, as WinUI's <c>Content</c>: text, or any content with <c>Slot</c>; <see langword="null"/> for nothing.</param>
    /// <param name="state">Reads the state; tracked.</param>
    /// <param name="setState">Writes the new state when the user toggles the box.</param>
    /// <remarks><inheritdoc cref="CheckBox(ContentSlot, Func{bool}, Action{bool})" path="/remarks"/></remarks>
    public static RowLayout CheckBox(ContentSlot? label, Func<bool?> state, Action<bool?> setState)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(setState);
        return CheckBoxRow(label, state).Checkable(state, setState);
    }

    /// <summary>A three-state checkbox without a label.</summary>
    /// <param name="state">Reads the state; tracked.</param>
    /// <param name="setState">Writes the new state.</param>
    public static RowLayout CheckBox(Func<bool?> state, Action<bool?> setState) => CheckBox(null, state, setState);

    private static RowLayout CheckBoxRow(ContentSlot? label, Func<bool?> state)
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
        // Other content than text is wrapped, so that the 8 px before it do not replace a padding of its own.
        RowLayout row = label is null
            ? Row(cell)
            : Row(cell, (label.IsText ? label.ToNode() : Stack(label.ToNode())).Padding(start: 8)).AlignItems(Align.Baseline);
        if (label is { IsText: false })
            row.AccessibleName(label);
        row.Style(CheckBoxStyles.Root);
        if (label is not null)
            row.MinWidth(CheckBoxStyles.MinWidth);
        box.BorderWidths = new Insets(1); // The colours come from the picked style.
        box.InteractionStateFrom(row);
        return row;
    }
}
