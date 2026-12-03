using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>Video textures (Y'CbCr 4:2:0 to RGBA conversion, padded strides, odd dimensions, zero allocations, device recovery).</summary>
[TestClass]
public sealed class VideoTextureRenderingTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly Color Black = new(0, 0, 0, 1);

    private static (byte R, byte G, byte B) ReferenceYuvToRgb(byte ySample, byte cbSample, byte crSample, VideoColorimetry colorimetry)
    {
        float[] rows = new float[12];
        colorimetry.ToRgbMatrix(rows);
        float y = ySample / 255f;
        float cb = cbSample / 255f;
        float cr = crSample / 255f;
        float r = Math.Clamp(rows[0] * y + rows[1] * cb + rows[2] * cr + rows[3], 0f, 1f);
        float g = Math.Clamp(rows[4] * y + rows[5] * cb + rows[6] * cr + rows[7], 0f, 1f);
        float b = Math.Clamp(rows[8] * y + rows[9] * cb + rows[10] * cr + rows[11], 0f, 1f);
        return ((byte)MathF.Round(r * 255f), (byte)MathF.Round(g * 255f), (byte)MathF.Round(b * 255f));
    }

    private static void FillConstantNv12(
        int width, int height, int lumaStride, int chromaStride,
        byte y, byte cb, byte cr,
        out byte[] luma, out byte[] chroma)
    {
        int chromaW = (width + 1) / 2;
        int chromaH = (height + 1) / 2;
        luma = new byte[height * lumaStride];
        chroma = new byte[chromaH * chromaStride];
        luma.AsSpan().Fill(0x55);
        chroma.AsSpan().Fill(0xAA);
        for (int row = 0; row < height; row++)
            luma.AsSpan(row * lumaStride, width).Fill(y);
        for (int row = 0; row < chromaH; row++)
        {
            Span<byte> dst = chroma.AsSpan(row * chromaStride, chromaW * 2);
            for (int x = 0; x < chromaW; x++)
            {
                dst[x * 2] = cb;
                dst[x * 2 + 1] = cr;
            }
        }
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void SupportsVideoTexturesAndConvertsAllMatricesAndRangesWithinOneChannel(string adapter)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(adapter);
        Assert.IsTrue(renderer.SupportsVideoTextures);

        const int w = 15;
        const int h = 11; // odd dimensions
        const int lumaStride = 24;
        const int chromaStride = 20;

        TextureId video = renderer.CreateVideoTexture(new PixelSize(w, h));
        Scene scene = new();
        scene.Add(new PolySprite
        {
            Texture = video,
            Bounds = new Rect(0, 0, w, h),
            Source = new Rect(0, 0, w, h),
            Tint = new Color(1, 1, 1, 1),
        });
        scene.Finish();

        VideoColorimetry[] cases =
        [
            new(VideoColorMatrix.Bt601, VideoColorRange.Limited),
            new(VideoColorMatrix.Bt601, VideoColorRange.Full),
            new(VideoColorMatrix.Bt709, VideoColorRange.Limited),
            new(VideoColorMatrix.Bt709, VideoColorRange.Full),
            new(VideoColorMatrix.Bt2020, VideoColorRange.Limited),
            new(VideoColorMatrix.Bt2020, VideoColorRange.Full),
        ];

        const byte sampleY = 175;
        const byte sampleCb = 72;
        const byte sampleCr = 204;

        foreach (VideoColorimetry colorimetry in cases)
        {
            FillConstantNv12(w, h, lumaStride, chromaStride, sampleY, sampleCb, sampleCr, out byte[] luma, out byte[] chroma);
            renderer.UpdateVideoTexture(video, luma, lumaStride, chroma, chromaStride, colorimetry);

            Image rendered = OffscreenRenderer.Render(renderer, scene, w, h, Black);
            (byte er, byte eg, byte eb) = ReferenceYuvToRgb(sampleY, sampleCb, sampleCr, colorimetry);
            Rgba expected = new(er, eg, eb, 255);
            rendered.AssertPixel(0, 0, expected, 1, $"{colorimetry.Matrix}/{colorimetry.Range} top-left");
            rendered.AssertPixel(w / 2, h / 2, expected, 1, $"{colorimetry.Matrix}/{colorimetry.Range} center");
            rendered.AssertPixel(w - 1, h - 1, expected, 1, $"{colorimetry.Matrix}/{colorimetry.Range} odd corner");
        }

        // Tight strides also convert cleanly.
        FillConstantNv12(w, h, w, ((w + 1) / 2) * 2, 110, 190, 90, out byte[] tightLuma, out byte[] tightChroma);
        VideoColorimetry tightColor = new(VideoColorMatrix.Bt709, VideoColorRange.Limited);
        renderer.UpdateVideoTexture(video, tightLuma, w, tightChroma, ((w + 1) / 2) * 2, tightColor);
        Image tightImage = OffscreenRenderer.Render(renderer, scene, w, h, Black);
        (byte tr, byte tg, byte tb) = ReferenceYuvToRgb(110, 190, 90, tightColor);
        tightImage.AssertPixel(w - 1, h - 1, new Rgba(tr, tg, tb, 255), 1, "tight stride odd corner");

        renderer.DestroyTexture(video);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void VideoTextureValidatesDimensionsStridesAndTextureKind(string adapter)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(adapter);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.CreateVideoTexture(new PixelSize(0, 8)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.CreateVideoTexture(new PixelSize(8, -1)));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => renderer.CreateVideoTexture(new PixelSize(renderer.MaxTextureSize + 1, 8)));

        TextureId video = renderer.CreateVideoTexture(new PixelSize(8, 8));
        TextureId rgba = renderer.CreateTexture(new PixelSize(8, 8), TextureFormat.Rgba8Premultiplied);
        byte[] validY = new byte[8 * 8];
        byte[] validUv = new byte[4 * 8];
        byte[] shortBuf = new byte[4];

        Assert.ThrowsExactly<ArgumentException>(() =>
            renderer.UpdateVideoTexture(rgba, validY, 8, validUv, 8, VideoColorimetry.Default(8)));
        Assert.ThrowsExactly<ArgumentException>(() =>
            renderer.UpdateVideoTexture(video, shortBuf, 8, validUv, 8, VideoColorimetry.Default(8)));
        Assert.ThrowsExactly<ArgumentException>(() =>
            renderer.UpdateVideoTexture(video, validY, 8, shortBuf, 8, VideoColorimetry.Default(8)));
        Assert.ThrowsExactly<ArgumentException>(() =>
            renderer.UpdateVideoTexture(video, validY, 4, validUv, 8, VideoColorimetry.Default(8)));

        renderer.DestroyTexture(video);
        Assert.ThrowsExactly<ArgumentException>(() =>
            renderer.UpdateVideoTexture(video, validY, 8, validUv, 8, VideoColorimetry.Default(8)));

        renderer.DestroyTexture(rgba);
    }

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.GlTexels)]
    public void WarmVideoTextureUpdateAndRenderAllocatesNothingAfterWarmUp(string adapter)
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(adapter);
        const int w = 64;
        const int h = 64;
        TextureId video = renderer.CreateVideoTexture(new PixelSize(w, h));
        FillConstantNv12(w, h, w, w, 140, 100, 180, out byte[] luma, out byte[] chroma);

        Scene scene = new();
        scene.Add(new PolySprite
        {
            Texture = video,
            Bounds = new Rect(0, 0, w, h),
            Source = new Rect(0, 0, w, h),
            Tint = new Color(1, 1, 1, 1),
        });
        scene.Finish();

        byte[] output = new byte[w * h * 4];
        VideoColorimetry colorimetry = new(VideoColorMatrix.Bt709, VideoColorRange.Limited);

        for (int i = 0; i < 5; i++)
        {
            renderer.UpdateVideoTexture(video, luma, w, chroma, w, colorimetry);
            renderer.RenderToPixels(scene, new PixelSize(w, h), Black, output);
        }

        const int frames = 30;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < frames; i++)
        {
            renderer.UpdateVideoTexture(video, luma, w, chroma, w, colorimetry);
            renderer.RenderToPixels(scene, new PixelSize(w, h), Black, output);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.WriteLine("Managed bytes allocated by " + frames + " video frames: " + allocated);
        Assert.AreEqual(0L, allocated);
        renderer.DestroyTexture(video);
    }

    [TestMethod]
    [DataRow((int)WgpuBackend.Vulkan)]
    [DataRow((int)WgpuBackend.Gl)]
    public void VideoTextureRecoversAfterDeviceLossWhenContentsAreRewritten(int backendValue)
    {
        WgpuContext context = WgpuContext.CreateHeadless((WgpuBackend)backendValue);
        using WgpuRenderer renderer = WgpuRenderer.CreateOffscreen(context);
        const int w = 16;
        const int h = 16;
        TextureId video = renderer.CreateVideoTexture(new PixelSize(w, h));
        FillConstantNv12(w, h, w, w, 160, 80, 210, out byte[] luma, out byte[] chroma);
        VideoColorimetry colorimetry = new(VideoColorMatrix.Bt601, VideoColorRange.Limited);

        void Upload() => renderer.UpdateVideoTexture(video, luma, w, chroma, w, colorimetry);
        Upload();

        int resets = 0;
        renderer.ContentsLost = () =>
        {
            resets++;
            Upload();
        };

        Scene scene = new();
        scene.Add(new PolySprite
        {
            Texture = video,
            Bounds = new Rect(0, 0, w, h),
            Source = new Rect(0, 0, w, h),
            Tint = new Color(1, 1, 1, 1),
        });
        scene.Finish();

        Image before = OffscreenRenderer.Render(renderer, scene, w, h, Black);
        context.SimulateLoss();
        Image after = OffscreenRenderer.Render(renderer, scene, w, h, Black);

        Assert.AreEqual(1, context.Generation);
        Assert.AreEqual(1, renderer.DeviceRecoveries);
        Assert.AreEqual(1, resets);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
                Assert.AreEqual(before[x, y], after[x, y], $"pixel ({x}, {y}) after device recovery");
        }

        renderer.DestroyTexture(video);
        context.Dispose();
    }
}
