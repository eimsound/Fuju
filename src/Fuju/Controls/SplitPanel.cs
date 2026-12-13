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
        return new SplitPanelNode(start, end, orientation, startMinimum, endMinimum, position, setPosition);
    }
}

/// <summary>A split panel; see <see cref="UI.SplitPanel"/>.</summary>
public sealed partial class SplitPanelNode : Layout
{
    /// <summary>How far an arrow key moves the divider.</summary>
    public const float KeyboardStep = 8;

    private const float Grip = 9;

    private readonly Node _start;
    private readonly Node _end;
    private readonly SplitDivider _divider;
    private readonly bool _vertical;
    private readonly float _startMin;
    private readonly float _endMin;
    private readonly Func<float>? _position;
    private readonly Action<float>? _setPosition;
    private float _own = float.NaN; // The position when the application does not keep it.
    private float _length; // The panes' available length, from the last layout.
    private float _dragStart;

    internal SplitPanelNode(Node start, Node end, Orientation orientation, float startMinimum, float endMinimum, Func<float>? position, Action<float>? setPosition)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startMinimum);
        ArgumentOutOfRangeException.ThrowIfNegative(endMinimum);
        _start = start;
        _end = end;
        _vertical = orientation == Orientation.Vertical;
        _startMin = startMinimum;
        _endMin = endMinimum;
        _position = position;
        _setPosition = setPosition;
        _divider = new SplitDivider(this);
        _divider.Cursor(_vertical ? CursorShape.ResizeRow : CursorShape.ResizeColumn)
            .Style(SplitPanelStyles.Divider)
            .Draggable(OnDrag, axis: orientation);
        NodeInput.Of(_divider).Focusability = Focusability.Focusable;
        NodeInput.AddBehaviorKeyDown(_divider, OnKey);
        AddChild(start);
        AddChild(end);
        AddChild(_divider);
        if (position is not null)
            Binding<float>.Start(this, position, static (n, _) => ((SplitPanelNode)n).InvalidateLayout());
    }

    /// <summary>The divider, for tests and styling.</summary>
    public Node Divider => _divider;

    /// <summary>The start pane's size now, as laid out.</summary>
    public float StartSize => _vertical ? _start.Size.Height : _start.Size.Width;

    private float Requested => _position is not null ? CheckableBehaviour.Untracked(_position) : _own;

    /// <summary>A position within the limits of the last layout.</summary>
    private float Clamp(float position) => MathF.Max(0, MathF.Min(MathF.Max(position, _startMin), _length - _endMin));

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
                Place(child, position + 0.5f - (Grip / 2), Grip);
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

    private void OnDrag(DragEventArgs e)
    {
        if (e.Phase == DragPhase.Started)
        {
            _dragStart = StartSize;
            return;
        }

        if (e.Phase is DragPhase.Moved or DragPhase.Ended)
        {
            float moved = _vertical ? e.Total.Y : (IsRightToLeft ? -e.Total.X : e.Total.X);
            Write(_dragStart + moved);
        }
    }

    private void OnKey(KeyEventArgs e)
    {
        if (e.Target != _divider || (e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) != 0)
            return;
        bool rtl = IsRightToLeft;
        float step = e.Key.Named switch
        {
            NamedKey.ArrowLeft when !_vertical => rtl ? KeyboardStep : -KeyboardStep,
            NamedKey.ArrowRight when !_vertical => rtl ? -KeyboardStep : KeyboardStep,
            NamedKey.ArrowUp when _vertical => -KeyboardStep,
            NamedKey.ArrowDown when _vertical => KeyboardStep,
            _ => 0,
        };
        if (step != 0)
            Write(StartSize + step);
        else if (e.Key.Named == NamedKey.Home)
            Write(0);
        else if (e.Key.Named == NamedKey.End)
            Write(float.MaxValue);
        else
            return;
        e.Handled = true;
    }

    /// <summary>The divider: a 1 px line in the middle of its grip area.</summary>
    private sealed partial class SplitDivider(SplitPanelNode panel) : Node
    {
        /// <inheritdoc/>
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) => constraints.Min;

        /// <inheritdoc/>
        protected override void PaintContent(PaintContext context)
        {
            Color line = Host!.PaintEnvironment.Theme.Get(SplitPanelStyles.Line);
            Rect r = panel._vertical
                ? new Rect(0, (Size.Height - 1) / 2, Size.Width, 1)
                : new Rect((Size.Width - 1) / 2, 0, 1, Size.Height);
            context.FillRect(r, line);
        }
    }
}

/// <summary>The look of <see cref="UI.SplitPanel"/>'s divider.</summary>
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
