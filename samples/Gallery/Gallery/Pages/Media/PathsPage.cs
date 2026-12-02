using Fuju.Graphics;
using Fuju.Theming;
using static Fuju.UI;
using static Gallery.Examples;

namespace Gallery.Pages;

[GalleryPage("paths", "Vector paths", PageGroup.Media, Icon = nameof(FluentIcons.Shapes20Regular),
    Description = "VectorPath: shapes from SVG path data or built with PathBuilder (lines, curves, arcs, circles), filled with the non-zero or even-odd rule, scaled from their view box into the node, mirrored in right-to-left layout when marked so. An icon node draws one in a colour.",
    Keywords = "path vector shape svg bezier curve arc circle fill rule evenodd nonzero viewbox chart draw")]
public sealed partial class PathsPage : Component
{
    protected override Node Build() => Column(
            Example<Parsed>("paths-parse", "From SVG path data", "VectorPath.Parse takes the full SVG 2 grammar; the view box says which part of the plane the node shows."),
            Example<Built>("paths-builder", "Built in code", "PathBuilder: lines, quadratic and cubic curves, SVG-style arcs, arcs of a circle and whole circles."),
            Example<FillRules>("paths-fill-rules", "Fill rules", "Two circles drawn the same way round: the non-zero rule fills the inner one, the even-odd rule leaves a hole."),
            Example<Mirrored>("paths-mirrored", "Mirrored in right-to-left layout", "A path marked MirroredWhenRightToLeft flips about the middle of its view box in a right-to-left subtree."),
            Example<Chart>("paths-chart", "A chart on a canvas", "Canvas draws with theme tokens resolved when it paints: switch the theme and the grid, the labels and the series follow without rebuilding. Drag the slider to change the data."))
        .Gap(24)
        .AlignItems(Align.Stretch);

    [Example]
    public sealed partial class Parsed : Component
    {
        private static readonly VectorPath Heart = VectorPath.Parse(
            "M12 21.35l-1.45-1.32C5.4 15.36 2 12.28 2 8.5 2 5.42 4.42 3 7.5 3c1.74 0 3.41.81 4.5 2.09C13.09 3.81 14.76 3 16.5 3 19.58 3 22 5.42 22 8.5c0 3.78-3.4 6.86-8.55 11.54z")
            .WithViewBox(new Rect(0, 0, 24, 24));

        protected override Node Build() => Row(
            Icon(Heart).Width(24).Height(24).Color(FluentColors.SystemFillColorCritical),
            Icon(Heart).Width(48).Height(48).Color(FluentColors.SystemFillColorCritical),
            Icon(Heart).Width(96).Height(96).Color(FluentColors.SystemFillColorCritical))
            .Gap(16)
            .AlignItems(Align.End);
    }

    [Example]
    public sealed partial class Built : Component
    {
        private static readonly Rect Box = new(0, 0, 48, 48);

        private static readonly VectorPath Lines = new PathBuilder { ViewBox = Box }
            .MoveTo(4, 44).LineTo(24, 4).LineTo(44, 44).Close().ToPath();

        private static readonly VectorPath Curves = new PathBuilder { ViewBox = Box }
            .MoveTo(4, 40).QuadTo(24, -8, 44, 40).LineTo(44, 44).CubicTo(30, 20, 18, 20, 4, 44).Close().ToPath();

        private static readonly VectorPath Arcs = new PathBuilder { ViewBox = Box }
            .MoveTo(4, 24).ArcTo(20, 20, 0, false, true, 44, 24).LineTo(36, 24).ArcTo(12, 12, 0, false, false, 12, 24).Close().ToPath();

        private static readonly VectorPath Pie = new PathBuilder { ViewBox = Box }
            .MoveTo(24, 24).AddArc(new Point(24, 24), 20, -90, 250).Close().ToPath();

        private static readonly VectorPath Rings = new PathBuilder { ViewBox = Box, FillRule = FillRule.EvenOdd }
            .AddCircle(new Point(24, 24), 20).AddCircle(new Point(24, 24), 12).AddCircle(new Point(24, 24), 5).ToPath();

        protected override Node Build() => Row(
            Shape("Lines", Lines), Shape("Curves", Curves), Shape("Arcs", Arcs), Shape("AddArc", Pie), Shape("Circles", Rings))
            .Gap(24);

        private static Node Shape(string name, VectorPath path) => Column(
            Icon(path).Width(48).Height(48).Color(FluentColors.AccentTextFillColorPrimary),
            Text(name).TextStyle(FluentTextStyles.Caption))
            .Gap(6)
            .AlignItems(Align.Center);
    }

