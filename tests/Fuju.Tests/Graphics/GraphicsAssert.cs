using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Typography;

namespace Fuju.Tests.Graphics;

internal static class GraphicsAssert
{
    public static void Bounds(Rect expected, Rect actual)
    {
        const float tolerance = 0.001f;
        Assert.AreEqual(expected.X, actual.X, tolerance);
        Assert.AreEqual(expected.Y, actual.Y, tolerance);
        Assert.AreEqual(expected.Width, actual.Width, tolerance);
        Assert.AreEqual(expected.Height, actual.Height, tolerance);
    }

    // The test font's outline is a rectangle above the baseline.
    public static void Glyph(Scene scene, int index, FontId font, float size, Point baseline, AffineTransform transform)
    {
        float ascent = TestTextSystem.AscentRatio * size;
        var outline = new Rect(baseline.X, baseline.Y - ascent, TestTextSystem.Advance(font, size), ascent);
        ClipRect clip = scene.Clips[(int)scene.PathFills[index].Clip];
        Bounds(transform.MapBounds(outline), clip.Transform.Map(ScenePaths.Ink(scene, index)));
    }
}
