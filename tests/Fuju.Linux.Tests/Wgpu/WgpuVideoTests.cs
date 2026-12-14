using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>How <see cref="WgpuRenderer"/> refuses a frame of the other format for a video texture (<see cref="VideoChecks"/>), on Vulkan and on GL.</summary>
[TestClass]
public sealed class WgpuVideoTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void AVideoTextureOfTheOtherFormatRefusesAFrame(string backend) =>
        VideoChecks.AVideoTextureOfTheOtherFormatRefusesAFrame(() => OffscreenRenderer.Create(backend));
}
