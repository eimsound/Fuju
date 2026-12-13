using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>How <see cref="WgpuRenderer"/> blends layers with their backdrop by each <c>BlendMode</c> (<see cref="BlendChecks"/>), on Vulkan and on GL.</summary>
[TestClass]
public sealed class WgpuBlendTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void EachBlendModeIsDrawnAsTheSoftwareRendererDrawsIt(string backend) =>
        BlendChecks.EachBlendModeIsDrawnAsTheSoftwareRendererDrawsIt(() => OffscreenRenderer.Create(backend));
}
