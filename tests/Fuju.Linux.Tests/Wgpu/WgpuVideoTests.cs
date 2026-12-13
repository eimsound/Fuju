using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>How <see cref="WgpuRenderer"/> turns NV12 and YUY2 frames into RGB (<see cref="VideoChecks"/>), on Vulkan and on GL.</summary>
[TestClass]
public sealed class WgpuVideoTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void AVideoFrameIsConvertedAsTheSoftwareRendererConvertsIt(string backend) =>
        VideoChecks.AVideoFrameIsConvertedAsTheSoftwareRendererConvertsIt(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void AVideoTextureOfTheOtherFormatRefusesAFrame(string backend) =>
        VideoChecks.AVideoTextureOfTheOtherFormatRefusesAFrame(() => OffscreenRenderer.Create(backend));
}
