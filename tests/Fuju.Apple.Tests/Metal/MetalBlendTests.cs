using Fuju.Apple.Metal;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>How <see cref="MetalRenderer"/> blends layers with their backdrop by each <c>BlendMode</c> (<see cref="BlendChecks"/>).</summary>
[TestClass]
public sealed class MetalBlendTests
{
    [TestMethod]
    public void EachBlendModeIsDrawnAsTheSoftwareRendererDrawsIt() =>
        BlendChecks.EachBlendModeIsDrawnAsTheSoftwareRendererDrawsIt(MetalRenderer.CreateOffscreen);
}
