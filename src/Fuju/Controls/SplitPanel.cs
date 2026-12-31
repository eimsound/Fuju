using Fuju.Graphics;
using Fuju.Input;
using Fuju.Platform;
using Fuju.Styling;
using Fuju.Theming;

namespace Fuju;

public static partial class UI
{
    /// <summary>
    /// Two panes side by side (or one above the other) with a divider between them that the pointer drags and the
    /// keyboard moves; the start pane keeps its own size and the end pane takes the rest.
    /// </summary>
    /// <param name="start">The start pane: left (right in mirrored layout), or top.</param>
    /// <param name="end">The end pane.</param>
    /// <param name="orientation">Horizontal: panes side by side, the divider vertical. Vertical: stacked.</param>
    /// <param name="startMinimum">The smallest the start pane gets, in logical pixels.</param>
    /// <param name="endMinimum">The smallest the end pane gets.</param>
    /// <param name="position">The start pane's size, if the application keeps it; tracked. Otherwise the panel keeps it, starting at half.</param>
    /// <param name="setPosition">Writes a new start pane size when the user moves the divider.</param>
    /// <remarks>
    /// <para>
    /// WinUI has no such control; the look is Fluent's divider (<c>DividerStrokeColorDefault</c>, 1 px) with a 9 px grip
    /// area around it that shows the column or row resize cursor. The divider takes focus (Fluent's focus visual):
    /// the arrows along the axis move it 8 px (mirrored in right-to-left layout), <c>Home</c> and <c>End</c> to the
    /// limits. When the panel is smaller than both minimums, the start pane gives way first.
    /// </para>
    /// <para>Accessibility: the divider's role is separator (WinUI's GridSplitter: thumb), with a RangeValue: the start pane's size.</para>
    /// </remarks>
    public static SplitPanelNode SplitPanel(Node start, Node end, Orientation orientation = Orientation.Horizontal, float startMinimum = 0, float endMinimum = 0,
        Func<float>? position = null, Action<float>? setPosition = null)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(end);
        ArgumentOutOfRangeException.ThrowIfNegative(startMinimum);
        ArgumentOutOfRangeException.ThrowIfNegative(endMinimum);
        return new SplitPanelNode(start, end, orientation, () => startMinimum, () => endMinimum, position, setPosition);
    }

    /// <summary>
    /// A split panel whose least pane sizes follow the state they read, for a pane that shows pages of different widths;
    /// otherwise as <see cref="SplitPanel(Node, Node, Orientation, float, float, Func{float}?, Action{float}?)"/>. When a
    /// minimum grows past the pane's size the pane grows with it, and takes its own size again when the minimum shrinks.
    /// </summary>
    /// <param name="start">The start pane: left (right in mirrored layout), or top.</param>
    /// <param name="end">The end pane.</param>
    /// <param name="startMinimum">The smallest the start pane gets, in logical pixels; tracked.</param>
    /// <param name="endMinimum">The smallest the end pane gets; tracked.</param>
    /// <param name="orientation">Horizontal: panes side by side, the divider vertical. Vertical: stacked.</param>
    /// <param name="position">The start pane's size, if the application keeps it; tracked. Otherwise the panel keeps it, starting at half.</param>
    /// <param name="setPosition">Writes a new start pane size when the user moves the divider.</param>
    public static SplitPanelNode SplitPanel(Node start, Node end, Func<float> startMinimum, Func<float> endMinimum, Orientation orientation = Orientation.Horizontal,
        Func<float>? position = null, Action<float>? setPosition = null)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(end);
        ArgumentNullException.ThrowIfNull(startMinimum);
        ArgumentNullException.ThrowIfNull(endMinimum);
        return new SplitPanelNode(start, end, orientation, startMinimum, endMinimum, position, setPosition);
    }

    /// <summary>
    /// The grip of a <see cref="SplitPanel(Node, Node, Orientation, float, float, Func{float}?, Action{float}?)"/> on its
    /// own, for a layout of another shape: three panes, a panel at the edge of a grid. It changes one size, which the
    /// application keeps, as the pointer drags it or the keyboard moves it.
    /// </summary>
    /// <param name="size">The size the grip changes, in logical pixels: usually the width or height of the pane beside it.</param>
    /// <param name="resize">Writes a new size, within the limits.</param>
    /// <param name="orientation">The axis the grip moves along. Horizontal: a vertical line that changes a width.</param>
    /// <param name="minimum">The least size; read as the grip moves. Zero without it.</param>
    /// <param name="maximum">The greatest size; read as the grip moves. No limit without it.</param>
    /// <param name="resizesEnd">Whether the size is that of the pane after the grip, which grows as the grip moves towards the start.</param>
    /// <remarks>
    /// <para>
    /// It is 9 px along the axis with the 1 px line in the middle (<see cref="SplitPanelStyles.Line"/>), fills the other
    /// axis, and shows the resize cursor and Fluent's focus visual. The arrows along the axis move it
    /// <see cref="SplitPanelNode.KeyboardStep"/> px (mirrored in right-to-left layout), <c>Home</c> to the least size and
    /// <c>End</c> to the greatest, if there is one.
    /// </para>
    /// <para>Accessibility: its role is separator, with a RangeValue: the size and its limits. Name it with <c>.AccessibleName(...)</c>.</para>
    /// </remarks>
    public static SplitGripNode SplitGrip(Func<float> size, Action<float> resize, Orientation orientation = Orientation.Horizontal,
        Func<float>? minimum = null, Func<float>? maximum = null, bool resizesEnd = false)
    {
        ArgumentNullException.ThrowIfNull(size);
        ArgumentNullException.ThrowIfNull(resize);
        return new SplitGripNode(size, resize, orientation, minimum, maximum, resizesEnd);
    }
}

