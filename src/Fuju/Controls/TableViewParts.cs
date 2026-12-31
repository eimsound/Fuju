using System.Numerics;
using Fuju.Accessibility;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>
/// A line of a table, a row or the header: frozen cells at the start edge and, clipped beside them, a strip of the
/// other cells that moves as the table scrolls across. It follows the list's cross axis itself, so the list measures
/// it at the viewport's width and tells it the visible part.
/// </summary>
internal abstract class TableLine : Node, ICrossScrollFollower
{
    /// <summary>
    /// How far beyond the visible part across cells are created: none. A cell entirely outside its line's clip would be
    /// left out when painted, which makes the line's recorded paint incomplete, and an incomplete range cannot replay
    /// moved: every row would paint again on every vertical scroll frame. Cells are created in the frame that first
    /// shows them instead.
    /// </summary>
    internal const float Overscan = 0;

    private protected readonly TableViewNode _table;
    private readonly CellStrip _frozen;
    private readonly CellStrip _scrolling;
    private readonly LineClip _clip;
    private float _offset;
    private float _viewport = -1;
    private int _version = -1;

    private protected TableLine(TableViewNode table)
    {
        _table = table;
        OwnerScope = Scope.Current;
        _frozen = new CellStrip(this, frozen: true);
        _scrolling = new CellStrip(this, frozen: false);
        _clip = new LineClip(_scrolling);
        AddChild(_clip);
        AddChild(_frozen);
    }

    internal TableViewNode Table => _table;

    /// <summary>The line's width as of its last layout or the list's last report.</summary>
    internal float Viewport => _viewport;

    /// <summary>The scope the line's cells are created under.</summary>
    internal Scope? OwnerScope { get; }

    /// <summary>Whether only the cells in view exist (rows), or every cell (the header).</summary>
    internal abstract bool Virtualized { get; }

    /// <summary>
    /// The height at the line's bottom that its cells leave free, for a line drawn there that a cell's own fill must not
    /// cover (the header's).
    /// </summary>
    internal virtual float LineBelowCells => 0;

    /// <summary>Creates the node of a cell, inside a scope of its own.</summary>
    internal abstract Node CreateCellNode(int column);

    /// <summary>The cell node of a column, if it exists.</summary>
    internal Node? CellAt(int column) => (column < _table.ColumnLayout.Frozen ? _frozen : _scrolling).CellAt(column);

    /// <summary>The widest content seen in a column's cell here, for fitting.</summary>
    internal float NaturalWidthOf(int column) => CellAt(column) is TableCell cell ? cell.Natural : 0;

    /// <summary>The columns' widths changed: lay the cells out again.</summary>
    internal void InvalidateColumns()
    {
        _frozen.InvalidateStrip();
        _scrolling.InvalidateStrip();
        InvalidateLayout();
    }

    /// <summary>
    /// The shown columns changed. Among them, <paramref name="cells"/> tells where each old column's cell stays (-1: it
    /// goes, and is made again if the column is still there), <paramref name="moved"/> where each old column is now.
    /// </summary>
    internal virtual void RemapColumns(int[] cells, int[] moved)
    {
        _frozen.RemapColumns(cells);
        _scrolling.RemapColumns(cells);
        InvalidateLayout();
    }

    /// <summary>Paints the line's cells again: how they are drawn changed.</summary>
    internal void InvalidatePaintOfCells()
    {
        InvalidateOwnPaint();
        _frozen.InvalidatePaintOfCells();
        _scrolling.InvalidatePaintOfCells();
    }

    /// <summary>How far a column's cell is drawn from its place, along the line (a header that is being moved).</summary>
    internal virtual float ShiftOf(int column) => 0;

    /// <summary>The column whose cell is painted over the others, or -1.</summary>
    internal virtual int RaisedColumn => -1;

    internal void RefreshCells()
    {
        _frozen.RefreshCells();
        _scrolling.RefreshCells();
        InvalidateLayout();
    }

    public virtual void OnCrossWindow(float offset, float viewport)
    {
        if (viewport != _viewport)
        {
            _viewport = viewport;
            _offset = offset;
            InvalidateLayout();
            return;
        }

        if (offset == _offset)
            return;
        _offset = offset;
        if (_scrolling.NeedsWindow(offset, viewport))
            _scrolling.InvalidateStrip(); // It lays out alone, as a relayout boundary, then moves below.
        _clip.Reposition(offset);
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        TableColumnLayout layout = _table.ColumnLayout;
        if (layout.Version != _version)
        {
            _version = layout.Version;
            _frozen.InvalidateStrip();
            _scrolling.InvalidateStrip();
        }

        float width = constraints.MaxWidth;
        _viewport = width;
        _offset = _table.CrossOffset;
        int frozen = layout.Frozen;
        float frozenWidth = layout.FrozenWidth;
        float clipWidth = MathF.Max(0, width - frozenWidth);
        bool fixedHeight = constraints.HasBoundedHeight && constraints.MinHeight == constraints.MaxHeight;
        float minHeight = constraints.MinHeight;
        float maxHeight = constraints.MaxHeight;

        float line = LineBelowCells;
        minHeight = MathF.Max(0, minHeight - line);
        maxHeight = MathF.Max(0, maxHeight - line);
        _frozen.SetRange(0, frozen);
        _scrolling.SetRange(frozen, layout.Count);
        Size frozenSize = _frozen.Measure(pass, new Constraints(frozenWidth, frozenWidth, minHeight, maxHeight));
        _clip.Prepare(_offset, pass.RightToLeft);
        Size clipSize = _clip.Measure(pass, new Constraints(clipWidth, clipWidth, minHeight, maxHeight));
        float height = line + (fixedHeight ? maxHeight : MathF.Max(minHeight, MathF.Max(frozenSize.Height, clipSize.Height)));

        bool rtl = pass.RightToLeft;
        _frozen.SetPosition(new Point(padding.Left + (rtl ? width - frozenWidth : 0), padding.Top));
        _clip.SetPosition(new Point(padding.Left + (rtl ? 0 : frozenWidth), padding.Top));
        return new Size(width, height);
    }
}

