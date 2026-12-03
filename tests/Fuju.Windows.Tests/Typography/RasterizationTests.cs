using Fuju.Windows.Typography;

namespace Fuju.Windows.Tests.Typography;

[TestClass]
public sealed class RasterizationTests
{
    /// <summary>
    /// The coverage correction (see <see cref="GlyphRendering"/>) keeps the ends fixed, is monotonic, and for the
    /// default gamma 1.8 and contrast 1.0 reproduces DirectWrite's grayscale blend for black text.
    /// </summary>
    [TestMethod]
    public void CoverageCorrectionIsDirectWritesBlackTextBlend()
    {
        byte[] table = new byte[256];
        GlyphRendering.BuildCorrection(1.8f, 1.0f, table);
        Assert.AreEqual(0, table[0]);
        Assert.AreEqual(255, table[255]);
        for (int i = 1; i < 256; i++)
        {
            Assert.IsTrue(table[i] >= table[i - 1], $"not monotonic at {i}");
            Assert.IsTrue(table[i] > 0, $"coverage {i} vanishes");
        }

        // DWrite_GrayscaleBlend for black: contrast 1 turns 0.5 into 2/3, then the alpha correction with the
        // published 1.8 ratios (-0.894594550, -0.324668258) gives 2/3 + 2/9 * (-0.8946 * 2/3 - 0.3247).
        double c = 2.0 / 3;
        double expected = c + (c * (1 - c) * ((-0.894594550 * c) - 0.324668258));
        Assert.AreEqual(expected * 255, table[128], 1.0);

        // With gamma 1.0 and no contrast the correction is the identity.
        GlyphRendering.BuildCorrection(1.0f, 0f, table);
        for (int i = 0; i < 256; i++)
        {
            Assert.AreEqual(i, table[i]);
        }
    }
}
