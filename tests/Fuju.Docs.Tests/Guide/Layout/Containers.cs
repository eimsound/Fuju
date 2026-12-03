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
        PixelGrid grid = children.Grid;
        float spacing = grid.Round(_spacing);
        float space = constraints.MaxWidth - spacing * (count - 1);
        float height = 0;
        float x = 0;
        for (int i = 0; i < count; i++)
        {
            // Equal shares in whole device pixels that still fill the width: each one ends where the running total,
            // rounded to the grid, ends. Each child is measured once, at exactly its share.
            float share = grid.Round(space * (i + 1) / count) - grid.Round(space * i / count);
            Size size = children[i].Measure(new Constraints(share, share, 0, constraints.MaxHeight));
            height = MathF.Max(height, size.Height);

            // Positions are measured from the start edge; right-to-left layout mirrors them afterwards.
            children[i].Place(x, 0);
            x += share + spacing;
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