/// <summary>A split panel; see <see cref="UI.SplitPanel(Node, Node, Orientation, float, float, Func{float}?, Action{float}?)"/>.</summary>
public sealed partial class SplitPanelNode : Layout
{
    /// <summary>How far an arrow key moves the divider.</summary>
    public const float KeyboardStep = 8;

    private readonly Node _start;
    private readonly Node _end;
    private readonly SplitGripNode _divider;
    private readonly bool _vertical;
    private readonly Func<float> _startMin;
    private readonly Func<float> _endMin;
    private readonly Func<float>? _position;
    private readonly Action<float>? _setPosition;
    private float _own = float.NaN; // The position when the application does not keep it.
    private float _length; // The panes' available length, from the last layout.

    internal SplitPanelNode(Node start, Node end, Orientation orientation, Func<float> startMinimum, Func<float> endMinimum, Func<float>? position, Action<float>? setPosition)
    {
        _start = start;
        _end = end;
        _vertical = orientation == Orientation.Vertical;
        _startMin = startMinimum;
        _endMin = endMinimum;
        _position = position;
        _setPosition = setPosition;
        _divider = new SplitGripNode(() => StartSize, Write, orientation, minimum: null, maximum: null, resizesEnd: false); // Write keeps the limits.
        AddChild(start);
        AddChild(end);
        AddChild(_divider);
        if (position is not null)
            Binding<float>.Start(this, position, static (n, _) => ((SplitPanelNode)n).InvalidateLayout());
        Binding<float>.Start(this, startMinimum, static (n, _) => ((SplitPanelNode)n).InvalidateLayout());
        Binding<float>.Start(this, endMinimum, static (n, _) => ((SplitPanelNode)n).InvalidateLayout());
    }

    /// <summary>The divider, for tests and styling.</summary>
    public Node Divider => _divider;

    /// <summary>The start pane's size now, as laid out.</summary>
    public float StartSize => _vertical ? _start.Size.Height : _start.Size.Width;

    private float Requested => _position is not null ? CheckableBehaviour.Untracked(_position) : _own;

