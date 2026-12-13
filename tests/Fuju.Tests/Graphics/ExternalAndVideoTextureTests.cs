using Fuju.Graphics;
using Fuju.Testing;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class ExternalAndVideoTextureTests
{
    [TestMethod]
    public void VideoTextureValidatesPlanesResetsAndDisposesCleanly()
    {
        using var renderer = new MockVideoRenderer();
        using var registry = new VideoTextureRegistry(renderer);
        Assert.IsTrue(registry.IsSupported);

        VideoTexture texture = registry.Create(5, 3);
        Assert.IsFalse(texture.TryGetDrawable(out _), "not drawable until first frame is uploaded");
        Assert.IsFalse(texture.IsReset);
        Assert.IsFalse(texture.IsDisposed);

        byte[] lumaTooShort = new byte[8 * 2 + 4];
        byte[] chromaValid = new byte[8 * 1 + 6];
        Assert.ThrowsExactly<ArgumentException>(() =>
            texture.Update(new byte[15], 4, chromaValid, 8, VideoColorimetry.Default(480)));
        Assert.ThrowsExactly<ArgumentException>(() =>
            texture.Update(lumaTooShort, 8, chromaValid, 8, VideoColorimetry.Default(480)));
        Assert.ThrowsExactly<ArgumentException>(() =>
            texture.Update(new byte[8 * 2 + 5], 8, new byte[12], 5, VideoColorimetry.Default(480)));
        Assert.ThrowsExactly<ArgumentException>(() =>
            texture.Update(new byte[8 * 2 + 5], 8, new byte[8 * 1 + 5], 8, VideoColorimetry.Default(480)));

        byte[] luma = new byte[8 * 2 + 5];
        texture.Update(luma, 8, chromaValid, 8, VideoColorimetry.Default(720));
        Assert.IsTrue(texture.TryGetDrawable(out TextureId id));
        Assert.AreNotEqual(default, id);
        Assert.AreEqual(1, renderer.VideoUpdates);
        // A renderer without hardware-buffer import refuses it, which is how a decoder falls back to planes.
        Assert.IsFalse(registry.IsHardwareBufferSupported);
        Assert.ThrowsExactly<NotSupportedException>(() =>
            texture.Update(1, new PixelRect(0, 0, 5, 3), VideoColorimetry.Default(480)));

        int resets = 0;
        texture.Reset += () => resets++;
        registry.ResetContents();
        Assert.AreEqual(1, resets);
        Assert.IsTrue(texture.IsReset);
        Assert.IsFalse(texture.TryGetDrawable(out _));
        Assert.AreEqual(1, renderer.Destroyed.Count);
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            texture.Update(luma, 8, chromaValid, 8, VideoColorimetry.Default(720)));

        texture.Dispose();
        Assert.IsTrue(texture.IsDisposed);
        texture.Dispose();

        VideoTexture second = registry.Create(4, 4);
        registry.Dispose();
        Assert.IsTrue(second.IsDisposed);
        Assert.AreEqual(2, renderer.Destroyed.Count);
    }

    [TestMethod]
    public void AppWindowExternalTextureSupportsDrawingDamageReplaceResetAndDisposal()
    {
        var redraw = new Signal<int>(0);
        var drawn = new Signal<ExternalTexture?>(null);
        using var ui = Harness.Open(() => Stack(
            Canvas(c =>
            {
                _ = redraw.Value;
                if (drawn.Value is { } ext)
                    c.DrawExternalTexture(ext, new Rect(10, 12, 24, 18));
            }).Width(50).Height(50)));

        Assert.IsTrue(ui.Host.AppWindow.SupportsExternalTexture(ExternalTextureKind.SoftwarePixels));
        Assert.IsFalse(ui.Host.AppWindow.SupportsExternalTexture(ExternalTextureKind.D3D11SharedHandle));

        var first = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 100, 24, 18, ExternalTexturePixelFormat.Rgba8Unorm);
        ExternalTexture active = ui.Host.AppWindow.CreateExternalTexture(in first);
        Assert.AreEqual(1, ui.Renderer.ExternalTextureImportCount);
        Assert.AreEqual(0, active.Version);

        drawn.Value = active;
        ui.Settle();
        Assert.AreEqual(1, ui.Scene.PolySprites.Length);
        TextureId importedId = ui.Scene.PolySprites[0].Texture;
        Assert.AreNotEqual(default, importedId);

        // NotifyUpdated marks DamageTracker so even an otherwise-identical scene yields localized damage on the next frame.
        active.NotifyUpdated();
        Assert.AreEqual(1, active.Version);
        redraw.Value++;
        ui.Settle();
        Assert.IsTrue(ui.Renderer.LastFrameWasPartial);
        Assert.AreEqual(1, ui.Renderer.LastDamage.Count);

        // Replace updates descriptor without re-importing when device is intact.
        var second = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 200, 32, 24, ExternalTexturePixelFormat.Rgba8Unorm);
        active.Replace(in second);
        Assert.AreEqual(1, ui.Renderer.ExternalTextureReplaceCount);
        Assert.AreEqual(1, ui.Renderer.ExternalTextureImportCount);
        Assert.AreEqual(second, active.Descriptor);

        // Renderer reset notifies subscribers and requires Replace before NotifyUpdated.
        int resetCount = 0;
        active.Reset += () => resetCount++;
        ui.Window.SimulateRendererReset();
        ui.Window.Frame();
        Assert.AreEqual(1, resetCount);
        Assert.IsTrue(active.IsReset);
        Assert.ThrowsExactly<InvalidOperationException>(active.NotifyUpdated);

        active.Replace(in second);
        Assert.IsFalse(active.IsReset);
        Assert.AreEqual(2, ui.Renderer.ExternalTextureImportCount);

        ui.Window.Close();
        Assert.IsTrue(active.IsDisposed);
        Assert.ThrowsExactly<ObjectDisposedException>(() => active.NotifyUpdated());
    }

    [TestMethod]
    public void AnExternalTextureIsDrawnFromItsSourceTurnedAndWithWhatItsDescriptorSaysItsAlphaHolds()
    {
        var drawn = new Signal<ExternalTexture?>(null);
        using var ui = Harness.Open(() => Stack(
            Canvas(c =>
            {
                if (drawn.Value is { } ext)
                    c.DrawExternalTexture(ext, new Rect(2, 3, 16, 9), new Rect(10, 12, 18, 32), default, Color.White, orientation: ImageOrientation.Rotate90);
            }).Width(50).Height(50)));

        // RGB32: the fourth byte is not alpha.
        var rgb32 = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 100, 24, 18, alpha: TextureAlpha.Opaque);
        drawn.Value = ui.Host.AppWindow.CreateExternalTexture(in rgb32);
        ui.Settle();
        PolySprite sprite = ui.Scene.PolySprites[0];
        Assert.AreEqual(new Rect(2, 3, 16, 9), sprite.Source);
        Assert.AreEqual(new Rect(10, 12, 18, 32), sprite.Bounds);
        Assert.AreEqual(ImageOrientation.Rotate90, sprite.Orientation);
        Assert.AreEqual(TextureAlpha.Opaque, sprite.Alpha);

        // A browser's picture is premultiplied as it is copied, whatever its descriptor says.
        var renderer = new MockVideoRenderer();
        using var registry = new ExternalTextureRegistry(renderer);
        ExternalTexture browser = registry.Create(new ExternalTextureDescriptor(ExternalTextureKind.BrowserExternalImage, 7, 64, 36, alpha: TextureAlpha.Straight));
        Assert.AreEqual(TextureAlpha.Premultiplied, browser.SampledAlpha);
        ExternalTexture opaque = registry.Create(new ExternalTextureDescriptor(ExternalTextureKind.BrowserExternalImage, 8, 64, 36, alpha: TextureAlpha.Opaque));
        Assert.AreEqual(TextureAlpha.Opaque, opaque.SampledAlpha);
    }

    [TestMethod]
    public void ASoftwareSurfaceIsDrawnFromWhereItIsAndUpdatedInPlaceOrReplacedFromAPoolWithoutAllocating()
    {
        using var first = new SoftwareSurface(4, 3);
        using var second = new SoftwareSurface(4, 3);
        using var third = new SoftwareSurface(4, 3);
        using var rgb32 = new SoftwareSurface(4, 3, ExternalTexturePixelFormat.Rgba8Unorm, TextureAlpha.Opaque);
        first.Fill(200, 40, 10, 255);
        first.Set(3, 2, 10, 220, 30, 255);
        second.Fill(0, 0, 250, 255);
        third.Fill(30, 180, 90, 255);
        rgb32.Fill(70, 20, 140, 7); // The fourth byte is not alpha.

        var drawn = new Signal<ExternalTexture?>(null);
        using var ui = Harness.Open(() => Stack(
            Canvas(c =>
            {
                if (drawn.Value is { } shown)
                    c.DrawExternalTexture(shown, new Rect(0, 0, 8, 6), nearest: true);
            }).Width(20).Height(20)));
        ExternalTexture texture = ui.Host.AppWindow.CreateExternalTexture(first.Descriptor);
        drawn.Value = texture;
        ui.Settle();

        // Read where it is: BGRA texels drawn as RGBA, two pixels a texel.
        Image image = ui.Renderer.Capture();
        Assert.AreEqual(new Pixel(200, 40, 10, 255), image[1, 1]);
        Assert.AreEqual(new Pixel(10, 220, 30, 255), image[7, 5]);

        // Written in place and notified: the next frame shows it.
        first.Set(0, 0, 1, 2, 3, 255);
        texture.NotifyUpdated();
        ui.Window.Frame();
        Assert.AreEqual(new Pixel(1, 2, 3, 255), ui.Renderer.Capture()[0, 0]);

        // Replaced by the others of a pool, without painting again.
        texture.Replace(third.Descriptor);
        ui.Window.Frame();
        Assert.AreEqual(new Pixel(30, 180, 90, 255), ui.Renderer.Capture()[2, 2]);
        texture.Replace(second.Descriptor);
        ui.Window.Frame();
        Assert.AreEqual(new Pixel(0, 0, 250, 255), ui.Renderer.Capture()[2, 2]);

        // RGBA whose fourth byte is not alpha, drawn opaque; another alpha is the node's to paint, so it paints again.
        using (ExternalTexture opaque = ui.Host.AppWindow.CreateExternalTexture(rgb32.Descriptor))
        {
            drawn.Value = opaque;
            ui.Settle();
            Assert.AreEqual(new Pixel(70, 20, 140, 255), ui.Renderer.Capture()[2, 2]);
            drawn.Value = texture;
            ui.Settle();
        }

        // A camera cycling through its pool: each frame replaces the surface, and nothing is allocated.
        SoftwareSurface[] pool = [first, second, third];
        Allocations.AssertNone(12, i =>
        {
            texture.Replace(pool[i % 3].Descriptor);
            ui.Window.Frame();
        });
    }

    [TestMethod]
    public void AVideoFrameIsConvertedAsTheGpuRenderersConvertItAndDrawnTurnedWithoutAllocating()
    {
        // Four by two pixels of BT.601 limited range: black, white, then the 75% red and blue of the colour bars.
        const int width = 4, height = 2;
        byte[] luma = [16, 235, 16, 235, 16, 235, 16, 235];
        byte[] chroma = [128, 128, 128, 128];
        VideoTexture? video = null;
        var orientation = new Signal<ImageOrientation>(ImageOrientation.Normal);
        using var ui = Harness.Open(() => Stack(
            Canvas(c =>
            {
                ImageOrientation o = orientation.Value;
                if (video is not null)
                    c.DrawVideoTexture(video, new Rect(0, 0, 2, 4), default, 1, o);
            }).Width(20).Height(20)));
        Assert.IsTrue(ui.Host.AppWindow.SupportsVideoTexture);
        video = ui.Host.AppWindow.CreateVideoTexture(width, height);
        video.Update(luma, width, chroma, width, new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited));
        Assert.AreEqual(1, ui.Renderer.VideoTextureUpdateCount);
        orientation.Value = ImageOrientation.Rotate90;
        ui.Settle();

        // A clockwise quarter turn: the frame's left column (black over black) is the top row, read right to left.
        Image image = ui.Renderer.Capture();
        Assert.AreEqual(new Pixel(0, 0, 0, 255), image[0, 0]);
        Assert.AreEqual(new Pixel(0, 0, 0, 255), image[1, 0]);
        Assert.AreEqual(new Pixel(255, 255, 255, 255), image[0, 1]);
        Assert.AreEqual(TextureAlpha.Opaque, ui.Scene.PolySprites[0].Alpha);

        // Colour: limited-range 75% red (Y' 82, Cb 90, Cr 240) everywhere.
        Array.Fill(luma, (byte)82);
        chroma = [90, 240, 90, 240];
        video.Update(luma, width, chroma, width, new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited));
        ui.Window.Frame();
        Pixel red = ui.Renderer.Capture()[0, 0];
        Assert.IsTrue(red.R is >= 252 && red.G <= 2 && red.B <= 2 && red.A == 255, $"BT.601 red came out {red}");

        Allocations.AssertNone(8, i =>
        {
            video.Update(luma, width, chroma, width, new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited));
            ui.Window.Frame();
        });
    }

    [TestMethod]
    public void AYuy2FrameTakesEachPixelsLumaAndSitsTheSecondPixelsChromaBetweenTwoPairs()
    {
        // Two rows of two pairs (Y'0, Cb, Y'1, Cr), twelve bytes apart: black then white with grey chroma, then red's
        // Y' and chroma twice; the second row white.
        const int width = 4, height = 2, stride = 12;
        byte[] packed =
        [
            16, 128, 235, 128, 82, 90, 82, 240, 0xEE, 0xEE, 0xEE, 0xEE,
            235, 128, 235, 128, 235, 128, 235, 128,
        ];
        var drawn = new Signal<VideoTexture?>(null);
        using var ui = Harness.Open(() => Stack(
            Canvas(c =>
            {
                if (drawn.Value is { } shown)
                    c.DrawVideoTexture(shown, new Rect(0, 0, width, height), default, 1);
            }).Width(20).Height(20)));
        VideoTexture video = ui.Host.AppWindow.CreateVideoTexture(width, height, VideoPixelFormat.Yuy2);
        drawn.Value = video;
        Assert.AreEqual(VideoPixelFormat.Yuy2, video.Format);
        var bt601 = new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited);
        Assert.ThrowsExactly<InvalidOperationException>(() => video.Update(packed, width, packed, width, bt601));
        video.Update(packed, stride, bt601);
        ui.Settle();

        Image image = ui.Renderer.Capture();
        Assert.AreEqual(new Pixel(0, 0, 0, 255), image[0, 0]);
        // White's luma with the chroma halfway to red's (Cb 109, Cr 184): R = 1.164 * 219 + 1.596 * 56, clamped;
        // G = 1.164 * 219 - 0.392 * -19 - 0.813 * 56; B = 1.164 * 219 + 2.017 * -19. Without the halfway step it is white.
        Pixel between = image[1, 0];
        Assert.IsTrue(between.R == 255 && Math.Abs(between.G - 217) <= 2 && Math.Abs(between.B - 217) <= 2, $"the second pixel came out {between}");
        // Red, and the last pair's second pixel takes the last pair's chroma, there being no next pair.
        foreach (int x in new[] { 2, 3 })
        {
            Pixel red = image[x, 0];
            Assert.IsTrue(red.R >= 252 && red.G <= 2 && red.B <= 2, $"pixel {x} came out {red}");
        }
        Assert.AreEqual(new Pixel(255, 255, 255, 255), image[0, 1]);
        Assert.AreEqual(new Pixel(255, 255, 255, 255), image[3, 1]);

        Allocations.AssertNone(8, i =>
        {
            video.Update(packed, stride, bt601);
            ui.Window.Frame();
        });
    }

    [TestMethod]
    public void AnNv12OrYuy2SurfaceIsConvertedAsAVideoTextureIsWhenWrittenReplacedOrNotifiedAndRespectsItsColorimetry()
    {
        foreach (ExternalTexturePixelFormat format in new[] { ExternalTexturePixelFormat.Nv12, ExternalTexturePixelFormat.Yuy2 })
        {
            const int width = 6, height = 4;
            VideoPixelFormat videoFormat = format == ExternalTexturePixelFormat.Nv12 ? VideoPixelFormat.Nv12 : VideoPixelFormat.Yuy2;
            using var first = new SoftwareSurface(width, height, format) { Colorimetry = new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited) };
            using var second = new SoftwareSurface(width, height, format) { Colorimetry = first.Colorimetry };
            using var third = new SoftwareSurface(width, height, format) { Colorimetry = first.Colorimetry };
            Write(first, 1);
            Write(second, 2);
            Write(third, 3);

            var drawn = new Signal<object?>(null);
            using var ui = Harness.Open(() => Stack(
                Canvas(c =>
                {
                    if (drawn.Value is ExternalTexture external)
                        c.DrawExternalTexture(external, new Rect(0, 0, width, height), nearest: true);
                    else if (drawn.Value is VideoTexture video)
                        c.DrawVideoTexture(video, new Rect(0, 0, width, height), default, 1);
                }).Width(20).Height(20)));
            Assert.IsTrue(ui.Host.AppWindow.SupportsExternalTexture(ExternalTextureKind.SoftwarePixels));
            VideoTexture reference = ui.Host.AppWindow.CreateVideoTexture(width, height, videoFormat);

            // What the same samples give when written to a video texture, the converter's own picture.
            void ExpectSameAs(SoftwareSurface surface, ExternalTexture texture, string what)
            {
                drawn.Value = texture;
                ui.Settle();
                Image actual = ui.Renderer.Capture();
                Upload(reference, surface);
                drawn.Value = reference;
                ui.Settle();
                Image expected = ui.Renderer.Capture();
                drawn.Value = texture;
                ui.Settle();
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        Assert.AreEqual(expected[x, y], actual[x, y], $"{format} {what}: pixel {x},{y}");
                        Assert.AreEqual(255, actual[x, y].A);
                    }
            }

            // Whatever the alpha says, a video surface is drawn opaque.
            ExternalTexture texture = ui.Host.AppWindow.CreateExternalTexture(first.Descriptor);
            Assert.AreEqual(TextureAlpha.Opaque, texture.SampledAlpha);
            ExpectSameAs(first, texture, "imported");

            // Written in place and notified, it shows the new samples.
            Write(first, 4);
            texture.NotifyUpdated();
            ui.Window.Frame();
            ExpectSameAs(first, texture, "notified");

            // Replaced by another of a pool.
            texture.Replace(second.Descriptor);
            ExpectSameAs(second, texture, "replaced");

            // The colorimetry is part of the descriptor: the same samples under BT.709 full range come out differently.
            second.Colorimetry = new VideoColorimetry(VideoColorMatrix.Bt709, VideoColorRange.Full);
            Image before = ui.Renderer.Capture();
            texture.Replace(second.Descriptor);
            ui.Window.Frame();
            Assert.AreNotEqual(before[1, 1], ui.Renderer.Capture()[1, 1]);

            // A camera cycling a pool: each frame replaces the surface, and nothing is allocated.
            SoftwareSurface[] pool = [first, second, third];
            Allocations.AssertNone(12, i =>
            {
                texture.Replace(pool[i % 3].Descriptor);
                ui.Window.Frame();
            });
            texture.Dispose();
        }

        static void Write(SoftwareSurface surface, int seed)
        {
            if (surface.PixelFormat == ExternalTexturePixelFormat.Nv12)
            {
                for (int y = 0; y < surface.Height; y++)
                    for (int x = 0; x < surface.Width; x++)
                        surface.LumaRow(y)[x] = (byte)(16 + ((x * 37 + y * 11 + seed * 53) % 220));
                for (int y = 0; y < (surface.Height + 1) / 2; y++)
                    for (int x = 0; x < surface.ChromaRow(y).Length; x++)
                        surface.ChromaRow(y)[x] = (byte)(16 + ((x * 29 + y * 17 + seed * 41) % 224));
            }
            else
            {
                for (int y = 0; y < surface.Height; y++)
                    for (int x = 0; x < surface.Row(y).Length; x++)
                        surface.Row(y)[x] = (byte)(16 + ((x * 31 + y * 13 + seed * 47) % 224));
            }
        }

        static void Upload(VideoTexture video, SoftwareSurface surface)
        {
            byte[] rows = new byte[surface.Stride * (surface.Height + (surface.Height + 1) / 2)];
            if (surface.PixelFormat == ExternalTexturePixelFormat.Nv12)
            {
                for (int y = 0; y < surface.Height; y++)
                    surface.LumaRow(y).CopyTo(rows.AsSpan(y * surface.Stride));
                for (int y = 0; y < (surface.Height + 1) / 2; y++)
                    surface.ChromaRow(y).CopyTo(rows.AsSpan((surface.Height + y) * surface.Stride));
                video.Update(rows, surface.Stride, rows.AsSpan(surface.Height * surface.Stride).ToArray(), surface.Stride, surface.Colorimetry);
            }
            else
            {
                for (int y = 0; y < surface.Height; y++)
                    surface.Row(y).CopyTo(rows.AsSpan(y * surface.Stride));
                video.Update(rows, surface.Stride, surface.Colorimetry);
            }
        }
    }

    [TestMethod]
    public void BrowserExternalImageIsCopiedAgainOnNotifyUpdated()
    {
        // A browser source (a <video> element) is copied into its texture, not shared: an update copies it again.
        var renderer = new MockVideoRenderer();
        using var registry = new ExternalTextureRegistry(renderer);
        var descriptor = new ExternalTextureDescriptor(ExternalTextureKind.BrowserExternalImage, 7, 64, 36);
        ExternalTexture texture = registry.Create(in descriptor);
        Assert.AreEqual(1, renderer.ExternalImports);

        texture.NotifyUpdated();
        texture.NotifyUpdated();
        Assert.AreEqual(2, renderer.ExternalReplaces);
        Assert.AreEqual(descriptor, renderer.LastReplaced);
        Assert.AreEqual(1, renderer.ExternalImports);

        // A shared surface (here the software kind) is written in place and is not copied.
        ExternalTexture shared = registry.Create(new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 8, 4, 4));
        shared.NotifyUpdated();
        Assert.AreEqual(2, renderer.ExternalReplaces);
    }

    [TestMethod]
    public void ASynchronisedSurfaceIsComparedHashedValidatedAndReplacedAgainOnNotifyUpdated()
    {
        ExternalTextureSync mutex = ExternalTextureSync.KeyedMutex(1, 2);
        Assert.AreEqual(ExternalTextureSyncKind.KeyedMutex, mutex.Kind);
        Assert.AreEqual(100, mutex.TimeoutMilliseconds);
        Assert.AreEqual(mutex, ExternalTextureSync.KeyedMutex(1, 2, 100));
        Assert.AreEqual(mutex.GetHashCode(), ExternalTextureSync.KeyedMutex(1, 2, 100).GetHashCode());
        Assert.AreNotEqual(mutex, ExternalTextureSync.KeyedMutex(1, 2, 50));
        Assert.AreNotEqual(mutex, ExternalTextureSync.KeyedMutex(2, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ExternalTextureSync.KeyedMutex(0, 0, -1));

        ExternalTextureSync fence = ExternalTextureSync.Fence(0x40, 5);
        Assert.AreEqual(0UL, fence.SignalValue);
        Assert.AreEqual(5UL, fence.WaitValue);
        Assert.AreNotEqual(fence, ExternalTextureSync.Fence(0x40, 5, 6));
        Assert.AreNotEqual(fence, mutex);
        Assert.AreEqual(default, new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 8, 4, 4).Sync);
        Assert.ThrowsExactly<ArgumentException>(() => ExternalTextureSync.Fence(0, 1));

        var plain = new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, 8, 4, 4);
        var synchronised = new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, 8, 4, 4, sync: mutex);
        Assert.AreNotEqual(plain, synchronised);
        Assert.AreEqual(synchronised, new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, 8, 4, 4, sync: ExternalTextureSync.KeyedMutex(1, 2)));
        Assert.AreEqual(
            synchronised.GetHashCode(),
            new ExternalTextureDescriptor(ExternalTextureKind.D3D11SharedHandle, 8, 4, 4, sync: ExternalTextureSync.KeyedMutex(1, 2)).GetHashCode());

        // The renderer waits and copies again on every update of a synchronised surface, as for a browser's picture.
        var renderer = new MockVideoRenderer();
        using var registry = new ExternalTextureRegistry(renderer);
        ExternalTexture texture = registry.Create(in synchronised);
        texture.NotifyUpdated();
        Assert.AreEqual(1, renderer.ExternalReplaces);
        Assert.AreEqual(synchronised, renderer.LastReplaced);
    }

    [TestMethod]
    public void TheSoftwareRendererRejectsASynchronisedSurface()
    {
        using var renderer = new SoftwareRenderer();
        var plain = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 8, 4, 4);
        var synchronised = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 8, 4, 4, sync: ExternalTextureSync.Fence(0x40, 1));
        Assert.ThrowsExactly<NotSupportedException>(() => renderer.ImportExternalTexture(in synchronised));
        TextureId id = renderer.ImportExternalTexture(in plain);
        Assert.ThrowsExactly<NotSupportedException>(() => renderer.ReplaceExternalTexture(id, in synchronised));
    }

    private sealed class MockVideoRenderer : IRenderer
    {
        private uint _nextId = 1;
        public int MaxTextureSize => 4096;
        public bool SupportsVideoTextures => true;
        public int VideoUpdates { get; private set; }
        public List<TextureId> Destroyed { get; } = [];

        public void Resize(PixelSize size) { }
        public void Render(Scene scene, Color clear) { }
        public void RenderToPixels(Scene scene, PixelSize size, Color clear, Span<byte> rgba) => rgba.Clear();
        public TextureId CreateTexture(PixelSize size, TextureFormat format) => new(_nextId++);
        public void UpdateTexture(TextureId texture, int x, int y, int width, int height, ReadOnlySpan<byte> pixels) { }
        public void DestroyTexture(TextureId texture) => Destroyed.Add(texture);
        public int ExternalImports { get; private set; }
        public int ExternalReplaces { get; private set; }
        public ExternalTextureDescriptor LastReplaced { get; private set; }
        public bool SupportsExternalTexture(ExternalTextureKind kind) => true;

        public TextureId ImportExternalTexture(in ExternalTextureDescriptor descriptor)
        {
            ExternalImports++;
            return new(_nextId++);
        }

        public void ReplaceExternalTexture(TextureId texture, in ExternalTextureDescriptor descriptor)
        {
            ExternalReplaces++;
            LastReplaced = descriptor;
        }

        public TextureId CreateVideoTexture(PixelSize size, VideoPixelFormat format) => new(_nextId++);
        public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry) => VideoUpdates++;
        public void Dispose() { }
    }
}
