using Fuju.Graphics;
using Fuju.Tests.Fakes;
using static Fuju.UI;

namespace Fuju.Tests.Graphics;

[TestClass]
public sealed class ExternalAndVideoTextureTests
{
    [TestMethod]
    public void VideoColorimetryDefaultAndMatricesConvertLimitedAndFullRangePrimaries()
    {
        Assert.AreEqual(new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited), VideoColorimetry.Default(480));
        Assert.AreEqual(new VideoColorimetry(VideoColorMatrix.Bt601, VideoColorRange.Limited), VideoColorimetry.Default(719));
        Assert.AreEqual(new VideoColorimetry(VideoColorMatrix.Bt709, VideoColorRange.Limited), VideoColorimetry.Default(720));
        Assert.AreEqual(new VideoColorimetry(VideoColorMatrix.Bt709, VideoColorRange.Limited), VideoColorimetry.Default(1080));

        VideoColorimetry defaultBt601 = VideoColorimetry.Default(480);
        Assert.ThrowsExactly<ArgumentException>(() =>
        {
            Span<float> small = stackalloc float[11];
            defaultBt601.ToRgbMatrix(small);
        });

        Span<float> matrix = stackalloc float[12];
        foreach (VideoColorMatrix m in new[] { VideoColorMatrix.Bt601, VideoColorMatrix.Bt709, VideoColorMatrix.Bt2020 })
        {
            (double kr, double kb) = m switch
            {
                VideoColorMatrix.Bt709 => (0.2126, 0.0722),
                VideoColorMatrix.Bt2020 => (0.2627, 0.0593),
                _ => (0.299, 0.114),
            };
            double kg = 1.0 - kr - kb;

            foreach (VideoColorRange range in new[] { VideoColorRange.Limited, VideoColorRange.Full })
            {
                new VideoColorimetry(m, range).ToRgbMatrix(matrix);
                double yScale = range == VideoColorRange.Full ? 1.0 : 255.0 / 219.0;
                double yOffset = range == VideoColorRange.Full ? 0.0 : 16.0 / 255.0;
                double cScale = range == VideoColorRange.Full ? 1.0 : 255.0 / 224.0;
                double cOffset = 128.0 / 255.0;

                ReadOnlySpan<(double R, double G, double B)> colors =
                [
                    (0, 0, 0),
                    (1, 1, 1),
                    (1, 0, 0),
                    (0, 1, 0),
                    (0, 0, 1),
                ];

                foreach ((double r, double g, double b) in colors)
                {
                    double y = kr * r + kg * g + kb * b;
                    double cb = (b - y) / (2.0 * (1.0 - kb));
                    double cr = (r - y) / (2.0 * (1.0 - kr));

                    float yNorm = (float)(yOffset + y / yScale);
                    float cbNorm = (float)(cOffset + cb / cScale);
                    float crNorm = (float)(cOffset + cr / cScale);

                    float outR = matrix[0] * yNorm + matrix[1] * cbNorm + matrix[2] * crNorm + matrix[3];
                    float outG = matrix[4] * yNorm + matrix[5] * cbNorm + matrix[6] * crNorm + matrix[7];
                    float outB = matrix[8] * yNorm + matrix[9] * cbNorm + matrix[10] * crNorm + matrix[11];

                    Assert.AreEqual((float)r, outR, 1e-4f, $"{m} {range} R mismatch");
                    Assert.AreEqual((float)g, outG, 1e-4f, $"{m} {range} G mismatch");
                    Assert.AreEqual((float)b, outB, 1e-4f, $"{m} {range} B mismatch");
                }
            }
        }
    }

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
    public void AppWindowVideoTextureGuardsUnsupportedRendererAndBadDimensions()
    {
        using var ui = Harness.Open(() => Stack());
        Assert.IsFalse(ui.Host.AppWindow.SupportsVideoTexture);
        Assert.IsFalse(ui.Host.AppWindow.SupportsVideoHardwareBuffers);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ui.Host.AppWindow.CreateVideoTexture(0, 4));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ui.Host.AppWindow.CreateVideoTexture(4, 0));
        Assert.ThrowsExactly<NotSupportedException>(() => ui.Host.AppWindow.CreateVideoTexture(4, 4));
    }

    [TestMethod]
    public void ExternalTextureDescriptorValidatesDimensionsAndArguments()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 1, -1, 4));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 1, 4, -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 1, 4, 4, plane: -1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 1, 4, 4, stride: -1));

        Assert.IsFalse(new ExternalTextureDescriptor(ExternalTextureKind.None, 1, 4, 4).IsValid);
        Assert.IsFalse(new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 0, 4, 4).IsValid);
        Assert.IsFalse(new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 1, 0, 4).IsValid);
        Assert.IsFalse(new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 1, 4, 0).IsValid);

        var a = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 42, 8, 6);
        var b = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 42, 8, 6);
        Assert.IsTrue(a.IsValid);
        Assert.AreEqual(a, b);
        Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
        Assert.IsTrue(a == b);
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

        var first = new ExternalTextureDescriptor(ExternalTextureKind.SoftwarePixels, 100, 24, 18, ExternalTexturePixelFormat.Rgba8Premultiplied);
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

        public TextureId CreateVideoTexture(PixelSize size) => new(_nextId++);
        public void UpdateVideoTexture(TextureId texture, ReadOnlySpan<byte> luma, int lumaStride, ReadOnlySpan<byte> chroma, int chromaStride, VideoColorimetry colorimetry) => VideoUpdates++;
        public void Dispose() { }
    }
}
