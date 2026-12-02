using Fuju.Graphics;

namespace Fuju;

/// <summary>Which way a <see cref="ViewboxNode"/> may scale its child relative to its natural size.</summary>
public enum StretchDirection : byte
{
    /// <summary>Scales only up to fill larger space; never shrinks below natural size.</summary>
    UpOnly,

    /// <summary>Scales only down to fit smaller space; never grows above natural size.</summary>
    DownOnly,

    /// <summary>Scales both up and down to fit the space.</summary>
    Both,
}

/// <summary>
/// A container that scales its single child uniformly to the space it is given. Created with <c>UI.Viewbox</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Layout.</b> The child is measured once with unbounded constraints to obtain its natural size, then scaled
/// uniformly according to <see cref="StretchMode"/> (<see cref="Stretch.Uniform"/>, <see cref="Stretch.UniformToFill"/>
/// or <see cref="Stretch.None"/>) and <see cref="StretchDirectionMode"/>. The container's own size is the scaled
/// child's size clamped to its constraints, plus padding. When <see cref="Stretch.UniformToFill"/> overflows the
/// constrained content box, the child is aligned inside the box and clipped to it for both painting and hit testing.
/// </para>
/// <para>
/// <b>Invalidation.</b> Changing the child, stretch mode, stretch direction or alignment lays the viewbox out
/// again; a change to the computed scale marks descendants for paint so retained frames reflect the new scale.
/// </para>
/// </remarks>
public sealed class ViewboxNode : Node
{
    private Stretch _stretch = Stretch.Uniform;
    private StretchDirection _stretchDirection = StretchDirection.Both;
    private Align _alignX = Align.Center;
    private Align _alignY = Align.Center;
    private Node? _activeChild;
    private float _scale = 1f;
    private Rect _contentBox;
    private bool _clips;

    internal ViewboxNode(Node? child = null)
    {
        if (child is not null)
            AddChild(child);
    }

    /// <summary>The single child scaled by this viewbox, or <see langword="null"/> for none.</summary>
    public Node? Child
    {
        get => Children.Length > 0 ? Children[0] : null;
        set
        {
            Node? current = Child;
            if (ReferenceEquals(current, value))
                return;
            if (current is not null)
                RemoveChildAt(0);
            if (value is not null)
                AddChild(value);
        }
    }

    /// <summary>
    /// How the child is scaled to the available space. <see cref="Stretch.Uniform"/> by default;
    /// <see cref="Stretch.Fill"/> is not supported because a viewbox scales uniformly.
    /// </summary>
    public Stretch StretchMode
    {
        get => _stretch;
        set
        {
            if (value == Stretch.Fill || (value != Stretch.None && value != Stretch.Uniform && value != Stretch.UniformToFill))
                throw new ArgumentOutOfRangeException(nameof(value), "Viewbox only supports Stretch.None, Stretch.Uniform, and Stretch.UniformToFill.");
            if (value == _stretch)
                return;
            _stretch = value;
            InvalidateLayout();
        }
    }

    /// <summary>Whether the child may scale up, down, or both. <see cref="StretchDirection.Both"/> by default.</summary>
    public StretchDirection StretchDirectionMode
    {
        get => _stretchDirection;
        set
        {
            if (value != StretchDirection.UpOnly && value != StretchDirection.DownOnly && value != StretchDirection.Both)
                throw new ArgumentOutOfRangeException(nameof(value), "Invalid StretchDirection value.");
            if (value == _stretchDirection)
                return;
            _stretchDirection = value;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// How the scaled child is placed horizontally in the content box: start, centre or end, following the layout
    /// direction. <see cref="Align.Center"/> by default; <see cref="Align.Stretch"/> centres.
    /// </summary>
    public Align HorizontalContentAlignment
    {
        get => _alignX;
        set
        {
            if (value == _alignX)
                return;
            _alignX = value;
            InvalidateLayout();
        }
    }

    /// <summary>
    /// How the scaled child is placed vertically in the content box. <see cref="Align.Center"/> by default;
    /// <see cref="Align.Stretch"/> centres.
    /// </summary>
    public Align VerticalContentAlignment
    {
        get => _alignY;
        set
        {
            if (value == _alignY)
                return;
            _alignY = value;
            InvalidateLayout();
        }
    }

    /// <summary>The uniform scale factor computed by the last layout pass.</summary>
    public float AppliedScale => _scale;

    internal bool AppliesScaleTo(Node node, out float scale)
    {
        if (ReferenceEquals(node, _activeChild) && _scale > 0f && _scale != 1f)
        {
            scale = _scale;
            return true;
        }

        scale = 1f;
        return false;
    }

    internal static ViewboxNode? ScalingParentOf(Node node, out float scale)
    {
        for (Node? parent = node.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent.IsFragment)
                continue;
            if (parent is ViewboxNode vb && vb.AppliesScaleTo(node, out scale))
                return vb;
            break;
        }

        scale = 1f;
        return null;
    }

    /// <inheritdoc/>
    protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding)
    {
        int start = pass.Gather(this, out int count);
        try
        {
            if (count == 0)
            {
                _activeChild = null;
                _contentBox = default;
                _clips = false;
                if (_scale != 1f)
                {
                    _scale = 1f;
                    MarkDescendantsPaintDirty();
                }

                return Size.Zero;
            }

            Node child = pass.ChildAt(start + count - 1);
            _activeChild = child;
            Size natural = child.Measure(pass, Constraints.Unbounded);
            float newScale = ComputeScale(natural, constraints);
            Size scaled = new(natural.Width * newScale, natural.Height * newScale);
            Size content = constraints.Constrain(scaled);

            float x = AlignOffset(_alignX, content.Width, scaled.Width, pass.RightToLeft);
            float y = AlignOffset(_alignY, content.Height, scaled.Height, mirror: false);
            _contentBox = new Rect(padding.Left, padding.Top, content.Width, content.Height);
            _clips = scaled.Width > content.Width + 0.01f || scaled.Height > content.Height + 0.01f;
            child.SetPosition(new Point(padding.Left + x, padding.Top + y));

            if (newScale != _scale)
            {
                _scale = newScale;
                MarkDescendantsPaintDirty();
            }

            return content;
        }
        finally
        {
            pass.Release(start);
        }
    }

