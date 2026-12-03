using Fuju.Graphics;

namespace Fuju.Tests.Graphics;

/// <summary>
/// <see cref="VectorPath.FromEncoded(ReadOnlySpan{byte}, float, bool)"/>, the form <c>Glyphs</c> and Fuju.Icons.Fluent
/// store icons in: decoding, view box, and mirroring.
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
}
