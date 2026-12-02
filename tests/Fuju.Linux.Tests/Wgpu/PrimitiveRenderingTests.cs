using Fuju.Graphics;
using Fuju.Wgpu;
using Fuju.Linux.Tests.Support;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// Pixel tests of shadows, underlines and colour sprites, at device scales 1 and 2: the scenes, references and
/// tolerances of <c>Fuju.Apple.Tests/Metal/PrimitiveRenderingTests</c>, on wgpu's Vulkan and GL back ends, each with
/// storage buffers and with data textures. Each test writes its largest difference, so the margin is visible.
/// </summary>
[TestClass]
public sealed class PrimitiveRenderingTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color Clear = new(0, 0, 0, 0);

    // ---- Shadows ----

    /// <summary>erf, Abramowitz and Stegun 7.1.26 in double precision (absolute error below 1.5e-7).</summary>
    private static double Erf(double x)
    {
        double a = Math.Abs(x);
        double t = 1 / (1 + 0.3275911 * a);
        double y = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t * Math.Exp(-a * a);
        return x < 0 ? -y : y;
    }

    /// <summary>
    /// The reference: the coverage of a rounded rectangle convolved with a Gaussian, at a pixel centre. Exact along x
    /// for every row; along y a midpoint sum over rows a twentieth of a standard deviation apart, with every corner's
    /// own radius on each side.
    /// </summary>
    internal static double BlurredRoundedRect(double px, double py, Rect shape, CornerRadii radii, double sigma)
    {
        double k = 1 / (sigma * Math.Sqrt(2));
        double y0 = Math.Max(shape.Y, py - 6 * sigma), y1 = Math.Min(shape.Bottom, py + 6 * sigma);
        if (y1 <= y0)
            return 0;
        int steps = Math.Max(200, (int)Math.Ceiling((y1 - y0) / (sigma / 20)));
        double h = (y1 - y0) / steps;
        double total = 0;
        for (int i = 0; i < steps; i++)
        {
            double y = y0 + (i + 0.5) * h;
            double left = shape.X + Inset(y, shape, radii.TopLeft, radii.BottomLeft);
            double right = shape.Right - Inset(y, shape, radii.TopRight, radii.BottomRight);
            if (right <= left)
                continue;
            double row = 0.5 * (Erf((right - px) * k) - Erf((left - px) * k));
            double weight = Math.Exp(-(y - py) * (y - py) / (2 * sigma * sigma)) / (sigma * Math.Sqrt(2 * Math.PI)) * h;
            total += row * weight;
        }

        return total;
    }

    private static double Inset(double y, Rect shape, float top, float bottom)
    {
        double r = Math.Min(y < shape.Y + shape.Height / 2 ? top : bottom, Math.Min(shape.Width, shape.Height) / 2);
        double dy = y < shape.Y + shape.Height / 2 ? shape.Y + r - y : y - (shape.Bottom - r);
        return dy > 0 && r > 0 ? r - Math.Sqrt(Math.Max(0, r * r - dy * dy)) : 0;
    }

    private static ShadowPrimitive DropShadow(Rect box, CornerRadii radii, float dx, float dy, float sigma, Color color) => new()
    {
        Bounds = box,
        CornerRadii = radii,
        ShapeBounds = box.Offset(dx, dy),
        ShapeRadii = radii,
        Color = color,
        Sigma = sigma,
    };

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan, 1f, 0f, 2f)]
    [DataRow(OffscreenRenderer.VulkanTexels, 1f, 8f, 16f)]
    [DataRow(OffscreenRenderer.Gl, 1f, 8f, 4f)]
    [DataRow(OffscreenRenderer.GlTexels, 2f, 24f, 6f)]
    public void ADropShadowMatchesTheBlurredRoundedRectangleWithin1Percent(string adapter, float scale, float radius, float sigma)
    {
        // A black shadow under a box: outside the box the target's alpha is the shadow's coverage.
        int size = (int)(160 * scale);
        var box = new Rect(40 * scale, 40 * scale, 80 * scale, 50 * scale);
        var radii = new CornerRadii(radius * scale, radius * scale, radius * scale * 0.5f, radius * scale);
        ShadowPrimitive shadow = DropShadow(box, radii, 0, 6 * scale, sigma * scale, new Color(0, 0, 0, 1));
        Scene scene = new();
        scene.Add(shadow);
        Image image = OffscreenRenderer.Render(adapter, scene, size, size, Clear);

        double worst = 0;
        int compared = 0;
        for (int y = 0; y < size; y += 2)
        {
            for (int x = 0; x < size; x += 2)
            {
                double cx = x + 0.5, cy = y + 0.5;
                // Outside the box by more than a pixel, where its own anti-aliasing plays no part.
                if (cx > box.X - 1 && cx < box.Right + 1 && cy > box.Y - 1 && cy < box.Bottom + 1)
                    continue;
                double expected = BlurredRoundedRect(cx, cy, shadow.ShapeBounds, shadow.ShapeRadii, shadow.Sigma) * 255;
                worst = Math.Max(worst, Math.Abs(image[x, y].A - expected));
                compared++;
            }
        }

        TestContext.WriteLine($"{adapter}, scale {scale}, radius {radius}, sigma {sigma}: {compared} pixels, largest difference {worst:F2} of 255");
        Assert.IsTrue(worst <= 2.6, $"largest difference {worst:F2} of 255 (tolerance 2.6, 1 %)");
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan, 1f)]
    [DataRow(OffscreenRenderer.GlTexels, 2f)]
    public void ASharpRectangleShadowIsTheProductOfTwoErfDifferences(string adapter, float scale)
    {
        // Without corner radii the blurred rectangle has an exact closed form.
        int size = (int)(100 * scale);
        var shape = new Rect(30 * scale, 30 * scale, 40 * scale, 30 * scale);
        float sigma = 3 * scale;
        Scene scene = new();
        scene.Add(new ShadowPrimitive { Bounds = new Rect(-10, -10, 1, 1), ShapeBounds = shape, Sigma = sigma, Color = new Color(0, 0, 0, 1) });
        Image image = OffscreenRenderer.Render(adapter, scene, size, size, Clear);

        double k = 1 / (sigma * Math.Sqrt(2));
        double worst = 0;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                double cx = x + 0.5, cy = y + 0.5;
                double expected = 0.25 * (Erf((shape.Right - cx) * k) - Erf((shape.X - cx) * k)) * (Erf((shape.Bottom - cy) * k) - Erf((shape.Y - cy) * k));
                worst = Math.Max(worst, Math.Abs(image[x, y].A - expected * 255));
            }
        }

        TestContext.WriteLine($"{adapter}, scale {scale}: largest difference {worst:F2} of 255");
        Assert.IsTrue(worst <= 1.0, $"largest difference {worst:F2} of 255");
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.VulkanTexels, 1f)]
    [DataRow(OffscreenRenderer.Gl, 2f)]
    public void FluentElevationShadowsCompositeAsTheirTwoLayers(string adapter, float scale)
    {
        // Fluent 2 shadow16: 0 0 2px rgba(0,0,0,0.12), 0 8px 16px rgba(0,0,0,0.14). Blur radii are halved into σ.
        int size = (int)(200 * scale);
        var box = new Rect(50 * scale, 50 * scale, 100 * scale, 60 * scale);
        var radii = new CornerRadii(8 * scale);
        ShadowPrimitive ambient = DropShadow(box, radii, 0, 0, 1 * scale, new Color(0, 0, 0, 0.12f));
        ShadowPrimitive key = DropShadow(box, radii, 0, 8 * scale, 8 * scale, new Color(0, 0, 0, 0.14f));
        Scene scene = new();
        scene.Add(ambient);
        scene.Add(key);
        scene.Add(new Quad { Bounds = box, Background = new Color(1, 1, 1, 1), CornerRadii = radii });
        Image image = OffscreenRenderer.Render(adapter, scene, size, size, new Color(0.98f, 0.98f, 0.98f, 1));

        double worst = 0;
        for (int y = 0; y < size; y += 2)
        {
            for (int x = 0; x < size; x += 2)
            {
                double cx = x + 0.5, cy = y + 0.5;
                if (cx > box.X - 1 && cx < box.Right + 1 && cy > box.Y - 1 && cy < box.Bottom + 1)
                    continue;
                double a = 0.12 * BlurredRoundedRect(cx, cy, ambient.ShapeBounds, radii, ambient.Sigma);
                double b = 0.14 * BlurredRoundedRect(cx, cy, key.ShapeBounds, radii, key.Sigma);
                double expected = 0.98 * (1 - a) * (1 - b) * 255;
                worst = Math.Max(worst, Math.Abs(image[x, y].R - expected));
            }
        }

        TestContext.WriteLine($"{adapter}, scale {scale}: largest difference {worst:F2} of 255");
        Assert.IsTrue(worst <= 1.5, $"largest difference {worst:F2} of 255");
        image.AssertPixel((int)(box.X + box.Width / 2), (int)(box.Y + box.Height / 2), new Color(1, 1, 1, 1), what: "the box itself");
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan, 1f)]
    [DataRow(OffscreenRenderer.GlTexels, 2f)]
    public void ADropShadowIsCutOutUnderItsBoxAndAnInsetOneStaysInside(string adapter, float scale)
    {
        int size = (int)(120 * scale);
        var box = new Rect(30 * scale, 30 * scale, 60 * scale, 60 * scale);
        Scene scene = new();
        scene.Add(DropShadow(box, new CornerRadii(6 * scale), 0, 0, 4 * scale, new Color(0, 0, 0, 1)));
        Image drop = OffscreenRenderer.Render(adapter, scene, size, size, Clear);
        drop.AssertPixel(size / 2, size / 2, new Rgba(0, 0, 0, 0), what: "nothing under a translucent box");
        Assert.IsTrue(drop[(int)(box.X - 2), size / 2].A > 60, "the shadow just outside the edge");

        // Inset: the box minus the shape shrunk by a spread of 10 and blurred.
        Rect shape = new(box.X + 10 * scale, box.Y + 10 * scale, box.Width - 20 * scale, box.Height - 20 * scale);
        Scene inset = new();
        inset.Add(new ShadowPrimitive { Inset = 1, Bounds = box, CornerRadii = new CornerRadii(6 * scale), ShapeBounds = shape, ShapeRadii = default, Sigma = 2 * scale, Color = new Color(0, 0, 0, 1) });
        Image inner = OffscreenRenderer.Render(adapter, inset, size, size, Clear);
        inner.AssertPixel((int)(box.X - 2), size / 2, new Rgba(0, 0, 0, 0), what: "nothing outside the box");
        inner.AssertPixel((int)(box.X + 2), size / 2, new Rgba(0, 0, 0, 255), 1, "full inside the edge");
        inner.AssertPixel(size / 2, size / 2, new Rgba(0, 0, 0, 0), 1, "clear in the middle");
        double expected = (1 - BlurredRoundedRect(shape.X + 0.5, size / 2 + 0.5, shape, default, 2 * scale)) * 255;
        Assert.AreEqual(expected, inner[(int)shape.X, size / 2].A, 2.6, "at the shape's edge");
    }

    // ---- Underlines ----

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan, 1f)]
    [DataRow(OffscreenRenderer.GlTexels, 2f)]
    public void AWavyUnderlineFollowsItsSine(string adapter, float scale)
    {
        int width = (int)(120 * scale), height = (int)(40 * scale);
        float t = scale, amplitude = scale, wavelength = 6 * scale;
        float centre = MathF.Floor(20 * scale) + (t % 2 == 1 ? 0.5f : 0);
        float half = amplitude + t / 2 + 1;
        var bounds = new Rect(10 * scale, centre - half, 100 * scale, 2 * half);
        Scene scene = new();
        scene.Add(new Underline { Wavy = 1, Bounds = bounds, Color = new Color(0, 0, 0, 1), Thickness = t, Amplitude = amplitude, Wavelength = wavelength });
        scene.Add(new Underline { Bounds = new Rect(10 * scale, 30 * scale, 50 * scale, scale), Color = new Color(1, 0, 0, 1) });
        Image image = OffscreenRenderer.Render(adapter, scene, width, height, Clear);

        double worstCentre = 0;
        for (int x = (int)bounds.X; x < (int)bounds.Right; x++)
        {
            double cx = x + 0.5;
            double curve = centre + amplitude * Math.Sin(2 * Math.PI * (cx - bounds.X) / wavelength);
            double slope = amplitude * 2 * Math.PI / wavelength * Math.Cos(2 * Math.PI * (cx - bounds.X) / wavelength);
            double inked = 0, weighted = 0;
            for (int y = 0; y < (int)(28 * scale); y++) // above the straight line
            {
                double distance = Math.Abs(y + 0.5 - curve) / Math.Sqrt(1 + slope * slope);
                int alpha = image[x, y].A;
                if (distance > t / 2 + 1.5)
                    Assert.AreEqual(0, alpha, $"column {x}, row {y} is {distance:F2} px from the curve");
                inked += alpha;
                weighted += alpha * (y + 0.5);
            }

            Assert.IsTrue(inked > 0, $"column {x} has ink");
            worstCentre = Math.Max(worstCentre, Math.Abs(curve - weighted / inked));
            Assert.AreEqual(curve, weighted / inked, 0.6, $"column {x}: the ink is centred on the curve");
        }

        TestContext.WriteLine($"{adapter}, scale {scale}: largest distance of the ink's centre from the curve {worstCentre:F3} px (tolerance 0.6)");
        image.AssertPixel((int)(20 * scale), (int)(30 * scale), new Color(1, 0, 0, 1), what: "a straight line fills its bounds");
        image.AssertPixel((int)(20 * scale), (int)(31 * scale), Clear, what: "and nothing below");
    }

    // ---- Colour sprites ----

    /// <summary>A texture whose texel (x, y) is premultiplied (x * 60, y * 60, 255 - x * 40, 255).</summary>
    private static TextureId CreateColourTexture(WgpuRenderer renderer, int size = 4)
    {
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Rgba8Premultiplied);
        byte[] pixels = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int i = (y * size + x) * 4;
                pixels[i] = (byte)(x * 60);
                pixels[i + 1] = (byte)(y * 60);
                pixels[i + 2] = (byte)(255 - x * 40);
                pixels[i + 3] = 255;
            }
        }

        renderer.UpdateTexture(texture, 0, 0, size, size, pixels);
        return texture;
    }

    private static Rgba Texel(int x, int y) => new((byte)(x * 60), (byte)(y * 60), (byte)(255 - x * 40), 255);

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan, 1)]
    [DataRow(OffscreenRenderer.VulkanTexels, 2)]
    [DataRow(OffscreenRenderer.GlTexels, 2)]
    public void AColourSpriteSamplesItsTexelsAndInterpolatesWhenScaled(string adapter, int scale)
    {
        WgpuRenderer renderer = OffscreenRenderer.For(adapter);
        TextureId texture = CreateColourTexture(renderer);
        try
        {
            Scene scene = new();
            scene.Add(new PolySprite { Texture = texture, Bounds = new Rect(0, 0, 4 * scale, 4 * scale), Source = new Rect(0, 0, 4, 4), Tint = new Color(1, 1, 1, 1) });
            Image image = OffscreenRenderer.Render(renderer, scene, 8 * scale, 8 * scale, Clear);
            if (scale == 1)
            {
                for (int y = 0; y < 4; y++)
                {
                    for (int x = 0; x < 4; x++)
                        image.AssertPixel(x, y, Texel(x, y), what: "1:1 is exact");
                }
            }
            else
            {
                // Pixel centre (1.5, 1.5) of the doubled sprite samples texel position (0.75, 0.75): a quarter of the
                // way from texel 0 to texel 1 in both directions.
                Rgba a = Texel(0, 0), b = Texel(1, 1);
                var expected = new Rgba((byte)Math.Round(a.R * 0.75 + b.R * 0.25), (byte)Math.Round(a.G * 0.75 + b.G * 0.25), (byte)Math.Round(a.B * 0.75 + b.B * 0.25), 255);
                image.AssertPixel(1, 1, expected, 1, "bilinear");
                image.AssertPixel(0, 0, Texel(0, 0), what: "the edge clamps to the edge texel");
                image.AssertPixel(7, 7, Texel(3, 3), what: "the far edge too");
            }
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void TintNearestSamplingCornersAndSourceRectanglesApply(string adapter)
    {
        WgpuRenderer renderer = OffscreenRenderer.For(adapter);
        TextureId texture = CreateColourTexture(renderer, 8);
        try
        {
            Scene scene = new();
            // Texels 2..3 of row 1, three times enlarged without filtering, at half opacity in red only.
            scene.Add(new PolySprite { Texture = texture, Bounds = new Rect(0, 0, 6, 3), Source = new Rect(2, 1, 2, 1), Tint = new Color(1, 0, 0, 0.5f), Nearest = 1 });
            // The whole texture with rounded corners, filtered: no texel outside the source bleeds in.
            scene.Add(new PolySprite { Texture = texture, Bounds = new Rect(10, 0, 40, 40), Source = new Rect(4, 4, 4, 4), Tint = new Color(1, 1, 1, 1), CornerRadii = new CornerRadii(10) });
            Image image = OffscreenRenderer.Render(renderer, scene, 64, 48, Clear);

            Rgba t21 = Texel(2, 1), t31 = Texel(3, 1);
            image.AssertPixel(0, 0, new Rgba((byte)Math.Round(t21.R * 0.5), 0, 0, 128), 1, "tint and opacity");
            image.AssertPixel(2, 2, new Rgba((byte)Math.Round(t21.R * 0.5), 0, 0, 128), 1, "nearest: still texel 2");
            image.AssertPixel(3, 0, new Rgba((byte)Math.Round(t31.R * 0.5), 0, 0, 128), 1, "nearest: texel 3");

            image.AssertPixel(10, 0, Clear, what: "the rounded corner is cut");
            image.AssertPixel(30, 0, Texel(5, 4), 40, "the straight top edge is drawn");
            image.AssertPixel(30, 39, Texel(5, 7), 40);
            image.AssertPixel(49, 20, Texel(7, 6), 40, "the right edge is the edge texel, not its neighbour");
            Assert.AreEqual(Texel(7, 5).R, image[49, 18].R, 1, "column 7 at the far edge, clamped");
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    /// <summary>Uploads <paramref name="size"/>² premultiplied texels, white where <paramref name="white"/> says so.</summary>
    private static void FillColumns(WgpuRenderer renderer, TextureId texture, int size, Func<int, bool> white)
    {
        byte[] pixels = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                byte v = (byte)(white(x) ? 255 : 0);
                pixels[(y * size + x) * 4] = pixels[(y * size + x) * 4 + 1] = pixels[(y * size + x) * 4 + 2] = v;
                pixels[(y * size + x) * 4 + 3] = 255;
            }
        }

        renderer.UpdateTexture(texture, 0, 0, size, size, pixels);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.Gl)]
    public void MipmappedTexturesAreFilteredWhenDrawnMuchSmaller(string adapter)
    {
        // The Metal test: one-texel black and white stripes drawn eight times smaller, every pixel their average.
        WgpuRenderer renderer = OffscreenRenderer.For(adapter);
        Assert.IsTrue(renderer.SupportsMipmaps);
        const int size = 64;
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Rgba8Premultiplied, mipmapped: true);
        try
        {
            FillColumns(renderer, texture, size, x => x % 2 == 0);
            Scene scene = new();
            scene.Add(new PolySprite { Texture = texture, Bounds = new Rect(0, 0, 8, 8), Source = new Rect(0, 0, size, size), Tint = new Color(1, 1, 1, 1) });
            Image image = OffscreenRenderer.Render(renderer, scene, 8, 8, Clear);
            for (int x = 1; x < 7; x++)
                image.AssertPixel(x, 4, new Rgba(128, 128, 128, 255), 3, "averaged by the mipmaps");
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void TheMipmapChainExistsAndIsRegeneratedAfterEachUpdate(string adapter)
    {
        // The stripes above read 128 even from level 0 (each pixel centre falls between a black and a white texel), so
        // this pattern tells the two apart: only columns 3 and 4 of every eight are white. Level 0 at a pixel centre is
        // the mean of texels 3 and 4 (white, 255); level 3 is the mean of all eight (64).
        WgpuRenderer renderer = OffscreenRenderer.For(adapter);
        const int size = 64;
        TextureId texture = renderer.CreateTexture(new PixelSize(size, size), TextureFormat.Rgba8Premultiplied, mipmapped: true);
        try
        {
            Scene scene = new();
            scene.Add(new PolySprite { Texture = texture, Bounds = new Rect(0, 0, 8, 8), Source = new Rect(0, 0, size, size), Tint = new Color(1, 1, 1, 1) });

            FillColumns(renderer, texture, size, x => x % 8 is 3 or 4);
            Image first = OffscreenRenderer.Render(renderer, scene, 8, 8, Clear);
            TestContext.WriteLine($"{adapter}: columns 3 and 4 of eight white, drawn eight times smaller: {first[4, 4]}");
            for (int x = 1; x < 7; x++)
                first.AssertPixel(x, 4, new Rgba(64, 64, 64, 255), 6, "level 3, not level 0");

            // A full black update: the smaller levels follow the new contents, not the old ones.
            FillColumns(renderer, texture, size, _ => false);
            Image second = OffscreenRenderer.Render(renderer, scene, 8, 8, Clear);
            for (int x = 1; x < 7; x++)
                second.AssertPixel(x, 4, new Rgba(0, 0, 0, 255), 1, "regenerated after the update");

            // A partial update of the left half: only those levels' texels change.
            byte[] white = new byte[32 * size * 4];
            white.AsSpan().Fill(255);
            renderer.UpdateTexture(texture, 0, 0, 32, size, white);
            Image third = OffscreenRenderer.Render(renderer, scene, 8, 8, Clear);
            third.AssertPixel(1, 4, new Rgba(255, 255, 255, 255), 2, "the updated half");
            third.AssertPixel(6, 4, new Rgba(0, 0, 0, 255), 2, "the half left alone");
        }
        finally
        {
            renderer.DestroyTexture(texture);
        }
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.VulkanTexels)]
    [DataRow(OffscreenRenderer.Gl)]
    public void MipmappedAlpha8MasksAndOddSizesGetTheirLevels(string adapter)
    {
        // An R8Unorm chain (the downsampling pipeline of that format) and an odd-sized RGBA chain (levels 45, 22, 11, 5,
        // 2, 1), both drawn far smaller than their size: a uniform texture must stay uniform at every level.
        WgpuRenderer renderer = OffscreenRenderer.For(adapter);
        TextureId mask = renderer.CreateTexture(new PixelSize(64, 64), TextureFormat.Alpha8, mipmapped: true);
        TextureId odd = renderer.CreateTexture(new PixelSize(45, 45), TextureFormat.Rgba8Premultiplied, mipmapped: true);
        try
        {
            byte[] coverage = new byte[64 * 64];
            coverage.AsSpan().Fill(128);
            renderer.UpdateTexture(mask, 0, 0, 64, 64, coverage);
            byte[] texels = new byte[45 * 45 * 4];
            for (int i = 0; i < texels.Length; i += 4)
            {
                texels[i] = 200;
                texels[i + 1] = 100;
                texels[i + 2] = 50;
                texels[i + 3] = 255;
            }
            renderer.UpdateTexture(odd, 0, 0, 45, 45, texels);

            Scene scene = new();
            scene.Add(Prim.Sprite(mask, new Rect(0, 0, 8, 8), new Rect(0, 0, 8, 8), new Color(1, 1, 1, 1)));
            scene.Add(new PolySprite { Texture = odd, Bounds = new Rect(10, 0, 4, 4), Source = new Rect(0, 0, 45, 45), Tint = new Color(1, 1, 1, 1) });
            Image image = OffscreenRenderer.Render(renderer, scene, 16, 8, Clear);
            image.AssertPixel(4, 4, new Rgba(128, 128, 128, 128), 1, "the mask's level 0, fetched directly");
            image.AssertPixel(12, 2, new Rgba(200, 100, 50, 255), 1, "the odd-sized chain");
        }
        finally
        {
            renderer.DestroyTexture(mask);
            renderer.DestroyTexture(odd);
        }
    }
}
