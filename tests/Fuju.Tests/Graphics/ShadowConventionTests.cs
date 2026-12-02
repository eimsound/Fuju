using System.Globalization;
using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Imaging;

namespace Fuju.Tests.Graphics;

/// <summary>
/// The elevation shadows' blur against rendered composition drop shadows: the edge profiles captured on Windows
/// (tests/data/shadows) and the scene's shadow, drawn by the software renderer with the
/// standard deviation the theme's blur radius maps to (<see cref="Fuju.Styling.StylePainter.CssBlurOf"/>).
/// </summary>
[TestClass]
public sealed class ShadowConventionTests
{
    private const int Size = 240;
    private const int Square = 120;

    /// <summary>Composition's drop shadow peaks at this fraction of its colour's opacity (fitted at radii 9 to 33).</summary>
    private const float CompositionPeak = 0.915f;

    private static Dictionary<float, float[]> References()
    {
        var profiles = new Dictionary<float, float[]>();
        foreach (string line in File.ReadAllLines(Path.Combine(PngTestSupport.DataDirectory, "shadows", "composition-dropshadow-profiles.txt")))
        {
            string[] parts = line.Split(':');
            profiles[float.Parse(parts[0], CultureInfo.InvariantCulture)] = parts[1]
                .Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        }

        return profiles;
    }

    /// <summary>The mean of the four edge profiles outward from the middle of each side, as fit.py takes them.</summary>
    private static float[] Profile(byte[] rgba)
    {
        int lo = (Size - Square) / 2, hi = lo + Square, mid = Size / 2;
        var values = new float[lo];
        for (int d = 0; d < lo; d++)
        {
            float sum = Grey(rgba, lo - 1 - d, mid) + Grey(rgba, hi + d, mid) + Grey(rgba, mid, lo - 1 - d) + Grey(rgba, mid, hi + d);
            values[d] = sum / 4;
        }

        return values;
    }

    private static float Grey(byte[] rgba, int x, int y) => rgba[((y * Size) + x) * 4 + 1];

    private static float[] Render(float sigma, float opacity)
    {
        var scene = new Scene();
        var box = new Rect((Size - Square) / 2, (Size - Square) / 2, Square, Square);
        scene.Add(new ShadowPrimitive { Bounds = box, ShapeBounds = box, Color = new Color(0, 0, 0, opacity), Sigma = sigma });
        scene.Add(new Quad { Bounds = box, Background = new Color(0, 0, 0, 1) });
        scene.Finish();
        using var renderer = new SoftwareRenderer();
        byte[] rgba = new byte[Size * Size * 4];
        renderer.RenderToPixels(scene, new PixelSize(Size, Size), new Color(1, 1, 1, 1), rgba);
        return Profile(rgba);
    }

    private static float Largest(float[] a, float[] b) => a.Zip(b, (x, y) => MathF.Abs(x - y)).Max();

    [TestMethod]
    [DataRow(9f)]
    [DataRow(17f)]
    [DataRow(33f)]
    public void TheShadowOfABlurRadiusMatchesARenderedCompositionDropShadow(float radius)
    {
        float[] reference = References()[radius];

        // What an elevation shadow of this blur radius draws at scale 1: PaintContext.DrawShadow takes half the CSS blur.
        float sigma = Fuju.Styling.StylePainter.CssBlurOf(radius) * 0.5f;
        Assert.AreEqual(radius / 3, sigma, 1e-4f, "a third of the radius");
        float difference = Largest(Render(sigma, CompositionPeak), reference);
        Assert.IsTrue(difference <= 3, $"radius {radius}: the profile is {difference:0.0} levels from composition's");

        // The CSS convention this replaced (sigma = radius / 2) is far off: the test tells them apart.
        Assert.IsTrue(Largest(Render(radius / 2, CompositionPeak), reference) > 8, "radius / 2 does not match");
    }
}