    /// <summary>A position within the limits of the last layout.</summary>
    private float Clamp(float position) => MathF.Max(0, MathF.Min(MathF.Max(position, CheckableBehaviour.Untracked(_startMin)), _length - CheckableBehaviour.Untracked(_endMin)));

    private void Write(float position)
    {
        position = Clamp(position);
        if (_setPosition is not null)
            _setPosition(position);
        if (_position is null)
            _own = position;
        InvalidateLayout();
    }

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size own = constraints.Constrain(new Size(constraints.HasBoundedWidth ? constraints.MaxWidth : 400, constraints.HasBoundedHeight ? constraints.MaxHeight : 300));
        float length = _vertical ? own.Height : own.Width;
        float cross = _vertical ? own.Width : own.Height;
        _length = MathF.Max(0, length - 1);
        float requested = Requested;
        float position = Clamp(float.IsNaN(requested) ? _length / 2 : requested);
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            if (child.Node == _start)
                Place(child, 0, position);
            else if (child.Node == _end)
                Place(child, position + 1, _length - position);
            else
                Place(child, position + 0.5f - (SplitGripNode.Thickness / 2), SplitGripNode.Thickness);
        }

        _divider.InvalidateSemantics(); // Its value is the start pane's size.
        return own;

        void Place(LayoutChild child, float at, float size)
        {
            if (_vertical)
            {
                child.Measure(Constraints.Tight(new Size(cross, MathF.Max(0, size))));
                child.Place(0, at);
            }
            else
            {
                child.Measure(Constraints.Tight(new Size(MathF.Max(0, size), cross)));
                child.Place(at, 0);
            }
        }
    }
}

/// <summary>The grip that resizes a pane; see <see cref="UI.SplitGrip"/>.</summary>
public partial class SplitGripNode : Node
{
    /// <summary>How much room the grip takes along its axis.</summary>
    internal const float Thickness = 9;

    private readonly Func<float>? _size;
    private readonly Action<float>? _resize;
    private readonly Func<float>? _minimum;
    private readonly Func<float>? _maximum;
    private readonly bool _vertical;
    private bool _showsLine = true;
    private bool _moved; // Whether the drag in progress has gone anywhere.
    private float _dragStart;

    internal SplitGripNode(Func<float> size, Action<float> resize, Orientation orientation, Func<float>? minimum, Func<float>? maximum, bool resizesEnd)
    {
        _size = size;
        _resize = resize;
        _minimum = minimum;
        _maximum = maximum;
        _vertical = orientation == Orientation.Vertical;
        ResizesEnd = resizesEnd;
        this.Cursor(_vertical ? CursorShape.ResizeRow : CursorShape.ResizeColumn)
            .Style(SplitPanelStyles.Divider)
            .Draggable(OnDrag, axis: orientation);
        NodeInput.Of(this).Focusability = Focusability.Focusable;
        NodeInput.AddBehaviorKeyDown(this, OnKey);
    }

    /// <summary>
    /// Creates a grip across the page that keeps its size itself (<see cref="CurrentSize"/>, <see cref="Write"/>) and is
    /// for a pointer only: it follows from the press on, has no look of its own, takes no focus and is not told of.
    /// </summary>
    private protected SplitGripNode()
    {
        this.Cursor(CursorShape.ResizeColumn).Draggable(OnDrag).AccessibilityHidden();
    }

    /// <summary>Whether the size is that of the pane after the grip, which grows as the grip moves towards the start.</summary>
    public bool ResizesEnd { get; set; }

    /// <summary>
    /// Whether the grip draws its line (<see cref="SplitPanelStyles.Line"/>): <see langword="false"/> for a grip over an
    /// edge that has a border of its own. Tracked.
    /// </summary>
    public bool ShowsLine
    {
        get => Get(ref _showsLine);
        set
        {
            if (Set(ref _showsLine, value))
                InvalidatePaint();
        }
    }

