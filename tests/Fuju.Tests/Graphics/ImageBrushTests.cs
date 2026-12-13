using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;

namespace Fuju.Tests.Graphics;

/// <summary>
/// Painting a shape with a picture read from a texture (<see cref="PaintBrush.Image(TextureId, Size, AffineTransform, BrushWrap, BrushWrap, bool, float, bool)"/>):
/// what lies beyond the picture, filtering, a turned map, opacity, the texture's alpha, a changed texture damaging the path,
/// what a sink receives, and a steady frame that allocates nothing.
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

    private sealed class Canvas(float width, float height, Action<PaintContext> paint) : Fuju.Layout
    {
        protected override Size Arrange(LayoutChildren children, Constraints constraints) => new(width, height);

        protected override void PaintContent(PaintContext context) => paint(context);

        public void Repaint() => InvalidatePaint();
    }

    /// <summary>A window whose content paints with <paramref name="brush"/> once the texture it reads exists.</summary>
    private sealed class Stage : IDisposable
    {
        private uint _texture;
        private readonly Harness _ui;
        private Canvas? _canvas;

        public Stage(int width, int height, Func<TextureId, PaintBrush> brush, byte[] pixels, TextureFormat format = TextureFormat.Rgba8Premultiplied, PixelSize? size = null,
            Func<Rect>? rect = null)
        {
            Width = width;
            Height = height;
            _ui = Harness.Open(() => _canvas = new Canvas(width, height, c =>
            {
                if (_texture != 0)
                    c.FillRect(rect?.Invoke() ?? new Rect(0, 0, width, height), default, brush(new TextureId(_texture)));
            }), width, height);
            Texture = _ui.Renderer.CreateTexture(size ?? new PixelSize(2, 2), format);
            _ui.Renderer.UpdateTexture(Texture, 0, 0, (size ?? new PixelSize(2, 2)).Width, (size ?? new PixelSize(2, 2)).Height, pixels);
            _texture = Texture.Value;
            _canvas!.Repaint();
            _ui.Settle();
        }

        public int Width { get; }

        public int Height { get; }

        public TextureId Texture { get; }

        public Harness Ui => _ui;

        public byte[] Render()
        {
            byte[] pixels = new byte[Width * Height * 4];
            _ui.Renderer.RenderToPixels(_ui.Scene, new PixelSize(Width, Height), Color.Black, pixels);
            return pixels;
        }

        public void Dispose() => _ui.Dispose();
    }

    private static (int R, int G, int B) At(byte[] pixels, int width, int x, int y)
    {
        int i = (y * width + x) * 4;
        return (pixels[i], pixels[i + 1], pixels[i + 2]);
    }

    private static void AssertColor((int R, int G, int B) actual, (int R, int G, int B) expected, int tolerance, string what)
    {
        Assert.IsTrue(Math.Abs(actual.R - expected.R) <= tolerance && Math.Abs(actual.G - expected.G) <= tolerance && Math.Abs(actual.B - expected.B) <= tolerance,
            $"{what}: {actual} is not {expected}");
    }

    private static readonly (int, int, int) Red = (255, 0, 0), Green = (0, 255, 0), Blue = (0, 0, 255), White = (255, 255, 255);

    // Each texel is 10 by 10 pixels: the picture is 20 by 20, in a window 40 wide.
    private static AffineTransform Ten => new(10, 0, 0, 10, 0, 0);

    [TestMethod]
    [DataRow(BrushWrap.Clamp)]
    [DataRow(BrushWrap.Repeat)]
    [DataRow(BrushWrap.Mirror)]
    public void WhatLiesBeyondThePictureIsClampedRepeatedOrMirrored(BrushWrap wrap)
    {
        // Along x, at the first row of texels: pixels 5 and 15 are inside, 25 and 35 beyond (u = 2.5 and 3.5).
        using var stage = new Stage(40, 20, texture => PaintBrush.Image(texture, new Size(2, 2), Ten, wrap, BrushWrap.Clamp, nearest: true), Quad);
        byte[] pixels = stage.Render();
        AssertColor(At(pixels, 40, 5, 5), Red, 2, "inside, first texel");
        AssertColor(At(pixels, 40, 15, 5), Green, 2, "inside, second texel");
        // Clamp's 25 and 35 are the edge texel, green; repeat's 25 is red, 35 green; mirror's 25 is green, 35 red.
        (int, int, int) at25 = wrap == BrushWrap.Clamp ? Green : wrap == BrushWrap.Repeat ? Red : Green;
        (int, int, int) at35 = wrap == BrushWrap.Clamp ? Green : wrap == BrushWrap.Repeat ? Green : Red;
        AssertColor(At(pixels, 40, 25, 5), at25, 2, "beyond, " + wrap);
        AssertColor(At(pixels, 40, 35, 5), at35, 2, "further beyond, " + wrap);
    }

    [TestMethod]
    public void TheAxesWrapOnTheirOwn()
    {
        // Repeating along y but clamping along x: below the picture (v = 2.5) is its first row again, and right of it its last column.
        using var stage = new Stage(40, 40, texture => PaintBrush.Image(texture, new Size(2, 2), Ten, BrushWrap.Clamp, BrushWrap.Repeat, nearest: true), Quad);
        byte[] pixels = stage.Render();
        AssertColor(At(pixels, 40, 5, 25), Red, 2, "repeated down");
        AssertColor(At(pixels, 40, 35, 25), Green, 2, "repeated down and clamped right");
        AssertColor(At(pixels, 40, 35, 35), White, 2, "repeated down, second row");
    }

    [TestMethod]
    public void BilinearMixesTheTexelsAboutAPixelAndNearestDoesNot()
    {
        // The pixel at x = 10 has its centre at u = 1.05: 55% of the way from the first texel's centre to the second's; row 4 is above the first row's centres, which clamp.
        using var smooth = new Stage(20, 20, texture => PaintBrush.Image(texture, new Size(2, 2), Ten), Quad);
        using var sharp = new Stage(20, 20, texture => PaintBrush.Image(texture, new Size(2, 2), Ten, nearest: true), Quad);
        AssertColor(At(smooth.Render(), 20, 10, 4), (115, 140, 0), 4, "bilinear between red and green");
        AssertColor(At(sharp.Render(), 20, 10, 5), Green, 2, "nearest takes the texel the centre is in");
        AssertColor(At(sharp.Render(), 20, 9, 5), Red, 2, "nearest, the other side");
    }

    [TestMethod]
    public void ATurnedMapTurnsThePicture()
    {
        // A quarter turn: texel (i, j) goes to x = 20 − 10 j, y = 10 i, so red (0, 0) lands top right and blue (0, 1) top left.
        var turn = new AffineTransform(0, 10, -10, 0, 20, 0);
        using var stage = new Stage(20, 20, texture => PaintBrush.Image(texture, new Size(2, 2), turn, nearest: true), Quad);
        byte[] pixels = stage.Render();
        AssertColor(At(pixels, 20, 15, 5), Red, 2, "top right");
        AssertColor(At(pixels, 20, 15, 15), Green, 2, "bottom right");
        AssertColor(At(pixels, 20, 5, 5), Blue, 2, "top left");
        AssertColor(At(pixels, 20, 5, 15), White, 2, "bottom left");
    }

    [TestMethod]
    public void OpacityMultipliesThePicture()
    {
        using var stage = new Stage(20, 20, texture => PaintBrush.Image(texture, new Size(2, 2), Ten, nearest: true, opacity: 0.5f), Quad);
        AssertColor(At(stage.Render(), 20, 5, 5), (128, 0, 0), 3, "half red over black");
    }

    [TestMethod]
    public void AStraightAlphaTextureIsPremultipliedAsItIsRead()
    {
        // Half-transparent red, once as straight alpha (255, 0, 0, 128) and once premultiplied (128, 0, 0, 128).
        byte[] straight = [255, 0, 0, 128, 255, 0, 0, 128, 255, 0, 0, 128, 255, 0, 0, 128];
        byte[] premultiplied = [128, 0, 0, 128, 128, 0, 0, 128, 128, 0, 0, 128, 128, 0, 0, 128];
        using var a = new Stage(20, 20, texture => PaintBrush.Image(texture, new Size(2, 2), Ten, straightAlpha: true), straight, TextureFormat.Rgba8);
        using var b = new Stage(20, 20, texture => PaintBrush.Image(texture, new Size(2, 2), Ten), premultiplied);
        byte[] first = a.Render(), second = b.Render();
        AssertColor(At(first, 20, 10, 10), (128, 0, 0), 3, "straight");
        AssertColor(At(second, 20, 10, 10), (128, 0, 0), 3, "premultiplied");
        CollectionAssert.AreEqual(second, first);
    }

    [TestMethod]
    public void APatternRepeatsATileScaledToItsSizeFromItsOrigin()
    {
        // The tile is 20 pixels wide, starting at x = 5: its red texel is x 5..15, and again 25..35.
        using var stage = new Stage(45, 20, texture => PaintBrush.Pattern(texture, new Size(2, 2), new Size(20, 20), new Point(5, 0), nearest: true), Quad);
        byte[] pixels = stage.Render();
        AssertColor(At(pixels, 45, 10, 5), Red, 2, "first tile");
        AssertColor(At(pixels, 45, 20, 5), Green, 2, "first tile, second texel");
        AssertColor(At(pixels, 45, 30, 5), Red, 2, "second tile");
        AssertColor(At(pixels, 45, 2, 5), Green, 2, "before the origin, the tile before it");
    }

    [TestMethod]
    public void APictureThatIsPartOfATextureWrapsInsideItsSource()
    {
        // The 2 by 2 picture is the top-left of a 4 by 2 texture whose other texels are black: repeating never reads them.
        byte[] wide =
        [
            255, 0, 0, 255, 0, 255, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255,
            0, 0, 255, 255, 255, 255, 255, 255, 0, 0, 0, 255, 0, 0, 0, 255,
        ];
        using var stage = new Stage(40, 20, texture => PaintBrush.Image(texture, new Rect(0, 0, 2, 2), Ten, BrushWrap.Repeat, BrushWrap.Repeat, nearest: true),
            wide, size: new PixelSize(4, 2));
        byte[] pixels = stage.Render();
        AssertColor(At(pixels, 40, 25, 5), Red, 2, "repeated");
        AssertColor(At(pixels, 40, 35, 5), Green, 2, "repeated, second texel");
    }

    [TestMethod]
    public void ATextureThatIsNotThereOrAnEmptySourcePaintsNothing()
    {
        using var stage = new Stage(20, 20, _ => PaintBrush.Image(new TextureId(99), new Size(2, 2), Ten), Quad);
        Assert.AreEqual((0, 0, 0), At(stage.Render(), 20, 5, 5));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Image(new TextureId(1), new Size(0, 2), Ten));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Image(new TextureId(1), new Size(2, 2), new AffineTransform(float.NaN, 0, 0, 1, 0, 0)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Pattern(new TextureId(1), new Size(2, 2), new Size(0, 4), default));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PaintBrush.Image(new TextureId(1), new Size(2, 2), Ten, (BrushWrap)7));
    }

    [TestMethod]
    public void ATextureWrittenAgainShowsInTheReplayedSceneAndDamagesThePathThatReadsIt()
    {
        using var stage = new Stage(20, 20, texture => PaintBrush.Image(texture, new Size(2, 2), Ten, nearest: true), Quad);
        AssertColor(At(stage.Render(), 20, 5, 5), Red, 2, "before");

        byte[] changed = [0, 255, 255, 255, 0, 255, 0, 255, 0, 0, 255, 255, 255, 255, 255, 255];
        stage.Ui.Renderer.UpdateTexture(stage.Texture, 0, 0, 2, 2, changed);
        AssertColor(At(stage.Render(), 20, 5, 5), (0, 255, 255), 2, "after, the same scene replayed");

        // What the damage tracker makes of it: a path that reads the texture is damaged where a texel changed, one that does not is not.
        TextureId texture = stage.Texture;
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
    public void APaintSinkIsHandedTheImageBrush()
    {
        var builder = new PathBuilder().MoveTo(0, 0).LineTo(30, 0).LineTo(30, 20).Close();
        PaintBrush Make() => PaintBrush.Image(new TextureId(5), new Rect(2, 4, 8, 6), new AffineTransform(2, 0, 0, 2, 1, 1), BrushWrap.Repeat, BrushWrap.Mirror,
            nearest: true, opacity: 0.5f, straightAlpha: true);
        using var ui = Harness.Open(new TestOptions { PaintsIntoSink = true }, () => new Canvas(48, 40, c => c.DrawPath(builder, new Point(4, 4), 1, Make())));

        string dump = ui.Window.RecordingSink!.Describe();
        StringAssert.Contains(dump, "Image texture=5");
        StringAssert.Contains(dump, "wrap=Repeat,Mirror nearest=1 straight=1");
        StringAssert.Contains(dump, "opacity=0.5");

        PaintBrush brush = Make();
        Assert.AreEqual(PaintBrushKind.Image, brush.Kind);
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
        var paint = new PathPaint { Kind = PathPaintKind.Image, Texture = new TextureId(3), Source = new Rect(0, 0, 2, 2), G = 1 };
        Assert.AreEqual(paint, paint with { });
        foreach (PathPaint other in new[] { paint with { Texture = new TextureId(4) }, paint with { Source = new Rect(0, 0, 2, 3) }, paint with { G = 5 } })
        {
            Assert.AreNotEqual(paint, other);
            Assert.AreNotEqual(paint.GetHashCode(), other.GetHashCode());
        }
    }

    [TestMethod]
    public void AnImageMovingEveryFrameAllocatesNothingOnceWarm()
    {
        float t = 0;
        uint texture = 0;
        Canvas? canvas = null;
        using var ui = Harness.Open(() => canvas = new Canvas(60, 60, c =>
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
