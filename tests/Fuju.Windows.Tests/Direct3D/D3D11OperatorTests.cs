using Fuju.TestSupport;
using Fuju.Windows.Direct3D;
using Fuju.Windows.Tests.Support;

namespace Fuju.Windows.Tests.Direct3D;

/// <summary>How <see cref="D3D11Renderer"/> composites layers with their backdrop by each <c>LayerOperator</c> (<see cref="OperatorChecks"/>).</summary>
[TestClass]
public sealed class D3D11OperatorTests
{
    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void EachOperatorIsDrawnAsTheSoftwareRendererDrawsIt(string adapter) =>
        OperatorChecks.EachOperatorIsDrawnAsTheSoftwareRendererDrawsIt(() => OffscreenRenderer.Create(adapter));

    [TestMethod]
    [DataRow(OffscreenRenderer.Warp)]
    [DataRow(OffscreenRenderer.Hardware)]
    public void ALumaTrackMatteIsDrawnAsTheSoftwareRendererDrawsIt(string adapter) =>
        OperatorChecks.ALumaTrackMatteIsDrawnAsTheSoftwareRendererDrawsIt(() => OffscreenRenderer.Create(adapter));
}
