using Fuju.Graphics;

namespace Fuju.TestSupport;

/// <summary>Checks of a renderer's video textures (<see cref="IRenderer.CreateVideoTexture"/>) that each renderer's suite runs.</summary>
internal static class VideoChecks
{
    public static void AVideoTextureOfTheOtherFormatRefusesAFrame(Func<IRenderer> create)
    {
        using IRenderer renderer = create();
        TextureId nv12 = renderer.CreateVideoTexture(new PixelSize(4, 4), VideoPixelFormat.Nv12);
        TextureId yuy2 = renderer.CreateVideoTexture(new PixelSize(4, 4), VideoPixelFormat.Yuy2);
        byte[] samples = new byte[64];
        var colorimetry = new VideoColorimetry(VideoColorMatrix.Bt709, VideoColorRange.Limited);
        Assert.ThrowsExactly<ArgumentException>(() => renderer.UpdateVideoTexture(nv12, samples, 8, colorimetry));
        Assert.ThrowsExactly<ArgumentException>(() => renderer.UpdateVideoTexture(yuy2, samples, 4, samples, 4, colorimetry));
    }
}
