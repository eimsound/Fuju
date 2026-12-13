using Fuju.Apple.Metal;
using Fuju.TestSupport;

namespace Fuju.Apple.Tests.Metal;

/// <summary>
/// How <see cref="MetalRenderer"/> samples a colour sprite turned, mirrored, straight or opaque (<see cref="SpriteChecks"/>).
/// </summary>
[TestClass]
public sealed class MetalSpriteTests
{
    [TestMethod]
    public void ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw() =>
        SpriteChecks.ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw() =>
        SpriteChecks.ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw(MetalRenderer.CreateOffscreen);

    [TestMethod]
    public void StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu() =>
        SpriteChecks.StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu(MetalRenderer.CreateOffscreen);
}
