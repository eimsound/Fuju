using Fuju.Graphics;
using static Fuju.Testing.Tests.Rendering.ReferenceScenes;

namespace Fuju.Testing.Tests.Rendering;

/// <summary>Numeric tests of the software renderer, primitive by primitive.</summary>
[TestClass]
public sealed class SoftwareRendererTests
{
    private static Image Render(Scene scene, int width, int height, Color clear, SoftwareRenderer? renderer = null)
    {
        scene.Finish();
        var pixels = new byte[width * height * 4];
        (renderer ?? new SoftwareRenderer()).RenderToPixels(scene, new PixelSize(width, height), clear, pixels);
        return new Image(width, height, pixels);
    }

    private static void AssertPixel(Image image, int x, int y, Pixel expected, int tolerance = 0, string? what = null)
    {
        Pixel actual = image[x, y];
        Assert.IsLessThanOrEqualTo(tolerance, Pixel.Distance(actual, expected),
            "pixel (" + x + ", " + y + ")" + (what is null ? "" : " " + what) + ": expected " + expected + ", got " + actual);
    }

    private static Pixel P(int r, int g, int b, int a = 255) => new((byte)r, (byte)g, (byte)b, (byte)a);

    [TestMethod]
    public void AnEmptySceneIsTheClearColourPremultiplied()
    {
        Image image = Render(new Scene(), 4, 3, new Color(1, 0.5f, 0, 0.5f));
        AssertPixel(image, 0, 0, P(128, 64, 0, 128));
        AssertPixel(image, 3, 2, P(128, 64, 0, 128));
    }

    [TestMethod]
    public void ASolidFillCoversExactlyItsPixels()
    {
        var scene = new Scene();
        scene.Add(Quad(10, 10, 20, 20, Red));
        Image image = Render(scene, 64, 64, Black);
        AssertPixel(image, 10, 10, P(255, 0, 0));
        AssertPixel(image, 29, 29, P(255, 0, 0));
        AssertPixel(image, 9, 10, P(0, 0, 0));
        AssertPixel(image, 30, 10, P(0, 0, 0));
        AssertPixel(image, 10, 30, P(0, 0, 0));
    }

    [TestMethod]
    public void FractionalEdgesCoverHalfPixels()
    {
        var scene = new Scene();
        scene.Add(Quad(10.5f, 10, 10, 10, White));
        Image image = Render(scene, 32, 32, Black);
        AssertPixel(image, 9, 15, P(0, 0, 0));
        AssertPixel(image, 10, 15, P(128, 128, 128));
        AssertPixel(image, 15, 15, P(255, 255, 255));
        AssertPixel(image, 20, 15, P(128, 128, 128));
        AssertPixel(image, 21, 15, P(0, 0, 0));
    }

    [TestMethod]
    public void TranslucentFillsBlendInPremultipliedSpace()
    {
        var scene = new Scene();
        scene.Add(Quad(0, 0, 8, 8, Red));
        scene.Add(Quad(2, 2, 4, 4, new Color(0, 1, 0, 0.25f)));
        Image image = Render(scene, 8, 8, Black);
        AssertPixel(image, 0, 0, P(255, 0, 0));
        AssertPixel(image, 3, 3, P(191, 64, 0), 1);
    }

    [TestMethod]
    public void EachCornerUsesItsOwnRadius()
    {
        var scene = new Scene();
        scene.Add(Quad(10, 10, 80, 60, White) with { CornerRadii = new CornerRadii(20, 10, 30, 0) });
        Image image = Render(scene, 100, 80, Black);
        AssertPixel(image, 50, 40, P(255, 255, 255));
        AssertPixel(image, 14, 14, P(0, 0, 0), what: "outside the radius-20 arc");
        AssertPixel(image, 20, 20, P(255, 255, 255), 1, "inside the radius-20 arc");
        AssertPixel(image, 10, 69, P(255, 255, 255), what: "the square bottom-left corner");
        AssertPixel(image, 89, 69, P(0, 0, 0), what: "outside the radius-30 arc");
        // A pixel the arc crosses is partly covered.
        int partial = 0;
        for (int x = 10; x < 30; x++)
        {
            byte g = image[x, 14].G;
            if (g is > 0 and < 255)
                partial++;
        }

        Assert.IsGreaterThan(0, partial, "the arc is anti-aliased");
    }

