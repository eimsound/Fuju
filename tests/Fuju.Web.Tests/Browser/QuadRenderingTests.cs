using Fuju.Graphics;
using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

/// <summary>
/// Pixel tests of quads: fills, blending, anti-aliasing, corner radii and borders. The same assertions
/// as the Metal renderer's tests, on both web renderers in each browser (the Direct3D 11 renderer's tests, ported).
/// </summary>
[TestClass]
public sealed class QuadRenderingTests
{
    private static readonly Color Black = new(0, 0, 0, 1);
    private static readonly Color White = new(1, 1, 1, 1);
    private static readonly Color Red = new(1, 0, 0, 1);
    private static readonly Color Green = new(0, 1, 0, 1);
    private static readonly Color Blue = new(0, 0, 1, 1);

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void EmptySceneIsTheClearColour(string browser, string backend)
    {
        Image image = OffscreenRenderer.Render(browser, backend, new SceneScript(), 16, 8, new Color(0.2f, 0.4f, 0.6f, 1));
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 16; x++)
                image.AssertPixel(x, y, new Rgba(51, 102, 153, 255), 1);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void SolidFillCoversExactlyItsPixels(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Quad(10, 10, 20, 20, Red));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 64, 64, Black);

        image.AssertPixel(10, 10, Red, what: "top-left pixel");
        image.AssertPixel(29, 29, Red, what: "bottom-right pixel");
        image.AssertPixel(20, 20, Red, what: "centre");
        image.AssertPixel(9, 10, Black, what: "left of the quad");
        image.AssertPixel(30, 10, Black, what: "right of the quad");
        image.AssertPixel(10, 9, Black, what: "above the quad");
        image.AssertPixel(10, 30, Black, what: "below the quad");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void FractionalEdgesCoverHalfPixels(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Quad(10.5f, 10, 10, 10, White));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 32, 32, Black);

        image.AssertPixel(9, 15, Black, what: "outside the left edge");
        image.AssertPixel(10, 15, new Rgba(128, 128, 128, 255), 1, "half-covered left pixel");
        image.AssertPixel(11, 15, White, 1, "inside");
        image.AssertPixel(19, 15, White, 1, "inside");
        image.AssertPixel(20, 15, new Rgba(128, 128, 128, 255), 1, "half-covered right pixel");
        image.AssertPixel(21, 15, Black, what: "outside the right edge");
        image.AssertPixel(15, 9, Black, what: "above the top edge");
        image.AssertPixel(15, 10, White, 1, "top row");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void TranslucentFillBlendsOverTheClearColour(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Quad(0, 0, 8, 8, new Color(1, 0, 0, 0.5f)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 8, 8, Blue);

        image.AssertPixel(4, 4, new Rgba(128, 0, 128, 255), 1);
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void TranslucentFillBlendsOverAnotherQuad(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Quad(0, 0, 8, 8, Red));
        scene.Add(Prim.Quad(2, 2, 4, 4, new Color(0, 1, 0, 0.25f)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 8, 8, Black);

        image.AssertPixel(0, 0, Red);
        image.AssertPixel(3, 3, new Rgba(191, 64, 0, 255), 1);
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void TranslucentClearColourIsStoredPremultiplied(string browser, string backend)
    {
        Image image = OffscreenRenderer.Render(browser, backend, new SceneScript(), 4, 4, new Color(1, 0.5f, 0, 0.5f));
        image.AssertPixel(1, 1, new Rgba(128, 64, 0, 128), 1);
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void LaterQuadsAreDrawnOverEarlierOnes(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Quad(0, 0, 10, 10, Red));
        scene.Add(Prim.Quad(5, 5, 10, 10, Green));
        scene.Add(Prim.Quad(20, 0, 5, 5, Blue)); // Overlaps nothing: may share the first order.
        Image image = OffscreenRenderer.Render(browser, backend, scene, 32, 16, Black);

        image.AssertPixel(2, 2, Red);
        image.AssertPixel(7, 7, Green, what: "overlap");
        image.AssertPixel(12, 12, Green);
        image.AssertPixel(22, 2, Blue);
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void EachCornerUsesItsOwnRadius(string browser, string backend)
    {
        // Bounds 10..90 x 10..70. Radii: top-left 20, top-right 10, bottom-right 30, bottom-left 0.
        SceneScript scene = new();
        scene.Add(Prim.Rounded(10, 10, 80, 60, White, new CornerRadii(20, 10, 30, 0)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 100, 80, Black);

        image.AssertPixel(50, 40, White, what: "centre");

        // Top-left, radius 20: centre of the corner circle at (30, 30).
        image.AssertPixel(10, 10, Black, what: "top-left corner pixel");
        image.AssertPixel(14, 14, Black, what: "outside the radius-20 arc");
        image.AssertPixel(20, 20, White, 1, "inside the radius-20 arc");
        image.AssertPixel(10, 30, White, 1, "start of the straight left edge");

        // Top-right, radius 10: centre (80, 20).
        image.AssertPixel(89, 10, Black, what: "top-right corner pixel");
        image.AssertPixel(85, 15, White, 1, "inside the radius-10 arc");

        // Bottom-right, radius 30: centre (60, 40).
        image.AssertPixel(89, 69, Black, what: "bottom-right corner pixel");
        image.AssertPixel(83, 63, Black, what: "outside the radius-30 arc");
        image.AssertPixel(75, 55, White, 1, "inside the radius-30 arc");

        // Bottom-left, radius 0: square.
        image.AssertPixel(10, 69, White, what: "square bottom-left corner");

        Rgba white = Rgba.Of(White);
        Rgba black = Rgba.Of(Black);
        Assert.IsTrue(image.CountBetween(10, 10, 30, 30, white, black) > 10, "anti-aliased pixels on the top-left arc");
        Assert.IsTrue(image.CountBetween(80, 10, 90, 20, white, black) > 4, "anti-aliased pixels on the top-right arc");
        Assert.IsTrue(image.CountBetween(60, 40, 90, 70, white, black) > 15, "anti-aliased pixels on the bottom-right arc");
        Assert.AreEqual(0, image.CountBetween(10, 50, 30, 70, white, black), "no anti-aliasing at the square corner");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void ArcCoverageIsMonotonicAndSymmetric(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Rounded(0, 0, 40, 40, White, new CornerRadii(20)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 40, 40, Black);

        // A circle of radius 20: mirrored pixels have equal coverage.
        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                byte v = image[x, y].R;
                Assert.AreEqual(v, image[39 - x, y].R, 1, "horizontal symmetry");
                Assert.AreEqual(v, image[x, 39 - y].R, 1, "vertical symmetry");
                Assert.AreEqual(v, image[y, x].R, 1, "diagonal symmetry");
            }
        }

        // Along the diagonal, coverage rises from 0 to full.
        int previous = -1;
        for (int i = 0; i < 20; i++)
        {
            int v = image[i, i].R;
            Assert.IsTrue(v >= previous, "coverage along the diagonal decreased at " + i);
            previous = v;
        }
        Assert.AreEqual(0, image[0, 0].R);
        Assert.AreEqual(255, image[19, 19].R);
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void BordersHaveTheirOwnWidthOnEachSide(string browser, string backend)
    {
        // Bounds 20..80 on both axes. Left 2, top 4, right 6, bottom 8.
        SceneScript scene = new();
        scene.Add(Prim.Bordered(20, 20, 60, 60, White, Blue, new Edges(2, 4, 6, 8)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 100, 100, Black);

        image.AssertPixel(19, 50, Black, what: "outside the left border");
        image.AssertPixel(20, 50, Blue, 1, "left border");
        image.AssertPixel(21, 50, Blue, 1, "left border");
        image.AssertPixel(22, 50, White, 1, "fill after the left border");

        image.AssertPixel(50, 23, Blue, 1, "top border");
        image.AssertPixel(50, 24, White, 1, "fill after the top border");

        image.AssertPixel(73, 50, White, 1, "fill before the right border");
        image.AssertPixel(74, 50, Blue, 1, "right border");
        image.AssertPixel(79, 50, Blue, 1, "right border");
        image.AssertPixel(80, 50, Black, what: "outside the right border");

        image.AssertPixel(50, 71, White, 1, "fill before the bottom border");
        image.AssertPixel(50, 72, Blue, 1, "bottom border");
        image.AssertPixel(50, 79, Blue, 1, "bottom border");

        image.AssertPixel(20, 20, Blue, 1, "square corner");
        image.AssertPixel(79, 79, Blue, 1, "square corner");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void RoundedBorderFollowsTheArc(string browser, string backend)
    {
        // Radius 16, border 4: the corner circle is centred at (36, 36); the border ring spans
        // distances 12 to 16 from it.
        SceneScript scene = new();
        scene.Add(Prim.Bordered(20, 20, 60, 60, White, Blue, new Edges(4), new CornerRadii(16)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 100, 100, Black);

        image.AssertPixel(22, 22, Black, what: "outside the arc (distance 19)");
        image.AssertPixel(26, 26, Blue, 1, "in the border ring (distance 13.4)");
        image.AssertPixel(30, 30, White, 1, "inside the inner arc (distance 7.8)");
        image.AssertPixel(21, 50, Blue, 1, "straight left border");
        image.AssertPixel(24, 50, White, 1, "fill after the straight left border");
        image.AssertPixel(50, 50, White, what: "centre");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void UnequalBordersWithRadiiHaveAnEllipticalInnerEdge(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Bordered(20, 20, 60, 60, White, Blue, new Edges(2, 8, 2, 8), new CornerRadii(16)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 100, 100, Black);

        image.AssertPixel(21, 50, Blue, 1, "left border");
        image.AssertPixel(23, 50, White, 1, "after the left border");
        image.AssertPixel(50, 27, Blue, 1, "top border");
        image.AssertPixel(50, 28, White, 1, "after the top border");
        image.AssertPixel(26, 26, Blue, 1, "outside the inner ellipse, inside the outer arc");
        image.AssertPixel(30, 30, White, 1, "inside the inner ellipse");
        image.AssertPixel(22, 22, Black, what: "outside the outer arc");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void BorderOverTransparentFillDoesNotDarkenItsInnerEdge(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Bordered(10.25f, 10.25f, 40, 40, Color.Transparent, White, new Edges(3.5f), new CornerRadii(8)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 60, 60, Black);

        // Over a black background every pixel is grey: the colour channels must equal the alpha
        // (premultiplied white), so no pixel may come out darker than its coverage says.
        for (int y = 0; y < 60; y++)
        {
            for (int x = 0; x < 60; x++)
            {
                Rgba p = image[x, y];
                Assert.AreEqual(p.R, p.G);
                Assert.AreEqual(p.R, p.B);
            }
        }
        image.AssertPixel(30, 30, Black, what: "transparent fill");
        image.AssertPixel(11, 30, White, 1, "border");
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void ZeroWidthBordersDrawNothing(string browser, string backend)
    {
        SceneScript scene = new();
        scene.Add(Prim.Bordered(10, 10, 20, 20, Red, Blue, new Edges(0)));
        Image image = OffscreenRenderer.Render(browser, backend, scene, 40, 40, Black);

        image.AssertPixel(10, 10, Red);
        image.AssertPixel(29, 20, Red);
        image.AssertPixel(30, 20, Black);
    }
}
