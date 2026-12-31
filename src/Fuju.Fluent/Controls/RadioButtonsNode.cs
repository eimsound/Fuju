using Fuju.Accessibility;
using Fuju.Controls;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Theming;

namespace Fuju.Fluent;

/// <summary>What a group of radio buttons has beside its buttons: WinUI's <c>RadioButtons.Header</c> and <c>MaxColumns</c>.</summary>
public sealed class RadioButtonsOptions
{
    /// <summary>The title above the buttons, which also names the group; none by default.</summary>
    public ContentSlot? Header { get; init; }

    /// <summary>How many columns the buttons may take; 1 by default. Fewer are used where the width has no room for them.</summary>
    public int MaxColumns { get; init; } = 1;
}

/// <summary>
/// A titled group of radio buttons in one or more columns: WinUI's <c>RadioButtons</c>. Made by
/// <see cref="FluentUI.RadioButtons(Func{int}, Action{int}, ContentSlot[], RadioButtonsOptions, Func{int, bool}?)"/>.
/// </summary>
/// <remarks>
/// <para>
/// The buttons fill the first column from the top, then the next; the columns are as wide as the widest button, 7 px apart,
/// and differ by one button at most. Up and down go through the buttons in that order, from the foot of a column to the
/// head of the next; left and right go to the button beside, mirrored in right-to-left layout. Both select as they go, unless
/// <c>Control</c> is held. At the group's edge left and right are left to the page.
/// </para>
/// <para>Accessibility: a radio group named by its header.</para>
/// </remarks>
public sealed class RadioButtonsNode : Layout
{
    private readonly RadioGroup _group = RadioGroup.Vertical();
    private readonly Columns _columns;

    internal RadioButtonsNode(RadioButtonsOptions options)
    {
        _columns = new Columns { Maximum = CheckedColumns(options.MaxColumns) };
        this.Role(SemanticRole.RadioGroup);
        if (options.Header is { } header)
        {
            TextFieldPresenter look = AppTheme.Design.TextFields;
            StackLayout title = UI.Stack(header.ToNode(static t => t.Wrap())).AlignItems(Align.Start).Padding(0, 0, 0, look.HeaderGap);
            title.Style(look.Header);
            AddChild(title);
            FeedbackSlots.NameBy(this, header, title);
        }

        AddChild(_columns);
    }

    /// <summary>How many columns the buttons may take.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public int MaxColumns
    {
        get => _columns.Maximum;
        set => _columns.Maximum = CheckedColumns(value);
    }

    internal void Add(Node buttons) => _columns.Add(buttons);

    internal RowLayout Button(ContentSlot? label, Func<bool> isSelected, Action select, Func<bool>? isEnabled)
    {
        RowLayout button = FluentUI.RadioButtonRow(label, isSelected, select);
        button.OnControlKeyDown(e => MoveAcross(button, e));
        return _group.Add(button, isSelected, select, isEnabled);
    }

    private static int CheckedColumns(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value, nameof(MaxColumns));
        return value;
    }

    // Left and right: the button beside, the nearest in height where a column is shorter or that one is disabled.
    private void MoveAcross(RowLayout from, KeyEventArgs e)
    {
        if ((e.Modifiers & (KeyModifiers.Alt | KeyModifiers.Meta)) != 0 || e.Key.Named is not (NamedKey.ArrowLeft or NamedKey.ArrowRight))
            return;
        bool right = e.Key.Named == NamedKey.ArrowRight;
        Rect at = from.BoundsInWindow;
        SelectableBehaviour? target = null;
        Node? to = null;
        float across = 0, along = 0;
        Visit(_columns);
        if (to is null || !to.Focus())
            return;
        e.Handled = true;
        if ((e.Modifiers & KeyModifiers.Control) == 0)
            target!.Select();

        void Visit(Node parent)
        {
            foreach (Node child in parent.Children)
            {
                if (child.SemanticBehaviour is not SelectableBehaviour behaviour)
                {
                    Visit(child); // The fragment of a list of choices.
                    continue;
                }

                if (!child.IsEffectivelyVisible || !child.IsEffectivelyEnabled)
                    continue;
                Rect bounds = child.BoundsInWindow;
                float x = right ? bounds.X - at.X : at.Right - bounds.Right, y = Math.Abs(bounds.Y - at.Y);
                if (x < 1 || (to is not null && (x > across + 1 || (x > across - 1 && y >= along))))
                    continue;
                (to, target, across, along) = (child, behaviour, x, y);
            }
        }
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        float width = 0, height = 0;
        for (int i = 0; i < children.Count; i++)
        {
            Size size = children[i].Measure(new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity));
            width = Math.Max(width, size.Width);
            height += size.Height;
        }

        Size own = constraints.Constrain(new Size(width, height));
        float y = 0;
        for (int i = 0; i < children.Count; i++)
        {
            children[i].Place(0, y);
            y += children[i].Size.Height;
        }

        return own;
    }

    // Source: WinUI's ColumnMajorUniformToLargestGridLayout.
    private sealed class Columns : Layout
    {
        private int _maximum = 1;

        public int Maximum
        {
            get => _maximum;
            set
            {
                if (value == _maximum)
                    return;
                _maximum = value;
                InvalidateLayout();
            }
        }

        public void Add(Node child) => AddChild(child);

        protected override Size Arrange(LayoutChildren children, Constraints constraints)
        {
            int count = children.Count;
            if (count == 0)
                return constraints.Constrain(default);
            float width = 0, height = 0;
            for (int i = 0; i < count; i++)
            {
                Size size = children[i].Measure(new Constraints(0, constraints.MaxWidth, 0, float.PositiveInfinity));
                width = Math.Max(width, size.Width);
                height = Math.Max(height, size.Height);
            }

            int columns = Math.Min(Maximum, count);
            float room = MathF.Floor((constraints.MaxWidth - width + 0.01f) / (width + RadioButtonStyles.ColumnSpacing));
            columns = Math.Max(1, (int)Math.Min(columns, room + 1));
            int rows = count / columns, longer = count % columns; // The first columns take what is left over.
            float total = (width * columns) + (RadioButtonStyles.ColumnSpacing * (columns - 1));
            for (int i = 0; i < count; i++)
            {
                int inLonger = longer * (rows + 1);
                (int column, int row) = i < inLonger ? (i / (rows + 1), i % (rows + 1)) : (longer + ((i - inLonger) / rows), (i - inLonger) % rows);
                children[i].Place(column * (width + RadioButtonStyles.ColumnSpacing), row * (height + RadioButtonStyles.RowSpacing));
            }

            int most = rows + (longer > 0 ? 1 : 0);
            return constraints.Constrain(new Size(total, (height * most) + (RadioButtonStyles.RowSpacing * (most - 1))));
        }
    }
}
