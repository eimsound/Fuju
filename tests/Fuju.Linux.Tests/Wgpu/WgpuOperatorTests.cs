using Fuju.Linux.Tests.Support;
using Fuju.TestSupport;
using Fuju.Wgpu;

namespace Fuju.Linux.Tests.Wgpu;

/// <summary>How <see cref="WgpuRenderer"/> composites layers with their backdrop by each <c>LayerOperator</c> (<see cref="OperatorChecks"/>), on Vulkan and on GL.</summary>
[TestClass]
public sealed class WgpuOperatorTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void EachOperatorIsDrawnAsTheSoftwareRendererDrawsIt(string backend) =>
        OperatorChecks.EachOperatorIsDrawnAsTheSoftwareRendererDrawsIt(() => OffscreenRenderer.Create(backend));

    [TestMethod]
    [DataRow(OffscreenRenderer.Vulkan)]
    [DataRow(OffscreenRenderer.Gl)]
    public void ALumaTrackMatteIsDrawnAsTheSoftwareRendererDrawsIt(string backend) =>
        OperatorChecks.ALumaTrackMatteIsDrawnAsTheSoftwareRendererDrawsIt(() => OffscreenRenderer.Create(backend));
}
