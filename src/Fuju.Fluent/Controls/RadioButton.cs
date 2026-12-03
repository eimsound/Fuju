using Fuju.Controls;
using Fuju.Accessibility;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju.Fluent;

public static partial class FluentUI
{
    /// <summary>
    /// A radio button: WinUI's <c>RadioButton</c>, selected when <paramref name="isSelected"/> says so and selecting
    /// with <paramref name="select"/>. Radio buttons bound to one value form a group:
    /// <c>RadioButton("Red", () =&gt; Colour == Red, () =&gt; Colour = Red)</c>.
    /// </summary>
    /// <param name="label">The label, after the circle; <see langword="null"/> for none.</param>
    /// <param name="isSelected">Whether it is selected; tracked.</param>
    /// <param name="select">Selects it.</param>
    /// <remarks>
    /// <para>
    /// A 20 px circle, 8 px before the label, in a row at least 32 px high and 120 px wide; selected, the circle fills
    /// with the accent colour around a 12 px dot that grows to 14 px under the pointer and shrinks to 10 px when pressed
    /// (250 ms, <c>cubic-bezier(0, 0, 0, 1)</c>); pressing an unselected one grows a dot from 4 to 10 px (167 ms).
    /// </para>
    /// <para>
    /// A click or <c>Space</c> (released) selects it; <c>Enter</c> does not. The arrow keys move focus to the previous
    /// or next radio button among its siblings, wrapping, without selecting it, as WinUI's standalone radio button does.
    /// For a group in which selection follows the arrows and <c>Tab</c> stops once, use
    /// <see cref="RadioButtons(Func{int}, Action{int}, string[])"/>.
    /// </para>
    /// <para>Accessibility: role radio button; SelectionItem pattern (selected or not; Select); name from the label.</para>
    /// </remarks>
    public static RowLayout RadioButton(string? label, Func<bool> isSelected, Action select)
    {
        RowLayout row = RadioButtonRow(label, isSelected, select);
        row.OnControlKeyDown(e => RadioArrows(row, e));
        return row;
    }

    /// <summary>
    /// A group of radio buttons selecting an index, as WinUI's <c>RadioButtons</c> control: one column, 8 px apart, one
    /// <c>Tab</c> stop (the selected button, or the first if none is), and the up and down arrows move focus and select
    /// as they go (with <c>Control</c> held they only move focus), without wrapping, skipping disabled buttons.
    /// </summary>
    /// <param name="selectedIndex">The selected index, or -1 for none; tracked.</param>
    /// <param name="select">Selects an index.</param>
    /// <param name="labels">The buttons' labels.</param>
    /// <remarks>Accessibility: the group's role is group; each button is a radio button as above.</remarks>
    public static ColumnLayout RadioButtons(Func<int> selectedIndex, Action<int> select, params string[] labels) =>
        RadioButtons(selectedIndex, select, labels, null);

    /// <summary>
    /// A group of radio buttons selecting an index, some of which may be disabled: as
    /// <see cref="RadioButtons(Func{int}, Action{int}, string[])"/>, with <paramref name="isEnabled"/> saying which
    /// buttons can be chosen. A disabled button is greyed and skipped by <c>Tab</c> and the arrows.
    /// </summary>
    /// <param name="selectedIndex">The selected index, or -1 for none; tracked.</param>
    /// <param name="select">Selects an index.</param>
    /// <param name="labels">The buttons' labels.</param>
    /// <param name="isEnabled">Whether the button at an index can be chosen; tracked. <see langword="null"/> for all.</param>
    /// <remarks>
    /// Accessibility: the group's role is group; each button is a radio button. To lay a group's buttons out in a row
    /// or a grid, or to mix them with other content, use a <see cref="RadioGroup"/>.
    /// </remarks>
    public static ColumnLayout RadioButtons(Func<int> selectedIndex, Action<int> select, string[] labels, Func<int, bool>? isEnabled)
    {
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(labels);
        var column = new ColumnLayout();
        column.Gap(RadioButtonStyles.RowSpacing);
        RadioGroup group = RadioGroup.Vertical();
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            column.Add(group.RadioButton(
                labels[i],
                () => selectedIndex() == index,
                () => select(index),
                isEnabled is null ? null : () => isEnabled(index)));
        }

