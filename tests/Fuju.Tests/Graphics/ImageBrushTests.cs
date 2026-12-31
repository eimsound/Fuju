using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Painting a shape with a picture read from a texture (<see cref="PaintBrush.Image(TextureId, Size, AffineTransform, BrushWrap, BrushWrap, bool, float, bool)"/>):
/// what it refuses, a changed texture damaging the path, what a sink receives, and a steady frame that allocates nothing.
/// How the picture is sampled is checked by eye on each system.
/// </summary>
[TestClass]
public sealed class ImageBrushTests
{
    // A picture of 2 by 2 texels: red and green above, blue and white below, all opaque.
    private static readonly byte[] Quad =
    [
        255, 0, 0, 255, 0, 255, 0, 255,
        0, 0, 255, 255, 255, 255, 255, 255,
    ];

    private static AffineTransform Ten => new(10, 0, 0, 10, 0, 0);

    [TestMethod]
    public void AnEmptySourceOrAnInvalidMapIsRefused()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Image(new TextureId(1), new Size(0, 2), Ten));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Image(new TextureId(1), new Size(2, 2), new AffineTransform(float.NaN, 0, 0, 1, 0, 0)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Pattern(new TextureId(1), new Size(2, 2), new Size(0, 4), default));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Image(new TextureId(1), new Size(2, 2), Ten, (BrushWrap)7));
    }

    [TestMethod]
    public void ATextureWrittenAgainDamagesThePathThatReadsIt()
    {
        var texture = new TextureId(1);
        Scene Build(bool reads)
        {
            var scene = new Scene();
            scene.Add(new Quad { Bounds = new Rect(0, 0, 640, 480), Background = Color.White });
            var paint = reads
                ? new PathPaint { Kind = PathPaintKind.Image, Color = Color.White, A = 0.1f, D = 0.1f, Texture = texture, Source = new Rect(0, 0, 2, 2) }
                : new PathPaint { Kind = PathPaintKind.Solid, Color = Color.Black };
            scene.Add(new PathFill { Bounds = new Rect(100, 100, 20, 20), Color = Color.White },
                [new PathPiece(6, false, 1u)], [new Point(0, 0), new Point(20, 0), new Point(0, 20), new Point(20, 0), new Point(20, 20), new Point(0, 20)],
                [paint], []);
            scene.Finish();
            return scene;
        }

        var surface = new PixelSize(640, 480);
        foreach (bool reads in new[] { true, false })
        {
            var damage = new DamageTracker();
            damage.Compute(Build(reads), surface, Color.White);
            damage.TextureChanged(texture, new PixelRect(0, 0, 1, 1));
            DamageKind kind = damage.Compute(Build(reads), surface, Color.White);
            if (reads)
            {
                Assert.AreEqual(DamageKind.Partial, kind);
                PixelRect all = default;
                foreach (PixelRect r in damage.Rects)
                    all = all.Union(r);
                Assert.IsTrue(all.Contains(new PixelRect(100, 100, 20, 20)), "the path");
            }
            else
            {
                Assert.AreEqual(DamageKind.None, kind, "a path that reads no texture is left alone");
            }
        }
    }

    [TestMethod]
    public void AnyOfTheTexturesAPathReadsDamagesItWhenItIsWrittenAgain()
    {
        PathPaint Reads(uint texture) => new() { Kind = PathPaintKind.Image, Color = Color.White, A = 0.1f, D = 0.1f, Texture = new TextureId(texture), Source = new Rect(0, 0, 2, 2) };
        var scene = new Scene();
        Point[] triangle = [new Point(0, 0), new Point(20, 0), new Point(0, 20)];
        scene.Add(new PathFill { Bounds = new Rect(100, 100, 20, 20), Color = Color.White },
            [new PathPiece(3, false, 2u), new PathPiece(3, false, 1u)], [.. triangle, .. triangle], [Reads(1), Reads(2), Reads(3)], []);
        scene.Finish();

        var surface = new PixelSize(640, 480);
        var damage = new DamageTracker();
        damage.Compute(scene, surface, Color.White);
        for (uint texture = 1; texture <= 4; texture++)
        {
            DamageKind expected = texture <= 3 ? DamageKind.Partial : DamageKind.None;
            damage.TextureChanged(new TextureId(texture), default);
            Assert.AreEqual(expected, damage.Compute(scene, surface, Color.White), $"texture {texture}, comparing scenes");
            damage.TextureChanged(new TextureId(texture), default);
            Assert.AreEqual(expected, damage.ComputePatched(scene, surface, Color.White, new PatchDamage()), $"texture {texture}, in a patched frame");
            damage.Compute(scene, surface, Color.White);
        }
    }

    [TestMethod]
    public void APaintSinkIsHandedTheImageBrush()
    {
        var builder = new PathBuilder().MoveTo(0, 0).LineTo(30, 0).LineTo(30, 20).Close();
        PaintBrush Make() => PaintBrush.Image(new TextureId(5), new Rect(2, 4, 8, 6), new AffineTransform(2, 0, 0, 2, 1, 1), BrushWrap.Repeat, BrushWrap.Mirror,
            nearest: true, opacity: 0.5f, straightAlpha: true);
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new TestCanvas(48, 40, c => c.DrawPath(builder, new Point(4, 4), 1, Make())));

        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, "Image texture=5");
        StringAssert.Contains(dump, "wrap=Repeat,Mirror nearest=1 straight=1");
        StringAssert.Contains(dump, "opacity=0.5");

        PaintBrush brush = Make();
        Assert.AreEqual(new Size(8, 6), brush.TextureSize);
        Assert.AreEqual(new Rect(2, 4, 8, 6), brush.ImageSource);
        Assert.AreEqual(new AffineTransform(2, 0, 0, 2, 1, 1), brush.ImageTransform);
        PaintBrush stroked = brush.Stroked(2).Dashed(null);
        Assert.AreEqual((new TextureId(5), BrushWrap.Repeat, BrushWrap.Mirror, true, true), (stroked.Texture, stroked.WrapX, stroked.WrapY, stroked.Nearest, stroked.StraightAlpha));
        PaintBrush pattern = PaintBrush.Pattern(new TextureId(5), new Size(4, 4), new Size(8, 12), new Point(3, 5));
        Assert.AreEqual(new AffineTransform(2, 0, 0, 3, 3, 5), pattern.ImageTransform);
    }

    [TestMethod]
    public void TheImageFieldsOfAPathPaintTakePartInItsEquality()
    {
        var paint = new PathPaint { Kind = PathPaintKind.Image, Texture = new TextureId(3), Source = new Rect(0, 0, 2, 2) };
        Assert.AreNotEqual(paint, paint with { Texture = new TextureId(4) });
        Assert.AreNotEqual(paint, paint with { Source = new Rect(0, 0, 2, 3) });
    }

    [TestMethod]
    public void AnImageMovingEveryFrameAllocatesNothingOnceWarm()
    {
        float t = 0;
        uint texture = 0;
        TestCanvas? canvas = null;
        using var ui = Harness.Open(() => canvas = new TestCanvas(60, 60, c =>
        {
            float k = t;
            var map = new AffineTransform(10 + k, 0, 0, 10 + k, k, 0);
            c.FillRect(new Rect(5, 5, 40, 40), new CornerRadii(4),
                PaintBrush.Image(new TextureId(texture), new Size(2, 2), map, BrushWrap.Repeat, BrushWrap.Mirror, opacity: 0.8f));
            c.FillRect(new Rect(5, 5, 40, 40), default,
                PaintBrush.Pattern(new TextureId(texture), new Size(2, 2), new Size(8 + k, 8), new Point(k, 1), nearest: true).Stroked(3));
        }), width: 60, height: 60);
        texture = ui.Renderer.CreateTexture(new PixelSize(2, 2), TextureFormat.Rgba8Premultiplied).Value;
        ui.Renderer.UpdateTexture(new TextureId(texture), 0, 0, 2, 2, Quad);
        canvas!.Repaint();
        ui.Settle();

        Allocations.AssertNone(16, i =>
        {
            t = (i & 1) == 0 ? 2 : 6 + i;
            canvas!.Repaint();
            ui.Settle();
        });
    }
}
