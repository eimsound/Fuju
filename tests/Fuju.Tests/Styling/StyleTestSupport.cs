using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Theming;

namespace Fuju.Tests.Styling;

/// <summary>A container that counts its layouts, to state that a change did or did not lay out.</summary>
internal sealed class Probe : Fuju.Layout
{
    public static long Layouts;

    public Probe(params Node[] children)
    {
        foreach (Node child in children)
            AddChild(child);
    }

    protected override Size Arrange(LayoutChildren children, Constraints constraints)
    {
        Layouts++;
        float width = 0, height = 0;
        for (int i = 0; i < children.Count; i++)
        {
            LayoutChild child = children[i];
            Size size = child.Measure(new Constraints(0, constraints.MaxWidth, 0, constraints.MaxHeight));
            child.Place(0, height);
            width = MathF.Max(width, size.Width);
            height += size.Height;
        }

        return constraints.Constrain(new Size(width, height));
    }
}

internal static class StyleTestSupport
{
    public static Color Light(ColorToken token) => Theme.Light.Get(token);

    public static Color Dark(ColorToken token) => Theme.Dark.Get(token);

    /// <summary>The quad painted at a node's bounds (the first, which is the fill for nodes without an inner border).</summary>
    public static Quad QuadAt(Harness ui, Node node, int nth = 0)
    {
        Point origin = Origin(node);
        float s = ui.Host.Scale;
        var bounds = new Rect(origin.X * s, origin.Y * s, node.Size.Width * s, node.Size.Height * s);
        int seen = 0;
        foreach (Quad quad in ui.Scene.Quads)
        {
            if (quad.Bounds == bounds && seen++ == nth)
                return quad;
        }

        throw new AssertFailedException("No quad at " + bounds.X + ", " + bounds.Y + " size " + bounds.Width + " x " + bounds.Height);
    }

    public static Point Origin(Node node)
    {
        float x = 0, y = 0;
        for (Node? n = node; n is not null; n = n.Parent)
        {
            x += n.Position.X;
            y += n.Position.Y;
        }

        return new Point(x, y);
    }

    public static void AssertColor(Color expected, Color actual, string message = "", float tolerance = 1e-4f)
    {
        bool close = MathF.Abs(expected.R - actual.R) <= tolerance && MathF.Abs(expected.G - actual.G) <= tolerance &&
                     MathF.Abs(expected.B - actual.B) <= tolerance && MathF.Abs(expected.A - actual.A) <= tolerance;
        Assert.IsTrue(close, $"{message} expected ({expected.R}, {expected.G}, {expected.B}, {expected.A}), got ({actual.R}, {actual.G}, {actual.B}, {actual.A})");
    }
}