        column.Role(SemanticRole.RadioGroup);
        return column;
    }

    internal static RowLayout RadioButtonRow(string? label, Func<bool> isSelected, Action select)
    {
        ArgumentNullException.ThrowIfNull(isSelected);
        ArgumentNullException.ThrowIfNull(select);
        StackLayout dot = Stack()
            .Width(RadioButtonStyles.DotSize)
            .Height(RadioButtonStyles.DotSize)
            .CornerRadius(RadioButtonStyles.DotSize / 2)
            .Style(() => isSelected() ? RadioButtonStyles.CheckedDot : RadioButtonStyles.UncheckedDot);
        dot.BorderWidths = new Insets(1);
        StackLayout circle = Stack(dot)
            .AlignItems(Align.Center)
            .Width(RadioButtonStyles.CircleSize)
            .Height(RadioButtonStyles.CircleSize)
            .CornerRadius(RadioButtonStyles.CircleSize / 2)
            .Style(() => isSelected() ? RadioButtonStyles.CheckedCircle : RadioButtonStyles.UncheckedCircle);
        circle.BorderWidths = new Insets(1);

        // WinUI's 32 px high cell keeps the circle at the top beside a label that wraps, centred on its first line's letters.
        StackLayout cell = Stack(circle).AlignItems(Align.Center).Width(RadioButtonStyles.CircleSize).Height(RadioButtonStyles.MinHeight);
        RowLayout row = label is null ? Row(cell) : Row(cell, Text(label).Padding(start: 8)).AlignItems(Align.Baseline);
        row.Style(RadioButtonStyles.Root).Selectable(isSelected, select);
        if (label is not null)
            row.MinWidth(RadioButtonStyles.MinWidth);
        circle.InteractionStateFrom(row);
        dot.InteractionStateFrom(row);
        return row;
    }

    /// <summary>A standalone radio button's arrows: focus to the previous or next radio sibling, wrapping, not selecting.</summary>
    private static void RadioArrows(RowLayout row, KeyEventArgs e)
    {
        if (e.Target != row || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0 || row.Parent is not { } parent)
            return;
        int step = e.Key.Named switch
        {
            NamedKey.ArrowDown or NamedKey.ArrowRight => 1,
            NamedKey.ArrowUp or NamedKey.ArrowLeft => -1,
            _ => 0,
        };
        if (step == 0)
            return;
        e.Handled = true;
        ReadOnlySpan<Node> siblings = parent.Children;
        int at = parent.IndexOfChild(row);
        for (int n = 1; n < siblings.Length; n++)
        {
            Node candidate = siblings[((at + (step * n)) % siblings.Length + siblings.Length) % siblings.Length];
            if (candidate.SemanticBehaviour is SelectableBehaviour && candidate.Focus())
                return;
        }
    }
}

/// <summary>The modifiers of the Fluent controls: <c>group.RadioButton(...)</c>, <c>.TeachingTip(...)</c> and the others.</summary>
public static partial class FluentModifiers
{
    /// <summary>
    /// A radio button in a group: <see cref="FluentUI.RadioButton(string?, Func{bool}, Action)"/>'s look and accessibility, with the
    /// group's keyboard behaviour.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="label">The label, after the circle; <see langword="null"/> for none.</param>
    /// <param name="isSelected">Whether it is selected; tracked.</param>
    /// <param name="select">Selects it.</param>
    /// <param name="isEnabled">Whether it can be chosen; tracked. <see langword="null"/> for always.</param>
    public static RowLayout RadioButton(this RadioGroup group, string? label, Func<bool> isSelected, Action select, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(group);
        return group.Add(FluentUI.RadioButtonRow(label, isSelected, select), isSelected, select, isEnabled);
    }
}
