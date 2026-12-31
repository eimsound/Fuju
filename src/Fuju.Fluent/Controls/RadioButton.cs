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
    public static RowLayout RadioButton(ContentSlot? label, Func<bool> isSelected, Action select)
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
    /// or to mix them with other content, use a <see cref="RadioGroup"/>; for a title or columns, give
    /// <see cref="RadioButtonsOptions"/>.
    /// </remarks>
    public static ColumnLayout RadioButtons(Func<int> selectedIndex, Action<int> select, string[] labels, Func<int, bool>? isEnabled)
    {
        ArgumentNullException.ThrowIfNull(labels);
        return RadioButtons(selectedIndex, select, Array.ConvertAll(labels, static l => (ContentSlot)l), isEnabled);
    }

    /// <summary>
    /// A group of radio buttons selecting an index whose labels follow state or show any content: as
    /// <see cref="RadioButtons(Func{int}, Action{int}, string[], Func{int, bool}?)"/>.
    /// </summary>
    /// <param name="selectedIndex">The selected index, or -1 for none; tracked.</param>
    /// <param name="select">Selects an index.</param>
    /// <param name="labels">The buttons' labels: <c>[Slot(() =&gt; Words.Small), Slot(() =&gt; Words.Large)]</c>.</param>
    /// <param name="isEnabled">Whether the button at an index can be chosen; tracked. <see langword="null"/> for all.</param>
    /// <remarks>Accessibility: the group's role is group; each button is a radio button.</remarks>
    public static ColumnLayout RadioButtons(Func<int> selectedIndex, Action<int> select, ContentSlot[] labels, Func<int, bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(labels);
        ColumnLayout column = RadioColumn();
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

        return column;
    }

    /// <summary>
    /// A group of radio buttons over the application's own list, selecting by key: buttons come, go and change places as the
    /// list does, and one that stays keeps its focus. Otherwise as
    /// <see cref="RadioButtons(Func{int}, Action{int}, string[], Func{int, bool}?)"/>.
    /// </summary>
    /// <param name="items">The choices, as <c>For</c> takes them; tracked.</param>
    /// <param name="key">Identifies a choice across changes; keys must be unique.</param>
    /// <param name="label">A choice's label. Tracked: called again when what it read changes or another value arrives with the same key.</param>
    /// <param name="selected">The selected choice's key; tracked. A key no choice has selects none.</param>
    /// <param name="select">Selects a choice by key.</param>
    /// <param name="isEnabled">Whether a choice can be chosen; tracked. <see langword="null"/> for all.</param>
    /// <param name="itemContainer">Changes a choice's button, once, when the choice enters the list: a tooltip, a test identifier, a context menu.</param>
    /// <remarks>Accessibility: the group's role is group; each button is a radio button.</remarks>
    public static ColumnLayout RadioButtons<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, ContentSlot> label, Func<TKey?> selected,
        Action<TKey> select, Func<T, bool>? isEnabled = null, Action<T, Node>? itemContainer = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(select);
        ColumnLayout column = RadioColumn();
        RadioGroup group = RadioGroup.Vertical();
        column.Add(KeyedButtons(items, key, label, selected, select, isEnabled, itemContainer, group.RadioButton));
        return column;
    }

    /// <summary>
    /// A titled group of radio buttons in one or more columns, selecting an index: WinUI's <c>RadioButtons</c> with its
    /// <c>Header</c> and <c>MaxColumns</c>. Otherwise as
    /// <see cref="RadioButtons(Func{int}, Action{int}, string[], Func{int, bool}?)"/>.
    /// </summary>
    /// <param name="selectedIndex">The selected index, or -1 for none; tracked.</param>
    /// <param name="select">Selects an index.</param>
    /// <param name="labels">The buttons' labels.</param>
    /// <param name="options">The title and the number of columns.</param>
    /// <param name="isEnabled">Whether the button at an index can be chosen; tracked. <see langword="null"/> for all.</param>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="RadioButtonsOptions.MaxColumns"/> is not positive.</exception>
    /// <example><c>RadioButtons(() =&gt; Size, v =&gt; Size = v, ["S", "M", "L", "XL"], new RadioButtonsOptions { Header = "Size", MaxColumns = 2 })</c></example>
    public static RadioButtonsNode RadioButtons(Func<int> selectedIndex, Action<int> select, ContentSlot[] labels, RadioButtonsOptions options,
        Func<int, bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(selectedIndex);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(options);
        var node = new RadioButtonsNode(options);
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            node.Add(node.Button(labels[i], () => selectedIndex() == index, () => select(index), isEnabled is null ? null : () => isEnabled(index)));
        }

        return node;
    }

    /// <summary>
    /// A titled group of radio buttons in one or more columns over the application's own list, selecting by key: as
    /// <see cref="RadioButtons{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, Func{T, ContentSlot}, Func{TKey}, Action{TKey}, Func{T, bool}?, Action{T, Node}?)"/>
    /// with <see cref="RadioButtonsOptions"/>.
    /// </summary>
    /// <param name="items">The choices, as <c>For</c> takes them; tracked.</param>
    /// <param name="key">Identifies a choice across changes; keys must be unique.</param>
    /// <param name="label">A choice's label; tracked.</param>
    /// <param name="selected">The selected choice's key; tracked. A key no choice has selects none.</param>
    /// <param name="select">Selects a choice by key.</param>
    /// <param name="options">The title and the number of columns.</param>
    /// <param name="isEnabled">Whether a choice can be chosen; tracked. <see langword="null"/> for all.</param>
    /// <param name="itemContainer">Changes a choice's button, once, when the choice enters the list.</param>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="RadioButtonsOptions.MaxColumns"/> is not positive.</exception>
    public static RadioButtonsNode RadioButtons<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, ContentSlot> label, Func<TKey?> selected,
        Action<TKey> select, RadioButtonsOptions options, Func<T, bool>? isEnabled = null, Action<T, Node>? itemContainer = null)
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(select);
        ArgumentNullException.ThrowIfNull(options);
        var node = new RadioButtonsNode(options);
        node.Add(KeyedButtons(items, key, label, selected, select, isEnabled, itemContainer, node.Button));
        return node;
    }

    private static Node KeyedButtons<T, TKey>(Func<IEnumerable<T>> items, Func<T, TKey> key, Func<T, ContentSlot> label, Func<TKey?> selected,
        Action<TKey> select, Func<T, bool>? isEnabled, Action<T, Node>? itemContainer, Func<ContentSlot?, Func<bool>, Action, Func<bool>?, RowLayout> make)
        where TKey : notnull =>
        new KeyedItems<T, TKey>(items, key).For(entry =>
        {
            Func<Node> content = () => Dynamic(() => label(entry.Value).ToNode());
            RowLayout button = make(
                content,
                () => entry.Is(selected()),
                () => select(entry.Key),
                isEnabled is null ? null : () => isEnabled(entry.Value));
            if (Reactive.Untracked(() => label(entry.Value).Name) is not null)
                button.AccessibleName(() => label(entry.Value).Name ?? "");
            itemContainer?.Invoke(Reactive.Untracked(() => entry.Value), button);
            return button;
        });

    private static ColumnLayout RadioColumn()
    {
        var column = new ColumnLayout();
        column.Gap(RadioButtonStyles.RowSpacing).Role(SemanticRole.RadioGroup);
        return column;
    }

    internal static RowLayout RadioButtonRow(ContentSlot? label, Func<bool> isSelected, Action select)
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
        RowLayout row = label is null ? Row(cell) : Row(cell, label.ToNode()).Gap(8).AlignItems(Align.Baseline);
        row.Style(RadioButtonStyles.Root).Selectable(isSelected, select);
        if (label is not null)
            row.MinWidth(RadioButtonStyles.MinWidth);
        if (label is { IsText: false })
            row.AccessibleName(label);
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
    /// A radio button in a group: <see cref="FluentUI.RadioButton(ContentSlot?, Func{bool}, Action)"/>'s look and accessibility, with the
    /// group's keyboard behaviour.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <param name="label">The label, after the circle; <see langword="null"/> for none.</param>
    /// <param name="isSelected">Whether it is selected; tracked.</param>
    /// <param name="select">Selects it.</param>
    /// <param name="isEnabled">Whether it can be chosen; tracked. <see langword="null"/> for always.</param>
    public static RowLayout RadioButton(this RadioGroup group, ContentSlot? label, Func<bool> isSelected, Action select, Func<bool>? isEnabled = null)
    {
        ArgumentNullException.ThrowIfNull(group);
        return group.Add(FluentUI.RadioButtonRow(label, isSelected, select), isSelected, select, isEnabled);
    }
}
