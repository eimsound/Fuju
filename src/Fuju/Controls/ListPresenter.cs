using System.Numerics;
using Fuju.Animation;
using Fuju.Controls;
using Fuju.Graphics;
using Fuju.Input;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

/// <summary>What a list view and a tree tell their rows; asked with the row's item.</summary>
internal interface IItemHost
{
    bool IsSelected(object item);

    bool IsPartiallySelected(object item) => false;

    bool ShowsFocus(object item);

    bool ShowsCheckBox { get; }
}

/// <summary>
/// A row of a list view, for the <see cref="ListPresenter"/> that draws it: its item and its state. The properties that
/// change are tracked, so a style or a binding that reads them in a function follows them.
/// </summary>
public class ListItemContext
{
    private readonly IItemHost _host;

    internal ListItemContext(IItemHost host, Node container, object item, Orientation orientation)
    {
        _host = host;
        Container = container;
        Item = item;
        Orientation = orientation;
    }

    /// <summary>
    /// The row itself, which is clicked and which the presenter's node fills. A part that shows the row's hover and pressed
    /// states follows it: <c>.InteractionStateFrom(item.Container)</c>. While the row is the current item of a list with
    /// the keyboard's focus, its <c>.FocusVisible(...)</c> state is on.
    /// </summary>
    public Node Container { get; }

    /// <summary>The item, of the type the list was made with.</summary>
    public object Item { get; }

    /// <summary>The axis the list's items flow along.</summary>
    public Orientation Orientation { get; }

    /// <summary>Whether the item is selected; tracked.</summary>
    public bool IsSelected => _host.IsSelected(Item);

    /// <summary>
    /// Whether only some of the items under it are selected, for a tree whose check boxes go with those under them
    /// (<c>.CascadeSelection(...)</c>); <see cref="IsSelected"/> is false then. Tracked.
    /// </summary>
    public bool IsPartiallySelected => _host.IsPartiallySelected(Item);

    /// <summary>Whether the item is the current one while the keyboard has the focus in the list; tracked.</summary>
    public bool ShowsFocus => _host.ShowsFocus(Item);

    /// <summary>Whether the row shows a check box: a click adds the item to the selection or removes it; tracked.</summary>
    public bool ShowsCheckBox => _host.ShowsCheckBox;
}

/// <summary>A row of a tree, for the <see cref="ListPresenter"/> that draws it.</summary>
public sealed class TreeItemContext : ListItemContext
{
    private readonly TreeViewNode _tree;

    internal TreeItemContext(TreeViewNode tree, Node container, object item, int depth)
        : base(tree, container, item, Orientation.Vertical)
    {
        _tree = tree;
        Depth = depth;
    }

    /// <summary>How deep the item is: 0 for the roots.</summary>
    public int Depth { get; }

    /// <summary>Whether the item is expanded; tracked.</summary>
    public bool IsExpanded => _tree.IsExpandedItem(Item);

    /// <summary>Whether the item can be expanded; tracked.</summary>
    public bool CanExpand => _tree.CanExpandItem(Item);

    /// <summary>Whether the item's children are loading; tracked.</summary>
    public bool IsLoading => _tree.IsLoadingItem(Item);

    /// <summary>Expands the item, or collapses it.</summary>
    public void ToggleExpanded() => _tree.Toggle(Item);
}

/// <summary>
/// How the rows of the core's lists and trees look. The list view and the tree keep what a row does (clicks, the keyboard,
/// selection, dragging, accessibility) and ask the presenter for a node to show it with. The design has one
/// (<see cref="Design.Lists"/>); a list or a tree takes its own with <c>.ItemPresenter(...)</c>.
/// </summary>
/// <remarks>
/// Changing a value is overriding a small member: <see cref="ItemMargin"/>, <see cref="ItemStyle"/>,
/// <see cref="ShowsSelectionIndicator"/>. Drawing rows another way altogether is overriding <see cref="Item"/> or
/// <see cref="TreeItem"/>, which get the row's state and the application's content and return what fills the row.
/// </remarks>
/// <example>
/// <code>
/// sealed class PillRows : ListPresenter
/// {
///     public override bool ShowsSelectionIndicator =&gt; false;
///     public override Edges ItemMargin(Orientation orientation) =&gt; new(8, 1, 8, 1);
///     public override Style ItemStyle(ListItemContext item) =&gt; item.IsSelected ? Chosen : Plain;
/// }
///
/// ListView(...).ItemPresenter(new PillRows())
/// </code>
/// </example>
public class ListPresenter
{
    /// <summary>The space between a row's edges and what fills it: 4 px at the sides and 2 px between rows by default.</summary>
    /// <param name="orientation">The axis the items flow along.</param>
    public virtual Edges ItemMargin(Orientation orientation) =>
        orientation == Orientation.Vertical ? new Edges(4, 2, 4, 2) : new Edges(2, 4, 2, 4);