/// <summary>Clips a line's scrolling strip and moves it across.</summary>
internal sealed class LineClip : Node
{
    private readonly CellStrip _strip;
    private float _offset;
    private bool _rtl;

    public LineClip(CellStrip strip)
    {
        _strip = strip;
        ClipsContent = true;
        AddChild(strip);
    }

    public void Prepare(float offset, bool rtl)
    {
        _offset = offset;
        _rtl = rtl;
    }

    /// <summary>Moves the strip for a new offset without laying out: the strip replays, moved, and this repaints.</summary>
    public void Reposition(float offset)
    {
        _offset = offset;
        Place();
        InvalidateOwnPaint();
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float width = _strip.RangeWidth;
        Size size = _strip.Measure(pass, new Constraints(width, width, constraints.MinHeight, constraints.MaxHeight));
        Size own = new(constraints.MaxWidth, constraints.HasBoundedHeight && constraints.MinHeight == constraints.MaxHeight ? constraints.MaxHeight : size.Height);
        SetSizeForPlacement(own);
        Place();
        return own;
    }

    private Size _own;

    private void SetSizeForPlacement(Size size) => _own = size;

    private void Place()
    {
        float x = _rtl ? _own.Width - _strip.RangeWidth + _offset : -_offset;
        _strip.SetPosition(new Point(x, 0));
    }
}

/// <summary>
/// The cells of a line for a range of columns, created only for the columns in a window across (rows) or all of them
/// (the header), placed at their columns' starts relative to the range's start.
/// </summary>
internal sealed class CellStrip : Node
{
    private readonly TableLine _line;
    private readonly bool _isFrozen;
    private readonly List<int> _columns = []; // The columns of the cells, in order, matching the children.
    private int _first;
    private int _end;
    private int _builtFirst = -1;
    private int _version = -1;
    private int _builtLast = -2;

    public CellStrip(TableLine line, bool frozen)
    {
        _line = line;
        _isFrozen = frozen;
    }

    /// <summary>The width of the strip's columns.</summary>
    public float RangeWidth
    {
        get
        {
            TableColumnLayout layout = _line.Table.ColumnLayout;
            return layout.StartOf(_end) - layout.StartOf(_first);
        }
    }

    public void InvalidateStrip() => InvalidateLayout();

    public void RefreshCells()
    {
        ReadOnlySpan<Node> cells = Children;
        foreach (Node cell in cells)
            ((TableCell)cell).Refresh();
    }

    public void InvalidatePaintOfCells()
    {
        foreach (Node cell in Children)
            cell.InvalidateOwnPaint();
    }

    public void RemapColumns(int[] cells)
    {
        bool renumbered = false;
        for (int k = _columns.Count - 1; k >= 0; k--)
        {
            int to = _columns[k] < cells.Length ? cells[_columns[k]] : -1;
            if (to < 0)
            {
                Remove(k);
                continue;
            }

            renumbered |= to != _columns[k];
            _columns[k] = to;
            ((TableCell)Children[k]).Column = to;
        }

        InvalidateLayout();
        if (!renumbered)
            return;

        // In the new order: the children match _columns, which is searched.
        Node[] children = Children.ToArray();
        Array.Sort(children, static (a, b) => ((TableCell)a).ColumnUntracked.CompareTo(((TableCell)b).ColumnUntracked));
        for (int k = 0; k < children.Length; k++)
            _columns[k] = ((TableCell)children[k]).ColumnUntracked;
        ReplaceChildren(children);
    }

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        if (_line.RaisedColumn is not (>= 0 and int raised) || CellAt(raised) is not { } above)
        {
            base.PaintChildren(context);
            return;
        }

        foreach (Node cell in Children)
        {
            if (cell != above)
                cell.PaintTree(context);
        }

