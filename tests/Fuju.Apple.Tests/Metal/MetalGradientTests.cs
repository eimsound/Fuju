using Fuju.Apple.Metal;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>How <see cref="MetalRenderer"/> paints focal radial and sweep gradients (<see cref="GradientChecks"/>).</summary>
[TestClass]
public sealed class MetalGradientTests
{
    [TestMethod]
    public void FocalRadialAndSweepGradientsAreDrawnAsTheSoftwareRendererDrawsThem() =>
        GradientChecks.FocalRadialAndSweepGradientsAreDrawnAsTheSoftwareRendererDrawsThem(MetalRenderer.CreateOffscreen);
}