    /// <summary>The style of a list row's backplate; read again when what it reads of the row changes.</summary>
    /// <param name="item">The row.</param>
    public virtual Style ItemStyle(ListItemContext item) => item.IsSelected ? ListViewStyles.ItemSelected : ListViewStyles.Item;

    /// <summary>The style of a tree row's backplate; read again when what it reads of the row changes.</summary>
    /// <param name="item">The row.</param>
    public virtual Style TreeItemStyle(TreeItemContext item) => item.IsSelected ? TreeViewStyles.ItemSelected : TreeViewStyles.Item;

    /// <summary>Whether a selected row has the short accent bar at its start edge. A row with a check box has none.</summary>
    public virtual bool ShowsSelectionIndicator => true;

    /// <summary>A list view's row.</summary>
    /// <param name="item">The row and its state.</param>
    /// <param name="content">What the application made of the item.</param>
    /// <returns>What fills the row, inside its margin.</returns>
    public virtual Node Item(ListItemContext item, Node content) => new ListBackplate(this, item, content);

    /// <summary>A tree's row.</summary>
    /// <param name="item">The row and its state.</param>
    /// <param name="content">What the application made of the item.</param>
    /// <returns>What fills the row, inside its margin. <see cref="ExpandButton"/> is the part that expands the item.</returns>
    public virtual Node TreeItem(TreeItemContext item, Node content) => new TreeBackplate(this, item, content);

    /// <summary>The chevron area of a tree's row, which expands and collapses the item when pressed; empty for an item without children.</summary>
    /// <param name="item">The row.</param>
    public virtual Node ExpandButton(TreeItemContext item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new TreeChevron(() => item.IsExpanded, () => item.CanExpand, item.ToggleExpanded);
    }

    /// <summary>The check box of a row, where <see cref="ListItemContext.ShowsCheckBox"/>: a picture of the item's selected state (a check mark, or a dash where only some of the items under it are selected), since the whole row is clicked.</summary>
    /// <param name="item">The row.</param>
    public virtual Node CheckBox(ListItemContext item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return UI.Stack(
                UI.Icon(Glyphs.Checkmark).Width(12).Height(12).Visible(() => item.IsSelected),
                UI.Icon(Glyphs.Dash).Width(12).Height(12).Visible(() => item.IsPartiallySelected))
            .AlignItems(Align.Center)
            .Width(ListBackplate.CheckBoxSize)
            .Height(ListBackplate.CheckBoxSize)
            .Style(() => item.IsSelected || item.IsPartiallySelected ? ListViewStyles.CheckBoxChecked : ListViewStyles.CheckBox)
            .InteractionStateFrom(item.Container)
            .AccessibilityHidden();
    }

    /// <summary>A group's header in a list view (<c>.GroupHeaders(...)</c>).</summary>
    /// <param name="content">What the application made of the item that is the header.</param>
    public virtual Node GroupHeader(Node content) => new ListGroupHeader(content);

    /// <summary>The row under a tree's item whose children are loading.</summary>
    /// <param name="depth">How deep the children are.</param>
    /// <param name="content">What to show: the design's loading indicator, or the application's (<c>.LoadingContent(...)</c>).</param>
    public virtual Node LoadingItem(int depth, Node content) => new TreeLoadingRow(depth, content);

