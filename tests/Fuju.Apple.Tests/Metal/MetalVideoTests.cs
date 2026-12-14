using Fuju.Apple.Metal;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>How <see cref="MetalRenderer"/> refuses a frame of the other format for a video texture (<see cref="VideoChecks"/>).</summary>
[TestClass]
public sealed class MetalVideoTests
{
    [TestMethod]
    public void AVideoTextureOfTheOtherFormatRefusesAFrame() =>
        VideoChecks.AVideoTextureOfTheOtherFormatRefusesAFrame(MetalRenderer.CreateOffscreen);
}
