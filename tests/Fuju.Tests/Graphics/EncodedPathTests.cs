using Fuju.Graphics;
using Fuju.Typography;
using Fuju.Typography.Rasterization;

namespace Fuju.Tests.Graphics;

/// <summary>
/// <see cref="VectorPath.FromEncoded(ReadOnlySpan{byte}, float, bool)"/>, the form <c>Glyphs</c> and Fuju.Icons.Fluent
/// store icons in: decoding, layers filled apart and composited (in the rasteriser and through a window's mask cache),
/// alpha, and malformed data.
/// </summary>
[TestClass]
public sealed class EncodedPathTests
{
    /// <summary>The encoder of tools/icons/fluent-icons.cs: per layer an alpha and commands (M L Q C Z), coordinates in units of 1/precision.</summary>
    private static byte[] Encode(int precision, params (byte Alpha, (char Verb, float[] Points)[] Commands)[] layers)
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

        Put((uint)precision);
        Put((uint)layers.Length);
        foreach (var layer in layers)
        {
            Put(layer.Alpha);
            Put((uint)layer.Commands.Length);
        }

        foreach (var layer in layers)
            foreach (var c in layer.Commands)
                bytes.Add((byte)(63 + "MLQCZ".IndexOf(c.Verb)));
        long px = 0, py = 0;
        foreach (var layer in layers)
            foreach (var c in layer.Commands)
                for (int i = 0; i < c.Points.Length; i += 2)
                {
                    long x = (long)MathF.Round(c.Points[i] * precision), y = (long)MathF.Round(c.Points[i + 1] * precision);
                    Put((uint)(((x - px) << 1) ^ ((x - px) >> 63)));
                    Put((uint)(((y - py) << 1) ^ ((y - py) >> 63)));
                    px = x;
                    py = y;
                }

        return [.. bytes];
    }

    /// <summary>A square, clockwise or anticlockwise (with y down).</summary>
    private static (char, float[])[] Square(float x0, float y0, float x1, float y1, bool clockwise) => clockwise
        ? [('M', [x0, y0]), ('L', [x1, y0]), ('L', [x1, y1]), ('L', [x0, y1]), ('Z', [])]
        : [('M', [x0, y0]), ('L', [x0, y1]), ('L', [x1, y1]), ('L', [x1, y0]), ('Z', [])];

    private static int At(VectorPath path, int x, int y)
    {
        GlyphBitmap mask = Fuju.Tests.PathCoverage.ExactCoverage.Fill(path, new OutlineTransform(1, 0, 0, 1, 0, 0));
        int mx = x - mask.Left, my = y - mask.Top;
        return mx >= 0 && my >= 0 && mx < mask.Width && my < mask.Height ? mask.Coverage[my * mask.Width + mx] : 0;
    }

    [TestMethod]
    public void DecodesCommandsCoordinatesViewBoxAndMirroring()
    {
        byte[] data = Encode(1024, (255, [('M', [1, 2]), ('L', [10.5f, 2]), ('Q', [12, 4, 10.5f, 6]), ('C', [8, 7, 4, 7, 1, 6]), ('Z', [])]));
        Assert.IsTrue(data.All(b => b is >= 63 and <= 126), "every byte a printable ASCII character");
        VectorPath path = VectorPath.FromEncoded(data, 16, true);
        Assert.AreEqual(VectorPath.Parse("M1 2 L10.5 2 Q12 4 10.5 6 C8 7 4 7 1 6 Z"), path.WithViewBox(VectorPath.DefaultViewBox).WithMirroredWhenRightToLeft(false));
        Assert.AreEqual(new Rect(0, 0, 16, 16), path.ViewBox);
        Assert.IsTrue(path.MirroredWhenRightToLeft);
        Assert.AreEqual(new Rect(0, 0, 17, 16), VectorPath.FromEncoded(data, new Rect(0, 0, 17, 16)).ViewBox);
        Assert.AreEqual(1, path.LayerCount);
        Assert.IsFalse(path.HasLayers);
    }

    [TestMethod]
    public void LayersAreFilledApartSoOppositeWindingsDoNotCancel()
    {
        // Two overlapping squares wound opposite ways: in one fill under the non-zero rule the overlap is a hole.
        var outer = Square(0, 0, 10, 10, clockwise: true);
        var inner = Square(3, 3, 7, 7, clockwise: false);
        VectorPath oneFill = VectorPath.FromEncoded(Encode(1024, (255, [.. outer, .. inner])), 16);
        VectorPath layered = VectorPath.FromEncoded(Encode(1024, (255, outer), (255, inner)), 16);
        Assert.AreEqual(0, At(oneFill, 5, 5), "one fill: a hole");
        Assert.AreEqual(255, At(layered, 5, 5), "layers: the overlap stays filled");
        Assert.AreEqual(255, At(layered, 1, 1));
        Assert.AreEqual(2, layered.LayerCount);
        Assert.AreNotEqual(oneFill.GetHashCode(), layered.GetHashCode(), "the layers are part of the geometry");
        Assert.IsFalse(oneFill.Equals(layered));
    }
}