    /// <summary>Draws the line where a dragged item would be inserted.</summary>
    /// <param name="context">Where to draw.</param>
    /// <param name="theme">The theme in effect.</param>
    /// <param name="line">The line's place, 2 px thick.</param>
    /// <param name="orientation">The axis the items flow along; the line lies across it.</param>
    /// <param name="rightToLeft">Whether the list is mirrored, and with it the line's start.</param>
    public virtual void PaintInsertionLine(PaintContext context, Theme theme, in Rect line, Orientation orientation, bool rightToLeft)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(theme);
        Color color = theme.Get(ListViewStyles.DropIndicator);
        context.FillQuad(line, color, default, default, default);
        bool vertical = orientation == Orientation.Vertical;
        float cap = MathF.Min(6, vertical ? line.Width : line.Height);
        Rect dot = vertical
            ? new Rect(rightToLeft ? line.Right - cap : line.X, line.Y + 1 - (cap / 2), cap, cap)
            : new Rect(line.X + 1 - (cap / 2), line.Y, cap, cap);
        context.FillQuad(dot, color, default, default, new CornerRadii(cap / 2));
    }

    /// <summary>Draws the outline of the tree's item a dragged one would be dropped into.</summary>
    /// <param name="context">Where to draw.</param>
    /// <param name="theme">The theme in effect.</param>
    /// <param name="item">The item's place, inside its margin.</param>
    public virtual void PaintDropTarget(PaintContext context, Theme theme, in Rect item)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(theme);
        context.FillQuad(item, default, theme.Get(TreeViewStyles.DropIndicator), new Edges(2, 2, 2, 2), new CornerRadii(4));
    }

    /// <summary>A node to lay out: a fragment gets a box around it.</summary>
    internal static Node Boxed(Node node)
    {
        if (!node.IsFragment)
            return node;
        var box = new StackLayout();
        box.Add(node);
        return box;
    }
}

/// <summary>What the default looks of a list's and a tree's rows share: the style, the selection indicator, the check box and the focus visual.</summary>
internal abstract class RowBackplate : Node
{
    private readonly ListPresenter _presenter;
    private readonly ListItemContext _item;
    private Node? _checkBox;
    private bool _selected;
    private bool _focused;

    protected RowBackplate(ListPresenter presenter, ListItemContext item, Node content)
    {
        _presenter = presenter;
        _item = item;
        Content = content;
        ClipsContent = true;
    }

    /// <summary>Follows the row's state, once the parts are there.</summary>
    protected void Follow()
    {
        this.InteractionStateFrom(_item.Container);
        BindStyle();
        Binding<bool>.Start(this, () => _item.IsSelected, static (n, v) => ((RowBackplate)n).SetSelected(v));
        Binding<bool>.Start(this, () => _item.ShowsFocus, static (n, v) => ((RowBackplate)n).SetFocused(v));
        Binding<bool>.Start(this, () => _item.ShowsCheckBox, static (n, v) => ((RowBackplate)n).SetShowsCheckBox(v));
    }

    protected abstract void BindStyle();

    protected ListPresenter Presenter => _presenter;

    protected Node Content { get; }

    protected Node? CheckBox => _checkBox;

    protected ListItemContext Context => _item;

    internal bool IsSelected => _selected;

    internal bool ShowsFocus => _focused;

    /// <summary>Whether the selection indicator is there to draw.</summary>
    protected bool HasIndicator => _checkBox is null && _presenter.ShowsSelectionIndicator;

    /// <summary>The selection changed; the rows that animate it do.</summary>
    protected virtual void OnSelectedChanged(bool selected)
    {
    }

    private void SetSelected(bool selected)
    {
        if (selected == _selected)
            return;
        _selected = selected;
        OnSelectedChanged(selected);
        InvalidateOwnPaint();
    }

    private void SetFocused(bool focused)
    {
        if (focused == _focused)
            return;
        _focused = focused;
        InvalidateOwnPaint();
    }

    private void SetShowsCheckBox(bool shows)
    {
        if (shows == _checkBox is not null)
            return;
        if (shows)
        {
            _checkBox = ListPresenter.Boxed(_presenter.CheckBox(_item));
            AddChild(_checkBox);
        }
        else
        {
            RemoveChildAt(IndexOfChild(_checkBox!));
            _checkBox = null;
        }

        InvalidateLayout();
    }

    /// <summary>Fluent's focus visual inside the backplate: 2 px outer, 1 px inner.</summary>
    protected void PaintFocus(PaintContext context, Theme theme)
    {
        if (_focused)
            FocusFrame.Paint(context, theme, Size);
    }
}