        above.PaintTree(context);
    }

    public void SetRange(int first, int end)
    {
        if (first != _first || end != _end)
        {
            _first = first;
            _end = end;
            InvalidateLayout();
        }
    }

    public Node? CellAt(int column)
    {
        int at = _columns.IndexOf(column);
        return at >= 0 ? Children[at] : null;
    }

    /// <summary>Whether a new scroll offset brings columns into the window that have no cells, or takes them out.</summary>
    public bool NeedsWindow(float offset, float viewport)
    {
        if (!_line.Virtualized)
            return false;
        float frozenWidth = _line.Table.ColumnLayout.FrozenWidth;
        (int first, int last) = Visible(offset - Overscan, offset + (viewport - frozenWidth) + Overscan);
        return first != _builtFirst || last != _builtLast;
    }

    private const float Overscan = TableLine.Overscan;

    /// <summary>The columns of the range that intersect a window in strip coordinates.</summary>
    private (int First, int Last) Visible(float start, float end)
    {
        if (_end <= _first)
            return (0, -1);
        if (!_line.Virtualized || _isFrozen)
            return (_first, _end - 1);
        TableColumnLayout layout = _line.Table.ColumnLayout;
        float origin = layout.StartOf(_first);
        int first = Math.Max(_first, layout.ColumnAt(origin + MathF.Max(0, start)));
        int last = Math.Min(_end - 1, layout.ColumnAt(origin + MathF.Max(0, end - 0.5f))); // Not a column that only touches the end.
        return (first, last);
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        TableColumnLayout layout = _line.Table.ColumnLayout;

        // The columns now: they may have changed since the line was laid out.
        _first = _isFrozen ? 0 : layout.Frozen;
        _end = _isFrozen ? layout.Frozen : layout.Count;

        // The window comes from the table's scroll position now: the strip may be laid out on its own, as a relayout
        // boundary, after the list told its line about a new position.
        float offset = _line.Table.CrossOffset;
        float viewport = MathF.Max(0, _line.Viewport - layout.FrozenWidth);
        (int first, int last) = Visible(offset - Overscan, offset + viewport + Overscan);
        _builtFirst = first;
        _builtLast = last;

        // Cells outside the window go, except one holding focus; then the missing ones are created in order.
        Node? focused = Host?.FocusedNode;
        for (int k = _columns.Count - 1; k >= 0; k--)
        {
            int column = _columns[k];
            bool inRange = column >= _first && column < _end;
            if ((column >= first && column <= last) || (inRange && focused is not null && Children[k].IsAncestorOrSelf(focused)))
                continue;
            Remove(k);
        }

        for (int column = first; column <= last; column++)
        {
            int at = _columns.BinarySearch(column);
            if (at >= 0)
                continue;
            Node cell = _line.CreateCellNode(column);
            _columns.Insert(~at, column);
            InsertChild(~at, cell);
        }

        // After a change of the columns every cell measures again (an Auto or fitted column reads its natural width).
        ReadOnlySpan<Node> cells = Children;
        if (layout.Version != _version)
        {
            _version = layout.Version;
            foreach (Node cell in cells)
                ((TableCell)cell).Refresh();
        }

        // Measure and place: x from the range's start, mirrored; vertically centred in a line of free height.
        float width = constraints.MaxWidth;
        bool fixedHeight = constraints.HasBoundedHeight && constraints.MinHeight == constraints.MaxHeight;
        float height = fixedHeight ? constraints.MaxHeight : constraints.MinHeight;
        float origin = layout.StartOf(_first);
        ReadOnlySpan<Node> children = Children;
        for (int k = 0; k < _columns.Count; k++)
        {
            int column = _columns[k];
            float w = layout.WidthOf(column);
            Size size = children[k].Measure(pass, new Constraints(w, w, fixedHeight ? height : 0, fixedHeight ? height : float.PositiveInfinity));
            if (!fixedHeight)
                height = MathF.Max(height, size.Height);
        }

        bool rtl = pass.RightToLeft;
        for (int k = 0; k < _columns.Count; k++)
        {
            int column = _columns[k];
            float w = layout.WidthOf(column);
            float x = layout.StartOf(column) - origin + _line.ShiftOf(column);
            Node child = children[k];
            float y = fixedHeight ? 0 : (height - child.Size.Height) / 2;
            child.SetPosition(new Point(rtl ? width - x - w : x, y));
        }

        return new Size(width, height);
    }

    private void Remove(int position)
    {
        Node cell = Children[position];
        _columns.RemoveAt(position);
        RemoveChildAt(position);
        if (cell is TableCell { CellScope: { } scope })
            scope.Dispose();
    }

}

/// <summary>A cell: padding, alignment and clipping around content created in a scope of its own.</summary>
internal partial class TableCell : Node
{
    private readonly TableViewNode _table;
    private int _column;
    private readonly Node _content;

    public TableCell(TableViewNode table, Scope? owner, int column, Func<Node> create)
    {
        _table = table;
        _column = column;
        var scope = new Scope(owner ?? table.Host?.RootScope, table);
        CellScope = scope;
        Node content;
        Scope.Activation activation = scope.Enter();
        try
        {
            content = create();
        }
        finally
        {
            Scope.Exit(activation);
        }

        if (content.IsFragment)
        {
            var wrapper = new StackLayout();
            wrapper.Add(content);
            content = wrapper;
        }

        _content = content;
        AddChild(content);
    }

    public Scope? CellScope { get; }

    /// <summary>Has the cell measure its content again at the next layout.</summary>
    internal void Refresh() => InvalidateLayout();

    /// <summary>The column's index among the shown ones; tracked.</summary>
    public int Column
    {
        get => Get(ref _column);
        set => Set(ref _column, value);
    }

    internal int ColumnUntracked => _column;

    /// <summary>The width the content wants with its padding, as of the last layout.</summary>
    public float Natural { get; private set; }

    /// <summary>Whether the cell draws the focus visual.</summary>
    internal bool ShowsFocus { get; private set; }

    /// <summary>
    /// Marks the cell as the one the keyboard is on. The table has the focus; what is attached to the cell, such as a
    /// tooltip, takes the cell to have it.
    /// </summary>
    internal void SetFocused(bool focused)
    {
        if (focused == ShowsFocus)
            return;
        ShowsFocus = focused;
        InvalidateOwnPaint();
        Tell(this, focused);
    }

    internal static void Tell(Node node, bool focused)
    {
        if (node.InteractionState is not { } interaction)
            return;
        interaction.IsFocusVisible = focused;
        interaction.OnStateChanged(node, interaction.FocusVisible);
    }

    private protected TableViewNode Table => _table;

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        const float pad = TableViewNode.CellPadding;
        float width = constraints.MaxWidth;
        float inner = MathF.Max(0, width - (2 * pad) - ExtraEnd);
        bool auto = _table.ColumnLayout.IsAuto(_column);
        Align alignment = _table.AlignmentOf(_column);
        bool fixedHeight = constraints.HasBoundedHeight && constraints.MinHeight == constraints.MaxHeight;
        float maxHeight = constraints.HasBoundedHeight ? constraints.MaxHeight : float.PositiveInfinity;
        Size size = _content.IsVisible
            ? _content.Measure(pass, new Constraints(alignment == Align.Stretch && !auto ? inner : 0, auto ? float.PositiveInfinity : inner, 0, maxHeight))
            : default;
        Natural = size.Width + (2 * pad) + ExtraEnd;
        _table.ReportNatural(_column, Natural);

