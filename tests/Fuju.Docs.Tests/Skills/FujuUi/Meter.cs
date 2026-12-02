using Fuju;
using Fuju.Accessibility;
using Fuju.Graphics;
using Fuju.Theming;

namespace Skills.FujuUi;

// snippet: node
/// <summary>A meter drawn by the node itself: a track and a fill, from the core's tokens, mirrored right to left.</summary>
public sealed class MeterNode : Node
{
    private double _value;

    public MeterNode(Func<double> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Binding<double>.Start(this, value, static (node, v) => ((MeterNode)node).Show(v));
    }

    private void Show(double value)
    {
        _value = Math.Clamp(value, 0, 1);
        InvalidatePaint(); // Paint only: the size does not depend on the value.
        InvalidateSemantics();
    }

    protected override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
        constraints.Constrain(new Size(160, 6));

    protected override void PaintContent(PaintContext context)
    {
        Size size = Bounds.Size;
        float filled = (float)(_value * size.Width);
        context.FillRect(new Rect(0, 0, size.Width, size.Height), context.Theme.Get(ThemeColors.Divider));
        float x = IsRightToLeft ? size.Width - filled : 0;
        context.FillRect(new Rect(x, 0, filled, size.Height), context.Theme.Get(ThemeColors.Accent));
    }

    protected override SemanticRole SemanticRoleHint => SemanticRole.Meter;

    protected override void DescribeSemantics(SemanticsBuilder semantics) => semantics.Range(_value, 0, 1);
}
// endsnippet: node
