using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Layers blended with what is behind them (<see cref="BlendMode"/>): the software renderer against the W3C formulas
/// written out here, a plain layer for <see cref="BlendMode.Normal"/>, opacity, what a paint sink receives, and a steady
/// frame that allocates nothing.
/// </summary>
[TestClass]
public sealed class BlendModeTests
{
    private const int Cell = 16;
    private const int Columns = 4, Rows = 3;

    // Two backdrop/source colour pairs, each with source alpha 1 and 0.5 (the columns), over backdrop alpha 1, 0.5 and 0 (the rows).
    private static readonly double[][] s_backdrops = [[0.2, 0.6, 0.9], [0.9, 0.5, 0.1]];
    private static readonly double[][] s_sources = [[0.7, 0.35, 0.15], [0.3, 0.8, 0.6]];
    private static readonly double[] s_sourceAlphas = [1, 0.5];
    private static readonly double[] s_backdropAlphas = [1, 0.5, 0];

    [TestMethod]
    public void EachModeOverAKnownBackdropMatchesTheW3cFormulas()
    {
        using var software = new SoftwareRenderer();
        for (int m = 0; m <= (int)BlendMode.HardMix; m++)
        {
            if (m == (int)BlendMode.PlusLighter)
                continue; // Not a W3C mode; tested below.
            var mode = (BlendMode)m;
            byte[] pixels = Render(software, mode, 1);
            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    double[] expected = Reference(mode, s_backdrops[col / 2], s_backdropAlphas[row], s_sources[col / 2], s_sourceAlphas[col % 2], 1);
                    AssertPixel(pixels, col, row, expected, $"mode {m}, column {col}, row {row}");
                }
            }
        }
    }

    [TestMethod]
    public void PlusLighterAddsPremultipliedColoursAndAlphaUpToOne()
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = Render(software, BlendMode.PlusLighter, 1);
        for (int row = 0; row < Rows; row++)
        {
            for (int col = 0; col < Columns; col++)
            {
                double ab = s_backdropAlphas[row], asrc = s_sourceAlphas[col % 2];
                double[] cb = s_backdrops[col / 2], cs = s_sources[col / 2];
                double[] expected =
                [
                    Math.Min(1, cs[0] * asrc + cb[0] * ab), Math.Min(1, cs[1] * asrc + cb[1] * ab),
                    Math.Min(1, cs[2] * asrc + cb[2] * ab), Math.Min(1, asrc + ab),
                ];
                AssertPixel(pixels, col, row, expected, $"plus-lighter, column {col}, row {row}");
            }
        }
    }

    [TestMethod]
    public void ASinkReceivesPlusLighterAsABlendMode()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new BlendNode(BlendMode.PlusLighter, 1));
        StringAssert.Contains(ui.Window.RecordingSink!.Describe(), $"blend={(int)BlendMode.PlusLighter}");
    }

    [TestMethod]
    public void OpacityScalesTheBlendedResult()
    {
        using var software = new SoftwareRenderer();
        byte[] pixels = Render(software, BlendMode.Multiply, 0.5f);
        for (int row = 0; row < Rows; row++)
        {
            for (int col = 0; col < Columns; col++)
            {
                double[] expected = Reference(BlendMode.Multiply, s_backdrops[col / 2], s_backdropAlphas[row], s_sources[col / 2], s_sourceAlphas[col % 2], 0.5);
                AssertPixel(pixels, col, row, expected, $"column {col}, row {row}");
            }
        }
    }

    [TestMethod]
    public void NormalIsAPlainLayer()
    {
        using var software = new SoftwareRenderer();
        byte[] blended = Render(software, BlendMode.Normal, 0.75f);
        byte[] plain = Render(software, null, 0.75f);
        CollectionAssert.AreEqual(plain, blended);
    }

    [TestMethod]
    public void ASinkReceivesTheModeAndNoEffectPasses()
    {
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new BlendNode(BlendMode.Overlay, 1));
        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, $"blend={(int)BlendMode.Overlay}");
        Assert.IsFalse(dump.Contains("passes=", StringComparison.Ordinal));

        using var plain = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new BlendNode(BlendMode.Normal, 1));
        string plainDump = plain.Window.RecordingSink!.Describe();
        StringAssert.Contains(plainDump, "PushLayer");
        Assert.IsFalse(plainDump.Contains("blend=", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ASteadyFrameOfBlendedLayersAllocatesNothing()
    {
        BlendNode node = null!;
        using var ui = Harness.Open(() => node = new BlendNode(BlendMode.SoftLight, 0.8f), Cell * Columns, Cell * Rows);
        Allocations.AssertNone(20, i =>
        {
            node.Phase = i;
            ui.Window.Frame();
        });
    }

    private static byte[] Render(SoftwareRenderer software, BlendMode? mode, float opacity)
    {
        using var ui = Harness.Open(() => new BlendNode(mode, opacity), Cell * Columns, Cell * Rows);
        byte[] pixels = new byte[Cell * Columns * Cell * Rows * 4];
        software.RenderToPixels(ui.Scene, new PixelSize(Cell * Columns, Cell * Rows), Color.Transparent, pixels);
        return pixels;
    }

    private static void AssertPixel(byte[] pixels, int col, int row, double[] expected, string what)
    {
        int i = ((row * Cell + Cell / 2) * Cell * Columns + col * Cell + Cell / 2) * 4;
        for (int c = 0; c < 4; c++)
        {
            double actual = pixels[i + c] / 255.0;
            Assert.IsLessThanOrEqualTo(2.5 / 255, Math.Abs(actual - expected[c]),
                $"{what}: channel {c} is {actual:F3}, the W3C formula gives {expected[c]:F3}");
        }
    }

    // ---- The W3C "Compositing and Blending Level 1" formulas, in double precision, premultiplied result. -------------

    private static double[] Reference(BlendMode mode, double[] cb, double ab, double[] cs, double asrc, double opacity)
    {
        double[] b = Blend(mode, cb, cs);
        double[] result = new double[4];
        for (int c = 0; c < 3; c++)
        {
            // co = cs·(1−αb) + cb·(1−αs) + αs·αb·B, as αs·cs·(1−αb) + (1−αs)·αb·cb + αs·αb·B in premultiplied terms, after
            // the whole layer is scaled by the opacity.
            double layer = asrc * (1 - ab) * cs[c] + asrc * ab * b[c];
            result[c] = opacity * layer + (1 - opacity * asrc) * ab * cb[c];
        }

        result[3] = opacity * asrc + (1 - opacity * asrc) * ab;
        return result;
    }

    private static double[] Blend(BlendMode mode, double[] cb, double[] cs)
    {
        switch (mode)
        {
            case BlendMode.Normal: return cs;
            case BlendMode.Multiply: return Each(cb, cs, (b, s) => b * s);
            case BlendMode.Screen: return Each(cb, cs, Screen);
            case BlendMode.Overlay: return Each(cb, cs, (b, s) => HardLight(s, b));
            case BlendMode.Darken: return Each(cb, cs, Math.Min);
            case BlendMode.Lighten: return Each(cb, cs, Math.Max);
            case BlendMode.ColorDodge: return Each(cb, cs, (b, s) => b == 0 ? 0 : s == 1 ? 1 : Math.Min(1, b / (1 - s)));
            case BlendMode.ColorBurn: return Each(cb, cs, (b, s) => b == 1 ? 1 : s == 0 ? 0 : 1 - Math.Min(1, (1 - b) / s));
            case BlendMode.HardLight: return Each(cb, cs, HardLight);
            case BlendMode.SoftLight: return Each(cb, cs, SoftLight);
            case BlendMode.Difference: return Each(cb, cs, (b, s) => Math.Abs(b - s));
            case BlendMode.Exclusion: return Each(cb, cs, (b, s) => b + s - 2 * b * s);
            case BlendMode.Hue: return SetLum(SetSat(cs, Sat(cb)), Lum(cb));
            case BlendMode.Saturation: return SetLum(SetSat(cb, Sat(cs)), Lum(cb));
            case BlendMode.Color: return SetLum(cs, Lum(cb));
            case BlendMode.Luminosity: return SetLum(cb, Lum(cs));
            case BlendMode.HardMix: return Each(cb, cs, (b, s) => b + s >= 1 ? 1 : 0);
            default: throw new ArgumentOutOfRangeException(nameof(mode));
        }
    }

    private static double[] Each(double[] cb, double[] cs, Func<double, double, double> f) =>
        [f(cb[0], cs[0]), f(cb[1], cs[1]), f(cb[2], cs[2])];

    private static double Screen(double b, double s) => b + s - b * s;

    private static double HardLight(double b, double s) => s <= 0.5 ? b * 2 * s : Screen(b, 2 * s - 1);

    private static double SoftLight(double b, double s)
    {
        if (s <= 0.5)
            return b - (1 - 2 * s) * b * (1 - b);
        double d = b <= 0.25 ? ((16 * b - 12) * b + 4) * b : Math.Sqrt(b);
        return b + (2 * s - 1) * (d - b);
    }

    private static double Lum(double[] c) => 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2];

    private static double Sat(double[] c) => Math.Max(c[0], Math.Max(c[1], c[2])) - Math.Min(c[0], Math.Min(c[1], c[2]));

    private static double[] ClipColor(double[] c)
    {
        double l = Lum(c), n = Math.Min(c[0], Math.Min(c[1], c[2])), x = Math.Max(c[0], Math.Max(c[1], c[2]));
        double[] r = [c[0], c[1], c[2]];
        if (n < 0)
            for (int i = 0; i < 3; i++)
                r[i] = l + (r[i] - l) * l / (l - n);
        if (x > 1)
            for (int i = 0; i < 3; i++)
                r[i] = l + (r[i] - l) * (1 - l) / (x - l);
        return r;
    }

    private static double[] SetLum(double[] c, double l)
    {
        double d = l - Lum(c);
        return ClipColor([c[0] + d, c[1] + d, c[2] + d]);
    }

    private static double[] SetSat(double[] c, double s)
    {
        int max = 0, min = 0;
        for (int i = 1; i < 3; i++)
        {
            if (c[i] > c[max])
                max = i;
            if (c[i] < c[min])
                min = i;
        }

        double[] r = [0, 0, 0];
        if (c[max] > c[min])
        {
            int mid = 3 - max - min;
            r[mid] = (c[mid] - c[min]) * s / (c[max] - c[min]);
            r[max] = s;
        }

        return r;
    }

    /// <summary>Paints a grid of backdrop cells, each with a blended layer of one source colour over it.</summary>
    private sealed class BlendNode(BlendMode? mode, float opacity) : Node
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
                    double[] cb = s_backdrops[col / 2], cs = s_sources[col / 2];
                    float ab = (float)s_backdropAlphas[row];
                    if (ab > 0)
                        context.FillRect(cell, new Color((float)cb[0], (float)cb[1], (float)cb[2], ab));
                    if (mode is { } m)
                        context.PushLayer(cell, m, opacity);
                    else
                        context.PushLayer(cell, default(CornerRadii), opacity);
                    context.FillRect(cell, new Color((float)cs[0], (float)cs[1], (float)cs[2], (float)s_sourceAlphas[col % 2]));
                    context.PopLayer();
                }
            }
        }
    }
}
