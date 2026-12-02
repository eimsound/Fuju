using Fuju;
using Fuju.Graphics;
using Fuju.Theming;
using static Fuju.UI;

namespace ImagesAndIcons;

// snippet: canvas
public sealed partial class Sparkline : Component
{
    [State] public partial float[] Values { get; set; } = [3, 5, 4, 8, 6, 9];

    protected override Node Build() =>
        Canvas(Draw).Height(48).AlignSelf(Align.Stretch).AccessibleName("Sales this week");

    // Runs when the canvas paints, and again when Values or the theme changes.
    private void Draw(CanvasContext c)
    {
        float[] values = Values;
        float max = values.Max();
        Span<Point> points = stackalloc Point[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            float x = c.FromStart(c.Size.Width * i / (values.Length - 1)); // mirrored in right-to-left layout
            points[i] = new Point(x, c.Size.Height * (1 - values[i] / max));
        }

        c.DrawLine(new Point(0, c.Size.Height - 0.5f), new Point(c.Size.Width, c.Size.Height - 0.5f), c.Resolve(FluentColors.ControlStrokeColorDefault));
        c.StrokePolyline(points, c.Resolve(FluentColors.AccentFillColorDefault), width: 2);
        c.DrawText($"{values[^1]}", new Point(0, 0), c.Foreground, fontSize: 12);
    }
}
// endsnippet: canvas
