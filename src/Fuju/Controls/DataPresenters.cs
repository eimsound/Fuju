using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>Which lines a <see cref="UI.TableView{T, TKey}(Func{IEnumerable{T}}, Func{T, TKey}, TableViewColumn{T}[])"/> draws between its cells (WinUI's <c>TableViewGridLinesVisibility</c>).</summary>
public enum TableViewGridLines
{
    /// <summary>Lines under the rows and between the columns.</summary>
    All,

    /// <summary>Lines under the rows only.</summary>
    Horizontal,

    /// <summary>Lines between the columns only.</summary>
    Vertical,

    /// <summary>No lines.</summary>
    None,
}

/// <summary>How closely a table's header and rows are set (WinUI's <c>TableViewDensity</c>).</summary>
public enum TableViewDensity
{
    /// <summary>32 px rows and header.</summary>
    Standard,

    /// <summary>24 px rows and header.</summary>
    Compact,

    /// <summary>40 px rows and header.</summary>
    Comfortable,
}

/// <summary>What a <see cref="TableViewPresenter"/> draws a row from.</summary>
public readonly struct TableViewRowPaint
{
    /// <summary>The row's size, the line under it included.</summary>
    public Size Size { get; init; }

    /// <summary>Whether the row is selected.</summary>
    public bool IsSelected { get; init; }

    /// <summary>How far the selection has appeared, from 0 to 1.</summary>
    public float SelectionProgress { get; init; }

    /// <summary>Whether the pointer is over the row.</summary>
    public bool IsHovered { get; init; }

    /// <summary>Whether the row is pressed.</summary>
    public bool IsPressed { get; init; }

    /// <summary>Whether the row is enabled.</summary>
    public bool IsEnabled { get; init; }

    /// <summary>What an alternate row is filled with, or <see langword="null"/>.</summary>
    public ColorToken? AlternateFill { get; init; }

    /// <summary>Whether the line under the row shows.</summary>
    public bool HasGridLine { get; init; }
}

/// <summary>
/// How a table looks: its frame, rows, grid lines, current cell and header. The table keeps what they do: layout,
/// virtualization, selection, sorting, the keyboard and accessibility.
/// </summary>
/// <remarks>
/// A design supplies its own through <see cref="Design.Tables"/>, and an application gives one table another with
/// <c>.Presenter(…)</c>, overriding what it draws differently. This class's own look is <see cref="TableViewStyles"/>.
/// The paint methods run in every frame that repaints the part, so they must not allocate.
/// </remarks>
public class TableViewPresenter
{
    /// <summary>The style of a row, whose foreground its cells inherit.</summary>
    /// <param name="selected">Whether the row is selected.</param>
    public virtual Style Row(bool selected) => selected ? TableViewStyles.RowSelected : TableViewStyles.Row;

    /// <summary>The style of a header cell.</summary>
    /// <param name="sortable">Whether a click on it sorts.</param>
    public virtual Style Header(bool sortable) => sortable ? TableViewStyles.HeaderSortable : TableViewStyles.Header;

    /// <summary>The style of the header of a group of rows.</summary>
    public virtual Style GroupHeader => TableViewStyles.GroupHeader;

    /// <summary>Paints what is behind a group's header, over its style's background: the line under it.</summary>
    /// <param name="context">Where to paint.</param>
    /// <param name="theme">The table's theme.</param>
    /// <param name="size">The header's size.</param>
    public virtual void PaintGroupHeader(PaintContext context, Theme theme, Size size) =>
        context.FillRect(new Rect(0, size.Height - 1, size.Width, 1), theme.Get(TableViewStyles.Divider));

    /// <summary>How a row's selection appears.</summary>
    public virtual Motion SelectionMotion => Motion.Milliseconds(83); // Source: TableView.xaml, Selected visual state storyboard (83 ms linear).

    /// <summary>Paints the table's frame, behind its parts, which leave it 1 px at each edge.</summary>
    /// <param name="context">Where to paint.</param>
    /// <param name="theme">The table's theme.</param>
    /// <param name="size">The table's size.</param>
    public virtual void PaintFrame(PaintContext context, Theme theme, Size size) =>
        // WinUI's TabularSurfaceOuterBorderBrush at 1 px, rounded ControlCornerRadius.
        context.FillQuad(new Rect(0, 0, size.Width, size.Height), default, theme.Get(TableViewStyles.Divider), new Edges(1, 1, 1, 1),
            new CornerRadii(theme.Get(ThemeMetrics.CornerRadius)));

    /// <summary>Paints what is behind the header's cells, which leave free the 1 px at the bottom that the line under the header takes.</summary>
    /// <param name="context">Where to paint.</param>
    /// <param name="theme">The table's theme.</param>
    /// <param name="size">The header row's size.</param>
    public virtual void PaintHeader(PaintContext context, Theme theme, Size size) =>
        context.FillRect(new Rect(0, size.Height - 1, size.Width, 1), theme.Get(TableViewStyles.Divider));

    /// <summary>Paints what is behind a row's cells: its fill, its selection and the line under it.</summary>
    /// <param name="context">Where to paint.</param>
    /// <param name="theme">The table's theme.</param>
    /// <param name="row">The row's size and state.</param>
    public virtual void PaintRow(PaintContext context, Theme theme, in TableViewRowPaint row)
    {
        Size size = row.Size;
        if (row.AlternateFill is { } alternate)
            context.FillRect(new Rect(0, 0, size.Width, size.Height), theme.Get(alternate));

        // The grid line under the row (BorderThickness 0,0,0,1, TabularSurfaceGridLineBrush).
        if (row.HasGridLine)
            context.FillRect(new Rect(0, size.Height - 1, size.Width, 1), theme.Get(TableViewStyles.Divider));

        // WinUI's TableViewRow: a backplate (PART_RootBorder) inset by TableViewSelectionIndicatorMargin (3,2,3,2) inside
        // the row above its grid line, rounded ControlCornerRadius, with the selection indicator as a 1 px outline of
        // the same shape (PART_SelectionIndicator).
        StateTokens fill = row.IsSelected ? TableViewStyles.RowBackgroundSelected : TableViewStyles.RowBackground;
        StateTokens outline = row.IsSelected ? TableViewStyles.SelectionOutline : TableViewStyles.RowOutline;
        var plate = new Rect(3, 2, MathF.Max(0, size.Width - 6), MathF.Max(0, size.Height - 1 - 4));
        Color stroke = theme.Get(Pick(outline, row));
        if (row.IsSelected)
            stroke = stroke.Faded(row.SelectionProgress);
        context.FillQuad(plate, theme.Get(Pick(fill, row)), stroke, stroke.A == 0 ? default : new Edges(1, 1, 1, 1), new CornerRadii(theme.Get(ThemeMetrics.CornerRadius)));
    }

    /// <summary>Paints the line between a cell and the next.</summary>
    /// <param name="context">Where to paint.</param>
    /// <param name="theme">The table's theme.</param>
    /// <param name="line">The line's place in the cell, 1 px wide.</param>
    public virtual void PaintColumnLine(PaintContext context, Theme theme, Rect line) =>
        context.FillRect(line, theme.Get(TableViewStyles.Divider));

    /// <summary>Paints the mark of the cell or header the keyboard is on.</summary>
    /// <param name="context">Where to paint.</param>
    /// <param name="theme">The table's theme.</param>
    /// <param name="size">The cell's size.</param>
    public virtual void PaintCurrentCell(PaintContext context, Theme theme, Size size)
    {
        // The system focus visual at the cell's bounds (TableViewFocusVisualMargin 0): 2 px of the outer colour around
        // 1 px of the inner one, rounded 4 px.
        Color outer = theme.Get(ThemeColors.FocusOuter);
        Color inner = theme.Get(ThemeColors.FocusInner);
        context.FillQuad(new Rect(0, 0, size.Width, size.Height), default, outer, new Edges(2, 2, 2, 2), new CornerRadii(4));
        context.FillQuad(new Rect(2, 2, MathF.Max(0, size.Width - 4), MathF.Max(0, size.Height - 4)), default, inner, new Edges(1, 1, 1, 1), new CornerRadii(2));
    }

    /// <summary>Paints the line at a column's end edge while the user resizes it.</summary>
    /// <param name="context">Where to paint.</param>
    /// <param name="theme">The table's theme.</param>
    /// <param name="line">The line's place, 1 px wide.</param>
    public virtual void PaintResizeLine(PaintContext context, Theme theme, Rect line) =>
        context.FillRect(line, theme.Get(TableViewStyles.ResizeLine));

    private static ColorToken Pick(StateTokens tokens, in TableViewRowPaint row) =>
        !row.IsEnabled ? tokens.Disabled : row.IsPressed ? tokens.Pressed : row.IsHovered ? tokens.Hover : tokens.Rest;
}

/// <summary>
/// How a grid view's tiles look: the tile's surface in each state and the mark on a selected one. The grid keeps what they
/// do: layout, virtualization, selection, the keyboard and accessibility.
/// </summary>
/// <remarks>
/// A design supplies its own through <see cref="Design.Grids"/>, and an application gives one grid another with
/// <c>.Presenter(…)</c>. This class's own look is <see cref="GridViewStyles"/>.
/// </remarks>
public class GridViewPresenter
{
    /// <summary>The style of a tile.</summary>
    /// <param name="selected">Whether the tile is selected.</param>
    public virtual Style Tile(bool selected) => selected ? GridViewStyles.TileSelected : GridViewStyles.Tile;

    /// <summary>The room between a tile's edges and its content, where a selected tile has its border.</summary>
    public virtual float ContentInset => GridViewStyles.SelectionBorderThickness;

    /// <summary>The distance of <see cref="SelectionMark"/> from the tile's top and end edges.</summary>
    public virtual float SelectionMarkMargin => GridViewStyles.SelectionBadgeMargin;

    /// <summary>
    /// The mark on a selected tile, at its top end corner, made once per tile and shown while it is selected;
    /// <see langword="null"/> for none. The selection is told to assistive technology by the tile, so the mark is hidden from it.
    /// </summary>
    public virtual Node? SelectionMark() => UI.Stack(
            UI.Icon(Glyphs.Checkmark)
                .Width(GridViewStyles.CheckmarkSize)
                .Height(GridViewStyles.CheckmarkSize))
        .Width(GridViewStyles.SelectionBadgeSize)
        .Height(GridViewStyles.SelectionBadgeSize)
        .AlignItems(Align.Center)
        .Style(GridViewStyles.SelectionBadge);

    /// <summary>A group's header around the application's content, filling the header's width and height.</summary>
    /// <param name="content">The content.</param>
    public virtual Node GroupHeader(Node content) => UI.Stack(content).AlignItems(Align.Start).Style(GridViewStyles.GroupHeader);
}