    [Example]
    public sealed partial class FillRules : Component
    {
        private static VectorPath Circles(FillRule rule) => new PathBuilder { ViewBox = new Rect(0, 0, 48, 48), FillRule = rule }
            .AddCircle(new Point(24, 24), 22).AddCircle(new Point(24, 24), 12).ToPath();

        protected override Node Build() => Row(
            Column(Icon(Circles(FillRule.NonZero)).Width(64).Height(64), Text("NonZero").TextStyle(FluentTextStyles.Caption)).Gap(6).AlignItems(Align.Center),
            Column(Icon(Circles(FillRule.EvenOdd)).Width(64).Height(64), Text("EvenOdd").TextStyle(FluentTextStyles.Caption)).Gap(6).AlignItems(Align.Center))
            .Gap(32);
    }

    [Example]
    public sealed partial class Mirrored : Component
    {
        private static readonly VectorPath Pointer = VectorPath.Parse("M2 8h9l-4-4 1.4-1.4L15 9l-6.6 6.4L7 14l4-4H2z")
            .WithViewBox(new Rect(0, 0, 16, 18))
            .WithMirroredWhenRightToLeft();

        protected override Node Build() => Row(
            Column(Text("Left to right").TextStyle(FluentTextStyles.Caption), Icon(Pointer).Width(32).Height(36)).Gap(6).Direction(LayoutDirection.LeftToRight),
            Column(Text("Right to left").TextStyle(FluentTextStyles.Caption), Icon(Pointer).Width(32).Height(36)).Gap(6).Direction(LayoutDirection.RightToLeft))
            .Gap(32);
    }

    [Example]
    public sealed partial class Chart : Component
    {
        private const int Count = 17;

        [State] public partial double Phase { get; set; }

        private double ValueAt(int i) => 0.5 + 0.35 * Math.Sin((i + Phase) * 0.6) + 0.1 * Math.Cos(i * 1.7);

        protected override Node Build() => Column(
            Canvas(Draw)
                .Height(160)
                .AlignSelf(Align.Stretch)
                .Padding(12, 8)
                .Background(FluentColors.CardBackgroundFillColorDefault)
                .Border(1, FluentColors.CardStrokeColorDefault)
                .CornerRadius(FluentMetrics.OverlayCornerRadius)
                .AccessibleName("A line chart of sample data")
                .TestId("paths-chart-canvas"),
            Slider(() => Phase, v => Phase = v, 0, 10, 0.1).Width(320).AccessibleName("Phase"))
            .Gap(12)
            .AlignItems(Align.Stretch);

        // Runs when the canvas paints: again when Phase (read through ValueAt) changes, or when the theme does, since every
        // colour is a token resolved here. Positions go through FromStart, so the chart runs from the right in
        // right-to-left layout.
        private void Draw(CanvasContext c)
        {
            const float labels = 28;
            float width = c.Size.Width - labels, height = c.Size.Height - 16;
            if (width <= 0 || height <= 0)
                return;

            Color grid = c.Resolve(FluentColors.ControlStrokeColorDefault);
            Color secondary = c.Resolve(FluentColors.TextFillColorSecondary);
            for (int line = 0; line <= 4; line++)
            {
                float y = height * line / 4;
                c.DrawLine(new Point(c.FromStart(labels), y), new Point(c.FromStart(labels + width), y), grid);
                string label = FormattableString.Invariant($"{100 - line * 25}");
                Size size = c.MeasureText(label, 11);
                float x = c.IsRightToLeft ? c.FromStart(labels) + 4 : labels - 4 - size.Width;
                c.DrawText(label, new Point(x, y - size.Height / 2), secondary, 11);
            }

            Span<Point> points = stackalloc Point[Count];
            for (int i = 0; i < Count; i++)
                points[i] = new Point(c.FromStart(labels + width * i / (Count - 1)), (float)(height * (1 - ValueAt(i))));

            PathBuilder area = c.NewPath().MoveTo(points[0].X, height);
            foreach (Point point in points)
                area.LineTo(point.X, point.Y);
            area.LineTo(points[^1].X, height).Close();
            c.FillPath(area, c.Resolve(FluentColors.AccentFillColorDefault).WithAlpha(0.16f));

            Color accent = c.Resolve(FluentColors.AccentFillColorDefault);
            c.StrokePolyline(points, accent, 2);
            for (int i = 0; i < Count; i += 4)
                c.FillCircle(points[i], 3.5f, accent);
        }
    }
}
