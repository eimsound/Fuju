using Fuju.Graphics;

namespace Fuju;

/// <summary>
/// A container that positions each child by explicit edge offsets (<c>.Start</c>, <c>.Top</c>, <c>.End</c>,
/// <c>.Bottom</c>, <c>.At</c>) and optional <c>.ZIndex</c> stacking order, as WinUI's <c>Canvas</c> panel does.
/// Created with <c>UI.Absolute</c>.
/// </summary>
/// <remarks>
/// <para>
/// Horizontal coordinates are flow-relative (<c>Start</c> and <c>End</c>) and mirror automatically in right-to-left
/// layout. When opposing edges on an axis are both set under bounded constraints and the child has no fixed size on
/// that axis, the child stretches across the span between those offsets.
/// </para>
/// <para>
/// Does not clip by default; call <c>.Clip()</c> if overflowing children should be clipped to the container's bounds.
/// </para>
/// </remarks>
public sealed class AbsoluteLayout : Layout
{
    private Size[] _sizes = [];
    private Node[] _paintOrder = [];
    private int _lastPaintCount;

    /// <summary>Creates an empty absolute layout container.</summary>
    public AbsoluteLayout()
    {
    }

    /// <summary>Appends a child.</summary>
    public void Add(Node child) => AddChild(child);

    /// <inheritdoc/>
    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int count = children.Count;
        if (count == 0)
            return constraints.Constrain(default);

        if (_sizes.Length < count)
            _sizes = new Size[Math.Max(count, _sizes.Length * 2)];

        float maxW = 0f;
        float maxH = 0f;

        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            Node node = child.Node;
            AbsolutePlacement? abs = node.AbsolutePlacementOrNull;
            float start = abs?.Start ?? float.NaN;
            float end = abs?.End ?? float.NaN;
            float top = abs?.Top ?? float.NaN;
            float bottom = abs?.Bottom ?? float.NaN;

            bool stretchW = !float.IsNaN(start) && !float.IsNaN(end) && constraints.HasBoundedWidth && float.IsNaN(node.FixedWidth);
            bool stretchH = !float.IsNaN(top) && !float.IsNaN(bottom) && constraints.HasBoundedHeight && float.IsNaN(node.FixedHeight);

            float minW = 0f, maxChildW = float.PositiveInfinity;
            if (stretchW)
                minW = maxChildW = MathF.Max(0f, constraints.MaxWidth - start - end);

            float minH = 0f, maxChildH = float.PositiveInfinity;
            if (stretchH)
                minH = maxChildH = MathF.Max(0f, constraints.MaxHeight - top - bottom);

            Size size = child.Measure(new Constraints(minW, maxChildW, minH, maxChildH));
            _sizes[i] = size;

            float spanW = (float.IsNaN(start) ? 0f : start) + size.Width + (float.IsNaN(end) ? 0f : end);
            float spanH = (float.IsNaN(top) ? 0f : top) + size.Height + (float.IsNaN(bottom) ? 0f : bottom);
            if (spanW > maxW)
                maxW = spanW;
            if (spanH > maxH)
                maxH = spanH;
        }

        Size own = constraints.Constrain(new Size(maxW, maxH));

        for (int i = 0; i < count; i++)
        {
            LayoutChild child = children[i];
            AbsolutePlacement? abs = child.Node.AbsolutePlacementOrNull;
            float start = abs?.Start ?? float.NaN;
            float end = abs?.End ?? float.NaN;
            float top = abs?.Top ?? float.NaN;
            float bottom = abs?.Bottom ?? float.NaN;
            Size size = _sizes[i];

            float x = !float.IsNaN(start) ? start : (!float.IsNaN(end) ? own.Width - end - size.Width : 0f);
            float y = !float.IsNaN(top) ? top : (!float.IsNaN(bottom) ? own.Height - bottom - size.Height : 0f);
            child.Place(x, y);
        }

        return own;
    }

    private bool SortPaintOrder(out int count)
    {
        ReadOnlySpan<Node> children = Children;
        count = children.Length;
        bool hasZ = false;
        for (int i = 0; i < count; i++)
        {
            if (children[i].AbsoluteZIndex != 0)
            {
                hasZ = true;
                break;
            }
        }

        if (!hasZ)
        {
            if (_lastPaintCount > 0)
            {
                Array.Clear(_paintOrder, 0, _lastPaintCount);
                _lastPaintCount = 0;
            }

            return false;
        }

        if (_paintOrder.Length < count)
            _paintOrder = new Node[Math.Max(count, _paintOrder.Length * 2)];
        else if (count < _lastPaintCount)
            Array.Clear(_paintOrder, count, _lastPaintCount - count);

        _lastPaintCount = count;

        children.CopyTo(_paintOrder);
        for (int i = 1; i < count; i++)
        {
            Node key = _paintOrder[i];
            int keyZ = key.AbsoluteZIndex;
            int j = i - 1;
            while (j >= 0 && _paintOrder[j].AbsoluteZIndex > keyZ)
            {
                _paintOrder[j + 1] = _paintOrder[j];
                j--;
            }

            _paintOrder[j + 1] = key;
        }

        return true;
    }

    /// <inheritdoc/>
    protected internal override void PaintChildren(PaintContext context)
    {
        if (!SortPaintOrder(out int count))
        {
            base.PaintChildren(context);
            return;
        }

        for (int i = 0; i < count; i++)
            _paintOrder[i].PaintTree(context);
    }

    /// <inheritdoc/>
    protected internal override Node? HitTestChildren(float lx, float ly)
    {
        if (!SortPaintOrder(out int count))
            return base.HitTestChildren(lx, ly);

        for (int i = count - 1; i >= 0; i--)
        {
            if (_paintOrder[i].HitTest(lx, ly) is { } hit)
                return hit;
        }

        return null;
    }
}
