using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>How <see cref="WgpuRenderer"/> paints focal radial and sweep gradients (<see cref="GradientChecks"/>), on Vulkan and on GL.</summary>
[TestClass]
public sealed class WgpuGradientTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void FocalRadialAndSweepGradientsAreDrawnAsTheSoftwareRendererDrawsThem(string backend) =>
        GradientChecks.FocalRadialAndSweepGradientsAreDrawnAsTheSoftwareRendererDrawsThem(() => OffscreenRenderer.Create(backend));
}
