using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Typography;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class GlyphAtlasTests
{
    private static readonly FontId Font = new(1);

    [TestMethod]
    public void AGlyphIsRasterisedAndUploadedOnce()
    {
        var renderer = new TestRenderer();
        var text = new TestTextSystem();
        using var atlas = new GlyphAtlas(renderer, text);

        GlyphEntry first = atlas.Get(Font, 'a', 14, 2, 0);
        GlyphEntry again = atlas.Get(Font, 'a', 14, 2, 0);
        Assert.AreEqual(first, again);
        Assert.AreEqual(1, text.RasterizeCalls);
        Assert.AreEqual(1, renderer.UploadCount);
        Assert.AreEqual(1, atlas.PageCount);

        TextureContents page = renderer.GetTexture(first.Texture);
        Assert.AreEqual(TextureFormat.Alpha8, page.Format);
        Assert.AreEqual(255, page.Pixels[((int)first.Source.Y * page.Size.Width) + (int)first.Source.X]);
    }

    [TestMethod]
    public void FontSizeScaleAndSubpixelBucketAreSeparateEntries()
    {
        var text = new TestTextSystem();
        using var atlas = new GlyphAtlas(new TestRenderer(), text);
        atlas.Get(Font, 'a', 14, 1, 0);
        atlas.Get(Font, 'a', 14, 1, 1);
        atlas.Get(Font, 'a', 14, 2, 0);
        atlas.Get(Font, 'a', 15, 1, 0);
        atlas.Get(new FontId(2), 'a', 14, 1, 0);
        Assert.AreEqual(5, atlas.Count);
        Assert.AreEqual(5, text.RasterizeCalls);
    }

    [TestMethod]
    public void AFullPageStartsANewOneNoLargerThanTheRendererAllows()
    {
        var renderer = new TestRenderer(maxTextureSize: 64);
        var text = new TestTextSystem { GlyphSizeOverride = (20, 20) };
        using var atlas = new GlyphAtlas(renderer, text);
        Assert.AreEqual(64, atlas.PageSize);

        // With one texel of spacing a glyph takes 21 texels, so a 64 page holds three rows of three.
        var entries = new List<GlyphEntry>();
        for (int i = 0; i < 10; i++)
            entries.Add(atlas.Get(Font, (ushort)('a' + i), 14, 1, 0));

        Assert.AreEqual(2, atlas.PageCount);
        for (int i = 0; i < 9; i++)
            Assert.AreEqual(entries[0].Texture, entries[i].Texture);
        Assert.AreNotEqual(entries[0].Texture, entries[9].Texture);
        Assert.AreEqual(new Rect(0, 0, 20, 20), entries[9].Source);
        Assert.AreEqual(new PixelSize(64, 64), renderer.GetTexture(entries[9].Texture).Size);

        for (int i = 0; i < 9; i++)
        {
            for (int j = i + 1; j < 9; j++)
                Assert.IsFalse(entries[i].Source.Intersects(entries[j].Source), $"Masks {i} and {j} overlap.");
        }
    }

    [TestMethod]
    public void PagesAreAtMostTheirPreferredSize()
    {
        using var atlas = new GlyphAtlas(new TestRenderer(maxTextureSize: 16384), new TestTextSystem());
        Assert.AreEqual(GlyphAtlas.PreferredPageSize, atlas.PageSize);
    }

    [TestMethod]
    public void GlyphsWithoutInkOrTooLargeForAPageAreCachedEmpty()
    {
        var renderer = new TestRenderer(maxTextureSize: 32);
        var text = new TestTextSystem();
        using var atlas = new GlyphAtlas(renderer, text);
        Assert.AreEqual(0, atlas.Get(Font, ' ', 14, 1, 0).Width);

        text.GlyphSizeOverride = (40, 40);
        Assert.AreEqual(0, atlas.Get(Font, 'W', 14, 1, 0).Width);
        Assert.AreEqual(0, atlas.Get(Font, 'W', 14, 1, 0).Width);
        Assert.AreEqual(2, text.RasterizeCalls, "Empty results are cached too.");
        Assert.AreEqual(0, renderer.UploadCount);
        Assert.AreEqual(0, atlas.PageCount);
    }

    [TestMethod]
    public void ShortGlyphsShareAShelfAndTallOnesOpenANewOne()
    {
        var text = new TestTextSystem { GlyphSizeOverride = (10, 10) };
        using var atlas = new GlyphAtlas(new TestRenderer(), text);
        GlyphEntry a = atlas.Get(Font, 'a', 14, 1, 0);
        GlyphEntry b = atlas.Get(Font, 'b', 14, 1, 0);
        text.GlyphSizeOverride = (10, 30);
        GlyphEntry tall = atlas.Get(Font, 'c', 14, 1, 0);
        Assert.AreEqual(a.Source.Y, b.Source.Y);
        Assert.AreEqual(11, b.Source.X);
        Assert.AreEqual(11, tall.Source.Y);
    }

    [TestMethod]
    public void ClosingTheWindowReleasesTheAtlasTextures()
    {
        var ui = Harness.Open(() => Text("abc"));
        TestRenderer renderer = ui.Renderer;
        Assert.AreEqual(1, renderer.LiveTextures);
        ui.Dispose();
        Assert.AreEqual(0, renderer.LiveTextures);
        Assert.IsTrue(ui.Window.IsDisposed);
    }
}
