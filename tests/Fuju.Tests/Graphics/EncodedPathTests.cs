using System.Text;
using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using Fuju.Typography.Rasterization;
using static Fuju.UI;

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
        GlyphBitmap mask = PathMasks.RasterizeFill(new OutlineRasterizer(), path, new OutlineTransform(1, 0, 0, 1, 0, 0), null);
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

    [TestMethod]
    public void ALayersAlphaScalesItsCoverageAndLayersCompositeOver()
    {
        VectorPath half = VectorPath.FromEncoded(Encode(1024, (128, Square(0, 0, 10, 10, true))), 16);
        Assert.IsTrue(half.HasLayers, "one layer below full alpha is kept as a layer");
        Assert.AreEqual(128, At(half, 5, 5));
        VectorPath twice = VectorPath.FromEncoded(Encode(1024, (128, Square(0, 0, 10, 10, true)), (128, Square(0, 0, 10, 10, true))), 16);
        Assert.AreEqual(128 + 128 - (128 * 128 + 127) / 255, At(twice, 5, 5), "source over: a + b (1 - a)");
    }

    [TestMethod]
    public void ALayeredIconReachesTheWindowThroughTheMaskCache()
    {
        var outer = Square(2, 2, 14, 14, clockwise: true);
        var inner = Square(5, 5, 11, 11, clockwise: false);
        VectorPath layered = VectorPath.FromEncoded(Encode(1024, (255, outer), (255, inner)), 16);
        using var ui = Harness.Open(() => Stack(Icon(layered).Color(Color.Black)));
        MonoSprite sprite = ui.Scene.MonoSprites[0];
        Assert.AreEqual(new Rect(2, 2, 12, 12), sprite.Bounds);
        TextureContents texture = ui.Renderer.GetTexture(sprite.Texture);
        int At(int x, int y) => texture.Pixels[((int)sprite.Source.Y + y - 2) * texture.Size.Width + (int)sprite.Source.X + x - 2];
        Assert.AreEqual(255, At(8, 8), "the overlap is filled in the atlas");
        Assert.AreEqual(255, At(3, 3));
    }

    [TestMethod]
    public void MalformedDataThrowsFormatException()
    {
        byte[] good = Encode(1024, (255, Square(0, 0, 10, 10, true)));
        string[] bad =
        [
            "",                   // nothing
            "?",                  // a precision of zero
            "~",                  // a number that never ends
            "__@",                // no layers
            "__@@~F",             // a layer's header cut short
            "__@@~F_____",        // more commands than the data holds
            " ",                  // a byte below the alphabet
        ];
        foreach (string text in bad)
            Assert.ThrowsExactly<FormatException>(() => VectorPath.FromEncoded(Encoding.ASCII.GetBytes(text), 16), "'" + text + "'");
        Assert.ThrowsExactly<FormatException>(() => VectorPath.FromEncoded(good.AsSpan(0, good.Length - 1), 16), "cut short");
        Assert.ThrowsExactly<FormatException>(() => VectorPath.FromEncoded([.. good, (byte)'?'], 16), "trailing data");
        byte[] badVerb = (byte[])good.Clone();
        badVerb[Array.IndexOf(badVerb, (byte)63, 6)] = 63 + 9;
        Assert.ThrowsExactly<FormatException>(() => VectorPath.FromEncoded(badVerb, 16), "an unknown command");

        // A huge layer count with tiny counts: the sum is bounded by the data, not left to overflow.
        var many = new List<byte>(Encoding.ASCII.GetBytes("__@"));
        many.AddRange(Encoding.ASCII.GetBytes("~_~_~_~_?")); // layers: a large number
        Assert.ThrowsExactly<FormatException>(() => VectorPath.FromEncoded([.. many], 16));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => VectorPath.FromEncoded(good, 0));
    }
}