    [TestMethod]
    public void ABorderIsDrawnInsideTheBounds()
    {
        var scene = new Scene();
        scene.Add(Quad(10, 10, 20, 20, White) with { BorderColor = Blue, BorderWidths = new Edges(2, 2, 2, 2) });
        Image image = Render(scene, 40, 40, Black);
        AssertPixel(image, 9, 20, P(0, 0, 0), what: "outside");
        AssertPixel(image, 10, 20, P(0, 0, 255), what: "first border column");
        AssertPixel(image, 11, 20, P(0, 0, 255), what: "second border column");
        AssertPixel(image, 12, 20, P(255, 255, 255), what: "the fill");
        AssertPixel(image, 29, 20, P(0, 0, 255), what: "the right border");
    }

    [TestMethod]
    public void AClipCutsRectangularlyOrRoundly()
    {
        var scene = new Scene();
        uint rect = scene.AddClip(new ClipRect { Bounds = new Rect(5, 5, 10, 10) });
        uint rounded = scene.AddClip(new ClipRect { Bounds = new Rect(20, 0, 20, 20), CornerRadii = new CornerRadii(10) });
        scene.Add(Quad(0, 0, 20, 20, Red, rect));
        scene.Add(Quad(20, 0, 20, 20, Blue, rounded));
        Image image = Render(scene, 40, 20, White);
        AssertPixel(image, 4, 4, P(255, 255, 255), what: "outside the rectangular clip");
        AssertPixel(image, 5, 5, P(255, 0, 0));
        AssertPixel(image, 15, 10, P(255, 255, 255));
        AssertPixel(image, 20, 0, P(255, 255, 255), what: "the rounded clip's corner");
        AssertPixel(image, 30, 10, P(0, 0, 255), what: "the rounded clip's centre");
        // (20.5, 10.5) lies 9.51 px from the corner circles' common centre (30, 10): 98.7 % covered.
        AssertPixel(image, 20, 10, P(3, 3, 255), 1, "the rounded clip's left edge, near the circle's axis");
    }

    [TestMethod]
    public void AMonoSpriteTintsItsMaskTexelForTexel()
    {
        var renderer = new SoftwareRenderer();
        TextureId mask = renderer.CreateTexture(new PixelSize(2, 2), TextureFormat.Alpha8);
        renderer.UpdateTexture(mask, 0, 0, 2, 2, [255, 0, 128, 64]);
        var scene = new Scene();
        scene.Add(new MonoSprite { Texture = mask, Bounds = new Rect(1, 1, 2, 2), Source = new Rect(0, 0, 2, 2), Color = Red });
        scene.Add(new MonoSprite { Texture = mask, Bounds = new Rect(4, 0, 4, 4), Source = new Rect(0, 0, 2, 2), Color = White });
        Image image = Render(scene, 8, 4, Black, renderer);
        AssertPixel(image, 1, 1, P(255, 0, 0));
        AssertPixel(image, 2, 1, P(0, 0, 0));
        AssertPixel(image, 1, 2, P(128, 0, 0));
        AssertPixel(image, 2, 2, P(64, 0, 0));
        AssertPixel(image, 5, 1, P(255, 255, 255), what: "scaled up: each texel covers two pixels");
        AssertPixel(image, 7, 3, P(64, 64, 64));
    }

    [TestMethod]
    public void APolySpriteSamplesNearestOrBilinearly()
    {
        var renderer = new SoftwareRenderer();
        TextureId image2x1 = renderer.CreateTexture(new PixelSize(2, 1), TextureFormat.Rgba8Premultiplied);
        renderer.UpdateTexture(image2x1, 0, 0, 2, 1, [255, 0, 0, 255, 0, 0, 255, 255]);
        var scene = new Scene();
        scene.Add(new PolySprite { Texture = image2x1, Bounds = new Rect(0, 0, 4, 1), Source = new Rect(0, 0, 2, 1), Tint = White, Nearest = 1 });
        scene.Add(new PolySprite { Texture = image2x1, Bounds = new Rect(0, 1, 8, 1), Source = new Rect(0, 0, 2, 1), Tint = White });
        Image image = Render(scene, 8, 2, Black, renderer);
        AssertPixel(image, 1, 0, P(255, 0, 0));
        AssertPixel(image, 2, 0, P(0, 0, 255));
        AssertPixel(image, 0, 1, P(255, 0, 0), what: "clamped to the first texel's centre");
        AssertPixel(image, 7, 1, P(0, 0, 255), what: "clamped to the last texel's centre");
        // Pixel 4's centre (4.5) maps to texel position 1.125: a quarter of the way past the first texel's
        // centre at 0.5 towards the second's at 1.5, sixty-two per cent of the way.
        AssertPixel(image, 4, 1, P(96, 0, 159), 1, "between the two texels");
    }