/// <summary>The system focus visual painted by a list's row and a table's cell, which are not focused themselves: at the bounds.</summary>
internal static class FocusFrame
{
    /// <summary>Paints it around a node: 2 px of the outer colour, rounded 4 px, around 1 px of the inner one.</summary>
    /// <param name="context">Where to paint.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="size">The node's size.</param>
    public static void Paint(PaintContext context, Theme theme, Size size)
    {
        context.FillQuad(new Rect(0, 0, size.Width, size.Height), default, theme.Get(ThemeColors.FocusOuter), new Edges(2, 2, 2, 2), new CornerRadii(4));
        context.FillQuad(new Rect(2, 2, MathF.Max(0, size.Width - 4), MathF.Max(0, size.Height - 4)), default, theme.Get(ThemeColors.FocusInner),
            new Edges(1, 1, 1, 1), new CornerRadii(2));
    }
}

/// <summary>A list row's default look: states, selection indicator or check box, focus visual and the content, inset 12 px.</summary>
internal sealed class ListBackplate : RowBackplate
{
    /// <summary>A check box's side (<c>s_multiSelectSquareSize</c>).</summary>
    public const float CheckBoxSize = 20;

    // Source: ListViewBaseItemChrome.cpp, s_multiSelectRoundedSquareInlineMargin and s_multiSelectRoundedContentOffset.
    private const float CheckBoxStart = 14;
    private const float CheckBoxOffset = 28;

    private IndicatorMotion? _motion;

    public ListBackplate(ListPresenter presenter, ListItemContext item, Node content)
        : base(presenter, item, content)
    {
        AddChild(content);
        Follow();
    }

    protected override void BindStyle() => this.Style(() => Presenter.ItemStyle(Context));

    protected override void OnSelectedChanged(bool selected)
    {
        if (Host is { IsShowing: true } host && !host.Clock.ReducesMotion && HasIndicator)
            (_motion ??= new IndicatorMotion(this, !selected)).Select(selected, host);
        else
            _motion?.Show(selected);
    }

    /// <inheritdoc/>
    protected internal override void OnStateSourceChanged()
    {
        base.OnStateSourceChanged();
        if (!IsSelected || !HasIndicator || Host is not { IsShowing: true } host)
            return;
        bool pressed = Context.Container.InteractionState is { IsPressed: true };
        if (_motion is null && !pressed)
            return;
        (_motion ??= new IndicatorMotion(this, shown: true)).Press(pressed, host);
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        bool vertical = Context.Orientation == Orientation.Vertical;
        bool rtl = pass.RightToLeft;
        float lead = CheckBox is null ? 0 : CheckBoxOffset;
        float availW = constraints.HasBoundedWidth ? MathF.Max(0, constraints.MaxWidth - 24 - lead) : float.PositiveInfinity;
        float availH = constraints.HasBoundedHeight ? MathF.Max(0, constraints.MaxHeight - 12) : float.PositiveInfinity;
        Size size = Content.IsVisible ? Content.Measure(pass, new Constraints(0, availW, 0, availH)) : default;

        float width = constraints.HasBoundedWidth ? constraints.MaxWidth : size.Width + 24 + lead;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : MathF.Max(vertical ? ListViewNode.DefaultItemHeight - 4 : 20, size.Height + 12);
        float x = vertical || lead > 0 ? (rtl ? width - 12 - lead - size.Width : 12 + lead) : MathF.Max(0, (width - size.Width) / 2);
        Content.SetPosition(new Point(x, MathF.Max(0, (height - size.Height) / 2)));
        if (CheckBox is { } box)
        {
            Size own = box.Measure(pass, new Constraints(0, width, 0, height));
            box.SetPosition(new Point(rtl ? width - CheckBoxStart - own.Width : CheckBoxStart, MathF.Max(0, (height - own.Height) / 2)));
        }

        return new Size(width, height);
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Theme theme = Host!.PaintEnvironment.Theme;
        Size size = Size;
        float opacity = _motion?.Opacity ?? (IsSelected ? 1 : 0);
        if (opacity > 0 && HasIndicator)
        {
            Color color = theme.Get(IsEffectivelyEnabled ? ListViewStyles.SelectionIndicator : ListViewStyles.SelectionIndicatorDisabled).Faded(opacity);
            float length = _motion?.Length ?? IndicatorMotion.FullLength;
            if (Context.Orientation == Orientation.Vertical)
            {
                length = MathF.Min(length, size.Height);
                context.FillQuad(new Rect(IsRightToLeft ? size.Width - 3 : 0, (size.Height - length) / 2, 3, length), color, default, default, new CornerRadii(1.5f));
            }
            else
            {
                length = MathF.Min(length, size.Width);
                context.FillQuad(new Rect((size.Width - length) / 2, MathF.Max(0, size.Height - 3), length, 3), color, default, default, new CornerRadii(1.5f));
            }
        }

        PaintFocus(context, theme);
    }
}

