using Fuju.Apple.Metal;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>How <see cref="MetalRenderer"/> turns NV12 and YUY2 frames into RGB (<see cref="VideoChecks"/>).</summary>
[TestClass]
public sealed class MetalVideoTests
{
    [TestMethod]
    public void AVideoFrameIsConvertedAsTheSoftwareRendererConvertsIt() =>
        VideoChecks.AVideoFrameIsConvertedAsTheSoftwareRendererConvertsIt(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void AVideoTextureOfTheOtherFormatRefusesAFrame() =>
        VideoChecks.AVideoTextureOfTheOtherFormatRefusesAFrame(MetalRenderer.CreateOffscreen);
}
