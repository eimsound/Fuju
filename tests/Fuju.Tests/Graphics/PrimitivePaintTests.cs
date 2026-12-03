using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>Shadows, underlines, bitmaps and layers through the paint context, and the atlases behind them.</summary>
[TestClass]
public sealed class PrimitivePaintTests
{
    /// <summary>A node of a fixed size that paints with a callback.</summary>
    internal sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        public Action<PaintContext> Painter { get; set; } = paint;

        public void Repaint() => InvalidatePaint();

        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => Painter(context);
    }

    [TestMethod]
    public void SmallBitmapsShareAPageAndLargeOnesHaveTheirOwnTexture()
    {
        using var small = new Bitmap(4, 4, new byte[64]);
        using var other = new Bitmap(8, 2, new byte[64]);
        using var large = new Bitmap(300, 10, new byte[300 * 10 * 4]);
        using var ui = Harness.Open(() => Stack(new Canvas(400, 100, c =>
        {
            c.DrawImage(small, new Rect(0, 0, 8, 8));
            c.DrawImage(other, new Rect(10, 0, 8, 2), new CornerRadii(1), opacity: 0.5f, nearest: true);
            c.DrawImage(large, new Rect(0, 20, 150, 5));
        })));

        ReadOnlySpan<PolySprite> sprites = ui.Scene.PolySprites;
        Assert.AreEqual(3, sprites.Length);
        Assert.AreEqual(sprites[0].Texture, sprites[1].Texture, "the two small bitmaps share a page");
        Assert.AreNotEqual(sprites[0].Texture, sprites[2].Texture);
        Assert.AreEqual(new Rect(0, 0, 300, 10), sprites[2].Source);
        Assert.AreEqual(new Color(1, 1, 1, 0.5f), sprites[1].Tint);
        Assert.AreEqual(1u, sprites[1].Nearest);
        Assert.AreEqual(new CornerRadii(1), sprites[1].CornerRadii);
        Assert.AreEqual(TextureFormat.Rgba8Premultiplied, ui.Renderer.GetTexture(sprites[0].Texture).Format);
        Assert.AreEqual(TextureFormat.Rgba8Premultiplied, ui.Renderer.GetTexture(sprites[2].Texture).Format);
        Assert.AreEqual(2, ui.Scene.Batches.Length, "one batch per texture");
    }

    [TestMethod]
    public void UnusedBitmapsAreEvictedWhenAPageFillsButNotOnesStillDrawn()
    {
        // With a 64-texel maximum, pages are 64 square and hold four 30 x 30 bitmaps.
        var bitmaps = new List<Bitmap>();
        for (int i = 0; i < 12; i++)
            bitmaps.Add(new Bitmap(30, 30, new byte[30 * 30 * 4]));
        int shown = 0;
        var still = new Canvas(10, 10, c => c.DrawImage(bitmaps[0], new Rect(0, 0, 10, 10)));
        var moving = new Canvas(10, 10, c => c.DrawImage(bitmaps[shown], new Rect(0, 0, 10, 10)));
        using var ui = Harness.Open(() => Column(still, moving), maxTextureSize: 64);
        ImageAtlas images = ui.Host.Images!;
        images.EvictionAge = 2;

        for (shown = 1; shown < 12; shown++)
        {
            moving.Repaint();
            ui.Settle();
            ui.Host.RequestPaint();
            ui.Settle();
        }

        Assert.AreEqual(1, images.PageCount, "evicted slots are reused");
        (TextureId texture, Rect source) = images.Get(bitmaps[0]);
        Assert.AreEqual(texture, ui.Scene.PolySprites[0].Texture, "the still bitmap, only replayed, was never evicted");
        Assert.AreEqual(source, ui.Scene.PolySprites[0].Source);
        foreach (Bitmap bitmap in bitmaps)
            bitmap.Dispose();
    }
}
