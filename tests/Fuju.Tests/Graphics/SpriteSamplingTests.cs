using Fuju.Graphics;
using Fuju.TestSupport;

namespace Fuju.Tests.Graphics;

/// <summary>
/// How the software renderer samples a colour sprite turned, mirrored, straight or opaque (<see cref="SpriteChecks"/>, which
/// each GPU renderer's suite runs too).
/// </summary>
[TestClass]
public sealed class SpriteSamplingTests
{
    [TestMethod]
    public void ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw() =>
        SpriteChecks.ATurnedOrMirroredSpriteDrawsWhatItsTexelsTurnedOnTheCpuDraw(() => new SoftwareRenderer());

    [TestMethod]
    public void ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw() =>
        SpriteChecks.ATurnedOrMirroredSpriteUnderATurnedFrameDrawsWhatItsTexelsTurnedOnTheCpuDraw(() => new SoftwareRenderer());

    [TestMethod]
    public void StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu() =>
        SpriteChecks.StraightAndOpaqueTexturesDrawAsTheirTexelsPremultipliedOrMadeOpaqueOnTheCpu(() => new SoftwareRenderer());
}