        float height = fixedHeight ? constraints.MaxHeight : MathF.Max(constraints.MinHeight, size.Height);
        float x = alignment switch
        {
            Align.Center => (inner - size.Width) / 2,
            Align.End or Align.LastBaseline => inner - size.Width,
            _ => 0,
        };
        x = MathF.Max(0, x) + pad;
        if (pass.RightToLeft)
            x = width - x - size.Width;

        // Clipped only when the content does not fit: a clip per cell would cost a clip entry per cell in every frame.
        ClipsContent = size.Width > inner + 0.01f || size.Height > height + 0.01f;
        _content.SetPosition(new Point(x, (height + LineBelow - size.Height) / 2));
        return new Size(width, height);
    }

    /// <summary>Space kept free at the end for something the cell draws there itself (the header's sort indicator).</summary>
    private protected virtual float ExtraEnd => 0;

    /// <summary>The height of the line below the cell that it is centred with (<see cref="TableLine.LineBelowCells"/>).</summary>
    private protected virtual float LineBelow => 0;

    /// <summary>Whether the cell draws the vertical grid line at its end edge (body cells; WinUI's header never shows its <c>PART_GridLine</c>).</summary>
    private protected virtual bool DrawsGridLine => true;

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Theme theme = Host!.PaintEnvironment.Theme;

        // WinUI's default GridLinesVisibility is All: each body cell has a 1 px trailing border (TableViewRow's
        // RefreshGridLines, s_verticalThickness 0,0,1,0), left out on the last column when it meets the table's edge.
        TableColumnLayout layout = _table.ColumnLayout;
        if (DrawsGridLine && _table.Lines is TableViewGridLines.All or TableViewGridLines.Vertical
            && (_column < layout.Count - 1 || layout.Total < _table.Size.Width - 2.5f))
            _table.Look.PaintColumnLine(context, theme, new Rect(IsRightToLeft ? 0 : Size.Width - 1, 0, 1, Size.Height));

        if (ShowsFocus)
            _table.Look.PaintCurrentCell(context, theme, Size);
    }
}

/// <summary>A data row of a table.</summary>
internal sealed class TableRowNode : TableLine, ISlottedAnimator
{
    private readonly object _row;
    private bool _selected;
    private bool _hasSelectionState;
    private Track _selectionFade;
    private int _clockSlot = -1;
    private AnimationClock? _clock;
    private int _focusColumn = -1;
    private float _clipHeight = float.PositiveInfinity;
    private bool _suppressBottomLine;
    private bool _alternate;
    private bool _viewportClipped;
    private bool _viewportHidden;

    public TableRowNode(TableViewNode table, object row)
        : base(table)
    {
        _row = row;
        Interaction.Tracker = new RowPress(this);
        Interaction.Semantics = new TableViewRowSemantics(this);
        this.Style(() => table.RowStyleOf(row));
        Binding<bool>.Start(this, () => table.IsRowSelected(row), static (n, v) => ((TableRowNode)n).SetSelected(v));
        Binding<int>.Start(this, () => table.FocusedColumnOf(row), static (n, v) => ((TableRowNode)n).SetFocusColumn(v));
        table.AttachDrag(row, this);
        table.ConfigureRow(row, this);
    }

    internal object Item => _row;

    internal bool IsSelected => _selected;

    internal float SelectionIndicatorOpacity => _selectionFade.Value.X;

    internal bool SuppressesBottomGridLine => _suppressBottomLine;

    internal override bool Virtualized => true;

    int ISlottedAnimator.ClockSlot
    {
        get => _clockSlot;
        set => _clockSlot = value;
    }

    internal override Node CreateCellNode(int column)
    {
        var cell = new TableCell(_table, OwnerScope, column, () => _table.CreateCell(_row, column));
        if (column == _focusColumn)
            cell.SetFocused(true);
        if (cell.CellScope is { } scope)
        {
            Scope.Activation activation = scope.Enter();
            try
            {
                _table.ConfigureCell(_row, column, cell);
            }
            finally
            {
                Scope.Exit(activation);
            }
        }

        return cell;
    }

    private void SetSelected(bool selected)
    {
        if (!_hasSelectionState)
        {
            _hasSelectionState = true;
            _selected = selected;
            _selectionFade.Value = selected ? Vector4.One : Vector4.Zero;
            return;
        }

        if (selected == _selected)
            return;
        _selected = selected;
        if (selected && Host is { IsShowing: true } host && !host.Clock.ReducesMotion)
        {
            _selectionFade.StartTween(_selectionFade.Value, Vector4.One, _table.Look.SelectionMotion);
            _clock = host.Clock;
            host.Clock.Add(this);
        }
        else
        {
            _clock?.Remove(this);
            _clock = null;
            _selectionFade.Stop();
            _selectionFade.Value = selected ? Vector4.One : Vector4.Zero;
        }

        InvalidateOwnPaint();
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool running = _selectionFade.Advance(now, reduceMotion);
        InvalidateOwnPaint();
        if (!running)
            _clock = null;
        return running;
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        _clock?.Remove(this);
        _clock = null;
        _selectionFade.Stop();
        _selectionFade.Value = _selected ? Vector4.One : Vector4.Zero;
        base.OnUnmount();
    }

    internal override void RemapColumns(int[] cells, int[] moved)
    {
        Mark(_focusColumn, false);
        base.RemapColumns(cells, moved);
        _focusColumn = _table.FocusedColumnOf(_row);
        Mark(_focusColumn, true);
    }

    /// <summary>Whether the row is every other one, which an alternate fill sets apart.</summary>
    internal void SetAlternate(bool alternate)
    {
        if (alternate == _alternate)
            return;
        _alternate = alternate;
        InvalidateOwnPaint();
    }

    private void SetFocusColumn(int column)
    {
        if (column == _focusColumn)
            return;
        Mark(_focusColumn, false);
        if (column < 0 != _focusColumn < 0)
            TableCell.Tell(this, column >= 0);
        _focusColumn = column;
        Mark(column, true);
    }

