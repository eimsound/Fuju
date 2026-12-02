using Fuju.Graphics;

namespace Fuju.Tests.ControlPixels;

/// <summary>
/// Colour paths on a 16 by 16 view box, by name, for the renderers' path tests: stacked translucent paints over an
/// even-odd ring, linear and elliptical radial gradients, a gradient of more stops than one draw reads, and a drop shadow.
/// </summary>
internal static class ColorPathSamples
{
    private static readonly VectorPath Box = VectorPath.Parse("M1 1 H15 V15 H1 Z");

    /// <summary>Each path and its name.</summary>
    internal static readonly (string Name, VectorPath Path)[] All =
    [
        ("Stacked", Stacked()), ("Linear", Linear()), ("Radial", Radial()), ("ManyStops", ManyStops()), ("Shadow", Shadow()),
    ];

    private static VectorPath Stacked() => new ColorPathBuilder { ViewBox = new Rect(0, 0, 16, 16), MirroredWhenRightToLeft = true }
        .Add(VectorPath.Parse("M2 2 H14 V14 H2 Z M5 5 V11 H11 V5 Z", FillRule.EvenOdd), VectorPaint.Solid(Color.Rgb(200, 40, 20)))
        .Add(VectorPath.Parse("M0.5 0.5 H8.3 V15.7 H0.5 Z"), VectorPaint.Solid(Color.Rgb(0, 100, 200)), VectorPaint.Solid(Color.Rgba(255, 255, 255, 128)))
        .ToPath();

    private static VectorPath Linear() => new ColorPathBuilder { ViewBox = new Rect(0, 0, 16, 16), MirroredWhenRightToLeft = true }
        .Add(Box, VectorPaint.LinearGradient(new Point(1, 3), new Point(15, 13),
            new GradientStop(0, Color.Rgb(255, 0, 0)), new GradientStop(0.4f, Color.Rgba(40, 200, 60, 160)), new GradientStop(1, Color.Rgb(0, 0, 255))))
        .ToPath();

    private static VectorPath Radial() => new ColorPathBuilder { ViewBox = new Rect(0, 0, 16, 16) }
        .Add(VectorPath.Parse("M8 1 A7 7 0 1 1 7.99 1 Z"), VectorPaint.RadialGradient(6, 1.5f, -0.8f, 3, 8, 7,
            new GradientStop(0, Color.Rgb(255, 255, 255)), new GradientStop(0.6f, Color.Rgb(250, 180, 20)), new GradientStop(1, Color.Rgba(120, 0, 0, 90))))
        .ToPath();

    private static VectorPath ManyStops()
    {
        var stops = new GradientStop[21];
        for (int i = 0; i < stops.Length; i++)
            stops[i] = new GradientStop(i / 20f, i % 2 == 0 ? Color.Rgb(20, 20, 220) : Color.Rgb(240, 220, 40));
        return new ColorPathBuilder { ViewBox = new Rect(0, 0, 16, 16) }.Add(Box, VectorPaint.LinearGradient(new Point(1, 1), new Point(15, 1), stops)).ToPath();
    }

    /// <summary>
    /// A square filled with a linear gradient casting a blue drop shadow 1 unit down, blurred by 1 unit, in the encoding
    /// of <see cref="VectorPath.FromEncodedColor(ReadOnlySpan{byte}, float, bool)"/>.
    /// </summary>
    private static VectorPath Shadow()
    {
        var bytes = new List<byte>();
        void Put(uint v)
        {
            do
            {
                uint group = v & 31;
                v >>= 5;
                if (v != 0)
                    group |= 32;
                bytes.Add((byte)(63 + group));
            } while (v != 0);
        }

        static uint Zig(long v) => (uint)((v << 1) ^ (v >> 63));

        // 1 shape (even-odd and a drop shadow), a linear gradient, M 4 4 H 12 V 12 H 4 Z.
        Put(1024); Put(1); Put(3); Put(5); Put(1);
        Put(Zig(0)); Put(Zig(1024)); Put(1024); Put(0); Put(0); Put(255); Put(180);
        Put(1); Put(255); Put(Zig(4 * 1024)); Put(Zig(4 * 1024)); Put(Zig(12 * 1024)); Put(Zig(12 * 1024));
        Put(2); Put(0); Put(255); Put(0); Put(0); Put(255); Put(65535); Put(255); Put(255); Put(0); Put(255);
        bytes.Add(63 + 0); bytes.Add(63 + 1); bytes.Add(63 + 1); bytes.Add(63 + 1); bytes.Add(63 + 4);
        long px = 0, py = 0;
        foreach ((int x, int y) in new[] { (4, 4), (12, 4), (12, 12), (4, 12) })
        {
            long qx = x * 1024L, qy = y * 1024L;
            Put(Zig(qx - px));
            Put(Zig(qy - py));
            px = qx;
            py = qy;
        }

        return VectorPath.FromEncodedColor(bytes.ToArray(), 16);
    }
}