/// <summary>
/// The motion of a list row's selection indicator, made the first time the row's selection changes in view: it fades in and
/// grows from its middle, fades out, and is shorter while the row is pressed.
/// </summary>
internal sealed class IndicatorMotion : ISlottedAnimator
{
    // Source: ListViewBaseItemChrome.cpp, s_selectionIndicatorSize (3 × 16) and s_selectionIndicatorHeightShrinkage (6).
    public const float FullLength = 16;
    private const float PressedLength = FullLength - 6;

    private readonly Node _node;
    private Track _opacity;
    private Track _length;
    private AnimationClock? _clock;

    public IndicatorMotion(Node node, bool shown)
    {
        _node = node;
        Show(shown);
    }

    int ISlottedAnimator.ClockSlot { get; set; } = -1;

    public float Opacity => _opacity.Value.X;

    public float Length => _length.Value.X;

    /// <summary>The row was selected (it fades in and grows from nothing) or deselected (it fades out as it is).</summary>
    public void Select(bool selected, WindowHost host)
    {
        _opacity.StartTween(_opacity.Value, new Vector4(selected ? 1 : 0, 0, 0, 0), host.Theme.Get(ListViewStyles.SelectionIndicatorFade));
        if (selected)
            Grow(0, FullLength, host);
        Run(host);
    }

    /// <summary>The selected row was pressed or let go.</summary>
    public void Press(bool pressed, WindowHost host)
    {
        float to = pressed ? PressedLength : FullLength;
        if (_length.Target.X == to)
            return;
        Grow(_length.Value.X, to, host);
        Run(host);
    }

    /// <summary>Shows the selection as it is, without motion.</summary>
    public void Show(bool shown)
    {
        _clock?.Remove(this);
        _opacity.SnapTo(new Vector4(shown ? 1 : 0, 0, 0, 0));
        _length.SnapTo(new Vector4(FullLength, 0, 0, 0));
    }

    private void Grow(float from, float to, WindowHost host) =>
        _length.StartTween(new Vector4(from, 0, 0, 0), new Vector4(to, 0, 0, 0), host.Theme.Get(ListViewStyles.SelectionIndicatorGrow));

    private void Run(WindowHost host)
    {
        _clock = host.Clock;
        _clock.Add(this);
        _node.InvalidateOwnPaint();
    }

    bool IAnimator.Tick(TimeSpan now, bool reduceMotion)
    {
        if (!_node.IsMounted)
            return false;
        bool running = _opacity.Advance(now, reduceMotion) | _length.Advance(now, reduceMotion);
        _node.InvalidateOwnPaint();
        return running;
    }
}

/// <summary>A tree row's default look: states, selection indicator, focus visual, indentation, check box, chevron and content.</summary>
internal sealed class TreeBackplate : RowBackplate
{
    // Source: TreeViewItem.xaml: MultiSelectCheckBox is 32 wide after a margin of 10, its box 20 centred in the height, and
    // the chevron's padding is 0 before it and 14 after it beside one.
    private const float CheckBoxStart = 10;
    private const float CheckBoxWidth = 32;
    private const float ChevronPadding = 14;

    private readonly Node _chevron;
    private readonly int _depth;

    public TreeBackplate(ListPresenter presenter, TreeItemContext item, Node content)
        : base(presenter, item, content)
    {
        _depth = item.Depth;
        _chevron = ListPresenter.Boxed(presenter.ExpandButton(item));
        AddChild(_chevron);
        AddChild(content);
        Follow();
    }