    private void Mark(int column, bool focused)
    {
        if (column >= 0 && CellAt(column) is TableCell cell)
            cell.SetFocused(focused);
    }

    internal void UpdateViewportClip(float clipViewportHeight, float bottomEdge)
    {
        float clip = !float.IsFinite(clipViewportHeight) || Position.Y + Size.Height <= clipViewportHeight + 0.001f
            ? float.PositiveInfinity
            : MathF.Max(0, clipViewportHeight - Position.Y);
        bool suppress = float.IsFinite(bottomEdge) && _table.IsLastRow(_row) && Position.Y + Size.Height >= bottomEdge - 0.5f;
        if (clip == _clipHeight && suppress == _suppressBottomLine)
            return;
        _clipHeight = clip;
        _suppressBottomLine = suppress;
        InvalidateOwnPaint();
    }

    /// <inheritdoc/>
    protected internal override Node? HitTestChildren(float lx, float ly) =>
        float.IsPositiveInfinity(_clipHeight)
            ? base.HitTestChildren(lx, ly)
            : (_clipHeight > 0 && ly >= 0 && ly < _clipHeight ? base.HitTestChildren(lx, ly) : null);

    /// <inheritdoc/>
    protected internal override bool HitsContent(float x, float y) =>
        y < _clipHeight;

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        _viewportClipped = false;
        _viewportHidden = false;
        if (_clipHeight <= 0)
        {
            _viewportHidden = true;
            return;
        }

        if (_clipHeight < Size.Height)
        {
            if (!context.PushClip(new Rect(0, 0, Size.Width, _clipHeight), default))
            {
                _viewportHidden = true;
                return;
            }

            _viewportClipped = true;
        }

        // The line under the row is left out on the last row where it meets the table's bottom edge (TableView's
        // SetTerminalGridLineSuppression).
        bool enabled = IsEffectivelyEnabled;
        _table.Look.PaintRow(context, Host!.PaintEnvironment.Theme, new TableViewRowPaint
        {
            Size = Size,
            IsSelected = _selected,
            SelectionProgress = _selectionFade.Value.X,
            IsHovered = enabled && InteractionState is { IsHovered: true },
            IsPressed = enabled && InteractionState is { IsPressed: true },
            IsEnabled = enabled,
            AlternateFill = _alternate ? _table.AlternateFill : null,
            HasGridLine = !_suppressBottomLine && _table.Lines is TableViewGridLines.All or TableViewGridLines.Horizontal,
        });
    }

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        if (_viewportHidden)
        {
            _viewportHidden = false;
            return;
        }

        try
        {
            base.PaintChildren(context);
        }
        finally
        {
            if (_viewportClipped)
            {
                _viewportClipped = false;
                context.PopClip();
            }
        }
    }

    /// <summary>Selects on release, as WinUI's list items do, with the press's modifiers and click count.</summary>
    private sealed class RowPress(TableRowNode row) : IItemPress
    {
        private KeyModifiers _modifiers;
        private int _clicks;
        private float _x;

        public void PointerPressed(Point position)
        {
        }

        public void PointerPressed(in PointerEvent pointerEvent)
        {
            _modifiers = pointerEvent.Modifiers;
            _clicks = pointerEvent.ClickCount;
            _x = PointerTracking.ToLocal(row, pointerEvent.Position).X;
        }

        public void PointerMoved(Point position)
        {
        }

        public bool PointerReleased(Point position)
        {
            Point local = PointerTracking.ToLocal(row, position);
            if (local.X < 0 || local.Y < 0 || local.X >= row.Size.Width || local.Y >= MathF.Min(row.Size.Height, row._clipHeight))
                return false;
            row.Table.OnRowPressed(row._row, row.ColumnAt(_x), _modifiers, _clicks);
            return false;
        }

        public void PointerCancelled()
        {
        }
    }

    /// <summary>The column under a point at local x.</summary>
    internal int ColumnAt(float x)
    {
        TableColumnLayout layout = _table.ColumnLayout;
        float start = IsRightToLeft ? Size.Width - x : x;
        if (start < layout.FrozenWidth)
            return layout.ColumnAt(start);
        return layout.ColumnAt(start + _table.CrossOffset);
    }
}

/// <summary>
/// The header row of a table. Its resize grips are its own children, after the cells, so that each lies over its
/// column's end edge above the cell; it lays them out again whenever the table scrolls across.
/// </summary>
internal sealed partial class TableHeaderRow : TableLine, ISlottedAnimator
{
    // Source: ListViewBase's drag timing, which TableView_ColumnReorder.cpp uses: 200 ms, cubic-bezier(0.1, 0.9, 0.2, 1).
    private static readonly Motion MakeRoom = Motion.Milliseconds(200, Easing.CubicBezier(0.1f, 0.9f, 0.2f, 1f));

    /// <summary>The line under the header, which WinUI's <c>PART_HeaderGridLine</c> draws over its cells.</summary>
    internal const float LineHeight = 1;

    private ResizeGrip?[] _grips = [];

    // A header being moved: its column, where its press was along the row, the place it would take, and how far each of the
    // others has slid to make room.
    private int _movedColumn = -1;
    private int _movedTo;
    private float _movedFrom;
    private float _movedBy;
    private Track[] _slides = [];
    private int _clockSlot = -1;
    private AnimationClock? _clock;

    public TableHeaderRow(TableViewNode table)
        : base(table) => UpdateGrips([]);

    int ISlottedAnimator.ClockSlot
    {
        get => _clockSlot;
        set => _clockSlot = value;
    }

