using Fuju.Graphics;
using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>
/// How <see cref="WgpuRenderer"/> refuses a frame of the other format for a video texture (<see cref="VideoChecks"/>), and a
/// DMA-BUF where there is no Vulkan to import it with.
/// </summary>
[TestClass]
public sealed class WgpuVideoTests
{
    [TestMethod]
    public void AVideoTextureOfTheOtherFormatRefusesAFrame() =>
        VideoChecks.AVideoTextureOfTheOtherFormatRefusesAFrame(() => OffscreenRenderer.Create(OffscreenRenderer.Vulkan));

    [TestMethod]
    public void TheGlBackEndTellsThatItImportsNoDmaBufAndRefusesOne()
    {
        using WgpuRenderer renderer = OffscreenRenderer.Create(OffscreenRenderer.Gl);
        Assert.IsFalse(renderer.SupportsExternalTexture(ExternalTextureKind.DmaBuf));
        Assert.IsEmpty(renderer.GetDmaBufModifiers(ExternalTexturePixelFormat.Nv12));
        var surface = new ExternalTextureDescriptor(new DmaBufLayout(DmaBufLayout.LinearModifier, new DmaBufPlane(0, 0, 64)), 16, 16);
        Assert.ThrowsExactly<NotSupportedException>(() => renderer.ImportExternalTexture(in surface));
    }
}