    private float ComputeScale(Size natural, in Constraints constraints)
    {
        if (natural.Width <= 0f || natural.Height <= 0f || _stretch == Stretch.None)
            return 1f;

        bool wBounded = constraints.HasBoundedWidth;
        bool hBounded = constraints.HasBoundedHeight;
        float raw;
        if (wBounded && hBounded)
        {
            float sx = constraints.MaxWidth / natural.Width;
            float sy = constraints.MaxHeight / natural.Height;
            raw = _stretch == Stretch.Uniform ? MathF.Min(sx, sy) : MathF.Max(sx, sy);
        }
        else if (wBounded)
        {
            raw = constraints.MaxWidth / natural.Width;
        }
        else if (hBounded)
        {
            raw = constraints.MaxHeight / natural.Height;
        }
        else
        {
            raw = 1f;
            if ((constraints.MinWidth > 0f || constraints.MinHeight > 0f) && _stretchDirection != StretchDirection.DownOnly)
            {
                float minSx = constraints.MinWidth / natural.Width;
                float minSy = constraints.MinHeight / natural.Height;
                raw = MathF.Max(1f, MathF.Max(minSx, minSy));
            }
        }

        float scale = _stretchDirection switch
        {
            StretchDirection.UpOnly => MathF.Max(1f, raw),
            StretchDirection.DownOnly => MathF.Min(1f, raw),
            _ => raw,
        };

        return scale > 0f && float.IsFinite(scale) ? scale : 0f;
    }

    private static float AlignOffset(Align align, float available, float child, bool mirror)
    {
        if (mirror)
        {
            align = align switch
            {
                Align.Start => Align.End,
                Align.End => Align.Start,
                _ => align,
            };
        }

        return align switch
        {
            Align.Start => 0f,
            Align.End => available - child,
            _ => (available - child) * 0.5f,
        };
    }

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        if (_activeChild is null || _scale <= 0f)
            return;

        if (_clips && !context.PushClip(_contentBox, default))
            return;

        if (_scale == 1f)
        {
            base.PaintChildren(context);
        }
        else
        {
            Point pos = _activeChild.Position;
            PaintContext.TransformState saved = context.PushTransform(0, 0, _scale, pos.X, pos.Y, subpixel: true);
            base.PaintChildren(context);
            context.PopTransform(saved);
        }

        if (_clips)
            context.PopClip();
    }

    /// <inheritdoc/>
    protected internal override Node? HitTestChildren(float lx, float ly)
    {
        if (_activeChild is null || _scale <= 0f)
            return null;

        if (_clips && (lx < _contentBox.X || lx >= _contentBox.Right || ly < _contentBox.Y || ly >= _contentBox.Bottom))
            return null;

        if (_scale == 1f)
            return base.HitTestChildren(lx, ly);

        Point pos = _activeChild.Position;
        float mx = pos.X + ((lx - pos.X) / _scale);
        float my = pos.Y + ((ly - pos.Y) / _scale);
        return base.HitTestChildren(mx, my);
    }
}