    /// <summary>Has a grip for each column that can be resized, keeping those of the columns that stay.</summary>
    private void UpdateGrips(int[] moved)
    {
        int count = Reactive.Untracked(() => _table.ShownCount);
        var grips = new ResizeGrip?[count];
        for (int k = 0; k < _grips.Length; k++)
        {
            if (_grips[k] is not { } grip)
                continue;
            if (k < moved.Length && moved[k] is >= 0 and int to && _table.IsResizable(to))
            {
                grip.Column = to;
                grips[to] = grip;
            }
            else
            {
                RemoveChildAt(IndexOfChild(grip));
            }
        }

        for (int column = 0; column < count; column++)
        {
            if (grips[column] is not null || !_table.IsResizable(column))
                continue;
            grips[column] = new ResizeGrip(_table, column);
            AddChild(grips[column]!);
        }

        _grips = grips;
    }

    internal override void RemapColumns(int[] cells, int[] moved)
    {
        CancelMove();
        base.RemapColumns(cells, moved);
        UpdateGrips(moved);
    }

    // ---- Moving a column by its header ----

    /// <summary>Whether a header is being dragged to another place.</summary>
    internal bool IsMoving => _movedColumn >= 0;

    internal override int RaisedColumn => _movedColumn;

    internal override float ShiftOf(int column) =>
        _movedColumn < 0 ? 0 : column == _movedColumn ? _movedBy : _slides[column].Value.X;

    /// <summary>A point's distance from the row's start edge.</summary>
    private float Along(Point window)
    {
        float x = PointerTracking.ToLocal(this, window).X;
        return IsRightToLeft ? Size.Width - x : x;
    }

    internal void BeginMove(int column, Point pressed)
    {
        CancelMove();
        _movedColumn = column;
        _movedTo = column;
        _movedFrom = Along(pressed);
        _movedBy = 0;
        _slides = new Track[_grips.Length];
        InvalidateColumns();
    }

    /// <summary>
    /// Carries the header with the pointer, within the columns it may move among, and has the headers it passes make
    /// room (<c>TableView::ColumnReorderSlotAt</c>: one before it is passed at its far edge, one after it at its near one).
    /// </summary>
    internal void ContinueMove(Point window)
    {
        TableColumnLayout layout = _table.ColumnLayout;
        int first = _movedColumn < layout.FrozenRequest ? 0 : layout.FrozenRequest;
        int end = _movedColumn < layout.FrozenRequest ? layout.FrozenRequest : layout.Count;
        float along = Along(window);
        float pointer = along + (_movedColumn < layout.Frozen ? 0 : _table.CrossOffset);
        int to = first;
        for (int column = first; column < end; column++)
        {
            if (column < _movedColumn ? pointer >= layout.StartOf(column + 1) : column > _movedColumn && pointer > layout.StartOf(column))
                to++;
        }

        _movedBy = Math.Clamp(along - _movedFrom, layout.StartOf(first) - layout.StartOf(_movedColumn), layout.StartOf(end) - layout.StartOf(_movedColumn + 1));
        if (to != _movedTo)
        {
            _movedTo = to;
            float width = layout.WidthOf(_movedColumn);
            for (int column = first; column < end; column++)
            {
                float wanted = column > _movedColumn && column <= to ? -width : column < _movedColumn && column >= to ? width : 0;
                ref Track slide = ref _slides[column];
                if ((slide.IsActive ? slide.Target.X : slide.Value.X) != wanted)
                    slide.StartTween(slide.Value, new Vector4(wanted, 0, 0, 0), MakeRoom);
            }

            if (Host is { } host && _clock is null)
            {
                _clock = host.Clock;
                host.Clock.Add(this);
            }
        }

        InvalidateColumns();
    }

    /// <summary>Puts the header down where it is, moving its column.</summary>
    internal void EndMove()
    {
        int from = _movedColumn;
        int to = _movedTo;
        if (CancelMove())
            _table.MoveShown(from, to);
    }

    /// <summary>Puts a header being moved back.</summary>
    /// <returns>Whether there was one.</returns>
    internal bool CancelMove()
    {
        if (_movedColumn < 0)
            return false;
        _movedColumn = -1;
        _clock?.Remove(this);
        _clock = null;
        InvalidateColumns();
        return true;
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        bool running = false;
        for (int i = 0; i < _slides.Length; i++)
        {
            if (_slides[i].IsActive)
                running |= _slides[i].Advance(now, reduceMotion);
        }

        InvalidateColumns();
        if (!running)
            _clock = null;
        return running;
    }

    /// <inheritdoc/>
    protected override void OnUnmount()
    {
        CancelMove();
        base.OnUnmount();
    }

    internal ResizeGrip? GripOf(int column) => _grips[column];

    public override void OnCrossWindow(float offset, float viewport)
    {
        bool moved = offset != _gripOffset || viewport != _gripViewport;
        base.OnCrossWindow(offset, viewport);
        if (!moved)
            return;
        _gripOffset = offset;
        _gripViewport = viewport;
        CancelMove(); // Source: TableView_ColumnReorder.cpp: any header scroll during the drag cancels it.
        InvalidateLayout(); // The grips move with the columns.
    }

    private float _gripOffset = float.NaN;
    private float _gripViewport = float.NaN;

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size size = base.MeasureContent(pass, constraints, padding);
        TableColumnLayout layout = _table.ColumnLayout;
        float offset = _table.CrossOffset;
        float frozen = layout.FrozenWidth;
        bool rtl = pass.RightToLeft;
        const float width = ResizeGrip.Width;
        for (int column = 0; column < _grips.Length; column++)
        {
            if (_grips[column] is not { } grip)
                continue;
            float end = layout.StartOf(column + 1) - (column < layout.Frozen ? 0 : offset);
            // WinUI right-aligns the gripper inside the header cell (gripperVisual.HorizontalAlignment Right).
            bool shown = _movedColumn < 0 && (column < layout.Frozen || (end > frozen + width && end < size.Width + 0.5f));
            float x = shown ? end - width : -10_000;
            grip.Measure(pass, Constraints.Tight(new Size(width, size.Height)));
            grip.SetPosition(new Point(padding.Left + (rtl ? size.Width - x - width : x), padding.Top));
        }