    protected override void BindStyle() => this.Style(() => Presenter.TreeItemStyle((TreeItemContext)Context));

    internal TreeChevron Chevron => (TreeChevron)_chevron;

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float width = constraints.MaxWidth;
        float indent = _depth * TreeViewNode.Indentation;
        float chevron = indent;
        bool rtl = pass.RightToLeft;
        if (CheckBox is not null)
            chevron += CheckBoxStart + CheckBoxWidth - ChevronPadding;

        // TreeViewItemPresenterPadding: 3 above, 5 below; the content at least 20 high, centred in what is left.
        float start = chevron + TreeViewNode.ChevronWidth;
        float available = MathF.Max(0, width - start);
        float room = constraints.HasBoundedHeight ? MathF.Max(0, constraints.MaxHeight - 8) : float.PositiveInfinity;
        Size size = Content.IsVisible ? Content.Measure(pass, new Constraints(0, available, 0, room)) : default;
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : MathF.Max(constraints.MinHeight, size.Height + 8);
        Content.SetPosition(new Point(rtl ? width - start - size.Width : start, 3 + ((MathF.Max(20, height - 8) - size.Height) / 2)));

        _chevron.Measure(pass, Constraints.Tight(new Size(TreeViewNode.ChevronWidth, height)));
        _chevron.SetPosition(new Point(rtl ? width - chevron - TreeViewNode.ChevronWidth : chevron, 0));
        if (CheckBox is { } box)
        {
            Size own = box.Measure(pass, new Constraints(0, CheckBoxWidth, 0, height));
            float x = indent + CheckBoxStart;
            box.SetPosition(new Point(rtl ? width - x - own.Width : x, (height - own.Height) / 2));
        }

        return new Size(width, height);
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        Theme theme = Host!.PaintEnvironment.Theme;
        Size size = Size;
        if (IsSelected && HasIndicator)
        {
            // The selection indicator: 3 × 16, at the backplate's start edge, centred, rounded 2 (RadiusX/Y). It has no
            // animation: TreeViewItem.xaml's Selected states set its opacity.
            float x = IsRightToLeft ? size.Width - 3 : 0;
            Color color = theme.Get(IsEffectivelyEnabled ? TreeViewStyles.SelectionIndicator : TreeViewStyles.SelectionIndicatorDisabled);
            context.FillQuad(new Rect(x, (size.Height - 16) / 2, 3, 16), color, default, default, new CornerRadii(1.5f));
        }

        PaintFocus(context, theme);
    }
}

public static partial class UI
{
    /// <summary>
    /// The tree's expand chevron on its own, for rows of your own (<c>HierarchyList</c> with <c>.ItemNavigation(...)</c>):
    /// pointing to the end edge (left in a right-to-left layout) while <paramref name="isExpanded"/> is false, and down
    /// while true.
    /// </summary>
    /// <param name="isExpanded">Reads whether the item is expanded; tracked.</param>
    /// <param name="canExpand">
    /// Reads whether the item can be expanded; tracked. While false there is no glyph and no press, and the node keeps its
    /// place, so that leaves line up with their siblings. <see langword="null"/> for an item that always can.
    /// </param>
    /// <param name="toggle">
    /// Expands or collapses the item when the chevron is pressed, without the row being clicked or selected.
    /// <see langword="null"/> leaves the press to the row.
    /// </param>
    /// <returns>
    /// A node <see cref="TreeViewNode.ChevronWidth"/> wide and a tree row's backplate high, unless sized, with the glyph
    /// centred, in the inherited foreground.
    /// </returns>
    /// <remarks>It is no element to assistive technologies, and no <c>Tab</c> stop: the row says whether it is expanded.</remarks>
    public static Node TreeChevron(Func<bool> isExpanded, Func<bool>? canExpand = null, Action? toggle = null)
    {
        ArgumentNullException.ThrowIfNull(isExpanded);
        return new TreeChevron(isExpanded, canExpand, toggle);
    }
}

/// <summary>The chevron area: a press expands or collapses the item; the glyph points to the end edge or down.</summary>
internal sealed class TreeChevron : Node, IPointerTracker
{
    private readonly Action? _toggle;
    private readonly IconNode _glyph;
    private bool _expanded;

