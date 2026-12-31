using Fuju;
using static Fuju.UI;

// Not "namespace Layout": a top-level namespace of that name would hide the type Fuju.Layout in every file.
namespace LayoutGuide;

// snippet: container
/// <summary>A row that divides its width equally between its children.</summary>
public sealed class EqualRow : Layout
{
    private float _spacing;

    public float Spacing
    {
        get => _spacing;
        set
        {
            _spacing = value;
            InvalidateLayout();
        }
    }

    public void Add(Node child) => AddChild(child);

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        if (!constraints.HasBoundedWidth)
            throw new InvalidOperationException("An EqualRow needs a bounded width.");

        int count = children.Count;
        float share = count == 0 ? 0 : (constraints.MaxWidth - _spacing * (count - 1)) / count;
        float height = 0;
        for (int i = 0; i < count; i++)
        {
            // Each child is measured once, at exactly its share of the width.
            Size size = children[i].Measure(new Constraints(share, share, 0, constraints.MaxHeight));
            height = MathF.Max(height, size.Height);

            // Positions are measured from the start edge; right-to-left layout mirrors them afterwards.
            children[i].Place(i * (share + _spacing), 0);
        }

        return new Size(constraints.MaxWidth, height);
    }
}
// endsnippet: container

public static class EqualRows
{
    // snippet: use
    public static Node Choices()
    {
        var row = new EqualRow { Spacing = 8 };
        row.Add(Button("Yes", () => { }).TestId("yes"));
        row.Add(Button("Not now", () => { }).TestId("not-now"));
        return Column(row).Width(300);
    }
    // endsnippet: use
}

// snippet: baseline
/// <summary>Children side by side, aligned by their first line of text as a row aligned by baseline places them.</summary>
public sealed class BaselineStrip : Layout
{
    private TextLine[] _lines = [];

    public void Add(Node child) => AddChild(child);

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        int count = children.Count;
        if (_lines.Length < count)
            _lines = new TextLine[count];

        var group = new BaselineGroup();
        float width = 0;
        for (int i = 0; i < count; i++)
        {
            Size size = children[i].Measure(new Constraints(0, float.PositiveInfinity, 0, constraints.MaxHeight));
            _lines[i] = children[i].FirstLine;
            group.Add(_lines[i], size.Height);
            width += size.Width;
        }

        // As tall as the group, unless the constraints make it taller: then the group is centred.
        Size own = constraints.Constrain(new Size(width, group.Height));
        float top = group.OffsetIn(own.Height);
        float x = 0;
        for (int i = 0; i < count; i++)
        {
            children[i].Place(x, top + group.TopOf(_lines[i], children[i].Size.Height));
            x += children[i].Size.Width;
        }

        return own;
    }
}
// endsnippet: baseline

public static class BaselineStrips
{
    public static Node Item()
    {
        var strip = new BaselineStrip();
        strip.Add(Icon(Glyphs.Search).Width(16).Height(16).TestId("strip-icon"));
        strip.Add(Text("Search").TestId("strip-label"));
        return Column(
            strip.Height(36),
            Row(Icon(Glyphs.Search).Width(16).Height(16).TestId("row-icon"), Text("Search").TestId("row-label"))
                .AlignItems(Align.Baseline).Height(36)
        ).AlignItems(Align.Start);
    }
}

// snippet: twice
// Wrong: a container may measure each child once per layout. A Debug build of Fuju throws here.
public sealed class TwiceMeasuringRow : Layout
{
    public void Add(Node child) => AddChild(child);

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Size natural = children[0].Measure(Constraints.Unbounded);
        Size doubled = children[0].Measure(Constraints.Tight(new Size(natural.Width * 2, natural.Height)));
        children[0].Place(0, 0);
        return doubled;
    }
}
// endsnippet: twice
