using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Layers composited with what is behind them by an operator (<see cref="LayerOperator"/>): the software renderer against
/// the Porter-Duff and luma formulas written out here, the replacement of the backdrop inside the layer's bounds, opacity,
/// a track matte and combined masks built as <see cref="LayerOperator"/> describes, what a paint sink receives, and a
/// steady frame that allocates nothing.
/// </summary>
[TestClass]
public sealed class LayerOperatorTests
{
    private const int Cell = 16;
    private const int Columns = 2, Rows = 3;

    private static readonly double[] s_backdrop = [0.2, 0.6, 0.9];
    private static readonly double[] s_source = [0.7, 0.35, 0.15];
    private static readonly double[] s_sourceAlphas = [1, 0.5];
    private static readonly double[] s_backdropAlphas = [1, 0.5, 0];

    [TestMethod]
    public void EachOperatorOverAKnownBackdropMatchesItsFormula()
    {
        using var software = new SoftwareRenderer();
        for (int o = 0; o <= (int)LayerOperator.Plus; o++)
        {
            var op = (LayerOperator)o;
            byte[] pixels = Render(software, Cell * Columns, Cell * Rows, () => new GridNode(op, 1));
            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    double[] expected = Reference(op, Premultiply(s_backdrop, s_backdropAlphas[row]), Premultiply(s_source, s_sourceAlphas[col]));
                    AssertPixel(pixels, Cell * Columns, col * Cell + Cell / 2, row * Cell + Cell / 2, expected, $"operator {op}, column {col}, row {row}");
                }
            }
        }
    }

    [TestMethod]
    public void TheResultReplacesTheBackdropWhereTheContentIsAbsent()
    {
        // The content covers the left half of the layer only: SourceIn leaves nothing of the backdrop on the right half,
        // and nothing outside the layer's bounds is touched.
        using var software = new SoftwareRenderer();
        byte[] pixels = Render(software, Cell * 3, Cell, () => new PaintNode(Cell * 3, Cell, context =>
        {
            context.FillRect(new Rect(0, 0, Cell * 3, Cell), new Color(0.2f, 0.6f, 0.9f, 1));
            context.PushLayer(new Rect(Cell, 0, Cell, Cell), LayerOperator.SourceIn);
            context.FillRect(new Rect(Cell, 0, Cell / 2, Cell), new Color(1, 0, 0, 1));
            context.PopLayer();
        }));
        AssertPixel(pixels, Cell * 3, 4, 8, Premultiply(s_backdrop, 1), "left of the layer");
        AssertPixel(pixels, Cell * 3, Cell + 4, 8, [1, 0, 0, 1], "content inside the layer");
        AssertPixel(pixels, Cell * 3, Cell + 12, 8, [0, 0, 0, 0], "inside the layer, no content");
        AssertPixel(pixels, Cell * 3, Cell * 2 + 8, 8, Premultiply(s_backdrop, 1), "right of the layer");
    }

    [TestMethod]
    public void OpacityMixesTheResultWithTheBackdrop()
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = Render(software, Cell * Columns, Cell * Rows, () => new GridNode(LayerOperator.SourceIn, 0.4f));
        for (int row = 0; row < Rows; row++)
        {
            for (int col = 0; col < Columns; col++)
            {
                double[] d = Premultiply(s_backdrop, s_backdropAlphas[row]);
                double[] s = Premultiply(s_source, s_sourceAlphas[col]);
                double[] result = Reference(LayerOperator.SourceIn, d, s);
                double[] expected = new double[4];
                for (int c = 0; c < 4; c++)
                    expected[c] = d[c] + (result[c] - d[c]) * 0.4;
                AssertPixel(pixels, Cell * Columns, col * Cell + Cell / 2, row * Cell + Cell / 2, expected, $"column {col}, row {row}");
            }
        }
    }

    [TestMethod]
    public void AnAlphaMatteShowsTheContentWhereTheMatteIsAndHidesTheMatte()
    {
        // Left half matted (opaque), right half not: in = content on the left; out = content on the right.
        using var software = new SoftwareRenderer();
        foreach ((LayerOperator op, bool leftShown) in new[] { (LayerOperator.SourceIn, true), (LayerOperator.SourceOut, false) })
        {
            byte[] pixels = Render(software, Cell, Cell, () => new PaintNode(Cell, Cell, context =>
            {
                context.FillRect(new Rect(0, 0, Cell, Cell), new Color(0, 0, 1, 1));
                context.PushLayer();
                context.FillRect(new Rect(0, 0, Cell / 2, Cell), new Color(0, 1, 0, 1)); // the matte
                context.PushLayer(new Rect(0, 0, Cell, Cell), op);
                context.FillRect(new Rect(0, 0, Cell, Cell), new Color(1, 0, 0, 1));
                context.PopLayer();
                context.PopLayer();
            }));
            double[] red = [1, 0, 0, 1], blue = [0, 0, 1, 1];
            AssertPixel(pixels, Cell, 4, 8, leftShown ? red : blue, $"{op}, matte side");
            AssertPixel(pixels, Cell, 12, 8, leftShown ? blue : red, $"{op}, other side");
        }
    }

    [TestMethod]
    public void ALumaMatteScalesTheContentByTheMattesLuminance()
    {
        using var software = new SoftwareRenderer();
        foreach ((LayerOperator op, bool inverted) in new[] { (LayerOperator.LumaIn, false), (LayerOperator.LumaOut, true) })
        {
            byte[] pixels = Render(software, Cell, Cell, () => new PaintNode(Cell, Cell, context =>
            {
                context.FillRect(new Rect(0, 0, Cell, Cell), new Color(0, 0, 1, 1));
                context.PushLayer();
                context.FillRect(new Rect(0, 0, Cell / 2, Cell), new Color(0.5f, 0.5f, 0.5f, 1)); // the matte: luma 0.5 on the left, none on the right
                context.PushLayer(new Rect(0, 0, Cell, Cell), op);
                context.FillRect(new Rect(0, 0, Cell, Cell), new Color(1, 0, 0, 1));
                context.PopLayer();
                context.PopLayer();
            }));
            // The group's result is the content scaled by the matte's luma (0.5 left, 0 right; inverted: 0.5 and 1), over blue.
            double left = 0.5, right = inverted ? 1 : 0;
            AssertPixel(pixels, Cell, 4, 8, [left, 0, 1 - left, 1], $"{op}, left");
            AssertPixel(pixels, Cell, 12, 8, [right, 0, 1 - right, 1], $"{op}, right");
        }
    }

    [TestMethod]
    public void MasksCombineBySubtractionAndIntersection()
    {
        // Mask A covers x 0..12; subtracting B (8..16) leaves 0..8; intersecting with B leaves 8..12. The result mattes red.
        using var software = new SoftwareRenderer();
        foreach ((LayerOperator op, int from, int to) in new[] { (LayerOperator.DestinationOut, 0, 8), (LayerOperator.DestinationIn, 8, 12) })
        {
            byte[] pixels = Render(software, Cell, Cell, () => new PaintNode(Cell, Cell, context =>
            {
                context.PushLayer();
                context.FillRect(new Rect(0, 0, 12, Cell), new Color(0, 0, 0, 1)); // mask A
                context.PushLayer(new Rect(0, 0, Cell, Cell), op);
                context.FillRect(new Rect(8, 0, 8, Cell), new Color(0, 0, 0, 1)); // mask B
                context.PopLayer();
                context.PushLayer(new Rect(0, 0, Cell, Cell), LayerOperator.SourceIn);
                context.FillRect(new Rect(0, 0, Cell, Cell), new Color(1, 0, 0, 1));
                context.PopLayer();
                context.PopLayer();
            }));
            for (int x = 0; x < Cell; x++)
            {
                double[] expected = x >= from && x < to ? [1, 0, 0, 1] : [0, 0, 0, 0];
                AssertPixel(pixels, Cell, x, 8, expected, $"{op}, column {x}");
            }
        }
    }

    [TestMethod]
    public void MasksCombineByTheirMaximumAndMinimum()
    {
        // Mask A covers x 0..12, mask B 8..16, B at half alpha: lighten takes the larger alpha everywhere (1 on 0..12,
        // 0.5 on 12..16); darken takes the smaller (0.5 on 8..12, 0 elsewhere).
        using var software = new SoftwareRenderer();
        foreach ((LayerOperator op, Func<int, double> alpha) in new (LayerOperator, Func<int, double>)[]
        {
            (LayerOperator.Maximum, x => x < 12 ? 1 : 0.5),
            (LayerOperator.Minimum, x => x is >= 8 and < 12 ? 0.5 : 0),
        })
        {
            byte[] pixels = Render(software, Cell, Cell, () => new PaintNode(Cell, Cell, context =>
            {
                context.PushLayer();
                context.FillRect(new Rect(0, 0, 12, Cell), new Color(0, 0, 0, 1));
                context.PushLayer(new Rect(0, 0, Cell, Cell), op);
                context.FillRect(new Rect(8, 0, 8, Cell), new Color(0, 0, 0, 0.5f));
                context.PopLayer();
                context.PushLayer(new Rect(0, 0, Cell, Cell), LayerOperator.SourceIn);
                context.FillRect(new Rect(0, 0, Cell, Cell), new Color(1, 0, 0, 1));
                context.PopLayer();
                context.PopLayer();
            }));
            for (int x = 0; x < Cell; x++)
            {
                double a = alpha(x);
                AssertPixel(pixels, Cell, x, 8, [a, 0, 0, a], $"{op}, column {x}");
            }
        }
    }

    [TestMethod]
    public void AMaskGroupBlurredAsALayerFeathersItsMatte()
    {
        // The mask (x 16..48 of 64) is drawn in a layer whose effect chain blurs its content; used as the matte of
        // red content by SourceIn, its edges are ramps across the blur's reach, not steps.
        using var software = new SoftwareRenderer();
        EffectPass[] feather = [EffectPass.Blur(4, EffectSource.Content), EffectPass.Composite(EffectSource.Previous, EffectSource.Backdrop)];
        byte[] pixels = Render(software, 64, 16, () => new PaintNode(64, 16, context =>
        {
            context.PushLayer();
            context.PushLayer(new Rect(0, 0, 64, 16), default, feather);
            context.FillRect(new Rect(16, 0, 32, 16), new Color(0, 0, 0, 1));
            context.PopLayer();
            context.PushLayer(new Rect(0, 0, 64, 16), LayerOperator.SourceIn);
            context.FillRect(new Rect(0, 0, 64, 16), new Color(1, 0, 0, 1));
            context.PopLayer();
            context.PopLayer();
        }));
        double[] alphas = new double[64];
        for (int x = 0; x < 64; x++)
            alphas[x] = pixels[(8 * 64 + x) * 4 + 3] / 255.0;
        Assert.IsGreaterThan(0.95, alphas[32], "Well inside the mask.");
        Assert.IsLessThan(0.05, alphas[2], "Well outside the mask.");
        Assert.IsLessThan(0.05, alphas[61], "Well outside the mask.");
        int between = 0;
        for (int x = 4; x < 28; x++)
        {
            if (alphas[x] is > 0.05 and < 0.95)
                between++;
            Assert.IsGreaterThanOrEqualTo(alphas[x - 1] - 2.0 / 255, alphas[x], "The left edge rises monotonically.");
        }

        Assert.IsGreaterThanOrEqualTo(6, between, "The edge is a ramp of several pixels, not a step.");
        Assert.IsTrue(alphas[15] is > 0.3 and < 0.7 && alphas[16] is > 0.3 and < 0.7, $"The edge is half covered at the mask's boundary: {alphas[15]:F2}, {alphas[16]:F2}.");
    }

    [TestMethod]
    public void ASinkReceivesTheOperatorAndNoEffectPasses()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new GridNode(LayerOperator.Xor, 1));
        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, $"operator={(int)LayerOperator.Xor}");
        Assert.IsFalse(dump.Contains("passes=", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ASteadyFrameOfOperatorLayersAllocatesNothing()
    {
        GridNode node = null!;
        using var ui = Harness.Open(() => node = new GridNode(LayerOperator.LumaIn, 0.8f), Cell * Columns, Cell * Rows);
        Allocations.AssertNone(20, i =>
        {
            node.Phase = i;
            ui.Window.Frame();
        });
    }

    private static byte[] Render(SoftwareRenderer software, int width, int height, Func<Node> create)
    {
        using var ui = Harness.Open(create, width, height);
        byte[] pixels = new byte[width * height * 4];
        software.RenderToPixels(ui.Scene, new PixelSize(width, height), Color.Transparent, pixels);
        return pixels;
    }

    private static void AssertPixel(byte[] pixels, int width, int x, int y, double[] expected, string what)
    {
        int i = (y * width + x) * 4;
        for (int c = 0; c < 4; c++)
        {
            double actual = pixels[i + c] / 255.0;
            Assert.IsLessThanOrEqualTo(2.5 / 255, Math.Abs(actual - expected[c]),
                $"{what}: channel {c} is {actual:F3}, the formula gives {expected[c]:F3}");
        }
    }

    private static double[] Premultiply(double[] c, double alpha) => [c[0] * alpha, c[1] * alpha, c[2] * alpha, alpha];

    // ---- The operators, in double precision, on premultiplied colours: d is what is behind the layer, s its content. ----

    private static double[] Reference(LayerOperator op, double[] d, double[] s)
    {
        double luma = 0.2126 * d[0] + 0.7152 * d[1] + 0.0722 * d[2];
        double[] result = new double[4];
        for (int c = 0; c < 4; c++)
        {
            double ad = d[3], asrc = s[3];
            result[c] = op switch
            {
                LayerOperator.SourceIn => s[c] * ad,
                LayerOperator.SourceOut => s[c] * (1 - ad),
                LayerOperator.SourceAtop => s[c] * ad + d[c] * (1 - asrc),
                LayerOperator.DestinationIn => d[c] * asrc,
                LayerOperator.DestinationOut => d[c] * (1 - asrc),
                LayerOperator.DestinationAtop => d[c] * asrc + s[c] * (1 - ad),
                LayerOperator.Xor => s[c] * (1 - ad) + d[c] * (1 - asrc),
                LayerOperator.LumaIn => s[c] * luma,
                LayerOperator.Maximum => Math.Max(s[c], d[c]),
                LayerOperator.Minimum => Math.Min(s[c], d[c]),
                LayerOperator.Plus => Math.Min(1, s[c] + d[c]),
                _ => s[c] * (1 - luma),
            };
        }

        return result;
    }

    private sealed class PaintNode(int width, int height, Action<PaintContext> paint) : Node
    {
        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(width, height));

        protected override void PaintContent(PaintContext context) => paint(context);
    }

    // A backdrop of three alphas (the rows) under a source of two (the columns), composited by one operator.
    private sealed class GridNode(LayerOperator op, float opacity) : Node
    {
        private int _phase;

        public int Phase
        {
            get => _phase;
            set
            {
                _phase = value;
                InvalidateOwnPaint();
            }
        }

        protected internal override Size MeasureContent(LayoutPass pass, in Constraints constraints, in Edges padding) =>
            constraints.Constrain(new Size(Cell * Columns, Cell * Rows));

        protected override void PaintContent(PaintContext context)
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    var cell = new Rect(col * Cell, row * Cell, Cell, Cell);
                    float ab = (float)s_backdropAlphas[row];
                    if (ab > 0)
                        context.FillRect(cell, new Color((float)s_backdrop[0], (float)s_backdrop[1], (float)s_backdrop[2], ab));
                    context.PushLayer(cell, op, opacity);
                    context.FillRect(cell, new Color((float)s_source[0], (float)s_source[1], (float)s_source[2], (float)s_sourceAlphas[col]));
                    context.PopLayer();
                }
            }
        }
    }
}