    /// <summary>The size now; not tracked.</summary>
    private protected virtual float CurrentSize => CheckableBehaviour.Untracked(_size!);

    /// <summary>Whether a drag is in progress.</summary>
    private protected bool IsDragging { get; private set; }

    private float Minimum => _minimum is null ? 0 : CheckableBehaviour.Untracked(_minimum);

    private float Maximum => _maximum is null ? float.PositiveInfinity : CheckableBehaviour.Untracked(_maximum);

    /// <summary>Stores a size asked for.</summary>
    private protected virtual void Write(float size) => _resize!(MathF.Max(Minimum, MathF.Min(size, Maximum)));

    /// <summary>Moves the grip along its axis: towards the end for a positive distance.</summary>
    private void Move(float from, float distance) => Write(from + (ResizesEnd ? -distance : distance));

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
        constraints.Constrain(_vertical ? new Size(constraints.MinWidth, Thickness) : new Size(Thickness, constraints.MinHeight));

    /// <inheritdoc/>
    protected override void PaintContent(PaintContext context)
    {
        if (!_showsLine)
            return;
        Color line = Host!.PaintEnvironment.Theme.Get(SplitPanelStyles.Line);
        Rect r = _vertical
            ? new Rect(0, (Size.Height - 1) / 2, Size.Width, 1)
            : new Rect((Size.Width - 1) / 2, 0, 1, Size.Height);
        context.FillRect(r, line);
    }

    private void OnDrag(DragEventArgs e)
    {
        if (e.Phase == DragPhase.Started)
        {
            _moved = false;
            _dragStart = CurrentSize;
            IsDragging = OnDragStarted(e.ClickCount);
            return;
        }

        if (!IsDragging)
            return;
        float distance = _vertical ? e.Total.Y : IsRightToLeft ? -e.Total.X : e.Total.X;
        if (e.Phase != DragPhase.Cancelled && (_moved || distance != 0)) // A press without a drag leaves the size.
        {
            _moved = true;
            Move(_dragStart, distance);
        }

        if (e.Phase == DragPhase.Moved)
            return;
        IsDragging = false;
        OnDragEnded(_moved, e.Phase == DragPhase.Cancelled);
    }

    /// <summary>A drag begins, with the given press of a series. Returns whether the grip follows it.</summary>
    private protected virtual bool OnDragStarted(int clickCount) => true;

    /// <summary>The drag is over.</summary>
    private protected virtual void OnDragEnded(bool moved, bool cancelled)
    {
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Target != this || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        const float step = SplitPanelNode.KeyboardStep;
        bool rtl = IsRightToLeft;
        float distance = e.Key.Named switch
        {
            NamedKey.ArrowLeft when !_vertical => rtl ? step : -step,
            NamedKey.ArrowRight when !_vertical => rtl ? -step : step,
            NamedKey.ArrowUp when _vertical => -step,
            NamedKey.ArrowDown when _vertical => step,
            _ => 0,
        };
        if (distance != 0)
            Move(CurrentSize, distance);
        else if (e.Key.Named == NamedKey.Home)
            Write(Minimum);
        else if (e.Key.Named == NamedKey.End)
            Write(_maximum is null ? float.MaxValue : Maximum);
        else
            return;
        e.Handled = true;
    }
}

/// <summary>The look of a split panel's divider and of a <see cref="UI.SplitGrip"/>.</summary>
public static class SplitPanelStyles
{
    private static Style? s_divider;

    /// <summary>The divider's line: <c>DividerStrokeColorDefault</c>; WindowText in high contrast.</summary>
    public static readonly ColorToken Line = CustomTokens.DefineAlias(ThemeColors.Divider, HighContrastRole.WindowText);

    /// <summary>The grip area: transparent, with the focus visual for keyboard focus.</summary>
    public static Style Divider => s_divider ??= Build();

    private static Style Build()
    {
        Style style = new Style().FocusVisible(static s => s.FocusVisual());
        style.Freeze();
        return style;
    }
}
