using Fuju.Graphics;
using Fuju.Web.Tests.Support;

namespace Fuju.Web.Tests.Browser;

/// <summary>Pixel tests of clipping, sprites, textures and ordering across batches, on both web renderers in each browser (the Direct3D 11 renderer's tests, ported).</summary>
[TestClass]
public sealed class ClipAndSpriteRenderingTests
{
    private static readonly Color Black = new(0, 0, 0, 1);
    private static readonly Color White = new(1, 1, 1, 1);
    private static readonly Color Red = new(1, 0, 0, 1);
    private static readonly Color Blue = new(0, 0, 1, 1);

    /// <summary>The coverage of texel (x, y) in <see cref="CreateGradientTexture"/>.</summary>
    private static byte Gradient(int x, int y) => (byte)((x * 8 + y) * 4);

    private static TextureId CreateGradientTexture(RemoteRenderer renderer)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(8, 8), TextureFormat.Alpha8);
        byte[] pixels = new byte[64];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
                pixels[y * 8 + x] = Gradient(x, y);
        }
        renderer.UpdateTexture(texture, 0, 0, 8, 8, pixels);
        return texture;
    }

    private static TextureId CreateSolidTexture(RemoteRenderer renderer, int size, byte value)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Alpha8);
        byte[] pixels = new byte[size * size];
        pixels.AsSpan().Fill(value);
        renderer.UpdateTexture(texture, 0, 0, size, size, pixels);
        return texture;
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void RectangularClipConfinesQuadsAndSprites(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = CreateSolidTexture(renderer, 32, 255);
        try
        {
            SceneScript scene = new();
            uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(20, 20, 30, 30) });
            scene.Add(Prim.Quad(0, 0, 100, 100, Red, clip));
            scene.Add(Prim.Sprite(texture, new Rect(40, 40, 20, 20), new Rect(0, 0, 20, 20), White, clip));
            scene.Add(Prim.Quad(70, 70, 10, 10, Blue)); // Clip 0: unbounded.
            Image image = OffscreenRenderer.Render(renderer, scene, 100, 100, Black);

            image.AssertPixel(19, 30, Black, what: "left of the clip");
            image.AssertPixel(20, 30, Red, what: "first column inside");
            image.AssertPixel(49, 30, Red, what: "last column inside");
            image.AssertPixel(50, 30, Black, what: "right of the clip");
            image.AssertPixel(30, 19, Black, what: "above the clip");
            image.AssertPixel(30, 49, Red, what: "last row inside");
            image.AssertPixel(30, 50, Black, what: "below the clip");
            image.AssertPixel(45, 45, White, what: "clipped sprite inside");
            image.AssertPixel(52, 45, Black, what: "clipped sprite outside");
            image.AssertPixel(45, 52, Black, what: "clipped sprite outside");
            image.AssertPixel(75, 75, Blue, what: "unclipped quad");
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void RoundedClipCutsTheCornersOfQuadsAndSprites(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = CreateSolidTexture(renderer, 64, 255);
        try
        {
            // Clip 20..60 with radius 10: corner circles centred 10 px in from each corner.
            SceneScript scene = new();
            uint clip = scene.AddClip(new ClipRect { Bounds = new Rect(20, 20, 40, 40), CornerRadii = new CornerRadii(10) });
            scene.Add(Prim.Quad(0, 0, 100, 100, Red, clip));
            uint spriteClip = scene.AddClip(new ClipRect { Bounds = new Rect(70, 20, 20, 20), CornerRadii = new CornerRadii(10, 0, 0, 0) });
            scene.Add(Prim.Sprite(texture, new Rect(70, 20, 20, 20), new Rect(0, 0, 20, 20), White, spriteClip));
            Image image = OffscreenRenderer.Render(renderer, scene, 100, 100, Black);

            image.AssertPixel(20, 20, Black, what: "corner pixel (distance 13.4)");
            image.AssertPixel(22, 22, Black, what: "outside the arc (distance 10.6)");
            image.AssertPixel(25, 25, Red, 1, "inside the arc (distance 6.4)");
            image.AssertPixel(40, 20, Red, 1, "straight top edge");
            image.AssertPixel(40, 19, Black, what: "above the clip");
            image.AssertPixel(59, 59, Black, what: "bottom-right corner pixel");
            image.AssertPixel(40, 40, Red, what: "centre");
            Assert.IsTrue(image.CountBetween(20, 20, 30, 30, Rgba.Of(Red), Rgba.Of(Black)) > 4, "anti-aliased arc");

            image.AssertPixel(70, 20, Black, what: "sprite: rounded top-left corner");
            image.AssertPixel(89, 20, White, what: "sprite: square top-right corner");
            image.AssertPixel(80, 30, White, what: "sprite: centre");
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void SpriteSamplesItsMaskTexelForTexel(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = CreateGradientTexture(renderer);
        try
        {
            SceneScript scene = new();
            scene.Add(Prim.Sprite(texture, new Rect(10, 10, 8, 8), new Rect(0, 0, 8, 8), White));
            Image image = OffscreenRenderer.Render(renderer, scene, 32, 32, new Color(0, 0, 0, 0));

            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    byte v = Gradient(x, y);
                    image.AssertPixel(10 + x, 10 + y, new Rgba(v, v, v, v), 0, "texel " + x + ", " + y);
                }
            }
            image.AssertPixel(9, 10, new Rgba(0, 0, 0, 0));
            image.AssertPixel(18, 10, new Rgba(0, 0, 0, 0));
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void SpriteIsTintedByItsColour(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = CreateGradientTexture(renderer);
        try
        {
            SceneScript scene = new();
            scene.Add(Prim.Sprite(texture, new Rect(0, 0, 8, 8), new Rect(0, 0, 8, 8), new Color(1, 0.5f, 0.25f, 1)));
            scene.Add(Prim.Sprite(texture, new Rect(10, 0, 8, 8), new Rect(0, 0, 8, 8), new Color(0, 1, 0, 0.5f)));
            Image image = OffscreenRenderer.Render(renderer, scene, 20, 8, Black);

            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    float c = Gradient(x, y) / 255f;
                    image.AssertPixel(x, y, new Rgba((byte)MathF.Round(255 * c), (byte)MathF.Round(127.5f * c), (byte)MathF.Round(63.75f * c), 255), 1, "orange tint");
                    image.AssertPixel(10 + x, y, new Rgba(0, (byte)MathF.Round(127.5f * c), 0, 255), 1, "half-transparent green tint");
                }
            }
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void SpriteSamplesOnlyItsSourceRectangle(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = CreateGradientTexture(renderer);
        try
        {
            SceneScript scene = new();
            scene.Add(Prim.Sprite(texture, new Rect(30, 30, 4, 4), new Rect(2, 3, 4, 4), White));
            Image image = OffscreenRenderer.Render(renderer, scene, 40, 40, new Color(0, 0, 0, 0));

            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                {
                    byte v = Gradient(2 + x, 3 + y);
                    image.AssertPixel(30 + x, 30 + y, new Rgba(v, v, v, v), 0, "source texel " + (2 + x) + ", " + (3 + y));
                }
            }
            image.AssertPixel(29, 31, new Rgba(0, 0, 0, 0), what: "left of the sprite");
            image.AssertPixel(34, 31, new Rgba(0, 0, 0, 0), what: "right of the sprite");
            image.AssertPixel(31, 34, new Rgba(0, 0, 0, 0), what: "below the sprite");
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void RgbaTexturesAreSampledThroughTheirRedChannel(string browser, string backend)
    {
        // Mono sprites take their coverage from the first channel of any texture, as on Metal.
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = renderer.CreateTexture(new PixelSize(2, 1), TextureFormat.Rgba8);
        try
        {
            renderer.UpdateTexture(texture, 0, 0, 2, 1, [100, 1, 2, 3, 200, 4, 5, 6]);
            SceneScript scene = new();
            scene.Add(Prim.Sprite(texture, new Rect(0, 0, 2, 1), new Rect(0, 0, 2, 1), White));
            Image image = OffscreenRenderer.Render(renderer, scene, 2, 1, new Color(0, 0, 0, 0));
            image.AssertPixel(0, 0, new Rgba(100, 100, 100, 100));
            image.AssertPixel(1, 0, new Rgba(200, 200, 200, 200));
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void DrawOrderHoldsAcrossBatches(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = CreateSolidTexture(renderer, 16, 255);
        try
        {
            SceneScript scene = new();
            scene.Add(Prim.Quad(10, 10, 30, 30, Red));
            scene.Add(Prim.Sprite(texture, new Rect(20, 20, 8, 8), new Rect(0, 0, 8, 8), White));
            scene.Add(Prim.Quad(24, 24, 10, 10, Blue));
            Image image = OffscreenRenderer.Render(renderer, scene, 50, 50, Black);

            Assert.AreEqual(3, image.Batches, "quad, sprite, quad");
            image.AssertPixel(12, 12, Red, what: "first quad");
            image.AssertPixel(21, 21, White, what: "sprite over the first quad");
            image.AssertPixel(25, 25, Blue, what: "second quad over the sprite");
            image.AssertPixel(32, 32, Blue, what: "second quad over the first quad");
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void TextureUpdatesReplaceSubRectangles(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = CreateSolidTexture(renderer, 8, 0);
        try
        {
            renderer.UpdateTexture(texture, 2, 2, 3, 3, [200, 200, 200, 200, 200, 200, 200, 200, 200]);

            SceneScript scene = new();
            scene.Add(Prim.Sprite(texture, new Rect(10, 10, 8, 8), new Rect(0, 0, 8, 8), White));
            Image first = OffscreenRenderer.Render(renderer, scene, 20, 20, new Color(0, 0, 0, 0));
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    byte expected = x >= 2 && x < 5 && y >= 2 && y < 5 ? (byte)200 : (byte)0;
                    first.AssertPixel(10 + x, 10 + y, new Rgba(expected, expected, expected, expected), 0, "after the first update");
                }
            }

            // A second update between frames, with a row width that is not a multiple of four.
            renderer.UpdateTexture(texture, 5, 0, 3, 1, [10, 20, 30]);
            Image second = OffscreenRenderer.Render(renderer, scene, 20, 20, new Color(0, 0, 0, 0));
            second.AssertPixel(15, 10, new Rgba(10, 10, 10, 10));
            second.AssertPixel(16, 10, new Rgba(20, 20, 20, 20));
            second.AssertPixel(17, 10, new Rgba(30, 30, 30, 30));
            second.AssertPixel(13, 13, new Rgba(200, 200, 200, 200), what: "earlier update kept");
            second.AssertPixel(14, 10, new Rgba(0, 0, 0, 0));
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void BatchesWithADestroyedTextureAreSkipped(string browser, string backend)
    {
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        TextureId texture = CreateSolidTexture(renderer, 8, 255);
        renderer.DestroyTexture(texture);

        SceneScript scene = new();
        scene.Add(Prim.Sprite(texture, new Rect(0, 0, 8, 8), new Rect(0, 0, 8, 8), White));
        scene.Add(Prim.Quad(10, 0, 4, 4, Red));
        Image image = OffscreenRenderer.Render(renderer, scene, 16, 8, Black);

        image.AssertPixel(2, 2, Black);
        image.AssertPixel(11, 1, Red);
    }

    [TestMethod]
    [DataRow("chrome", "webgpu")]
    [DataRow("chrome", "webgl")]
    [DataRow("zen", "webgl")]
    [DataRow("zen-window", "webgpu")]
    [DataRow("safari", "webgpu")]
    [DataRow("safari", "webgl")]
    public void TexturesOfBothFormatsCanBeCreatedUpdatedAndDestroyed(string browser, string backend)
    {
        // The argument checks run in the page, where the renderer is (the Direct3D test's sequence).
        RemoteRenderer renderer = OffscreenRenderer.For(browser, backend);
        string failures = renderer.Session.EvaluateAsync("fujuTest.textureChecks('" + backend + "')").GetAwaiter().GetResult();
        Assert.AreEqual("\"\"", failures, browser + "/" + backend);
    }
}