    [TestMethod]
    public void ADropShadowFollowsTheGaussianIntegral()
    {
        var scene = new Scene();
        var shadow = new ShadowPrimitive
        {
            Bounds = new Rect(30, 30, 40, 40),
            ShapeBounds = new Rect(30, 30, 40, 40),
            Color = Black,
            Sigma = 5,
        };
        scene.Add(shadow);
        Image image = Render(scene, 100, 100, Color.Transparent);
        AssertPixel(image, 50, 50, P(0, 0, 0, 0), what: "cut out under the box");
        // At the middle of an edge, half a pixel outside, a straight edge's coverage is 1/2 - erf(0.5 / (5 sqrt 2)) / 2.
        int expected = (int)MathF.Round(255 * (0.5f - 0.5f * Erf(0.5f / (5 * MathF.Sqrt(2)))));
        AssertPixel(image, 29, 50, P(0, 0, 0, expected), 2, "just outside the left edge");
        Assert.IsGreaterThan(image[20, 50].A, image[25, 50].A, "the shadow fades outwards");
        AssertPixel(image, 5, 50, P(0, 0, 0, 0), 1, "five standard deviations away");
    }

    private static float Erf(float x)
    {
        double a = Math.Abs(x), t = 1 / (1 + 0.3275911 * a);
        double y = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-a * a);
        return (float)(x < 0 ? -y : y);
    }

    [TestMethod]
    public void AnInsetShadowStaysInsideItsBox()
    {
        var scene = new Scene();
        scene.Add(new ShadowPrimitive { Inset = 1, Bounds = new Rect(10, 10, 40, 40), ShapeBounds = new Rect(14, 14, 32, 32), Color = Black, Sigma = 2 });
        Image image = Render(scene, 60, 60, Color.Transparent);
        AssertPixel(image, 5, 30, P(0, 0, 0, 0), what: "outside the box");
        AssertPixel(image, 30, 30, P(0, 0, 0, 0), 1, "deep inside the shape");
        Assert.IsGreaterThan(200, image[10, 30].A, "the box's edge is dark");
    }

    [TestMethod]
    public void UnderlinesAreStraightOrFollowASine()
    {
        var scene = new Scene();
        scene.Add(new Underline { Bounds = new Rect(0, 1, 20, 2), Color = Black, Thickness = 2 });
        scene.Add(new Underline { Bounds = new Rect(0, 6, 40, 8), Color = Black, Thickness = 1, Amplitude = 3, Wavelength = 20, Wavy = 1 });
        Image image = Render(scene, 40, 16, White);
        AssertPixel(image, 5, 1, P(0, 0, 0));
        AssertPixel(image, 5, 2, P(0, 0, 0));
        AssertPixel(image, 5, 3, P(255, 255, 255));
        // At x = 5.5 the phase is 5.5 / 20 of a turn: the curve, 10 + 3 sin(phase), lies at y = 12.96.
        Assert.IsLessThan(128, (int)image[5, 12].R, "dark on the curve");
        AssertPixel(image, 5, 8, P(255, 255, 255), what: "away from the curve");
        // Half a wavelength later the curve is at 10 - 2.96 = 7.04.
        Assert.IsLessThan(128, (int)image[15, 7].R, "dark on the curve's other crest");
    }

    [TestMethod]
    public void AGroupLayerShowsOnlyItsTopChildWhereChildrenOverlap()
    {
        Image image = Render(Layers().First().Build(new SoftwareRenderer()), 100, 100, White);
        AssertPixel(image, 40, 40, P(128, 128, 255), 1, "blue at 50 % over white");
        AssertPixel(image, 15, 15, P(255, 128, 128), 1, "red at 50 % over white");
        AssertPixel(image, 90, 90, P(255, 255, 255));
    }

    [TestMethod]
    public void ARoundedLayerClipsItsResult()
    {
        var scene = new Scene();
        scene.PushLayer(new LayerOptions { Opacity = 1, HasShape = true, Shape = new ClipRect { Bounds = new Rect(20, 20, 40, 40), CornerRadii = new CornerRadii(10) } });
        scene.Add(Quad(0, 0, 80, 80, Red));
        scene.PopLayer();
        Image image = Render(scene, 80, 80, White);
        AssertPixel(image, 10, 40, P(255, 255, 255));
        AssertPixel(image, 20, 20, P(255, 255, 255));
        AssertPixel(image, 40, 40, P(255, 0, 0));
        AssertPixel(image, 40, 20, P(255, 0, 0), 1);
    }

    [TestMethod]
    public void ABackdropBlurMixesWhatLiesBehind()
    {
        foreach (Case c in Backdrops())
        {
            Image image = Render(c.Build(new SoftwareRenderer()), c.Width, c.Height, c.Clear);
            Pixel inside = image[80, 55];
            Pixel outside = image[0, 100];
            Assert.AreEqual(P(255, 0, 0), outside, c.Name + ": the stripes outside the shape are sharp");
            Assert.IsTrue(inside.R > 100 && inside.B > 100, c.Name + ": red and blue stripes mix behind the shape, got " + inside);
        }
    }

    [TestMethod]
    public void RenderKeepsTheFrameForCapture()
    {
        var renderer = new SoftwareRenderer();
        Assert.IsFalse(renderer.HasFrame);
        renderer.Resize(new PixelSize(4, 2));
        var scene = new Scene();
        scene.Add(Quad(1, 0, 1, 1, Green));
        scene.Finish();
        renderer.Render(scene, Black);
        Image frame = renderer.CaptureFrame();
        Assert.AreEqual(4, frame.Width);
        Assert.AreEqual(P(0, 255, 0), frame[1, 0]);
        Assert.AreEqual(P(0, 0, 0), frame[0, 0]);
        Assert.AreEqual(1, renderer.RenderCount);

        renderer.Resize(new PixelSize(8, 8));
        Assert.IsFalse(renderer.HasFrame, "a resize discards the frame");
        Assert.ThrowsExactly<InvalidOperationException>(() => renderer.CaptureFrame());
    }

    [TestMethod]
    public void TexturesAreCountedAndValidated()
    {
        var renderer = new SoftwareRenderer(maxTextureSize: 64);
        TextureId a = renderer.CreateTexture(new PixelSize(4, 4), TextureFormat.Alpha8);
        TextureId b = renderer.CreateTexture(new PixelSize(4, 4), TextureFormat.Rgba8);
        Assert.AreEqual(2, renderer.TextureCount);
        renderer.DestroyTexture(a);
        Assert.AreEqual(1, renderer.TextureCount);
        Assert.ThrowsExactly<ArgumentException>(() => renderer.UpdateTexture(a, 0, 0, 1, 1, [0]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.UpdateTexture(b, 3, 3, 2, 2, new byte[16]));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.CreateTexture(new PixelSize(65, 1), TextureFormat.Alpha8));
        Assert.IsFalse(((IRenderer)renderer).SupportsMipmaps);
        TextureId c = renderer.CreateTexture(new PixelSize(1, 1), TextureFormat.Alpha8);
        Assert.AreEqual(a, c, "a destroyed texture's id is reused");
    }

    [TestMethod]
    public void ASteadyFrameAllocatesNothing()
    {
        var renderer = new SoftwareRenderer();
        foreach (Case c in new[] { Layers().First(), Backdrops().First(), CounterLike(1), CounterLike(2) })
        {
            Scene scene = c.Build(renderer);
            scene.Finish();
            renderer.Resize(new PixelSize(c.Width, c.Height));
            renderer.Render(scene, c.Clear);
            renderer.Render(scene, c.Clear);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 3; i++)
                renderer.Render(scene, c.Clear);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, c.Name);
        }
    }

    [TestMethod]
    public void EveryReferenceSceneDrawsSomething()
    {
        var renderer = new SoftwareRenderer();
        foreach (Case c in All())
        {
            Image image = Render(c.Build(renderer), c.Width, c.Height, c.Clear, renderer);
            Pixel clear = Pixel.Of(c.Clear);
            int changed = 0;
            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                {
                    if (image[x, y] != clear)
                        changed++;
                }
            }

            Assert.IsGreaterThan(10, changed, c.Name);
        }
    }
}
