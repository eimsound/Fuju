using Fuju.Apple.Metal;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>How <see cref="MetalRenderer"/> composites layers with their backdrop by each <c>LayerOperator</c> (<see cref="OperatorChecks"/>).</summary>
[TestClass]
public sealed class MetalOperatorTests
{
    [TestMethod]
    public void EachOperatorIsDrawnAsTheSoftwareRendererDrawsIt() =>
        OperatorChecks.EachOperatorIsDrawnAsTheSoftwareRendererDrawsIt(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void ALumaTrackMatteIsDrawnAsTheSoftwareRendererDrawsIt() =>
        OperatorChecks.ALumaTrackMatteIsDrawnAsTheSoftwareRendererDrawsIt(MetalRenderer.CreateOffscreen);
}