        return size;
    }

    internal override bool Virtualized => false;

    internal override float LineBelowCells => LineHeight;

    internal override Node CreateCellNode(int column) => new TableHeaderCell(_table, OwnerScope, column);

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context) => _table.Look.PaintHeader(context, Host!.PaintEnvironment.Theme, Size);
}

/// <summary>
/// A header cell: the column's header text, the sort indicator at its end and, with several sort columns, the
/// column's place in the sort; a click sorts. Its resize grip lies over its end edge.
/// </summary>
internal sealed class TableHeaderCell : TableCell
{
    /// <summary>The sort indicator's size: WinUI's <c>SortIndicatorSize</c> and <c>SortIndicatorGlyphSize</c>, 16.</summary>
    internal const float GlyphSize = 16;

    /// <summary>The space before the sort indicator: <c>PART_SortIndicatorHost</c>'s padding 4,0,0,0.</summary>
    internal const float GlyphGap = 4;

    private readonly IconNode _glyph;
    private readonly TextNode _priority;
    private int _state = -1;

    public TableHeaderCell(TableViewNode table, Scope? owner, int column)
        : base(table, owner, column, () => table.CreateHeader(column))
    {
        _glyph = UI.Icon(Glyphs.SortAscending);
        _glyph.Width(GlyphSize).Height(GlyphSize).Color(TableViewStyles.HeaderGlyph);
        _glyph.IsVisible = false;
        _priority = UI.Text("");
        _priority.TextStyle(ThemeTextStyles.Small).Color(TableViewStyles.HeaderGlyph);
        _priority.IsVisible = false;
        AddChild(_glyph);
        AddChild(_priority);
        ClipsContent = false;

        // Under the cell's scope, which ends with the cell when its column goes.
        Scope.Activation activation = CellScope!.Enter();
        try
        {
            this.Style(() => table.Look.Header(table.IsSortable(Column)));
            Interaction.Semantics = new TableViewColumnHeaderSemantics(table, this);
            // A secondary click or a long press asks for the column's menu (the keys are the table's: OnKey).
            this.OnContextRequested(e =>
            {
                if (e.Source != ContextRequestSource.Keyboard && table.OnHeaderMenu(ColumnUntracked, this, byKeyboard: false))
                    e.Handled = true;
            });
            var press = new HeaderPress(this);
            Binding<bool>.Start(this, () => table.IsSortable(Column) || table.CanMove(Column), (n, v) => ((TableHeaderCell)n).Interaction.Tracker = v ? press : null);
            Binding<int>.Start(this, () => Encode(table.SortStateOf(Column)), static (n, v) => ((TableHeaderCell)n).SetSortState(v));
            Binding<bool>.Start(this, () => table.FocusedHeaderColumn == Column, static (n, v) => ((TableHeaderCell)n).SetFocused(v));
            table.ConfigureHeader(column, this);
        }
        finally
        {
            Scope.Exit(activation);
        }
    }

    private static int Encode((int Position, bool Descending, int Count) s) =>
        s.Position < 0 ? -1 : (s.Position << 2) | (s.Descending ? 2 : 0) | (s.Count > 1 ? 1 : 0);

    /// <summary>The sort state shown: -1 unsorted, else position × 4 + 2 if descending + 1 if several columns sort.</summary>
    internal int SortState => _state;

    private void SetSortState(int state)
    {
        if (state == _state)
            return;
        _state = state;
        _glyph.IsVisible = state >= 0;
        if (state >= 0)
            _glyph.IconPath = (state & 2) != 0 ? Glyphs.SortDescending : Glyphs.SortAscending;
        bool several = state >= 0 && (state & 1) != 0;
        _priority.IsVisible = several;
        if (several)
            _priority.Content = ((state >> 2) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        InvalidateLayout();
    }

    private protected override bool DrawsGridLine => false;

    private protected override float LineBelow => TableHeaderRow.LineHeight;

    private protected override float ExtraEnd =>
        _state < 0 ? 0 : GlyphGap + GlyphSize + (_priority.IsVisible ? _priority.Size.Width + 2 : 0);

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        // WinUI's TableViewHeaderLeftCornerRadius / Middle / Right (ControlCornerRadius, 4): round the top-start corner
        // of the first column and the top-end corner of the last column when the columns reach the table's end edge.
        float r = Host is not null ? ThemeAt().Get(ThemeMetrics.CornerRadius) : 4f; // Source: TableView_themeresources.xaml, TableViewHeaderLeftCornerRadius (ControlCornerRadius, 4).
        TableColumnLayout layout = Table.ColumnLayout;
        bool isFirst = ColumnUntracked == 0;
        bool isLastFull = ColumnUntracked == layout.Count - 1 && Table.HeaderReachesEndEdge;
        float topLeft = pass.RightToLeft ? (isLastFull ? r : 0) : (isFirst ? r : 0);
        float topRight = pass.RightToLeft ? (isFirst ? r : 0) : (isLastFull ? r : 0);
        var radii = new CornerRadii(topLeft, topRight, 0, 0);
        if (CornerRadii != radii)
            CornerRadii = radii;

        // The text first (it is the base class's content). WinUI's PART_SortIndicatorHost is end-aligned inside the
        // header's padding, centred vertically; the sort priority (Fuju's multi-column sort) goes just before it.
        Size priority = _priority.IsVisible ? _priority.Measure(pass, Constraints.Loose(new Size(float.PositiveInfinity, constraints.MaxHeight))) : default;
        Size own = base.MeasureContent(pass, constraints, padding);
        bool rtl = pass.RightToLeft;
        float at = TableViewNode.CellPadding + GlyphSize; // From the end edge to the indicator's start.
        if (_glyph.IsVisible)
        {
            _glyph.Measure(pass, Constraints.Tight(new Size(GlyphSize, GlyphSize)));
            _glyph.SetPosition(new Point(rtl ? at - GlyphSize : own.Width - at, (own.Height + LineBelow - GlyphSize) / 2));
        }

        if (_priority.IsVisible)
        {
            float end = at + 2 + priority.Width; // Ours: 2 px before the indicator.
            _priority.SetPosition(new Point(rtl ? end - priority.Width : own.Width - end, (own.Height + LineBelow - priority.Height) / 2));
        }

        return own;
    }

