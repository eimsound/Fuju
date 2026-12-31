using Fuju.HarfRust;

namespace Fuju.Web.Tests.Typography;

/// <summary>The masks of text the platform drew itself, beside those the core rasterised (<see cref="GlyphRendering"/>).</summary>
[TestClass]
public sealed class GlyphRenderingTests
{
    [TestMethod]
    public void BlackTextThePlatformDrewIsBlendedAsItDrewIt()
    {
        byte[] drawn = [.. Enumerable.Range(0, 256).Select(i => (byte)i)];
        byte[] mask = [.. drawn];
        GlyphRendering.Uncorrect(mask);
        for (int i = 0; i < 256; i++)
            Assert.AreEqual(i, GlyphRendering.Correction.Apply(mask[i] / 255f, Color.Black) * 255, 1, "coverage " + i);
    }
}
