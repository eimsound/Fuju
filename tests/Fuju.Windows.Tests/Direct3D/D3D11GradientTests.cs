using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>How <see cref="D3D11Renderer"/> paints focal radial and sweep gradients (<see cref="GradientChecks"/>).</summary>
[TestClass]
public sealed class D3D11GradientTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void FocalRadialAndSweepGradientsAreDrawnAsTheSoftwareRendererDrawsThem(string adapter) =>
        GradientChecks.FocalRadialAndSweepGradientsAreDrawnAsTheSoftwareRendererDrawsThem(() => OffscreenRenderer.Create(adapter));
}