    public TreeChevron(Func<bool> isExpanded, Func<bool>? canExpand, Action? toggle)
    {
        _toggle = toggle;
        _glyph = UI.Icon(Glyphs.ChevronEnd);
        _glyph.Width(TreeViewNode.GlyphSize).Height(TreeViewNode.GlyphSize);
        AddChild(_glyph);
        Binding<bool>.Start(this, isExpanded, static (n, v) => ((TreeChevron)n).SetExpanded(v));
        if (canExpand is not null)
            Binding<bool>.Start(this, canExpand, static (n, v) => ((TreeChevron)n).SetCanExpand(v));
    }

    internal bool IsExpanded => _expanded;

    internal bool ShowsGlyph => _glyph.IsVisible;

    private void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        _glyph.IconPath = expanded ? Glyphs.ChevronDown : Glyphs.ChevronEnd;
    }

    private void SetCanExpand(bool canExpand) => _glyph.IsVisible = canExpand; // GlyphOpacity 0 for a leaf.

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        Size own = constraints.Constrain(new Size(TreeViewNode.ChevronWidth, TreeViewNode.RowHeight - 4));
        _glyph.Measure(pass, Constraints.Tight(new Size(TreeViewNode.GlyphSize, TreeViewNode.GlyphSize)));
        _glyph.SetPosition(new Point((own.Width - TreeViewNode.GlyphSize) / 2, (own.Height - TreeViewNode.GlyphSize) / 2));
        return own;
    }

    // A leaf, a disabled tree, or a chevron that only shows the state takes no press here.
    public bool TracksPointer => _toggle is not null && _glyph.IsVisible && IsEffectivelyEnabled;

    public void PointerPressed(Point position) => _toggle!();

    public void PointerMoved(Point position)
    {
    }

    public bool PointerReleased(Point position) => true; // The press expanded or collapsed: no click, no selection.

    public void PointerCancelled()
    {
    }
}

/// <summary>The row under an item whose children are loading: the loading indicator where the children will be.</summary>
internal sealed class TreeLoadingRow : Node
{
    private readonly Node _content;
    private readonly int _depth;

    public TreeLoadingRow(int depth, Node content)
    {
        _depth = depth;
        _content = content;
        AddChild(content);
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        float width = constraints.MaxWidth;
        float x = 4 + (_depth * TreeViewNode.Indentation) + TreeViewNode.ChevronWidth;
        Size size = _content.Measure(pass, new Constraints(0, MathF.Max(0, width - x), 0, constraints.MaxHeight));
        float height = constraints.HasBoundedHeight ? constraints.MaxHeight : MathF.Max(TreeViewNode.RowHeight, size.Height);
        _content.SetPosition(new Point(pass.RightToLeft ? width - x - size.Width : x, (height - size.Height) / 2));
        return new Size(width, height);
    }
}

/// <summary>A group's header: large text over a hairline, as WinUI's <c>ListViewHeaderItem</c>.</summary>
internal sealed class ListGroupHeader : Node
{
    // Source: generic.xaml, ListViewHeaderItem: MinHeight 44, Padding 12,8,12,0, Margin 0,0,0,4, a 1 px divider with margin 12,8,12,0.
    private const float MinHeight = 44;
    private const float Side = 12;
    private const float Gap = 8;
    private const float Below = 4;

    private readonly Node _content;

    public ListGroupHeader(Node content)
    {
        _content = content;
        AddChild(content);
        this.Style(ListViewStyles.GroupHeader);
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        bool bounded = constraints.HasBoundedWidth;
        Size size = _content.Measure(pass, new Constraints(0, bounded ? MathF.Max(0, constraints.MaxWidth - (2 * Side)) : float.PositiveInfinity, 0, float.PositiveInfinity));
        float width = bounded ? constraints.MaxWidth : size.Width + (2 * Side);
        _content.SetPosition(new Point(pass.RightToLeft ? width - Side - size.Width : Side, Gap));
        return new Size(width, MathF.Max(MinHeight, size.Height + (2 * Gap) + 1) + Below);
    }

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        float y = _content.Position.Y + _content.Size.Height + Gap;
        context.FillQuad(new Rect(Side, y, MathF.Max(0, Size.Width - (2 * Side)), 1), Host!.PaintEnvironment.Theme.Get(ThemeColors.Divider), default, default, default);
    }
}
