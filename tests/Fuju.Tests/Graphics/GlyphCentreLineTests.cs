using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Graphics;

/// <summary>
/// The centre lines the check box and the expander animate (<c>Glyphs.CheckmarkLine</c>, <c>ChevronDownLine</c>),
/// which tools/icons/fluent-icons.cs derives from the official outlines: stroked as the animations stroke them, they
/// rasterise as the glyphs at rest do, so an animation's last moving frame is the glyph it settles on.
/// </summary>
[TestClass]
public sealed class GlyphCentreLineTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// The most a pixel may differ, in levels of 255: the official outlines draw each round end and join as cubic
    /// curves, the animation's strokes as their own arcs, and the two differ by a hair: one level at worst, measured at
    /// every size and scale here.
    /// </summary>
    private const int Tolerance = 1;

    private static readonly float[] Sizes = [12, 15, 16, 20, 32];
    private static readonly float[] Scales = [1, 1.5f, 2];

    private static VectorPath Stroked(ReadOnlySpan<float> line)
    {
        var builder = new PathBuilder();
        for (int i = 0; i + 3 < line.Length; i += 2)
            PathOutlines.AddCapsule(builder, line[i], line[i + 1], line[i + 2], line[i + 3], Glyphs.LineHalfWidth);
        return builder.ToPath();
    }

    private static int Worst(VectorPath expected, VectorPath actual, float deviceScale)
    {
        var rasterizer = new OutlineRasterizer();
        var transform = new OutlineTransform(deviceScale, 0, 0, deviceScale, 0, 0);
        GlyphBitmap a = Fuju.Tests.PathCoverage.ExactCoverage.Fill(rasterizer, expected, transform);
        GlyphBitmap b = Fuju.Tests.PathCoverage.ExactCoverage.Fill(rasterizer, actual, transform);
        int left = Math.Min(a.Left, b.Left), top = Math.Min(a.Top, b.Top);
        int right = Math.Max(a.Left + a.Width, b.Left + b.Width), bottom = Math.Max(a.Top + a.Height, b.Top + b.Height);
        int worst = 0;
        for (int y = top; y < bottom; y++)
            for (int x = left; x < right; x++)
                worst = Math.Max(worst, Math.Abs(At(a, x, y) - At(b, x, y)));
        return worst;

        static int At(GlyphBitmap m, int x, int y)
        {
            int mx = x - m.Left, my = y - m.Top;
            return mx >= 0 && my >= 0 && mx < m.Width && my < m.Height ? m.Coverage[my * m.Width + mx] : 0;
        }
    }

    [TestMethod]
    public void TheCheckMarksCentreLineStrokedIsTheCheckMark()
    {
        int worst = 0;
        foreach (float size in Sizes)
            foreach (float scale in Scales)
                worst = Math.Max(worst, Worst(Glyphs.Checkmark, Stroked(Glyphs.CheckmarkLine), size * scale / Glyphs.Checkmark.ViewBox.Width));
        TestContext.WriteLine($"check mark: worst {worst} levels");
        Assert.IsLessThanOrEqualTo(Tolerance, worst);
    }

    [TestMethod]
    public void TheChevronsCentreLineStrokedIsTheChevronAndTurnedIsTheOtherChevron()
    {
        ReadOnlySpan<float> down = Glyphs.ChevronDownLine;
        Point centre = Glyphs.ChevronTurnCentre;
        Span<float> up = stackalloc float[down.Length];
        for (int i = 0; i < down.Length; i += 2)
        {
            up[i] = 2 * centre.X - down[i];
            up[i + 1] = 2 * centre.Y - down[i + 1];
        }

        int worstDown = 0, worstUp = 0;
        foreach (float size in Sizes)
            foreach (float scale in Scales)
            {
                float s = size * scale / Glyphs.ChevronDown.ViewBox.Width;
                worstDown = Math.Max(worstDown, Worst(Glyphs.ChevronDown, Stroked(down), s));
                worstUp = Math.Max(worstUp, Worst(Glyphs.ChevronUp, Stroked(up), s));
            }

        TestContext.WriteLine($"chevron down: worst {worstDown} levels; turned, against chevron up: {worstUp}");
        Assert.IsLessThanOrEqualTo(Tolerance, worstDown);
        Assert.IsLessThanOrEqualTo(Tolerance, worstUp);
    }
}
