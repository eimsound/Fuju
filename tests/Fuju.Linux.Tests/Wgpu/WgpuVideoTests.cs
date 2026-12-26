using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>How <see cref="WgpuRenderer"/> refuses a frame of the other format for a video texture (<see cref="VideoChecks"/>).</summary>
[TestClass]
public sealed class WgpuVideoTests
{
    [TestMethod]
    public void AVideoTextureOfTheOtherFormatRefusesAFrame() =>
        VideoChecks.AVideoTextureOfTheOtherFormatRefusesAFrame(() => OffscreenRenderer.Create(OffscreenRenderer.Vulkan));
}
