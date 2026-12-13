using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>How <see cref="D3D11Renderer"/> blends layers with their backdrop by each <c>BlendMode</c> (<see cref="BlendChecks"/>).</summary>
[TestClass]
public sealed class D3D11BlendTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void EachBlendModeIsDrawnAsTheSoftwareRendererDrawsIt(string adapter) =>
        BlendChecks.EachBlendModeIsDrawnAsTheSoftwareRendererDrawsIt(() => OffscreenRenderer.Create(adapter));
}
