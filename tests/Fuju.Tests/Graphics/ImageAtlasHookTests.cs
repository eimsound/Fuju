using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

/// <summary>
/// What the image atlas does for the image cache: a released bitmap repaints only a window that drew it, a bitmap's
/// pixels change in place, and what the atlas lets go of comes back from the bitmap's pixels.
/// </summary>
[TestClass]
public sealed class ImageAtlasHookTests
{
    private static Bitmap Solid(int width, int height, byte red)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = red;
            pixels[i + 3] = 255;
        }

        return new Bitmap(width, height, pixels);
    }

    /// <summary>A canvas that draws a bitmap while <c>Shown</c>, and is otherwise empty.</summary>
    private static (PrimitivePaintTests.Canvas Canvas, Signal<bool> Shown) Drawing(Func<Bitmap> bitmap)
    {
        var shown = new Signal<bool>(true);
        PrimitivePaintTests.Canvas canvas = null!;
        canvas = new PrimitivePaintTests.Canvas(300, 300, c =>
        {
            if (shown.Value)
                c.DrawImage(bitmap(), new Rect(0, 0, 40, 40));
        });
        return (canvas, shown);
    }

    [TestMethod]
    [DataRow(16)]
    [DataRow(600)]
    public void ReleasingABitmapRepaintsTheWindowOnlyIfItsLastTwoScenesDrewIt(int size)
    {
        Bitmap drawn = Solid(size, size, 200), notDrawn = Solid(size, size, 100);
        Bitmap current = drawn;
        (PrimitivePaintTests.Canvas canvas, Signal<bool> _) = Drawing(() => current);
        using var ui = Harness.Open(() => Column(canvas, Text("label")));
        PaintContext paint = ui.Host.PaintContext!;

        // Uploaded, then drawn by neither of the last two scenes: disposing it repaints nothing.
        current = notDrawn;
        canvas.Repaint();
        ui.Settle();
        current = drawn;
        canvas.Repaint();
        ui.Settle();
        ui.Host.RequestPaint();
        ui.Settle();
        Assert.IsFalse(ui.Host.Images!.IsDrawn(notDrawn));
        notDrawn.Dispose();
        Assert.AreEqual(0, ui.Settle(), "no frame for a bitmap no scene draws");

        // Drawn only by what earlier frames painted (replayed, or kept by patched frames) for several frames: disposing it
        // repaints everything.
        for (int i = 0; i < 3; i++)
        {
            ui.Host.RequestPaint();
            ui.Settle();
            Assert.AreEqual(0, paint.PaintedNodes);
        }

        Assert.IsTrue(ui.Host.Images.IsDrawn(drawn), "a kept sprite draws it");
        current = Solid(size, size, 50);
        drawn.Dispose();
        Assert.AreEqual(1, ui.Settle());
        Assert.AreEqual(0, paint.ReplayedNodes, "the window repainted in full");
    }

    [TestMethod]
    public void UpdatingABitmapDrawnOnlyInAPopupRendersThePopupAgain()
    {
        Bitmap bitmap = Solid(40, 40, 10);
        (PrimitivePaintTests.Canvas canvas, Signal<bool> _) = Drawing(() => bitmap);
        StackLayout button = null!;
        using var ui = Harness.Open(() => Column(button = Button("Open", () => { }).Flyout(() => canvas)), 600, 500);
        ui.Window.Click(button);
        ui.Pump();
        Fuju.Testing.TestPopup popup = ui.Window.Popups[0];
        PolySprite sprite = popup.TestRenderer.LastScene!.PolySprites[0];
        int renders = popup.TestRenderer.RenderCount, windowRenders = ui.Renderer.RenderCount;

        byte[] next = new byte[40 * 40 * 4];
        for (int i = 0; i < next.Length; i += 4)
        {
            next[i + 1] = 222;
            next[i + 3] = 255;
        }

        bitmap.Update(next);
        ui.Pump();
        Assert.AreEqual(renders + 1, popup.TestRenderer.RenderCount, "the popup renders the new pixels");
        Assert.AreEqual(windowRenders, ui.Renderer.RenderCount, "its window, which does not draw the bitmap, does not");
        TextureContents texture = popup.TestRenderer.GetTexture(sprite.Texture);
        int at = ((((int)sprite.Source.Y) * texture.Size.Width) + (int)sprite.Source.X) * 4;
        Assert.AreEqual(222, texture.Pixels[at + 1]);
    }

    [TestMethod]
    [DataRow(16)]
    [DataRow(600)]
    public void UpdatingABitmapWritesTheSameTextureAndRendersAgainWithoutRepainting(int size)
    {
        Bitmap bitmap = Solid(size, size, 10);
        (PrimitivePaintTests.Canvas canvas, Signal<bool> _) = Drawing(() => bitmap);
        using var ui = Harness.Open(() => Column(canvas, Text("label")));
        PolySprite sprite = ui.Scene.PolySprites[0];
        int textures = ui.Renderer.LiveTextures, renders = ui.Renderer.RenderCount;

        byte[] next = new byte[size * size * 4];
        for (int i = 0; i < next.Length; i += 4)
        {
            next[i + 1] = 222;
            next[i + 3] = 255;
        }

        long bytes = 0;
        for (int round = 0; round < 3; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            bitmap.Update(next);
            Assert.AreEqual(1, ui.Settle(), "a frame renders the new pixels");
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.AreEqual(0, bytes, "an update allocates nothing");
        Assert.AreEqual(0, ui.Host.PaintContext!.PaintedNodes, "nothing painted: the frame replays");
        Assert.AreEqual(textures, ui.Renderer.LiveTextures, "no new texture");
        Assert.AreEqual((sprite.Texture, sprite.Source), (ui.Scene.PolySprites[0].Texture, ui.Scene.PolySprites[0].Source));
        Assert.AreEqual(renders + 3, ui.Renderer.RenderCount);
        TextureContents texture = ui.Renderer.GetTexture(sprite.Texture);
        int at = ((((int)sprite.Source.Y) * texture.Size.Width) + (int)sprite.Source.X) * 4;
        Assert.AreEqual(222, texture.Pixels[at + 1], "the texture holds the new pixels");

        // A bitmap no window draws asks for no frame.
        Bitmap hidden = Solid(size, size, 1);
        hidden.Update(next);
        Assert.AreEqual(0, ui.Settle());
        Assert.ThrowsExactly<ArgumentException>(() => bitmap.Update(new byte[4]));
    }

    [TestMethod]
    public void ABitmapsOwnTextureIsNeverEvictedAndAnEvictedSlotComesBackFromThePixels()
    {
        // A large bitmap (its own texture) and many small ones (shared pages) that outgrow a budget of one page.
        Bitmap large = Solid(600, 400, 77);
        var small = new Bitmap[40];
        for (int i = 0; i < small.Length; i++)
            small[i] = Solid(200, 200, (byte)i);
        int from = 0;
        var canvas = new PrimitivePaintTests.Canvas(300, 300, c =>
        {
            c.DrawImage(large, new Rect(0, 0, 60, 40));
            for (int i = from; i < from + 8; i++)
                c.DrawImage(small[i % small.Length], new Rect(i % 8 * 20, 50, 20, 20));
        });
        using var ui = Harness.Open(() => canvas);
        ImageAtlas atlas = ui.Host.Images!;
        atlas.BudgetBytes = 4L * 1024 * 1024; // One page.
        atlas.EvictionAge = 1;
        TextureId own = ui.Scene.PolySprites[0].Texture;
        for (from = 8; from < 80; from += 8)
        {
            canvas.Repaint();
            ui.Settle();
        }

        Assert.IsGreaterThan(0, atlas.EvictedCount, "small bitmaps were evicted from the page");
        Assert.AreEqual(own, ui.Scene.PolySprites[0].Texture, "the large bitmap kept its own texture");

        // Drawing an evicted bitmap again uploads it from its pixels, and it shows them.
        from = 0;
        canvas.Repaint();
        ui.Settle();
        PolySprite again = ui.Scene.PolySprites[1];
        TextureContents texture = ui.Renderer.GetTexture(again.Texture);
        int at = ((((int)again.Source.Y) * texture.Size.Width) + (int)again.Source.X) * 4;
        Assert.AreEqual(0, texture.Pixels[at], "small[0]'s red, 0");
        PolySprite second = ui.Scene.PolySprites[2];
        at = ((((int)second.Source.Y) * texture.Size.Width) + (int)second.Source.X) * 4;
        Assert.AreEqual(1, ui.Renderer.GetTexture(second.Texture).Pixels[at], "small[1]'s red, 1");
    }
}