    /// <summary>A click sorts by the column; a drag moves it, where the table lets the user do that.</summary>
    private sealed class HeaderPress(TableHeaderCell cell) : IPointerTracker
    {
        private KeyModifiers _modifiers;
        private Point _pressed;
        private float _threshold;
        private bool _moving;
        private bool _movable;

        private TableHeaderRow Row => (TableHeaderRow)cell.Table.HeaderLine;

        public bool PreventsPan(PointerType pointer) => cell.Table.CanMove(cell.ColumnUntracked);

        public void PointerPressed(Point position)
        {
        }

        public void PointerPressed(in PointerEvent pointerEvent)
        {
            _modifiers = pointerEvent.Modifiers;
            _pressed = pointerEvent.Position;
            _moving = false;
            _movable = cell.Table.CanMove(cell.ColumnUntracked);
            _threshold = pointerEvent.PointerType == PointerType.Mouse && cell.Host?.Window is IPlatformDragDrop platform
                ? platform.DragThreshold
                : TouchScroll.TouchSlop;
        }

        public void PointerMoved(Point position)
        {
            if (!_movable)
                return;
            if (!_moving)
            {
                float x = position.X - _pressed.X;
                float y = position.Y - _pressed.Y;
                if ((x * x) + (y * y) < _threshold * _threshold)
                    return;
                _moving = true;
                Row.BeginMove(cell.ColumnUntracked, _pressed);
            }

            if (Row.IsMoving)
                Row.ContinueMove(position);
        }

        public bool PointerReleased(Point position)
        {
            if (_moving)
            {
                _moving = false;
                Row.EndMove(); // Nothing, once Escape, a scroll or a change of the columns cancelled the move.
                return true;
            }

            Point local = PointerTracking.ToLocal(cell, position);
            if (local.X >= 0 && local.Y >= 0 && local.X < cell.Size.Width && local.Y < cell.Size.Height)
                cell.Table.OnHeaderClicked(cell.ColumnUntracked, _modifiers);
            return false;
        }

        public void PointerCancelled()
        {
            if (_moving)
                Row.CancelMove();
            _moving = false;
        }
    }
}

/// <summary>
/// WinUI's <c>ResizeGripper</c> in a header cell: 8 px (<c>TableViewResizeGripperWidth</c>) at the cell's end edge, which
/// resizes the column when dragged and fits it when double-clicked (<c>TableView::AutoFitColumn</c>); its 1 px separator
/// at its end edge (<c>ResizeGripperSeparatorThickness</c> 0,0,1,0) shows only while it is pressed (the <c>Normal</c>,
/// <c>PointerOver</c> and <c>Disabled</c> states clear the brush).
/// </summary>
internal sealed class ResizeGrip : Node, IPointerTracker
{
    internal const float Width = 8;

    private readonly TableViewNode _table;
    private float _startX;
    private float _startWidth;
    private bool _dragging;
    private bool _moved;
    private float _startUserWidth;

    /// <summary>The column's index among the shown ones.</summary>
    internal int Column { get; set; }

    public ResizeGrip(TableViewNode table, int column)
    {
        _table = table;
        Column = column;
        this.Cursor(CursorShape.ResizeColumn);

        // The gripper lies over its header cell, as WinUI's lies inside it: a menu asked for here is the header's.
        this.OnContextRequested(e =>
        {
            if (Host is { } host && _table.HeaderLine.CellAt(Column) is { } header && ContextRequests.Raise(host, header, e.Source, e.Position))
                e.Handled = true;
        });
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Min;

    public bool TracksPointer => IsEffectivelyEnabled; // A disabled table does not resize.

    public bool PreventsPan(PointerType pointer) => true;

    public void PointerPressed(Point position)
    {
    }

    public void PointerPressed(in PointerEvent pointerEvent)
    {
        if (pointerEvent.ClickCount == 2)
        {
            _dragging = false;
            _table.FitShown(Column, byUser: true);
            return;
        }

        _dragging = true;
        _moved = false;
        _startUserWidth = _table.ColumnLayout.UserWidthOf(Column);
        _startX = pointerEvent.Position.X;
        _startWidth = _table.ColumnLayout.WidthOf(Column);
        InvalidateOwnPaint();
    }

    public void PointerMoved(Point position)
    {
        if (!_dragging)
            return;
        float moved = position.X - _startX;
        if (moved == 0 && !_moved)
            return; // A press without a drag leaves the declared width.
        _moved = true;
        if (IsRightToLeft)
            moved = -moved;
        _table.ResizeShown(Column, _startWidth + moved);
    }

    public bool PointerReleased(Point position)
    {
        bool was = _dragging;
        PointerMoved(position);
        _dragging = false;
        InvalidateOwnPaint();
        if (was && _moved)
            _table.OnResized(Column);
        return was;
    }

    public void PointerCancelled()
    {
        if (_dragging && _moved)
            _table.ResizeShown(Column, _startUserWidth);
        _dragging = false;
        InvalidateOwnPaint();
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (_dragging)
            _table.Look.PaintResizeLine(context, Host!.PaintEnvironment.Theme, new Rect(IsRightToLeft ? 0 : Size.Width - 1, 0, 1, Size.Height));
    }
}
