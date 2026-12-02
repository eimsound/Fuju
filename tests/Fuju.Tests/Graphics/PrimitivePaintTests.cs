using Fuju.Graphics;
using Fuju.Tests.Fakes;
using Fuju.Typography;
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
    [DataRow(1f)]
    [DataRow(2f)]
    public void ADropShadowIsTheBoxOffsetAndSpreadWithAStandardDeviationOfHalfTheBlur(float scale)
    {
        var shadow = new BoxShadow(OffsetX: 0, OffsetY: 2, Blur: 4, Spread: 1, Color: new Color(0, 0, 0, 0.14f));
        using var ui = Harness.Open(() => Stack(new Canvas(100, 40, c => c.DrawShadow(new Rect(10, 10, 80, 20), new CornerRadii(4), shadow))), scale: scale);

        ShadowPrimitive s = ui.Scene.Shadows[0];
        Assert.AreEqual(0u, s.Inset);
        Assert.AreEqual(new Rect(10, 10, 80, 20).Scale(scale), s.Bounds);
        Assert.AreEqual(new CornerRadii(4 * scale), s.CornerRadii);
        Assert.AreEqual(new Rect(9, 11, 82, 22).Scale(scale), s.ShapeBounds);
        Assert.AreEqual(new CornerRadii(5 * scale), s.ShapeRadii, "spread grows rounded corners");
        Assert.AreEqual(2 * scale, s.Sigma);
        Assert.AreEqual(shadow.Color, s.Color);
    }

    [TestMethod]
    public void AnInsetShadowShrinksBySpreadAndSquareCornersStaySquare()
    {
        var shadow = new BoxShadow(0, 0, 2, 3, Color.Black, Inset: true);
        using var ui = Harness.Open(() => Stack(new Canvas(100, 40, c => c.DrawShadow(new Rect(0, 0, 50, 30), new CornerRadii(4, 0, 4, 0), shadow))));
        ShadowPrimitive s = ui.Scene.Shadows[0];
        Assert.AreEqual(1u, s.Inset);
        Assert.AreEqual(new Rect(3, 3, 44, 24), s.ShapeBounds);
        Assert.AreEqual(new CornerRadii(1, 0, 1, 0), s.ShapeRadii);
        Assert.AreEqual(s.Bounds, s.PaintBounds, "an inset shadow paints only inside the box");
    }

    [TestMethod]
    [DataRow(1f)]
    [DataRow(2f)]
    public void UnderlinesAreSnappedAndWavyOnesCarryTheirGeometry(float scale)
    {
        using var ui = Harness.Open(() => Stack(new Canvas(200, 40, c =>
        {
            c.DrawUnderline(10.2f, 20, 50, 1, Color.Black);
            c.DrawUnderline(10, 30, 60, 1, Color.Black, wavy: true);
        })), scale: scale);

        Underline straight = ui.Scene.Underlines[0];
        Assert.AreEqual(0u, straight.Wavy);
        Assert.AreEqual(new Rect(MathF.Floor(10.2f * scale + 0.5f), 20 * scale, MathF.Floor(60.2f * scale + 0.5f) - MathF.Floor(10.2f * scale + 0.5f), scale), straight.Bounds);

        Underline wavy = ui.Scene.Underlines[1];
        Assert.AreEqual(1u, wavy.Wavy);
        Assert.AreEqual(scale, wavy.Thickness);
        Assert.AreEqual(scale, wavy.Amplitude);
        Assert.AreEqual(6 * scale, wavy.Wavelength);
        float centre = wavy.Bounds.Y + wavy.Bounds.Height / 2;
        Assert.AreEqual(30 * scale + (scale == 1 ? 0.5f : 0), centre, "an odd thickness is centred on a pixel centre");
        Assert.IsTrue(wavy.Bounds.Height >= 2 * wavy.Amplitude + wavy.Thickness);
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
    public void PartOfABitmapIsDrawnFromItsSlot()
    {
        using var bitmap = new Bitmap(4, 4, new byte[64]);
        using var ui = Harness.Open(() => Stack(new Canvas(100, 100, c => c.DrawImage(bitmap, new Rect(1, 2, 2, 2), new Rect(0, 0, 20, 20), default, Color.White))));
        PolySprite sprite = ui.Scene.PolySprites[0];
        (TextureId _, Rect slot) = ui.Host.Images!.Get(bitmap);
        Assert.AreEqual(new Rect(slot.X + 1, slot.Y + 2, 2, 2), sprite.Source);
    }

    [TestMethod]
    public void StraightAlphaIsPremultiplied()
    {
        using var bitmap = Bitmap.FromStraightRgba(1, 1, [200, 100, 50, 128]);
        Assert.AreEqual(100, bitmap.Pixels[0]);
        Assert.AreEqual(50, bitmap.Pixels[1]);
        Assert.AreEqual(25, bitmap.Pixels[2]);
        Assert.AreEqual(128, bitmap.Pixels[3]);
    }

    [TestMethod]
    public void DisposingADrawnBitmapReleasesItsTextureAndRepaintsTheWindow()
    {
        var bitmap = new Bitmap(300, 300, new byte[300 * 300 * 4]);
        bool draw = true;
        var canvas = new Canvas(100, 100, c =>
        {
            if (draw)
                c.DrawImage(bitmap, new Rect(0, 0, 10, 10));
        });
        using var ui = Harness.Open(() => Stack(canvas));
        int textures = ui.Renderer.LiveTextures;
        draw = false;

        bitmap.Dispose();
        Assert.AreEqual(textures - 1, ui.Renderer.LiveTextures);
        Assert.AreEqual(1, ui.Settle(), "the window repaints: no replayed range may draw the released texture");
        Assert.AreEqual(0, ui.Scene.PolySprites.Length);
        Assert.AreEqual(0, ui.Host.Images!.Count);
        Assert.ThrowsExactly<ObjectDisposedException>(() => ui.Host.Images.Get(bitmap));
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

    [TestMethod]
    public void AnAtlasPageReusesFreedSpaceAndStartsOverWhenEmpty()
    {
        var page = new AtlasPage(new TextureId(1), 64);
        Assert.IsTrue(page.TryAllocate(20, 10, out int x0, out int y0, out int s0));
        Assert.IsTrue(page.TryAllocate(20, 10, out int x1, out _, out int s1));
        Assert.IsTrue(page.TryAllocate(20, 10, out int x2, out _, out _));
        Assert.AreEqual((0, 20, 40), (x0, x1, x2));

        page.Free(s1, x1, 20);
        Assert.IsTrue(page.TryAllocate(18, 9, out int reused, out int y, out _));
        Assert.AreEqual(20, reused, "the freed gap is reused by a rectangle that fits it");
        Assert.AreEqual(y0, y);

        var empty = new AtlasPage(new TextureId(2), 32);
        Assert.IsTrue(empty.TryAllocate(32, 32, out _, out _, out int only));
        Assert.IsFalse(empty.TryAllocate(1, 1, out _, out _, out _));
        empty.Free(only, 0, 32);
        Assert.AreEqual(0, empty.LiveCount);
        Assert.IsTrue(empty.TryAllocate(32, 32, out _, out _, out _), "an empty page starts over");
        _ = s0;
    }

    [TestMethod]
    public void GlyphEvictionSkipsRecentAndDrawnEntriesAndReusesTheirSpace()
    {
        var renderer = new TestRenderer(maxTextureSize: 64);
        var text = new TestTextSystem { GlyphSizeOverride = (20, 20) };
        using var atlas = new GlyphAtlas(renderer, text) { EvictionAge = 3 };
        var font = new FontId(1);
        var previous = new Scene();
        var current = new Scene();

        // Frame 1: nine glyphs fill the first page; 'a' is drawn in the frame's scene.
        atlas.BeginFrame(current, null);
        GlyphEntry a = atlas.Get(font, 'a', 14, 1, 0);
        for (int i = 1; i < 9; i++)
            atlas.Get(font, (ushort)('a' + i), 14, 1, 0);
        current.Add(new MonoSprite { Bounds = new Rect(0, 0, 20, 20), Texture = a.Texture, Source = a.Source });
        Assert.AreEqual(1, atlas.PageCount);

        // Three frames later the previous scene still draws 'a' (a replayed range); 'b' is used again.
        (previous, current) = (current, previous);
        for (int f = 0; f < 3; f++)
            atlas.BeginFrame(new Scene(), previous);
        atlas.Get(font, 'b', 14, 1, 0);

        GlyphEntry j = atlas.Get(font, 'j', 14, 1, 0);
        Assert.AreEqual(1, atlas.PageCount, "the new glyph went into space freed on the full page");
        Assert.AreEqual(7, atlas.EvictedCount, "every glyph but the drawn 'a' and the recent 'b'");
        Assert.IsTrue(atlas.Holds(a.Texture, a.Source));
        Assert.AreEqual(a.Texture, j.Texture);
    }
}
